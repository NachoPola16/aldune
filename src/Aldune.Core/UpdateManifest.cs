using System.Security.Cryptography;
using System.Text.Json;

namespace Aldune.Core;

/// <summary>
/// The signed description of a Windows installer (<c>update-manifest.json</c> + <c>update-manifest.sig</c> next to it in the
/// release). The app never trusts a hash that sits beside the installer: it trusts only a manifest signed with a key that is
/// compiled into the binary. See <c>docs/specs/2026-12-09-in-app-update-design.md</c>.
/// </summary>
public sealed record UpdateManifest(string Tag, Version Version, string File, string Sha256, long Size)
{
    public const string DownloadBase = "https://github.com/NachoPola16/aldune/releases/download/";
    public const string ManifestAsset = "update-manifest.json";
    public const string SignatureAsset = "update-manifest.sig";
    public const int MaxManifestBytes = 8192;
    public const long MinInstallerBytes = 1_000_000;
    public const long MaxInstallerBytes = 150_000_000;

    /// <summary>
    /// SubjectPublicKeyInfo, base64, ECDSA P-256. Only the binary can add a key: the active one and an offline reserve
    /// (its private half is never in GitHub), so a compromised active key can be retired by a release signed with the reserve.
    /// </summary>
    public static readonly IReadOnlyList<string> TrustedKeys =
    [
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEOj9gqpzgbB3FNFnK+EnEGSXwW6VIKyUZbhX+bwsRfLWmdkLtm+i5+8xgB3I4pmCjK1cJkGHoANtmFL2DtYhqMQ==",
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE74XfmYjMt2FEnY5rlRmpmjlCokto/sKvV+ALatHlwN9YWezigMMRVXYgmBaVIFw/kOeELjzS6wIHuTEtUpkeug==",
    ];

    /// <summary>The name Inno Setup gives the installer: four numbers, as in <c>Aldune-Setup-3.6.1.0.exe</c>.</summary>
    public static string ExpectedFileName(Version version) =>
        "Aldune-Setup-" + new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0))
            .ToString(4) + ".exe";

    /// <summary>A release asset URL built from our own base and a plain-numeric tag: nothing taken from the release JSON.</summary>
    public static Uri AssetUri(string downloadBase, string tag, string asset)
    {
        if (tag is null || !tag.StartsWith('v') || !ReleaseUpdateChecker.TryParseVersion(tag, out _))
            throw new ArgumentException("Not a plain version tag.", nameof(tag));
        return new Uri(new Uri(downloadBase), tag + "/" + asset);
    }

    /// <summary>
    /// Checks the signature first, then the content. Throws <see cref="InvalidDataException"/> on anything that is not a
    /// genuine manifest for exactly <paramref name="expectedTag"/>, newer than <paramref name="running"/>.
    /// </summary>
    public static UpdateManifest Verify(byte[] manifest, string signatureBase64, string expectedTag, Version running,
        IReadOnlyList<string>? trustedKeys = null)
    {
        if (manifest.Length is 0 or > MaxManifestBytes) throw new InvalidDataException("Manifest size out of range.");
        if (!HasValidSignature(manifest, signatureBase64, trustedKeys ?? TrustedKeys))
            throw new InvalidDataException("Manifest signature is not valid.");

        JsonElement root;
        try { root = JsonDocument.Parse(manifest).RootElement; }
        catch (JsonException) { throw new InvalidDataException("Manifest is not JSON."); }
        if (root.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Manifest is not an object.");

        if (!TryInt(root, "v", out var format) || format != 1) throw new InvalidDataException("Unknown manifest format.");
        var tag = Str(root, "tag");
        var versionText = Str(root, "version");
        var file = Str(root, "file");
        var sha = Str(root, "sha256");
        if (!root.TryGetProperty("size", out var sizeElement) || !sizeElement.TryGetInt64(out var size))
            throw new InvalidDataException("Manifest size missing.");

        if (tag != expectedTag) throw new InvalidDataException("Manifest is for another release.");
        if (!ReleaseUpdateChecker.TryParseVersion(tag, out var tagVersion) ||
            !ReleaseUpdateChecker.TryParseVersion(versionText, out var version) || version != tagVersion)
            throw new InvalidDataException("Manifest version does not match its tag.");
        var current = new Version(running.Major, running.Minor, Math.Max(running.Build, 0), Math.Max(running.Revision, 0));
        if (version <= current) throw new InvalidDataException("Manifest is not newer than the running version.");
        if (file != ExpectedFileName(version)) throw new InvalidDataException("Unexpected installer name.");
        if (sha.Length != 64 || !sha.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f')))
            throw new InvalidDataException("Bad hash.");
        if (size is < MinInstallerBytes or > MaxInstallerBytes) throw new InvalidDataException("Installer size out of range.");

        return new UpdateManifest(tag, version, file, sha, size);
    }

    private static bool HasValidSignature(byte[] data, string signatureBase64, IReadOnlyList<string> keys)
    {
        byte[] signature;
        try { signature = Convert.FromBase64String((signatureBase64 ?? "").Trim()); }
        catch (FormatException) { return false; }
        if (signature.Length != 64) return false;
        foreach (var key in keys)
        {
            try
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
                if (ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256)) return true;
            }
            catch (Exception ex) when (ex is FormatException or CryptographicException or ArgumentException)
            {
                // A key that cannot be read is skipped; the others still get their turn.
            }
        }
        return false;
    }

    private static string Str(JsonElement root, string name) =>
        root.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.String
            ? e.GetString() ?? ""
            : throw new InvalidDataException($"Manifest field '{name}' missing.");

    private static bool TryInt(JsonElement root, string name, out int value)
    {
        value = 0;
        return root.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out value);
    }
}
