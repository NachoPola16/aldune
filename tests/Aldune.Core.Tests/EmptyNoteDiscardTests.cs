using Aldune.Core;
using Xunit;

namespace Aldune.Core.Tests;

public class EmptyNoteDiscardTests
{
    private static Note NoteWith(string text, NoteState state = NoteState.Active, bool isProtected = false) => new()
    {
        Id = Guid.NewGuid(), Text = text, Color = "#FFF", CreatedAt = DateTimeOffset.UnixEpoch, UpdatedAt = DateTimeOffset.UnixEpoch,
        State = state, ScreenOrigin = "primary", IsProtected = isProtected,
    };

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n\t ")]
    public void FreshEmptyNoteNeverSynced_IsDeleted(string text)
    {
        Assert.Equal(EmptyNoteDiscard.Action.Delete, EmptyNoteDiscard.For(NoteWith(text), isFresh: true, isLinked: false, wasSynced: false));
    }

    [Fact]
    public void FreshEmptyNoteThatAlreadySynced_GoesToTheTrash()
    {
        // A signed deletion would reach the other devices; the trash keeps the usual 30-day safety net.
        Assert.Equal(EmptyNoteDiscard.Action.Trash, EmptyNoteDiscard.For(NoteWith(""), isFresh: true, isLinked: false, wasSynced: true));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("☐ ")]          // a box is something the person put there
    public void NoteWithAnyText_IsKept(string text)
    {
        Assert.Equal(EmptyNoteDiscard.Action.Keep, EmptyNoteDiscard.For(NoteWith(text), isFresh: true, isLinked: false, wasSynced: false));
    }

    [Fact]
    public void OlderNoteEmptiedByHand_IsKept()
    {
        Assert.Equal(EmptyNoteDiscard.Action.Keep, EmptyNoteDiscard.For(NoteWith(""), isFresh: false, isLinked: false, wasSynced: false));
    }

    [Fact]
    public void ProtectedLinkedOrNotActiveNotes_AreKept()
    {
        Assert.Equal(EmptyNoteDiscard.Action.Keep, EmptyNoteDiscard.For(NoteWith("", isProtected: true), true, false, false));
        Assert.Equal(EmptyNoteDiscard.Action.Keep, EmptyNoteDiscard.For(NoteWith(""), true, isLinked: true, wasSynced: false));
        Assert.Equal(EmptyNoteDiscard.Action.Keep, EmptyNoteDiscard.For(NoteWith("", NoteState.Archived), true, false, false));
    }
}
