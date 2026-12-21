namespace Aldune.Core.Tests;

/// <summary>
/// One device signs with one id in every sync profile. With a different id per profile, a note edited here and relayed
/// through another device by the other profile carried two authors, so the same-device rule of the conflict check
/// could not tell successive edits of this device from concurrent ones.
/// </summary>
public sealed class SyncDeviceIdTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"aldune-sync-deviceid-{Guid.NewGuid():N}");
    private readonly List<string> _databases = [];

    private static AppSettings TwoProfilesWithIds(string? first, string? second)
    {
        var settings = new AppSettings { SyncEnabled = true, SyncDeviceId = first };
        SyncProfileStore.Ensure(settings);
        var other = SyncProfileStore.Create(settings, "Familia");
        other.SyncDeviceId = second;
        settings.ActiveSyncProfileId = settings.SyncProfiles[0].Id;
        SyncProfileStore.LoadActiveToLegacy(settings);
        return settings;
    }

    [Fact]
    public void UnifyDeviceIds_GivesEveryProfileTheIdOfTheFirstOne()
    {
        var settings = TwoProfilesWithIds("aaaa", "bbbb");

        Assert.True(SyncProfileStore.UnifyDeviceIds(settings));

        Assert.All(settings.SyncProfiles, profile => Assert.Equal("aaaa", profile.SyncDeviceId));
        Assert.Equal("aaaa", settings.SyncDeviceId);
        Assert.False(SyncProfileStore.UnifyDeviceIds(settings)); // idempotent
    }

    [Fact]
    public void UnifyDeviceIds_FillsEmptyOnesFromTheFirstProfileThatHasAnId()
    {
        var settings = TwoProfilesWithIds(null, "bbbb");

        Assert.True(SyncProfileStore.UnifyDeviceIds(settings));

        Assert.All(settings.SyncProfiles, profile => Assert.Equal("bbbb", profile.SyncDeviceId));
        Assert.Equal("bbbb", settings.SyncDeviceId);
    }

    [Fact]
    public void UnifyDeviceIds_WithNoIdAnywhere_ChangesNothing()
    {
        var settings = TwoProfilesWithIds(null, null);

        Assert.False(SyncProfileStore.UnifyDeviceIds(settings));

        Assert.All(settings.SyncProfiles, profile => Assert.True(string.IsNullOrEmpty(profile.SyncDeviceId)));
    }

    [Fact]
    public void UnifyDeviceIds_LeavesLegacySettingsWithoutProfilesAlone()
    {
        var settings = new AppSettings { SyncProfiles = [], SyncDeviceId = "solo" };

        Assert.False(SyncProfileStore.UnifyDeviceIds(settings));

        Assert.Equal("solo", settings.SyncDeviceId);
    }

    [Fact]
    public void ANoteEditedHereAndRelayedByAnotherDevice_DoesNotConflictWithTheNextEditHere()
    {
        // The real case: this device (A) has two profiles that each signed with their own id. It edits a shared list and
        // only profile P reaches the store; the phone (B) relays that version into profile F's store. A's next edit
        // then meets, in F, a version signed by A's other id and rewrites the same line.
        var folderP = Path.Combine(_root, "store-p");
        var folderF = Path.Combine(_root, "store-f");
        Directory.CreateDirectory(folderP);
        Directory.CreateDirectory(folderF);
        var keyP = DatabaseKeyProvider.GenerateKey();
        var keyF = DatabaseKeyProvider.GenerateKey();

        var a = CreateDevice("a", folderP, keyP, folderF, keyF, idP: "aaaa0000aaaa0000aaaa0000aaaa0000", idF: "aaaa1111aaaa1111aaaa1111aaaa1111");
        var b = CreateDevice("b", folderP, keyP, folderF, keyF, idP: "bbbb0000bbbb0000bbbb0000bbbb0000", idF: "bbbb0000bbbb0000bbbb0000bbbb0000");

        var note = a.Repository.Create("compra\npan", "#EBD38B", "primary");
        Assert.True(a.Sync.Synchronize().Succeeded);
        Assert.True(b.Sync.Synchronize().Succeeded);
        Assert.Equal(a.Settings.SyncProfiles[0].SyncDeviceId, a.Settings.SyncProfiles[1].SyncDeviceId);

        // A edits and only profile P is reachable (F is switched off for this pass).
        a.Repository.UpdateText(note.Id, "compra\npan integral");
        a.Settings.SyncProfiles[1].SyncEnabled = false;
        Assert.True(a.Sync.Synchronize().Succeeded);
        a.Settings.SyncProfiles[1].SyncEnabled = true;

        // B receives it through P and relays it into F's store, keeping A as the author.
        Assert.True(b.Sync.Synchronize().Succeeded);

        // A edits the same line again, then reaches both stores.
        Thread.Sleep(20);
        a.Repository.UpdateText(note.Id, "compra\npan de molde");
        var result = a.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(0, result.ConflictsResolved);
        Assert.Empty(a.Sync.GetConflicts());
        Assert.Contains(a.Repository.GetVersions(note.Id), version => version.Text == "compra\npan integral");
        Assert.True(b.Sync.Synchronize().Succeeded);
        Assert.Empty(b.Sync.GetConflicts());
        Assert.Equal("compra\npan de molde", b.Repository.GetById(note.Id)!.Text);
        for (int round = 0; round < 2; round++)
        {
            foreach (var device in new[] { a, b })
            {
                var quiet = device.Sync.Synchronize();
                Assert.True(quiet.Succeeded, quiet.Error);
                Assert.Equal(0, quiet.ConflictsResolved);
            }
        }
    }

    [Fact]
    public void VersionsAlreadyInTheStoreUnderTheOldId_ConvergeWithoutAConflict()
    {
        var folderP = Path.Combine(_root, "old-p");
        var folderF = Path.Combine(_root, "old-f");
        Directory.CreateDirectory(folderP);
        Directory.CreateDirectory(folderF);
        var keyP = DatabaseKeyProvider.GenerateKey();
        var keyF = DatabaseKeyProvider.GenerateKey();
        var a = CreateDevice("a2", folderP, keyP, folderF, keyF, idP: "aaaa0000aaaa0000aaaa0000aaaa0000", idF: "aaaa1111aaaa1111aaaa1111aaaa1111");

        var note = a.Repository.Create("compra\npan", "#EBD38B", "primary");
        // The store of F already holds this very version signed with the id this device used to have there.
        new FolderSyncTransport(folderF).Write(SyncEnvelopeCodec.CreateNote(a.Repository.GetAllForSync().Single(), keyF, "aaaa1111aaaa1111aaaa1111aaaa1111"));

        for (int round = 0; round < 3; round++)
        {
            var result = a.Sync.Synchronize();
            Assert.True(result.Succeeded, result.Error);
            Assert.Equal(0, result.ConflictsResolved);
        }

        Assert.Empty(a.Sync.GetConflicts());
        Assert.Equal("compra\npan", a.Repository.GetById(note.Id)!.Text);
    }

    private Device CreateDevice(string name, string folderP, byte[] keyP, string folderF, byte[] keyF, string idP, string idF)
    {
        var deviceRoot = Path.Combine(_root, name);
        Directory.CreateDirectory(deviceRoot);
        var settings = new AppSettings
        {
            SyncEnabled = true, SyncTransport = SyncTransportKind.Folder, SyncFolderPath = folderP, SyncDeviceId = idP,
            SyncAutomatically = true, WrappedSyncKey = DatabaseKeyProvider.Wrap(keyP),
        };
        SyncProfileStore.Ensure(settings);
        var second = SyncProfileStore.Create(settings, "Familia");
        second.SyncEnabled = true;
        second.SyncTransport = SyncTransportKind.Folder;
        second.SyncFolderPath = folderF;
        second.SyncDeviceId = idF;
        second.SyncAutomatically = true;
        second.WrappedSyncKey = DatabaseKeyProvider.Wrap(keyF);
        settings.ActiveSyncProfileId = settings.SyncProfiles[0].Id;
        SyncProfileStore.LoadActiveToLegacy(settings);

        var settingsService = new SettingsService(Path.Combine(deviceRoot, "settings.json"));
        settingsService.Save(settings);
        var databasePath = Path.Combine(deviceRoot, "notes.db");
        _databases.Add(databasePath);
        var repository = new NotesRepository(new NotesDatabase(databasePath), new ContentCipher(new byte[32]));
        return new Device(repository, settings, new SyncService(repository, settings, settingsService));
    }

    public void Dispose()
    {
        foreach (var database in _databases)
        {
            using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = database }.ToString());
            Microsoft.Data.Sqlite.SqliteConnection.ClearPool(connection);
        }
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private sealed record Device(NotesRepository Repository, AppSettings Settings, SyncService Sync);
}
