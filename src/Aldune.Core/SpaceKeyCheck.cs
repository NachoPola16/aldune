using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Aldune.Core;

/// <summary>
/// A short check of a shared space's key that can travel in the invitation link, where the key itself must not: whoever joins
/// verifies, BEFORE redeeming the one-use invitation, that the key code they were given belongs to that space. It is
/// <c>base64url(HMAC-SHA256(key, "aldune-space-check-v1|" + tag in lower case)[0..8])</c>: 11 characters that say nothing useful about a
/// random 256-bit key. The contract is <c>tests/vectors/join-link.json</c> (section «check»), checked here and by <c>android/core</c>.
/// </summary>
public static class SpaceKeyCheck
{
    public const int Length = 11;
    private const string Context = "aldune-space-check-v1|";
    private static readonly Regex WellFormed = new("^[A-Za-z0-9_-]{11}$", RegexOptions.CultureInvariant);

    public static string Compute(byte[] key, string tag)
    {
        var mac = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(Context + tag.ToLowerInvariant()));
        return Convert.ToBase64String(mac, 0, 8).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static bool IsWellFormed(string? check) => check is not null && WellFormed.IsMatch(check);

    /// <summary>True when <paramref name="check"/> is the check of this key for this space tag (compared in constant time).</summary>
    public static bool Matches(byte[] key, string? tag, string? check)
    {
        if (string.IsNullOrEmpty(tag) || !IsWellFormed(check)) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Compute(key, tag)), Encoding.ASCII.GetBytes(check!));
    }
}
