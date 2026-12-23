package app.aldune.domain

import app.aldune.text.NotePreview
import app.aldune.text.ProtectedTitleRules

/** Orden de la lista de notas; los números son los de `NoteListOrder` de Windows (se guardan como número). */
enum class NoteListOrder(val code: Int) {
    DOCK(0), NEWEST(1), OLDEST(2), TITLE(3);

    companion object {
        fun fromCode(code: Int): NoteListOrder = entries.firstOrNull { it.code == code } ?: DOCK
    }
}

/** Port de `NoteListing.Sort`. */
object NoteListing {
    /** Las fijadas arriba van primero y cada grupo conserva el orden elegido (partición estable, sin un «orden de fijado» aparte). */
    fun sort(notes: List<Note>, order: NoteListOrder): List<Note> = sortBy(notes, order).let { sorted ->
        sorted.filter { it.pinnedToTop } + sorted.filterNot { it.pinnedToTop }
    }

    private fun sortBy(notes: List<Note>, order: NoteListOrder): List<Note> = when (order) {
        NoteListOrder.NEWEST -> notes.sortedByDescending { it.updatedAt }
        NoteListOrder.OLDEST -> notes.sortedBy { it.updatedAt }
        // Las protegidas sin nombre visible no enseñan título: al final, en vez de ordenarlas por un texto que no se ve.
        // Con nombre visible se ordenan por él, como cualquier otra.
        NoteListOrder.TITLE -> {
            // By the title the row shows (an untitled note shows the first line of its body), worked out once per note.
            val titles = notes.associate { it.id to (ProtectedTitleRules.visible(it.isProtected, it.protectedTitle) ?: NotePreview.display(it.text, "").title) }
            notes.sortedWith(
                compareBy<Note> { it.isProtected && ProtectedTitleRules.visible(true, it.protectedTitle) == null }
                    .thenBy(String.CASE_INSENSITIVE_ORDER) { titles.getValue(it.id) },
            )
        }
        NoteListOrder.DOCK -> notes
    }
}
