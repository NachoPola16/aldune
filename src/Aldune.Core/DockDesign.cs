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
    Minimal = 3
}
