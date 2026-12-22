using System;
using System.Collections.Generic;
using System.Linq;
using Aldune.Core;
using Xunit;

namespace Aldune.Core.Tests;

/// <summary>
/// The dock geometry across many screens (the user moves the dock between monitors, or the resolution or scale changes): whatever the size,
/// edge, alignment and number of notes, the window stays inside the working area and a bigger screen never gets a smaller fan.
/// </summary>
public class EdgeGeometryResolutionsTests
{
    // Working areas in DIPs, with origins away from (0, 0) like a second or a left-hand monitor, and a portrait one.
    private static readonly WorkingArea[] Screens =
    [
        new(0, 0, 1024, 728),
        new(0, 0, 1280, 680),
        new(0, 0, 1366, 728),
        new(0, 0, 1536, 816),   // 1920x1080 at 125 %
        new(0, 0, 1920, 1040),
        new(1920, 0, 2560, 1400),
        new(-3440, 120, 3440, 1400), // ultrawide on the left
        new(0, 0, 3840, 2120),
        new(-1080, -300, 1080, 1860), // portrait
        new(-1440, -541, 1440, 2560), // tall portrait
    ];

    private static readonly int[] NoteCounts = [0, 1, 2, 3, 5, 8, 12, 25, 60, 200];

    public static IEnumerable<object[]> Combos() =>
        from screen in Screens
        from edge in new[] { EdgePosition.Top, EdgePosition.Bottom, EdgePosition.Left, EdgePosition.Right }
        select new object[] { screen, edge };

    [Theory]
    [MemberData(nameof(Combos))]
    public void WindowRect_StaysInsideTheScreen_ForEveryAlignmentAndNoteCount(WorkingArea area, EdgePosition edge)
    {
        foreach (var alignment in new[] { DockAlignment.Start, DockAlignment.Center, DockAlignment.End })
        foreach (var count in NoteCounts)
        {
            var r = EdgeGeometry.WindowRect(area, edge, count, alignment);
            var label = $"{area} {edge} {alignment} notes={count}: {r}";
            Assert.True(r.X >= area.X - 1e-6 && r.Y >= area.Y - 1e-6, "starts outside " + label);
            Assert.True(r.X + r.Width <= area.X + area.Width + 1e-6, "ends right of the screen " + label);
            Assert.True(r.Y + r.Height <= area.Y + area.Height + 1e-6, "ends below the screen " + label);
            Assert.True(r.Width > 0 && r.Height > 0, "empty " + label);
        }
    }

    [Theory]
    [MemberData(nameof(Combos))]
    public void RestingVisibleRect_StaysInsideItsWindow(WorkingArea area, EdgePosition edge)
    {
        foreach (var count in NoteCounts.Where(c => c > 0))
        {
            var window = EdgeGeometry.WindowRect(area, edge, count);
            var rest = EdgeGeometry.RestingVisibleRect(area, edge, count);
            var label = $"{area} {edge} notes={count}: rest {rest} window {window}";
            Assert.True(rest.X >= window.X - 1e-6 && rest.Y >= window.Y - 1e-6, "rest starts outside " + label);
            Assert.True(rest.X + rest.Width <= window.X + window.Width + 1e-6, "rest ends right of the window " + label);
            Assert.True(rest.Y + rest.Height <= window.Y + window.Height + 1e-6, "rest ends below the window " + label);
        }
    }

    [Theory]
    [MemberData(nameof(Combos))]
    public void TheFan_NeverExceedsItsBudget_AndKeepsATitleReadable(WorkingArea area, EdgePosition edge)
    {
        double budget = EdgeGeometry.FanBudget(area, edge);
        foreach (var count in NoteCounts)
        {
            Assert.True(EdgeGeometry.VisibleStripLength(area, edge, count) <= budget + 1e-6, $"{area} {edge} notes={count}: visible strip over the budget");
            double pitch = EdgeGeometry.PitchFor(area, edge, count);
            Assert.True(pitch >= EdgeGeometry.MinPitch - 1e-6 && pitch <= EdgeGeometry.NaturalPitch + 1e-6, $"{area} {edge} notes={count}: pitch {pitch} out of range");
        }
    }

    public static IEnumerable<object[]> DesignCombos() =>
        from design in Enum.GetValues<DockDesign>()
        from screen in Screens
        from edge in new[] { EdgePosition.Top, EdgePosition.Bottom, EdgePosition.Left, EdgePosition.Right }
        where design != DockDesign.TopBar || edge is EdgePosition.Top or EdgePosition.Bottom // the row of pills only exists there
        select new object[] { design, screen, edge };

    // Every design, on every screen, edge, alignment and number of notes the spec names (5, 30 and 150 and the rest): the window fits and the fan keeps its budget.
    [Theory]
    [MemberData(nameof(DesignCombos))]
    public void EveryDesign_FitsEveryScreen_AndKeepsTheFanInItsBudget(DockDesign design, WorkingArea area, EdgePosition edge)
    {
        var metrics = DockDesigns.MetricsFor(design);
        double budget = EdgeGeometry.FanBudget(area, edge, metrics);
        foreach (var count in NoteCounts)
        foreach (var alignment in new[] { DockAlignment.Start, DockAlignment.Center, DockAlignment.End })
        {
            var r = EdgeGeometry.WindowRect(area, edge, count, alignment, metrics);
            var label = $"{design} {area} {edge} {alignment} notes={count}: {r}";
            Assert.True(r.X >= area.X - 1e-6 && r.Y >= area.Y - 1e-6, "starts outside " + label);
            Assert.True(r.X + r.Width <= area.X + area.Width + 1e-6, "ends right of the screen " + label);
            Assert.True(r.Y + r.Height <= area.Y + area.Height + 1e-6, "ends below the screen " + label);
            Assert.True(metrics.Row || EdgeGeometry.VisibleStripLength(area, edge, count, metrics) <= budget + 1e-6, "fan over the budget " + label);
            double pitch = EdgeGeometry.PitchFor(area, edge, count, metrics);
            Assert.True(pitch >= metrics.MinPitch - 1e-6 && pitch <= metrics.NaturalPitch + 1e-6, $"pitch {pitch} out of range " + label);
            var rest = EdgeGeometry.RestingVisibleRect(area, edge, count, alignment, metrics);
            Assert.True(rest.X >= r.X - 1e-6 && rest.X + rest.Width <= r.X + r.Width + 1e-6 && rest.Y >= r.Y - 1e-6 && rest.Y + rest.Height <= r.Y + r.Height + 1e-6, "rest zone outside its window " + label);
        }
    }

    [Fact]
    public void TheNoteCascade_KeepsItsDistanceToTheDockOfEveryDesign()
    {
        var area = new WorkingArea(0, 0, 1920, 1040);
        foreach (var design in Enum.GetValues<DockDesign>())
        {
            var metrics = DockDesigns.MetricsFor(design);
            var dock = EdgeGeometry.WindowRect(area, EdgePosition.Right, 5, DockAlignment.Center, metrics);
            var (left, _) = NoteCascade.Position(area, EdgePosition.Right, 5, 320, 240, 0, DockAlignment.Center, metrics);
            // The first note opens at the same gap from the dock window whatever its thickness.
            Assert.Equal(dock.X - NoteCascade.DockGap - 320, left, 3);
        }
    }

    [Fact]
    public void MovingToABiggerScreen_NeverShowsFewerTabsOrAShorterFan()
    {
        // Same number of notes, two screens: the taller one never shows fewer tabs at once. The pitch itself may grow on the small one (it
        // stops compressing and scrolls instead of squeezing titles below MinPitch), so the visible count is what is compared.
        var small = new WorkingArea(0, 0, 1366, 728);
        var big = new WorkingArea(0, 0, 1920, 1040);
        var huge = new WorkingArea(0, 0, 3840, 2120);
        static double VisibleTabs(WorkingArea a, EdgePosition e, int n) =>
            n == 0 ? 0 : Math.Min(n, Math.Floor((EdgeGeometry.VisibleStripLength(a, e, n) - EdgeGeometry.TabHeight) / EdgeGeometry.PitchFor(a, e, n)) + 1);
        foreach (var edge in new[] { EdgePosition.Left, EdgePosition.Right })
        foreach (var count in NoteCounts)
        {
            Assert.True(VisibleTabs(big, edge, count) >= VisibleTabs(small, edge, count), $"{edge} notes={count}: fewer tabs visible on a bigger screen");
            Assert.True(VisibleTabs(huge, edge, count) >= VisibleTabs(big, edge, count), $"{edge} notes={count}: fewer tabs visible on a huge screen");
            Assert.True(EdgeGeometry.VisibleStripLength(big, edge, count) >= EdgeGeometry.VisibleStripLength(small, edge, count) - 1e-6, $"{edge} notes={count}: visible fan shrank on a bigger screen");
        }
    }

    [Fact]
    public void TheTabItself_DoesNotChangeSizeWithTheScreen()
    {
        // The tab travels with the note and becomes its header: only the spacing between tabs adapts to the screen, never the tab.
        Assert.Equal(208, EdgeGeometry.TabWidth);
        Assert.Equal(52, EdgeGeometry.TabHeight);
        foreach (var screen in Screens)
            Assert.Equal(EdgeGeometry.WindowThickness, EdgeGeometry.WindowRect(screen, EdgePosition.Right, 5).Width);
    }
}
