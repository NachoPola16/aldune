package app.aldune.domain

/**
 * What the editor shows about autosave. The editor saves on every pause in typing, so a "Saved" mark must not flicker while the person
 * types: it appears only after a save completes, and any new edit hides it. A failure is different: the text is NOT on disk, so it stays
 * until a later save succeeds.
 */
object SaveIndicator {
    enum class State { HIDDEN, SAVED, FAILED }
    enum class Event { EDITED, SAVED, FAILED, FADED }

    fun next(state: State, event: Event): State = when (event) {
        Event.SAVED -> State.SAVED
        Event.FAILED -> State.FAILED
        Event.EDITED, Event.FADED -> if (state == State.FAILED) State.FAILED else State.HIDDEN
    }
}
