using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace Aldune.Core;

public sealed record ProtectedSaveResult(bool Saved, ProtectedNoteContent? Content);

public sealed partial class NotesRepository
{
    // No manual "permanently delete" action exists in the UI — trash empties itself after this
    // many days instead. Based on UpdatedAt (there's no dedicated "trashed at" column, and adding
    // one would need a schema migration this app doesn't have yet — see PurgeExpiredTrash).
    public const int DefaultTrashRetentionDays = 30;

    private readonly NotesDatabase _database;
    private readonly ContentCipher _cipher;

    public NotesRepository(NotesDatabase database, ContentCipher cipher)
    {
        _database = database;
        _cipher = cipher;
    }

    public Note Create(string initialText, string color, string screenOrigin)
    {
        var now = DateTimeOffset.UtcNow;
        var note = new Note
        {
            Id = Guid.NewGuid(),
            Text = initialText,
            Color = color,
            CreatedAt = now,
            UpdatedAt = now,
            State = NoteState.Active,
            ScreenOrigin = screenOrigin
        };

        var encrypted = _cipher.Encrypt(note.Text);
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Note (Id, EncryptedText, Nonce, Tag, Color, CreatedAt, UpdatedAt, State, ScreenOrigin)
            VALUES ($id, $text, $nonce, $tag, $color, $createdAt, $updatedAt, $state, $screenOrigin);
            """;
        command.Parameters.AddWithValue("$id", note.Id.ToString());
        command.Parameters.AddWithValue("$text", encrypted.CipherText);
        command.Parameters.AddWithValue("$nonce", encrypted.Nonce);
        command.Parameters.AddWithValue("$tag", encrypted.Tag);
        command.Parameters.AddWithValue("$color", note.Color);
        command.Parameters.AddWithValue("$createdAt", note.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("$updatedAt", note.UpdatedAt.ToString("O"));
        command.Parameters.AddWithValue("$state", note.State.ToString());
        command.Parameters.AddWithValue("$screenOrigin", note.ScreenOrigin);
        command.ExecuteNonQuery();

        return note;
    }

    /// <summary>
    /// Las notas de un estado, en el orden del mazo: primero el orden manual del usuario
    /// (<c>NoteOrder</c>, ver <see cref="MoveNote"/>) y, para las que aún no lo tienen, por fecha de
    /// creación como siempre. El <c>LEFT JOIN</c> con <c>COALESCE</c> es lo que deja convivir a las
    /// dos sin tener que numerar nada por adelantado.
    /// </summary>
    public IReadOnlyList<Note> GetByState(NoteState state)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT n.Id, n.EncryptedText, n.Nonce, n.Tag, n.Color, n.CreatedAt, n.UpdatedAt, n.State, n.ScreenOrigin
            , n.IsProtected, n.ProtectionSalt, n.ProtectionCipherText, n.ProtectionNonce, n.ProtectionTag, n.ProtectedTitle, n.PinnedToTop, n.CompletedTasks, n.CompletedTasksDelay
            , o.Position AS DockPosition
            FROM Note n LEFT JOIN NoteOrder o ON o.NoteId = n.Id
            WHERE n.State = $state
            ORDER BY n.PinnedToTop DESC, COALESCE(o.Position, 1e18), n.CreatedAt;
            """;
        command.Parameters.AddWithValue("$state", state.ToString());

        var results = new List<Note>();
        using var reader = command.ExecuteReader();
        Exception? failure = null;
        while (reader.Read())
        {
            if (TryReadNote(reader, ref failure) is { } note) results.Add(note);
        }
        ThrowIfNothingReadable(results.Count, failure);
        HydrateTags(results);
        return results;
    }

    /// <summary>
    /// Una huella barata de "algo cambió en las notas": por estado, cuántas hay, la última modificación y cuántas protegidas. No lee ni descifra
    /// ningún texto, así que se puede preguntar cada pocos segundos (la copia automática la usa para saber cuándo volver a escribir).
    /// </summary>
    public string ChangeStamp()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT State, COUNT(*), MAX(UpdatedAt), SUM(IsProtected) FROM Note GROUP BY State ORDER BY State;";
        var parts = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            parts.Add($"{reader.GetString(0)}:{reader.GetInt64(1)}:{(reader.IsDBNull(2) ? "" : reader.GetValue(2))}:{(reader.IsDBNull(3) ? 0 : reader.GetInt64(3))}");
        return string.Join("|", parts);
    }

    /// <summary>Todas las notas actuales, incluidos archivadas y papelera, para exportación/sync.</summary>
    public IReadOnlyList<Note> GetAllForSync()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT n.Id, n.EncryptedText, n.Nonce, n.Tag, n.Color, n.CreatedAt, n.UpdatedAt, n.State, n.ScreenOrigin
            , n.IsProtected, n.ProtectionSalt, n.ProtectionCipherText, n.ProtectionNonce, n.ProtectionTag, n.ProtectedTitle, n.PinnedToTop, n.CompletedTasks, n.CompletedTasksDelay
            , o.Position AS DockPosition
            FROM Note n LEFT JOIN NoteOrder o ON o.NoteId = n.Id ORDER BY n.CreatedAt;
            """;

        var results = new List<Note>();
        using var reader = command.ExecuteReader();
        Exception? failure = null;
        while (reader.Read()) { if (TryReadNote(reader, ref failure) is { } note) results.Add(note); }
        ThrowIfNothingReadable(results.Count, failure);
        HydrateTags(results);
        return results;
    }

    /// <summary>The user's own tag order (<see cref="AppSettings.TagOrder"/>), set by the app; empty = alphabetical.</summary>
    public IReadOnlyList<string> CustomTagOrder { get; set; } = [];

    public IReadOnlyList<string> GetAllTags()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Name FROM Tag ORDER BY Name COLLATE NOCASE;";
        using var reader = command.ExecuteReader();
        var result = new List<string>();
        while (reader.Read()) result.Add((string)reader["Name"]);
        return CustomTagOrder.Count == 0 ? result : TagOrder.Apply(result, CustomTagOrder);
    }

    public bool CreateTag(string name)
    {
        var normalized = name.Trim();
        if (normalized.Length == 0) return false;

        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO Tag (Id, Name) VALUES ($id, $name);";
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString());
        command.Parameters.AddWithValue("$name", normalized);
        return command.ExecuteNonQuery() > 0;
    }

    /// <summary>
    /// Renames a tag on every note that carries it. If another tag already has the new name the two are merged (a note that had both keeps one).
    /// The notes are stamped as changed, so the sync carries the new name. False when the name is empty or the tag does not exist.
    /// </summary>
    public bool RenameTag(string from, string to)
    {
        var oldName = from.Trim();
        var newName = to.Trim();
        if (oldName.Length == 0 || newName.Length == 0) return false;

        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        string? oldId = Scalar(connection, transaction, "SELECT Id FROM Tag WHERE Name = $name COLLATE NOCASE;", oldName);
        if (oldId is null) return false;
        string? otherId = Scalar(connection, transaction, "SELECT Id FROM Tag WHERE Name = $name COLLATE NOCASE;", newName);

        using (var stamp = connection.CreateCommand())
        {
            stamp.Transaction = transaction;
            stamp.CommandText = "UPDATE Note SET UpdatedAt = $now, SyncAuthorDeviceId = NULL WHERE Id IN (SELECT NoteId FROM NoteTag WHERE TagId = $old);";
            stamp.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            stamp.Parameters.AddWithValue("$old", oldId);
            stamp.ExecuteNonQuery();
        }

        using (var change = connection.CreateCommand())
        {
            change.Transaction = transaction;
            if (otherId is not null && otherId != oldId)
            {
                change.CommandText = """
                    INSERT OR IGNORE INTO NoteTag (NoteId, TagId) SELECT NoteId, $other FROM NoteTag WHERE TagId = $old;
                    DELETE FROM NoteTag WHERE TagId = $old;
                    DELETE FROM Tag WHERE Id = $old;
                    """;
                change.Parameters.AddWithValue("$other", otherId);
            }
            else
            {
                // Only the spelling changes (or just the case): the same tag row keeps its notes.
                change.CommandText = "UPDATE Tag SET Name = $name WHERE Id = $old;";
                change.Parameters.AddWithValue("$name", newName);
            }
            change.Parameters.AddWithValue("$old", oldId);
            change.ExecuteNonQuery();
        }

        transaction.Commit();
        return true;
    }

    private static string? Scalar(Microsoft.Data.Sqlite.SqliteConnection connection, Microsoft.Data.Sqlite.SqliteTransaction transaction, string sql, string name)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.AddWithValue("$name", name);
        return command.ExecuteScalar() as string;
    }

    /// <summary>
    /// Deletes a tag together with the notes that carry it: the active and archived ones go to the trash (where they can be
    /// restored, without the tag); the ones already there are left alone. Returns how many notes were trashed.
    /// </summary>
    public int DeleteTagAndNotes(string name)
    {
        var notes = GetByTag(name, NoteState.Active).Concat(GetByTag(name, NoteState.Archived)).ToList();
        foreach (var note in notes) SetState(note.Id, NoteState.Trashed);
        DeleteTag(name);
        return notes.Count;
    }

    public bool DeleteTag(string name)
    {
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var deleteLinks = connection.CreateCommand();
        deleteLinks.Transaction = transaction;
        // Las notas que la llevaban cambian: se les actualiza la fecha para que la sincronización
        // lleve el cambio al resto de dispositivos (si no, allí conservaban la etiqueta borrada).
        deleteLinks.CommandText = """
            UPDATE Note SET UpdatedAt = $now, SyncAuthorDeviceId = NULL
            WHERE Id IN (SELECT NoteId FROM NoteTag
                         WHERE TagId IN (SELECT Id FROM Tag WHERE Name = $name COLLATE NOCASE));
            DELETE FROM NoteTag
            WHERE TagId IN (SELECT Id FROM Tag WHERE Name = $name COLLATE NOCASE);
            """;
        deleteLinks.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
        deleteLinks.Parameters.AddWithValue("$name", name.Trim());
        deleteLinks.ExecuteNonQuery();

        using var deleteTag = connection.CreateCommand();
        deleteTag.Transaction = transaction;
        deleteTag.CommandText = "DELETE FROM Tag WHERE Name = $name COLLATE NOCASE;";
        deleteTag.Parameters.AddWithValue("$name", name.Trim());
        bool deleted = deleteTag.ExecuteNonQuery() > 0;
        transaction.Commit();
        return deleted;
    }

    /// <summary>
    /// Las etiquetas de una nota, cambiadas por el usuario: actualiza su fecha para que el cambio se
    /// sincronice. Antes no lo hacía y cambiar solo las etiquetas nunca llegaba a los otros equipos.
    /// </summary>
    public void SetTags(Guid noteId, IEnumerable<string> tags)
    {
        var wanted = tags.ToList();
        var before = TagColors.Count == 0 ? null : TagNamesOf(noteId);
        SetTags(noteId, wanted, touch: true);
        if (before is null) return;

        // A tag that has a colour gives it to the note it is added to; with several new ones the last wins. Tags it already had change nothing,
        // so saving the same list again does not undo a colour picked by hand.
        string? colour = null;
        foreach (var name in wanted.Select(t => t.Trim()).Where(t => t.Length > 0))
            if (!before.Contains(name) && TagColors.TryGetValue(name, out var c)) colour = c;
        if (colour is not null) SetColor(noteId, colour);
    }

    /// <summary>The colour each tag gives its notes (<see cref="AppSettings.TagColors"/>), set by the app; names compare ignoring case.</summary>
    public IReadOnlyDictionary<string, string> TagColors
    {
        get => _tagColors;
        set => _tagColors = new Dictionary<string, string>(value, StringComparer.OrdinalIgnoreCase);
    }
    private Dictionary<string, string> _tagColors = new(StringComparer.OrdinalIgnoreCase);

    private HashSet<string> TagNamesOf(Guid noteId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT t.Name FROM Tag t JOIN NoteTag nt ON nt.TagId = t.Id WHERE nt.NoteId = $id;";
        command.Parameters.AddWithValue("$id", noteId.ToString());
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var reader = command.ExecuteReader();
        while (reader.Read()) names.Add(reader.GetString(0));
        return names;
    }

    /// <summary>Paints every active and archived note that carries <paramref name="tag"/> with <paramref name="color"/> (the notes' own colour:
    /// it syncs like any colour change). Trashed notes are left as they are.</summary>
    public void ApplyTagColor(string tag, string color)
    {
        foreach (var state in new[] { NoteState.Active, NoteState.Archived })
            foreach (var note in GetByTag(tag, state))
                SetColor(note.Id, color);
    }

    /// <summary>
    /// <paramref name="touch"/> es false al aplicar una nota que llega por sincronización: esa nota ya
    /// trae su fecha, y cambiarla haría que los dispositivos se la pasaran de uno a otro sin fin.
    /// </summary>
    private void SetTags(Guid noteId, IEnumerable<string> tags, bool touch)
    {
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        ReplaceTags(connection, transaction, noteId, tags, touch);
        transaction.Commit();
    }

    /// <summary>The body of <see cref="SetTags"/> on a connection and transaction the caller owns, so a bigger write (a synced note) can include it.</summary>
    private static void ReplaceTags(SqliteConnection connection, SqliteTransaction transaction, Guid noteId, IEnumerable<string> tags, bool touch)
    {
        var normalized = tags
            .Select(tag => tag.Trim())
            .Where(tag => tag.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(20)
            .ToList();

        using (var delete = connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM NoteTag WHERE NoteId = $noteId;";
            delete.Parameters.AddWithValue("$noteId", noteId.ToString());
            delete.ExecuteNonQuery();
        }

        foreach (var name in normalized)
        {
            using var add = connection.CreateCommand();
            add.Transaction = transaction;
            add.CommandText = """
                INSERT OR IGNORE INTO Tag (Id, Name) VALUES ($tagId, $name);
                INSERT OR IGNORE INTO NoteTag (NoteId, TagId)
                SELECT $noteId, Id FROM Tag WHERE Name = $name COLLATE NOCASE;
                """;
            add.Parameters.AddWithValue("$tagId", Guid.NewGuid().ToString());
            add.Parameters.AddWithValue("$name", name);
            add.Parameters.AddWithValue("$noteId", noteId.ToString());
            add.ExecuteNonQuery();
        }

        if (touch)
        {
            using var stamp = connection.CreateCommand();
            stamp.Transaction = transaction;
            stamp.CommandText = "UPDATE Note SET UpdatedAt = $now, SyncAuthorDeviceId = NULL WHERE Id = $noteId;";
            stamp.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            stamp.Parameters.AddWithValue("$noteId", noteId.ToString());
            stamp.ExecuteNonQuery();
        }

        // Sin limpiar las etiquetas que se quedan sin notas: se crean y se borran en el gestor, y una
        // creada para usarla más adelante desaparecía en cuanto se guardaban las de cualquier nota.
    }

    public IReadOnlyList<Note> GetByTag(string tag, NoteState state)
    {
        var notes = new List<Note>();
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT n.Id, n.EncryptedText, n.Nonce, n.Tag, n.Color, n.CreatedAt, n.UpdatedAt, n.State, n.ScreenOrigin
            , n.IsProtected, n.ProtectionSalt, n.ProtectionCipherText, n.ProtectionNonce, n.ProtectionTag, n.ProtectedTitle, n.PinnedToTop, n.CompletedTasks, n.CompletedTasksDelay
            , o.Position AS DockPosition
            FROM Note n
            JOIN NoteTag nt ON nt.NoteId = n.Id
            JOIN Tag t ON t.Id = nt.TagId
            LEFT JOIN NoteOrder o ON o.NoteId = n.Id
            WHERE n.State = $state AND t.Name = $tag COLLATE NOCASE
            ORDER BY n.PinnedToTop DESC, COALESCE(o.Position, 1e18), n.CreatedAt;
            """;
        command.Parameters.AddWithValue("$state", state.ToString());
        command.Parameters.AddWithValue("$tag", tag);
        using var reader = command.ExecuteReader();
        Exception? failure = null;
        while (reader.Read()) { if (TryReadNote(reader, ref failure) is { } note) notes.Add(note); }
        ThrowIfNothingReadable(notes.Count, failure);
        HydrateTags(notes);
        return notes;
    }

    private void HydrateTags(IReadOnlyList<Note> notes)
    {
        if (notes.Count == 0) return;
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT nt.NoteId, t.Name FROM NoteTag nt JOIN Tag t ON t.Id = nt.TagId;";
        var byId = notes.ToDictionary(note => note.Id, _ => new List<string>());
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (byId.TryGetValue(Guid.Parse((string)reader["NoteId"]), out var tags))
                tags.Add((string)reader["Name"]);
        }
        foreach (var note in notes) note.Tags = byId[note.Id];
    }

    /// <summary>Autor de la versión actual de las notas que llegaron por sincronización y no se han
    /// vuelto a editar aquí. Las que faltan son de este dispositivo.</summary>
    public IReadOnlyDictionary<Guid, string> GetSyncAuthors()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, SyncAuthorDeviceId FROM Note WHERE SyncAuthorDeviceId IS NOT NULL;";
        using var reader = command.ExecuteReader();
        var results = new Dictionary<Guid, string>();
        while (reader.Read()) results[Guid.Parse(reader.GetString(0))] = reader.GetString(1);
        return results;
    }

    /// <summary>Última versión común con el almacén de cada nota (ver la tabla <c>SyncBase</c>).</summary>
    public IReadOnlyDictionary<Guid, SyncBaseVersion> GetSyncBases(string profileKey = "")
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT NoteId, UpdatedAt, DeviceId FROM SyncBase WHERE ProfileKey = $profile;";
        command.Parameters.AddWithValue("$profile", profileKey);
        using var reader = command.ExecuteReader();
        var results = new Dictionary<Guid, SyncBaseVersion>();
        while (reader.Read())
            results[Guid.Parse(reader.GetString(0))] = new SyncBaseVersion(ParseDate(reader["UpdatedAt"]), reader.GetString(2));
        return results;
    }

    // A restore can fork the history under the same device id. Check what another profile actually settled.
    internal bool OtherProfileHasVersion(string profileKey, SyncEnvelope local, SyncEnvelope remote)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT UpdatedAt, DeviceId FROM SyncBase WHERE NoteId = $id AND ProfileKey <> $profile;";
        command.Parameters.AddWithValue("$id", local.NoteId.ToString());
        command.Parameters.AddWithValue("$profile", profileKey);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var version = new SyncBaseVersion(ParseDate(reader["UpdatedAt"]), reader.GetString(1));
            if (version.Matches(local) || version.Matches(remote)) return true;
        }
        return false;
    }

    /// <summary>La base de una sola nota, sin leer las de todas (la señal de sincronización la pide en
    /// cada autoguardado). Con varios perfiles que la tienen vale la más antigua: si alguno va por detrás, la nota
    /// no se da por sincronizada.</summary>
    public SyncBaseVersion? GetSyncBase(Guid noteId, IReadOnlyCollection<string>? profileKeys = null)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        // Con claves, solo cuentan las bases de esos perfiles (los activados que abarcan la nota): las de uno apagado no se refrescan y
        // dejarían la señal en pendiente para siempre.
        string filter = "";
        int expected = 0;
        if (profileKeys is not null)
        {
            var distinct = profileKeys.Distinct().ToList();
            if (distinct.Count == 0) return null;
            expected = distinct.Count;
            var names = distinct.Select((key, i) => { command.Parameters.AddWithValue($"$k{i}", key); return $"$k{i}"; });
            filter = $" AND ProfileKey IN ({string.Join(",", names)})";
        }
        // Sin límite: con claves hay que saber cuántos perfiles tienen base, para que uno que abarca la nota y nunca la sincronizó cuente como atrasado.
        command.CommandText = $"SELECT UpdatedAt, DeviceId FROM SyncBase WHERE NoteId = $id{filter} ORDER BY UpdatedAt;";
        command.Parameters.AddWithValue("$id", noteId.ToString());
        using var reader = command.ExecuteReader();
        SyncBaseVersion? oldest = null;
        int rows = 0;
        while (reader.Read())
        {
            rows++;
            oldest ??= new SyncBaseVersion(ParseDate(reader["UpdatedAt"]), reader.GetString(1));
        }
        // Un perfil que abarca la nota y no tiene base la nunca sincronizó: va por detrás de los demás, así que la nota no está al día.
        return profileKeys is not null && rows < expected ? null : oldest;
    }

    /// <summary>¿Está la nota en la cola de conflictos? Sin descifrar la cola: GetSyncConflicts descifra
    /// cada versión perdedora.</summary>
    public bool HasSyncConflict(Guid noteId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM SyncConflict WHERE NoteId = $id LIMIT 1;";
        command.Parameters.AddWithValue("$id", noteId.ToString());
        return command.ExecuteScalar() is not null;
    }

    public void SetSyncBases(IEnumerable<KeyValuePair<Guid, SyncBaseVersion>> bases, string profileKey = "")
    {
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        foreach (var (noteId, version) in bases)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "INSERT OR REPLACE INTO SyncBase (ProfileKey, NoteId, UpdatedAt, DeviceId) VALUES ($profile, $id, $updatedAt, $deviceId);";
            command.Parameters.AddWithValue("$profile", profileKey);
            command.Parameters.AddWithValue("$id", noteId.ToString());
            command.Parameters.AddWithValue("$updatedAt", version.UpdatedAt.ToString("O"));
            command.Parameters.AddWithValue("$deviceId", version.DeviceId);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>Longest note text (UTF-8 bytes) for which the agreed version is kept as a merge base; bigger notes keep the plain conflict flow.</summary>
    public const int SyncBaseNoteMaxTextBytes = 262144;

    /// <summary>The content of the last agreed version of each note for a profile (table <c>SyncBaseNote</c>), the base of the three-way merge.</summary>
    public IReadOnlyDictionary<Guid, Note> GetSyncBaseNotes(string profileKey = "")
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT NoteId, EncryptedNote, Nonce, Tag FROM SyncBaseNote WHERE ProfileKey = $profile;";
        command.Parameters.AddWithValue("$profile", profileKey);
        using var reader = command.ExecuteReader();
        var results = new Dictionary<Guid, Note>();
        while (reader.Read())
        {
            try
            {
                var json = _cipher.Decrypt(new EncryptedContent((byte[])reader["EncryptedNote"], (byte[])reader["Nonce"], (byte[])reader["Tag"]));
                if (JsonSerializer.Deserialize<Note>(json) is { } note) results[Guid.Parse(reader.GetString(0))] = note;
            }
            catch (Exception ex) when (ex is JsonException or System.Security.Cryptography.CryptographicException)
            {
                // An unreadable snapshot only means "no base": the note falls back to the conflict flow.
            }
        }
        return results;
    }

    /// <summary>Which version (its date) each stored snapshot is, without decrypting them.</summary>
    public IReadOnlyDictionary<Guid, DateTimeOffset> GetSyncBaseNoteStamps(string profileKey = "")
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT NoteId, UpdatedAt FROM SyncBaseNote WHERE ProfileKey = $profile;";
        command.Parameters.AddWithValue("$profile", profileKey);
        using var reader = command.ExecuteReader();
        var results = new Dictionary<Guid, DateTimeOffset>();
        while (reader.Read()) results[Guid.Parse(reader.GetString(0))] = ParseDate(reader["UpdatedAt"]);
        return results;
    }

    /// <summary>One snapshot, or null when there is none (or it cannot be read).</summary>
    public Note? GetSyncBaseNote(Guid noteId, string profileKey = "")
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EncryptedNote, Nonce, Tag FROM SyncBaseNote WHERE ProfileKey = $profile AND NoteId = $id;";
        command.Parameters.AddWithValue("$profile", profileKey);
        command.Parameters.AddWithValue("$id", noteId.ToString());
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        try
        {
            var json = _cipher.Decrypt(new EncryptedContent((byte[])reader["EncryptedNote"], (byte[])reader["Nonce"], (byte[])reader["Tag"]));
            return JsonSerializer.Deserialize<Note>(json);
        }
        catch (Exception ex) when (ex is JsonException or System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Stores the agreed content of notes as merge bases. Protected notes and texts over <see cref="SyncBaseNoteMaxTextBytes"/> are skipped (and any old snapshot of theirs dropped).</summary>
    public void SetSyncBaseNotes(IEnumerable<KeyValuePair<Guid, Note>> notes, string profileKey = "")
    {
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        foreach (var (noteId, note) in notes)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.Parameters.AddWithValue("$profile", profileKey);
            command.Parameters.AddWithValue("$id", noteId.ToString());
            if (note.IsProtected || System.Text.Encoding.UTF8.GetByteCount(note.Text) > SyncBaseNoteMaxTextBytes)
            {
                command.CommandText = "DELETE FROM SyncBaseNote WHERE ProfileKey = $profile AND NoteId = $id;";
            }
            else
            {
                var encrypted = _cipher.Encrypt(JsonSerializer.Serialize(note));
                command.CommandText = "INSERT OR REPLACE INTO SyncBaseNote (ProfileKey, NoteId, UpdatedAt, EncryptedNote, Nonce, Tag) VALUES ($profile, $id, $updatedAt, $note, $nonce, $tag);";
                command.Parameters.AddWithValue("$updatedAt", note.UpdatedAt.ToString("O"));
                command.Parameters.AddWithValue("$note", encrypted.CipherText);
                command.Parameters.AddWithValue("$nonce", encrypted.Nonce);
                command.Parameters.AddWithValue("$tag", encrypted.Tag);
            }
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public IReadOnlyList<SyncTombstone> GetSyncTombstones()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT NoteId, DeletedAt, DeviceId FROM SyncTombstone;";

        var results = new List<SyncTombstone>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new SyncTombstone(
                Guid.Parse((string)reader["NoteId"]),
                DateTimeOffset.Parse((string)reader["DeletedAt"],
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind),
                (string)reader["DeviceId"]));
        }
        return results;
    }

    public IReadOnlyList<SyncConflict> GetSyncConflicts()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, NoteId, OccurredAt, WinnerUpdatedAt, WinnerDeviceId,
                   LosingUpdatedAt, LosingDeviceId, LosingTombstone,
                   EncryptedNote, NoteNonce, NoteTag, ProfileKey
            FROM SyncConflict ORDER BY OccurredAt DESC;
            """;

        var results = new List<SyncConflict>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            Note? losingNote = null;
            if (reader["EncryptedNote"] is byte[] encrypted &&
                reader["NoteNonce"] is byte[] nonce &&
                reader["NoteTag"] is byte[] tag)
            {
                var json = _cipher.Decrypt(new EncryptedContent(encrypted, nonce, tag));
                losingNote = JsonSerializer.Deserialize<Note>(json);
            }

            results.Add(new SyncConflict(
                Guid.Parse((string)reader["Id"]),
                Guid.Parse((string)reader["NoteId"]),
                ParseDate(reader["OccurredAt"]),
                new SyncConflictVersion(ParseDate(reader["WinnerUpdatedAt"]),
                    (string)reader["WinnerDeviceId"], false, null),
                new SyncConflictVersion(ParseDate(reader["LosingUpdatedAt"]),
                    (string)reader["LosingDeviceId"], Convert.ToInt32(reader["LosingTombstone"]) != 0,
                    losingNote),
                (string)reader["ProfileKey"]));
        }

        return results;
    }

    /// <summary>
    /// Stores the losing side of a conflict. There is one row per note and profile (no schema change), so a second unreviewed conflict
    /// replaces the first; before that happens the first loser's text goes to the version history, where it stays recoverable. The limit:
    /// only the text survives (not colour, tags or the other fields), the history is capped at <see cref="NoteVersionRules.MaxVersions"/>,
    /// and a protected loser is not copied (the history never holds protected text).
    /// </summary>
    public void SaveSyncConflict(SyncConflict conflict)
    {
        KeepReplacedConflictText(conflict);
        EncryptedContent? encryptedNote = null;
        if (conflict.Losing.Note is not null)
        {
            var json = JsonSerializer.Serialize(conflict.Losing.Note);
            encryptedNote = _cipher.Encrypt(json);
        }

        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM SyncConflict WHERE NoteId = $noteId AND ProfileKey = $profile;
            INSERT OR REPLACE INTO SyncConflict
                (Id, NoteId, OccurredAt, WinnerUpdatedAt, WinnerDeviceId,
                 LosingUpdatedAt, LosingDeviceId, LosingTombstone,
                 EncryptedNote, NoteNonce, NoteTag, ProfileKey)
            VALUES ($id, $noteId, $occurredAt, $winnerUpdatedAt, $winnerDeviceId,
                    $losingUpdatedAt, $losingDeviceId, $losingTombstone,
                    $encryptedNote, $noteNonce, $noteTag, $profile);
            """;
        command.Parameters.AddWithValue("$profile", conflict.ProfileKey);
        command.Parameters.AddWithValue("$id", conflict.Id.ToString());
        command.Parameters.AddWithValue("$noteId", conflict.NoteId.ToString());
        command.Parameters.AddWithValue("$occurredAt", conflict.OccurredAt.ToString("O"));
        command.Parameters.AddWithValue("$winnerUpdatedAt", conflict.Winner.UpdatedAt.ToString("O"));
        command.Parameters.AddWithValue("$winnerDeviceId", conflict.Winner.DeviceId);
        command.Parameters.AddWithValue("$losingUpdatedAt", conflict.Losing.UpdatedAt.ToString("O"));
        command.Parameters.AddWithValue("$losingDeviceId", conflict.Losing.DeviceId);
        command.Parameters.AddWithValue("$losingTombstone", conflict.Losing.Tombstone ? 1 : 0);
        command.Parameters.AddWithValue("$encryptedNote", (object?)encryptedNote?.CipherText ?? DBNull.Value);
        command.Parameters.AddWithValue("$noteNonce", (object?)encryptedNote?.Nonce ?? DBNull.Value);
        command.Parameters.AddWithValue("$noteTag", (object?)encryptedNote?.Tag ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    private void KeepReplacedConflictText(SyncConflict incoming)
    {
        var previous = GetSyncConflicts().FirstOrDefault(c => c.NoteId == incoming.NoteId && c.ProfileKey == incoming.ProfileKey);
        // The same conflict saved again by a later pass is not a loss.
        if (previous?.Losing.Note is not { IsProtected: false } lost || previous.Losing.UpdatedAt == incoming.Losing.UpdatedAt) return;
        if (GetById(incoming.NoteId) is not { IsProtected: false }) return;
        InsertVersion(incoming.NoteId, lost.Text, DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// Olvida las bases de un perfil de sync borrado. Sin esto, <see cref="GetSyncBase"/> seguía tomando su base antigua como «la más
    /// atrasada» y la señal de sync de esas notas se quedaba en pendiente para siempre. Los conflictos NO se tocan: cada uno guarda la
    /// única copia de la versión que perdió, y borrarlos sin que el usuario los haya visto destruiría ese texto.
    /// </summary>
    public void DeleteSyncProfile(string profileKey)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM SyncBase WHERE ProfileKey = $profile; DELETE FROM SyncBaseNote WHERE ProfileKey = $profile;";
        command.Parameters.AddWithValue("$profile", profileKey);
        command.ExecuteNonQuery();
    }

    /// <summary>La base de datos migró en esta apertura la tabla SyncBase de antes de los perfiles (ver <see cref="SyncBaseMigration"/>).</summary>
    public bool LegacySyncBasesMigratedOnOpen => _database.LegacySyncBasesMigrated;

    /// <summary>Pasa las bases y los conflictos de una clave de perfil a otra (ver <see cref="SyncBaseMigration"/>).</summary>
    public void MoveSyncBases(string fromKey, string toKey)
    {
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        foreach (var table in new[] { "SyncBase", "SyncBaseNote", "SyncConflict" })
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"UPDATE OR IGNORE {table} SET ProfileKey = $to WHERE ProfileKey = $from;";
            command.Parameters.AddWithValue("$from", fromKey);
            command.Parameters.AddWithValue("$to", toKey);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public void DeleteSyncConflict(Guid conflictId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM SyncConflict WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", conflictId.ToString());
        command.ExecuteNonQuery();
    }

    /// <summary>Descarta todos los conflictos de golpe y devuelve cuántos había. Es la operación de
    /// "descartar todo" de la ventana de conflictos: vacía la cola de recuperación entera sin tocar
    /// las notas — en cada una sigue siendo la versión ganadora la que está activa.</summary>
    public int DeleteAllSyncConflicts()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM SyncConflict;";
        return command.ExecuteNonQuery();
    }

    public void SaveFileLink(NoteFileLink link)
    {
        var path = _cipher.Encrypt(link.Path);
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR REPLACE INTO NoteFileLink
                (NoteId, EncryptedPath, PathNonce, PathTag, SyncEnabled, KnownHash, KnownWriteTime, KnownTextHash)
            VALUES ($id, $path, $nonce, $tag, $sync, $hash, $writeTime, $textHash);
            """;
        command.Parameters.AddWithValue("$id", link.NoteId.ToString());
        command.Parameters.AddWithValue("$path", path.CipherText);
        command.Parameters.AddWithValue("$nonce", path.Nonce);
        command.Parameters.AddWithValue("$tag", path.Tag);
        command.Parameters.AddWithValue("$sync", link.SyncEnabled ? 1 : 0);
        command.Parameters.AddWithValue("$hash", (object?)link.KnownHash ?? DBNull.Value);
        command.Parameters.AddWithValue("$writeTime", (object?)link.KnownWriteTime?.ToString("O") ?? DBNull.Value);
        command.Parameters.AddWithValue("$textHash", (object?)link.KnownTextHash ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    // Actualizaciones parciales del vínculo para el hilo de fondo: un UPDATE solo de lo suyo y sobre una fila que
    // exista. Guardar el registro entero (SaveFileLink) desde una foto vieja pisaba "Sincronizar esta nota",
    // resucitaba un vínculo recién quitado o devolvía la ruta antigua (revisión final, I2).
    public void UpdateFileLinkKnownState(Guid noteId, string? hash, DateTimeOffset? writeTime, string? textHash)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE NoteFileLink SET KnownHash = $hash, KnownWriteTime = $writeTime, KnownTextHash = $textHash
            WHERE NoteId = $id;
            """;
        command.Parameters.AddWithValue("$id", noteId.ToString());
        command.Parameters.AddWithValue("$hash", (object?)hash ?? DBNull.Value);
        command.Parameters.AddWithValue("$writeTime", (object?)writeTime?.ToString("O") ?? DBNull.Value);
        command.Parameters.AddWithValue("$textHash", (object?)textHash ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    public void UpdateFileLinkKnownTextHash(Guid noteId, string? textHash)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE NoteFileLink SET KnownTextHash = $textHash WHERE NoteId = $id;";
        command.Parameters.AddWithValue("$id", noteId.ToString());
        command.Parameters.AddWithValue("$textHash", (object?)textHash ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    public void UpdateFileLinkPath(Guid noteId, string path)
    {
        var encrypted = _cipher.Encrypt(path);
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE NoteFileLink SET EncryptedPath = $path, PathNonce = $nonce, PathTag = $tag WHERE NoteId = $id;
            """;
        command.Parameters.AddWithValue("$id", noteId.ToString());
        command.Parameters.AddWithValue("$path", encrypted.CipherText);
        command.Parameters.AddWithValue("$nonce", encrypted.Nonce);
        command.Parameters.AddWithValue("$tag", encrypted.Tag);
        command.ExecuteNonQuery();
    }

    /// <summary>Si el usuario soltó el "siempre encima" de esta nota. Por defecto, no: toda nota va fijada.</summary>
    public bool IsUnpinned(Guid noteId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM NoteUnpinned WHERE NoteId = $id;";
        command.Parameters.AddWithValue("$id", noteId.ToString());
        return command.ExecuteScalar() is not null;
    }

    /// <summary>Recuerda (o olvida) que esta nota no va "siempre encima". No toca la nota ni su fecha, así que
    /// no cuenta como edición ni entra en la sync.</summary>
    public void SetUnpinned(Guid noteId, bool unpinned)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = unpinned
            ? "INSERT OR IGNORE INTO NoteUnpinned (NoteId) VALUES ($id);"
            : "DELETE FROM NoteUnpinned WHERE NoteId = $id;";
        command.Parameters.AddWithValue("$id", noteId.ToString());
        command.ExecuteNonQuery();
    }

    public NoteFileLink? GetFileLink(Guid noteId) => ReadFileLinks(noteId).FirstOrDefault();

    public IReadOnlyList<NoteFileLink> GetFileLinks() => ReadFileLinks(null);

    public void DeleteFileLink(Guid noteId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM NoteFileLink WHERE NoteId = $id;";
        command.Parameters.AddWithValue("$id", noteId.ToString());
        command.ExecuteNonQuery();
    }

    /// <summary>La nota vinculada a <paramref name="path"/>, comparando la ruta completa sin distinguir
    /// mayúsculas (Windows no las distingue). Recorre los vínculos porque las rutas van cifradas.</summary>
    public Guid? FindNoteByLinkedPath(string path)
    {
        var wanted = System.IO.Path.GetFullPath(path);
        return GetFileLinks().FirstOrDefault(link =>
            string.Equals(System.IO.Path.GetFullPath(link.Path), wanted, StringComparison.OrdinalIgnoreCase))?.NoteId;
    }

    /// <summary>Notas vinculadas que no entran en la sync. Sin descifrar nada: la sync lo pide en cada pasada.</summary>
    public IReadOnlySet<Guid> GetUnsyncedLinkedNoteIds()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT NoteId FROM NoteFileLink WHERE SyncEnabled = 0;";
        using var reader = command.ExecuteReader();
        var ids = new HashSet<Guid>();
        while (reader.Read()) ids.Add(Guid.Parse(reader.GetString(0)));
        return ids;
    }

    private List<NoteFileLink> ReadFileLinks(Guid? noteId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT NoteId, EncryptedPath, PathNonce, PathTag, SyncEnabled, KnownHash, KnownWriteTime, KnownTextHash
            FROM NoteFileLink
            """ + (noteId is null ? ";" : " WHERE NoteId = $id;");
        if (noteId is not null) command.Parameters.AddWithValue("$id", noteId.Value.ToString());
        using var reader = command.ExecuteReader();
        var links = new List<NoteFileLink>();
        while (reader.Read())
        {
            var path = _cipher.Decrypt(new EncryptedContent(
                (byte[])reader["EncryptedPath"], (byte[])reader["PathNonce"], (byte[])reader["PathTag"]));
            links.Add(new NoteFileLink(
                Guid.Parse(reader.GetString(0)),
                path,
                reader.GetInt64(4) != 0,
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : ParseDate(reader["KnownWriteTime"]),
                reader.IsDBNull(7) ? null : reader.GetString(7)));
        }
        return links;
    }

    private static DateTimeOffset ParseDate(object value) => DateTimeOffset.Parse(
        (string)value,
        System.Globalization.CultureInfo.InvariantCulture,
        System.Globalization.DateTimeStyles.RoundtripKind);

    /// <summary>
    /// Replaces the text of an unprotected note. Returns whether a row was written: false when the note is gone or became protected (a sync
    /// can do that between a read and this write), so a caller never believes a discarded edit was saved.
    /// </summary>
    public bool UpdateText(Guid id, string newText, DateTimeOffset? now = null) => WriteText(id, newText, now, expectedUpdatedAt: null);

    /// <summary>
    /// Saves what the user typed in a window whose last known text was <paramref name="baseText"/>. If the stored text is no longer that one (a
    /// sync applied another device's edit meanwhile) it is first kept as a version, whatever the 5-minute interval says: the typed text wins
    /// (it derives from the old one) but the remote edit stays recoverable instead of vanishing. False when nothing was written (see <see cref="UpdateText"/>).
    /// </summary>
    public bool SaveEditedText(Guid id, string newText, string baseText)
    {
        if (GetById(id) is { IsProtected: false } current && current.Text != baseText && current.Text != newText)
            InsertVersion(id, current.Text, DateTimeOffset.UtcNow);
        return UpdateText(id, newText);
    }

    /// <param name="expectedUpdatedAt">When given, the write only happens if the row still has this <c>UpdatedAt</c> (an optimistic check
    /// against a sync landing between the caller's read and this write).</param>
    private bool WriteText(Guid id, string newText, DateTimeOffset? now, DateTimeOffset? expectedUpdatedAt)
    {
        var at = now ?? DateTimeOffset.UtcNow;
        KeepPreviousTextIfDue(id, newText, at);
        var encrypted = _cipher.Encrypt(newText);
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Note SET EncryptedText = $text, Nonce = $nonce, Tag = $tag, UpdatedAt = $updatedAt, SyncAuthorDeviceId = NULL
            WHERE Id = $id AND IsProtected = 0 AND ($expected IS NULL OR UpdatedAt = $expected);
            """;
        command.Parameters.AddWithValue("$text", encrypted.CipherText);
        command.Parameters.AddWithValue("$nonce", encrypted.Nonce);
        command.Parameters.AddWithValue("$tag", encrypted.Tag);
        command.Parameters.AddWithValue("$updatedAt", at.ToString("O"));
        command.Parameters.AddWithValue("$id", id.ToString());
        command.Parameters.AddWithValue("$expected", (object?)expectedUpdatedAt?.ToString("O") ?? DBNull.Value);
        return command.ExecuteNonQuery() > 0;
    }

    // ---- Historial de versiones (local; ver NoteVersionRules) ----

    /// <summary>Antes de reemplazar el texto: si la última copia es de hace más del plazo (o no hay ninguna), guarda el texto que se va a perder.</summary>
    private void KeepPreviousTextIfDue(Guid id, string newText, DateTimeOffset at)
    {
        var last = LastVersionTime(id);
        if (last is { } l && at - l < NoteVersionRules.MinInterval) return;
        var current = GetById(id);
        if (current is null || current.IsProtected || current.Text == newText) return;
        InsertVersion(id, current.Text, at);
    }

    private DateTimeOffset? LastVersionTime(Guid id)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT SavedAt FROM NoteVersion WHERE NoteId = $id ORDER BY Id DESC LIMIT 1;";
        command.Parameters.AddWithValue("$id", id.ToString());
        return command.ExecuteScalar() is string text
            ? DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind)
            : null;
    }

    private void InsertVersion(Guid id, string text, DateTimeOffset at)
    {
        // Dos copias iguales seguidas no aportan nada (p. ej. cerrar la nota dos veces sin tocarla).
        if (GetVersions(id).FirstOrDefault() is { } latest && latest.Text == text) return;
        var encrypted = _cipher.Encrypt(text);
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO NoteVersion (NoteId, SavedAt, EncryptedText, Nonce, Tag)
            SELECT $id, $savedAt, $text, $nonce, $tag WHERE EXISTS (SELECT 1 FROM Note WHERE Id = $id AND IsProtected = 0);
            DELETE FROM NoteVersion WHERE NoteId = $id
              AND Id NOT IN (SELECT Id FROM NoteVersion WHERE NoteId = $id ORDER BY Id DESC LIMIT $max);
            """;
        command.Parameters.AddWithValue("$id", id.ToString());
        command.Parameters.AddWithValue("$savedAt", at.ToString("O"));
        command.Parameters.AddWithValue("$text", encrypted.CipherText);
        command.Parameters.AddWithValue("$nonce", encrypted.Nonce);
        command.Parameters.AddWithValue("$tag", encrypted.Tag);
        command.Parameters.AddWithValue("$max", NoteVersionRules.MaxVersions);
        command.ExecuteNonQuery();
    }

    /// <summary>Guarda el texto actual como versión. Con <paramref name="force"/> (al cerrar la nota, o antes de restaurar) se salta el plazo mínimo.
    /// Una nota protegida no guarda nada.</summary>
    public void RecordVersion(Guid id, bool force = false)
    {
        var now = DateTimeOffset.UtcNow;
        if (!force && LastVersionTime(id) is { } last && now - last < NoteVersionRules.MinInterval) return;
        var note = GetById(id);
        if (note is null || note.IsProtected) return;
        InsertVersion(id, note.Text, now);
    }

    /// <summary>Las versiones guardadas de la nota, la más reciente primero.</summary>
    public IReadOnlyList<NoteVersion> GetVersions(Guid id)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, SavedAt, EncryptedText, Nonce, Tag FROM NoteVersion
            WHERE NoteId = $id AND EXISTS (SELECT 1 FROM Note WHERE Id = $id AND IsProtected = 0)
            ORDER BY Id DESC;
            """;
        command.Parameters.AddWithValue("$id", id.ToString());
        var list = new List<NoteVersion>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var text = _cipher.Decrypt(new EncryptedContent((byte[])reader["EncryptedText"], (byte[])reader["Nonce"], (byte[])reader["Tag"]));
            var savedAt = DateTimeOffset.Parse((string)reader["SavedAt"], System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind);
            list.Add(new NoteVersion(Convert.ToInt64(reader["Id"]), id, savedAt, text));
        }
        return list;
    }

    /// <summary>Vuelve al texto de una versión. Antes guarda el texto actual como versión, así que restaurar se puede deshacer.
    /// Devuelve false si la versión no es de esa nota o la nota está protegida.</summary>
    public bool RestoreVersion(Guid noteId, long versionId)
    {
        var version = GetVersions(noteId).FirstOrDefault(v => v.Id == versionId);
        if (version is null) return false;
        var note = GetById(noteId);
        if (note is null || note.IsProtected) return false;
        RecordVersion(noteId, force: true);
        return UpdateText(noteId, version.Text);
    }

    /// <param name="updatedAt">Fecha que queda en la nota; por defecto, ahora. Las migraciones pasan
    /// otra para que un recoloreo automático no cuente como edición reciente (ver ThemeMigrations).</param>
    public void SetColor(Guid id, string color, DateTimeOffset? updatedAt = null)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Note SET Color = $color, UpdatedAt = $updatedAt, SyncAuthorDeviceId = NULL WHERE Id = $id;";
        command.Parameters.AddWithValue("$color", color);
        command.Parameters.AddWithValue("$updatedAt", (updatedAt ?? DateTimeOffset.UtcNow).ToString("O"));
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();
    }

    public void SetState(Guid id, NoteState state)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Note SET State = $state, UpdatedAt = $updatedAt, SyncAuthorDeviceId = NULL WHERE Id = $id;";
        command.Parameters.AddWithValue("$state", state.ToString());
        command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Permanently deletes a note, whatever its state. Returns whether a row was actually removed.
    ///
    /// Deliberately not exposed anywhere except the trash view: skipping the bin would remove the
    /// safety net that makes SetState(Trashed) a forgiving action rather than a destructive one.
    /// The 30-day purge is the automatic path; this is the manual one, for when you do not want to
    /// wait a month for something to actually be gone.
    /// </summary>
    public bool Delete(Guid id)
    {
        using var connection = _database.OpenConnection();
        using (var existsCommand = connection.CreateCommand())
        {
            existsCommand.CommandText = "SELECT EXISTS (SELECT 1 FROM Note WHERE Id = $id);";
            existsCommand.Parameters.AddWithValue("$id", id.ToString());
            if (Convert.ToInt32(existsCommand.ExecuteScalar()) == 0) return false;
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR REPLACE INTO SyncTombstone (NoteId, DeletedAt, DeviceId)
            VALUES ($id, $deletedAt, 'local');
            DELETE FROM NoteFileLink WHERE NoteId = $id;
            DELETE FROM NoteUnpinned WHERE NoteId = $id;
            DELETE FROM Note WHERE Id = $id;
            DELETE FROM NotePlacement WHERE NoteId = $id;
            DELETE FROM NoteOrder WHERE NoteId = $id;
            DELETE FROM TaskCompletion WHERE NoteId = $id;
            DELETE FROM NoteVersion WHERE NoteId = $id;
            DELETE FROM NoteReminder WHERE NoteId = $id;
            DELETE FROM NoteTag WHERE NoteId = $id;
            DELETE FROM SyncBaseNote WHERE NoteId = $id;
            """;
        command.Parameters.AddWithValue("$id", id.ToString());
        command.Parameters.AddWithValue("$deletedAt", DateTimeOffset.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
        return true;
    }

    /// <summary>Aplica una nota remota ya resuelta por el motor de sincronización.</summary>
    /// <param name="authorDeviceId">Dispositivo que escribió esta versión (el <c>DeviceId</c> del
    /// sobre). Se guarda para volver a presentarla con el mismo autor en la siguiente
    /// sincronización; una edición local lo borra.</param>
    public void ApplySyncNote(Note note, string? authorDeviceId = null)
    {
        if (note.IsProtected && note.ProtectedContent is null)
            throw new FormatException("A protected note is missing its encrypted content.");
        // Lo que llega de otro dispositivo reemplaza el texto local: se guarda antes, por si el reemplazo no era lo que se quería.
        // The read below uses another connection while a group may be open: a read is not blocked by the group's pending writes, and the
        // group is flushed before the only write made here (the history version). Flushing on every note would undo the grouping.
        if (!note.IsProtected && GetById(note.Id) is { IsProtected: false } existing && existing.Text != note.Text)
        {
            FlushBulkSyncWrite();
            InsertVersion(note.Id, existing.Text, DateTimeOffset.UtcNow);
        }
        var encrypted = _cipher.Encrypt(note.IsProtected ? string.Empty : note.Text);
        // One transaction for the row, the order and the tags: a cut in between used to leave the new text with the old tags, and those then
        // won over the other devices' on the next pass. The history version above stays outside on purpose (it is only ever extra safety).
        RunSyncWrite((connection, transaction) => ApplySyncNoteRows(connection, transaction, note, authorDeviceId, encrypted), encrypted.CipherText.Length);
    }

    /// <summary>
    /// Writes the result of an automatic merge as a local edit (no author is stored, so the next envelope is signed by this
    /// device). The replaced local text is kept as a version by <see cref="ApplySyncNote"/>; the other side's text is kept
    /// here, whatever the 5-minute interval says, so neither side's text can be lost to a merge.
    /// </summary>
    public void SaveMergedNote(Note merged, string remoteText)
    {
        if (merged.IsProtected) throw new InvalidOperationException("A protected note is never merged.");
        if (remoteText != merged.Text) KeepRemoteText(merged.Id, remoteText);
        ApplySyncNote(merged, authorDeviceId: null);
    }

    internal void KeepRemoteText(Guid id, string text)
    {
        FlushBulkSyncWrite();
        InsertVersion(id, text, DateTimeOffset.UtcNow);
    }

    private static void ApplySyncNoteRows(SqliteConnection connection, SqliteTransaction transaction, Note note, string? authorDeviceId, EncryptedContent encrypted)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Note (Id, EncryptedText, Nonce, Tag, Color, CreatedAt, UpdatedAt, State, ScreenOrigin,
                              IsProtected, ProtectionSalt, ProtectionCipherText, ProtectionNonce, ProtectionTag,
                              ProtectedTitle, PinnedToTop, CompletedTasks, CompletedTasksDelay, SyncAuthorDeviceId)
            VALUES ($id, $text, $nonce, $tag, $color, $createdAt, $updatedAt, $state, $screenOrigin,
                    $isProtected, $salt, $protectedText, $protectedNonce, $protectedTag, $protectedTitle, $pinnedToTop, $completedTasks, $completedTasksDelay, $syncAuthorDeviceId)
            ON CONFLICT(Id) DO UPDATE SET
                EncryptedText = excluded.EncryptedText,
                Nonce = excluded.Nonce,
                Tag = excluded.Tag,
                Color = excluded.Color,
                CreatedAt = excluded.CreatedAt,
                UpdatedAt = excluded.UpdatedAt,
                State = excluded.State,
                ScreenOrigin = excluded.ScreenOrigin,
                IsProtected = excluded.IsProtected,
                ProtectionSalt = excluded.ProtectionSalt,
                ProtectionCipherText = excluded.ProtectionCipherText,
                ProtectionNonce = excluded.ProtectionNonce,
                ProtectionTag = excluded.ProtectionTag,
                ProtectedTitle = excluded.ProtectedTitle,
                PinnedToTop = excluded.PinnedToTop,
                CompletedTasks = excluded.CompletedTasks,
                CompletedTasksDelay = excluded.CompletedTasksDelay,
                SyncAuthorDeviceId = excluded.SyncAuthorDeviceId;
            DELETE FROM SyncTombstone WHERE NoteId = $id;
            """
            // A note that arrives protected must not leave its clear-text history behind on this device (Protect() clears it only where the
            // protection was set). Inside the transaction so the row and the wipe go together.
            + (note.IsProtected ? "\nDELETE FROM NoteVersion WHERE NoteId = $id;" : string.Empty);
        command.Parameters.AddWithValue("$id", note.Id.ToString());
        command.Parameters.AddWithValue("$text", encrypted.CipherText);
        command.Parameters.AddWithValue("$nonce", encrypted.Nonce);
        command.Parameters.AddWithValue("$tag", encrypted.Tag);
        command.Parameters.AddWithValue("$color", note.Color);
        command.Parameters.AddWithValue("$createdAt", note.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("$updatedAt", note.UpdatedAt.ToString("O"));
        command.Parameters.AddWithValue("$state", note.State.ToString());
        command.Parameters.AddWithValue("$screenOrigin", note.ScreenOrigin);
        command.Parameters.AddWithValue("$isProtected", note.IsProtected ? 1 : 0);
        command.Parameters.AddWithValue("$salt", (object?)note.ProtectedContent?.Salt ?? DBNull.Value);
        command.Parameters.AddWithValue("$protectedText", (object?)note.ProtectedContent?.CipherText ?? DBNull.Value);
        command.Parameters.AddWithValue("$protectedNonce", (object?)note.ProtectedContent?.Nonce ?? DBNull.Value);
        command.Parameters.AddWithValue("$protectedTag", (object?)note.ProtectedContent?.Tag ?? DBNull.Value);
        command.Parameters.AddWithValue("$protectedTitle", (object?)ProtectedTitleRules.Visible(note) ?? DBNull.Value);
        command.Parameters.AddWithValue("$pinnedToTop", note.IsPinnedToTop ? 1 : 0);
        var (storedPolicy, storedDelay) = CompletedTasksPolicyRules.Resolve(note.CompletedTasks, note.CompletedTasksDelayMinutes);
        command.Parameters.AddWithValue("$completedTasks", (int)storedPolicy);
        command.Parameters.AddWithValue("$completedTasksDelay", storedDelay);
        command.Parameters.AddWithValue("$syncAuthorDeviceId", (object?)authorDeviceId ?? DBNull.Value);
        command.ExecuteNonQuery();

        // El orden del mazo viaja dentro de la nota. Si el sobre lo trae, se aplica; si no (un sobre
        // de una versión anterior a que el orden se sincronizara), se conserva el orden local en
        // vez de dejar la nota sin posición.
        if (note.DockPosition is { } position)
        {
            using var orderCommand = connection.CreateCommand();
            orderCommand.Transaction = transaction;
            orderCommand.CommandText = """
                INSERT OR REPLACE INTO NoteOrder (NoteId, Position) VALUES ($noteId, $position);
                """;
            orderCommand.Parameters.AddWithValue("$noteId", note.Id.ToString());
            orderCommand.Parameters.AddWithValue("$position", position);
            orderCommand.ExecuteNonQuery();
        }

        ReplaceTags(connection, transaction, note.Id, note.Tags, touch: false);
    }

    /// <summary>Aplica una eliminación remota sin generar una segunda tombstone local.</summary>
    public void ApplySyncTombstone(SyncTombstone tombstone)
    {
        // Una sola transacción: un cierre a medias no puede dejar la nota medio borrada.
        RunSyncWrite((connection, transaction) => ApplySyncTombstoneRows(connection, transaction, tombstone));
    }

    private static void ApplySyncTombstoneRows(SqliteConnection connection, SqliteTransaction transaction, SyncTombstone tombstone)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM NoteFileLink WHERE NoteId = $id;
            DELETE FROM NoteUnpinned WHERE NoteId = $id;
            DELETE FROM Note WHERE Id = $id;
            DELETE FROM NotePlacement WHERE NoteId = $id;
            DELETE FROM NoteOrder WHERE NoteId = $id;
            DELETE FROM TaskCompletion WHERE NoteId = $id;
            DELETE FROM NoteVersion WHERE NoteId = $id;
            DELETE FROM NoteReminder WHERE NoteId = $id;
            DELETE FROM NoteTag WHERE NoteId = $id;
            DELETE FROM SyncBaseNote WHERE NoteId = $id;
            INSERT OR REPLACE INTO SyncTombstone (NoteId, DeletedAt, DeviceId)
            VALUES ($id, $deletedAt, $deviceId);
            """;
        command.Parameters.AddWithValue("$id", tombstone.NoteId.ToString());
        command.Parameters.AddWithValue("$deletedAt", tombstone.DeletedAt.ToString("O"));
        command.Parameters.AddWithValue("$deviceId", tombstone.DeviceId);
        command.ExecuteNonQuery();
    }

    private BulkSyncWrite? _bulk;
    private int _bulkThread;

    /// <summary>
    /// Groups the notes a sync pass applies into a few transactions instead of one each. On a new device that downloads thousands of notes
    /// the per-note commit cost ~10 ms each (30 s for 3000 notes); grouped it is a fraction of that. Every note still goes in under its own
    /// savepoint (a failing one is rolled back alone, as before), and the group is committed every <see cref="BulkSyncWrite.BatchSize"/> notes
    /// and when this is disposed. Only the thread that opened it uses it; any other writer keeps its own connection.
    /// </summary>
    public IDisposable BeginBulkSyncWrite()
    {
        if (_bulk is not null) return NoopDisposable.Instance;
        _bulkThread = Environment.CurrentManagedThreadId;
        _bulk = new BulkSyncWrite(_database.OpenConnection(), () => _bulk = null);
        return _bulk;
    }

    /// <summary>
    /// Commits what the open group holds so far. SQLite lets one writer at a time: any other write made on another connection while the
    /// group is open (a history version, a conflict record) would wait for it and fail, so those paths flush first.
    /// </summary>
    public void FlushBulkSyncWrite()
    {
        if (_bulk is not null && _bulkThread == Environment.CurrentManagedThreadId) _bulk.Flush();
    }

    private void RunSyncWrite(Action<SqliteConnection, SqliteTransaction> write, long approximateBytes = 0)
    {
        var bulk = _bulk;
        if (bulk is not null && _bulkThread == Environment.CurrentManagedThreadId)
        {
            bulk.Run(write, approximateBytes);
            return;
        }

        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        write(connection, transaction);
        transaction.Commit();
    }

    private sealed class NoopDisposable : IDisposable
    {
        public static readonly NoopDisposable Instance = new();
        public void Dispose() { }
    }

    private sealed class BulkSyncWrite(SqliteConnection connection, Action onDispose) : IDisposable
    {
        public const int BatchSize = 250;
        // SQLite keeps an open write transaction in its page cache (about 2 MB by default); past that it spills and takes the exclusive lock,
        // and any read on another connection (the existing-note lookup of the next note) would wait for the timeout and fail the pass. So a
        // group is also closed by size, well under that limit.
        public const long BatchBytes = 512 * 1024;
        private SqliteTransaction? _transaction;
        private int _inBatch;
        private long _bytes;

        public void Run(Action<SqliteConnection, SqliteTransaction> write, long approximateBytes)
        {
            _transaction ??= connection.BeginTransaction();
            Exec("SAVEPOINT sync_note");
            try
            {
                write(connection, _transaction);
                Exec("RELEASE sync_note");
            }
            catch
            {
                Exec("ROLLBACK TO sync_note");
                Exec("RELEASE sync_note");
                throw;
            }
            _bytes += approximateBytes;
            if (++_inBatch >= BatchSize || _bytes >= BatchBytes) Commit();
        }

        private void Exec(string sql)
        {
            using var command = connection.CreateCommand();
            command.Transaction = _transaction;
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        public void Flush() => Commit();

        private void Commit()
        {
            _transaction?.Commit();
            _transaction?.Dispose();
            _transaction = null;
            _inBatch = 0;
            _bytes = 0;
        }

        public void Dispose()
        {
            try { Commit(); }
            finally
            {
                connection.Dispose();
                onDispose();
            }
        }
    }

    public ProtectedNoteContent Protect(Guid id, string password)
    {
        var note = GetById(id) ?? throw new InvalidOperationException("The note no longer exists.");
        if (note.IsProtected) throw new InvalidOperationException("The note is already protected.");
        // Una nota vinculada es su archivo, y el archivo está en claro: protegerla solo dentro de Aldune
        // sería una falsa seguridad (spec, decisión 7). La interfaz ya no lo ofrece; esto es la red.
        if (GetFileLink(id) is not null) throw new InvalidOperationException("A linked note cannot be protected.");
        var protectedContent = ProtectedNoteContent.Protect(note.Text, password);
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        if (!UpdateProtectionColumns(connection, transaction, id, protectedContent, DateTimeOffset.UtcNow,
                expected: null, unprotectedAt: note.UpdatedAt))
            throw new InvalidOperationException("The note changed while it was being protected.");
        transaction.Commit();
        return protectedContent;
    }

    public bool TryUnlock(Guid id, string password, out Note? unlocked)
    {
        unlocked = GetById(id);
        if (unlocked is null || !unlocked.IsProtected || unlocked.ProtectedContent is null) return false;
        if (!unlocked.ProtectedContent.TryUnprotect(password, out var plaintext)) return false;
        unlocked.Text = plaintext;
        unlocked.IsUnlocked = true;
        return true;
    }

    public bool RemoveProtection(Guid id, string password)
    {
        if (!TryUnlock(id, password, out var unlocked) || unlocked?.ProtectedContent is not { } expected) return false;
        var encrypted = _cipher.Encrypt(unlocked.Text);
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Note SET EncryptedText = $text, Nonce = $nonce, Tag = $tag,
                IsProtected = 0, ProtectionSalt = NULL, ProtectionCipherText = NULL,
                ProtectionNonce = NULL, ProtectionTag = NULL, ProtectedTitle = NULL, UpdatedAt = $updatedAt, SyncAuthorDeviceId = NULL
            WHERE Id = $id AND IsProtected = 1 AND ProtectionSalt = $expectedSalt AND ProtectionCipherText = $expectedCipher
                AND ProtectionNonce = $expectedNonce AND ProtectionTag = $expectedTag;
            """;
        AddEncryptedParameters(command, encrypted);
        AddExpectedProtectionParameters(command, expected);
        command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$id", id.ToString());
        return command.ExecuteNonQuery() > 0;
    }

    /// <summary>Fija o desfija una nota arriba de las listas. Cuenta como una edición (refresca <c>UpdatedAt</c> y borra el autor de la versión): sin
    /// eso el sobre no se volvería a publicar y el otro equipo nunca vería el cambio.</summary>
    public void SetPinnedToTop(Guid id, bool pinned)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Note SET PinnedToTop = $pinned, UpdatedAt = $updatedAt, SyncAuthorDeviceId = NULL WHERE Id = $id;";
        command.Parameters.AddWithValue("$pinned", pinned ? 1 : 0);
        command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();
    }

    /// <summary>Cambia la política de tareas hechas de la nota. Cuenta como una edición (refresca <c>UpdatedAt</c> y borra el autor), por la misma razón que
    /// <see cref="SetPinnedToTop"/>: sin ello el cambio nunca saldría hacia los demás dispositivos.</summary>
    public void SetCompletedTasksPolicy(Guid id, CompletedTasksPolicy policy, int delayMinutes = 0)
    {
        var (resolved, minutes) = CompletedTasksPolicyRules.Resolve(policy, delayMinutes);
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Note SET CompletedTasks = $policy, CompletedTasksDelay = $delay, UpdatedAt = $updatedAt, SyncAuthorDeviceId = NULL WHERE Id = $id;";
        command.Parameters.AddWithValue("$policy", (int)resolved);
        command.Parameters.AddWithValue("$delay", minutes);
        command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();
    }

    /// <summary>Whether any active, unprotected note has a delete rule of its own (policy 3 with a valid delay). A cheap query so the sweep of closed notes, which runs after
    /// every sync, does not read every note when no note has such a rule and the device switch is off.</summary>
    public bool HasActiveNotesWithDeleteRule()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM Note WHERE State = $state AND IsProtected = 0 AND CompletedTasks = $policy AND CompletedTasksDelay >= $min);";
        command.Parameters.AddWithValue("$state", NoteState.Active.ToString());
        command.Parameters.AddWithValue("$policy", (int)CompletedTasksPolicy.DeleteAfterDelay);
        command.Parameters.AddWithValue("$min", CompletedTasksPolicyRules.MinNoteDelayMinutes);
        return Convert.ToInt64(command.ExecuteScalar()) != 0;
    }

    /// <summary>Pone (o quita, si queda vacío) el nombre visible de una nota protegida. No pide la contraseña: el nombre es
    /// público por diseño. Cuenta como edición para que viaje por la sincronización.</summary>
    public void SetProtectedTitle(Guid id, string? title)
    {
        var note = GetById(id) ?? throw new InvalidOperationException("The note no longer exists.");
        if (!note.IsProtected) throw new InvalidOperationException("Only a protected note has a visible name.");
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Note SET ProtectedTitle = $title, UpdatedAt = $updatedAt, SyncAuthorDeviceId = NULL WHERE Id = $id;";
        command.Parameters.AddWithValue("$title", (object?)ProtectedTitleRules.Normalize(title) ?? DBNull.Value);
        command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();
    }

    public void UpdateProtectedText(Guid id, string newText, string password)
    {
        if (!SaveProtectedText(id, newText, password, expected: null).Saved)
            throw new InvalidOperationException("The protected note changed while its text was being saved.");
    }

    /// <summary>
    /// Saves a protected note's text only if its protected content is still <paramref name="expected"/> (what the window read when it unlocked
    /// or last saved). If another device synced a new one meanwhile, nothing is written and <c>Saved</c> is false: overwriting it would drop
    /// that edit without a conflict. Same idea as Android's <c>StaleWrite</c>. The check is part of the UPDATE, so a sync landing between
    /// the read and the write cannot slip through.
    /// </summary>
    public ProtectedSaveResult TryUpdateProtectedText(Guid id, string newText, string password, ProtectedNoteContent expected) =>
        SaveProtectedText(id, newText, password, expected);

    private ProtectedSaveResult SaveProtectedText(Guid id, string newText, string password, ProtectedNoteContent? expected)
    {
        using var connection = _database.OpenConnection();
        var current = ReadProtectedContent(connection, null, id);
        if (current is null && GetById(id) is null) throw new InvalidOperationException("The note no longer exists.");
        if (current is null || !current.TryOpen(password, out var cipher, out var previousText))
            throw new UnauthorizedAccessException("The protected note password is incorrect.");

        using (cipher)
        {
            if (expected is not null && !SameProtectedContent(current, expected)) return new ProtectedSaveResult(false, null);
            using var transaction = connection.BeginTransaction();
            var saved = WriteProtectedText(connection, transaction, id, current, previousText, newText, cipher, forceHistory: false);
            if (saved.Saved) transaction.Commit();
            return saved;
        }
    }

    public static bool SameProtectedContent(ProtectedNoteContent a, ProtectedNoteContent b) =>
        a.Salt == b.Salt && a.CipherText == b.CipherText && a.Nonce == b.Nonce && a.Tag == b.Tag;

    private bool UpdateProtectionColumns(SqliteConnection connection, SqliteTransaction transaction, Guid id,
        ProtectedNoteContent protectedContent, DateTimeOffset at, ProtectedNoteContent? expected, DateTimeOffset? unprotectedAt = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Note SET EncryptedText = $text, Nonce = $nonce, Tag = $tag,
                IsProtected = 1, ProtectionSalt = $salt, ProtectionCipherText = $protectedText,
                ProtectionNonce = $protectedNonce, ProtectionTag = $protectedTag,
                UpdatedAt = $updatedAt, SyncAuthorDeviceId = NULL
            WHERE Id = $id
              AND ((IsProtected = 0 AND UpdatedAt = $unprotectedAt AND NOT EXISTS (SELECT 1 FROM NoteFileLink WHERE NoteId = $id))
                   OR (IsProtected = 1 AND ProtectionSalt = $expectedSalt AND ProtectionCipherText = $expectedCipher
                       AND ProtectionNonce = $expectedNonce AND ProtectionTag = $expectedTag));
            """;
        command.Parameters.AddWithValue("$unprotectedAt", (object?)unprotectedAt?.ToString("O") ?? DBNull.Value);
        AddExpectedProtectionParameters(command, expected);
        AddEncryptedParameters(command, _cipher.Encrypt(string.Empty));
        command.Parameters.AddWithValue("$salt", protectedContent.Salt);
        command.Parameters.AddWithValue("$protectedText", protectedContent.CipherText);
        command.Parameters.AddWithValue("$protectedNonce", protectedContent.Nonce);
        command.Parameters.AddWithValue("$protectedTag", protectedContent.Tag);
        command.Parameters.AddWithValue("$updatedAt", at.ToString("O"));
        command.Parameters.AddWithValue("$id", id.ToString());
        return command.ExecuteNonQuery() > 0;
    }

    private static void AddEncryptedParameters(SqliteCommand command, EncryptedContent encrypted)
    {
        command.Parameters.AddWithValue("$text", encrypted.CipherText);
        command.Parameters.AddWithValue("$nonce", encrypted.Nonce);
        command.Parameters.AddWithValue("$tag", encrypted.Tag);
    }

    /// <summary>
    /// Permanently deletes trashed notes whose <c>UpdatedAt</c> is older than <paramref name="retention"/>.
    /// Never touches Active or Archived notes. Returns the number of notes removed.
    /// </summary>
    public int PurgeExpiredTrash(TimeSpan retention)
    {
        var cutoff = DateTimeOffset.UtcNow - retention;
        using var connection = _database.OpenConnection();
        // One transaction for the read and every delete: the rows purged are exactly the ones whose tombstone is written.
        using var transaction = connection.BeginTransaction();
        var expired = new List<(string Id, DateTimeOffset TrashedAt)>();
        using (var select = connection.CreateCommand())
        {
            select.Transaction = transaction;
            select.CommandText = "SELECT Id, UpdatedAt FROM Note WHERE State = $state AND UpdatedAt < $cutoff;";
            select.Parameters.AddWithValue("$state", NoteState.Trashed.ToString());
            select.Parameters.AddWithValue("$cutoff", cutoff.ToString("O"));
            using var reader = select.ExecuteReader();
            while (reader.Read())
                expired.Add(((string)reader["Id"], DateTimeOffset.Parse((string)reader["UpdatedAt"], System.Globalization.CultureInfo.InvariantCulture)));
        }
        if (expired.Count == 0) return 0;

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT OR REPLACE INTO SyncTombstone (NoteId, DeletedAt, DeviceId) VALUES ($id, $deletedAt, 'local');
            DELETE FROM NotePlacement WHERE NoteId = $id;
            DELETE FROM NoteOrder WHERE NoteId = $id;
            DELETE FROM TaskCompletion WHERE NoteId = $id;
            DELETE FROM NoteReminder WHERE NoteId = $id;
            DELETE FROM NoteTag WHERE NoteId = $id;
            DELETE FROM NoteFileLink WHERE NoteId = $id;
            DELETE FROM NoteUnpinned WHERE NoteId = $id;
            DELETE FROM NoteVersion WHERE NoteId = $id;
            DELETE FROM Note WHERE Id = $id;
            """;
        var idParameter = command.Parameters.Add("$id", SqliteType.Text);
        var deletedAtParameter = command.Parameters.Add("$deletedAt", SqliteType.Text);
        foreach (var (id, trashedAt) in expired)
        {
            idParameter.Value = id;
            // The tombstone carries the moment the note entered the bin (the decision to delete), not the purge: a restore or edit made
            // meanwhile on a device that was offline is then newer and wins, instead of being deleted by a purge it never saw. The extra
            // millisecond breaks the tie with the trashed version already in the store (same date and author), which would otherwise
            // leave the store note untouched and the purge never reaching the other devices. The tombstone is still signed as usual.
            deletedAtParameter.Value = trashedAt.AddMilliseconds(1).ToString("O");
            command.ExecuteNonQuery();
        }
        transaction.Commit();
        return expired.Count;
    }

    /// <summary>
    /// Guarda dónde y de qué tamaño estaba una nota en <paramref name="monitorKey"/> (el
    /// <c>MonitorInfo.DeviceName</c> del monitor donde estaba, no un identificador de la nota
    /// sola): una nota puede recordar una posición distinta por cada pantalla en la que se ha
    /// dejado alguna vez.
    /// </summary>
    public void SavePlacement(Guid noteId, string monitorKey, double left, double top, double width, double height, bool manualHeight = false)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR REPLACE INTO NotePlacement (NoteId, MonitorKey, Left, Top, Width, Height, ManualHeight)
            VALUES ($noteId, $monitorKey, $left, $top, $width, $height, $manualHeight);
            """;
        command.Parameters.AddWithValue("$noteId", noteId.ToString());
        command.Parameters.AddWithValue("$monitorKey", monitorKey);
        command.Parameters.AddWithValue("$left", left);
        command.Parameters.AddWithValue("$top", top);
        command.Parameters.AddWithValue("$width", width);
        command.Parameters.AddWithValue("$height", height);
        command.Parameters.AddWithValue("$manualHeight", manualHeight ? 1 : 0);
        command.ExecuteNonQuery();
    }

    /// <summary>Borra lo guardado de una nota en una pantalla (la fila con la clave antigua, al migrarla).</summary>
    public void DeletePlacement(Guid noteId, string monitorKey)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM NotePlacement WHERE NoteId = $noteId AND MonitorKey = $monitorKey;";
        command.Parameters.AddWithValue("$noteId", noteId.ToString());
        command.Parameters.AddWithValue("$monitorKey", monitorKey);
        command.ExecuteNonQuery();
    }

    /// <summary>Forgets where and how big every note was, on every screen: they come back at the standard size and place the next time they open.</summary>
    public void DeleteAllPlacements()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM NotePlacement;";
        command.ExecuteNonQuery();
    }

    public NotePlacement? GetPlacement(Guid noteId, string monitorKey)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT NoteId, MonitorKey, Left, Top, Width, Height, ManualHeight FROM NotePlacement
            WHERE NoteId = $noteId AND MonitorKey = $monitorKey;
            """;
        command.Parameters.AddWithValue("$noteId", noteId.ToString());
        command.Parameters.AddWithValue("$monitorKey", monitorKey);

        using var reader = command.ExecuteReader();
        if (reader.Read())
        {
            return new NotePlacement(
                Guid.Parse((string)reader["NoteId"]),
                (string)reader["MonitorKey"],
                reader.GetDouble(reader.GetOrdinal("Left")),
                reader.GetDouble(reader.GetOrdinal("Top")),
                reader.GetDouble(reader.GetOrdinal("Width")),
                reader.GetDouble(reader.GetOrdinal("Height")),
                reader.GetInt64(reader.GetOrdinal("ManualHeight")) != 0
            );
        }

        return null;
    }

    /// <summary>
    /// Mueve <paramref name="noteId"/> al índice <paramref name="targetIndex"/> dentro de
    /// <paramref name="currentOrder"/> (la lista tal y como se ve ahora mismo en el mazo, incluida
    /// la nota que se mueve).
    ///
    /// Escribe **una sola fila** en el caso normal: la posición nueva es el punto medio entre las
    /// dos vecinas de destino (ver <see cref="NoteOrdering.Between"/>). Solo cuando ese hueco se ha
    /// agotado —partir el intervalo por la mitad muchísimas veces seguidas en el mismo sitio— se
    /// renumera la lista entera y se reintenta; es barato y no pasa en la práctica, pero dejarlo sin
    /// cubrir significaría que a partir de cierto momento arrastrar deja de hacer nada.
    /// </summary>
    public void MoveNote(Guid noteId, int targetIndex, IReadOnlyList<Guid> currentOrder)
    {
        var reordered = currentOrder.Where(id => id != noteId).ToList();
        targetIndex = Math.Clamp(targetIndex, 0, reordered.Count);
        reordered.Insert(targetIndex, noteId);

        var positions = GetOrder();

        // Basta con que las vecinas estén numeradas; la que se mueve va a recibir posición nueva de
        // todas formas. Si alguna no lo está —notas creadas antes de que existiera el orden manual—
        // se numera la lista entera: es la primera vez que se arrastra y deja todo consistente.
        if (!reordered.Where(id => id != noteId).All(positions.ContainsKey))
        {
            SetOrderPositions(reordered);
            TouchUpdatedAt(reordered);
            return;
        }

        double? PositionOf(int index) =>
            index >= 0 && index < reordered.Count && positions.TryGetValue(reordered[index], out var p)
                ? p
                : null;

        var target = NoteOrdering.Between(PositionOf(targetIndex - 1), PositionOf(targetIndex + 1));
        if (target is null)
        {
            // El hueco se ha agotado de tanto partirlo por la mitad en el mismo sitio.
            SetOrderPositions(reordered);
            TouchUpdatedAt(reordered);
            return;
        }

        SetOrder(noteId, target.Value);
        TouchUpdatedAt(new[] { noteId });
    }

    /// <summary>Marca notas como recién cambiadas sin tocar su contenido. El orden del mazo no vive
    /// en la fila de la nota, pero sí viaja con ella (<see cref="Note.DockPosition"/>) dentro del
    /// sobre: reordenar tiene que refrescar el momento de la última edición, porque si no el sobre
    /// de la nota no se volvería a publicar y el otro dispositivo conservaría el orden antiguo.</summary>
    private void TouchUpdatedAt(IReadOnlyList<Guid> noteIds)
    {
        var now = DateTimeOffset.UtcNow.ToString("O");
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        foreach (var id in noteIds)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "UPDATE Note SET UpdatedAt = $updatedAt, SyncAuthorDeviceId = NULL WHERE Id = $id;";
            command.Parameters.AddWithValue("$updatedAt", now);
            command.Parameters.AddWithValue("$id", id.ToString());
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>Posiciones limpias y espaciadas para toda la lista, en el orden dado.</summary>
    private void SetOrderPositions(IReadOnlyList<Guid> orderedIds)
    {
        var positions = NoteOrdering.Spaced(orderedIds.Count);

        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        for (int i = 0; i < orderedIds.Count; i++)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT OR REPLACE INTO NoteOrder (NoteId, Position) VALUES ($noteId, $position);
                """;
            command.Parameters.AddWithValue("$noteId", orderedIds[i].ToString());
            command.Parameters.AddWithValue("$position", positions[i]);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public IReadOnlyDictionary<Guid, double> GetOrder()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT NoteId, Position FROM NoteOrder;";

        var results = new Dictionary<Guid, double>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results[Guid.Parse((string)reader["NoteId"])] = reader.GetDouble(reader.GetOrdinal("Position"));
        }
        return results;
    }

    public void SetOrder(Guid noteId, double position)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR REPLACE INTO NoteOrder (NoteId, Position) VALUES ($noteId, $position);";
        command.Parameters.AddWithValue("$noteId", noteId.ToString());
        command.Parameters.AddWithValue("$position", position);
        command.ExecuteNonQuery();
    }

    public void DeletePlacement(Guid noteId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM NotePlacement WHERE NoteId = $noteId;";
        command.Parameters.AddWithValue("$noteId", noteId.ToString());
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Pone (o reemplaza) el recordatorio puntual de una nota. Se guarda siempre convertido a UTC,
    /// aunque quien llama trabaje en hora local (el selector de la nota, los atajos de
    /// <see cref="ReminderPresets"/>) — misma convención que <c>CreatedAt</c>/<c>UpdatedAt</c>.
    /// </summary>
    public void SetReminder(Guid noteId, DateTimeOffset dueAt)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR REPLACE INTO NoteReminder (NoteId, DueAt) VALUES ($noteId, $dueAt);
            """;
        command.Parameters.AddWithValue("$noteId", noteId.ToString());
        command.Parameters.AddWithValue("$dueAt", dueAt.ToUniversalTime().ToString("O"));
        command.ExecuteNonQuery();
    }

    /// <summary>Quita el recordatorio de una nota, si tenía uno. No falla si no tenía ninguno.</summary>
    public void ClearReminder(Guid noteId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM NoteReminder WHERE NoteId = $noteId;";
        command.Parameters.AddWithValue("$noteId", noteId.ToString());
        command.ExecuteNonQuery();
    }

    /// <summary>El recordatorio activo de una nota, o null si no tiene ninguno — para pintar el
    /// estado actual en el menú "⋯" de la nota abierta.</summary>
    public DateTimeOffset? GetReminder(Guid noteId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DueAt FROM NoteReminder WHERE NoteId = $noteId;";
        command.Parameters.AddWithValue("$noteId", noteId.ToString());

        var result = command.ExecuteScalar();
        return result is null
            ? null
            : DateTimeOffset.Parse(
                (string)result,
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind);
    }

    /// <summary>Recordatorios vencidos a <paramref name="now"/> (inclusive) — usado tanto por el
    /// sondeo periódico como por el catch-up al arrancar (ver Aldune.Windowing.ReminderScheduler).
    /// No los borra: quien llama decide cuándo limpiarlos (ClearReminder), después de avisar.
    /// Excluye recordatorios de notas archivadas o en la papelera: el dock solo lista notas activas
    /// (GetByState(Active)), así que un aviso de una nota que ya no aparece en ningún sitio sería
    /// invisible salvo por el globo mismo, y al hacer clic llevaría a un sitio confuso.</summary>
    public IReadOnlyList<(Guid NoteId, DateTimeOffset DueAt)> GetDueReminders(DateTimeOffset now)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT NoteId, DueAt FROM NoteReminder
            WHERE DueAt <= $now AND NoteId IN (SELECT Id FROM Note WHERE State = $activeState);
            """;
        command.Parameters.AddWithValue("$now", now.ToUniversalTime().ToString("O"));
        command.Parameters.AddWithValue("$activeState", NoteState.Active.ToString());

        var results = new List<(Guid, DateTimeOffset)>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results.Add((
                Guid.Parse((string)reader["NoteId"]),
                DateTimeOffset.Parse(
                    (string)reader["DueAt"],
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind)));
        }
        return results;
    }

    /// <summary>Todos los recordatorios activos, para pintar el indicador en el dock sin una consulta
    /// por nota (ver EdgeDockWindow.SetNotes). Excluye recordatorios de notas archivadas o en la
    /// papelera, mismo motivo que <see cref="GetDueReminders"/>: el dock solo lista notas activas.</summary>
    public IReadOnlyDictionary<Guid, DateTimeOffset> GetPendingReminders()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT NoteId, DueAt FROM NoteReminder
            WHERE NoteId IN (SELECT Id FROM Note WHERE State = $activeState);
            """;
        command.Parameters.AddWithValue("$activeState", NoteState.Active.ToString());

        var results = new Dictionary<Guid, DateTimeOffset>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results[Guid.Parse((string)reader["NoteId"])] = DateTimeOffset.Parse(
                (string)reader["DueAt"],
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind);
        }
        return results;
    }

    /// <summary>Una nota por Id, descifrada — para cuando solo se tiene el Guid (p. ej.
    /// ReminderScheduler, que solo conoce el NoteId de un recordatorio vencido) y no la lista
    /// completa que ya da GetByState.</summary>
    public Note? GetById(Guid id)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT n.Id, n.EncryptedText, n.Nonce, n.Tag, n.Color, n.CreatedAt, n.UpdatedAt, n.State, n.ScreenOrigin
            , n.IsProtected, n.ProtectionSalt, n.ProtectionCipherText, n.ProtectionNonce, n.ProtectionTag, n.ProtectedTitle, n.PinnedToTop, n.CompletedTasks, n.CompletedTasksDelay
            , o.Position AS DockPosition
            FROM Note n LEFT JOIN NoteOrder o ON o.NoteId = n.Id WHERE n.Id = $id;
            """;
        command.Parameters.AddWithValue("$id", id.ToString());

        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        var note = ReadNote(reader);
        HydrateTags(new[] { note });
        return note;
    }

    /// <summary>Guarda o actualiza cuándo se marcó como hecha la tarea identificada por <paramref name="lineHash"/>
    /// (ver <see cref="TaskCompletion.HashLine"/>). Volver a marcar una tarea ya registrada reemplaza el
    /// momento anterior, no lo acumula.</summary>
    public void RecordTaskCompletion(Guid noteId, string lineHash, DateTimeOffset completedAt)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR REPLACE INTO TaskCompletion (NoteId, LineHash, CompletedAt)
            VALUES ($noteId, $lineHash, $completedAt);
            """;
        command.Parameters.AddWithValue("$noteId", noteId.ToString());
        command.Parameters.AddWithValue("$lineHash", lineHash);
        command.Parameters.AddWithValue("$completedAt", completedAt.ToString("O"));
        command.ExecuteNonQuery();
    }

    /// <summary>Borra el registro de cuándo se marcó una tarea (al desmarcarla, o al descubrir que ya no
    /// corresponde a ninguna tarea marcada de verdad — ver <see cref="PruneExpiredCompletedTasks"/>).</summary>
    public void ClearTaskCompletion(Guid noteId, string lineHash)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM TaskCompletion WHERE NoteId = $noteId AND LineHash = $lineHash;";
        command.Parameters.AddWithValue("$noteId", noteId.ToString());
        command.Parameters.AddWithValue("$lineHash", lineHash);
        command.ExecuteNonQuery();
    }

    public IReadOnlyDictionary<string, DateTimeOffset> GetTaskCompletions(Guid noteId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT LineHash, CompletedAt FROM TaskCompletion WHERE NoteId = $noteId;";
        command.Parameters.AddWithValue("$noteId", noteId.ToString());

        var results = new Dictionary<string, DateTimeOffset>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results[(string)reader["LineHash"]] = DateTimeOffset.Parse(
                (string)reader["CompletedAt"],
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind);
        }
        return results;
    }

    /// <summary>
    /// Aplica el ajuste "borrar tareas completadas solas" al cuerpo de una nota (nunca al título, igual
    /// que la ventana): quita las líneas marcadas cuyo plazo haya vencido
    /// (<see cref="TaskCompletion.Prune"/>), guarda el resultado si cambió algo, empieza el reloj de las
    /// marcadas que no lo tenían y limpia los registros que ya no correspondan a ninguna tarea marcada.
    /// Devuelve si se borró alguna línea.
    /// </summary>
    public bool PruneExpiredCompletedTasks(Guid noteId, string currentText, TimeSpan delay)
    {
        var now = DateTimeOffset.UtcNow;
        // The caller read currentText a while ago; if a sync replaced the note since, pruning that old text and saving it with a new date would
        // bring the old text back over the remote one. Skip now and let the next pass (with fresh text) do it.
        if (GetById(noteId) is not { IsProtected: false } stored || stored.Text != currentText) return false;
        var (title, body) = NoteText.Split(currentText);
        var result = TaskCompletion.Prune(body, GetTaskCompletions(noteId), now, delay);

        foreach (var hash in result.HashesToClear) ClearTaskCompletion(noteId, hash);
        foreach (var hash in result.HashesToStart) RecordTaskCompletion(noteId, hash, now);

        if (result.Changed)
        {
            // The automatic deletion is the one edit nobody typed: the text with the tasks is always kept in the history first, ignoring the usual
            // gap between automatic versions (a recent version would otherwise leave the deleted lines nowhere). InsertVersion skips a duplicate.
            InsertVersion(noteId, stored.Text, now);
            // Conditional on the row not having changed since it was read above; a refused write is dropped and retried on the next pass.
            return WriteText(noteId, NoteText.Join(title, result.Text), now: null, expectedUpdatedAt: stored.UpdatedAt);
        }
        return false;
    }

    /// <summary>
    /// Barrido de todas las notas activas que no estén en <paramref name="skip"/> (las abiertas, que se
    /// podan desde su ventana: podarlas aquí dejaría la ventana con el texto viejo, que volvería a
    /// guardarse encima). Se salta las protegidas: se leen sin texto, y podarlas con él borraría sus
    /// relojes. Devuelve cuántas notas cambiaron.
    /// </summary>
    public int PruneExpiredCompletedTasksInActiveNotes(TimeSpan delay, IReadOnlySet<Guid> skip) =>
        PruneExpiredCompletedTasksInActiveNotes(deviceDelay: delay, skip);

    /// <summary>The same sweep with the rule of each note (see <see cref="CompletedTasksPolicyRules.DeleteDelay"/>): a note with its own delay deletes after that
    /// delay even on a device whose switch is off; a note left on «as in my settings» follows this device's switch and delay.</summary>
    public int PruneExpiredCompletedTasksInActiveNotes(AppSettings settings, IReadOnlySet<Guid> skip) =>
        PruneExpiredCompletedTasksInActiveNotes(CompletedTasksPolicyRules.DeviceDelay(settings), skip);

    private int PruneExpiredCompletedTasksInActiveNotes(TimeSpan? deviceDelay, IReadOnlySet<Guid> skip)
    {
        int changed = 0;
        foreach (var note in GetByState(NoteState.Active))
        {
            if (note.IsProtected || skip.Contains(note.Id)) continue;
            // Keep in place / move to the end never delete: that is what protects a shared list from another PC emptying it.
            if (CompletedTasksPolicyRules.DeleteDelay(note.CompletedTasks, note.CompletedTasksDelayMinutes, deviceDelay) is not { } delay) continue;
            if (PruneExpiredCompletedTasks(note.Id, note.Text, delay)) changed++;
        }
        return changed;
    }

    /// <summary>Told (with the id) when a row could not be read and was left out of a list; the app writes it to its log.</summary>
    public Action<string>? UnreadableNoteReported { get; set; }

    /// <summary>
    /// <see cref="ReadNote"/> for the lists: a row that does not decrypt or has a damaged field is skipped and reported, instead of making the
    /// dock, the manager, the sync and the automatic copy fail for every note because of one.
    /// </summary>
    private readonly HashSet<string> _reportedUnreadable = new();

    private Note? TryReadNote(SqliteDataReader reader, ref Exception? firstFailure)
    {
        try { return ReadNote(reader); }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or FormatException or ArgumentException or InvalidCastException or OverflowException)
        {
            string id = reader["Id"] as string ?? "?";
            // Once per note: the lists are read all the time (dock, manager, sync, copy) and a damaged row would fill the log.
            if (_reportedUnreadable.Add(id)) UnreadableNoteReported?.Invoke($"note {id} could not be read and was skipped: {ex.GetType().Name}");
            firstFailure ??= ex;
            return null;
        }
    }

    /// <summary>
    /// When NOTHING in a list could be read, the cause is the key (a wrong or lost one), not a damaged row: that still fails loudly, as the app's
    /// recovery path expects, instead of showing an empty dock.
    /// </summary>
    private void ThrowIfNothingReadable(int read, Exception? firstFailure)
    {
        // Judged on the whole table, not on this list: a damaged note alone in Archived (or the only active one) is not a wrong key.
        if (read == 0 && firstFailure is not null && !AnyNoteReadable())
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(firstFailure).Throw();
    }

    /// <summary>True when at least one stored text decrypts with the current key (it stops at the first one that does).</summary>
    private bool AnyNoteReadable()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EncryptedText, Nonce, Tag FROM Note WHERE IsProtected = 0;";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            try
            {
                _cipher.Decrypt(new EncryptedContent((byte[])reader["EncryptedText"], (byte[])reader["Nonce"], (byte[])reader["Tag"]));
                return true;
            }
            catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or InvalidCastException) { }
        }
        return false;
    }

    private Note ReadNote(SqliteDataReader reader)
    {
        var cipherText = (byte[])reader["EncryptedText"];
        var nonce = (byte[])reader["Nonce"];
        var tag = (byte[])reader["Tag"];
        bool isProtected = Convert.ToInt32(reader["IsProtected"]) != 0;
        var protectedContent = isProtected ? new ProtectedNoteContent
        {
            Salt = (string)reader["ProtectionSalt"],
            CipherText = (string)reader["ProtectionCipherText"],
            Nonce = (string)reader["ProtectionNonce"],
            Tag = (string)reader["ProtectionTag"]
        } : null;
        var text = isProtected ? string.Empty : _cipher.Decrypt(new EncryptedContent(cipherText, nonce, tag));

        return new Note
        {
            Id = Guid.Parse((string)reader["Id"]),
            Text = text,
            Color = (string)reader["Color"],
            CreatedAt = DateTimeOffset.Parse(
                (string)reader["CreatedAt"],
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind),
            UpdatedAt = DateTimeOffset.Parse(
                (string)reader["UpdatedAt"],
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind),
            State = Enum.Parse<NoteState>((string)reader["State"]),
            ScreenOrigin = (string)reader["ScreenOrigin"],
            DockPosition = ReadDockPosition(reader),
            IsProtected = isProtected,
            ProtectedContent = protectedContent,
            ProtectedTitle = isProtected && reader["ProtectedTitle"] is string title ? title : null,
            IsPinnedToTop = reader["PinnedToTop"] is long pinned && pinned != 0,
            CompletedTasks = ReadPolicy(reader).Policy,
            CompletedTasksDelayMinutes = ReadPolicy(reader).Minutes,
            IsUnlocked = !isProtected
        };
    }

    /// <summary>
    /// Posición del mazo si la consulta la trajo (los cuatro SELECT de notas la traen). Es null si
    /// la nota no tiene orden manual o si viene de un sobre de una versión anterior a que el orden
    /// se sincronizara: en ese caso conserva su orden local en vez de perderlo.
    /// </summary>
    // Policy and delay as stored: a policy 3 row without a valid delay reads as Default (never «delete now»).
    private static (CompletedTasksPolicy Policy, int Minutes) ReadPolicy(SqliteDataReader reader) =>
        CompletedTasksPolicyRules.Resolve(
            reader["CompletedTasks"] is long policy ? (CompletedTasksPolicy)policy : CompletedTasksPolicy.Default,
            reader["CompletedTasksDelay"] is long minutes ? (int)Math.Clamp(minutes, int.MinValue, int.MaxValue) : 0);

    private static double? ReadDockPosition(SqliteDataReader reader)
    {
        int index = reader.GetOrdinal("DockPosition");
        return reader.IsDBNull(index) ? null : reader.GetDouble(index);
    }
}
