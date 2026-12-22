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
/// <param name="ShowsPreview">Whether a tab shows the first words of the note under its title (Minimal does not).</param>
/// <param name="LabelTop">Distance from the top of a tab to its title when there is a preview under it.</param>
/// <param name="LabelInset">Distance from the inner end of a tab to its text (the other side gets 4 px more); see <see cref="LabelInsetFor"/>.</param>
/// <param name="FooterBreath">Extra padding on every side of the button bar, on top of the 5 px (9.5 on the sides with round corners) it always had.</param>
public sealed record DockMetrics(
    double TabWidth = EdgeGeometry.TabWidth,
    double TabHeight = EdgeGeometry.TabHeight,
    double TabGap = EdgeGeometry.TabGap,
    double MinPitch = EdgeGeometry.MinPitch,
    double FooterLength = EdgeGeometry.FooterLength,
    double TabShadowHeadroom = EdgeGeometry.TabShadowHeadroom,
    double FontScale = 1.0,
    bool ShowsPreview = true,
    double LabelTop = 9,
    double LabelInset = 16,
    double FooterBreath = 0,
    double RestDashLength = EdgeGeometry.RestDashLength,
    double RestGap = EdgeGeometry.RestGap,
    double RestContainerWidth = EdgeGeometry.RestContainerWidth,
    double RestContainerInset = EdgeGeometry.RestContainerInset,
    double RestContainerPad = EdgeGeometry.RestContainerPad,
    bool SingleRestMark = false,
    int Columns = 1,
    double CardWidth = 0,
    int RestColumns = 1,
    bool Row = false)
{
    /// <summary>The measures the dock had before designs existed.</summary>
    public static DockMetrics Classic { get; } = new();

    // The sizes follow the spec (docs/specs/2026-11-28-customizable-dock-design.md) and are provisional until the final visual polish.
    // MinPitch is what stays visible of a tab once they overlap: enough for its title line, so it scales with the tab and not with the gap.
    internal static DockMetrics Compact { get; } = new(TabWidth: 176, TabHeight: 40, TabGap: 6, MinPitch: 26, FontScale: 0.9, LabelTop: 7);
    internal static DockMetrics Round { get; } = new(TabWidth: 200, TabHeight: 48, TabGap: 8, MinPitch: 30, LabelTop: 8, FooterBreath: 3,
        FooterLength: EdgeGeometry.FooterLength + 6);
    internal static DockMetrics Minimal { get; } = new(TabWidth: 164, TabHeight: 34, TabGap: 6, MinPitch: 26, FontScale: 0.9, ShowsPreview: false);

    // Rail (A), Chips (B) and Bookmarks (E) have their own tab template and folded strip. Their strip is flush to the screen edge, with no container.
    internal static DockMetrics Rail { get; } = new(TabWidth: 178, TabHeight: 34, TabGap: 2, MinPitch: 26, ShowsPreview: false,
        RestDashLength: 28, RestGap: 2, RestContainerWidth: 6, RestContainerInset: 0, RestContainerPad: 0);
    internal static DockMetrics Chips { get; } = new(TabWidth: 186, TabHeight: 36, TabGap: 6, MinPitch: 28, ShowsPreview: false,
        RestDashLength: 26, RestGap: 12, RestContainerWidth: 16, RestContainerInset: 0, RestContainerPad: 0);
    internal static DockMetrics Bookmarks { get; } = new(TabWidth: 200, TabHeight: 40, TabGap: 8, MinPitch: 30, ShowsPreview: false,
        RestDashLength: 22, RestGap: 13, RestContainerWidth: 24, RestContainerInset: 0, RestContainerPad: 0);

    // C: rows of a panel. They never overlap (least pitch = natural one), the headroom holds the panel's header and the folded dock is one handle.
    internal static DockMetrics Handle { get; } = new(TabWidth: 208, TabHeight: 30, TabGap: 2, MinPitch: 32, TabShadowHeadroom: 36, ShowsPreview: false,
        RestDashLength: 100, RestGap: 0, RestContainerWidth: 30, RestContainerInset: 0, RestContainerPad: 0, SingleRestMark: true);

    // D1 and D2: cards in two columns inside a panel; TabWidth is the panel's column and CardWidth a card. They never overlap.
    internal static DockMetrics Grid { get; } = new(TabWidth: 232, TabHeight: 64, TabGap: 8, MinPitch: 72, TabShadowHeadroom: 8, FontScale: 0.9,
        LabelTop: 7, RestDashLength: 9, RestGap: 3, RestContainerWidth: 26, RestContainerInset: 0, RestContainerPad: 6, Columns: 2, CardWidth: 104,
        RestColumns: 2);
    // The window is sized as if every card were nearly the tallest one; shorter cards leave air at the foot of the panel.
    internal static DockMetrics Masonry { get; } = Grid with { TabHeight = 88, MinPitch = 96 };
    // F: rows of an index page; folded, one sideways tab per note.
    internal static DockMetrics IndexTabs { get; } = new(TabWidth: 232, TabHeight: 54, TabGap: 0, MinPitch: 54, TabShadowHeadroom: 8,
        RestDashLength: 74, RestGap: 4, RestContainerWidth: 22, RestContainerInset: 0, RestContainerPad: 0);

    // G: not a choice of its own. The side designs turn into this row of pills on the top and bottom edges; the pills never overlap.
    internal static DockMetrics TopBar { get; } = new(TabWidth: 140, TabHeight: 34, TabGap: 8, MinPitch: 148, TabShadowHeadroom: 0, ShowsPreview: false,
        RestDashLength: 48, RestGap: 5, RestContainerWidth: 8, RestContainerInset: 0, RestContainerPad: 0, Row: true);

    /// <summary>Width of one tab or card (the whole column unless the design has several).</summary>
    public double CellWidth => CardWidth > 0 ? CardWidth : TabWidth;

    /// <summary>Rows that <paramref name="noteCount"/> tabs take.</summary>
    public int Rows(int noteCount) => (noteCount + Columns - 1) / Columns;

    /// <summary>Least width of the zone that wakes a folded dock: a 6 px rail alone would be too thin to aim at.</summary>
    private const double MinRestSliver = 20;

    /// <summary>Width of the folded strip plus its distance to the screen edge on both sides: the zone that wakes the dock.</summary>
    public double RestSliverWidth => Math.Max(MinRestSliver, RestContainerWidth + 2 * RestContainerInset);

    /// <summary>Length of the folded strip: one mark per note, or the single handle.</summary>
    public double RestStripLength(int noteCount) =>
        noteCount <= 0 ? 0 : SingleRestMark ? RestDashLength : (noteCount + RestColumns - 1) / RestColumns * (RestDashLength + RestGap) - RestGap;

    /// <summary>Step between tabs when they all fit.</summary>
    public double NaturalPitch => (Row ? TabWidth : TabHeight) + TabGap;

    /// <summary>Step under which the preview is hidden instead of being cut by the next tab.</summary>
    public double PreviewVisiblePitch => TabHeight - 4;

    /// <summary>The label's inset with these corners: a tab that ends in a half circle needs its text past the curve, whatever the design.</summary>
    public double LabelInsetFor(bool roundEnds) => roundEnds ? Math.Max(LabelInset, TabHeight / 2) : LabelInset;

    /// <summary>Size of the title text (Classic: 12 pt).</summary>
    public double TitleFontSize => 12 * FontScale;

    /// <summary>Size of the preview text under the title (Classic: 11 pt).</summary>
    public double PreviewFontSize => 11 * FontScale;

    /// <summary>
    /// Distance from the top of a tab to the centre of its preview line, where the waveform of the tinted skin sits: the label's top, the title line,
    /// the gap and half the preview line (Classic: 9 + 16 + 2 + 2 = 29, kept as 9 + 20).
    /// </summary>
    public double WaveTop => LabelTop + 20 * FontScale;

    /// <summary>Whether the row of five buttons (with the optional view button) fits in a tab of this design.</summary>
    public bool FitsViewButton => Row || TabWidth >= FooterWidthFor(5);

    /// <summary>The width of the row of buttons with this design's extra padding.</summary>
    public double FooterWidthFor(int buttons) => FooterWidth(buttons) + 2 * FooterBreath;

    /// <summary>
    /// Width of the row of <paramref name="buttons"/> round buttons at the foot of the dock: 32 px each, 5 px apart, and the padding of the round bar at
    /// both ends (9.5 px: the square one only needs 5). Mirrors <c>EdgeDockWindow.FooterButtonGap</c> and <c>FooterPadding</c>.
    /// </summary>
    public static double FooterWidth(int buttons) => buttons * 32 + (buttons - 1) * 5 + 2 * 9.5;

    /// <summary>Thickness of the window: the tab plus the air of its shadow.</summary>
    public double WindowThickness => TabWidth + EdgeGeometry.ShadowMargin;
}

/// <summary>Which measures go with each design.</summary>
public static class DockDesigns
{
    /// <summary>The metrics of a design. A value this version does not know (a settings file written by a newer one) is read as Classic.</summary>
    public static DockMetrics MetricsFor(DockDesign design) => design switch
    {
        DockDesign.Compact => DockMetrics.Compact,
        DockDesign.Round => DockMetrics.Round,
        DockDesign.Minimal => DockMetrics.Minimal,
        DockDesign.Rail => DockMetrics.Rail,
        DockDesign.Chips => DockMetrics.Chips,
        DockDesign.Bookmarks => DockMetrics.Bookmarks,
        DockDesign.Handle => DockMetrics.Handle,
        DockDesign.Grid => DockMetrics.Grid,
        DockDesign.Masonry => DockMetrics.Masonry,
        DockDesign.IndexTabs => DockMetrics.IndexTabs,
        DockDesign.TopBar => DockMetrics.TopBar,
        _ => DockMetrics.Classic
    };

    /// <summary>The metrics of the design a dock on <paramref name="edge"/> really uses.</summary>
    public static DockMetrics MetricsFor(DockDesign design, EdgePosition edge) => MetricsFor(Effective(design, edge));

    /// <summary>
    /// The design a dock on <paramref name="edge"/> draws. Everything from Rail on is a shape made for a side edge: on the top and bottom ones
    /// they become the row of pills (<see cref="DockDesign.TopBar"/>).
    /// </summary>
    public static DockDesign Effective(DockDesign design, EdgePosition edge) =>
        edge is EdgePosition.Top or EdgePosition.Bottom && design is DockDesign.Rail or DockDesign.Chips or DockDesign.Bookmarks or DockDesign.Handle
            or DockDesign.Grid or DockDesign.Masonry or DockDesign.IndexTabs
            ? DockDesign.TopBar
            : design == DockDesign.TopBar && edge is EdgePosition.Left or EdgePosition.Right
                ? DockDesign.Classic // only a hand-edited settings file can ask for this
                : design;

    /// <summary>How far the ribbon of a note peeks out of a folded Bookmarks dock: three lengths, always the same one for the same note.</summary>
    public static double RibbonLength(Guid noteId) => 14 + noteId.ToByteArray()[0] % 3 * 5;

    /// <summary>
    /// The corner style the dock really uses: the Round design brings round corners with it (its tab ends in a pill) when the setting just follows the look,
    /// but whatever the user chose for the corners wins.
    /// </summary>
    public static DockCornerStyle EffectiveCorners(DockDesign design, DockCornerStyle chosen) =>
        design == DockDesign.Round && chosen == DockCornerStyle.FollowLook ? DockCornerStyle.Round : chosen;
}
