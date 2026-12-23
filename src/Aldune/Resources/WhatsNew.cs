using Aldune.Core;

namespace Aldune.Resources;

/// <summary>
/// What each version added, in the user's language, for the window shown once after an update (and from Settings → About).
///
/// To add a release: write its strings in <see cref="Strings"/> (all eight languages), add one line here, and bump the version in the
/// csproj. Only things a person will notice belong here: two or three short lines per version, not the whole changelog (that lives in
/// the GitHub release). Which versions to list after an update is decided by <see cref="WhatsNewPlan"/>.
/// </summary>
internal static class WhatsNew
{
    private static readonly (Version Version, Func<string[]> Items)[] Catalog =
    [
        (new Version(2, 4, 0), () => [Strings.WhatsNew240Links, Strings.WhatsNew240Close]),
        (new Version(2, 5, 0), () => [Strings.WhatsNew250Tags]),
        (new Version(2, 6, 0), () => [Strings.WhatsNew260Label]),
        (new Version(2, 7, 0), () => [Strings.WhatsNew270Window]),
        (new Version(2, 7, 1), () => [Strings.WhatsNew271Look, Strings.WhatsNew271Fixes, Strings.WhatsNew271Wheel]),
        (new Version(2, 7, 2), () => [Strings.WhatsNew272Wheel, Strings.WhatsNew272Label]),
        (new Version(2, 7, 3), () => [Strings.WhatsNew273Maximize, Strings.WhatsNew273Settings]),
        (new Version(3, 0, 0), () => [Strings.WhatsNew300Invites, Strings.WhatsNew300People, Strings.WhatsNew300Look, Strings.WhatsNew300Shadow, Strings.WhatsNew300Dock, Strings.WhatsNew300Sync, Strings.WhatsNew300Tidy, Strings.WhatsNew300Linked, Strings.WhatsNew300Search, Strings.WhatsNew300TagNotes, Strings.WhatsNew300Polish, Strings.WhatsNew300DockViews, Strings.WhatsNew300Plain, Strings.WhatsNew300Live]),
        (new Version(3, 3, 0), () => [Strings.WhatsNew330Drag, Strings.WhatsNew330Settings, Strings.WhatsNew330Polish]),
        (new Version(3, 4, 1), () => [Strings.WhatsNew400Backup, Strings.WhatsNew400Import, Strings.WhatsNew400Sync, Strings.WhatsNew400Look, Strings.WhatsNew400QuickFind, Strings.WhatsNew400Markdown, Strings.WhatsNew400NoteFont]),
        (new Version(3, 4, 2), () => [Strings.WhatsNew342Layout]),
        (new Version(3, 4, 3), () => [Strings.WhatsNew343Footer]),
        (new Version(3, 4, 4), () => [Strings.WhatsNew344Conflict]),
        (new Version(3, 4, 5), () => [Strings.WhatsNew345Sync, Strings.WhatsNew345Look, Strings.WhatsNew345Windows]),
        (new Version(3, 5, 0), () => [Strings.WhatsNew400Merge, Strings.WhatsNew350Dock, Strings.WhatsNew350Fixes]),
        (new Version(3, 5, 1), () => [Strings.WhatsNew351Rule, Strings.WhatsNew351Fix]),
        (new Version(3, 6, 0), () => [Strings.WhatsNew360Spaces, Strings.WhatsNew360Tasks, Strings.WhatsNew360Update, Strings.WhatsNew360Links]),
        (new Version(3, 6, 1), () => [Strings.WhatsNew361History, Strings.WhatsNew361Live]),
        (new Version(3, 6, 2), () => [Strings.WhatsNew362Align]),
        (new Version(3, 6, 3), () => [Strings.WhatsNew363Views, Strings.WhatsNew363Restart]),
        (new Version(3, 7, 0), () => [Strings.WhatsNew400Undo, Strings.WhatsNew400Reminders, Strings.WhatsNew400Groups]),
        (new Version(3, 7, 1), () => [Strings.WhatsNew371Startup]),
        (new Version(3, 7, 2), () => [Strings.WhatsNew372Sync]),
        (new Version(3, 7, 5), () => [Strings.WhatsNew400DockDesigns, Strings.WhatsNew400Robust]),
        (new Version(3, 7, 6), () => [Strings.WhatsNew376Corners, Strings.WhatsNew376Settings]),
        (new Version(3, 7, 7), () => [Strings.WhatsNew377Use, Strings.WhatsNew377Text, Strings.WhatsNew377Settings]),
    ];

    /// <summary>The versions that have an entry.</summary>
    internal static IEnumerable<Version> Versions => Catalog.Select(entry => entry.Version);

    /// <summary>The window text for <paramref name="versions"/> (newest first): a heading per version and a bullet per item.</summary>
    internal static string Compose(IEnumerable<Version> versions)
    {
        var lines = new List<string>();
        foreach (var version in versions)
        {
            var entry = Catalog.FirstOrDefault(c => c.Version == version);
            if (entry.Items is null) continue;
            if (lines.Count > 0) lines.Add(string.Empty);
            lines.Add($"{Strings.AppName} {version.ToString(3)}");
            lines.AddRange(entry.Items().Select(item => "•  " + item));
        }

        lines.Add(string.Empty);
        lines.Add($"{Strings.WhatsNewMore} https://github.com/NachoPola16/aldune/releases");
        return string.Join(Environment.NewLine, lines);
    }
}
