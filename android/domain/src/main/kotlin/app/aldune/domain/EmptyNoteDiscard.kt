package app.aldune.domain

/**
 * What to do with a note when its editor closes, so that every «+» pressed by mistake does not leave an empty note behind (the same rule as
 * `EmptyNoteDiscard` in Core). Only a note created in this editor session that is still active and has no text at all goes; one emptied by
 * hand, a protected one or one linked to a file stays. A note that never synced is deleted (nobody else has it); one that already synced
 * goes to the trash, because a deletion would travel to the other devices and the trash keeps its safety net.
 */
object EmptyNoteDiscard {
    enum class Action { KEEP, DELETE, TRASH }

    fun decide(note: Note, isFresh: Boolean, isLinked: Boolean, wasSynced: Boolean): Action = when {
        !isFresh || isLinked || note.isProtected || note.state != NoteState.ACTIVE -> Action.KEEP
        !note.text.isBlankDotNet() -> Action.KEEP
        wasSynced -> Action.TRASH
        else -> Action.DELETE
    }

    // Same meaning as string.IsNullOrWhiteSpace in C#, which decides this on Windows.
    private fun String.isBlankDotNet(): Boolean = all { it.isDotNetWhiteSpace() }
}
