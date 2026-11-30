using Microsoft.Data.Sqlite;

namespace Aldune.Core;

public sealed partial class NotesRepository
{
    public IReadOnlyList<NoteVersion> GetProtectedVersions(Guid id, string password, ProtectedNoteContent? expected = null)
    {
        using var connection = _database.OpenConnection();
        var current = ReadProtectedContent(connection, null, id);
        if (current is null || (expected is not null && !SameProtectedContent(current, expected)) ||
            !current.TryOpen(password, out var cipher, out _)) return [];

        using (cipher)
        {
            using var transaction = connection.BeginTransaction(deferred: true);
            if (!MatchesProtection(connection, transaction, id, current)) return [];
            using var command = SelectProtectedVersions(connection, transaction, id, current.Salt);
            using var rows = command.ExecuteReader();
            var versions = new List<NoteVersion>();
            while (rows.Read())
            {
                if (ReadVersionContent(rows, current.Salt).TryRead(cipher, out var text))
                    versions.Add(new NoteVersion(rows.GetInt64(0), id, ParseDate(rows.GetString(1)), text));
            }
            return versions;
        }
    }

    public void RecordProtectedVersion(Guid id, string password, bool force = false, ProtectedNoteContent? expected = null)
    {
        using var connection = _database.OpenConnection();
        var current = ReadProtectedContent(connection, null, id);
        if (current is null || (expected is not null && !SameProtectedContent(current, expected)) ||
            !current.TryOpen(password, out var cipher, out var text)) return;

        using (cipher)
        {
            using var transaction = connection.BeginTransaction();
            if (!MatchesProtection(connection, transaction, id, current)) return;
            KeepProtectedVersion(connection, transaction, id, current, text, cipher, DateTimeOffset.UtcNow, force);
            transaction.Commit();
        }
    }

    public ProtectedSaveResult RestoreProtectedVersion(Guid id, long versionId, string password, ProtectedNoteContent expected)
    {
        if (!expected.TryOpen(password, out var cipher, out var previousText)) return new ProtectedSaveResult(false, null);
        using (cipher)
        {
            using var connection = _database.OpenConnection();
            using var transaction = connection.BeginTransaction();
            if (!MatchesProtection(connection, transaction, id, expected)) return new ProtectedSaveResult(false, null);
            string newText;
            using (var command = SelectProtectedVersions(connection, transaction, id, expected.Salt, versionId))
            using (var rows = command.ExecuteReader())
            {
                if (!rows.Read() || !ReadVersionContent(rows, expected.Salt).TryRead(cipher, out newText))
                    return new ProtectedSaveResult(false, null);
            }

            var restored = WriteProtectedText(connection, transaction, id, expected, previousText, newText, cipher, forceHistory: true);
            if (restored.Saved) transaction.Commit();
            return restored;
        }
    }

    private ProtectedSaveResult WriteProtectedText(SqliteConnection connection, SqliteTransaction transaction, Guid id,
        ProtectedNoteContent current, string previousText, string newText, ContentCipher cipher, bool forceHistory)
    {
        var at = DateTimeOffset.UtcNow;
        var updated = current.WithText(newText, cipher);
        if (!UpdateProtectionColumns(connection, transaction, id, updated, at, current))
            return new ProtectedSaveResult(false, null);
        if (forceHistory || previousText != newText)
            KeepProtectedVersion(connection, transaction, id, current, previousText, cipher, at, forceHistory);
        return new ProtectedSaveResult(true, updated);
    }

    private static void KeepProtectedVersion(SqliteConnection connection, SqliteTransaction transaction, Guid id,
        ProtectedNoteContent content, string text, ContentCipher cipher, DateTimeOffset at, bool force)
    {
        using (var latest = SelectProtectedVersions(connection, transaction, id, content.Salt, limit: 1))
        using (var rows = latest.ExecuteReader())
        {
            if (rows.Read())
            {
                if (!force && at - ParseDate(rows.GetString(1)) < NoteVersionRules.MinInterval) return;
                var previous = ReadVersionContent(rows, content.Salt);
                if (SameProtectedContent(content, previous) || (previous.TryRead(cipher, out var savedText) && savedText == text))
                    return;
            }
        }

        // The current envelope already authenticates this exact text. Keep it under the password key.
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO ProtectedNoteVersion (NoteId, SavedAt, ProtectionSalt, ProtectionCipherText, ProtectionNonce, ProtectionTag)
            VALUES ($id, $savedAt, $salt, $cipher, $nonce, $tag);
            DELETE FROM ProtectedNoteVersion WHERE NoteId = $id
              AND Id NOT IN (SELECT Id FROM ProtectedNoteVersion WHERE NoteId = $id ORDER BY Id DESC LIMIT $max);
            """;
        command.Parameters.AddWithValue("$id", id.ToString());
        command.Parameters.AddWithValue("$savedAt", at.ToString("O"));
        command.Parameters.AddWithValue("$salt", content.Salt);
        command.Parameters.AddWithValue("$cipher", content.CipherText);
        command.Parameters.AddWithValue("$nonce", content.Nonce);
        command.Parameters.AddWithValue("$tag", content.Tag);
        command.Parameters.AddWithValue("$max", NoteVersionRules.MaxVersions);
        command.ExecuteNonQuery();
    }

    private static SqliteCommand SelectProtectedVersions(SqliteConnection connection, SqliteTransaction transaction, Guid id,
        string salt, long? versionId = null, int limit = NoteVersionRules.MaxVersions)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT Id, SavedAt, ProtectionCipherText, ProtectionNonce, ProtectionTag FROM ProtectedNoteVersion
            WHERE NoteId = $id AND ProtectionSalt = $salt AND ($versionId IS NULL OR Id = $versionId)
            ORDER BY Id DESC LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$id", id.ToString());
        command.Parameters.AddWithValue("$salt", salt);
        command.Parameters.AddWithValue("$versionId", (object?)versionId ?? DBNull.Value);
        command.Parameters.AddWithValue("$limit", limit);
        return command;
    }

    private static ProtectedNoteContent ReadVersionContent(SqliteDataReader row, string salt) => new()
    {
        Salt = salt,
        CipherText = row.GetString(2),
        Nonce = row.GetString(3),
        Tag = row.GetString(4)
    };

    private static ProtectedNoteContent? ReadProtectedContent(SqliteConnection connection, SqliteTransaction? transaction, Guid id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT ProtectionSalt, ProtectionCipherText, ProtectionNonce, ProtectionTag FROM Note WHERE Id = $id AND IsProtected = 1;
            """;
        command.Parameters.AddWithValue("$id", id.ToString());
        using var row = command.ExecuteReader();
        if (!row.Read() || row.IsDBNull(0) || row.IsDBNull(1) || row.IsDBNull(2) || row.IsDBNull(3)) return null;
        return new ProtectedNoteContent
        {
            Salt = row.GetString(0),
            CipherText = row.GetString(1),
            Nonce = row.GetString(2),
            Tag = row.GetString(3)
        };
    }

    private static bool MatchesProtection(SqliteConnection connection, SqliteTransaction transaction, Guid id, ProtectedNoteContent expected) =>
        ReadProtectedContent(connection, transaction, id) is { } current && SameProtectedContent(current, expected);

    private static void AddExpectedProtectionParameters(SqliteCommand command, ProtectedNoteContent? expected)
    {
        command.Parameters.AddWithValue("$expectedSalt", (object?)expected?.Salt ?? DBNull.Value);
        command.Parameters.AddWithValue("$expectedCipher", (object?)expected?.CipherText ?? DBNull.Value);
        command.Parameters.AddWithValue("$expectedNonce", (object?)expected?.Nonce ?? DBNull.Value);
        command.Parameters.AddWithValue("$expectedTag", (object?)expected?.Tag ?? DBNull.Value);
    }
}
