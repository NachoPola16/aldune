using Aldune.Core;

namespace Aldune.Core.Tests;

/// <summary>Designs D1 (card grid), D2 (masonry) and F (index tabs).</summary>
public class DockDesignGridTests
{
    private static readonly WorkingArea Area = new(0, 0, 1920, 1040);
    private static DockMetrics Grid => DockDesigns.MetricsFor(DockDesign.Grid);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(12, 6)]
    public void Grid_MeasuresItsFanInRowsOfTwo(int notes, int rows)
    {
        Assert.Equal(rows, Grid.Rows(notes));
        Assert.Equal((rows - 1) * Grid.NaturalPitch + Grid.TabHeight, EdgeGeometry.TabStripLength(Area, EdgePosition.Right, notes, Grid));
    }

    [Fact]
    public void Grid_CardsNeverOverlap_AndTwoFitInTheColumn()
    {
        Assert.Equal(Grid.NaturalPitch, EdgeGeometry.PitchFor(Area, EdgePosition.Right, 200, Grid));
        Assert.True(Grid.Columns * (Grid.CellWidth + Grid.TabGap) <= Grid.TabWidth);
        Assert.Equal(DockMetrics.Classic.TabWidth, DockMetrics.Classic.CellWidth);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(300)]
    public void Grid_Folded_ShowsSwatchesInTwoColumns_AllInsideTheWindow(int notes)
    {
        int shown = EdgeGeometry.VisibleRestDashes(Area, EdgePosition.Right, notes, Grid);
        var window = EdgeGeometry.WindowRect(Area, EdgePosition.Right, notes, DockAlignment.Center, Grid);
        Assert.True(shown >= 1);
        if (notes <= 8) Assert.Equal(notes, shown);
        int rows = (shown + 1) / 2;
        Assert.Equal(rows * (Grid.RestDashLength + Grid.RestGap) - Grid.RestGap, Grid.RestStripLength(shown));
        Assert.True(Grid.RestStripLength(shown) + 2 * Grid.RestContainerPad <= window.Height - 2 * EdgeGeometry.ShadowMargin + 1e-6);
    }

    [Theory]
    [InlineData("Title", 56)]
    [InlineData("Title\nmilk", 76)]
    [InlineData("Title\nmilk\n\nbread", 76)]
    [InlineData("Title\nmilk\nbread\neggs", 100)]
    [InlineData("", 56)]
    public void Masonry_CardHeightGrowsWithTheNote(string text, double height) =>
        Assert.Equal(height, MasonryLayout.CardHeight(text));

    [Fact]
    public void Masonry_PutsEachCardInTheShortestColumn()
    {
        var places = MasonryLayout.Place(new double[] { 100, 56, 56, 76, 56 }, columns: 2, gap: 8);
        Assert.Equal(new[] { (0, 0d), (1, 0d), (1, 64d), (0, 108d), (1, 128d) }, places.Select(p => (p.Column, p.Top)).ToArray());
    }

    [Fact]
    public void DroppingACard_TakesTheSlotWhoseCentreIsNearest()
    {
        var centres = new (double X, double Y)[] { (50, 30), (160, 30), (50, 100), (160, 100) };
        Assert.Equal(3, NoteOrdering.NearestSlot(150, 90, centres));
        Assert.Equal(0, NoteOrdering.NearestSlot(-40, -40, centres));
        Assert.Equal(-1, NoteOrdering.NearestSlot(0, 0, Array.Empty<(double, double)>()));
    }

    [Theory]
    [InlineData(DockDesign.Grid)]
    [InlineData(DockDesign.Masonry)]
    [InlineData(DockDesign.IndexTabs)]
    public void TheyFallBackToCompact_OnTopAndBottom(DockDesign design) =>
        Assert.Equal(DockDesign.Compact, DockDesigns.Effective(design, EdgePosition.Bottom));
}
