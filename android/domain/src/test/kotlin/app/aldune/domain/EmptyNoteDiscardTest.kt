package app.aldune.domain

import java.time.Instant
import kotlin.test.Test
import kotlin.test.assertEquals

class EmptyNoteDiscardTest {
    private fun note(text: String = "", state: NoteState = NoteState.ACTIVE, isProtected: Boolean = false) = Note(
        id = "n1", text = text, lineEnding = LineEnding.LF, color = "#FFF59D",
        createdAt = Instant.EPOCH, updatedAt = Instant.EPOCH, state = state, isProtected = isProtected,
    )

    private fun decide(
        note: Note, fresh: Boolean = true, linked: Boolean = false, synced: Boolean = false,
    ) = EmptyNoteDiscard.decide(note, fresh, linked, synced)

    @Test
    fun `a fresh empty note that never synced is deleted`() = assertEquals(EmptyNoteDiscard.Action.DELETE, decide(note()))

    @Test
    fun `a fresh empty note that already synced goes to the trash`() = assertEquals(EmptyNoteDiscard.Action.TRASH, decide(note(), synced = true))

    @Test
    fun `whitespace only counts as empty`() = assertEquals(EmptyNoteDiscard.Action.DELETE, decide(note(" \n\t  ")))

    @Test
    fun `a note with text stays`() = assertEquals(EmptyNoteDiscard.Action.KEEP, decide(note("hola")))

    @Test
    fun `a note emptied by hand (not fresh) stays`() = assertEquals(EmptyNoteDiscard.Action.KEEP, decide(note(), fresh = false))

    @Test
    fun `linked, protected, archived and trashed notes stay`() {
        assertEquals(EmptyNoteDiscard.Action.KEEP, decide(note(), linked = true))
        assertEquals(EmptyNoteDiscard.Action.KEEP, decide(note(isProtected = true)))
        assertEquals(EmptyNoteDiscard.Action.KEEP, decide(note(state = NoteState.ARCHIVED)))
        assertEquals(EmptyNoteDiscard.Action.KEEP, decide(note(state = NoteState.TRASHED)))
    }
}
