using System;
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

    // The measures of the spec (docs/specs/2026-11-28-customizable-dock-design.md, §3); the sizes are provisional until the final visual polish.
    [Theory]
    [InlineData(DockDesign.Classic, 208, 52, 8, true)]
    [InlineData(DockDesign.Compact, 176, 40, 6, true)]
    [InlineData(DockDesign.Round, 200, 48, 8, true)]
    [InlineData(DockDesign.Minimal, 164, 34, 6, false)]
    public void EachDesign_HasTheMeasuresOfTheSpec(DockDesign design, double width, double height, double gap, bool preview)
    {
        var m = DockDesigns.MetricsFor(design);
        Assert.Equal(width, m.TabWidth);
        Assert.Equal(height, m.TabHeight);
        Assert.Equal(gap, m.TabGap);
        Assert.Equal(preview, m.ShowsPreview);
    }

    [Fact]
    public void EveryDesign_HasCoherentMeasures()
    {
        foreach (var design in Enum.GetValues<DockDesign>())
        {
            var m = DockDesigns.MetricsFor(design);
            Assert.True(m.TabWidth > 0 && m.TabHeight > 0 && m.TabGap >= 0, $"{design}: size");
            Assert.True(m.MinPitch > 0 && m.MinPitch <= m.NaturalPitch, $"{design}: the minimum pitch {m.MinPitch} must not pass the natural one {m.NaturalPitch}");
            Assert.True(m.FontScale > 0 && m.FontScale <= 1.0, $"{design}: font scale {m.FontScale}");
            // A tab narrower than this would not hold its own title next to the badges.
            Assert.True(m.TabWidth >= 140, $"{design}: tab too narrow");
        }
    }

    // Approximate line heights of the tab's text at Classic size (12 pt title, 11 pt preview), scaled with the design's font.
    private static double TitleLine(DockMetrics m) => 16 * m.FontScale;
    private static double PreviewLine(DockMetrics m) => 15 * m.FontScale;

    [Fact]
    public void EveryDesign_IsWideEnoughForItsRowOfButtons()
    {
        // The four round buttons at the foot (32 px, 5 px apart, with the round bar's padding) cut off the last one in a tab narrower than this.
        Assert.Equal(4 * 32 + 3 * 5 + 2 * 9.5, DockMetrics.FooterWidth(4));
        foreach (var design in Enum.GetValues<DockDesign>())
        {
            var m = DockDesigns.MetricsFor(design);
            if (m.Row) continue; // the buttons sit beside the pills, not under them
            Assert.True(m.TabWidth >= m.FooterWidthFor(4), $"{design}: the row of four buttons does not fit");
        }
    }

    [Fact]
    public void Round_GivesItsContentRoomAgainstItsPillEnds()
    {
        // The pill's curve eats the first pixels of the tab and of the button bar: the text and the buttons need more air than Classic gives them.
        var round = DockDesigns.MetricsFor(DockDesign.Round);
        Assert.Equal(24, round.LabelInsetFor(roundEnds: true));
        Assert.Equal(16, round.LabelInsetFor(roundEnds: false)); // with other corners there is no curve to clear
        Assert.Equal(26, DockMetrics.Classic.LabelInsetFor(roundEnds: true));
        Assert.True(round.FooterBreath > 0, "the buttons sit too close to the ends of the bar");
        Assert.Equal(16, DockMetrics.Classic.LabelInsetFor(roundEnds: false));
        Assert.Equal(0, DockMetrics.Classic.FooterBreath);
        // The bar is taller by what its padding grew, or the window would clip it.
        Assert.Equal(DockMetrics.Classic.FooterLength + 2 * round.FooterBreath, round.FooterLength);
        // And the title keeps a usable width between the two insets.
        foreach (var design in Enum.GetValues<DockDesign>())
        {
            var m = DockDesigns.MetricsFor(design);
            Assert.True(m.TabWidth - 2 * m.LabelInsetFor(roundEnds: true) - 4 >= 100, $"{design}: not enough width left for the title");
        }
    }

    [Fact]
    public void TheOptionalViewButton_NeedsAWideTab_SoNarrowDesignsLeaveItOut()
    {
        Assert.True(DockMetrics.Classic.FitsViewButton);
        Assert.False(DockDesigns.MetricsFor(DockDesign.Compact).FitsViewButton);
        Assert.False(DockDesigns.MetricsFor(DockDesign.Minimal).FitsViewButton);
        foreach (var design in Enum.GetValues<DockDesign>())
        {
            var m = DockDesigns.MetricsFor(design);
            Assert.Equal(m.Row || m.TabWidth >= m.FooterWidthFor(5), m.FitsViewButton); // a row has its buttons beside the pills, not in a tab's width
        }
    }

    [Fact]
    public void ClassicLayout_IsTheOneOfAlways()
    {
        Assert.Equal(9, DockMetrics.Classic.LabelTop);
        Assert.Equal(29, DockMetrics.Classic.WaveTop);      // centre of the preview line: where the waveform of the tinted skin sits today
        Assert.Equal(12, DockMetrics.Classic.TitleFontSize);
        Assert.Equal(11, DockMetrics.Classic.PreviewFontSize);
    }

    [Fact]
    public void EveryDesign_FitsItsTextInsideItsTab()
    {
        foreach (var design in Enum.GetValues<DockDesign>())
        {
            var m = DockDesigns.MetricsFor(design);
            if (m.ShowsPreview)
                Assert.True(m.LabelTop + TitleLine(m) + 2 + PreviewLine(m) + 3 <= m.TabHeight, $"{design}: title and preview do not fit in {m.TabHeight}");
        }
    }

    [Fact]
    public void EveryDesign_KeepsTheTitleVisibleWhenTheTabsOverlap()
    {
        // At the minimum pitch only the top strip of a tab shows: its title line has to be inside it, or the fan stops saying which note is which.
        foreach (var design in Enum.GetValues<DockDesign>())
        {
            var m = DockDesigns.MetricsFor(design);
            double titleBottom = m.ShowsPreview ? m.LabelTop + TitleLine(m) : (m.TabHeight - TitleLine(m)) / 2 + TitleLine(m);
            Assert.True(titleBottom <= m.MinPitch + 1e-6, $"{design}: the title ends at {titleBottom} but only {m.MinPitch} stays visible");
        }
    }

    [Fact]
    public void ClassicIsTheOnlyDesignWithTheFullFont_AndTheOthersNeverGrowThePreview()
    {
        Assert.Equal(1.0, DockMetrics.Classic.FontScale);
        Assert.True(DockMetrics.Classic.ShowsPreview);
        Assert.False(DockDesigns.MetricsFor(DockDesign.Minimal).ShowsPreview);
    }

    // The Round design brings round corners with it, but whatever the user picked for the corners wins.
    [Theory]
    [InlineData(DockDesign.Classic, DockCornerStyle.FollowLook, DockCornerStyle.FollowLook)]
    [InlineData(DockDesign.Compact, DockCornerStyle.FollowLook, DockCornerStyle.FollowLook)]
    [InlineData(DockDesign.Minimal, DockCornerStyle.FollowLook, DockCornerStyle.FollowLook)]
    [InlineData(DockDesign.Round, DockCornerStyle.FollowLook, DockCornerStyle.Round)]
    [InlineData(DockDesign.Round, DockCornerStyle.Square, DockCornerStyle.Square)]
    [InlineData(DockDesign.Round, DockCornerStyle.Soft, DockCornerStyle.Soft)]
    [InlineData(DockDesign.Round, DockCornerStyle.Round, DockCornerStyle.Round)]
    [InlineData(DockDesign.Classic, DockCornerStyle.Round, DockCornerStyle.Round)]
    public void EffectiveCorners_RoundBringsRoundCorners_ButAnExplicitChoiceWins(DockDesign design, DockCornerStyle chosen, DockCornerStyle expected) =>
        Assert.Equal(expected, DockDesigns.EffectiveCorners(design, chosen));

    [Fact]
    public void RoundDesign_WithTheLookSquare_StillGetsRoundCornersUnlessTheUserChoseSquare()
    {
        // «Square corners» of the app look is not a choice made for the dock: the design asks for its pill shape.
        Assert.Equal(DockCornerStyle.Round, DockCorners.Resolve(DockDesigns.EffectiveCorners(DockDesign.Round, DockCornerStyle.FollowLook), lookSquare: true));
        Assert.True(DockCorners.IsSquare(DockDesigns.EffectiveCorners(DockDesign.Round, DockCornerStyle.Square), lookSquare: false));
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
