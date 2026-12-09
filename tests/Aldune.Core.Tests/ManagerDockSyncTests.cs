namespace Aldune.Core.Tests;

/// <summary>The Manage notes window and the dock show the same view: what the window asks of the dock, and where it opens.</summary>
public sealed class ManagerDockSyncTests
{
    [Theory]
    [InlineData(DockViewKind.Active)]
    [InlineData(DockViewKind.All)]
    public void ActiveTabWithoutTagLeavesAnActiveOrAllDockAlone(DockViewKind current)
    {
        // «Active» in the window covers both of the dock's views: it never forces one on a dock that already shows its notes.
        Assert.Equal(current, ManagerDockSync.ViewFor(NoteState.Active, null, current, home: DockViewKind.Active));
        Assert.Equal(current, ManagerDockSync.ViewFor(NoteState.Active, "", current, home: DockViewKind.All));
    }

    [Theory]
    [InlineData(DockViewKind.Archived)]
    [InlineData(DockViewKind.Trashed)]
    [InlineData(DockViewKind.Tag)]
    public void ActiveTabWithoutTagGoesBackToTheHomeViewTheDockHadBefore(DockViewKind current)
    {
        // The reported case: dock on «All», window Trash → Active: the dock returns to «All», not to plain «Active».
        Assert.Equal(DockViewKind.All, ManagerDockSync.ViewFor(NoteState.Active, null, current, home: DockViewKind.All));
        Assert.Equal(DockViewKind.Active, ManagerDockSync.ViewFor(NoteState.Active, null, current, home: DockViewKind.Active));
    }

    [Fact]
    public void ArchivedTrashedAndTagTabsMapToTheirDockView()
    {
        Assert.Equal(DockViewKind.Archived, ManagerDockSync.ViewFor(NoteState.Archived, null, DockViewKind.All, DockViewKind.All));
        Assert.Equal(DockViewKind.Trashed, ManagerDockSync.ViewFor(NoteState.Trashed, null, DockViewKind.All, DockViewKind.All));
        Assert.Equal(DockViewKind.Tag, ManagerDockSync.ViewFor(NoteState.Active, "casa", DockViewKind.All, DockViewKind.All));
    }

    [Fact]
    public void TheHomeViewIsTheLastActiveOrAllTheDockShowed()
    {
        Assert.Equal(DockViewKind.All, ManagerDockSync.RememberHome(DockViewKind.All, DockViewKind.Active));
        Assert.Equal(DockViewKind.Active, ManagerDockSync.RememberHome(DockViewKind.Active, DockViewKind.All));
        Assert.Equal(DockViewKind.All, ManagerDockSync.RememberHome(DockViewKind.Trashed, DockViewKind.All));
        Assert.Equal(DockViewKind.Active, ManagerDockSync.RememberHome(DockViewKind.Tag, DockViewKind.Active));
    }

    [Fact]
    public void WithoutAnyHistoryTheHomeFollowsTheWheel()
    {
        // Plain «Active» is not a stop and «All» is: the user lives in «All».
        Assert.Equal(DockViewKind.All, ManagerDockSync.DefaultHome(new DockViewCycle.Stops(Active: false, All: true)));
        Assert.Equal(DockViewKind.Active, ManagerDockSync.DefaultHome(new DockViewCycle.Stops()));
        Assert.Equal(DockViewKind.Active, ManagerDockSync.DefaultHome(new DockViewCycle.Stops(Active: false, All: false)));
    }

    [Theory]
    [InlineData(DockViewKind.Active, NoteState.Active, null)]
    [InlineData(DockViewKind.All, NoteState.Active, null)]
    [InlineData(DockViewKind.Archived, NoteState.Archived, null)]
    [InlineData(DockViewKind.Trashed, NoteState.Trashed, null)]
    [InlineData(DockViewKind.Tag, NoteState.Active, "casa")]
    public void TheWindowOpensOnTheTabOfTheDockView(DockViewKind view, NoteState tab, string? tag)
    {
        Assert.Equal((tab, tag), ManagerDockSync.StartTab(view, tag == null ? null : "casa"));
    }

    [Fact]
    public void ATagViewWithoutATagOpensOnActive()
    {
        Assert.Equal((NoteState.Active, (string?)null), ManagerDockSync.StartTab(DockViewKind.Tag, " "));
    }
}
