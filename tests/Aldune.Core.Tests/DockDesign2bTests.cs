using Aldune.Core;

namespace Aldune.Core.Tests;

/// <summary>The three designs with their own tab template and folded state: Rail (A), Chips (B) and Bookmarks (E).</summary>
public class DockDesign2bTests
{
    private static readonly WorkingArea Area = new(0, 0, 1920, 1040);

    [Theory]
    [InlineData(DockDesign.Rail)]
    [InlineData(DockDesign.Chips)]
    [InlineData(DockDesign.Bookmarks)]
    public void TheyFallBackToCompact_OnTopAndBottom(DockDesign design)
    {
        Assert.Equal(DockDesign.Compact, DockDesigns.Effective(design, EdgePosition.Top));
        Assert.Equal(DockDesign.Compact, DockDesigns.Effective(design, EdgePosition.Bottom));
        Assert.Equal(design, DockDesigns.Effective(design, EdgePosition.Left));
        Assert.Equal(design, DockDesigns.Effective(design, EdgePosition.Right));
        Assert.Equal(DockDesigns.MetricsFor(DockDesign.Compact), DockDesigns.MetricsFor(design, EdgePosition.Top));
    }

    [Theory]
    [InlineData(DockDesign.Classic)]
    [InlineData(DockDesign.Round)]
    [InlineData(DockDesign.Minimal)]
    public void TheOlderDesigns_KeepThemselvesOnEveryEdge(DockDesign design)
    {
        foreach (var edge in Enum.GetValues<EdgePosition>())
            Assert.Equal(design, DockDesigns.Effective(design, edge));
    }

    [Theory]
    [InlineData(DockDesign.Rail, 178, 34, 2, 6, 28, 2)]
    [InlineData(DockDesign.Chips, 186, 36, 6, 16, 26, 12)]
    [InlineData(DockDesign.Bookmarks, 200, 40, 8, 24, 22, 13)]
    public void Measures(DockDesign design, double width, double height, double gap, double strip, double dash, double dashGap)
    {
        var m = DockDesigns.MetricsFor(design);
        Assert.Equal((width, height, gap), (m.TabWidth, m.TabHeight, m.TabGap));
        Assert.Equal((strip, dash, dashGap), (m.RestContainerWidth, m.RestDashLength, m.RestGap));
        Assert.False(m.ShowsPreview);
    }

    [Fact]
    public void TheFoldedStripOfTheOlderDesigns_IsUnchanged()
    {
        foreach (var design in new[] { DockDesign.Classic, DockDesign.Compact, DockDesign.Round, DockDesign.Minimal })
        {
            var m = DockDesigns.MetricsFor(design);
            Assert.Equal((EdgeGeometry.RestContainerWidth, EdgeGeometry.RestDashLength, EdgeGeometry.RestGap),
                (m.RestContainerWidth, m.RestDashLength, m.RestGap));
            Assert.Equal(EdgeGeometry.RestSliverWidth, m.RestSliverWidth);
            Assert.Equal(EdgeGeometry.RestStripLength(7), m.RestStripLength(7));
        }
    }

    [Theory]
    [InlineData(DockDesign.Rail)]
    [InlineData(DockDesign.Chips)]
    [InlineData(DockDesign.Bookmarks)]
    public void TheHoverZone_CoversExactlyTheStripItDraws(DockDesign design)
    {
        var m = DockDesigns.MetricsFor(design);
        foreach (var count in new[] { 1, 3, 12, 200 })
        {
            int drawn = EdgeGeometry.VisibleRestDashes(Area, EdgePosition.Right, count, m);
            var window = EdgeGeometry.WindowRect(Area, EdgePosition.Right, count, DockAlignment.Center, m);
            Assert.True(m.RestStripLength(drawn) <= window.Height - 2 * EdgeGeometry.ShadowMargin + 1e-6, $"{design} {count}: the strip is cut");
            var zone = EdgeGeometry.RestingVisibleRect(Area, EdgePosition.Right, count, DockAlignment.Center, m);
            Assert.True(zone.Height >= m.RestStripLength(drawn), $"{design} {count}: the zone is shorter than the strip");
            Assert.True(zone.Width >= m.RestContainerWidth, $"{design} {count}: the zone is narrower than the strip");
            Assert.Equal(window.X + window.Width, zone.X + zone.Width, 3);
        }
    }

    [Theory]
    [InlineData("Shopping list", "S")]
    [InlineData("  ☐ milk", "M")]
    [InlineData("¿qué?", "Q")]
    [InlineData("3 cosas", "3")]
    [InlineData("日本", "日")]
    [InlineData("🎉 party", "P")]
    [InlineData("𝔸bc", "𝔸")]
    [InlineData("…", "…")]
    [InlineData("", "")]
    public void Initial_IsTheFirstLetterOrDigit(string label, string expected) =>
        Assert.Equal(expected, NoteInitial.Of(label));

    [Fact]
    public void RibbonLength_IsStablePerNote_AndOneOfThree()
    {
        var seen = new HashSet<double>();
        for (int i = 0; i < 64; i++)
        {
            var id = new Guid(i, 0, 0, new byte[8]);
            double length = DockDesigns.RibbonLength(id);
            Assert.Equal(length, DockDesigns.RibbonLength(id));
            seen.Add(length);
        }
        Assert.Equal(new double[] { 14, 19, 24 }, seen.Order());
    }
}
