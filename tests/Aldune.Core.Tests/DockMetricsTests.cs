using System.Collections.Generic;
using System.Linq;
using Aldune.Core;
using Xunit;

namespace Aldune.Core.Tests;

/// <summary>
/// The measures of a dock design (step 1 of docs/specs/2026-11-28-customizable-dock-design.md): Classic is exactly what the dock was before they existed,
/// and the geometry follows whatever metrics it is given.
/// </summary>
public class DockMetricsTests
{
    // A smaller design than Classic, like the Compact one that comes in step 2.
    private static readonly DockMetrics Small = new(TabWidth: 176, TabHeight: 40, TabGap: 6);

    private static readonly WorkingArea[] Screens =
    [
        new(0, 0, 1366, 728),
        new(0, 0, 1920, 1040),
        new(-1440, -541, 1440, 2560),
    ];

    private static readonly EdgePosition[] Edges = [EdgePosition.Left, EdgePosition.Right, EdgePosition.Top, EdgePosition.Bottom];
    private static readonly int[] Counts = [0, 1, 2, 5, 12, 30, 150];

    [Fact]
    public void Classic_IsTheMeasuresTheDockAlwaysHad()
    {
        var c = DockMetrics.Classic;
        Assert.Equal(208, c.TabWidth);
        Assert.Equal(52, c.TabHeight);
        Assert.Equal(8, c.TabGap);
        Assert.Equal(32, c.MinPitch);
        Assert.Equal(60, c.FooterLength);
        Assert.Equal(14, c.TabShadowHeadroom);
        Assert.Equal(1.0, c.FontScale);
        Assert.Equal(60, c.NaturalPitch);
        Assert.Equal(48, c.PreviewVisiblePitch);
        Assert.Equal(208 + EdgeGeometry.ShadowMargin, c.WindowThickness);
    }

    [Fact]
    public void ClassicAndTheOldConstants_AreTheSameNumbers()
    {
        var c = DockMetrics.Classic;
        Assert.Equal(EdgeGeometry.TabWidth, c.TabWidth);
        Assert.Equal(EdgeGeometry.TabHeight, c.TabHeight);
        Assert.Equal(EdgeGeometry.TabGap, c.TabGap);
        Assert.Equal(EdgeGeometry.MinPitch, c.MinPitch);
        Assert.Equal(EdgeGeometry.FooterLength, c.FooterLength);
        Assert.Equal(EdgeGeometry.TabShadowHeadroom, c.TabShadowHeadroom);
        Assert.Equal(EdgeGeometry.NaturalPitch, c.NaturalPitch);
        Assert.Equal(EdgeGeometry.PreviewVisiblePitch, c.PreviewVisiblePitch);
        Assert.Equal(EdgeGeometry.WindowThickness, c.WindowThickness);
    }

    [Fact]
    public void TheClassicDesign_MapsToTheClassicMetrics_AndIsTheDefault()
    {
        Assert.Equal(0, (int)DockDesign.Classic);
        Assert.Equal(DockMetrics.Classic, DockDesigns.MetricsFor(DockDesign.Classic));
        Assert.Equal(DockDesign.Classic, new AppSettings().DockDesign);
        // A value this version does not know (a settings.json from a newer one) falls back to Classic instead of throwing.
        Assert.Equal(DockMetrics.Classic, DockDesigns.MetricsFor((DockDesign)999));
    }

    public static IEnumerable<object[]> Combos() =>
        from screen in Screens
        from edge in Edges
        select new object[] { screen, edge };

    [Theory]
    [MemberData(nameof(Combos))]
    public void PassingClassicExplicitly_ChangesNothing(WorkingArea area, EdgePosition edge)
    {
        var classic = DockMetrics.Classic;
        foreach (var count in Counts)
        foreach (var alignment in new[] { DockAlignment.Start, DockAlignment.Center, DockAlignment.End })
        {
            Assert.Equal(EdgeGeometry.WindowRect(area, edge, count, alignment), EdgeGeometry.WindowRect(area, edge, count, alignment, classic));
            Assert.Equal(EdgeGeometry.RestingVisibleRect(area, edge, count, alignment), EdgeGeometry.RestingVisibleRect(area, edge, count, alignment, classic));
        }
        foreach (var count in Counts)
        {
            Assert.Equal(EdgeGeometry.FanBudget(area, edge), EdgeGeometry.FanBudget(area, edge, classic));
            Assert.Equal(EdgeGeometry.PitchFor(area, edge, count), EdgeGeometry.PitchFor(area, edge, count, classic));
            Assert.Equal(EdgeGeometry.TabStripLength(area, edge, count), EdgeGeometry.TabStripLength(area, edge, count, classic));
            Assert.Equal(EdgeGeometry.VisibleStripLength(area, edge, count), EdgeGeometry.VisibleStripLength(area, edge, count, classic));
            Assert.Equal(EdgeGeometry.WindowLength(area, edge, count), EdgeGeometry.WindowLength(area, edge, count, classic));
            Assert.Equal(EdgeGeometry.ShowsPreview(area, edge, count), EdgeGeometry.ShowsPreview(area, edge, count, classic));
            Assert.Equal(EdgeGeometry.VisibleRestDashes(area, edge, count), EdgeGeometry.VisibleRestDashes(area, edge, count, classic));
        }
    }

    [Theory]
    [MemberData(nameof(Combos))]
    public void ASmallerDesign_FitsTheScreenWithFiveThirtyAndAHundredFiftyNotes(WorkingArea area, EdgePosition edge)
    {
        double budget = EdgeGeometry.FanBudget(area, edge, Small);
        foreach (var count in Counts)
        foreach (var alignment in new[] { DockAlignment.Start, DockAlignment.Center, DockAlignment.End })
        {
            var r = EdgeGeometry.WindowRect(area, edge, count, alignment, Small);
            var label = $"{area} {edge} {alignment} notes={count}: {r}";
            Assert.True(r.X >= area.X - 1e-6 && r.Y >= area.Y - 1e-6, "starts outside " + label);
            Assert.True(r.X + r.Width <= area.X + area.Width + 1e-6, "ends right of the screen " + label);
            Assert.True(r.Y + r.Height <= area.Y + area.Height + 1e-6, "ends below the screen " + label);
            Assert.True(EdgeGeometry.VisibleStripLength(area, edge, count, Small) <= budget + 1e-6, "fan over the budget " + label);
        }
    }

    [Fact]
    public void ASmallerDesign_UsesItsOwnTabAndSpacing()
    {
        var area = new WorkingArea(0, 0, 1920, 1040);
        Assert.Equal(46, Small.NaturalPitch);                                   // 40 + 6
        Assert.Equal(46, EdgeGeometry.PitchFor(area, EdgePosition.Right, 3, Small));
        Assert.Equal(2 * 46 + 40, EdgeGeometry.TabStripLength(area, EdgePosition.Right, 3, Small));
        Assert.Equal(176 + EdgeGeometry.ShadowMargin, EdgeGeometry.WindowRect(area, EdgePosition.Right, 3, DockAlignment.Center, Small).Width);
        Assert.Equal(Small.WindowThickness, EdgeGeometry.WindowRect(area, EdgePosition.Left, 30, DockAlignment.Center, Small).Width);
    }

    [Fact]
    public void ASmallerDesign_NeverCompressesBelowItsOwnMinimumPitch()
    {
        var area = new WorkingArea(0, 0, 1366, 728);
        foreach (var count in Counts)
        {
            double pitch = EdgeGeometry.PitchFor(area, EdgePosition.Left, count, Small);
            Assert.True(pitch >= Small.MinPitch - 1e-6 && pitch <= Small.NaturalPitch + 1e-6, $"notes={count}: pitch {pitch}");
        }
    }
}
