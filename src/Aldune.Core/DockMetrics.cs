namespace Aldune.Core;

/// <summary>
/// The measures a dock design owns: the size of a tab, the gap between tabs, the least they may overlap, the button row and the air for the
/// shadow of the first tab. <see cref="EdgeGeometry"/> works out the rest (fan budget, pitch, window) from them, so a design with other
/// measures gets a window that fits the screen for any number of notes without its own geometry.
/// Not here, because they belong to the system and not to a design: the shadow margin, the hover zones and the fraction of the screen the
/// fan may use.
/// </summary>
/// <param name="TabWidth">Width of every tab: the tab travels with the note and becomes its header, so it is the same for all.</param>
/// <param name="TabHeight">Height of a tab.</param>
/// <param name="TabGap">Gap between tabs when they all fit without overlapping.</param>
/// <param name="MinPitch">Least step between tabs once they overlap: below it the titles stop being readable and the list scrolls instead.</param>
/// <param name="FooterLength">Height of the row of buttons, outside the scrolling list.</param>
/// <param name="TabShadowHeadroom">Air above the first tab, inside the list, for its shadow.</param>
/// <param name="FontScale">Scale of the text of the tabs against the Classic one (1 = as always). Not used by the geometry.</param>
public sealed record DockMetrics(
    double TabWidth = EdgeGeometry.TabWidth,
    double TabHeight = EdgeGeometry.TabHeight,
    double TabGap = EdgeGeometry.TabGap,
    double MinPitch = EdgeGeometry.MinPitch,
    double FooterLength = EdgeGeometry.FooterLength,
    double TabShadowHeadroom = EdgeGeometry.TabShadowHeadroom,
    double FontScale = 1.0)
{
    /// <summary>The measures the dock had before designs existed.</summary>
    public static DockMetrics Classic { get; } = new();

    /// <summary>Step between tabs when they all fit.</summary>
    public double NaturalPitch => TabHeight + TabGap;

    /// <summary>Step under which the preview is hidden instead of being cut by the next tab.</summary>
    public double PreviewVisiblePitch => TabHeight - 4;

    /// <summary>Thickness of the window: the tab plus the air of its shadow.</summary>
    public double WindowThickness => TabWidth + EdgeGeometry.ShadowMargin;
}

/// <summary>Which measures go with each design.</summary>
public static class DockDesigns
{
    /// <summary>The metrics of a design. A value this version does not know (a settings file written by a newer one) is read as Classic.</summary>
    public static DockMetrics MetricsFor(DockDesign design) => design switch
    {
        DockDesign.Classic => DockMetrics.Classic,
        _ => DockMetrics.Classic
    };
}
