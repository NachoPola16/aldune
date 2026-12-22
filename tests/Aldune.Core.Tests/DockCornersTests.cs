using Aldune.Core;
using Xunit;

namespace Aldune.Core.Tests;

/// <summary>The dock's corners are their own style, apart from the app's «square corners», and every piece gets a radius it can really draw.</summary>
public sealed class DockCornersTests
{
    private static readonly DockDesign[] Designs = Enum.GetValues<DockDesign>();
    private static readonly DockPart[] Parts = Enum.GetValues<DockPart>();

    [Theory]
    [InlineData(DockCornerStyle.FollowLook, true, DockCornerStyle.Square)]
    [InlineData(DockCornerStyle.FollowLook, false, DockCornerStyle.FollowLook)]
    [InlineData(DockCornerStyle.Square, false, DockCornerStyle.Square)]
    [InlineData(DockCornerStyle.Soft, true, DockCornerStyle.Soft)]
    [InlineData(DockCornerStyle.Round, true, DockCornerStyle.Round)]
    [InlineData((DockCornerStyle)9, true, DockCornerStyle.Square)] // a value from another version is read as the default
    [InlineData((DockCornerStyle)9, false, DockCornerStyle.FollowLook)]
    public void Resolve_OnlyTheDefaultDependsOnTheLook(DockCornerStyle style, bool lookSquare, DockCornerStyle expected)
    {
        Assert.Equal(expected, DockCorners.Resolve(style, lookSquare));
        Assert.Equal(expected == DockCornerStyle.Square, DockCorners.IsSquare(style, lookSquare));
    }

    [Theory]
    [InlineData(DockPart.Tab, 14)]
    [InlineData(DockPart.TabFree, 10)]
    [InlineData(DockPart.Footer, 28)]
    [InlineData(DockPart.Mark, 8)]
    [InlineData(DockPart.Strip, 14)]
    [InlineData(DockPart.Thumb, 5)]
    [InlineData(DockPart.Arrow, 15)]
    public void TheDefaultDock_KeepsTheRadiiItAlwaysHad(DockPart part, double expected) =>
        Assert.Equal(expected, DockCorners.Radius(part, DockCornerStyle.FollowLook, lookSquare: false, DockMetrics.Classic));

    [Fact]
    public void Square_LeavesNoCurveOnAnyPieceOfAnyDesign()
    {
        foreach (var design in Designs)
        foreach (var part in Parts)
        {
            Assert.Equal(0, DockCorners.Radius(part, DockCornerStyle.Square, false, DockDesigns.MetricsFor(design)));
            Assert.Equal(0, DockCorners.Radius(part, DockCornerStyle.FollowLook, true, DockDesigns.MetricsFor(design)));
        }
    }

    [Fact]
    public void SoftAndRound_NeverAskForMoreCurveThanThePieceHas()
    {
        // WPF squeezes a radius that does not fit: that is how the button bar became a lens and the folded marks ovals.
        foreach (var design in Designs)
        foreach (var part in Parts)
        foreach (var style in new[] { DockCornerStyle.Soft, DockCornerStyle.Round })
        {
            var m = DockDesigns.MetricsFor(design);
            double radius = DockCorners.Radius(part, style, false, m);
            Assert.True(radius <= DockCorners.Limit(part, m), $"{design} {part} {style}: {radius}");
            Assert.True(radius >= (style == DockCornerStyle.Round ? DockCorners.Radius(part, DockCornerStyle.Soft, false, m) : 0), $"{design} {part}: round is less round than soft");
        }
    }

    [Theory]
    [InlineData(DockDesign.Classic, 26, 21)]
    [InlineData(DockDesign.Compact, 20, 21)]
    [InlineData(DockDesign.Round, 24, 24)]
    [InlineData(DockDesign.Minimal, 17, 21)]
    public void Round_EndsTheTabsAndTheButtonBarInHalfCircles(DockDesign design, double tab, double footer)
    {
        var m = DockDesigns.MetricsFor(design);
        Assert.Equal(tab, DockCorners.Radius(DockPart.Tab, DockCornerStyle.Round, false, m));
        Assert.Equal(tab, DockCorners.Radius(DockPart.TabFree, DockCornerStyle.Round, false, m));
        Assert.Equal(footer, DockCorners.Radius(DockPart.Footer, DockCornerStyle.Round, false, m));
    }

    [Fact]
    public void DefaultIsFollowLook_SoAnOldSettingsFileKeepsTodaysDock()
    {
        Assert.Equal(DockCornerStyle.FollowLook, default(DockCornerStyle));
        Assert.Equal(DockCornerStyle.FollowLook, new AppSettings().DockCorners);
    }
}
