using System.Security.Cryptography;

namespace Aldune.Core.Tests;

/// <summary>
/// Importing a profile code gives the profile the name the code carries, so the person who joined sees "Familia" and not "Sync link 2"
/// (the interface creates the profile with an automatic name first). A name somebody typed is never overwritten.
/// </summary>
public sealed class SyncImportProfileNameTests : IDisposable
{
    private const string AutoName = "Sync link 2";
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"aldune-importname-{Guid.NewGuid():N}");
    private readonly AppSettings _settings = new();
    private readonly SyncService _sync;

    public SyncImportProfileNameTests()
    {
        Directory.CreateDirectory(_root);
        var repository = new NotesRepository(new NotesDatabase(Path.Combine(_root, "notes.db")), new ContentCipher(new byte[32]));
        _sync = new SyncService(repository, _settings, new SettingsService(Path.Combine(_root, "settings.json")));
    }

    private static string CodeNamed(string? name) => SyncShareCodeCodec.Encode(
        RandomNumberGenerator.GetBytes(32), SyncScopeKind.Tag, Array.Empty<Guid>(), name, SyncTransportKind.Folder, null, "familia");

    [Fact]
    public void AnAutomaticallyNamedProfileTakesTheNameOfTheCode()
    {
        SyncProfileStore.Create(_settings, AutoName);

        var name = _sync.ImportSyncCode(CodeNamed("Familia"), AutoName);

        Assert.Equal("Familia", name);
        Assert.Equal("Familia", SyncProfileStore.GetActive(_settings).Name);
    }

    [Fact]
    public void ANameTheUserTypedIsKept()
    {
        SyncProfileStore.Create(_settings, "Casa de mis padres");

        var name = _sync.ImportSyncCode(CodeNamed("Familia"), AutoName);

        Assert.Equal("Casa de mis padres", name);
        Assert.Equal("Casa de mis padres", SyncProfileStore.GetActive(_settings).Name);
    }

    [Fact]
    public void ACodeWithoutNameChangesNothing()
    {
        SyncProfileStore.Create(_settings, AutoName);

        var name = _sync.ImportSyncCode(CodeNamed(null), AutoName);

        Assert.Equal(AutoName, name);
    }

    [Fact]
    public void WithoutAnAutomaticNameTheProfileIsNeverRenamed()
    {
        SyncProfileStore.Create(_settings, AutoName);

        _sync.ImportSyncCode(CodeNamed("Familia"));

        Assert.Equal(AutoName, SyncProfileStore.GetActive(_settings).Name);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }
}
