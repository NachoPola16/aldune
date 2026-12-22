using System.Net;
using System.Security.Cryptography;

namespace Aldune.Core.Tests;

/// <summary>One damaged, refused or unwritable thing in the store must not stop the sync of everything else.</summary>
public sealed class SyncUltraReviewTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"aldune-ultra-{Guid.NewGuid():N}");
    private readonly ContentCipher _cipher = new(RandomNumberGenerator.GetBytes(32));

    public void Dispose()
    {
        _cipher.Dispose();
        TestPools.ReleaseDirectory(_dir);
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private sealed class RefusingTransport(Guid refused) : ISyncTransport
    {
        public List<Guid> Written { get; } = new();
        public IReadOnlyList<SyncRemoteObject> ReadAll() => Array.Empty<SyncRemoteObject>();
        public void Write(SyncEnvelope envelope)
        {
            if (envelope.NoteId == refused)
                throw new HttpRequestException("too large", null, HttpStatusCode.RequestEntityTooLarge);
            Written.Add(envelope.NoteId);
        }
        public void Delete(Guid noteId) { }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ARefusedNote_DoesNotStopTheOthers(int refusedIndex)
    {
        Directory.CreateDirectory(_dir);
        var repository = new NotesRepository(new NotesDatabase(Path.Combine(_dir, "notes.db")), _cipher);
        var settings = new AppSettings { SyncEnabled = true, SyncTransport = SyncTransportKind.Folder, SyncFolderPath = _dir };
        var service = new SyncService(repository, settings, new SettingsService(Path.Combine(_dir, "settings.json")));
        service.GetOrCreateSyncCode();
        Guid[] ids = [repository.Create("uno", "#EBD38B", "primary").Id, repository.Create("dos", "#EBD38B", "primary").Id];
        var transport = new RefusingTransport(ids[refusedIndex]);
        service.TransportFactoryOverride = () => transport;

        var result = service.Synchronize();

        Assert.False(result.Succeeded);
        Assert.Equal(new[] { ids[1 - refusedIndex] }, transport.Written);
        Assert.False(repository.GetSyncBases().ContainsKey(ids[refusedIndex]));
        Assert.True(repository.GetSyncBases().ContainsKey(ids[1 - refusedIndex]));
    }

    [Theory]
    [InlineData(11, 16)]
    [InlineData(12, 15)]
    public void AWrongNonceOrTagLength_IsACryptographicFailure(int nonce, int tag)
    {
        var broken = new EncryptedContent(new byte[4], new byte[nonce], new byte[tag]);

        Assert.Throws<CryptographicException>(() => _cipher.Decrypt(broken));
    }

    [Fact]
    public void ATruncatedFileInTheFolder_IsReplaced()
    {
        var transport = new FolderSyncTransport(_dir);
        var envelope = new SyncEnvelope { NoteId = Guid.NewGuid(), UpdatedAt = DateTimeOffset.UtcNow, DeviceId = "device", CipherText = "AAAA", Nonce = "AAAAAAAAAAAAAAAA", Tag = "AAAAAAAAAAAAAAAAAAAAAA==" };
        transport.Write(envelope);
        var file = Directory.GetFiles(_dir, "*.json", SearchOption.AllDirectories).Single();
        File.WriteAllText(file, "{\"noteId\":");

        transport.Write(envelope);

        Assert.Single(transport.ReadAll());
    }

    [Fact]
    public async Task AServerUrlWithASubPath_KeepsItsLastSegment()
    {
        using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var requestLine = Task.Run(() =>
        {
            using var client = listener.AcceptTcpClient();
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream);
            var first = reader.ReadLine();
            while (!string.IsNullOrEmpty(reader.ReadLine())) { }
            stream.Write("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\n[]"u8);
            return first;
        });
        using var transport = new HttpSyncTransport($"http://127.0.0.1:{port}/aldune", "token");

        transport.ReadAll();

        Assert.Equal("GET /aldune/api/v1/objects HTTP/1.1", await requestLine);
    }
}
