using Microsoft.Data.Sqlite;

namespace Aldune.Core.Tests;

/// <summary>
/// Historial de versiones local de una nota: 20 como mucho, una cada 5 minutos de edición más una al cerrar, cifrado en la misma base,
/// sin sincronizar, restaurar guarda antes la versión actual.
/// Protected versions require the note's password.
/// </summary>
public sealed class NoteVersionHistoryTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"aldune-hist-{Guid.NewGuid():N}.db");
    private readonly NotesDatabase _database;
    private readonly NotesRepository _repo;

    public NoteVersionHistoryTests()
    {
        _database = new NotesDatabase(_path);
        _repo = new NotesRepository(_database, new ContentCipher(new byte[32]));
    }

    [Fact]
    public void TheFirstEditKeepsTheTextThatWasThereBefore()
    {
        var note = _repo.Create("original", "#EBD38B", "primary");

        _repo.UpdateText(note.Id, "changed");

        var versions = _repo.GetVersions(note.Id);
        Assert.Single(versions);
        Assert.Equal("original", versions[0].Text);
    }

    [Fact]
    public void EditsInsideTheIntervalDoNotAddVersions()
    {
        var note = _repo.Create("v0", "#EBD38B", "primary");
        _repo.UpdateText(note.Id, "v1");
        _repo.UpdateText(note.Id, "v2");
        _repo.UpdateText(note.Id, "v3");

        Assert.Single(_repo.GetVersions(note.Id));
    }

    [Fact]
    public void AnEditAfterTheIntervalKeepsTheTextBeforeIt()
    {
        var note = _repo.Create("v0", "#EBD38B", "primary");
        var t0 = DateTimeOffset.UtcNow;
        _repo.UpdateText(note.Id, "v1", t0);
        _repo.UpdateText(note.Id, "v2", t0.AddMinutes(6));

        Assert.Equal(new[] { "v1", "v0" }, _repo.GetVersions(note.Id).Select(v => v.Text));
    }

    [Fact]
    public void ClosingKeepsTheCurrentTextOnceAndNeverTwiceInARow()
    {
        var note = _repo.Create("v0", "#EBD38B", "primary");
        _repo.UpdateText(note.Id, "v1");

        _repo.RecordVersion(note.Id, force: true);
        _repo.RecordVersion(note.Id, force: true);

        Assert.Equal(new[] { "v1", "v0" }, _repo.GetVersions(note.Id).Select(v => v.Text));
    }

    [Fact]
    public void OnlyTheLast20VersionsAreKept()
    {
        var note = _repo.Create("v0", "#EBD38B", "primary");
        var t = DateTimeOffset.UtcNow;
        for (int i = 1; i <= 30; i++) _repo.UpdateText(note.Id, $"v{i}", t.AddMinutes(10 * i));

        var versions = _repo.GetVersions(note.Id);

        Assert.Equal(NoteVersionRules.MaxVersions, versions.Count);
        Assert.Equal("v29", versions[0].Text);
        Assert.Equal("v10", versions[^1].Text);
    }

    [Fact]
    public void RestoringKeepsTheCurrentTextFirstSoItCanBeUndone()
    {
        var note = _repo.Create("old", "#EBD38B", "primary");
        _repo.UpdateText(note.Id, "current");
        var old = _repo.GetVersions(note.Id).Single();

        Assert.True(_repo.RestoreVersion(note.Id, old.Id));

        Assert.Equal("old", _repo.GetById(note.Id)!.Text);
        Assert.Contains("current", _repo.GetVersions(note.Id).Select(v => v.Text));
    }

    [Fact]
    public void RestoringAVersionOfAnotherNoteOrAMissingOneDoesNothing()
    {
        var a = _repo.Create("a0", "#EBD38B", "primary");
        var b = _repo.Create("b0", "#EBD38B", "primary");
        _repo.UpdateText(a.Id, "a1");

        var aVersion = _repo.GetVersions(a.Id).Single();

        Assert.False(_repo.RestoreVersion(b.Id, aVersion.Id));
        Assert.False(_repo.RestoreVersion(a.Id, 9999));
        Assert.Equal("b0", _repo.GetById(b.Id)!.Text);
    }

    [Fact]
    public void ProtectedNotesDoNotExposeHistoryThroughTheUnprotectedApi()
    {
        var note = _repo.Create("secret", "#EBD38B", "primary");
        _repo.UpdateText(note.Id, "secret 2");
        Assert.NotEmpty(_repo.GetVersions(note.Id));

        _repo.Protect(note.Id, "password");
        _repo.UpdateProtectedText(note.Id, "secret 3", "password");

        Assert.Empty(_repo.GetVersions(note.Id));
        _repo.RecordVersion(note.Id, force: true);
        Assert.Empty(_repo.GetVersions(note.Id));
        Assert.NotEmpty(_repo.GetProtectedVersions(note.Id, "password"));

        // Simulate a plain history row left by an interrupted protection operation in an older release.
        using var cipher = new ContentCipher(new byte[32]);
        var oldVersion = cipher.Encrypt("legacy copy");
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO NoteVersion (NoteId, SavedAt, EncryptedText, Nonce, Tag)
            VALUES ($id, $at, $text, $nonce, $tag);
            """;
        command.Parameters.AddWithValue("$id", note.Id.ToString());
        command.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$text", oldVersion.CipherText);
        command.Parameters.AddWithValue("$nonce", oldVersion.Nonce);
        command.Parameters.AddWithValue("$tag", oldVersion.Tag);
        command.ExecuteNonQuery();
        Assert.Empty(_repo.GetVersions(note.Id));
        Assert.Equal("secret 2", Assert.Single(_repo.GetProtectedVersions(note.Id, "password")).Text);
        _ = new NotesDatabase(_path);
        command.CommandText = "SELECT COUNT(*) FROM NoteVersion WHERE NoteId = $id;";
        Assert.Equal(0L, (long)command.ExecuteScalar()!);
    }

    [Fact]
    public void ProtectedEditsKeepThePreviousTextWithTheSameIntervalAsNormalEdits()
    {
        var note = _repo.Create("first", "#EBD38B", "primary");
        var original = _repo.Protect(note.Id, "password");
        Assert.Empty(_repo.GetProtectedVersions(note.Id, "password"));

        var first = _repo.TryUpdateProtectedText(note.Id, "second", "password", original);
        Assert.True(first.Saved);
        _repo.UpdateProtectedText(note.Id, "third", "password");

        Assert.Equal("first", Assert.Single(_repo.GetProtectedVersions(note.Id, "password")).Text);
        Assert.Empty(_repo.GetProtectedVersions(note.Id, "wrong password"));
        _repo.RecordProtectedVersion(note.Id, "wrong password", force: true);
        Assert.Equal("first", Assert.Single(_repo.GetProtectedVersions(note.Id, "password")).Text);
    }

    [Fact]
    public void ProtectedVersionsRespectTheCapAndDoNotDuplicateTheLatestText()
    {
        var note = _repo.Create("v0", "#EBD38B", "primary");
        _repo.Protect(note.Id, "password");
        for (int i = 1; i <= NoteVersionRules.MaxVersions; i++)
        {
            _repo.UpdateProtectedText(note.Id, $"v{i}", "password");
            _repo.RecordProtectedVersion(note.Id, "password", force: true);
        }
        _repo.RecordProtectedVersion(note.Id, "password", force: true);

        var versions = _repo.GetProtectedVersions(note.Id, "password");
        Assert.Equal(NoteVersionRules.MaxVersions, versions.Count);
        Assert.Equal(Enumerable.Range(1, NoteVersionRules.MaxVersions).Reverse().Select(i => $"v{i}"),
            versions.Select(v => v.Text));
    }

    [Fact]
    public void RestoringProtectedHistoryRequiresThePasswordAndKeepsTheReplacedText()
    {
        var note = _repo.Create("first", "#EBD38B", "primary");
        var original = _repo.Protect(note.Id, "password");
        var saved = _repo.TryUpdateProtectedText(note.Id, "current", "password", original);
        var old = Assert.Single(_repo.GetProtectedVersions(note.Id, "password"));
        var another = _repo.Create("other", "#EBD38B", "primary");
        var anotherContent = _repo.Protect(another.Id, "password");

        Assert.False(_repo.RestoreVersion(note.Id, old.Id));
        Assert.False(_repo.RestoreProtectedVersion(note.Id, old.Id, "wrong password", saved.Content!).Saved);
        Assert.False(_repo.RestoreProtectedVersion(note.Id, old.Id, "password", original).Saved);
        Assert.False(_repo.RestoreProtectedVersion(another.Id, old.Id, "password", anotherContent).Saved);
        Assert.Empty(_repo.GetProtectedVersions(note.Id, "password", expected: original));
        _repo.RecordProtectedVersion(note.Id, "password", force: true, expected: original);
        Assert.True(_repo.TryUnlock(note.Id, "password", out var current));
        Assert.Equal("current", current!.Text);
        Assert.Single(_repo.GetProtectedVersions(note.Id, "password"));

        Assert.True(_repo.RestoreProtectedVersion(note.Id, old.Id, "password", saved.Content!).Saved);
        Assert.True(_repo.TryUnlock(note.Id, "password", out var restored));
        Assert.Equal("first", restored!.Text);
        Assert.Equal(new[] { "current", "first" }, _repo.GetProtectedVersions(note.Id, "password").Select(v => v.Text));
    }

    [Fact]
    public void ProtectedHistoryStaysWithTheLocalPasswordWhenSyncUsesTheSameSalt()
    {
        var note = _repo.Create("first", "#EBD38B", "primary");
        var original = _repo.Protect(note.Id, "password");
        _repo.UpdateProtectedText(note.Id, "local", "password");
        var remote = _repo.GetById(note.Id)!;
        remote.UpdatedAt = remote.UpdatedAt.AddMinutes(1);
        remote.ProtectedContent = original.Reprotect("remote", "password");

        _repo.ApplySyncNote(remote, "phone");
        Assert.Equal("first", Assert.Single(_repo.GetProtectedVersions(note.Id, "password")).Text);
        Assert.True(_repo.TryUnlock(note.Id, "password", out var current));
        Assert.Equal("remote", current!.Text);

        remote.UpdatedAt = remote.UpdatedAt.AddMinutes(1);
        remote.ProtectedContent = ProtectedNoteContent.Protect("remote changed password", "new password");
        _repo.ApplySyncNote(remote, "phone");
        Assert.Empty(_repo.GetProtectedVersions(note.Id, "password"));
        Assert.Empty(_repo.GetProtectedVersions(note.Id, "new password"));

        remote.UpdatedAt = remote.UpdatedAt.AddMinutes(1);
        remote.ProtectedContent = original.Reprotect("older password enabled again", "password");
        _repo.ApplySyncNote(remote, "phone");
        Assert.Empty(_repo.GetProtectedVersions(note.Id, "password"));
    }

    [Fact]
    public void ProtectedVersionsOnDiskRequireTheNotePasswordAndAreRemovedWhenProtectionEnds()
    {
        var note = _repo.Create("protected snapshot", "#EBD38B", "primary");
        _repo.Protect(note.Id, "password");
        _repo.UpdateProtectedText(note.Id, "changed", "password");

        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT ProtectionSalt, ProtectionCipherText, ProtectionNonce, ProtectionTag
            FROM ProtectedNoteVersion WHERE NoteId = $id;
            """;
        command.Parameters.AddWithValue("$id", note.Id.ToString());
        using (var reader = command.ExecuteReader())
        {
            Assert.True(reader.Read());
            var stored = new ProtectedNoteContent
            {
                Salt = reader.GetString(0), CipherText = reader.GetString(1),
                Nonce = reader.GetString(2), Tag = reader.GetString(3)
            };
            Assert.True(stored.TryUnprotect("password", out var text));
            Assert.Equal("protected snapshot", text);
            using var databaseCipher = new ContentCipher(new byte[32]);
            Assert.Throws<System.Security.Cryptography.AuthenticationTagMismatchException>(() =>
                databaseCipher.Decrypt(new EncryptedContent(Convert.FromBase64String(stored.CipherText),
                    Convert.FromBase64String(stored.Nonce), Convert.FromBase64String(stored.Tag))));
        }

        Assert.True(_repo.RemoveProtection(note.Id, "password"));
        Assert.Equal("changed", _repo.GetById(note.Id)!.Text);
        Assert.Empty(_repo.GetVersions(note.Id));
        using (var reader = command.ExecuteReader())
            Assert.False(reader.Read());

        _repo.Protect(note.Id, "password");
        _repo.UpdateProtectedText(note.Id, "changed again", "password");
        _repo.Delete(note.Id);
        using (var reader = command.ExecuteReader())
            Assert.False(reader.Read());
    }

    [Fact]
    public void ProtectedEditDoesNotCommitIfTheHistoryWriteFails()
    {
        var note = _repo.Create("previous", "#EBD38B", "primary");
        var protectedContent = _repo.Protect(note.Id, "password");
        using var connection = _database.OpenConnection();
        using (var trigger = connection.CreateCommand())
        {
            trigger.CommandText = """
                CREATE TRIGGER fail_protected_version BEFORE INSERT ON ProtectedNoteVersion
                BEGIN SELECT RAISE(ABORT, 'version write failed'); END;
                """;
            trigger.ExecuteNonQuery();
        }

        Assert.Throws<SqliteException>(() => _repo.TryUpdateProtectedText(note.Id, "changed", "password", protectedContent));
        Assert.True(_repo.TryUnlock(note.Id, "password", out var stored));
        Assert.Equal("previous", stored!.Text);
        Assert.Empty(_repo.GetProtectedVersions(note.Id, "password"));
    }

    [Fact]
    public void AnOlderDatabaseOpensItsExistingProtectedNotesAndStartsTheirHistoryOnTheFirstEdit()
    {
        var note = _repo.Create("existing protected note", "#EBD38B", "primary");
        _repo.Protect(note.Id, "password");
        using (var connection = _database.OpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                DROP TRIGGER ClearProtectedNoteVersionAfterDelete;
                DROP TRIGGER ClearProtectedNoteVersionAfterProtectionChange;
                DROP TABLE ProtectedNoteVersion;
                """;
            command.ExecuteNonQuery();
        }

        using var cipher = new ContentCipher(new byte[32]);
        var reopened = new NotesRepository(new NotesDatabase(_path), cipher);
        Assert.Empty(reopened.GetProtectedVersions(note.Id, "password"));
        reopened.UpdateProtectedText(note.Id, "new text after upgrading", "password");
        Assert.Equal("existing protected note", Assert.Single(reopened.GetProtectedVersions(note.Id, "password")).Text);
    }

    [Fact]
    public void TheTextIsStoredEncrypted()
    {
        var note = _repo.Create("topsecret-marker", "#EBD38B", "primary");
        _repo.UpdateText(note.Id, "other");
        TestPools.ReleaseFile(_path);

        var raw = File.ReadAllBytes(_path);
        Assert.DoesNotContain("topsecret-marker", System.Text.Encoding.UTF8.GetString(raw));
    }

    [Fact]
    public void DeletingTheNoteForeverDeletesItsHistory()
    {
        var note = _repo.Create("v0", "#EBD38B", "primary");
        _repo.UpdateText(note.Id, "v1");

        _repo.Delete(note.Id);

        Assert.Empty(_repo.GetVersions(note.Id));
    }

    [Fact]
    public void ASyncedOverwriteKeepsTheLocalTextThatIsAboutToBeReplaced()
    {
        var note = _repo.Create("local text", "#EBD38B", "primary");
        var remote = new Note
        {
            Id = note.Id, Text = "text from another device", Color = note.Color, CreatedAt = note.CreatedAt,
            UpdatedAt = DateTimeOffset.UtcNow.AddMinutes(1), State = NoteState.Active, ScreenOrigin = "primary"
        };

        _repo.ApplySyncNote(remote, "device-b");

        Assert.Equal("text from another device", _repo.GetById(note.Id)!.Text);
        Assert.Contains("local text", _repo.GetVersions(note.Id).Select(v => v.Text));
    }

    [Fact]
    public void TheHistoryItselfNeverTravelsInTheSyncEnvelope()
    {
        var note = _repo.Create("v0", "#EBD38B", "primary");
        _repo.UpdateText(note.Id, "v1");
        var key = new byte[32];

        var envelope = SyncEnvelopeCodec.CreateNote(_repo.GetById(note.Id)!, key, "d");
        var json = System.Text.Json.JsonSerializer.Serialize(envelope);

        Assert.DoesNotContain("version", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("v1", SyncEnvelopeCodec.DecryptNote(envelope, key).Text);
    }

    public void Dispose()
    {
        TestPools.ReleaseFile(_path);
        try { File.Delete(_path); } catch (IOException) { }
    }
}
