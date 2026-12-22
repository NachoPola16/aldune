using System.Security.Cryptography;

namespace Aldune.Core;

public static class DatabaseKeyProvider
{
    private const int KeySizeBytes = 32;

    public static byte[] GenerateKey() => RandomNumberGenerator.GetBytes(KeySizeBytes);

    public static byte[] Wrap(byte[] rawKey) => OperatingSystem.IsWindows()
        ? ProtectedData.Protect(rawKey, optionalEntropy: null, DataProtectionScope.CurrentUser)
        : throw NeedsWindows();

    public static byte[] Unwrap(byte[] wrappedKey) => OperatingSystem.IsWindows()
        ? ProtectedData.Unprotect(wrappedKey, optionalEntropy: null, DataProtectionScope.CurrentUser)
        : throw NeedsWindows();

    // The same exception ProtectedData throws there: this library also builds for the sync server, which runs on Linux and never wraps keys.
    private static PlatformNotSupportedException NeedsWindows() => new("Keys are wrapped with DPAPI, which only exists on Windows.");
}
