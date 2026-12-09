using System.Net;
using System.Security.Cryptography;
using System.Text;
using Aldune.Core;

namespace Aldune.Core.Tests;

public class UpdateDownloaderTests : IDisposable
{
    private const string Tag = "v3.6.1";
    private const string FileName = "Aldune-Setup-3.6.1.0.exe";
    private const string Base = "https://example.test/dl/";

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly string _dir = Directory.CreateTempSubdirectory("aldune-dl-test").FullName;
    private readonly byte[] _installer = RandomNumberGenerator.GetBytes(1_200_000);
    private readonly Dictionary<string, Func<HttpResponseMessage>> _routes = new();

    public UpdateDownloaderTests() => Publish();

    public void Dispose()
    {
        _key.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private static string Sha(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private void Publish(byte[]? served = null, string? sha = null, long? size = null, string? signWith = null)
    {
        var json = $"{{\"v\":1,\"tag\":\"{Tag}\",\"version\":\"3.6.1\",\"file\":\"{FileName}\"," +
                   $"\"sha256\":\"{sha ?? Sha(_installer)}\",\"size\":{size ?? _installer.Length}}}";
        var bytes = Encoding.UTF8.GetBytes(json);
        var sig = Convert.ToBase64String(_key.SignData(bytes, HashAlgorithmName.SHA256));
        _routes[Base + Tag + "/update-manifest.json"] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        _routes[Base + Tag + "/update-manifest.sig"] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(signWith ?? sig) };
        _routes[Base + Tag + "/" + FileName] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(served ?? _installer) };
    }

    private UpdateDownloader Downloader() =>
        new(new HttpClient(new RouteHandler(_routes)), Base, [Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo())]);

    private static ReleaseUpdate Update(string tag = Tag) =>
        new(new Version(3, 6, 1), new Uri("https://github.com/NachoPola16/aldune/releases/tag/" + tag), tag);

    [Fact]
    public async Task Download_ReturnsAVerifiedInstallerAndReportsProgress()
    {
        var reports = new List<double>();
        var result = await Downloader().DownloadAsync(Update(), new Version(3, 6, 0), _dir, new SyncProgress(reports.Add));
        Assert.Equal(Path.Combine(_dir, FileName), result.Path);
        Assert.Equal(_installer, await File.ReadAllBytesAsync(result.Path));
        Assert.NotEmpty(reports);
        Assert.Equal(1.0, reports[^1], 3);
        result.Reverify();
    }

    [Fact]
    public async Task Download_RefusesAWrongHashAndLeavesNoFile()
    {
        Publish(sha: new string('0', 64));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Downloader().DownloadAsync(Update(), new Version(3, 6, 0), _dir, null));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task Download_RefusesAnInstallerLongerThanTheManifestSaysAndStopsEarly()
    {
        Publish(served: [.. _installer, .. new byte[10]]);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Downloader().DownloadAsync(Update(), new Version(3, 6, 0), _dir, null));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task Download_RefusesAnInstallerShorterThanTheManifestSays()
    {
        Publish(served: _installer[..^100]);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Downloader().DownloadAsync(Update(), new Version(3, 6, 0), _dir, null));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task Download_RefusesABadSignatureBeforeFetchingTheInstaller()
    {
        Publish(signWith: Convert.ToBase64String(new byte[64]));
        var fetched = false;
        _routes[Base + Tag + "/" + FileName] = () => { fetched = true; return new HttpResponseMessage(HttpStatusCode.OK); };
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Downloader().DownloadAsync(Update(), new Version(3, 6, 0), _dir, null));
        Assert.False(fetched);
    }

    [Fact]
    public async Task Download_FailsWhenThereIsNoManifest()
    {
        _routes.Remove(Base + Tag + "/update-manifest.json");
        _routes[Base + Tag + "/update-manifest.json"] = () => new HttpResponseMessage(HttpStatusCode.NotFound);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Downloader().DownloadAsync(Update(), new Version(3, 6, 0), _dir, null));
    }

    [Fact]
    public async Task Download_RefusesAManifestThatIsNotNewerThanTheRunningVersion()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Downloader().DownloadAsync(Update(), new Version(3, 6, 1), _dir, null));
    }

    [Fact]
    public async Task Download_HonoursCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Downloader().DownloadAsync(Update(), new Version(3, 6, 0), _dir, null, cts.Token));
    }

    [Fact]
    public async Task Reverify_DetectsAFileSwappedAfterTheDownload()
    {
        var result = await Downloader().DownloadAsync(Update(), new Version(3, 6, 0), _dir, null);
        await File.WriteAllBytesAsync(result.Path, RandomNumberGenerator.GetBytes(_installer.Length));
        Assert.Throws<InvalidDataException>(result.Reverify);
    }

    [Fact]
    public async Task Reverify_DetectsAMissingFile()
    {
        var result = await Downloader().DownloadAsync(Update(), new Version(3, 6, 0), _dir, null);
        File.Delete(result.Path);
        Assert.Throws<InvalidDataException>(result.Reverify);
    }

    [Theory]
    [InlineData("http://example.test/dl/")]
    [InlineData("http://192.168.1.5/dl/")]
    [InlineData("ftp://example.test/dl/")]
    [InlineData("example.test/dl/")]
    [InlineData("")]
    public void Constructor_RefusesAnythingButHttpsOrLoopbackHttp(string downloadBase)
    {
        Assert.Throws<ArgumentException>(() => new UpdateDownloader(new HttpClient(), downloadBase));
    }

    [Theory]
    [InlineData("https://github.com/NachoPola16/aldune/releases/download/")]
    [InlineData("http://127.0.0.1:8099/dl/")]
    [InlineData("http://localhost:8099/dl/")]
    public void Constructor_AcceptsHttpsAndLoopbackHttp(string downloadBase)
    {
        _ = new UpdateDownloader(new HttpClient(), downloadBase);
    }

    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }

    private sealed class RouteHandler(Dictionary<string, Func<HttpResponseMessage>> routes) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(routes.TryGetValue(request.RequestUri!.AbsoluteUri, out var make)
                ? make()
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
