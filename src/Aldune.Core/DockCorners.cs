namespace Aldune.Core;

/// <summary>
/// The shape of the dock's corners, independent of the app's «square corners». Stored as a number in settings.json; <see cref="FollowLook"/> is 0
/// so a file written before this setting existed keeps today's dock (square or rounded as the look says).
/// </summary>
public enum DockCornerStyle
{
    FollowLook = 0,
    Square = 1,
    Soft = 2,
    Round = 3,
}

/// <summary>The pieces of the dock whose corners follow the setting. The ones from <see cref="RailMark"/> on belong to a design with a template of its own.</summary>
public enum DockPart
{
    /// <summary>A tab of the side docks (only its inner corners are drawn).</summary>
    Tab,
    /// <summary>A card of the top and bottom docks, with its four corners.</summary>
    TabFree,
    /// <summary>The bar of buttons and its twin, the label with the name of the view.</summary>
    Footer,
    Mark,
    Strip,
    Thumb,
    Arrow,
    RailMark,
    ChipCard,
    ChipDisc,
    GridCard,
    GridAccent,
    GridMark,
    GridStrip,
    Panel,
    RowHover,
    HandleGrip,
    HandleBadge,
    Dot,
    IndexHover,
    BinderTab,
    BinderMark,
    BarPill,
    BarDot,
    BarMark,
}

/// <summary>
/// The radius of every piece of the dock for each corner style. Pure, so the rule is testable without WPF. No radius chosen by the user is larger than
/// its piece allows: WPF does not clamp a radius, it squeezes the curve, and a capsule turns into an oval or a lens.
/// </summary>
public static class DockCorners
{
    /// <summary>The style once «follow the look» is worked out: on a square look it is <see cref="DockCornerStyle.Square"/>; on a rounded one it stays
    /// <see cref="DockCornerStyle.FollowLook"/>, the dock as it always was. A number this version does not know follows the look.</summary>
    public static DockCornerStyle Resolve(DockCornerStyle style, bool lookSquare) =>
        style is DockCornerStyle.Square or DockCornerStyle.Soft or DockCornerStyle.Round ? style
        : lookSquare ? DockCornerStyle.Square : DockCornerStyle.FollowLook;

    public static bool IsSquare(DockCornerStyle style, bool lookSquare) => Resolve(style, lookSquare) == DockCornerStyle.Square;

    public static double Radius(DockPart part, DockCornerStyle style, bool lookSquare, DockMetrics metrics)
    {
        var (follow, soft, round) = Radii(part, metrics);
        return Resolve(style, lookSquare) switch
        {
            DockCornerStyle.Square => 0,
            DockCornerStyle.Soft => Math.Min(soft, Limit(part, metrics)),
            DockCornerStyle.Round => Math.Min(round, Limit(part, metrics)),
            _ => follow,
        };
    }

    /// <summary>The largest radius the piece takes undistorted: half its short side, or its whole width when only one side is rounded.</summary>
    public static double Limit(DockPart part, DockMetrics metrics) => part switch
    {
        DockPart.Tab or DockPart.TabFree => metrics.TabHeight / 2,
        DockPart.Footer => 21 + metrics.FooterBreath, // the 32 px buttons and 5 px of padding above and below
        DockPart.Mark => 6,
        DockPart.Strip => 10,
        DockPart.Thumb => 5,
        DockPart.Arrow => 11,
        DockPart.RailMark => 6,
        DockPart.ChipCard => 18,
        DockPart.ChipDisc => 13,
        DockPart.GridCard => 32,
        DockPart.GridAccent => 1.5,
        DockPart.GridMark => 4.5,
        DockPart.GridStrip => 26,
        DockPart.Panel => 40,
        DockPart.RowHover => 15,
        DockPart.HandleGrip => 30,
        DockPart.HandleBadge => 11,
        DockPart.Dot => 5,
        DockPart.IndexHover => 23,
        DockPart.BinderTab => 23,
        DockPart.BinderMark => 22,
        DockPart.BarPill => 17,
        DockPart.BarDot => 4,
        DockPart.BarMark => 8,
        _ => 0,
    };

    // Follow = the dock on a rounded look with the setting untouched. For the first pieces those numbers are the ones it has always had, some larger than
    // the piece; they stay so that nobody's dock changes by itself. The designs with their own template take the radii of their mock-up.
    private static (double Follow, double Soft, double Round) Radii(DockPart part, DockMetrics metrics) => part switch
    {
        DockPart.Tab => (14, 14, metrics.TabHeight / 2),
        DockPart.TabFree => (10, 14, metrics.TabHeight / 2),
        DockPart.Footer => (28, 14, 21 + metrics.FooterBreath),
        DockPart.Mark => (8, 4, 6),
        DockPart.Strip => (14, 7, 10),
        DockPart.Thumb => (5, 5, 5),
        DockPart.Arrow => (15, 11, 11),
        DockPart.RailMark => (2, 2, 5),
        DockPart.ChipCard => (18, 18, 18),
        DockPart.ChipDisc => (13, 13, 13),
        DockPart.GridCard => (8, 8, 16),
        DockPart.GridAccent => (1.5, 1.5, 1.5),
        DockPart.GridMark => (2, 2, 4.5),
        DockPart.GridStrip => (8, 8, 10),
        DockPart.Panel => (14, 14, 16),
        DockPart.RowHover => (8, 8, 15),
        DockPart.HandleGrip => (12, 12, 15),
        DockPart.HandleBadge => (11, 11, 11),
        DockPart.Dot => (5, 5, 5),
        DockPart.IndexHover => (6, 6, 12),
        DockPart.BinderTab => (7, 7, 12),
        DockPart.BinderMark => (7, 7, 11),
        DockPart.BarPill => (17, 17, 17),
        DockPart.BarDot => (4, 4, 4),
        DockPart.BarMark => (4, 4, 8),
        _ => (0, 0, 0),
    };
}
