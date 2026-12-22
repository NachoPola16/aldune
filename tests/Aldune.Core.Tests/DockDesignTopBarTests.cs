using Aldune.Core;

namespace Aldune.Core.Tests;

/// <summary>Design G: a row of pills for the top and bottom edges, used by the designs made for the sides.</summary>
public class DockDesignTopBarTests
{
    private static readonly WorkingArea Area = new(0, 0, 1920, 1040);
    private static DockMetrics Bar => DockDesigns.MetricsFor(DockDesign.TopBar);
    private static double Pitch => Bar.TabWidth + Bar.TabGap;

    private static double Width(int notes) => EdgeGeometry.WindowRect(Area, EdgePosition.Top, notes, DockAlignment.Center, Bar).Width;

    [Theory]
    [InlineData(EdgePosition.Top)]
    [InlineData(EdgePosition.Bottom)]
    public void TheWindowIsOneRow_WhateverTheNumberOfNotes(EdgePosition edge)
    {
        var one = EdgeGeometry.WindowRect(Area, edge, 1, DockAlignment.Center, Bar);
        var many = EdgeGeometry.WindowRect(Area, edge, 40, DockAlignment.Center, Bar);
        Assert.Equal(one.Height, many.Height);
        Assert.Equal(EdgeGeometry.RowThickness + 2 * EdgeGeometry.ShadowMargin, one.Height);
    }

    [Fact]
    public void TheWindowGrowsOnePillAtATime_AndHoldsTheButtons()
    {
        Assert.Equal(Pitch, Width(4) - Width(3), 6);
        Assert.Equal(3 * Pitch - Bar.TabGap + Bar.TabGap + Bar.FooterWidthFor(5) + 2 * EdgeGeometry.ShadowMargin, Width(3), 6);
    }

    [Fact]
    public void WithManyNotes_TheRowShowsWholePillsAndFitsTheScreen()
    {
        double row = EdgeGeometry.RowViewportLength(Area, 200, Bar);
        Assert.Equal(0, (row + Bar.TabGap) % Pitch, 6);
        Assert.True(Width(200) <= Area.Width);
    }

    [Fact]
    public void Folded_OneMarkPerNoteAlongTheEdge()
    {
        Assert.Equal(8, EdgeGeometry.VisibleRestDashes(Area, EdgePosition.Top, 8, Bar));
        Assert.True(Bar.RestStripLength(EdgeGeometry.VisibleRestDashes(Area, EdgePosition.Top, 300, Bar)) <= Width(300));
    }
}
