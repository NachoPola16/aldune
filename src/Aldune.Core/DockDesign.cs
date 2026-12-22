namespace Aldune.Core;

/// <summary>
/// The look of the dock as a whole (docs/specs/2026-11-28-customizable-dock-design.md): the shape of its tabs and of its folded state.
/// The values are stored as numbers; 0 is what the dock always was. Each step of the spec adds its designs at the end.
/// </summary>
public enum DockDesign
{
    Classic = 0,
    Compact = 1,
    Round = 2,
    Minimal = 3,
    /// <summary>A: flat rows with a colour stripe; folded, a thin rail.</summary>
    Rail = 4,
    /// <summary>B: pills with the initial of the note; folded, half-hidden round chips.</summary>
    Chips = 5,
    /// <summary>E: notched ribbons; folded, ribbons of different lengths.</summary>
    Bookmarks = 6,
    /// <summary>C: an open panel with the list of titles; folded, one handle with the number of notes.</summary>
    Handle = 7,
    /// <summary>D1: a panel with two columns of small cards; folded, a pill of colour swatches.</summary>
    Grid = 8,
    /// <summary>D2: like Grid, with cards as tall as their note asks.</summary>
    Masonry = 9,
    /// <summary>F: binder tabs with the title written sideways; open, an index page.</summary>
    IndexTabs = 10,
    /// <summary>G: a row of pills on the top and bottom edges. Not offered in Settings: the side designs turn into it there.</summary>
    TopBar = 11
}
