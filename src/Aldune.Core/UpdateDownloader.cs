using System.Security.Cryptography;
using System.Text;

namespace Aldune.Core;

/// <summary>An installer on disk that matched its signed manifest; <see cref="Reverify"/> repeats the check right before running it.</summary>
public sealed record VerifiedInstaller(string Path, UpdateManifest Manifest)
{
    public void Reverify()
    {
        try
        {
            var info = new FileInfo(Path);
            if (!info.Exists || info.Length != Manifest.Size) throw new InvalidDataException("Installer changed after download.");
            using var stream = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant() != Manifest.Sha256)
                throw new InvalidDataException("Installer changed after download.");
        }
        catch (IOException ex)
        {
            throw new InvalidDataException("Installer could not be re-checked.", ex);
        }
    }
}

/// <summary>
/// Fetches the signed manifest and the installer of a release and returns the installer only if every check passes. The
/// caller owns the HttpClient (and its timeout) and the work folder, which must be a fresh, empty directory.
/// </summary>
public sealed class UpdateDownloader(HttpClient client, string downloadBase = UpdateManifest.DownloadBase,
    IReadOnlyList<string>? trustedKeys = null)
{
    private const int SignatureLimit = 1024;

    private readonly string _downloadBase = IsAllowedBase(downloadBase)
        ? downloadBase
        : throw new ArgumentException("Update downloads need HTTPS (plain HTTP only to this machine).", nameof(downloadBase));

    /// <summary>HTTPS always; plain HTTP only to a loopback address (a local fake release for the probes).</summary>
    internal static bool IsAllowedBase(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback));

    public async Task<VerifiedInstaller> DownloadAsync(ReleaseUpdate update, Version running, string workDirectory,
        IProgress<double>? progress, CancellationToken cancellationToken = default)
    {
        var manifestBytes = await ReadSmallAsync(UpdateManifest.AssetUri(_downloadBase, update.Tag, UpdateManifest.ManifestAsset),
            UpdateManifest.MaxManifestBytes, cancellationToken).ConfigureAwait(false);
        var signature = Encoding.ASCII.GetString(await ReadSmallAsync(
            UpdateManifest.AssetUri(_downloadBase, update.Tag, UpdateManifest.SignatureAsset), SignatureLimit, cancellationToken)
            .ConfigureAwait(false));
        // The signature is checked before anything else of the manifest is read, and before the installer is requested.
        var manifest = UpdateManifest.Verify(manifestBytes, signature, update.Tag, running, trustedKeys);

        var path = Path.Combine(workDirectory, manifest.File);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, UpdateManifest.AssetUri(_downloadBase, update.Tag, manifest.File));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is { } announced && announced != manifest.Size)
                throw new InvalidDataException("Installer size differs from the manifest.");

            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > manifest.Size) throw new InvalidDataException("Installer is longer than the manifest says.");
                    hash.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    progress?.Report((double)total / manifest.Size);
                }
                if (total != manifest.Size) throw new InvalidDataException("Installer is shorter than the manifest says.");
            }
            if (Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant() != manifest.Sha256)
                throw new InvalidDataException("Installer hash does not match the manifest.");
            return new VerifiedInstaller(path, manifest);
        }
        catch
        {
            TryDelete(path);
            throw;
        }
    }

    private async Task<byte[]> ReadSmallAsync(Uri uri, int limit, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > limit) throw new InvalidDataException("Update file is too large.");
        }
        return buffer.ToArray();
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
