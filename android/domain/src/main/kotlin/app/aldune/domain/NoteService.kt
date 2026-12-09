package app.aldune.domain

import app.aldune.domain.backup.RestoreMode
import app.aldune.domain.backup.RestoreResult
import app.aldune.text.TaskLists
import app.aldune.text.NoteColorAssigner
import app.aldune.text.NoteColorAssignment
import app.aldune.text.NoteOrdering
import app.aldune.text.NoteSearch
import app.aldune.text.ProtectedTitleRules
import app.aldune.text.NoteThemes
import app.aldune.text.NoteTheme
import app.aldune.text.NoteTone
import java.time.Duration
import java.time.Instant

/**
 * Cómo se colorea una nota nueva: los ajustes de Windows (`ActiveThemeId`, `NewNoteTone`, `ColorAssignment`, `FixedNoteColor`) ya resueltos.
 * Los valores por defecto son los de Core cuando no hay ajustes (`AppCoordinator.NextNoteColor`).
 */
data class NewNoteColorSettings(
    val theme: NoteTheme = NoteThemes.builtIn[0],
    val tone: NoteTone = NoteTone.Light,
    val rule: NoteColorAssignment = NoteColorAssignment.RotateAvoidNeighbors,
    val fixedColor: String? = null,
)

/**
 * Las reglas de «qué pasa cuando el usuario toca una nota». Sin Android ni Room: el almacén, el reloj, el id del
 * dispositivo y el generador de ids se inyectan para poder probar cada regla con tiempo y datos controlados.
 *
 * Toda operación local sigue la regla de Core (`NotesRepository`): cuando algo cambia, `UpdatedAt = clock.now` y
 * `syncAuthorDeviceId = null`, para que la sync suba la versión con el `deviceId` de este equipo. Y cuando nada cambia, no se escribe.
 *
 * @param deviceId el de este equipo. Hoy no se usa: las lápidas locales llevan el marcador `local` como en Core, y es la sync la
 * que lo sustituye por el `deviceId` al firmar. Se recibe ya para que F5 no cambie la firma del constructor.
 */
class NoteService(
    private val store: NoteStore,
    private val clock: Clock,
    @Suppress("unused") private val deviceId: String,
    private val idFactory: IdFactory,
    // Compartido con ProtectionService y ConflictResolver (AppContainer): los tres leen-modifican-escriben el mismo NoteStore.
    private val lock: Any = Any(),
    // Historial local de versiones (opcional: sin él el servicio se comporta como siempre). No viaja por la sync.
    private val history: NoteHistory? = null,
) {
    // Todas las operaciones leen, derivan y escriben dentro del mismo cerrojo: dos hilos que cambian cosas distintas de una nota
    // (el texto y el color, p. ej.) nunca se pisan, porque cada uno parte de lo último guardado y no de una copia vieja.
    /** Última hora de edición de texto aceptada por nota (ver [edit]). */
    private val lastTextEdit = HashMap<String, Instant>()

    /**
     * Crea la nota. Solo se llama en la primera edición con texto (spec Android §2.7): abrir una nota nueva y cerrarla sin escribir
     * no deja nada. Una nota creada aquí lleva siempre `LF`.
     *
     * Con [color] `null` se elige como en Windows (`AppCoordinator.NextNoteColor`): [NoteColorAssigner] mirando los colores de las
     * notas activas en el orden del mazo. [viewTag] es la etiqueta de la vista actual: con ella, las vecinas de la nota nueva son
     * solo las de esa etiqueta.
     */
    fun create(
        text: String,
        color: String? = null,
        settings: NewNoteColorSettings = NewNoteColorSettings(),
        screenOrigin: String = "",
        viewTag: String? = null,
        tags: List<String> = emptyList(),
    ): NoteResult<Note> = synchronized(lock) {
        val normalized = LineEnding.normalize(text)
        if (normalized.isEmpty()) return NoteResult.Err(NoteError.EmptyText)

        val now = clock.now()
        // [tags] is how a note born inside a tag view (or a shared space) joins it, like the «+» of the Windows dock. As in [setTags], the last
        // tag with a colour gives it to the note unless one was chosen.
        val noteTags = normalizeTags(tags)
        val tagged = noteTags.lastOrNull { tagColor(it) != null }?.let { tagColor(it) }
        val note = Note(
            id = idFactory.newId(), text = normalized, lineEnding = LineEnding.LF, color = color ?: tagged ?: nextColor(settings, viewTag),
            createdAt = now, updatedAt = now, state = NoteState.ACTIVE, tags = noteTags, screenOrigin = screenOrigin,
        )
        store.put(note)
        NoteResult.Ok(note)
    }

    /**
     * Adds a note that comes from another app (the importer), keeping its original dates, state, tags and pin. It is a single `store.put`, so
     * a note is either fully there or not at all; `syncAuthorDeviceId = null` makes the sync upload it as an edit of this device. Dates are
     * taken as given (the importer clamps them): the clock is deliberately not used. Existing notes are never touched.
     */
    fun importNote(
        text: String, color: String, createdAt: Instant, updatedAt: Instant,
        state: NoteState, tags: List<String>, pinned: Boolean,
    ): NoteResult<Note> = synchronized(lock) {
        val normalized = LineEnding.normalize(text)
        if (normalized.isEmpty()) return NoteResult.Err(NoteError.EmptyText)
        if (color.isBlank()) return NoteResult.Err(NoteError.InvalidArgument("El color no puede estar vacío"))
        val note = Note(
            id = idFactory.newId(), text = normalized, lineEnding = LineEnding.LF, color = color,
            createdAt = createdAt, updatedAt = updatedAt, state = state, tags = normalizeTags(tags), pinnedToTop = pinned,
        )
        store.put(note)
        NoteResult.Ok(note)
    }

    /**
     * Puts the notes of a backup back (see `BackupArchive`). One pass under the lock, so no edit lands in the middle.
     *
     * [RestoreMode.ADD_MISSING] never touches a note that exists and never deletes. [RestoreMode.REPLACE_ALL] deletes the notes that are not
     * in the backup (each leaves its tombstone, so the sync propagates it) and overwrites the ones that differ. A note that is overwritten
     * gets `updatedAt = now` and its previous text goes to the history first: with an older `updatedAt` the sync would hand the server's newer
     * version straight back and the restore would silently undo itself. Notes that are only added keep their dates, unless their id had a deletion marker here: then they get `updatedAt = now` too (and a history version).
     * [clearTombstone] drops a local deletion marker of a restored id, or the sync would keep signing the deletion of a note that is back.
     * Returns the ids of the notes that were written, so the caller can restore their reminders.
     */
    fun restoreBackup(
        notes: List<Note>, mode: RestoreMode, syncConnected: Boolean = false, clearTombstone: (String) -> Unit = {},
    ): Pair<RestoreResult, Set<String>> = synchronized(lock) {
        val now = clock.now()
        val here = store.all().associateBy { it.id }
        var added = 0
        var replaced = 0
        var kept = 0
        var deleted = 0
        val written = LinkedHashSet<String>()
        // Ids with a local deletion marker (older deletions, or the ones the replace below leaves): the server may hold a newer tombstone.
        val tombstoned = store.tombstones().mapTo(HashSet()) { it.noteId }
        if (mode == RestoreMode.REPLACE_ALL) {
            val keep = notes.mapTo(HashSet()) { it.id }
            for (id in here.keys) if (id !in keep && store.delete(id, now)) deleted++
        }
        for (note in notes) {
            val current = here[note.id]
            when {
                current == null -> {
                    // With sync connected, the server may hold a deletion of this id that this device never saw (it was deleted elsewhere): that
                    // tombstone would be newer than the backup's date and delete the note again at the next sync, silently. A restored note is
                    // dated now in that case (and when a local tombstone existed). Without sync nothing can delete it, so its own date stays.
                    val revived = note.id in tombstoned || syncConnected
                    store.put(note.copy(syncAuthorDeviceId = null, updatedAt = if (revived) now else note.updatedAt))
                    if (revived) recordVersion(note.id)
                    clearTombstone(note.id)
                    added++
                    written += note.id
                }
                mode == RestoreMode.ADD_MISSING -> kept++
                // Same content: nothing to write (and nothing for the sync to upload).
                sameContent(current, note) -> kept++
                else -> {
                    recordVersion(note.id)
                    store.put(note.copy(syncAuthorDeviceId = null, updatedAt = now))
                    replaced++
                    written += note.id
                }
            }
        }
        RestoreResult(added, replaced, kept, deleted) to written
    }

    private fun sameContent(a: Note, b: Note) = a.copy(syncAuthorDeviceId = null, updatedAt = b.updatedAt) == b.copy(syncAuthorDeviceId = null)

    private fun nextColor(settings: NewNoteColorSettings, viewTag: String?): String {
        val dockColors = list(NoteState.ACTIVE, tag = viewTag).map { it.color }
        return NoteColorAssigner.assign(settings.theme, settings.tone, settings.rule, settings.fixedColor, dockColors)
    }

    /**
     * Guarda el texto que devuelve el editor. `\r\n` → `\n` solo para trabajar; la nota conserva el salto de línea con el que llegó.
     * Si el texto no cambia no se toca nada: abrir y cerrar una nota no genera versión.
     *
     * **Escrituras desordenadas.** [editedAt] es el momento en que el usuario produjo ese texto (la hora de la pulsación, no la de la
     * escritura). Regla: para una misma nota, una escritura de texto con `editedAt` anterior al de otra ya aceptada se descarta con
     * [NoteError.StaleWrite]; con igual hora gana la última en llegar; sin `editedAt` no se comprueba nada (gana la última, como en Core).
     * La regla compara solo contra otras *escrituras de texto*: un cambio de color, etiquetas o estado posterior no hace «vieja» a una edición
     * de texto, porque se aplica sobre lo último guardado y ninguno pisa al otro. Ojo: la comparación es entre horas del mismo reloj del
     * editor; no debe usarse con la `updatedAt` de una versión llegada por sync, cuyo reloj es el de otro equipo.
     * El registro de la última escritura vive en memoria: tras reiniciar la app no hay nada con qué comparar y la primera escritura gana.
     */
    fun edit(id: String, newText: String, editedAt: Instant? = null): NoteResult<Note> = synchronized(lock) {
        val note = store.get(id) ?: return NoteResult.Err(NoteError.NotFound(id))
        // Antes de mirar editedAt: una escritura rechazada no debe quedar anotada como «última edición de texto».
        if (note.isProtected) return NoteResult.Err(NoteError.Protected(id))

        if (editedAt != null) {
            val last = lastTextEdit[id]
            if (last != null && editedAt < last) return NoteResult.Err(NoteError.StaleWrite(id))
            lastTextEdit[id] = editedAt
        }

        val text = LineEnding.normalize(newText)
        if (text == note.text) return NoteResult.Ok(note)

        val edited = note.copy(text = text, updatedAt = clock.now(), syncAuthorDeviceId = null)
        history?.keepPreviousIfDue(id, note.text, text, edited.updatedAt)
        store.put(edited)
        NoteResult.Ok(edited)
    }

    // ---- Historial de versiones (local; ver NoteHistory) ----

    /** Las versiones guardadas de la nota, la más reciente primero. */
    fun versions(id: String): List<NoteVersion> = synchronized(lock) { history?.versions(id) ?: emptyList() }

    /** Guarda el texto actual como versión (al cerrar la nota). Una nota protegida no guarda nada. */
    fun recordVersion(id: String) = synchronized(lock) {
        val note = store.get(id) ?: return@synchronized
        if (!note.isProtected) history?.record(id, note.text, clock.now())
    }

    /** Vuelve al texto de una versión; antes guarda el actual, así que se puede deshacer. */
    fun restoreVersion(id: String, versionId: Long): NoteResult<Note> = synchronized(lock) {
        val note = store.get(id) ?: return NoteResult.Err(NoteError.NotFound(id))
        if (note.isProtected) return NoteResult.Err(NoteError.Protected(id))
        val version = history?.versions(id)?.firstOrNull { it.id == versionId } ?: return NoteResult.Err(NoteError.NotFound(versionId.toString()))
        history.record(id, note.text, clock.now())
        edit(id, version.text)
    }

    /** Borra el historial de la nota (al protegerla: guarda texto en claro, y una protegida no puede dejarlo en ningún sitio fuera de ella). */
    fun forgetVersions(id: String) = synchronized(lock) { history?.forget(id) }

    /**
     * Ticks (or unticks) the task whose box is at [boxIndex], for the widget. [line] is the whole line as the widget saw it: if the note
     * changed since (an edit here or a sync from another device), the index may now point at another task, so a line that differs is
     * refused and nothing is written. A normal edit otherwise: it syncs like any other.
     */
    fun toggleTask(id: String, boxIndex: Int, line: String): NoteResult<Note> = synchronized(lock) {
        val note = store.get(id) ?: return NoteResult.Err(NoteError.NotFound(id))
        if (note.isProtected) return NoteResult.Err(NoteError.Protected(id))
        if (note.state != NoteState.ACTIVE) return NoteResult.Err(NoteError.InvalidArgument("La nota $id no está activa"))
        val current = if (boxIndex in note.text.indices) app.aldune.text.TaskLines.lineContaining(note.text, boxIndex) else null
        if (current != line) return NoteResult.Err(NoteError.InvalidArgument("La tarea de la nota $id ya no es la que se vio"))
        val toggled = app.aldune.text.TaskLines.toggleCheckboxAt(note.text, boxIndex)
            ?: return NoteResult.Err(NoteError.InvalidArgument("En la posición $boxIndex de la nota $id no hay una casilla"))
        edit(id, toggled)
    }

    /**
     * Añade `item` como tarea al final de la lista de la nota (la lista rápida de la notificación). Solo una nota activa y sin proteger la
     * recibe; un artículo vacío es un no-op (no escribe ni cambia la hora). Es una edición normal: sube por sync como cualquier otra.
     */
    fun appendTask(id: String, item: String): NoteResult<Note> = synchronized(lock) {
        val note = store.get(id) ?: return NoteResult.Err(NoteError.NotFound(id))
        if (note.isProtected) return NoteResult.Err(NoteError.Protected(id))
        if (note.state != NoteState.ACTIVE) return NoteResult.Err(NoteError.InvalidArgument("La nota $id no está activa"))
        edit(id, TaskLists.appendTask(note.text, item))
    }

    fun setColor(id: String, color: String): NoteResult<Note> = synchronized(lock) {
        // Core no valida el color, pero una nota sin color no se puede pintar: lo único que se rechaza es el vacío.
        if (color.isBlank()) return NoteResult.Err(NoteError.InvalidArgument("El color no puede estar vacío"))
        change(id) { if (it.color == color) it else it.copy(color = color) }
    }

    /**
     * Copia de `SetTags` de Core: recorta, quita vacías y repetidas (sin distinguir mayúsculas, gana la primera), y se queda con 20.
     * Conserva la forma recibida: `NoteEquivalence` compara las etiquetas distinguiendo mayúsculas, y cambiarlas crearía conflictos falsos.
     */
    fun setTags(id: String, tags: List<String>): NoteResult<Note> = synchronized(lock) {
        val normalized = normalizeTags(tags)
        change(id) { note ->
            if (note.tags == normalized) return@change note
            // A tag with a colour gives it to the note it is added to (the last one added wins); tags the note already had change nothing, so
            // saving the same list again does not undo a colour picked by hand. Twin of `NotesRepository.SetTags` in Core.
            val gained = normalized.lastOrNull { tag -> note.tags.none { it.equals(tag, ignoreCase = true) } && tagColor(tag) != null }
            note.copy(tags = normalized, color = gained?.let { tagColor(it) } ?: note.color)
        }
    }

    /** The colour each tag gives its notes (tag in lower case → hex), a setting of this device that the app keeps up to date. Not synced. */
    @Volatile var tagColors: Map<String, String> = emptyMap()

    private fun tagColor(tag: String): String? = tagColors.entries.firstOrNull { it.key.equals(tag, ignoreCase = true) }?.value

    private fun hasTag(note: Note, tag: String) = note.tags.any { it.equals(tag, ignoreCase = true) }

    /**
     * Renames [from] to [to] in every note that carries it (any state). It is not «gaining» a tag, so colours do not change. A name that is
     * empty changes nothing. Returns how many notes changed.
     */
    fun renameTag(from: String, to: String): Int = synchronized(lock) {
        val name = to.trimDotNet()
        if (name.isEmpty()) return 0
        store.all().filter { hasTag(it, from) }.count { note ->
            val renamed = normalizeTags(note.tags.map { if (it.equals(from, ignoreCase = true)) name else it })
            change(note.id) { if (it.tags == renamed) it else it.copy(tags = renamed) } is NoteResult.Ok
        }
    }

    /** Takes [tag] off every note that carries it (the notes stay). Returns how many notes changed. */
    fun removeTag(tag: String): Int = synchronized(lock) {
        store.all().filter { hasTag(it, tag) }.count { note ->
            val rest = note.tags.filterNot { it.equals(tag, ignoreCase = true) }
            change(note.id) { it.copy(tags = rest) } is NoteResult.Ok
        }
    }

    /** Sends to the trash the active and archived notes that carry [tag] (they keep it, so restoring brings both back). Returns how many. */
    fun trashNotesWithTag(tag: String): Int = synchronized(lock) {
        store.all().filter { it.state != NoteState.TRASHED && hasTag(it, tag) }.count { trash(it.id) is NoteResult.Ok }
    }

    /** Paints the active and archived notes that carry [tag] with [color] (the notes' own colour, so it syncs); trashed ones are left alone. */
    fun applyTagColor(tag: String, color: String) = synchronized(lock) {
        store.all()
            .filter { it.state != NoteState.TRASHED && it.tags.any { t -> t.equals(tag, ignoreCase = true) } }
            .forEach { setColor(it.id, color) }
    }

    /**
     * Fija o desfija la nota arriba de las listas. Cuenta como una edición (la sella `change`): sin refrescar `updatedAt` la sync no
     * volvería a publicar la nota y el otro equipo nunca vería el pin.
     */
    fun setPinned(id: String, pinned: Boolean): NoteResult<Note> = synchronized(lock) {
        change(id) { if (it.pinnedToTop == pinned) it else it.copy(pinnedToTop = pinned) }
    }

    /** Cambia el ajuste de tareas hechas de la nota. Cuenta como edición (la sella `change`) por la misma razón que [setPinned]. */
    fun setCompletedTasks(id: String, policy: Int, delayMinutes: Int = 0): NoteResult<Note> = synchronized(lock) {
        val (value, delay) = CompletedTasksPolicy.resolve(policy, delayMinutes)
        change(id) { if (it.completedTasks == value && it.completedTasksDelay == delay) it else it.copy(completedTasks = value, completedTasksDelay = delay) }
    }

    fun archive(id: String): NoteResult<Note> = setState(id, NoteState.ARCHIVED)

    fun trash(id: String): NoteResult<Note> = setState(id, NoteState.TRASHED)

    /** Saca la nota del archivo o de la papelera. */
    fun restore(id: String): NoteResult<Note> = setState(id, NoteState.ACTIVE)

    /**
     * Como [archive]/[trash]/[restore] pero con el código numérico del estado (0, 1, 2), que es como llega de la base o de sync.
     * Un código que no existe es un error, no se redondea a ningún estado.
     */
    fun changeState(id: String, stateCode: Int): NoteResult<Note> {
        val state = NoteState.fromCode(stateCode)
            ?: return NoteResult.Err(NoteError.InvalidArgument("Estado desconocido: $stateCode"))
        return setState(id, state)
    }

    private fun setState(id: String, state: NoteState): NoteResult<Note> = synchronized(lock) {
        change(id) { if (it.state == state) it else it.copy(state = state) }
    }

    /**
     * Borra del todo una nota que está en la papelera y deja la lápida local. Desde cualquier otro estado es un error:
     * saltarse la papelera quitaría la red de seguridad que hace perdonable el borrado (comentario de `NotesRepository.Delete`).
     */
    fun deleteForever(id: String): NoteResult<Unit> = synchronized(lock) {
        val note = store.get(id) ?: return NoteResult.Err(NoteError.NotFound(id))
        if (note.state != NoteState.TRASHED) return NoteResult.Err(NoteError.NotInTrash(id, note.state))
        store.delete(id, clock.now())
        history?.forget(id)
        lastTextEdit.remove(id)
        NoteResult.Ok(Unit)
    }

    /** Borra las de la papelera con más de [days] días sin cambios (estrictamente más viejas, como `PurgeExpiredTrash`). Devuelve cuántas. */
    fun purgeTrashed(days: Int = DEFAULT_TRASH_RETENTION_DAYS): NoteResult<Int> = synchronized(lock) {
        if (days < 0) return NoteResult.Err(NoteError.InvalidArgument("Los días de papelera no pueden ser negativos"))
        val now = clock.now()
        val cutoff = now.minus(Duration.ofDays(days.toLong()))
        val expired = store.all().filter { it.state == NoteState.TRASHED && it.updatedAt < cutoff }
        // The tombstone carries the moment the note entered the bin, not the purge: a restore or edit made meanwhile on a device that was
        // offline is then newer and wins instead of being deleted by a purge it never saw. The extra millisecond breaks the tie with the
        // trashed version already in the store (same date and author), which would otherwise never be replaced by the tombstone.
        // (Android keeps the deck position in the note row, so there are no order or task leftovers to clean here.)
        expired.forEach { store.delete(it.id, it.updatedAt.plusMillis(1)); history?.forget(it.id); lastTextEdit.remove(it.id) }
        NoteResult.Ok(expired.size)
    }

    private fun searchable(note: Note, query: String): Boolean {
        if (!note.isProtected) return NoteSearch.matchesNote(note.text, note.tags, query)
        if (query.trimDotNet().isEmpty()) return true
        val name = ProtectedTitleRules.visible(true, note.protectedTitle) ?: return false
        return NoteSearch.matchesNote(name, emptyList(), query)
    }

    /** La nota con ese id, o `null`. Es lo que lee el editor al abrir una nota. */
    fun get(id: String): Note? = synchronized(lock) { store.get(id) }

    /**
     * Las notas de un estado en el orden del mazo, filtradas por etiqueta (sin distinguir mayúsculas) y por búsqueda en texto y etiquetas.
     * Una etiqueta `null` o una búsqueda vacía no filtran. Con una búsqueda no vacía las protegidas solo salen si coincide su nombre
     * visible (que ya se ve en la lista): su texto es desconocido y buscar por sus etiquetas daría pistas de una nota que el usuario ha
     * cerrado con contraseña.
     */
    fun list(filter: NoteState, query: String = "", tag: String? = null): List<Note> = synchronized(lock) {
        matching(dockOrdered(store.all().filter { it.state == filter }), query, tag)
    }

    /**
     * Every state's notes, each in dock order, from ONE read of the store. The list screen needs several views of the same data (items,
     * per-state counters, tags); asking [list] for each decrypted every note again, on every autosave.
     */
    fun listByState(): Map<NoteState, List<Note>> = synchronized(lock) {
        val all = store.all()
        NoteState.entries.associateWith { state -> dockOrdered(all.filter { it.state == state }) }
    }

    /** The tag and search filters of [list], applied to notes already read (keeps their order). */
    fun matching(notes: List<Note>, query: String = "", tag: String? = null): List<Note> =
        notes.filter { note -> tag == null || note.tags.any { it.equals(tag, ignoreCase = true) } }.filter { searchable(it, query) }

    /**
     * Pone la nota [id] justo después de [beforeId] y antes de [afterId], que son sus vecinas en la lista que el usuario está viendo
     * (`null` de un lado = extremo de esa lista). Port de `MoveNote` de Core: escribe **una sola fila** si el mazo ya está numerado y
     * cabe un número entre las vecinas; si alguna nota del estado no tiene posición (primer arrastre) o el hueco se agotó, numera todo el
     * estado con [NoteOrdering.spaced] y toca todas, porque la posición viaja dentro de cada nota y una no tocada no se volvería a subir.
     * Soltarla donde ya está no escribe nada (Core la reescribiría con el punto medio: una versión de sync sin ningún cambio visible).
     */
    fun move(id: String, beforeId: String?, afterId: String?): NoteResult<Note> = synchronized(lock) {
        val note = store.get(id) ?: return NoteResult.Err(NoteError.NotFound(id))
        val before = beforeId?.let { neighbour(it, note) ?: return neighbourError(it, note) }
        val after = afterId?.let { neighbour(it, note) ?: return neighbourError(it, note) }

        val current = dockOrdered(store.all().filter { it.state == note.state })
        val others = current.filter { it.id != id }
        if (before == null && after == null) {
            if (others.isEmpty()) return NoteResult.Ok(note)
            return NoteResult.Err(NoteError.InvalidArgument("Hace falta al menos una nota vecina para colocar $id"))
        }

        val beforePosition = before?.dockPosition
        val afterPosition = after?.dockPosition
        if (beforePosition != null && afterPosition != null && beforePosition > afterPosition) {
            return NoteResult.Err(NoteError.InvalidArgument("Las vecinas de $id están en orden inverso"))
        }

        val insertAt = if (before != null) others.indexOfFirst { it.id == before.id } + 1 else others.indexOfFirst { it.id == after!!.id }
        val reordered = others.toMutableList().apply { add(insertAt, note) }
        if (reordered.map { it.id } == current.map { it.id }) return NoteResult.Ok(note)

        val now = clock.now()
        // Igual que Core: basta una nota sin posición en el estado para numerarlo entero (es la primera vez que se arrastra).
        val target = if (others.all { it.dockPosition != null }) NoteOrdering.between(beforePosition, afterPosition) else null
        if (target != null) {
            val moved = note.copy(dockPosition = target, updatedAt = now, syncAuthorDeviceId = null)
            store.put(moved)
            return NoteResult.Ok(moved)
        }

        val positions = NoteOrdering.spaced(reordered.size)
        var moved = note
        reordered.forEachIndexed { index, item ->
            val renumbered = item.copy(dockPosition = positions[index], updatedAt = now, syncAuthorDeviceId = null)
            store.put(renumbered)
            if (item.id == id) moved = renumbered
        }
        NoteResult.Ok(moved)
    }

    /**
     * La vecina si existe, es de otra nota y está en el mismo estado (el orden del mazo es por estado) y en el mismo grupo de fijado:
     * las fijadas van siempre delante, así que arrastrar no cruza esa frontera y una vecina del otro grupo no daría un orden coherente.
     */
    private fun neighbour(neighbourId: String, moved: Note): Note? =
        store.get(neighbourId)?.takeIf { it.id != moved.id && it.state == moved.state && it.pinnedToTop == moved.pinnedToTop }

    private fun neighbourError(neighbourId: String, moved: Note): NoteResult.Err {
        val found = store.get(neighbourId) ?: return NoteResult.Err(NoteError.NotFound(neighbourId))
        val reason = when {
            found.id == moved.id -> "Una nota no puede ser vecina de sí misma"
            found.state != moved.state -> "La vecina $neighbourId está en ${found.state}, no en ${moved.state}"
            else -> "La vecina $neighbourId y ${moved.id} no están en el mismo grupo de fijado"
        }
        return NoteResult.Err(NoteError.InvalidArgument(reason))
    }

    /** El orden del mazo de `NotesRepository.GetByState` (`ORDER BY COALESCE(Position, 1e18), CreatedAt`); la regla vive en [DockOrder]. */
    private fun dockOrdered(notes: List<Note>): List<Note> = DockOrder.sort(notes)

    /**
     * Aplica un cambio local a una nota. Si [transform] devuelve la misma nota, no hay cambio y no se escribe; si devuelve otra,
     * se sella como edición de este equipo (`UpdatedAt` y autor), que es lo que hace cada `Set*` de `NotesRepository`.
     */
    private inline fun change(id: String, transform: (Note) -> Note): NoteResult<Note> {
        val note = store.get(id) ?: return NoteResult.Err(NoteError.NotFound(id))
        val changed = transform(note)
        if (changed == note) return NoteResult.Ok(note)

        val stamped = changed.copy(updatedAt = clock.now(), syncAuthorDeviceId = null)
        store.put(stamped)
        return NoteResult.Ok(stamped)
    }

    companion object {
        const val DEFAULT_TRASH_RETENTION_DAYS = 30
        const val MAX_TAGS = 20

        fun normalizeTags(tags: List<String>): List<String> {
            val seen = HashSet<String>()
            val result = ArrayList<String>()
            for (raw in tags) {
                val tag = raw.trimDotNet()
                if (tag.isEmpty() || !seen.add(ordinalIgnoreCaseKey(tag))) continue
                result.add(tag)
                if (result.size == MAX_TAGS) break
            }
            return result
        }

        /**
         * `StringComparer.OrdinalIgnoreCase` de .NET: pasa a mayúsculas carácter a carácter (mapa simple, sin cambiar la longitud),
         * así que «ß» no es «SS» como sí lo sería con `String.uppercase()`.
         */
        private fun ordinalIgnoreCaseKey(text: String): String {
            val builder = StringBuilder(text.length)
            text.codePoints().forEach { builder.appendCodePoint(Character.toUpperCase(it)) }
            return builder.toString()
        }
    }
}
