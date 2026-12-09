using System.Security.Cryptography;
using System.Text;
using Aldune.Core;

namespace Aldune.Core.Tests;

public class UpdateManifestTests : IDisposable
{
    private const string Tag = "v3.6.1";
    private const string File = "Aldune-Setup-3.6.1.0.exe";
    private static readonly string Hash = new('a', 64);
    private static readonly Version Running = new(3, 6, 0);

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public void Dispose() => _key.Dispose();

    private string PublicKey(ECDsa? key = null) => Convert.ToBase64String((key ?? _key).ExportSubjectPublicKeyInfo());

    private static string Json(string tag = Tag, string version = "3.6.1", string file = File, string sha = "",
        long size = 5_000_000, int v = 1) =>
        $"{{\"v\":{v},\"tag\":\"{tag}\",\"version\":\"{version}\",\"file\":\"{file}\",\"sha256\":\"{(sha.Length == 0 ? Hash : sha)}\",\"size\":{size}}}";

    private (byte[] Bytes, string Sig) Sign(string json, ECDsa? key = null)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        return (bytes, Convert.ToBase64String((key ?? _key).SignData(bytes, HashAlgorithmName.SHA256)));
    }

    private UpdateManifest Verify(string json, string tag = Tag, Version? running = null)
    {
        var (bytes, sig) = Sign(json);
        return UpdateManifest.Verify(bytes, sig, tag, running ?? Running, [PublicKey()]);
    }

    [Fact]
    public void Verify_AcceptsAValidSignedManifest()
    {
        var m = Verify(Json());
        Assert.Equal(Tag, m.Tag);
        Assert.Equal(new Version(3, 6, 1, 0), m.Version);
        Assert.Equal(File, m.File);
        Assert.Equal(Hash, m.Sha256);
        Assert.Equal(5_000_000, m.Size);
    }

    [Fact]
    public void Verify_RejectsATamperedManifest()
    {
        var (bytes, sig) = Sign(Json());
        bytes[^3] ^= 1;
        Assert.Throws<InvalidDataException>(() => UpdateManifest.Verify(bytes, sig, Tag, Running, [PublicKey()]));
    }

    [Fact]
    public void Verify_RejectsASignatureFromAnotherKey()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var (bytes, sig) = Sign(Json(), other);
        Assert.Throws<InvalidDataException>(() => UpdateManifest.Verify(bytes, sig, Tag, Running, [PublicKey()]));
    }

    [Fact]
    public void Verify_AcceptsAnyOfSeveralTrustedKeys()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var (bytes, sig) = Sign(Json());
        Assert.NotNull(UpdateManifest.Verify(bytes, sig, Tag, Running, [PublicKey(other), PublicKey()]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64 !!")]
    [InlineData("AAAA")]
    public void Verify_RejectsMalformedSignatures(string sig)
    {
        Assert.Throws<InvalidDataException>(() =>
            UpdateManifest.Verify(Encoding.UTF8.GetBytes(Json()), sig, Tag, Running, [PublicKey()]));
    }

    [Fact]
    public void Verify_RejectsWhenThereAreNoTrustedKeys()
    {
        var (bytes, sig) = Sign(Json());
        Assert.Throws<InvalidDataException>(() => UpdateManifest.Verify(bytes, sig, Tag, Running, []));
    }

    [Fact]
    public void Verify_IgnoresUnparseableTrustedKeysButStillVerifiesWithTheGoodOne()
    {
        var (bytes, sig) = Sign(Json());
        Assert.NotNull(UpdateManifest.Verify(bytes, sig, Tag, Running, ["###", PublicKey()]));
    }

    [Fact]
    public void Verify_RejectsAManifestForAnotherTag()
    {
        // A genuine, signed manifest of an older release republished under a newer tag.
        Assert.Throws<InvalidDataException>(() => Verify(Json(), tag: "v3.7.0"));
    }

    [Fact]
    public void Verify_RejectsAManifestWhoseVersionDisagreesWithItsTag()
    {
        Assert.Throws<InvalidDataException>(() => Verify(Json(version: "3.6.2")));
    }

    [Theory]
    [InlineData("3.6.1")]
    [InlineData("3.6.1.0")]
    [InlineData("3.7.0")]
    public void Verify_RejectsDowngradesAndReinstalls(string running)
    {
        var tag = "v3.6.1";
        Assert.Throws<InvalidDataException>(() => Verify(Json(), tag, Version.Parse(running)));
    }

    [Theory]
    [InlineData("..\\Aldune-Setup-3.6.1.0.exe")]
    [InlineData("C:\\x\\Aldune-Setup-3.6.1.0.exe")]
    [InlineData("a/Aldune-Setup-3.6.1.0.exe")]
    [InlineData("Aldune-Setup-3.6.1.exe")]
    [InlineData("Aldune-Setup-3.6.0.0.exe")]
    [InlineData("aldune-setup-3.6.1.0.exe")]
    [InlineData("Aldune-Setup-3.6.1.0.exe ")]
    [InlineData("Aldune-Setup-3.6.1.0.exe.bat")]
    public void Verify_RejectsAnyFileNameButTheExpectedOne(string file)
    {
        Assert.Throws<InvalidDataException>(() => Verify(Json(file: file.Replace("\\", "\\\\"))));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("gggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggg")]
    public void Verify_RejectsABadHashText(string sha)
    {
        var json = Json().Replace(Hash, sha);
        Assert.Throws<InvalidDataException>(() => Verify(json));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(999_999)]
    [InlineData(150_000_001)]
    public void Verify_RejectsASizeOutOfRange(long size)
    {
        Assert.Throws<InvalidDataException>(() => Verify(Json(size: size)));
    }

    [Fact]
    public void Verify_RejectsAnUnknownFormatVersion()
    {
        Assert.Throws<InvalidDataException>(() => Verify(Json(v: 2)));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{\"v\":1,\"tag\":1,\"version\":\"3.6.1\",\"file\":\"x\",\"sha256\":\"y\",\"size\":\"z\"}")]
    public void Verify_RejectsManifestsThatAreNotTheExpectedShape(string json)
    {
        Assert.Throws<InvalidDataException>(() => Verify(json));
    }

    [Fact]
    public void Verify_RejectsAnOversizedManifestBeforeLookingAtIt()
    {
        var big = new byte[UpdateManifest.MaxManifestBytes + 1];
        var sig = Convert.ToBase64String(_key.SignData(big, HashAlgorithmName.SHA256));
        Assert.Throws<InvalidDataException>(() => UpdateManifest.Verify(big, sig, Tag, Running, [PublicKey()]));
    }

    [Theory]
    [InlineData("v3.6.1", "Aldune-Setup-3.6.1.0.exe")]
    [InlineData("3.6.1", "Aldune-Setup-3.6.1.0.exe")]
    [InlineData("v4.0.0.2", "Aldune-Setup-4.0.0.2.exe")]
    public void ExpectedFileName_UsesTheFourPartVersion(string tag, string expected)
    {
        Assert.True(ReleaseUpdateChecker.TryParseVersion(tag, out var version));
        Assert.Equal(expected, UpdateManifest.ExpectedFileName(version));
    }

    [Fact]
    public void AssetUri_BuildsOnlyKnownDownloadUrls()
    {
        Assert.Equal(
            "https://github.com/NachoPola16/aldune/releases/download/v3.6.1/update-manifest.json",
            UpdateManifest.AssetUri(UpdateManifest.DownloadBase, "v3.6.1", UpdateManifest.ManifestAsset).AbsoluteUri);
    }

    [Theory]
    [InlineData("v3.6.1/../../x")]
    [InlineData("v3.6.1-rc1")]
    [InlineData("")]
    [InlineData("android-v3.6.1")]
    public void AssetUri_RefusesTagsThatAreNotPlainVersions(string tag)
    {
        Assert.Throws<ArgumentException>(() =>
            UpdateManifest.AssetUri(UpdateManifest.DownloadBase, tag, UpdateManifest.ManifestAsset));
    }

    [Fact]
    public void TrustedKeys_AreAllWellFormedP256PublicKeys()
    {
        Assert.NotEmpty(UpdateManifest.TrustedKeys);
        foreach (var key in UpdateManifest.TrustedKeys)
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
            Assert.Equal(256, ecdsa.KeySize);
        }
    }
}
