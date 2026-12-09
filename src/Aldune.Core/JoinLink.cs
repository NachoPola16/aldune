using System.Text.RegularExpressions;

namespace Aldune.Core;

/// <summary>
/// The link that joins a shared space (and is drawn as a QR): <c>aldune://join#v=1&amp;i=…&amp;c=…</c>, or the same fragment
/// behind <c>https://host/join</c> so it also works pasted into a chat. <c>i</c> is the payload of an invitation, <c>c</c> the check of
/// the space key (<see cref="SpaceKeyCheck"/>). The key itself is NOT in the link: it goes apart, in a profile code sent by another
/// channel. A link may still carry <c>p</c>, the payload of a profile code (and so the key), and is read, but one is no longer written
/// for sharing. At least one of <c>p</c> and <c>i</c>. All of it is in the fragment, which a browser never sends to a server. The contract is
/// <c>tests/vectors/join-link.json</c>, checked here and by <c>android/core</c>.
/// </summary>
public sealed record JoinLink(string? ProfileCode, string? Invitation, string? Check = null)
{
    private const int MaxLength = 8_192;
    private static readonly char[] TrailingPunctuation = ['.', ',', ';', ':', '!', '?', ')', '"', '\'', '»', '”'];

    // The link is everything up to the next white space; trailing punctuation of the sentence around it is cut afterwards. A character
    // that cannot be in a payload is then caught by the strict reading, instead of silently ending the match early.
    private static readonly Regex InText = new(@"(?:aldune://join|https?://[^\s/#]+/join)#\S*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Payload = new(@"^[A-Za-z0-9_-]+$", RegexOptions.CultureInvariant);

    private const string InvitePrefix = SyncInvite.Prefix;
    private const string ProfilePrefix = BrandIdentity.SyncProfileCodePrefix;

    /// <summary>Reads the first join link inside <paramref name="text"/> (a pasted message, a scanned QR), or <c>null</c>.</summary>
    public static JoinLink? Find(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var match = InText.Match(text);
        if (!match.Success) return null;

        var link = match.Value.TrimEnd(TrailingPunctuation);
        if (link.Length > MaxLength) return null;
        var fragment = link[(link.IndexOf('#') + 1)..];

        string? profile = null, invitation = null, check = null;
        var version = false;
        foreach (var part in fragment.Split('&'))
        {
            var split = part.IndexOf('=');
            if (split < 0) return null;
            var key = part[..split];
            var value = part[(split + 1)..];
            switch (key)
            {
                case "v":
                    if (value != "1") return null;
                    version = true;
                    break;
                case "p":
                    if (!Payload.IsMatch(value)) return null;
                    profile ??= ProfilePrefix + value;
                    break;
                case "i":
                    if (!Payload.IsMatch(value)) return null;
                    invitation ??= InvitePrefix + value;
                    break;
                case "c":
                    if (!SpaceKeyCheck.IsWellFormed(value)) return null;
                    check ??= value;
                    break;
            }
        }

        return version && (profile is not null || invitation is not null) ? new JoinLink(profile, invitation, check) : null;
    }

    /// <summary>
    /// Writes the link for a profile code and/or an invitation as <c>aldune://join#…</c>, or behind <paramref name="webBase"/> (the server
    /// address) when it has to be clickable in a chat.
    /// </summary>
    public static string Build(string? profileCode, string? invitation, string? webBase = null, string? check = null)
    {
        var fragment = "v=1";
        if (profileCode is not null) fragment += "&p=" + Strip(profileCode, ProfilePrefix);
        if (invitation is not null) fragment += "&i=" + Strip(invitation, InvitePrefix);
        if (check is not null)
        {
            if (!SpaceKeyCheck.IsWellFormed(check)) throw new FormatException("The check of a space key is 11 characters of base64url.");
            fragment += "&c=" + check;
        }
        if (profileCode is null && invitation is null) throw new ArgumentException("A join link needs a profile code or an invitation.");
        var origin = string.IsNullOrWhiteSpace(webBase) ? "aldune://join" : webBase.TrimEnd('/') + "/join";
        return origin + "#" + fragment;
    }

    private static string Strip(string value, string prefix)
    {
        var clean = new string(value.Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (!clean.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new FormatException($"Expected a text starting with {prefix}");
        var payload = clean[prefix.Length..];
        if (!Payload.IsMatch(payload)) throw new FormatException("The payload is not base64url.");
        return payload;
    }
}
