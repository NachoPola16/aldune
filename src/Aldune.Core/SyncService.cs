using System.Security.Cryptography;

namespace Aldune.Core;

/// <summary>
/// Motor de sincronización independiente del transporte. La carpeta local y el servidor HTTP
/// presentan la misma lista de sobres; por eso los clientes futuros pueden implementar otro
/// transporte sin duplicar la resolución de conflictos ni conocer la base de datos de Windows.
/// </summary>
public sealed class SyncService
{
    /// <summary>A profile with a transport but no key yet. The app shows its own translated text for it.</summary>
    public const string NoSyncCodeError = "Create or import a sync code first.";

    private readonly NotesRepository _repository;
    private readonly AppSettings _settings;
    private readonly Action<AppSettings> _persist;
    private readonly TimeSpan? _httpTimeout;
    private readonly object _syncGate = new();

    /// <param name="httpTimeout">Espera máxima del servidor o WebDAV; null deja la de los transportes (20 s).</param>
    public SyncService(NotesRepository repository, AppSettings settings, SettingsService settingsService,
        TimeSpan? httpTimeout = null)
        : this(repository, settings, settingsService.Save, httpTimeout)
    {
    }

    private SyncService(NotesRepository repository, AppSettings settings, Action<AppSettings> persist,
        TimeSpan? httpTimeout, AppSettings? lookTarget = null)
    {
        _repository = repository;
        _settings = settings;
        _persist = persist;
        _httpTimeout = httpTimeout;
        _lookTarget = lookTarget;
    }

    // The settings whose look is synced: the real ones. A worker that syncs a profile that is not the chosen one runs on scratch settings and
    // must read and write the look of the real ones.
    private readonly AppSettings? _lookTarget;

    /// <summary>Raised after a sync pass took a newer look from the store and applied it to the settings: the app repaints.</summary>
    public event Action? LookApplied;

    public string GetOrCreateSyncCode()
    {
        var key = GetOrCreateKey();
        try
        {
            return SyncKeyFormat.Encode(key);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public string GetOrCreateShareCode()
    {
        var key = GetOrCreateKey();
        try
        {
            var profile = SyncProfileStore.GetActive(_settings);
            return SyncShareCodeCodec.Encode(
                key,
                _settings.SyncScope,
                _settings.SyncNoteIds,
                profile.Name,
                profile.SyncTransport,
                profile.SyncTransport != SyncTransportKind.Folder ? profile.SyncServerUrl : null,
                _settings.SyncTag);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    /// <summary>
    /// Imports a key or a profile code into the active profile and returns that profile's name afterwards. A profile code carries the name
    /// of the shared profile: it replaces the active profile's name only while that is still <paramref name="automaticName"/> (the placeholder
    /// the interface gave a profile created just to import), never a name somebody typed.
    /// </summary>
    public string ImportSyncCode(string code, string? automaticName = null)
    {
        if (SyncShareCodeCodec.IsShareCode(code))
        {
            ImportShareCode(code, automaticName);
            return SyncProfileStore.GetActive(_settings).Name;
        }

        var key = SyncKeyFormat.Decode(code);
        try
        {
            _settings.WrappedSyncKey = DatabaseKeyProvider.Wrap(key);
            _settings.WrappedPendingSyncKey = null;
            _settings.SyncKeyRotationPending = false;
            EnsureDeviceId();
            _persist(_settings);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
        return SyncProfileStore.GetActive(_settings).Name;
    }

    private void ImportShareCode(string code, string? automaticName)
    {
        var share = SyncShareCodeCodec.Decode(code);
        try
        {
            _settings.WrappedSyncKey = DatabaseKeyProvider.Wrap(share.Key);
            _settings.WrappedPendingSyncKey = null;
            _settings.SyncKeyRotationPending = false;
            _settings.SyncScope = share.Scope;
            _settings.SyncNoteIds = share.NoteIds.ToList();
            _settings.SyncTag = share.Tag;
            if (share.Transport is { } transport)
            {
                _settings.SyncTransport = transport;
                if (transport != SyncTransportKind.Folder && share.ServerUrl is not null)
                    _settings.SyncServerUrl = share.ServerUrl;
            }
            if (share.ProfileName is { Length: > 0 } sharedName && automaticName is not null)
            {
                var active = SyncProfileStore.GetActive(_settings);
                if (string.Equals(active.Name, automaticName, StringComparison.Ordinal)) active.Name = sharedName;
            }
            EnsureDeviceId();
            _persist(_settings);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(share.Key);
        }
    }

    /// <summary>
    /// Joins a server by invitation: a NEW profile (the existing ones are untouched) pointing at <paramref name="serverUrl"/> with the token the
    /// invitation gave, and a sync key generated here, on this device. The key never leaves it: the person shares the profile code later if they
    /// want another device on the same space.
    /// </summary>
    public SyncProfileSettings JoinWithInvitation(string profileName, string serverUrl, string token, string? tag = null, byte[]? key = null)
    {
        tag = tag?.Trim();
        if (!string.IsNullOrEmpty(tag)) _repository.CreateTag(tag);
        var previousActive = _settings.ActiveSyncProfileId;
        var profile = SyncProfileStore.Create(_settings, profileName);
        try
        {
            _settings.SyncTransport = SyncTransportKind.Server;
            _settings.SyncServerUrl = serverUrl.Trim();
            _settings.SyncEnabled = true;
            _settings.SyncAutomatically = true;
            if (!string.IsNullOrWhiteSpace(tag))
            {
                _settings.SyncScope = SyncScopeKind.Tag;
                _settings.SyncTag = tag;
            }
            if (key is not null) _settings.WrappedSyncKey = DatabaseKeyProvider.Wrap(key);
            SetServerToken(token);
            CryptographicOperations.ZeroMemory(GetOrCreateKey());
            return profile;
        }
        catch
        {
            // All or nothing: a half-made profile would point at a token the caller is about to give back.
            _settings.SyncProfiles.Remove(profile);
            _settings.ActiveSyncProfileId = previousActive;
            SyncProfileStore.LoadActiveToLegacy(_settings);
            throw;
        }
    }

    /// <summary>
    /// Whether a profile of this device already holds the shared space <paramref name="tag"/> on a server other than
    /// <paramref name="serverUrl"/>. A link that asks to join the same space somewhere else is either a mistake or an attempt to make this
    /// device hand that space's notes to another server, so joining is refused. The active profile is read from the fields being edited.
    /// </summary>
    public bool HoldsSpaceOnAnotherServer(string tag, string serverUrl)
    {
        foreach (var profile in _settings.SyncProfiles ?? [])
        {
            var active = profile.Id == _settings.ActiveSyncProfileId;
            var scope = active ? _settings.SyncScope : profile.SyncScope;
            var transport = active ? _settings.SyncTransport : profile.SyncTransport;
            var profileTag = active ? _settings.SyncTag : profile.SyncTag;
            var url = active ? _settings.SyncServerUrl : profile.SyncServerUrl;
            if (scope != SyncScopeKind.Tag || transport != SyncTransportKind.Server ||
                !string.Equals(profileTag, tag, StringComparison.OrdinalIgnoreCase)) continue;
            if (!SameServer(url, serverUrl)) return true;
        }
        return false;
    }

    /// <summary>How many notes of this device already carry the tag of a shared space: what joining it would start to upload.</summary>
    public int CountNotesOfSpace(string tag) =>
        _repository.GetByTag(tag, NoteState.Active).Count + _repository.GetByTag(tag, NoteState.Archived).Count;

    private static bool SameServer(string? a, string? b) =>
        Uri.TryCreate(a, UriKind.Absolute, out var left) && Uri.TryCreate(b, UriKind.Absolute, out var right) &&
        left.Scheme == right.Scheme && string.Equals(left.Host, right.Host, StringComparison.OrdinalIgnoreCase) && left.Port == right.Port;

    /// <summary>Checks an invited space before enabling sync. An empty store cannot establish key ownership.</summary>
    public static bool CanReadSharedSpace(ISyncTransport transport, string tag, byte[] key)
    {
        var objects = transport.ReadAll();
        if (transport.UnreadableIds.Count > 0) return false;
        if (objects.Count == 0) return true;
        var classified = ClassifyRemote(objects, key);
        return classified.Readable.Count == objects.Count && classified.Readable.All(item => item.Envelope.Tombstone ||
            SyncEnvelopeCodec.DecryptNote(item.Envelope, key).Tags.Contains(tag, StringComparer.OrdinalIgnoreCase));
    }

    public string GetServerToken()
    {
        if (_settings.WrappedSyncServerToken is null) return string.Empty;
        var bytes = DatabaseKeyProvider.Unwrap(_settings.WrappedSyncServerToken);
        try
        {
            var rawToken = System.Text.Encoding.UTF8.GetString(bytes);
            var token = NormalizeServerToken(rawToken);
            if (token != rawToken) SetServerToken(token);
            return token;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    public void SetServerToken(string token)
    {
        token = NormalizeServerToken(token);
        var bytes = System.Text.Encoding.UTF8.GetBytes(token);
        try
        {
            _settings.WrappedSyncServerToken = string.IsNullOrEmpty(token)
                ? null
                : DatabaseKeyProvider.Wrap(bytes);
            _persist(_settings);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    public string GetWebDavPassword()
    {
        if (_settings.WrappedSyncWebDavPassword is null) return string.Empty;
        var bytes = DatabaseKeyProvider.Unwrap(_settings.WrappedSyncWebDavPassword);
        try
        {
            return System.Text.Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    public void SetWebDavPassword(string password)
    {
        password = password.Trim();
        var bytes = System.Text.Encoding.UTF8.GetBytes(password);
        try
        {
            _settings.WrappedSyncWebDavPassword = string.IsNullOrEmpty(password)
                ? null
                : DatabaseKeyProvider.Wrap(bytes);
            _persist(_settings);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>Acepta tanto el valor puro como una línea copiada directamente desde .env.</summary>
    public static string NormalizeServerToken(string token)
    {
        var value = token.Trim();
        var tokenPrefix = BrandIdentity.SyncTokenEnvVar + "=";
        if (value.StartsWith(tokenPrefix, StringComparison.OrdinalIgnoreCase))
            value = value[tokenPrefix.Length..].Trim();

        int literalPort = value.IndexOf("\\n" + BrandIdentity.SyncPortEnvVar + "=", StringComparison.OrdinalIgnoreCase);
        if (literalPort >= 0) value = value[..literalPort];

        int actualPort = value.IndexOf('\n');
        if (actualPort >= 0) value = value[..actualPort];
        return value.Trim();
    }

    public IReadOnlyList<SyncConflict> GetConflicts() => _repository.GetSyncConflicts();

    /// <summary>La nota tal como está ahora: la versión "ganadora" de un conflicto no se guarda con él (solo la
    /// perdedora), porque la ganadora es la nota viva. Null si ya no existe.</summary>
    public Note? GetActiveNote(Guid noteId) => _repository.GetById(noteId);

    public bool DismissConflict(Guid conflictId)
    {
        if (!_repository.GetSyncConflicts().Any(conflict => conflict.Id == conflictId)) return false;
        _repository.DeleteSyncConflict(conflictId);
        return true;
    }

    /// <summary>Descarta todos los conflictos de golpe y devuelve cuántos había. Es el "descartar
    /// todo" de la ventana de conflictos: vacía la cola de recuperación sin tocar las notas, igual
    /// que <see cref="DismissConflict"/> hace con una sola.</summary>
    public int DismissAllConflicts() => _repository.DeleteAllSyncConflicts();

    /// <summary>
    /// Combina la versión perdedora con la nota activa (ver <see cref="ConflictMerge"/>) y descarta el conflicto.
    /// Con fecha nueva, como <see cref="RestoreConflict"/>, para que la próxima sync publique la decisión.
    /// False si no se puede combinar: no hay nota activa, está en la papelera, la perdedora es un borrado o alguna de
    /// las dos está protegida.
    /// </summary>
    public bool MergeConflict(Guid conflictId)
    {
        var conflict = _repository.GetSyncConflicts().FirstOrDefault(item => item.Id == conflictId);
        if (conflict is null || conflict.Losing.Tombstone || conflict.Losing.Note is not { } losing) return false;
        if (_repository.GetById(conflict.NoteId) is not { State: not NoteState.Trashed } active) return false;
        // El texto de una protegida se lee vacío (va cifrado con su contraseña): combinar no juntaba nada y el
        // conflicto se borraba, con la versión perdedora dentro.
        if (active.IsProtected || losing.IsProtected) return false;

        active.Text = ConflictMerge.Combine(active.Text, losing.Text);
        active.UpdatedAt = DateTimeOffset.UtcNow;
        _repository.ApplySyncNote(active);
        _repository.DeleteSyncConflict(conflictId);
        return true;
    }

    public bool RestoreConflict(Guid conflictId)
    {
        var conflict = _repository.GetSyncConflicts().FirstOrDefault(item => item.Id == conflictId);
        if (conflict is null) return false;

        if (conflict.Losing.Tombstone)
        {
            _repository.ApplySyncTombstone(new SyncTombstone(
                conflict.NoteId, DateTimeOffset.UtcNow, EnsureDeviceId()));
        }
        else if (conflict.Losing.Note is not null)
        {
            var note = conflict.Losing.Note;
            note.UpdatedAt = DateTimeOffset.UtcNow;
            _repository.ApplySyncNote(note);
        }
        else
        {
            return false;
        }

        _repository.DeleteSyncConflict(conflictId);
        return true;
    }

    /// <summary>
    /// Sincroniza todos los perfiles activados, no solo el elegido en Ajustes: ese desplegable decide qué se edita,
    /// no qué se sincroniza. El elegido va primero y el fallo de un perfil no detiene a los demás.
    /// Con <paramref name="automaticOnly"/> (el temporizador y abrir una nota) solo van los perfiles marcados como automáticos:
    /// quien dejó uno en manual (un servidor con datos de pago, uno del trabajo) no quiere que se le llame solo. «Sincronizar ahora» los recorre todos.
    /// </summary>
    public SyncResult Synchronize(bool automaticOnly = false)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var started = DateTimeOffset.UtcNow;
        SyncResult result;
        try { result = SynchronizeAll(automaticOnly); }
        catch (Exception ex)
        {
            Record(new SyncAttempt(started, clock.Elapsed, automaticOnly, new SyncResult(0, 0, 0, 0, ex.GetType().Name + ": " + ex.Message)));
            throw;
        }
        // A silent automatic pass with nothing to do is not an attempt worth listing.
        if (!(automaticOnly && result is { Succeeded: true, Uploaded: 0, Downloaded: 0, ConflictsResolved: 0, TombstonesApplied: 0 }))
            Record(new SyncAttempt(started, clock.Elapsed, automaticOnly, result));
        return result;
    }

    /// <summary>The plain-text sync report (see <see cref="SyncDiagnostics"/>) for the profile and the passes of this run.</summary>
    public string BuildDiagnosticsReport(string appVersion, string platform)
    {
        string? host = null;
        if (_settings.SyncTransport != SyncTransportKind.Folder && Uri.TryCreate(_settings.SyncServerUrl, UriKind.Absolute, out var uri)) host = uri.Host;
        return SyncDiagnostics.Render(new SyncDiagnosticsInfo
        {
            AppVersion = appVersion, Platform = platform, Transport = _settings.SyncTransport.ToString(), Scope = _settings.SyncScope.ToString(),
            ServerHost = host,
            ProfilesTotal = _settings.SyncProfiles.Count, ProfilesEnabled = _settings.SyncProfiles.Count(profile => profile.SyncEnabled),
            ActiveNotes = _repository.GetByState(NoteState.Active).Count, ArchivedNotes = _repository.GetByState(NoteState.Archived).Count,
            TrashedNotes = _repository.GetByState(NoteState.Trashed).Count, OpenConflicts = _repository.GetSyncConflicts().Count,
            LastSyncAt = _settings.LastSyncAt, Attempts = RecentAttempts,
        });
    }

    private readonly List<SyncAttempt> _attempts = [];

    /// <summary>The last <see cref="SyncDiagnostics.MaxAttempts"/> passes of this run, oldest first, for the diagnostics report.</summary>
    public IReadOnlyList<SyncAttempt> RecentAttempts
    {
        get { lock (_attempts) return _attempts.ToList(); }
    }

    private void Record(SyncAttempt attempt)
    {
        lock (_attempts)
        {
            _attempts.Add(attempt);
            if (_attempts.Count > SyncDiagnostics.MaxAttempts) _attempts.RemoveAt(0);
        }
    }

    private SyncResult SynchronizeAll(bool automaticOnly)
    {
        lock (_syncGate)
        {
            // Lo que haya en los campos del perfil elegido pasa a su perfil: los demás se leen de la lista.
            SyncProfileStore.SaveActiveFromLegacy(_settings);
            // Profiles created or imported since the last start may carry an id of their own: one device, one id.
            if (SyncProfileStore.UnifyDeviceIds(_settings)) _persist(_settings);
            var others = _settings.SyncProfiles
                .Where(profile => profile.SyncEnabled && profile.Id != _settings.ActiveSyncProfileId && (!automaticOnly || profile.SyncAutomatically))
                .ToList();
            bool runActive = _settings.SyncEnabled && (!automaticOnly || _settings.SyncAutomatically);
            // Una pasada automática sin nada que hacer es un no-op silencioso; la manual con la sync apagada tiene que decirlo (SynchronizeCore da el error).
            if (others.Count == 0) return runActive || !automaticOnly ? SynchronizeCore() : new SyncResult(0, 0, 0, 0);

            var ran = new List<(string Name, SyncResult Result)>();
            if (runActive)
                ran.Add((SyncProfileStore.GetActive(_settings).Name, SynchronizeCore()));
            foreach (var profile in others)
                ran.Add((profile.Name, SynchronizeProfile(profile)));

            var failures = ran.Where(item => !item.Result.Succeeded)
                .Select(item => $"{item.Name}: {item.Result.Error}").ToList();
            return new SyncResult(
                ran.Sum(item => item.Result.Uploaded),
                ran.Sum(item => item.Result.Downloaded),
                ran.Sum(item => item.Result.ConflictsResolved),
                ran.Sum(item => item.Result.TombstonesApplied),
                failures.Count == 0 ? null : string.Join(" · ", failures),
                Merged: ran.Sum(item => item.Result.Merged));
        }
    }

    /// <summary>
    /// Sincroniza un perfil que no es el elegido sobre unos ajustes de trabajo propios, sin tocar los campos que la
    /// ventana de Ajustes está editando. Lo que cambia (última sync, id de dispositivo, token) se copia de vuelta al
    /// perfil y se guarda con el resto de los ajustes.
    /// </summary>
    private SyncResult SynchronizeProfile(SyncProfileSettings profile)
    {
        var scratch = new AppSettings { SyncProfiles = [profile], ActiveSyncProfileId = profile.Id };
        SyncProfileStore.LoadActiveToLegacy(scratch);
        var worker = new SyncService(_repository, scratch, _ =>
        {
            SyncProfileStore.SaveActiveFromLegacy(scratch);
            _persist(_settings);
        }, _httpTimeout, _lookTarget ?? _settings);
        worker.LookApplied += () => LookApplied?.Invoke();
        return worker.SynchronizeCore();
    }

    /// <summary>Clave con la que el perfil en curso guarda sus bases y conflictos (ver <see cref="SyncProfileSettings.BaseKey"/>).</summary>
    private string CurrentBaseKey() => SyncProfileStore.BaseKeyOfActive(_settings);

    /// <summary>
    /// Cambia la clave del vínculo para invalidar los códigos que ya se compartieron. La operación
    /// es reanudable: la clave nueva queda marcada como pendiente antes de tocar el almacén remoto.
    /// </summary>
    public bool RevokeSharedAccess(out string? error)
    {
        lock (_syncGate)
        {
            error = null;
            if (!_settings.SyncEnabled)
            {
                error = "Sync is disabled.";
                return false;
            }

            var beforeRotation = SynchronizeCore();
            if (!beforeRotation.Succeeded)
            {
                error = beforeRotation.Error;
                return false;
            }

            var nextKey = DatabaseKeyProvider.GenerateKey();
            try
            {
                _settings.WrappedPendingSyncKey = DatabaseKeyProvider.Wrap(nextKey);
                _settings.SyncKeyRotationPending = true;
                _persist(_settings);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(nextKey);
            }

            return CompletePendingKeyRotation(out error);
        }
    }

    private SyncResult SynchronizeCore()
    {
        try
        {
            if (!_settings.SyncEnabled) return new(0, 0, 0, 0, "Sync is disabled.");

            if (_settings.SyncKeyRotationPending && !CompletePendingKeyRotation(out var rotationError))
                return new(0, 0, 0, 0, rotationError ?? "The sync key rotation is still pending.");

            var key = GetExistingKey();
            if (key is null) return new(0, 0, 0, 0, NoSyncCodeError);

            try
            {
                // La clave de las bases se fija ahora y no tras la red: si se cambia de perfil en Ajustes mientras la pasada lee el almacén,
                // las versiones acordadas con este almacén acabarían guardadas (y los conflictos anotados) bajo el otro perfil.
                var baseKey = CurrentBaseKey();
                var transport = CreateTransport();
                using var transportLifetime = transport as IDisposable; // the network transports hold a client per pass
                var classified = ClassifyRemote(transport.ReadAll(), key);
                var unreadable = transport.UnreadableIds.ToHashSet();
                if (!classified.NoReadableNotes) ReconcileLook(transport, key);
                if (classified.NoReadableNotes)
                {
                    // Ninguna nota del almacén se descifra con este código: casi seguro que se revocó
                    // el acceso. Se para antes de escribir nada: subir las notas de aquí con la clave
                    // vieja dejaría al resto de dispositivos sin poder sincronizar.
                    return new(0, 0, 0, 0,
                        "This device's sync code can't read the notes in the store. If access was revoked, import the new code.");
                }

                var remote = classified.Readable
                    .GroupBy(item => item.Envelope.NoteId)
                    .ToDictionary(group => group.Key, group => group
                        .OrderByDescending(item => item.Envelope, Comparer<SyncEnvelope>.Create(SyncVersion.Compare))
                        .First());

                var scopedIds = _settings.SyncScope == SyncScopeKind.SelectedNotes
                    ? _settings.SyncNoteIds.ToHashSet()
                    : null;
                if (_settings.SyncScope == SyncScopeKind.Tag && !string.IsNullOrWhiteSpace(_settings.SyncTag))
                {
                    var tag = _settings.SyncTag;
                    remote = remote.Where(pair => pair.Value.Envelope.Tombstone ||
                            SyncEnvelopeCodec.DecryptNote(pair.Value.Envelope, key).Tags.Any(noteTag =>
                                string.Equals(noteTag, tag, StringComparison.OrdinalIgnoreCase)))
                        .ToDictionary(pair => pair.Key, pair => pair.Value);
                }
                if (scopedIds is not null)
                    remote = remote.Where(pair => scopedIds.Contains(pair.Key))
                        .ToDictionary(pair => pair.Key, pair => pair.Value);

                // Una nota vinculada sin sync es solo de este equipo: lo que llegue de fuera con su id (una
                // copia de cuando sí se sincronizaba, o su borrado) no puede pisarla ni borrarla. Sin esto,
                // al no estar en el lado local se aplicaría lo remoto tal cual.
                var localOnly = _repository.GetUnsyncedLinkedNoteIds();
                if (localOnly.Count > 0)
                    remote = remote.Where(pair => !localOnly.Contains(pair.Key))
                        .ToDictionary(pair => pair.Key, pair => pair.Value);

                HandleUnsignedTombstones(classified.UnsignedTombstones, remote, scopedIds, localOnly, transport);

                var deviceId = EnsureDeviceId();
                var allNotes = _repository.GetAllForSync();
                var localNotes = allNotes
                    .Where(note => SyncScopeFilter.Includes(note, _settings, localOnly))
                    .ToDictionary(note => note.Id);
                // Con alcance por etiqueta, una nota que perdió aquí la etiqueta sale del lado local, pero su versión
                // anterior (aún etiquetada) sigue en el almacén y sí entra en el remoto. Sin esto se tomaba por una
                // nota que falta y se aplicaba encima, deshaciendo lo editado aquí después.
                var leftTheTag = _settings.SyncScope == SyncScopeKind.Tag
                    ? allNotes.Where(note => !localOnly.Contains(note.Id) && !localNotes.ContainsKey(note.Id))
                        .ToDictionary(note => note.Id, note => note.UpdatedAt)
                    : new Dictionary<Guid, DateTimeOffset>();
                var localTombstones = _repository.GetSyncTombstones()
                    .Where(tombstone => scopedIds is null || scopedIds.Contains(tombstone.NoteId))
                    .ToDictionary(item => item.NoteId);
                var local = CreateLocalEnvelopes(localNotes.Values, localTombstones.Values, key, deviceId);

                int uploaded = 0;
                int downloaded = 0;
                int conflicts = 0;
                int tombstones = 0;
                var bases = _repository.GetSyncBases(baseKey);
                var settled = new Dictionary<Guid, SyncBaseVersion>();
                // The content of each agreed version is kept too: it is the common ancestor of the automatic merge. It is also
                // stored for notes whose base is already right but that have no snapshot yet (installs from before the merge).
                var snapshotStamps = _repository.GetSyncBaseNoteStamps(baseKey);
                var settledNotes = new Dictionary<Guid, Note>();
                int merged = 0;
                int rejected = 0;
                // A note the store refuses (too large, or no room) is left for later; it must not stop the notes after it.
                bool Upload(SyncEnvelope envelope)
                {
                    try { transport.Write(envelope); }
                    catch (HttpRequestException ex) when (ex.StatusCode is
                        System.Net.HttpStatusCode.RequestEntityTooLarge or System.Net.HttpStatusCode.InsufficientStorage)
                    {
                        rejected++;
                        return false;
                    }
                    uploaded++;
                    return true;
                }
                void Settle(Guid id, SyncEnvelope agreed, Note? agreedNote = null)
                {
                    if (!bases.TryGetValue(id, out var known) || !known.Matches(agreed))
                        settled[id] = SyncBaseVersion.Of(agreed);
                    if (agreedNote is not null && (!snapshotStamps.TryGetValue(id, out var stamp) || stamp != agreedNote.UpdatedAt))
                        settledNotes[id] = agreedNote;
                }

                // The notes that only exist in the store (a new device, or notes made elsewhere) are written in groups, not one commit each.
                // Anything that has a local side may write elsewhere (history, conflicts), so the group is flushed first.
                using var bulkWrite = _repository.BeginBulkSyncWrite();
                foreach (var id in local.Keys.Union(remote.Keys).ToList())
                {
                    // Existe en el almacén pero no se pudo leer: ni subirla encima ni darla por acordada.
                    if (unreadable.Contains(id)) continue;

                    bool hasLocal = local.TryGetValue(id, out var localEnvelope);
                    bool hasRemote = remote.TryGetValue(id, out var remoteObject);
                    if (hasLocal) _repository.FlushBulkSyncWrite();

                    if (!hasLocal)
                    {
                        // Lo remoto solo gana si es más reciente: así sigue llegando que otro equipo la etiquete después.
                        if (leftTheTag.TryGetValue(id, out var editedHere) && editedHere > remoteObject!.Envelope.UpdatedAt)
                            continue;
                        // Un borrado remoto no alcanza a una nota que aquí está fuera del alcance: quien tiene el
                        // código del perfil solo puede tocar lo etiquetado, aunque conozca el id de otra nota.
                        if (leftTheTag.ContainsKey(id) && remoteObject!.Envelope.Tombstone)
                            continue;
                        var appliedRemote = ApplyRemote(remoteObject!, key, ref downloaded, ref tombstones);
                        Settle(id, remoteObject!.Envelope, appliedRemote);
                        continue;
                    }

                    if (!hasRemote)
                    {
                        if (Upload(localEnvelope!))
                            Settle(id, localEnvelope!, localNotes.GetValueOrDefault(id));
                        continue;
                    }

                    int comparison = SyncVersion.Compare(localEnvelope!, remoteObject!.Envelope);
                    bool divergent = comparison != 0 && IsRealConflict(localEnvelope!, remoteObject.Envelope, bases.GetValueOrDefault(id));
                    var relayed = divergent
                        ? RelayedTextVersion(localEnvelope!, remoteObject.Envelope, localNotes.GetValueOrDefault(id), key, deviceId, baseKey)
                        : null;
                    if (divergent && relayed is null)
                    {
                        // Both sides changed since the agreed version: if the changes do not collide, merge them instead of raising a conflict.
                        var attempt = TryMerge(id, localEnvelope!, remoteObject, bases.GetValueOrDefault(id), localNotes, baseKey, key, deviceId);
                        if (attempt.Deferred) continue; // edited here while the pass was running: the next pass sees it
                        if (attempt.Envelope is { } mergedEnvelope)
                        {
                            if (!Upload(mergedEnvelope)) continue;
                            merged++;
                            Settle(id, mergedEnvelope, attempt.Note);
                            continue;
                        }

                        var localVersion = ToConflictVersion(localEnvelope!, localNotes, key);
                        var remoteVersion = ToConflictVersion(remoteObject.Envelope, null, key);
                        // Los dos lados cambiaron, pero al mismo contenido: no hay nada que elegir. Se
                        // sigue el camino normal (gana la más reciente) sin dejar un falso conflicto.
                        if (!NoteEquivalence.SameContent(localVersion.Note, remoteVersion.Note))
                        {
                            var winner = comparison > 0 ? localVersion : remoteVersion;
                            var losing = comparison > 0 ? remoteVersion : localVersion;
                            _repository.SaveSyncConflict(new SyncConflict(
                                Guid.NewGuid(), id, DateTimeOffset.UtcNow, winner, losing, baseKey));
                            conflicts++;
                        }
                    }
                    if (comparison > 0)
                    {
                        // A backup may have forked the same author's history. Keep the remote text before replacing it.
                        if (relayed is not null && relayed.Text != localNotes[id].Text)
                        {
                            if (ChangedSinceSnapshot(id, localNotes, false)) continue;
                            _repository.KeepRemoteText(id, relayed.Text);
                        }
                        if (!Upload(localEnvelope!)) continue;
                    }
                    Note? agreedNote = comparison >= 0 ? localNotes.GetValueOrDefault(id) : null;
                    if (comparison < 0)
                    {
                        // La foto local se tomó antes de la red: si mientras tanto se editó o borró aquí, aplicar lo
                        // remoto pisaría esa edición. Se deja para la siguiente pasada, que la verá ya.
                        if (ChangedSinceSnapshot(id, localNotes, localEnvelope!.Tombstone)) continue;
                        agreedNote = ApplyRemote(remoteObject, key, ref downloaded, ref tombstones);
                    }
                    Settle(id, comparison >= 0 ? localEnvelope! : remoteObject.Envelope, agreedNote);
                }

                // Written before the bases are saved: a base must never be recorded for a note that did not land.
                bulkWrite.Dispose();
                if (settled.Count > 0) _repository.SetSyncBases(settled, baseKey);
                if (settledNotes.Count > 0) _repository.SetSyncBaseNotes(settledNotes, baseKey);
                var error = rejected == 0 ? null
                    : $"The store refused {rejected} note(s): too large, or it is full. The other notes were synced.";
                var result = new SyncResult(uploaded, downloaded, conflicts, tombstones, error, merged);
                _settings.LastSyncAt = DateTimeOffset.UtcNow;
                _persist(_settings);
                return result;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(key);
            }
        }
        catch (Exception ex) when (IsExpectedSyncFailure(ex))
        {
            return new(0, 0, 0, 0, ex.Message);
        }
    }

    /// <summary>
    /// Solo es conflicto si los dos lados cambiaron desde la última versión común: si uno sigue en
    /// la base, la otra versión es una actualización normal y no se pierde nada. Sin base (nota vista
    /// por primera vez en los dos lados, o instalación anterior a la base) se guarda el conflicto por
    /// prudencia, salvo que las dos tengan la misma fecha: entonces son la misma versión firmada por
    /// dispositivos distintos, como hacían las versiones anteriores con lo recibido.
    /// </summary>
    private static bool IsRealConflict(SyncEnvelope local, SyncEnvelope remote, SyncBaseVersion? common)
    {
        if (local.UpdatedAt == remote.UpdatedAt) return false;
        if (common is null) return true;
        return !common.Matches(local) && !OnlyMigrated(local, common)
            && !common.Matches(remote) && !OnlyMigrated(remote, common);
    }

    // A foreign author on a local note means it was received unchanged. For our own edits, require
    // a matching version in another profile: a restored backup can have the same id and divergent text.
    private Note? RelayedTextVersion(SyncEnvelope local, SyncEnvelope remote, Note? note, byte[] key, string deviceId, string baseKey)
    {
        if (local.Tombstone || remote.Tombstone || note is null || note.IsProtected
            || string.IsNullOrWhiteSpace(local.DeviceId) || local.DeviceId != remote.DeviceId) return null;
        if (local.DeviceId == deviceId && !_repository.OtherProfileHasVersion(baseKey, local, remote)) return null;
        var incoming = SyncEnvelopeCodec.DecryptNote(remote, key);
        return NoteEquivalence.SameMetadata(note, incoming) ? incoming : null;
    }

    // La migración de temas de la 1.5 (ThemeMigrations) recolorea con la fecha de la nota + 1 ms. Una
    // versión justo 1 ms posterior a la acordada es, por tanto, la acordada recoloreada sin más: si el
    // otro lado la editó, no hay nada que elegir. Sin esto, el equipo que actualiza días después que
    // otro vería un conflicto por cada nota del Sereno antiguo editada en el otro mientras tanto.
    private static bool OnlyMigrated(SyncEnvelope version, SyncBaseVersion common) =>
        version.UpdatedAt == common.UpdatedAt.AddMilliseconds(1);

    /// <summary>
    /// Lo que cuenta como un fallo normal de sincronización y se devuelve en el <see cref="SyncResult"/>. La sync
    /// automática corre en un hilo del pool sin ningún try/catch: lo que se escape de aquí tumba la aplicación.
    /// Por eso entran el timeout de HttpClient (<see cref="OperationCanceledException"/>: salir de casa sin VPN),
    /// una respuesta que no es JSON (portal cautivo, página de un proxy), una URL o un token sin configurar
    /// (<see cref="ArgumentException"/>, de <c>CreateTransport</c>) y un fallo de la base de datos.
    /// </summary>
    private static bool IsExpectedSyncFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or HttpRequestException or UriFormatException
            or FormatException or InvalidOperationException or CryptographicException
            or OperationCanceledException or ArgumentException or System.Text.Json.JsonException
            or Microsoft.Data.Sqlite.SqliteException;

    private bool CompletePendingKeyRotation(out string? error)
    {
        error = null;
        if (!_settings.SyncKeyRotationPending) return true;

        byte[]? nextKey = null;
        byte[]? oldKey = null;
        try
        {
            if (_settings.WrappedPendingSyncKey is null)
                throw new InvalidOperationException("The pending sync key is missing.");

            nextKey = DatabaseKeyProvider.Unwrap(_settings.WrappedPendingSyncKey);
            oldKey = GetExistingKey();
            var transport = CreateTransport();
            using var transportLifetime = transport as IDisposable;
            var baseKey = CurrentBaseKey();
            var scopedIds = _settings.SyncScope == SyncScopeKind.SelectedNotes
                ? _settings.SyncNoteIds.ToHashSet()
                : null;
            var deviceId = EnsureDeviceId();
            var localOnly = _repository.GetUnsyncedLinkedNoteIds();
            var allNotes = _repository.GetAllForSync();
            var localNotes = allNotes
                .Where(note => SyncScopeFilter.Includes(note, _settings, localOnly))
                .ToDictionary(note => note.Id);
            var leftTheTag = _settings.SyncScope == SyncScopeKind.Tag
                ? allNotes.Where(note => !localOnly.Contains(note.Id) && !localNotes.ContainsKey(note.Id))
                    .ToDictionary(note => note.Id, note => note.UpdatedAt)
                : new Dictionary<Guid, DateTimeOffset>();
            var localTombstones = _repository.GetSyncTombstones()
                .Where(tombstone => scopedIds is null || scopedIds.Contains(tombstone.NoteId))
                .ToDictionary(item => item.NoteId);
            var authors = _repository.GetSyncAuthors();

            // An interrupted rotation leaves the store half under each key while a device that still holds the old code may keep
            // writing to it. So the store is read first, with both keys, and whatever is newer there is merged here before anything is
            // rewritten: stamping the (possibly older) local copies with "now" would beat those edits and delete the notes made meanwhile.
            var objects = transport.ReadAll();
            var unreadable = transport.UnreadableIds.ToHashSet();
            var remote = new Dictionary<Guid, RotationRemote>();
            foreach (var item in objects)
            {
                var candidate = ReadWithEitherKey(item, oldKey, nextKey);
                // Not ours or damaged: neither merged nor deleted (nobody could read it with the old code either).
                if (candidate is null) continue;
                var id = item.Envelope.NoteId;
                if (scopedIds is not null && !scopedIds.Contains(id)) continue;
                if (localOnly.Contains(id)) continue;
                if (_settings.SyncScope == SyncScopeKind.Tag && !string.IsNullOrWhiteSpace(_settings.SyncTag) && !candidate.Envelope.Tombstone
                    && !(candidate.Note?.Tags.Any(tag => string.Equals(tag, _settings.SyncTag, StringComparison.OrdinalIgnoreCase)) ?? false))
                    continue;
                if (!remote.TryGetValue(id, out var known) || SyncVersion.Compare(candidate.Envelope, known.Envelope) > 0)
                    remote[id] = candidate;
            }

            var bases = _repository.GetSyncBases(baseKey);
            var settled = new Dictionary<Guid, SyncBaseVersion>();
            var rekeyedAt = DateTimeOffset.UtcNow;
            int ignoredDownloaded = 0, ignoredTombstones = 0;

            // Rewrites a remote version under the new key keeping its own date and author: a new date would make it win over edits
            // that other devices make after this point.
            void RewriteRemote(RotationRemote item)
            {
                if (item.UnderNext) return; // already under the new key (a previous attempt wrote it)
                if (item.Envelope.Tombstone)
                    transport.Write(SyncEnvelopeCodec.CreateTombstone(
                        new SyncTombstone(item.Envelope.NoteId, item.Envelope.UpdatedAt, item.Envelope.DeviceId), nextKey, item.Envelope.DeviceId));
                else
                    transport.Write(SyncEnvelopeCodec.CreateNote(item.Note!, nextKey, item.Envelope.DeviceId));
            }

            void RewriteLocal(Guid id, Note? note)
            {
                if (note is not null) transport.Write(CreateRekeyedNoteEnvelope(note, nextKey, deviceId, rekeyedAt));
                else transport.Write(CreateRekeyedTombstoneEnvelope(localTombstones[id], nextKey, deviceId, rekeyedAt));
            }

            void Import(RotationRemote item)
            {
                ApplyRemote(item.Object, item.UnderNext ? nextKey : oldKey!, ref ignoredDownloaded, ref ignoredTombstones);
                RewriteRemote(item);
                settled[item.Envelope.NoteId] = SyncBaseVersion.Of(item.Envelope);
            }

            foreach (var id in localNotes.Keys.Union(localTombstones.Keys).Union(remote.Keys).ToList())
            {
                // Exists in the store but could not be read: neither written over nor settled.
                if (unreadable.Contains(id)) continue;

                SyncEnvelope? localHeader = null;
                if (localNotes.TryGetValue(id, out var localNote))
                    localHeader = new SyncEnvelope { NoteId = id, UpdatedAt = localNote.UpdatedAt, DeviceId = authors.GetValueOrDefault(id, deviceId) };
                else if (localTombstones.TryGetValue(id, out var localTombstone))
                    localHeader = new SyncEnvelope
                    {
                        NoteId = id, Tombstone = true, UpdatedAt = localTombstone.DeletedAt,
                        DeviceId = localTombstone.DeviceId is "local" or "" ? deviceId : localTombstone.DeviceId
                    };
                remote.TryGetValue(id, out var remoteItem);

                if (localHeader is null)
                {
                    // Out of the tag scope here but with a newer remote version: that version is what counts, as in a normal pass.
                    if (leftTheTag.TryGetValue(id, out var editedHere) && (remoteItem!.Envelope.Tombstone || editedHere >= remoteItem.Envelope.UpdatedAt))
                        continue; // handled below: it leaves the profile
                    Import(remoteItem!);
                    continue;
                }

                if (remoteItem is null)
                {
                    RewriteLocal(id, localNote);
                    continue;
                }

                int comparison = SyncVersion.Compare(localHeader, remoteItem.Envelope);
                if (comparison != 0 && IsRealConflict(localHeader, remoteItem.Envelope, bases.GetValueOrDefault(id)))
                {
                    var localVersion = ToConflictVersion(localHeader, localNotes, nextKey);
                    var remoteVersion = ToConflictVersion(remoteItem.Envelope, null, remoteItem.UnderNext ? nextKey : oldKey!);
                    // Both sides changed to the same content: nothing to choose, so no false conflict.
                    if (!NoteEquivalence.SameContent(localVersion.Note, remoteVersion.Note))
                    {
                        var winner = comparison > 0 ? localVersion : remoteVersion;
                        var losing = comparison > 0 ? remoteVersion : localVersion;
                        _repository.SaveSyncConflict(new SyncConflict(Guid.NewGuid(), id, DateTimeOffset.UtcNow, winner, losing, baseKey));
                    }
                }

                if (comparison > 0)
                {
                    RewriteLocal(id, localNote);
                }
                else if (comparison < 0)
                {
                    // Edited or deleted here while the store was being read: leave it, the next pass publishes it.
                    if (ChangedSinceSnapshot(id, localNotes, localHeader.Tombstone)) continue;
                    Import(remoteItem);
                }
                else
                {
                    RewriteRemote(remoteItem);
                    settled[id] = SyncBaseVersion.Of(remoteItem.Envelope);
                }
            }

            // A note that lost the tag here keeps no place in the profile when the store only has its older tagged version.
            foreach (var (id, editedHere) in leftTheTag)
                if (!unreadable.Contains(id) && remote.TryGetValue(id, out var stale) && (stale.Envelope.Tombstone || stale.Envelope.UpdatedAt <= editedHere))
                    transport.Delete(id);

            if (settled.Count > 0) _repository.SetSyncBases(settled, baseKey);
            _settings.WrappedSyncKey = _settings.WrappedPendingSyncKey;
            _settings.WrappedPendingSyncKey = null;
            _settings.SyncKeyRotationPending = false;
            _persist(_settings);
            return true;
        }
        catch (Exception ex) when (IsExpectedSyncFailure(ex))
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            if (nextKey is not null) CryptographicOperations.ZeroMemory(nextKey);
            if (oldKey is not null) CryptographicOperations.ZeroMemory(oldKey);
        }
    }

    /// <summary>A store object read during a rotation, and which of the two keys opened it.</summary>
    private sealed record RotationRemote(SyncRemoteObject Object, bool UnderNext, Note? Note)
    {
        public SyncEnvelope Envelope => Object.Envelope;
    }

    private static RotationRemote? ReadWithEitherKey(SyncRemoteObject item, byte[]? oldKey, byte[] nextKey)
    {
        if (item.Envelope.Tombstone)
        {
            if (oldKey is not null && SyncEnvelopeCodec.IsAuthenticTombstone(item.Envelope, oldKey)) return new(item, false, null);
            return SyncEnvelopeCodec.IsAuthenticTombstone(item.Envelope, nextKey) ? new(item, true, null) : null;
        }

        foreach (var (key, underNext) in new[] { (oldKey, false), (nextKey, true) })
        {
            if (key is null) continue;
            try { return new(item, underNext, SyncEnvelopeCodec.DecryptNote(item.Envelope, key)); }
            catch (Exception ex) when (ex is CryptographicException or FormatException or System.Text.Json.JsonException) { }
        }
        return null;
    }

    private sealed record RemoteClassification(
        List<SyncRemoteObject> Readable,
        List<SyncRemoteObject> UnsignedTombstones,
        bool NoReadableNotes);

    /// <summary>
    /// Separa lo que hay en el almacén antes de agrupar por nota, para que un fichero añadido no
    /// pueda tapar al auténtico de la misma nota:
    /// - notas que se descifran con la clave y borrados firmados con ella: se procesan normalmente;
    /// - borrados sin firma válida: van aparte (ver <see cref="HandleUnsignedTombstones"/>);
    /// - notas que no se descifran: se saltan. Un objeto dañado o ajeno ya no para la sincronización
    ///   de todos, salvo que no se pueda leer ninguna, que es un código revocado.
    /// </summary>
    private static RemoteClassification ClassifyRemote(IReadOnlyList<SyncRemoteObject> objects, byte[] key)
    {
        var readable = new List<SyncRemoteObject>();
        var unsigned = new List<SyncRemoteObject>();
        int notes = 0, unreadableNotes = 0;

        foreach (var item in objects)
        {
            if (item.Envelope.Tombstone)
            {
                if (SyncEnvelopeCodec.IsAuthenticTombstone(item.Envelope, key)) readable.Add(item);
                else unsigned.Add(item);
                continue;
            }

            notes++;
            try
            {
                SyncEnvelopeCodec.DecryptNote(item.Envelope, key);
                readable.Add(item);
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException or System.Text.Json.JsonException)
            {
                unreadableNotes++;
            }
        }

        return new(readable, unsigned, notes > 0 && unreadableNotes == notes);
    }

    /// <summary>
    /// Borrados sin firmar con la clave del vínculo: de una versión anterior a la 1.0, o falsos. No borran
    /// ni mandan a la papelera:
    /// - con fecha futura son falsos seguro: se quitan del almacén, y si aquí está la nota se vuelve a
    ///   publicar (antes el falso ganaba siempre la comparación y la nota dejaba de sincronizarse);
    /// - si no, se ignoran y, si la nota existe aquí, se quitan del almacén para que la subida normal la republique.
    /// Antes iban a la papelera, pero quien tuviera el token sin la clave podía vaciar las notas con ellos.
    /// </summary>
    private void HandleUnsignedTombstones(
        List<SyncRemoteObject> unsignedTombstones,
        Dictionary<Guid, SyncRemoteObject> remote,
        HashSet<Guid>? scopedIds,
        IReadOnlySet<Guid> localOnly,
        ISyncTransport transport)
    {
        var futureLimit = DateTimeOffset.UtcNow.AddDays(1);
        foreach (var item in unsignedTombstones)
        {
            var id = item.Envelope.NoteId;
            // Una vinculada sin sync no sale de `remote` por existir allí una copia, sino porque se filtró: un
            // borrado sin firma tampoco puede mandarla a la papelera (revisión final, I1).
            if (localOnly.Contains(id)) continue;
            if (remote.ContainsKey(id) || (scopedIds is not null && !scopedIds.Contains(id))) continue;

            if (item.Envelope.UpdatedAt > futureLimit)
            {
                transport.Delete(id);
                continue;
            }

            // Ya no se manda a la papelera: quien tiene el token pero no la clave podía vaciar las notas con
            // borrados sin firma, y la purga a los 30 días los hacía definitivos. Solo los escribían versiones
            // anteriores a la 1.0, que ya no circulan. Si la nota existe aquí se quita el objeto del almacén, porque
            // con una fecha más nueva que la de la nota impediría que se vuelva a publicar.
            if (_repository.GetById(id) is not null) transport.Delete(id);
        }
    }

    /// <summary>
    /// Presenta cada versión local con su autor real: lo recibido de otro dispositivo conserva el id
    /// de quien lo escribió, y solo lo editado aquí lleva el de este equipo. Si se firmara todo con el
    /// id local, una versión recibida nunca sería igual a la del almacén (misma fecha, distinto id) y
    /// el desempate por id la haría resubir o volver a aplicar en cada sincronización.
    /// </summary>
    private Dictionary<Guid, SyncEnvelope> CreateLocalEnvelopes(
        IEnumerable<Note> notes,
        IEnumerable<SyncTombstone> tombstones,
        byte[] key,
        string deviceId)
    {
        var authors = _repository.GetSyncAuthors();
        var local = new Dictionary<Guid, SyncEnvelope>();
        foreach (var note in notes)
            local[note.Id] = SyncEnvelopeCodec.CreateNote(note, key, authors.GetValueOrDefault(note.Id, deviceId));
        // Los borrados hechos aquí se guardan con el marcador "local"; los recibidos, con su autor.
        foreach (var tombstone in tombstones)
            local[tombstone.NoteId] = SyncEnvelopeCodec.CreateTombstone(tombstone, key,
                tombstone.DeviceId is "local" or "" ? deviceId : tombstone.DeviceId);
        return local;
    }

    /// <summary>
    /// Si la nota desapareció o cambió de fecha desde que se tomó la foto local de esta pasada. La foto solo tiene notas vivas: si lo
    /// local era una lápida, que la nota no esté en ella es lo normal, y solo cuenta como cambio que haya reaparecido aquí.
    /// </summary>
    private bool ChangedSinceSnapshot(Guid id, IReadOnlyDictionary<Guid, Note> snapshot, bool localWasTombstone) =>
        localWasTombstone ? _repository.GetById(id) is not null :
        !snapshot.TryGetValue(id, out var before) ||
        _repository.GetById(id) is not { } current ||
        current.UpdatedAt != before.UpdatedAt;

    private sealed record MergeAttempt(SyncEnvelope? Envelope, Note? Note, bool Deferred);

    /// <summary>
    /// Both sides changed the note since the version they agreed on. With the stored content of that version, merge the two
    /// (<see cref="NoteMerge"/>): when nothing collides the merged note is written here (both pre-merge texts stay in the
    /// history) and its envelope returned for the caller to upload. No result envelope means "keep the conflict flow"
    /// (no base content, a deletion, a protected note, or the same lines changed differently); <c>Deferred</c> means the note
    /// was edited here after this pass took its snapshot, so nothing is written now.
    /// </summary>
    private MergeAttempt TryMerge(
        Guid id, SyncEnvelope local, SyncRemoteObject remote, SyncBaseVersion? common,
        IReadOnlyDictionary<Guid, Note> localNotes, string baseKey, byte[] key, string deviceId)
    {
        var none = new MergeAttempt(null, null, false);
        if (common is null || local.Tombstone || remote.Envelope.Tombstone) return none;
        if (!localNotes.TryGetValue(id, out var localNote)) return none;
        // The snapshot only counts if it is the very version the base points to; an older one would merge against the wrong ancestor.
        var snapshot = _repository.GetSyncBaseNote(id, baseKey);
        if (snapshot is null || snapshot.UpdatedAt != common.UpdatedAt) return none;

        var remoteNote = SyncEnvelopeCodec.DecryptNote(remote.Envelope, key);
        var result = NoteMerge.Merge(snapshot, localNote, local.DeviceId, remoteNote, remote.Envelope.DeviceId);
        if (result.Conflict || result.Merged is not { } mergedNote) return none;
        if (ChangedSinceSnapshot(id, localNotes, false)) return new MergeAttempt(null, null, true);

        // Strictly newer than both sides, even with a device whose clock runs ahead.
        var floor = (local.UpdatedAt > remote.Envelope.UpdatedAt ? local.UpdatedAt : remote.Envelope.UpdatedAt).AddMilliseconds(1);
        var now = DateTimeOffset.UtcNow;
        mergedNote.UpdatedAt = now > floor ? now : floor;

        _repository.SaveMergedNote(mergedNote, remoteNote.Text);
        return new MergeAttempt(SyncEnvelopeCodec.CreateNote(mergedNote, key, deviceId), mergedNote, false);
    }

    /// <summary>Applies a remote version and returns the note that was written (null for a deletion).</summary>
    private Note? ApplyRemote(
        SyncRemoteObject remote,
        byte[] key,
        ref int downloaded,
        ref int tombstones)
    {
        Note? applied = null;
        if (remote.Envelope.Tombstone)
        {
            _repository.ApplySyncTombstone(new SyncTombstone(
                remote.Envelope.NoteId,
                remote.Envelope.UpdatedAt,
                remote.Envelope.DeviceId));
            tombstones++;
        }
        else
        {
            applied = SyncEnvelopeCodec.DecryptNote(remote.Envelope, key);
            _repository.ApplySyncNote(applied, remote.Envelope.DeviceId);
        }
        downloaded++;
        return applied;
    }

    /// <summary>
    /// El borrado firmado con la clave nueva y con una marca posterior a la rotación. La marca nueva
    /// es necesaria para que un dispositivo que conserve el código antiguo no considere idéntico el
    /// sobre y vuelva a publicarlo con la clave revocada. Va dentro de lo firmado, no se cambia
    /// después en la cabecera: eso dejaba el borrado con una firma que ya no cuadraba.
    /// </summary>
    private static SyncEnvelope CreateRekeyedTombstoneEnvelope(
        SyncTombstone tombstone,
        byte[] key,
        string deviceId,
        DateTimeOffset rekeyedAt)
    {
        var deletedAt = tombstone.DeletedAt >= rekeyedAt
            ? tombstone.DeletedAt.AddTicks(1)
            : rekeyedAt;
        return SyncEnvelopeCodec.CreateTombstone(tombstone with { DeletedAt = deletedAt }, key, deviceId);
    }

    internal static SyncEnvelope CreateRekeyedNoteEnvelope(
        Note note,
        byte[] key,
        string deviceId,
        DateTimeOffset rekeyedAt)
    {
        var updatedAt = note.UpdatedAt >= rekeyedAt
            ? note.UpdatedAt.AddTicks(1)
            : rekeyedAt;
        var copy = new Note
        {
            Id = note.Id,
            Text = note.Text,
            Color = note.Color,
            CreatedAt = note.CreatedAt,
            UpdatedAt = updatedAt,
            State = note.State,
            ScreenOrigin = note.ScreenOrigin,
            Tags = note.Tags.ToArray(),
            IsProtected = note.IsProtected,
            ProtectedContent = note.ProtectedContent,
            // Sin esto el sobre re-cifrado salía sin posición en el mazo, y un equipo que se une con el código
            // nuevo recibía las notas sin el orden (formato 4).
            DockPosition = note.DockPosition,
            // Lo mismo con el resto de campos opcionales del contenido cifrado: sin ellos, rotar el código borraba en todos los
            // equipos el «fijada arriba» y el nombre visible de las protegidas (gana la versión más reciente, que era esta).
            IsPinnedToTop = note.IsPinnedToTop,
            CompletedTasks = note.CompletedTasks,
            CompletedTasksDelayMinutes = note.CompletedTasksDelayMinutes,
            ProtectedTitle = note.ProtectedTitle
        };
        return SyncEnvelopeCodec.CreateNote(copy, key, deviceId);
    }

    private static SyncConflictVersion ToConflictVersion(
        SyncEnvelope envelope,
        IReadOnlyDictionary<Guid, Note>? localNotes,
        byte[] key)
    {
        Note? note = null;
        if (!envelope.Tombstone)
        {
            note = localNotes?.GetValueOrDefault(envelope.NoteId)
                ?? SyncEnvelopeCodec.DecryptNote(envelope, key);
        }

        return new SyncConflictVersion(envelope.UpdatedAt, envelope.DeviceId, envelope.Tombstone, note);
    }

    /// <summary>Solo para pruebas: un transporte falso en lugar del real.</summary>
    internal Func<ISyncTransport>? TransportFactoryOverride { get; set; }

    /// <summary>
    /// The look document of the profile in this pass (only if the person turned it on; over the server, a folder or WebDAV: every <see cref="ILookStore"/>): push a change made here,
    /// pull a newer one made elsewhere (<see cref="SyncLook.Decide"/>). Best effort: whatever goes wrong here never fails the sync of the notes.
    /// </summary>
    private void ReconcileLook(ISyncTransport transport, byte[] key)
    {
        var profile = SyncProfileStore.GetActive(_settings);
        if (!profile.SyncLook || transport is not ILookStore store) return;
        var target = _lookTarget ?? _settings;
        try
        {
            var localHash = SyncLook.Hash(target);
            var blob = store.ReadLook();
            var remote = blob is null ? null : SyncLook.Open(key, blob);
            // A document that exists but does not open (another key, damage) is not ours to replace: leave it and wait.
            if (blob is not null && remote is null) return;
            switch (SyncLook.Decide(localHash, profile.LookHash, profile.LookStamp, remote?.Stamp))
            {
                case LookAction.Push:
                    var now = DateTimeOffset.UtcNow;
                    store.WriteLook(SyncLook.Seal(key, now, EnsureDeviceId(), SyncLook.Capture(target)));
                    profile.LookHash = localHash;
                    profile.LookStamp = now;
                    _persist(_settings);
                    break;
                case LookAction.Pull when remote is not null:
                    if (SyncLook.Apply(target, remote.Look)) LookApplied?.Invoke();
                    profile.LookHash = SyncLook.Hash(target);
                    profile.LookStamp = remote.Stamp;
                    _persist(_settings);
                    break;
            }
        }
        catch (Exception ex) when (IsExpectedSyncFailure(ex))
        {
            // The server is older than the look route, or went away: the notes sync went on, the look waits for the next pass.
        }
    }

    private ISyncTransport CreateTransport() => TransportFactoryOverride?.Invoke() ?? _settings.SyncTransport switch
    {
        SyncTransportKind.Folder => new FolderSyncTransport(_settings.SyncFolderPath ?? string.Empty),
        SyncTransportKind.Server => new HttpSyncTransport(
            _settings.SyncServerUrl ?? string.Empty, GetServerToken(), _httpTimeout),
        SyncTransportKind.WebDav => new WebDavSyncTransport(
            _settings.SyncServerUrl ?? string.Empty,
            _settings.SyncWebDavUsername ?? string.Empty,
            GetWebDavPassword(),
            _httpTimeout),
        _ => throw new InvalidOperationException("Unknown sync transport.")
    };

    private byte[] GetOrCreateKey()
    {
        var existing = GetExistingKey();
        if (existing is not null) return existing;

        var key = DatabaseKeyProvider.GenerateKey();
        _settings.WrappedSyncKey = DatabaseKeyProvider.Wrap(key);
        EnsureDeviceId();
        _persist(_settings);
        return key;
    }

    private byte[]? GetExistingKey() => _settings.WrappedSyncKey is null
        ? null
        : DatabaseKeyProvider.Unwrap(_settings.WrappedSyncKey);

    private string EnsureDeviceId()
    {
        if (!string.IsNullOrWhiteSpace(_settings.SyncDeviceId)) return _settings.SyncDeviceId;
        // A device that already signs in another profile keeps that id here (see SyncProfileStore.UnifyDeviceIds).
        _settings.SyncDeviceId = _settings.SyncProfiles?.Select(profile => profile.SyncDeviceId)
            .FirstOrDefault(id => !string.IsNullOrWhiteSpace(id)) ?? Guid.NewGuid().ToString("N");
        _persist(_settings);
        return _settings.SyncDeviceId;
    }

}
