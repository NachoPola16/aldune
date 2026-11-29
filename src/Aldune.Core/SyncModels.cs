using System.Text.Json;
using System.Security.Cryptography;

namespace Aldune.Core;

/// <summary>
/// Sobre portable de sincronización. Los metadatos son deliberadamente pequeños y permiten que un
/// servidor enumere versiones sin conocer la clave; el contenido de la nota viaja cifrado dentro del
/// sobre. El formato no contiene tipos de SQLite ni APIs de Windows para que puedan leerlo clientes
/// futuros de Android, iOS, macOS y Linux.
/// </summary>
public sealed class SyncEnvelope
{
    public int Format { get; set; } = SyncCompatibility.CurrentFormat;
    public Guid NoteId { get; set; }
    public bool Tombstone { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string? CipherText { get; set; }
    public string? Nonce { get; set; }
    public string? Tag { get; set; }
}

public sealed record SyncRemoteObject(SyncEnvelope Envelope, byte[] Bytes);

public sealed record SyncTombstone(Guid NoteId, DateTimeOffset DeletedAt, string DeviceId);

/// <summary>Ventana de formatos que una versión de Aldune sabe leer.</summary>
public static class SyncCompatibility
{
    // Format 2 added tags. Format 3 adds protected-note ciphertext and metadata. Format 4 adds the
    // position of the note inside the dock, so every device shows the same deck order. Older
    // clients reject what they cannot read instead of silently dropping it: a format 3 client would
    // rewrite the note without the position and quietly undo the reorder.
    public const int CurrentFormat = 4;
    public const int MinimumSupportedFormat = 1;

    public static bool IsSupported(int format) =>
        format >= MinimumSupportedFormat && format <= CurrentFormat;

    public static string UnsupportedFormatMessage(int format) =>
        format > CurrentFormat
            ? $"This sync data requires a newer Aldune version (format {format})."
            : $"This sync data is too old for this Aldune version (format {format}).";
}

/// <summary>
/// An object written by a NEWER sync format than this version reads. It is a <see cref="FormatException"/> so existing callers keep
/// working, but it is not the same as a damaged object: the data is fine and belongs to a newer Aldune, so it must never be skipped and
/// then overwritten (the older writer would drop the fields it does not know). Transports let it abort the pass with a clear message,
/// and the server refuses to replace it.
/// </summary>
public sealed class UnsupportedFormatException : FormatException
{
    /// <summary>The envelope header as far as it could be read (no content is decrypted), so a server can still list the object.</summary>
    public SyncEnvelope? Header { get; }

    public UnsupportedFormatException(SyncEnvelope header) : base(SyncCompatibility.UnsupportedFormatMessage(header.Format))
    {
        Header = header;
    }

    public UnsupportedFormatException(string message) : base(message)
    {
    }
}

/// <summary>
/// Authentication tokens accepted by the self-hosted server. A comma-separated token list lets an
/// administrator overlap old and new credentials during rotation without exposing a management
/// endpoint that could itself become an attack surface.
/// </summary>
public static class SyncTokenSet
{
    public static IReadOnlyList<string> Parse(string? rotatedTokens, string? legacyToken)
    {
        var source = string.IsNullOrWhiteSpace(rotatedTokens) ? legacyToken : rotatedTokens;
        return (source ?? string.Empty)
            .Split(new[] { ',', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(token => token.Trim())
            .Where(token => token.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    public static bool Matches(string? authorization, IReadOnlyList<string> tokens)
    {
        const string bearer = "Bearer ";
        if (string.IsNullOrWhiteSpace(authorization) ||
            !authorization.StartsWith(bearer, StringComparison.OrdinalIgnoreCase))
            return false;

        var candidate = authorization[bearer.Length..].Trim();
        if (candidate.Length == 0) return false;

        var candidateBytes = System.Text.Encoding.UTF8.GetBytes(candidate);
        try
        {
            foreach (var token in tokens)
            {
                var tokenBytes = System.Text.Encoding.UTF8.GetBytes(token);
                try
                {
                    if (System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                            candidateBytes, tokenBytes))
                        return true;
                }
                finally
                {
                    System.Security.Cryptography.CryptographicOperations.ZeroMemory(tokenBytes);
                }
            }

            return false;
        }
        finally
        {
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(candidateBytes);
        }
    }
}

public static class SyncVersion
{
    /// <summary>Orden total y estable: fecha UTC y, en empate, identificador de dispositivo.</summary>
    public static int Compare(SyncEnvelope left, SyncEnvelope right)
    {
        int time = left.UpdatedAt.CompareTo(right.UpdatedAt);
        return time != 0 ? time : string.CompareOrdinal(left.DeviceId, right.DeviceId);
    }
}

/// <summary>Versión (fecha y autor) en la que este dispositivo y el almacén coincidieron por última vez.</summary>
public sealed record SyncBaseVersion(DateTimeOffset UpdatedAt, string DeviceId)
{
    public bool Matches(SyncEnvelope envelope) =>
        envelope.UpdatedAt == UpdatedAt && string.Equals(envelope.DeviceId, DeviceId, StringComparison.Ordinal);

    public static SyncBaseVersion Of(SyncEnvelope envelope) => new(envelope.UpdatedAt, envelope.DeviceId);
}

public sealed record SyncResult(
    int Uploaded,
    int Downloaded,
    int ConflictsResolved,
    int TombstonesApplied,
    string? Error = null,
    int Merged = 0)
{
    public bool Succeeded => Error is null;

    /// <summary>
    /// Algo llegó del almacén y se aplicó aquí. Con varios perfiles el resultado puede traer un fallo (otro perfil sin red) y aun así
    /// haber cambiado notas: quien repinta las ventanas o sincroniza los archivos vinculados debe mirar esto, no solo <see cref="Succeeded"/>.
    /// </summary>
    public bool AppliedChanges => Downloaded > 0 || TombstonesApplied > 0 || Merged > 0;
}

public sealed record SyncConflictVersion(
    DateTimeOffset UpdatedAt,
    string DeviceId,
    bool Tombstone,
    Note? Note);

public sealed record SyncConflict(
    Guid Id,
    Guid NoteId,
    DateTimeOffset OccurredAt,
    SyncConflictVersion Winner,
    SyncConflictVersion Losing,
    string ProfileKey = "");

public static class SyncKeyFormat
{
    public static string Encode(byte[] key) => Convert.ToBase64String(key)
        .TrimEnd('=')
        .Replace('+', '-')
        .Replace('/', '_');

    public static byte[] Decode(string value)
    {
        var normalized = value.Trim().Replace('-', '+').Replace('_', '/');
        normalized = normalized.PadRight(normalized.Length + (4 - normalized.Length % 4) % 4, '=');
        var key = Convert.FromBase64String(normalized);
        if (key.Length != 32) throw new FormatException("A sync key must contain 32 bytes.");
        return key;
    }
}

public sealed record SyncShareCodeData(
    byte[] Key,
    SyncScopeKind Scope,
    IReadOnlyList<Guid> NoteIds,
    string? ProfileName = null,
    SyncTransportKind? Transport = null,
    string? ServerUrl = null,
    string? Tag = null);

/// <summary>
/// Código opcional para compartir un perfil. A diferencia del código de dispositivo, incluye el
/// ámbito local y los identificadores de las notas seleccionadas. La versión actual puede añadir
/// el nombre del vínculo y la URL pública del servidor, pero nunca incluye el token ni el contenido
/// de las notas.
/// </summary>
public static class SyncShareCodeCodec
{
    // El prefijo vigente lo declara BrandIdentity: así el nombre de marca vive en un único sitio.
    private const string Prefix = BrandIdentity.SyncProfileCodePrefix;

    /// <summary>Versión del documento que emite <see cref="Encode"/> (sufijo del prefijo vigente).</summary>
    private const int CurrentDocumentVersion = 2;

    private const int MaxNoteIds = 10_000;
    private const int MaxProfileNameLength = 120;
    private const int MaxServerUrlLength = 2_048;

    public static bool IsShareCode(string value) => TrySplitPrefix(value.Trim(), out _, out _);

    /// <summary>Separa un código de perfil en el prefijo (marca + versión del documento) y el resto.</summary>
    private static bool TrySplitPrefix(string value, out string payload, out int documentVersion)
    {
        payload = string.Empty;
        documentVersion = 0;

        if (value.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            payload = value[Prefix.Length..];
            documentVersion = CurrentDocumentVersion;
            return true;
        }

        return false;
    }

    public static string Encode(
        byte[] key,
        SyncScopeKind scope,
        IEnumerable<Guid> noteIds,
        string? profileName = null,
        SyncTransportKind? transport = null,
        string? serverUrl = null,
        string? tag = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        var document = new SyncShareCodeDocument
        {
            Version = CurrentDocumentVersion,
            Key = SyncKeyFormat.Encode(key),
            Scope = scope,
            NoteIds = noteIds.Distinct().Take(MaxNoteIds).ToArray(),
            Tag = tag,
            ProfileName = NormalizeProfileName(profileName),
            Transport = transport,
            ServerUrl = NormalizeServerUrl(serverUrl)
        };
        var json = JsonSerializer.SerializeToUtf8Bytes(document);
        return Prefix + ToBase64Url(json);
    }

    public static SyncShareCodeData Decode(string value)
    {
        var trimmed = value.Trim();
        if (!TrySplitPrefix(trimmed, out var payload, out var documentVersion))
            throw new FormatException("That is not an Aldune profile code.");

        try
        {
            var document = JsonSerializer.Deserialize<SyncShareCodeDocument>(FromBase64Url(payload))
                ?? throw new FormatException("The profile code is empty.");
            if (document.Version != documentVersion ||
                !Enum.IsDefined(document.Scope) || string.IsNullOrWhiteSpace(document.Key))
                throw new FormatException("The profile code version is not supported.");
            var noteIds = document.NoteIds ?? Array.Empty<Guid>();
            if (noteIds.Length > MaxNoteIds)
                throw new FormatException("The profile code contains too many notes.");

            if (document.ProfileName is { Length: > MaxProfileNameLength } ||
                document.ServerUrl is { Length: > MaxServerUrlLength } ||
                (document.Transport is not null && !Enum.IsDefined(document.Transport.Value)))
                throw new FormatException("The profile code contains invalid connection details.");

            var serverUrl = NormalizeServerUrl(document.ServerUrl);
            if (document.Transport is SyncTransportKind.Server or SyncTransportKind.WebDav && serverUrl is null)
                throw new FormatException("The profile code does not contain a valid server URL.");

            return new SyncShareCodeData(
                SyncKeyFormat.Decode(document.Key),
                document.Scope,
                noteIds.Distinct().ToArray(),
                NormalizeProfileName(document.ProfileName),
                document.Transport,
                serverUrl,
                document.Tag);
        }
        catch (JsonException ex)
        {
            throw new FormatException("The profile code is not valid.", ex);
        }
    }

    private static string ToBase64Url(byte[] bytes) => Convert.ToBase64String(bytes)
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string value)
    {
        var normalized = value.Replace('-', '+').Replace('_', '/');
        normalized = normalized.PadRight(normalized.Length + (4 - normalized.Length % 4) % 4, '=');
        return Convert.FromBase64String(normalized);
    }

    private static string? NormalizeProfileName(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized[..Math.Min(normalized.Length, MaxProfileNameLength)];
    }

    private static string? NormalizeServerUrl(string? value)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized)) return null;
        if (normalized.Length > MaxServerUrlLength ||
            !Uri.TryCreate(normalized, UriKind.Absolute, out var uri) ||
            (uri.Scheme is not "http" and not "https") ||
            // usuario@ delante del host lo disfraza (https://host-bueno.com@atacante.test/); un código legítimo nunca lo lleva.
            uri.UserInfo.Length > 0)
            throw new FormatException("The profile code contains an invalid server URL.");
        return uri.ToString();
    }

    private sealed class SyncShareCodeDocument
    {
        public int Version { get; set; }
        public string Key { get; set; } = string.Empty;
        public SyncScopeKind Scope { get; set; }
        public Guid[] NoteIds { get; set; } = Array.Empty<Guid>();
        public string? Tag { get; set; }
        public string? ProfileName { get; set; }
        public SyncTransportKind? Transport { get; set; }
        public string? ServerUrl { get; set; }
    }
}

public static class SyncEnvelopeCodec
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false
    };

    public static SyncEnvelope CreateNote(Note note, byte[] key, string deviceId)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new SyncNotePayload
        {
            Id = note.Id,
            Text = note.Text,
            Color = note.Color,
            CreatedAt = note.CreatedAt,
            UpdatedAt = note.UpdatedAt,
            State = note.State,
            ScreenOrigin = note.ScreenOrigin,
            Tags = note.Tags.ToArray(),
            IsProtected = note.IsProtected,
            ProtectedContent = note.ProtectedContent,
            ProtectedTitle = ProtectedTitleRules.Visible(note),
            DockPosition = note.DockPosition,
            PinnedToTop = note.IsPinnedToTop,
            CompletedTasks = note.CompletedTasks,
            CompletedTasksDelay = note.CompletedTasks == CompletedTasksPolicy.DeleteAfterDelay ? note.CompletedTasksDelayMinutes : 0
        }, JsonOptions);

        try
        {
            using var cipher = new ContentCipher(key);
            var encrypted = cipher.Encrypt(Convert.ToBase64String(payload));
            return new SyncEnvelope
            {
                NoteId = note.Id,
                Tombstone = false,
                UpdatedAt = note.UpdatedAt,
                DeviceId = deviceId,
                CipherText = Convert.ToBase64String(encrypted.CipherText),
                Nonce = Convert.ToBase64String(encrypted.Nonce),
                Tag = Convert.ToBase64String(encrypted.Tag)
            };
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
        }
    }

    /// <summary>
    /// El aviso de borrado de una nota. Lleva cifrados con la clave del vínculo su id y su fecha: sin
    /// eso, cualquiera que pudiera escribir en el almacén (el servidor, el NAS, la cuenta WebDAV)
    /// fabricaba un borrado con una fecha futura y la nota desaparecía en todos los dispositivos. El
    /// formato no cambia: una versión anterior lo lee igual, porque de un borrado solo mira la
    /// cabecera. Ver <see cref="IsAuthenticTombstone"/>.
    /// </summary>
    public static SyncEnvelope CreateTombstone(SyncTombstone tombstone, byte[] key, string deviceId)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(
            new SyncTombstonePayload { Id = tombstone.NoteId, DeletedAt = tombstone.DeletedAt }, JsonOptions);
        using var cipher = new ContentCipher(key);
        var encrypted = cipher.Encrypt(Convert.ToBase64String(payload));
        return new SyncEnvelope
        {
            NoteId = tombstone.NoteId,
            Tombstone = true,
            UpdatedAt = tombstone.DeletedAt,
            DeviceId = deviceId,
            CipherText = Convert.ToBase64String(encrypted.CipherText),
            Nonce = Convert.ToBase64String(encrypted.Nonce),
            Tag = Convert.ToBase64String(encrypted.Tag),
        };
    }

    /// <summary>
    /// ¿Lo ha firmado alguien con la clave del vínculo? Solo si el contenido cifrado se descifra con
    /// ella y dice el mismo id y la misma fecha que la cabecera. Un borrado sin contenido cifrado (de
    /// una versión anterior a la 1.0) o con uno que no cuadra no es auténtico y se ignora.
    /// </summary>
    public static bool IsAuthenticTombstone(SyncEnvelope envelope, byte[] key)
    {
        if (!envelope.Tombstone || envelope.CipherText is null || envelope.Nonce is null || envelope.Tag is null)
            return false;

        try
        {
            using var cipher = new ContentCipher(key);
            var plainBase64 = cipher.Decrypt(new EncryptedContent(
                Convert.FromBase64String(envelope.CipherText),
                Convert.FromBase64String(envelope.Nonce),
                Convert.FromBase64String(envelope.Tag)));
            var payload = JsonSerializer.Deserialize<SyncTombstonePayload>(
                Convert.FromBase64String(plainBase64), JsonOptions);
            return payload is not null && payload.Id == envelope.NoteId && payload.DeletedAt == envelope.UpdatedAt;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or JsonException or ArgumentException)
        {
            return false;
        }
    }

    public static byte[] Serialize(SyncEnvelope envelope) => JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);

    public static SyncEnvelope Deserialize(byte[] bytes)
    {
        var envelope = JsonSerializer.Deserialize<SyncEnvelope>(bytes, JsonOptions)
            ?? throw new FormatException("The sync object is empty.");
        Validate(envelope);
        return envelope;
    }

    public static Note DecryptNote(SyncEnvelope envelope, byte[] key)
    {
        Validate(envelope);
        if (envelope.Tombstone || envelope.CipherText is null || envelope.Nonce is null || envelope.Tag is null)
            throw new FormatException("The sync object is not a note.");

        using var cipher = new ContentCipher(key);
        var plainBase64 = cipher.Decrypt(new EncryptedContent(
            Convert.FromBase64String(envelope.CipherText),
            Convert.FromBase64String(envelope.Nonce),
            Convert.FromBase64String(envelope.Tag)));
        var payload = JsonSerializer.Deserialize<SyncNotePayload>(
            Convert.FromBase64String(plainBase64), JsonOptions)
            ?? throw new FormatException("The encrypted sync note is empty.");

        if (payload.Id != envelope.NoteId || payload.UpdatedAt != envelope.UpdatedAt)
            throw new FormatException("The sync note metadata does not match its encrypted content.");
        if (payload.IsProtected && payload.ProtectedContent is null)
            throw new FormatException("The protected sync note is missing its encrypted content.");

        // A policy 3 without a valid delay reads as Default (never «delete now»); the delay of any other policy is dropped.
        var resolvedPolicy = CompletedTasksPolicyRules.Resolve(payload.CompletedTasks, payload.CompletedTasksDelay);

        return new Note
        {
            Id = payload.Id,
            Text = payload.Text,
            Color = payload.Color,
            CreatedAt = payload.CreatedAt,
            UpdatedAt = payload.UpdatedAt,
            State = payload.State,
            ScreenOrigin = payload.ScreenOrigin,
            Tags = payload.Tags ?? Array.Empty<string>(),
            IsProtected = payload.IsProtected,
            ProtectedContent = payload.ProtectedContent,
            ProtectedTitle = payload.IsProtected ? ProtectedTitleRules.Normalize(payload.ProtectedTitle) : null,
            DockPosition = payload.DockPosition,
            IsPinnedToTop = payload.PinnedToTop,
            CompletedTasks = resolvedPolicy.Policy,
            CompletedTasksDelayMinutes = resolvedPolicy.Minutes,
            IsUnlocked = !payload.IsProtected
        };
    }

    private static void Validate(SyncEnvelope envelope)
    {
        if (envelope.Format > SyncCompatibility.CurrentFormat)
            throw new UnsupportedFormatException(envelope);
        if (!SyncCompatibility.IsSupported(envelope.Format))
            throw new FormatException(SyncCompatibility.UnsupportedFormatMessage(envelope.Format));

        if (envelope.NoteId == Guid.Empty ||
            string.IsNullOrWhiteSpace(envelope.DeviceId) || envelope.UpdatedAt == default)
            throw new FormatException("The sync object is incomplete.");

        if (!envelope.Tombstone &&
            (envelope.CipherText is null || envelope.Nonce is null || envelope.Tag is null))
            throw new FormatException("A note sync object is missing encrypted content.");
    }

    private sealed class SyncTombstonePayload
    {
        public Guid Id { get; set; }
        public DateTimeOffset DeletedAt { get; set; }
    }

    private sealed class SyncNotePayload
    {
        public Guid Id { get; set; }
        public string Text { get; set; } = string.Empty;
        public string Color { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }
        public NoteState State { get; set; }
        public string ScreenOrigin { get; set; } = string.Empty;
        public string[]? Tags { get; set; }
        public bool IsProtected { get; set; }
        public ProtectedNoteContent? ProtectedContent { get; set; }
        public string? ProtectedTitle { get; set; }
        public double? DockPosition { get; set; }
        /// <summary>Opcional: solo se escribe si es cierto, así que el contenido de una nota no fijada es idéntico al de antes y una versión
        /// anterior (que no lo conoce) lo ignora. Ausente = no fijada.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool PinnedToTop { get; set; }
        /// <summary>Opcional, como <see cref="PinnedToTop"/>: solo se escribe si no es Default (0), así que el contenido de una nota sin el ajuste es
        /// idéntico al de antes y una versión anterior lo ignora. Ausente = Default.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        [System.Text.Json.Serialization.JsonConverter(typeof(LenientCompletedTasksConverter))]
        public CompletedTasksPolicy CompletedTasks { get; set; }
        /// <summary>Opcional: minutos del plazo propio de la nota, solo escrito con la política 3 (<see cref="CompletedTasksPolicy.DeleteAfterDelay"/>). Ausente = 0.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        [System.Text.Json.Serialization.JsonConverter(typeof(LenientIntConverter))]
        public int CompletedTasksDelay { get; set; }
    }
}

/// <summary>
/// Reads an integer the way the Kotlin client does (<c>toIntOrNull</c> on the text of the value): a number, or a number written as text, that fits an int; anything else
/// (out of range, decimal, null, an object) reads as 0 instead of failing the whole note. A malformed rule field must neither make the note unreadable nor, worse, mean
/// something: 0 is «no rule» for both fields.
/// </summary>
internal sealed class LenientIntConverter : System.Text.Json.Serialization.JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        int value = 0;
        if (reader.TokenType == JsonTokenType.Number) reader.TryGetInt32(out value);
        else if (reader.TokenType == JsonTokenType.String) int.TryParse(reader.GetString()?.Trim(), System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out value);
        reader.Skip();   // a value that is not a number (an object or a list) is passed over whole
        return value;
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
}

/// <summary>The same tolerance for the policy number of a note (<see cref="CompletedTasksPolicy"/>); an unknown number is dealt with later by <see cref="CompletedTasksPolicyRules.Resolve"/>.</summary>
internal sealed class LenientCompletedTasksConverter : System.Text.Json.Serialization.JsonConverter<CompletedTasksPolicy>
{
    private static readonly LenientIntConverter Ints = new();

    public override CompletedTasksPolicy Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        (CompletedTasksPolicy)Ints.Read(ref reader, typeof(int), options);

    public override void Write(Utf8JsonWriter writer, CompletedTasksPolicy value, JsonSerializerOptions options) => writer.WriteNumberValue((int)value);
}

public interface ISyncTransport
{
    IReadOnlyList<SyncRemoteObject> ReadAll();

    /// <summary>
    /// Ids de objetos que SÍ existen en el almacén pero que la última <see cref="ReadAll"/> no pudo leer (p. ej. WebDAV por encima del tope de
    /// respuesta). Quien sincroniza los deja en paz: tratarlos como «no existe» subiría encima la copia local y pisaría lo de otro dispositivo.
    /// </summary>
    IReadOnlyCollection<Guid> UnreadableIds => Array.Empty<Guid>();

    void Write(SyncEnvelope envelope);
    void Delete(Guid noteId);
}

/// <summary>
/// A store that can also keep the look document (docs/specs/2026-11-01-sync-look-design.md): one sealed blob of at most <see cref="MaxBytes"/>
/// that lives in the root of the store, next to the objects and never among them, so versions that do not know it never list it.
/// </summary>
public interface ILookStore
{
    const int MaxBytes = 64 * 1024;

    /// <summary>The sealed document, or <c>null</c> if there is none (or it is over the cap).</summary>
    byte[]? ReadLook();

    void WriteLook(byte[] sealedLook);
}
