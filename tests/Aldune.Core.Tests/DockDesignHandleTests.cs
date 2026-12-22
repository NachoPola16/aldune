using Aldune.Core;

namespace Aldune.Core.Tests;

/// <summary>Design C, Handle: one handle with a count when folded, a panel with a title list when open.</summary>
public class DockDesignHandleTests
{
    private static readonly WorkingArea Area = new(0, 0, 1920, 1040);
    private static DockMetrics Handle => DockDesigns.MetricsFor(DockDesign.Handle);

    [Fact]
    public void RowsNeverOverlap_TheyScrollInstead()
    {
        Assert.Equal(Handle.NaturalPitch, Handle.MinPitch);
        foreach (var count in new[] { 2, 12, 40, 200 })
            Assert.Equal(Handle.NaturalPitch, EdgeGeometry.PitchFor(Area, EdgePosition.Right, count, Handle));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(150)]
    public void Folded_ItIsOneMarkOfTheSameLength_WhateverTheNumberOfNotes(int count)
    {
        Assert.Equal(1, EdgeGeometry.VisibleRestDashes(Area, EdgePosition.Right, count, Handle));
        Assert.Equal(100, Handle.RestStripLength(count));
        var zone = EdgeGeometry.RestingVisibleRect(Area, EdgePosition.Right, count, DockAlignment.Center, Handle);
        var window = EdgeGeometry.WindowRect(Area, EdgePosition.Right, count, DockAlignment.Center, Handle);
        Assert.InRange(zone.Height, 100, 100 + 2 * EdgeGeometry.RestHitSlop);
        Assert.Equal(window.X + window.Width, zone.X + zone.Width, 3);
    }

    [Fact]
    public void WithNoNotes_ThereIsNoMark()
    {
        Assert.Equal(0, EdgeGeometry.VisibleRestDashes(Area, EdgePosition.Right, 0, Handle));
        Assert.Equal(0, Handle.RestStripLength(0));
    }

    [Fact]
    public void ItFallsBackToCompact_OnTopAndBottom() =>
        Assert.Equal(DockDesign.Compact, DockDesigns.Effective(DockDesign.Handle, EdgePosition.Top));
}
