using Aldune.Core;
using Xunit;

namespace Aldune.Core.Tests;

public class DockAuditTests
{
    [Theory]
    [InlineData(10, 21, 10, 0)]   // everything fits
    [InlineData(21, 21, 21, 0)]   // exactly full: no room is given away
    [InlineData(58, 21, 20, 38)]  // the last place goes to the count
    [InlineData(5, 2, 1, 4)]      // the smallest strip that can still count
    [InlineData(5, 1, 1, 0)]      // a single mark stays a mark
    [InlineData(5, 0, 0, 0)]
    public void The_folded_strip_says_how_many_notes_it_leaves_out(int notes, int places, int marks, int hidden)
    {
        Assert.Equal((marks, hidden), EdgeGeometry.RestOverflow(notes, places));
    }

    [Theory]
    [InlineData(100, 500, false)]  // on the list
    [InlineData(-40, 500, false)]  // a little off the side
    [InlineData(-61, 500, true)]
    [InlineData(400, 500, true)]
    public void A_tab_let_go_far_from_a_side_dock_cancels(double x, double y, bool away)
    {
        Assert.Equal(away, NoteOrdering.DroppedAway(x, y, 200, 300, checkX: true, checkY: false));
    }

    [Theory]
    [InlineData(5000, 40, false)]  // past the ends along the list is still a reorder
    [InlineData(10, -61, true)]
    [InlineData(10, 361, true)]
    public void A_top_or_bottom_dock_looks_at_the_other_axis(double x, double y, bool away)
    {
        Assert.Equal(away, NoteOrdering.DroppedAway(x, y, 200, 300, checkX: false, checkY: true));
    }


    [Theory]
    [InlineData(-60, 0, false)]  // exactly the allowed distance is still a reorder, on every side
    [InlineData(260, 0, false)]
    [InlineData(261, 0, true)]
    [InlineData(0, -60, false)]
    [InlineData(0, 360, false)]
    public void The_cancel_distance_itself_still_reorders(double x, double y, bool away)
    {
        Assert.Equal(away, NoteOrdering.DroppedAway(x, y, 200, 300, checkX: true, checkY: true));
    }
}
