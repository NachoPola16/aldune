using Aldune.Core;

namespace Aldune.Core.Tests;

public sealed class SyncInviteTests
{
    [Fact]
    public void FormatThenParseRoundTrips()
    {
        var text = SyncInvite.Format("https://aldune.example.com/", "abc_DEF-123");

        Assert.True(SyncInvite.TryParse(text, out var url, out var code));
        Assert.Equal("https://aldune.example.com/", url);
        Assert.Equal("abc_DEF-123", code);
    }

    [Fact]
    public void ParseToleratesWhatAChatAdds()
    {
        var text = SyncInvite.Format("https://aldune.example.com/", "the-code");
        var wrapped = "  " + text[..20] + "\r\n " + text[20..] + "  ";

        Assert.True(SyncInvite.TryParse(wrapped, out _, out var code));
        Assert.Equal("the-code", code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("aldune-invite:")]
    [InlineData("aldune-invite:!!!not-base64!!!")]
    [InlineData("aldune-invite:e30")] // {} : no url, no code
    public void ParseRefusesGarbage(string? text)
    {
        Assert.False(SyncInvite.TryParse(text, out _, out _));
    }

    [Theory]
    [InlineData("file:///c:/secret")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/")]
    public void ParseNeverAcceptsAnAddressThatIsNotHttp(string url)
    {
        Assert.False(SyncInvite.TryParse(SyncInvite.Format(url, "code"), out _, out _));
    }

    [Fact]
    public void ParseRefusesAnAbsurdlyLongText()
    {
        Assert.False(SyncInvite.TryParse(SyncInvite.Prefix + new string('A', 10_000), out _, out _));
    }
}

public sealed class SyncSpaceOriginTests
{
    [Theory]
    [InlineData("https://sync.example.com")]
    [InlineData("https://sync.example.com/")]
    [InlineData("http://192.168.1.73:8080/")]
    public void ACleanOrigin_IsAccepted(string url) => Assert.True(SyncInvite.IsCleanOrigin(url));

    [Theory]
    [InlineData("https://trusted.example.com@evil.example.net/")]
    [InlineData("https://user:pass@sync.example.com/")]
    [InlineData("https://sync.example.com/base/")]
    [InlineData("https://sync.example.com/?x=1")]
    [InlineData("https://sync.example.com/#frag")]
    [InlineData("ftp://sync.example.com/")]
    [InlineData("not a url")]
    [InlineData("")]
    public void AnythingElse_IsRejected(string url) => Assert.False(SyncInvite.IsCleanOrigin(url));
}

public sealed class SyncJoinWithInvitationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"aldune-join-{Guid.NewGuid():N}");

    public SyncJoinWithInvitationTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        // The SQLite pool keeps notes.db open until it is cleared: without this Windows refuses to delete the folder.
        TestPools.ReleaseDirectory(_root);
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private (SyncService Sync, AppSettings Settings) Create()
    {
        var settingsService = new SettingsService(Path.Combine(_root, "settings.json"));
        var settings = new AppSettings();
        var repository = new NotesRepository(new NotesDatabase(Path.Combine(_root, "notes.db")), new ContentCipher(new byte[32]));
        return (new SyncService(repository, settings, settingsService), settings);
    }

    [Fact]
    public void JoiningCreatesANewServerProfileWithItsOwnLocalKey()
    {
        var (sync, settings) = Create();
        SyncProfileStore.Ensure(settings);
        var before = settings.SyncProfiles.Count;

        var profile = sync.JoinWithInvitation("Servidor de Nacho", "https://aldune.example.com/", "the-token-from-the-invitation-long");

        Assert.Equal(before + 1, settings.SyncProfiles.Count);
        Assert.Equal(profile.Id, settings.ActiveSyncProfileId);
        Assert.Equal(SyncTransportKind.Server, settings.SyncTransport);
        Assert.Equal("https://aldune.example.com/", settings.SyncServerUrl);
        Assert.Equal("the-token-from-the-invitation-long", sync.GetServerToken());
        Assert.NotNull(settings.WrappedSyncKey);
        Assert.True(settings.SyncEnabled);
    }

    [Fact]
    public void JoiningASharedSpaceCreatesItsTagAndKeepsTheSharedKey()
    {
        var (sync, settings) = Create();
        var key = Enumerable.Repeat((byte)42, 32).ToArray();

        var profile = sync.JoinWithInvitation("Family space", "https://aldune.example.com/", "the-token-from-the-invitation-long",
            "Family", key);

        Assert.Equal(SyncScopeKind.Tag, profile.SyncScope);
        Assert.Equal("Family", profile.SyncTag);
        Assert.Equal(key, SyncKeyFormat.Decode(sync.GetOrCreateSyncCode()));
        var repository = new NotesRepository(new NotesDatabase(Path.Combine(_root, "notes.db")), new ContentCipher(new byte[32]));
        Assert.Contains("Family", repository.GetAllTags());
    }

    [Fact]
    public void SharedSpaceCheckAuthenticatesTheKeyAndTheSpaceTag()
    {
        var key = Enumerable.Repeat((byte)42, 32).ToArray();
        var now = DateTimeOffset.UtcNow;
        var note = new Note { Id = Guid.NewGuid(), Text = "Family note", Color = "Default", Tags = ["space-family"],
            CreatedAt = now, UpdatedAt = now, State = NoteState.Active, ScreenOrigin = "" };
        var envelope = SyncEnvelopeCodec.CreateNote(note, key, "sender");
        var store = new ReadOnlyStore([new SyncRemoteObject(envelope, [])]);

        Assert.True(SyncService.CanReadSharedSpace(store, "space-family", key));
        Assert.False(SyncService.CanReadSharedSpace(store, "space-other", key));
        Assert.False(SyncService.CanReadSharedSpace(store, "space-family", new byte[32]));
        Assert.True(SyncService.CanReadSharedSpace(new ReadOnlyStore([]), "space-family", key));
    }

    private sealed class ReadOnlyStore(IReadOnlyList<SyncRemoteObject> objects) : ISyncTransport
    {
        public IReadOnlyList<SyncRemoteObject> ReadAll() => objects;
        public void Write(SyncEnvelope envelope) => throw new InvalidOperationException();
        public void Delete(Guid noteId) => throw new InvalidOperationException();
    }

    [Fact]
    public void ASpaceAlreadyHeldOnAnotherServerIsDetected_ButNotOnTheSameOneNorAnotherSpace()
    {
        var (sync, _) = Create();
        sync.JoinWithInvitation("Family", "https://sync.example.com/", "the-token-from-the-invitation-long", "space-u-abcd1234",
            Enumerable.Repeat((byte)7, 32).ToArray());
        // A later profile for something else must not hide it: the held space is in the list, not only in the active profile.
        sync.JoinWithInvitation("Work", "https://work.example.com/", "another-token-from-an-invitation-long", "space-u-00ff00ff",
            Enumerable.Repeat((byte)8, 32).ToArray());

        Assert.True(sync.HoldsSpaceOnAnotherServer("space-u-abcd1234", "https://evil.example.net/"));
        Assert.True(sync.HoldsSpaceOnAnotherServer("SPACE-U-ABCD1234", "https://sync.example.com:8443/"));
        Assert.False(sync.HoldsSpaceOnAnotherServer("space-u-abcd1234", "https://sync.example.com"));
        Assert.False(sync.HoldsSpaceOnAnotherServer("space-u-abcd1234", "https://SYNC.example.com/"));
        Assert.False(sync.HoldsSpaceOnAnotherServer("space-u-99999999", "https://evil.example.net/"));
    }

    [Fact]
    public void ThePlainNotesAreNotAHeldSpace_AndTheNotesOfASpaceAreCounted()
    {
        var (sync, settings) = Create();
        // The first profile keeps «all notes»: it holds no space, whatever its server is.
        SyncProfileStore.Ensure(settings);
        settings.SyncProfiles[0].SyncServerUrl = "https://mine.example.com/";
        Assert.False(sync.HoldsSpaceOnAnotherServer("space-u-abcd1234", "https://evil.example.net/"));

        var repository = new NotesRepository(new NotesDatabase(Path.Combine(_root, "notes.db")), new ContentCipher(new byte[32]));
        Assert.Equal(0, sync.CountNotesOfSpace("space-u-abcd1234"));
        var one = repository.Create("a", "#EBD38B", "primary");
        var two = repository.Create("b", "#EBD38B", "primary");
        repository.Create("c", "#EBD38B", "primary");
        repository.SetTags(one.Id, ["space-u-abcd1234"]);
        repository.SetTags(two.Id, ["Space-U-ABCD1234"]);

        Assert.Equal(2, sync.CountNotesOfSpace("space-u-abcd1234"));
        repository.SetState(two.Id, NoteState.Trashed);
        Assert.Equal(1, sync.CountNotesOfSpace("space-u-abcd1234"));
    }

    [Fact]
    public void JoiningLeavesTheExistingProfileAlone()
    {
        var (sync, settings) = Create();
        SyncProfileStore.Ensure(settings);
        var first = settings.SyncProfiles[0];
        first.SyncServerUrl = "https://mine.example.com/";

        sync.JoinWithInvitation("Otro", "https://aldune.example.com/", "the-token-from-the-invitation-long");

        Assert.Equal("https://mine.example.com/", first.SyncServerUrl);
    }
}
