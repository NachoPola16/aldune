namespace Aldune.Core;

/// <summary>Tells an installed copy (put there by the Inno Setup installer) from a portable or development one.</summary>
public static class InstalledCopy
{
    /// <summary>The setup's uninstall key (AppId of <c>installer/Aldune.iss</c> plus «_is1») under HKCU.</summary>
    public const string UninstallKeyPath =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{B7E4E3D1-4A6B-4F30-9A5E-7A9E2B2D0A51}_is1";

    /// <summary>
    /// True when the running exe sits directly in the folder the setup recorded as <c>InstallLocation</c>. Both must be
    /// absolute paths; the comparison is on normalised paths and ignores case (Windows).
    /// </summary>
    public static bool IsInstalledCopy(string? installLocation, string? exePath)
    {
        if (string.IsNullOrWhiteSpace(installLocation) || string.IsNullOrWhiteSpace(exePath)) return false;
        if (!Path.IsPathFullyQualified(installLocation) || !Path.IsPathFullyQualified(exePath)) return false;
        var folder = Path.GetFullPath(installLocation).TrimEnd('\\', '/');
        var exeFolder = Path.GetDirectoryName(Path.GetFullPath(exePath))?.TrimEnd('\\', '/');
        return string.Equals(folder, exeFolder, StringComparison.OrdinalIgnoreCase);
    }
}
