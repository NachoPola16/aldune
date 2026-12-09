using System.Diagnostics;
using System.IO;
using System.Net.Http;
using Aldune.Core;
using Microsoft.Win32;

namespace Aldune.Windowing;

/// <summary>
/// «Update» from inside the app: downloads the installer of a release, checks it against the signed manifest
/// (<see cref="UpdateDownloader"/>) and runs it silently. The setup closes this process, installs per user and starts the new
/// Aldune again. Design and trust model: <c>docs/specs/2026-12-09-in-app-update-design.md</c>.
/// </summary>
internal static class UpdateInstaller
{
    private const string WorkFolderPrefix = "aldune-update-";
    private static readonly TimeSpan Budget = TimeSpan.FromMinutes(10);

    /// <summary>Only an installed copy updates itself; a portable or development copy keeps opening the release page.</summary>
    internal static bool CanUpdateInPlace()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(InstalledCopy.UninstallKeyPath);
            return InstalledCopy.IsInstalledCopy(key?.GetValue("InstallLocation") as string, Environment.ProcessPath);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    /// <summary>
    /// Downloads, verifies and starts the installer. Throws if any check fails; nothing is run in that case.
    /// <paramref name="beforeLaunch"/> runs once everything is checked and right before the setup starts: the setup closes this process
    /// within a second, so this is the last moment to tell the person that Aldune is about to restart.
    /// </summary>
    internal static async Task RunAsync(ReleaseUpdate update, IProgress<double> progress, CancellationToken cancellationToken,
        Func<Task>? beforeLaunch = null)
    {
        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Aldune/" + AppInfo.Version);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Budget);

        var (downloadBase, keys) = Sources();
        var folder = Path.Combine(Path.GetTempPath(), WorkFolderPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var running = Version.Parse(AppInfo.Version);
            var installer = await new UpdateDownloader(client, downloadBase, keys)
                .DownloadAsync(update, running, folder, progress, limit.Token).ConfigureAwait(true);

            // Hash again as late as possible and run only a file that is still inside our own folder.
            installer.Reverify();
            if (!Path.GetFullPath(installer.Path).StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Installer path escaped its folder.");
            if (beforeLaunch is not null) await beforeLaunch().ConfigureAwait(true);
            Process.Start(new ProcessStartInfo(installer.Path, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART")
            {
                UseShellExecute = false,
            })?.Dispose();
        }
        catch
        {
            TryDeleteFolder(folder);
            throw;
        }
    }

    /// <summary>Removes the folders of earlier updates (the installer that was running could not delete its own).</summary>
    internal static void CleanLeftovers()
    {
        try
        {
            // Only old ones: a download that is in progress right now is never touched.
            foreach (var folder in Directory.EnumerateDirectories(Path.GetTempPath(), WorkFolderPrefix + "*"))
                if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(folder) > TimeSpan.FromMinutes(15))
                    TryDeleteFolder(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Leftovers are harmless; they are tried again next run.
        }
    }

    private static (string DownloadBase, IReadOnlyList<string>? Keys) Sources()
    {
#if DEBUG
        // Development builds only: lets the winlab probe point the updater at a local fake release. A release build
        // never reads these, so nobody can redirect the real updater or add a key through the environment.
        var overrideBase = Environment.GetEnvironmentVariable("ALDUNE_UPDATE_BASE");
        var overrideKey = Environment.GetEnvironmentVariable("ALDUNE_UPDATE_KEY");
        if (!string.IsNullOrEmpty(overrideBase) && !string.IsNullOrEmpty(overrideKey))
            return (overrideBase, [overrideKey]);
#endif
        return (UpdateManifest.DownloadBase, null);
    }

    /// <summary>Debug only: a fake «latest release» endpoint for the probe; null in release builds.</summary>
    internal static string? LatestReleaseApiOverride()
    {
#if DEBUG
        return Environment.GetEnvironmentVariable("ALDUNE_UPDATE_API");
#else
        return null;
#endif
    }

    private static void TryDeleteFolder(string folder)
    {
        try { Directory.Delete(folder, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
