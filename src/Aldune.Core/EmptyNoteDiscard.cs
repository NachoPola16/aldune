namespace Aldune.Core;

/// <summary>
/// What to do with a note when its window closes, so that every «+» pressed by mistake does not leave an «Untitled» tab behind.
/// Only a note created in this session (<c>isFresh</c>) that is still active and has no text at all goes; one that was emptied by hand,
/// a protected one or one that follows a file stays. A note that never reached a sync profile is deleted (nobody else has it); one that
/// already synced goes to the trash, because a deletion would travel to the other devices and the trash keeps its 30-day net.
/// </summary>
public static class EmptyNoteDiscard
{
    public enum Action { Keep, Delete, Trash }

    public static Action For(Note note, bool isFresh, bool isLinked, bool wasSynced)
    {
        if (!isFresh || isLinked || note.IsProtected || note.State != NoteState.Active) return Action.Keep;
        if (!string.IsNullOrWhiteSpace(note.Text)) return Action.Keep;
        return wasSynced ? Action.Trash : Action.Delete;
    }
}
