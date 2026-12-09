namespace Aldune.Core;

/// <summary>
/// The Manage notes window and the dock show the same notes: picking a tab or a tag in the window changes the dock's view and the
/// other way round. The window has no «All» tab (the dock's active + archived): its «Active» tab, without a tag, stands for both the
/// dock's «Active» and «All», so on its own it cannot tell which one to ask for. These rules keep the dock on the one it already had.
/// </summary>
public static class ManagerDockSync
{
    /// <summary>Which of the two the dock lives in when nothing says otherwise: «All» if that is a stop of the wheel and plain «Active» is not.</summary>
    public static DockViewKind DefaultHome(DockViewCycle.Stops stops) =>
        stops.All && !stops.Active ? DockViewKind.All : DockViewKind.Active;

    /// <summary>The «Active or All» view to go back to: the dock's current one if it is one of the two, else the one remembered.</summary>
    public static DockViewKind RememberHome(DockViewKind current, DockViewKind home) =>
        current is DockViewKind.Active or DockViewKind.All ? current : home;

    /// <summary>
    /// The dock view that goes with what the window shows. An «Active» tab with no tag keeps the dock on «Active» or «All» if it is on one
    /// of them; coming back from Archived, Trash or a tag it returns to the <paramref name="home"/> view it had before.
    /// </summary>
    public static DockViewKind ViewFor(NoteState tab, string? tag, DockViewKind current, DockViewKind home) => tab switch
    {
        NoteState.Archived => DockViewKind.Archived,
        NoteState.Trashed => DockViewKind.Trashed,
        _ when !string.IsNullOrWhiteSpace(tag) => DockViewKind.Tag,
        _ => current is DockViewKind.Active or DockViewKind.All ? current : home,
    };

    /// <summary>The tab (and tag) the window opens on to match the dock's view; «All» shows as Active (the window has no such tab).</summary>
    public static (NoteState Tab, string? Tag) StartTab(DockViewKind view, string? tag) => view switch
    {
        DockViewKind.Archived => (NoteState.Archived, null),
        DockViewKind.Trashed => (NoteState.Trashed, null),
        DockViewKind.Tag when !string.IsNullOrWhiteSpace(tag) => (NoteState.Active, tag),
        _ => (NoteState.Active, null),
    };
}
