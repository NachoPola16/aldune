package app.aldune.ui

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.SavedStateHandle
import androidx.lifecycle.viewModelScope
import app.aldune.AldunaApp
import app.aldune.AppContainer
import app.aldune.capture.CaptureRequest
import app.aldune.audio.UiSounds
import app.aldune.data.AppSettings
import app.aldune.export.AutoExportStatus
import app.aldune.export.AutoExportWork
import app.aldune.data.SettingsStore
import app.aldune.domain.NoteVersion
import app.aldune.domain.KnownTags
import app.aldune.domain.TagColors
import app.aldune.domain.TagDrop
import app.aldune.domain.TagOrder
import app.aldune.core.ProtectedNotes
import app.aldune.core.UnlockedProtectedNote
import app.aldune.domain.LineEnding
import app.aldune.domain.LostReason
import app.aldune.domain.Note
import app.aldune.domain.NewNoteColorSettings
import app.aldune.domain.NoteListItem
import app.aldune.domain.SoundEvent
import app.aldune.domain.NoteListOrder
import app.aldune.domain.NoteListing
import app.aldune.text.AndroidReleaseUpdate
import app.aldune.text.NoteColorAssigner
import app.aldune.text.NoteColorAssignment
import app.aldune.domain.EmptyNoteDiscard
import app.aldune.domain.NoteResult
import app.aldune.domain.NoteService
import app.aldune.domain.SharedNote
import app.aldune.domain.SharedNoteText
import app.aldune.domain.NoteState
import app.aldune.domain.backup.BackupArchive
import app.aldune.domain.backup.BackupContent
import app.aldune.domain.backup.BackupFailure
import app.aldune.domain.backup.BackupManifest
import app.aldune.domain.backup.BackupReadResult
import app.aldune.domain.backup.BackupReminders
import app.aldune.domain.backup.RestoreMode
import app.aldune.domain.backup.RestorePreview
import app.aldune.domain.backup.RestoreResult
import app.aldune.domain.backup.SafetyBackups
import app.aldune.domain.importing.ImportColorPolicy
import app.aldune.domain.importing.ImportFailure
import app.aldune.domain.importing.ImportInput
import app.aldune.domain.importing.ImportPlan
import app.aldune.domain.importing.ImportPreview
import app.aldune.domain.importing.ImportResult
import app.aldune.domain.importing.ImportSourceKind
import app.aldune.domain.importing.ImportSources
import app.aldune.domain.importing.NoteImporter
import app.aldune.syncclient.ConflictKind
import app.aldune.syncclient.ProtectionError
import app.aldune.text.ProtectedTitleRules
import app.aldune.syncclient.ProtectionResult
import app.aldune.syncclient.ProtectionService
import app.aldune.syncclient.SharedSpace
import app.aldune.syncclient.SharedSpaces
import app.aldune.syncclient.SpaceSource
import app.aldune.syncclient.SyncEvent
import app.aldune.syncing.SyncController
import app.aldune.text.ConflictDiff
import app.aldune.text.DiffLine
import app.aldune.text.NoteThemes
import app.aldune.text.NoteTitleHelper
import app.aldune.text.NoteTone
import app.aldune.widget.WidgetUpdater
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.delay
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.receiveAsFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.flatMapLatest
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.flowOf
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import java.time.Instant

/** Una nota que ganó un borrado de otro equipo mientras se editaba aquí: ya no existe y su versión editada se puede recuperar. */
data class OrphanConflict(val noteId: String, val title: String, val isProtected: Boolean)

sealed interface UiState {
    data object Loading : UiState

    /** La clave de las notas no se puede recuperar; no se ha borrado nada. La pantalla explica y ofrece «empezar de cero». */
    data class KeyLost(val reason: LostReason) : UiState

    data class Ready(
        val filter: NoteState = NoteState.ACTIVE,
        val query: String = "",
        val tag: String? = null,
        val myNotesOnly: Boolean = false,
        val items: List<NoteListItem> = emptyList(),
        /**
         * The tag and the search that [items] were listed for. They lag behind [tag] and [query] for a moment after a change (the list is read
         * on the I/O thread), and the screen lays the list out by what it really holds: grouping notes of one tag as if they were all of them
         * made the groups jump when going back to «All».
         */
        val itemsTag: String? = null,
        val itemsQuery: String = "",
        val allTags: List<String> = emptyList(),
        /** Cuántas notas hay en cada estado, para las pestañas. */
        val counts: Map<NoteState, Int> = emptyMap(),
        /** Los conflictos sin nota (ganó un borrado): la lista «N conflictos». */
        val orphans: List<OrphanConflict> = emptyList(),
        /** La hora de los recordatorios puestos, por id de nota: la campana de la fila. */
        val reminders: Map<String, Instant> = emptyMap(),
    ) : UiState
}

/**
 * Pega el dominio con la interfaz. Todo el trabajo con la base va en el hilo de E/S y de uno en uno (un cerrojo): las operaciones del
 * dominio ya son atómicas, pero el orden en que se aplican y se refresca la lista tiene que ser el que pidió el usuario.
 */
private const val AUTOSAVE_MS = 600L
private const val HIGHLIGHT_MS = 3_000L
private const val UPDATE_CHECK_INTERVAL_MS = 24 * 60 * 60 * 1000L

private const val NEW_NOTE_ID = "newNoteId"

class NotesViewModel(application: Application, private val savedState: SavedStateHandle) : AndroidViewModel(application) {
    private val container = (application as AldunaApp).container
    private val io = Mutex()
    private val settingsStore = SettingsStore(application)
    private var service: NoteService? = null
    private var protection: ProtectionService? = null
    private var ready: AppContainer.Opened.Ready? = null
    private var placeholder: String = "New note"
    private var protectedTitle: String = "Protected note"

    private val _sync = MutableStateFlow<SyncController?>(null)

    /** La sync, cuando la base ya está abierta (hasta entonces `null`). La pantalla de Ajustes y la lista leen su estado de aquí. */
    val sync: StateFlow<SyncController?> = _sync.asStateFlow()

    /** What each sync profile syncs, as the screens need it to tell where a note lives (see [SharedSpaces.locationOf]). */
    @OptIn(kotlinx.coroutines.ExperimentalCoroutinesApi::class)
    val profileSources: StateFlow<List<SpaceSource>> = _sync
        .flatMapLatest { controller -> controller?.profiles ?: flowOf(emptyList()) }
        .map { profiles -> profiles.map { SpaceSource(it.id, it.profileName, it.scope) } }
        .stateIn(viewModelScope, SharingStarted.Eagerly, emptyList())

    /**
     * The shared spaces (the tag profiles, as «Familia»), for the screens that offer sharing a note and the list that tells «My notes» from
     * what is shared. Empty until the sync is up or while no profile syncs a tag. See [SharedSpaces].
     */
    val spaces: StateFlow<List<SharedSpace>> = profileSources
        .map { sources -> SharedSpaces.of(sources) }
        .stateIn(viewModelScope, SharingStarted.Eagerly, emptyList())

    private val _externalEdits = MutableSharedFlow<String>(extraBufferCapacity = 16)

    /** La sync cambió el texto de una nota abierta en el editor (clave del borrador): el editor tiene que recargarlo, o lo pisaría al escribir. */
    val externalEdits: SharedFlow<String> = _externalEdits
    private val _deletedNotes = MutableSharedFlow<String>(extraBufferCapacity = 16)

    /** La sync borró (por un borrado firmado) la nota abierta en el editor de la clave dada: el editor tiene que cerrarse. */
    val deletedNotes: SharedFlow<String> = _deletedNotes
    private var started = false

    private val _capture = MutableStateFlow<CaptureRequest?>(null)

    /** Lo que pidió una puerta de captura y la interfaz aún no ha atendido. Se queda ahí hasta que haya pantalla (la base tarda en abrirse). */
    val capture: StateFlow<CaptureRequest?> = _capture.asStateFlow()

    fun requestCapture(request: CaptureRequest) {
        _capture.value = request
    }

    fun captureHandled() {
        _capture.value = null
    }

    /** Pide repintar el widget (agrupado: ver [WidgetUpdater]). Se llama tras todo lo que cambia notas o ajustes que el widget pinta. */
    private fun widgetChanged() = WidgetUpdater.request(getApplication())

    /** Qué hacer al tocar una tira del widget. */
    enum class OpenOutcome { OPEN, GONE }

    /** La nota puede haber cambiado desde que el widget se pintó: ya no existe, o ya no está activa (GONE). Una protegida se abre: el editor pide su contraseña. */
    suspend fun resolveOpen(id: String): OpenOutcome = withContext(Dispatchers.IO) {
        io.withLock {
            val note = service?.get(id)
            when {
                note == null || note.state != NoteState.ACTIVE -> OpenOutcome.GONE
                else -> OpenOutcome.OPEN
            }
        }
    }

    private val _highlight = MutableStateFlow<String?>(null)

    /** La fila que la lista señala un momento (tocar una protegida en el widget: abrirla es de F7, aquí solo se ve dónde está). */
    val highlight: StateFlow<String?> = _highlight.asStateFlow()

    fun highlightNote(id: String) {
        // Con una búsqueda o una etiqueta puesta la fila podría no verse.
        update { it.copy(filter = NoteState.ACTIVE, query = "", tag = null) }
        _highlight.value = id
        viewModelScope.launch {
            delay(HIGHLIGHT_MS)
            if (_highlight.value == id) _highlight.value = null
        }
    }

    /** Qué pasó al guardar un texto compartido. */
    sealed interface SharedOutcome {
        /** Se creó la nota [id]: hay que abrirla en el editor. */
        data class Created(val id: String) : SharedOutcome
        data object Empty : SharedOutcome
        data object TooLong : SharedOutcome
    }

    /**
     * Guarda lo que otra app compartió. La nota se crea ya, sin esperar al editor: el texto no lo ha escrito el usuario aquí, y si no se
     * crea ahora, un cierre antes de tocar nada lo perdería. (Una nota nueva vacía no existe hasta el primer carácter; esta ya tiene texto.)
     */
    suspend fun createShared(text: String?, subject: String?): SharedOutcome = withContext(Dispatchers.IO + NonCancellable) {
        when (val composed = SharedNoteText.compose(text, subject)) {
            SharedNote.Empty -> SharedOutcome.Empty
            SharedNote.TooLong -> SharedOutcome.TooLong
            is SharedNote.Text -> io.withLock {
                val created = service?.create(composed.value, settings = newNoteColors()) as? NoteResult.Ok
                if (created != null) sounds.play(SoundEvent.NOTE_CREATED)
                refreshLocked()
                syncEvent(SyncEvent.LocalChange)
                widgetChanged()
                created?.let { SharedOutcome.Created(it.value.id) } ?: SharedOutcome.Empty
            }
        }
    }

    private val _state = MutableStateFlow<UiState>(UiState.Loading)
    val state: StateFlow<UiState> = combine(_state, spaces) { current, sharedSpaces ->
        if (current is UiState.Ready && current.myNotesOnly) {
            current.copy(items = current.items.filter { SharedSpaces.isPrivate(it.tags, sharedSpaces) })
        } else current
    }.stateIn(viewModelScope, SharingStarted.Eagerly, UiState.Loading)

    private val _settings = MutableStateFlow(settingsStore.load())
    val settings: StateFlow<AppSettings> = _settings.asStateFlow()

    private val sounds = UiSounds(application) { _settings.value.sounds }.also { it.preload() }

    /** Hace sonar un evento si el usuario lo tiene elegido (apagado de fábrica, ver `SoundPlan`). */
    fun playSound(event: SoundEvent) = sounds.play(event)

    /** Para «Probar» en Ajustes: suena lo que hay elegido para [event] aunque el interruptor general esté apagado. Si el teléfono lo
     * va a silenciar (timbre en silencio o vibración, No molestar), lo devuelve para que Ajustes lo diga en vez de quedarse mudo. */
    fun previewSound(event: SoundEvent): app.aldune.audio.UiSounds.Silence? {
        val choice = _settings.value.sounds.choices[event.id]?.let(app.aldune.domain.SoundChoice::fromCode) ?: return null
        return sounds.preview(choice, _settings.value.sounds.volumeFactor)
    }

    fun updateSettings(transform: (AppSettings) -> AppSettings) {
        val previous = _settings.value
        val next = transform(previous)
        _settings.value = next
        settingsStore.save(next)
        if (next.tagColors != previous.tagColors) service?.tagColors = TagColors.decode(next.tagColors)
        // El orden de la lista y el trabajo de segundo plano dependen de estos ajustes: se aplican al momento.
        if (next.listOrder != previous.listOrder) launchIo { refreshLocked() }
        if (next.syncInBackground != previous.syncInBackground) _sync.value?.refreshSchedule()
        if (next.sounds.enabled && !previous.sounds.enabled) sounds.preload()
        if (next.autoExportEnabled != previous.autoExportEnabled || next.autoExportUri != previous.autoExportUri || next.autoExportArchived != previous.autoExportArchived) {
            AutoExportWork.apply(getApplication(), next)
            if (AutoExportWork.isActive(next)) AutoExportWork.kick(getApplication(), immediate = true)
        }
        // El aspecto, el idioma y la vista previa cambian lo que pinta el widget.
        widgetChanged()
    }

    init {
        launchIo {
            when (val opened = container.open()) {
                is AppContainer.Opened.KeyLost -> _state.value = UiState.KeyLost(opened.reason)
                is AppContainer.Opened.Ready -> start(opened.notes, opened)
            }
        }
    }

    /** El título de una nota sin texto, en el idioma de la interfaz (lo pone la pantalla al arrancar). */
    fun setPlaceholder(text: String) {
        placeholder = text
    }

    /** El título de una nota protegida en la lista, en el idioma de la interfaz. */
    fun setProtectedTitle(text: String) {
        protectedTitle = text
    }

    fun startOver() = launchIo { container.startOver().let { start(it.notes, it) } }

    override fun onCleared() {
        // La sync sigue viva (es del proceso); solo se suelta la referencia a este ViewModel, que ya no existe.
        _sync.value?.onNotesChanged = null
        _sync.value?.onLookApplied = null
        sounds.release()
    }

    private fun start(notes: NoteService, opened: AppContainer.Opened.Ready) {
        service = notes
        notes.tagColors = TagColors.decode(_settings.value.tagColors)
        AutoExportStatus.init(getApplication())
        AutoExportWork.apply(getApplication(), _settings.value)
        protection = opened.protection
        ready = opened
        _sync.value = opened.sync.also {
            it.onNotesChanged = { launchIo { reconcileDrafts(); refreshLocked(); widgetChanged() } }
            // A pass wrote a newer look to the settings: the interface takes them again.
            it.onLookApplied = { _settings.value = settingsStore.load() }
        }
        watchSyncSounds(opened.sync)
        // Como Windows: la papelera se purga al abrir, con los días de los ajustes (30 por defecto).
        notes.purgeTrashed(_settings.value.trashDays)
        // Al abrir: avisa de los vencidos con la app muerta, limpia los de notas que ya no están y programa los demás.
        opened.reminders.reconcile()
        // Un receptor (la alarma, los botones de la notificación) puede cambiar recordatorios con la lista abierta: la campana se repinta.
        viewModelScope.launch { opened.reminders.changes.collect { launchIo { refreshLocked() } } }
        // Back where the list was left (see SettingsStore.saveView); a tag that no longer has notes is not restored.
        val (savedFilter, savedTag) = settingsStore.loadView()
        val filter = NoteState.entries.getOrNull(savedFilter) ?: NoteState.ACTIVE
        val tag = savedTag?.takeIf { wanted -> notes.list(filter).any { note -> note.tags.any { it.equals(wanted, ignoreCase = true) } } }
        _state.value = UiState.Ready(filter = filter, tag = tag)
        refresh()
        widgetChanged()
        started = true
        syncEvent(SyncEvent.AppOpened)
    }

    /** Volvió a primer plano (la actividad pasó por `onStart`). Antes de que la base esté abierta no hace nada: ya vendrá `AppOpened`. */
    fun onForeground() {
        if (started) syncEvent(SyncEvent.Foreground)
    }

    fun syncEvent(event: SyncEvent) {
        if (event == SyncEvent.ManualSync || event == SyncEvent.PullToRefresh) manualSyncPending = true
        _sync.value?.request(event)
    }

    // Como en Windows, «sync hecha» solo suena cuando el usuario la pidió: las de segundo plano y las que siguen a cada edición no.
    private var manualSyncPending = false

    private fun watchSyncSounds(sync: app.aldune.syncing.SyncController) {
        viewModelScope.launch {
            var wasRunning = false
            sync.status.collect { status ->
                if (wasRunning && !status.running) {
                    if (status.lastFailure != null) sounds.play(SoundEvent.SYNC_FAILED)
                    else if (manualSyncPending) sounds.play(SoundEvent.SYNC_DONE)
                    manualSyncPending = false
                }
                wasRunning = status.running
            }
        }
    }

    /**
     * Tras una pasada que cambió notas: si una nota abierta cambió de texto en la base y el usuario no ha escrito nada nuevo, el editor se
     * recarga. Si no, su siguiente tecla guardaría el texto viejo encima del que acaba de llegar y esa edición se perdería sin conflicto.
     * (Si el usuario había escrito a la vez, gana lo suyo: sube como una edición más reciente.)
     */
    private fun reconcileDrafts() {
        val notes = service ?: return
        for ((key, draft) in drafts.entries.toList()) {
            val id = draft.noteId ?: continue
            val note = notes.get(id)
            if (note == null) {
                drafts.remove(key)
                _deletedNotes.tryEmit(key)
                continue
            }
            val stored = note.text
            if (stored != draft.lastSaved && draft.latest == draft.lastSaved) {
                draft.lastSaved = stored
                draft.latest = stored
                _externalEdits.tryEmit(key)
            }
        }
    }

    /** ¿La nota de [key] es protegida? (Una nota nueva, "", no lo es.) */
    suspend fun isProtected(key: String): Boolean = withContext(Dispatchers.IO) {
        io.withLock { key.isNotEmpty() && service?.get(key)?.isProtected == true }
    }

    /** El texto que tiene ahora el borrador de [key] (para recargar el editor tras [externalEdits]). */
    fun draftText(key: String): String = drafts[key]?.latest ?: ""

    fun setFilter(filter: NoteState) = update { it.copy(filter = filter, tag = null) }.also { rememberView(filter, null) }

    fun setQuery(query: String) = update { it.copy(query = query) }

    fun setTag(tag: String?) = update { it.copy(tag = tag, myNotesOnly = false) }.also { (_state.value as? UiState.Ready)?.let { rememberView(it.filter, tag) } }

    fun showMyNotes() = update { it.copy(tag = null, myNotesOnly = true) }.also {
        (_state.value as? UiState.Ready)?.let { rememberView(it.filter, null) }
    }

    private fun rememberView(filter: NoteState, tag: String?) = settingsStore.saveView(filter.ordinal, tag)

    // ───────────── Borradores: lo que se está escribiendo en el editor ─────────────
    // Viven aquí y no en el panel del editor: el panel se destruye al volver a la lista o al rotar, y un guardado a medias no puede
    // cancelarse con él (duplicaría la nota nueva). Una nota nueva no existe hasta que se escribe su primer carácter.

    private class Draft(val key: String, var noteId: String?, var lastSaved: String, var latest: String) {
        var pending: Job? = null

        /** The note was created from this draft (a new note), as opposed to an existing one opened for editing: only those can be discarded when left empty. */
        var created = false
    }

    private val drafts = HashMap<String, Draft>()

    /** The outcome of one autosave of the note opened under [key] (its id, or "" for a new note), so the editor can show «Saved» or an error. */
    data class SaveResult(val key: String, val ok: Boolean)

    private val _saveResults = MutableSharedFlow<SaveResult>(extraBufferCapacity = 16)
    val saveResults: SharedFlow<SaveResult> = _saveResults

    /** Abre el borrador de [key] (el id de una nota, o "" para una nota nueva) y devuelve su texto actual. */
    suspend fun openDraft(key: String): String = withContext(Dispatchers.IO) {
        io.withLock {
            // Al rotar, el panel de una nota nueva se recrea con la misma clave vacía: se sigue con el borrador que ya hay (con su id, si ya se
            // creó la nota) en vez de abrir uno en blanco. Para empezar otra nota nueva de verdad está [startNewNote].
            if (key.isEmpty()) drafts[key]?.let { return@withLock it.latest }
            // Android may kill the process with a new note on screen. The note itself is saved: go on with it rather than showing a blank one.
            if (key.isEmpty()) restoredNewNote()?.let { note ->
                drafts[key] = Draft(key, note.id, note.text, note.text).apply { created = true }
                return@withLock note.text
            }
            val text = if (key.isEmpty()) "" else service?.get(key)?.text ?: ""
            drafts[key] = Draft(key, key.ifEmpty { null }, text, text)
            aliases.remove(key)
            text
        }
    }

    /** The note that the "new note" editor had already created before the process died, if it is still there and readable. */
    private fun restoredNewNote() = savedState.get<String>(NEW_NOTE_ID)?.let { service?.get(it) }?.takeIf { it.state == NoteState.ACTIVE && !it.isProtected }

    /** Se pidió una nota nueva (el «+»): se guarda lo que hubiera y se olvida el borrador anterior de nota nueva. */
    fun startNewNote() {
        flushDraft("")
        drafts.remove("")
        aliases.remove("")
        savedState.remove<String>(NEW_NOTE_ID)
        previewColor = null
        // Worked out now, while the editor is still sliding in, so its first frame already has the colour instead of popping in a beat later.
        viewModelScope.launch { previewNewNoteColor() }
    }

    /** The colour already worked out for the pending new note, or `null` if it is not ready yet (the editor then asks for it). */
    fun cachedPreviewColor(): String? = previewColor

    private val _scrollTo = MutableStateFlow<String?>(null)

    /** The note just created from the editor: the list brings it into view (a new note goes to the end, maybe off screen) and then calls [scrollHandled]. */
    val scrollTo: StateFlow<String?> = _scrollTo.asStateFlow()

    fun scrollHandled() { _scrollTo.value = null }

    // The colour the pending new note will get, shown on the empty editor before anything is typed. The note is only created with its
    // first character, and it is created with exactly this colour, so what the user sees is what is saved.
    @Volatile private var previewColor: String? = null

    suspend fun previewNewNoteColor(): String = withContext(Dispatchers.IO) {
        io.withLock {
            // After a rotation the pane is rebuilt with the same empty key: if the note was already created, its own colour is the answer.
            (drafts[""]?.noteId?.let { service?.get(it) } ?: restoredNewNote())?.color?.let { return@withLock it }
            previewColor ?: run {
                val colors = newNoteColors()
                val taken = service?.list(NoteState.ACTIVE)?.map { it.color }.orEmpty()
                NoteColorAssigner.assign(colors.theme, colors.tone, colors.rule, colors.fixedColor, taken).also { previewColor = it }
            }
        }
    }

    /** El texto cambió: se guarda tras una pausa en la escritura. */
    fun updateDraft(key: String, text: String) {
        val draft = drafts[key] ?: return
        draft.latest = text
        draft.pending?.cancel()
        draft.pending = viewModelScope.launch(Dispatchers.IO) {
            delay(AUTOSAVE_MS)
            persist(draft)
        }
    }

    /** Guarda ya (al salir de la nota o de la app). Sobrevive a que el panel del editor se destruya. */
    fun flushDraft(key: String) {
        val draft = drafts[key] ?: return
        draft.pending?.cancel()
        viewModelScope.launch(Dispatchers.IO) { persist(draft) }
    }

    fun flushAll() = drafts.keys.toList().forEach(::flushDraft)

    /**
     * Al salir de la nota: guarda ya lo escrito y deja una versión del texto final en el historial (además de las de cada 5 minutos de edición).
     * Rotar la pantalla también pasa por aquí; no importa, dos copias iguales seguidas no se guardan.
     */
    fun closeNote(key: String, leaving: Boolean = false) {
        val draft = drafts[key]
        draft?.pending?.cancel()
        val id = idOf(key)
        viewModelScope.launch(Dispatchers.IO) {
            draft?.let { persist(it) }
            // Only when really leaving (not on a rotation, which also disposes the editor): a new note left without a single character
            // does not stay behind as an empty row.
            if (leaving && draft != null && discardIfEmpty(key, draft)) return@launch
            service?.recordVersion(draft?.noteId ?: id)
        }
    }

    /** Applies [EmptyNoteDiscard] to the note a draft created. Returns `true` if the note is gone (deleted or trashed). */
    private suspend fun discardIfEmpty(key: String, draft: Draft): Boolean = io.withLock {
        val id = draft.noteId ?: return@withLock false
        val note = service?.get(id) ?: return@withLock false
        // «Synced» = some profile holds a base for it (the list shows the same fact as its sync signal). Android has no linked files.
        val wasSynced = _sync.value?.bases?.value?.containsKey(id) == true
        val action = EmptyNoteDiscard.decide(note, isFresh = draft.created, isLinked = false, wasSynced = wasSynced)
        if (action == EmptyNoteDiscard.Action.KEEP) return@withLock false
        // A deletion goes through the trash and then «delete forever», the very path of the trash view, so the tombstone is recorded alike.
        service?.trash(id)
        if (action == EmptyNoteDiscard.Action.DELETE) service?.deleteForever(id)
        // The draft pointed at a note that no longer exists: a later edit of the same key must start a new one.
        drafts.remove(key)
        aliases.remove(key)
        ready?.reminders?.reconcile()
        refreshLocked()
        syncEvent(SyncEvent.LocalChange)
        widgetChanged()
        true
    }

    /** A notice with an «Undo» that the list shows (the editor cannot: it is closing). It waits in the channel until the list is on screen. */
    class UndoNotice(val message: String, val noteId: String, val restoreTo: NoteState, val label: String? = null, val onAction: (() -> Unit)? = null)

    private val _notices = kotlinx.coroutines.channels.Channel<UndoNotice>(kotlinx.coroutines.channels.Channel.BUFFERED)
    val notices: Flow<UndoNotice> = _notices.receiveAsFlow()

    fun notify(notice: UndoNotice) { _notices.trySend(notice) }

    /** Mueve una etiqueta una posición en el orden propio (arriba = -1). El orden se guarda en este dispositivo y se refresca la lista. */
    fun moveTag(tag: String, delta: Int) {
        val tags = (_state.value as? UiState.Ready)?.allTags ?: return
        // The «no tag» group is part of the order the user moves things in.
        val custom = TagOrder.decode(_settings.value.tagOrder)
        val moved = TagOrder.move(TagOrder.groupOrder(TagOrder.apply(tags, custom), custom), tag, delta)
        updateSettings { it.copy(tagOrder = TagOrder.encode(moved)) }
        launchIo { refresh() }
    }

    /** Saves a whole tag order (dragging a group header in the grouped list). */
    fun setTagOrder(order: List<String>) {
        updateSettings { it.copy(tagOrder = TagOrder.encode(order)) }
        launchIo { refresh() }
    }

    /** Renames a tag in every note; its colour and its place in the order go with it. */
    fun renameTag(from: String, to: String) {
        val name = to.trim()
        if (name.isEmpty() || name == from) return
        updateSettings { st ->
            val colour = TagColors.decode(st.tagColors).entries.firstOrNull { it.key.equals(from, ignoreCase = true) }?.value
            val colours = TagColors.with(TagColors.with(TagColors.decode(st.tagColors), from, null), name, colour)
            val order = TagOrder.decode(st.tagOrder).map { if (it.equals(from, ignoreCase = true)) name else it }
            st.copy(tagColors = TagColors.encode(colours), tagOrder = TagOrder.encode(order))
        }
        if (_state.value.let { it is UiState.Ready && it.tag.equals(from, ignoreCase = true) }) setTag(name)
        change {
            it.renameTag(from, name)
            updateSettings { st -> st.copy(knownTags = TagOrder.encode(KnownTags.rename(TagOrder.decode(st.knownTags), from, name))) }
        }
    }

    /** Deletes a tag: it is taken off its notes, or (with [withNotes]) its notes go to the trash, where they can be restored. */
    fun deleteTag(tag: String, withNotes: Boolean) {
        updateSettings { st ->
            st.copy(
                tagColors = TagColors.encode(TagColors.with(TagColors.decode(st.tagColors), tag, null)),
                tagOrder = TagOrder.encode(TagOrder.decode(st.tagOrder).filterNot { it.equals(tag, ignoreCase = true) }),
            )
        }
        if (_state.value.let { it is UiState.Ready && it.tag.equals(tag, ignoreCase = true) }) setTag(null)
        change {
            if (withNotes) it.trashNotesWithTag(tag) else it.removeTag(tag)
            // Forgotten only now, once no note carries it: a refresh in between would have remembered it again.
            updateSettings { st -> st.copy(knownTags = TagOrder.encode(KnownTags.forget(TagOrder.decode(st.knownTags), tag))) }
        }
    }

    /** Sets or removes (null) the colour of a tag. Setting one paints the notes that carry it; removing it leaves them as they are. */
    fun setTagColor(tag: String, color: String?) {
        updateSettings { it.copy(tagColors = TagColors.encode(TagColors.with(TagColors.decode(it.tagColors), tag, color))) }
        if (color != null) change { it.applyTagColor(tag, color) }
    }

    /** Las versiones guardadas de la nota (historial local), la más reciente primero. */
    suspend fun versions(noteId: String): List<NoteVersion> = withContext(Dispatchers.IO) {
        io.withLock {
            val session = synchronized(sessions) { sessions[noteId] }
            // An unlocked protected note has its own history, read with the key of the open session.
            if (session != null) protection?.versions(noteId, session.unlocked) ?: emptyList() else service?.versions(noteId) ?: emptyList()
        }
    }

    /**
     * Vuelve al texto de una versión (antes se guarda el actual). Devuelve el texto restaurado para ponerlo en el editor abierto, o `null` si no se pudo.
     * El borrador de la nota se pone al día para que salir del editor no vuelva a escribir el texto viejo encima.
     */
    suspend fun restoreVersion(noteId: String, versionId: Long): String? = withContext(Dispatchers.IO) {
        synchronized(sessions) { sessions[noteId] }?.let { return@withContext restoreProtectedVersion(noteId, it, versionId) }
        val open = drafts.values.filter { it.noteId == noteId || drafts[noteId] === it }
        open.forEach { it.pending?.cancel(); persist(it) }
        io.withLock {
            val restored = (service?.restoreVersion(noteId, versionId) as? NoteResult.Ok)?.value?.text
            if (restored != null) {
                open.forEach { it.latest = restored; it.lastSaved = restored }
                refreshLocked()
                syncEvent(SyncEvent.LocalChange)
                widgetChanged()
            }
            restored
        }
    }

    private suspend fun restoreProtectedVersion(id: String, session: ProtectedSession, versionId: Long): String? {
        session.pending?.cancel()
        persistProtected(id, session)
        return io.withLock {
            val restored = (protection?.restoreVersion(id, session.unlocked, versionId) as? ProtectionResult.Ok)?.value
            if (restored != null) {
                session.latest = restored
                session.lastSaved = restored
                refreshLocked()
                syncEvent(SyncEvent.LocalChange)
                widgetChanged()
            }
            restored
        }
    }

    private suspend fun persist(draft: Draft) = withContext(NonCancellable) {
        io.withLock {
            val text = draft.latest
            if (text == draft.lastSaved) return@withLock
            val id = draft.noteId
            if (id == null) {
                // A note typed while a tag is open belongs to that tag (Windows does the same); in the archive or trash it does not.
                val viewTag = (_state.value as? UiState.Ready)?.takeIf { it.filter == NoteState.ACTIVE }?.tag
                if (text.isNotEmpty()) {
                    val created = (service?.create(text, color = previewColor, settings = newNoteColors(), viewTag = viewTag, tags = listOfNotNull(viewTag)) as? NoteResult.Ok)
                    created?.let { draft.noteId = it.value.id; draft.created = true; if (draft.key.isEmpty()) savedState[NEW_NOTE_ID] = it.value.id; draft.lastSaved = text; previewColor = null; _scrollTo.value = it.value.id; sounds.play(SoundEvent.NOTE_CREATED) }
                    _saveResults.tryEmit(SaveResult(draft.key, created != null))
                }
            } else if (service?.edit(id, text) is NoteResult.Ok) {
                draft.lastSaved = text
                _saveResults.tryEmit(SaveResult(draft.key, true))
            } else {
                // The text stays in memory (draft.latest) and the next pause tries again; the editor must say it is not on disk yet.
                _saveResults.tryEmit(SaveResult(draft.key, false))
            }
            refreshLocked()
            syncEvent(SyncEvent.LocalChange)
            widgetChanged()
        }
    }

    // ───────────── Notas protegidas (F7) ─────────────
    // El texto de una protegida abierta vive **solo en memoria**: en la sesión de aquí (con la clave ya derivada) y en el campo del editor. Nunca
    // pasa por los borradores (`drafts`), ni por el estado guardado de la actividad, ni por la base en claro. Se cierra al salir de la nota
    // y al pasar la app a segundo plano. Derivar la clave tarda (PBKDF2): no se hace con el cerrojo `io` cogido, o la lista y el
    // autoguardado de las demás notas esperarían.

    /** Qué pasó al abrir una protegida. */
    sealed interface UnlockOutcome {
        /** [text] ya va con `\n` (los saltos de Windows se normalizan; `save` los devuelve). */
        data class Opened(val text: String) : UnlockOutcome

        data object WrongPassword : UnlockOutcome

        /** El contenido cifrado está dañado. */
        data object Unreadable : UnlockOutcome

        /** Lo protegió una versión más nueva de Aldune. */
        data object Unsupported : UnlockOutcome

        /** La nota ya no existe o ya no es protegida. */
        data object Gone : UnlockOutcome
    }

    private class ProtectedSession(val unlocked: UnlockedProtectedNote, var lastSaved: String) {
        @Volatile var latest: String = lastSaved
        var pending: Job? = null
    }

    private val sessions = HashMap<String, ProtectedSession>()
    private val _unlockedIds = MutableStateFlow<Set<String>>(emptySet())

    /** Las notas protegidas abiertas ahora. El editor se bloquea (y borra su texto) en cuanto la suya sale de aquí; la actividad lo usa para ocultar Recientes. */
    val unlockedIds: StateFlow<Set<String>> = _unlockedIds.asStateFlow()

    private val _protectionLost = MutableSharedFlow<String>(extraBufferCapacity = 16)

    /** Una protegida abierta se cerró porque no se pudo guardar (cambió en otro equipo): el editor lo explica. */
    val protectionLost: SharedFlow<String> = _protectionLost

    /** El texto de la sesión de [id] (para recargar el editor tras rotar), o `null` si no está abierta. */
    /**
     * El id real de la nota que edita el editor con la clave [key]: una nota creada en esta sesión del editor tiene clave "" hasta que se
     * reabre, pero ya tiene id (el de su borrador). Sin esto, proteger una nota recién escrita buscaba la nota "" y fallaba siempre.
     */
    private fun idOf(key: String): String = drafts[key]?.noteId ?: aliases[key] ?: key

    /** Clave del editor → id, para una nota nueva que se protegió sin salir del editor (su borrador ya se olvidó). Se vacía al empezar otra nueva. */
    private val aliases = HashMap<String, String>()

    fun protectedText(key: String): String? = synchronized(sessions) { sessions[idOf(key)]?.latest }

    suspend fun unlockProtected(key: String, password: String): UnlockOutcome = withContext(Dispatchers.Default) {
        val id = idOf(key)
        val service = protection ?: return@withContext UnlockOutcome.Gone
        when (val result = service.unlock(id, password)) {
            is ProtectionResult.Ok -> {
                val text = LineEnding.normalize(result.value.text)
                synchronized(sessions) {
                    sessions.put(id, ProtectedSession(result.value, text))?.let { it.pending?.cancel(); it.unlocked.close() }
                    _unlockedIds.value = sessions.keys.toSet()
                }
                UnlockOutcome.Opened(text)
            }
            is ProtectionResult.Err -> when (result.error) {
                ProtectionError.WrongPassword -> UnlockOutcome.WrongPassword
                is ProtectionError.UnreadableContent -> UnlockOutcome.Unreadable
                is ProtectionError.UnsupportedVersion -> UnlockOutcome.Unsupported
                else -> UnlockOutcome.Gone
            }
        }
    }

    /** El texto del editor de una protegida abierta cambió: se guarda tras una pausa, reutilizando la clave de la sesión. */
    fun updateProtectedText(key: String, text: String) {
        val id = idOf(key)
        val session = synchronized(sessions) { sessions[id] } ?: return
        session.latest = text
        session.pending?.cancel()
        session.pending = viewModelScope.launch(Dispatchers.IO) {
            delay(AUTOSAVE_MS)
            persistProtected(id, session)
        }
    }

    private suspend fun persistProtected(id: String, session: ProtectedSession) = withContext(NonCancellable) {
        io.withLock {
            val text = session.latest
            if (text == session.lastSaved) return@withLock
            val service = protection ?: return@withLock
            val result = try {
                service.save(id, session.unlocked, text)
            } catch (e: IllegalStateException) {
                return@withLock // la sesión se cerró mientras tanto: no hay nada que guardar
            }
            when (result) {
                is ProtectionResult.Ok -> {
                    session.lastSaved = text
                    _saveResults.tryEmit(SaveResult(id, true))
                    refreshLocked()
                    syncEvent(SyncEvent.LocalChange)
                    widgetChanged()
                }
                // La nota ya no es la que se abrió (otra contraseña llegó por sync, o desapareció): no se pisa; se cierra y se avisa.
                is ProtectionResult.Err -> {
                    closeSession(id, session)
                    _protectionLost.tryEmit(id)
                }
            }
        }
    }

    // Solo cierra la sesión que se pidió: si el usuario reabrió la nota mientras se guardaba la anterior, la nueva no se toca.
    private fun closeSession(id: String, expected: ProtectedSession) = synchronized(sessions) {
        if (sessions[id] === expected) {
            sessions.remove(id)
            expected.pending?.cancel()
            expected.unlocked.close()
            _unlockedIds.value = sessions.keys.toSet()
        }
    }

    /** Guarda lo pendiente y cierra la sesión de [id] (salir de la nota). */
    fun lockProtected(key: String) {
        val id = idOf(key)
        val session = synchronized(sessions) { sessions[id] } ?: return
        session.pending?.cancel()
        viewModelScope.launch(Dispatchers.IO) {
            persistProtected(id, session)
            // Like an unprotected note, leaving keeps the final text. The session may already be closed by a failed save.
            io.withLock { runCatching { protection?.recordVersion(id, session.unlocked) } }
            closeSession(id, session)
        }
    }

    /** La app pasó a segundo plano: todas las protegidas se vuelven a bloquear. */
    fun lockAllProtected() = synchronized(sessions) { sessions.keys.toList() }.forEach(::lockProtected)

    /** Quita de la memoria la sesión de [id] sin guardar nada (tras quitar la protección: el texto ya está en la nota). */
    fun dropProtected(key: String) {
        val id = idOf(key)
        val session = synchronized(sessions) { sessions[id] } ?: return
        closeSession(id, session)
    }

    /**
     * Protege la nota con la contraseña. Antes se guarda lo escrito (el texto que se cifra es el último guardado) y se olvida su borrador:
     * a partir de aquí el texto no pasa por los borradores.
     */
    suspend fun protectNote(key: String, password: String, confirmation: String, visibleName: String? = null): ProtectionResult<Note> = withContext(Dispatchers.Default) {
        val id = idOf(key)
        val service = protection ?: return@withContext ProtectionResult.Err(ProtectionError.NotFound(id))
        drafts[key]?.let { it.pending?.cancel(); persist(it) }
        val result = service.protect(id, password, confirmation, visibleName)
        if (result is ProtectionResult.Ok) {
            // El historial guarda texto en claro: una nota protegida no puede dejar copias fuera de ella.
            this@NotesViewModel.service?.forgetVersions(id)
            drafts.remove(key)
            if (key != id) aliases[key] = id
            io.withLock {
                refreshLocked()
                syncEvent(SyncEvent.LocalChange)
                widgetChanged()
            }
        }
        result
    }

    /**
     * Quita la protección. La sesión abierta (si la hay) se guarda antes y **no se cierra aquí**: si la contraseña es la equivocada el editor sigue
     * abierto. Tras un éxito, quien llama recarga el texto con [openDraft] y suelta la sesión con [dropProtected].
     */
    suspend fun removeProtection(key: String, password: String): ProtectionResult<Note> = withContext(Dispatchers.Default) {
        val id = idOf(key)
        val service = protection ?: return@withContext ProtectionResult.Err(ProtectionError.NotFound(id))
        synchronized(sessions) { sessions[id] }?.let { it.pending?.cancel(); persistProtected(id, it) }
        val result = service.removeProtection(id, password)
        if (result is ProtectionResult.Ok) {
            io.withLock {
                refreshLocked()
                syncEvent(SyncEvent.LocalChange)
                widgetChanged()
            }
        }
        result
    }

    // ───────────── Conflictos (F7) ─────────────

    /** Lo que se enseña de la otra versión de un conflicto. */
    sealed interface OtherVersion {
        /** La otra versión es un borrado hecho en otro equipo. */
        data object Deleted : OtherVersion

        /** La otra versión está protegida (con su propia contraseña, que puede ser otra): se ve al desbloquearla. */
        data object Protected : OtherVersion

        data class Text(val lines: List<DiffLine>) : OtherVersion
    }

    class ConflictView(val noteId: String, val kind: ConflictKind, val other: OtherVersion)

    /** Las líneas de la otra versión; marcadas las que cambian si se conoce el texto de aquí (una protegida bloqueada no lo da). */
    private fun diffLines(here: String?, other: String): List<DiffLine> =
        if (here != null) ConflictDiff.lineDiff(here, other) else other.split('\n').mapIndexed { i, line -> DiffLine(i + 1, line, false) }

    /** El conflicto de la nota [noteId] tal como lo enseña el editor, o `null` si no hay. */
    suspend fun conflictFor(noteId: String): ConflictView? = withContext(Dispatchers.IO) {
        io.withLock {
            val current = ready ?: return@withLock null
            val conflict = current.conflictStore.get(noteId) ?: return@withLock null
            val losing = conflict.losing
            val note = losing.note
            val other = when {
                losing.tombstone -> OtherVersion.Deleted
                note == null -> return@withLock null
                note.isProtected -> OtherVersion.Protected
                else -> OtherVersion.Text(diffLines(service?.get(noteId)?.takeUnless { it.isProtected }?.text, LineEnding.normalize(note.text)))
            }
            ConflictView(noteId, current.conflicts.kind(conflict), other)
        }
    }

    /** Abre la otra versión de un conflicto si está protegida. `null` si la contraseña no es la suya. Deriva la clave: fuera del cerrojo. */
    suspend fun unlockOtherVersion(noteId: String, password: String): List<DiffLine>? = withContext(Dispatchers.Default) {
        val (conflict, here) = io.withLock {
            Pair(ready?.conflictStore?.get(noteId), service?.get(noteId)?.takeUnless { it.isProtected }?.text)
        }
        val content = conflict?.losing?.note?.protectedContent ?: return@withContext null
        val plain = ProtectedNotes.tryUnprotect(content, password) ?: return@withContext null
        diffLines(here, LineEnding.normalize(plain))
    }

    /**
     * Resuelve el conflicto de [noteId]: [useOther] aplica la otra versión (como `RestoreConflict` de Windows); si no, se descarta el conflicto y
     * se queda lo de aquí. `false` si ya no existía o no se pudo aplicar (no se escribe nada).
     */
    suspend fun resolveConflict(noteId: String, useOther: Boolean): Boolean = withContext(Dispatchers.IO + NonCancellable) {
        io.withLock {
            val current = ready ?: return@withLock false
            // La nota, la lápida, el conflicto y el recordatorio cambian juntos o no cambian.
            val result = if (useOther) {
                current.database.runInTransaction<NoteResult<Unit>> { current.conflicts.useOther(noteId) }
            } else {
                current.conflicts.keepCurrent(noteId)
            }
            current.reminders.reconcile()
            refreshLocked()
            current.sync.refreshConflicts()
            syncEvent(SyncEvent.LocalChange)
            widgetChanged()
            result is NoteResult.Ok
        }
    }

    /** Color y etiquetas de una nota, para su menú. */
    class NoteOptions(
        val noteId: String, val color: String, val tags: List<String>, val isProtected: Boolean, val protectedTitle: String? = null,
        val pinnedToTop: Boolean = false, val completedTasks: Int = 0, val completedTasksDelay: Int = 0,
        val state: NoteState = NoteState.ACTIVE,
    )

    /**
     * Las opciones de la nota que se edita en [key], o `null` si todavía no existe (una nota nueva sin texto). Antes se guarda lo escrito,
     * para que una nota recién empezada ya tenga id al abrir el menú.
     */
    suspend fun noteOptions(key: String): NoteOptions? = withContext(Dispatchers.IO) {
        drafts[key]?.let { draft ->
            draft.pending?.cancel()
            persist(draft)
        }
        io.withLock {
            val id = idOf(key).ifEmpty { return@withLock null }
            service?.get(id)?.let { NoteOptions(id, it.color, it.tags, it.isProtected, it.protectedTitle, it.pinnedToTop, it.completedTasks, it.completedTasksDelay, it.state) }
        }
    }

    /**
     * Pone (o quita, si queda vacío) el nombre visible de una nota protegida: se ve en la lista y el widget aunque la nota esté cerrada.
     * No pide contraseña (es público por diseño) y cuenta como edición, así que viaja por la sync.
     */
    fun setVisibleName(id: String, title: String?) = launchIo {
        protection?.setProtectedTitle(id, title)
        refresh()
        syncEvent(SyncEvent.LocalChange)
        widgetChanged()
    }

    fun moveNote(id: String, before: String?, after: String?) = change { it.move(id, before, after) }

    /** Cambia el ajuste de tareas hechas de la nota (0 por defecto, 1 mantener, 2 al final, 3 borrar tras [delayMinutes]). Cuenta como edición y viaja por la sync. */
    fun setCompletedTasks(id: String, policy: Int, delayMinutes: Int = 0) = change { it.setCompletedTasks(id, policy, delayMinutes) }

    /** Saves the text as it is now as a version in the history (the draft first, so the version is what is on screen). Before an automatic deletion of done tasks.
     *  A protected note saves nothing; two equal copies in a row are not stored. */
    suspend fun saveVersionNow(key: String) = withContext(Dispatchers.IO) {
        drafts[key]?.let { draft ->
            draft.pending?.cancel()
            persist(draft)
        }
        io.withLock { idOf(key).takeIf { it.isNotEmpty() }?.let { service?.recordVersion(it) } }
    }

    /** El ajuste de tareas hechas de la nota que se edita en [key], sin tocar el borrador (a diferencia de [noteOptions]). */
    suspend fun completedTasksRule(key: String): Pair<Int, Int> = withContext(Dispatchers.IO) {
        io.withLock { idOf(key).takeIf { it.isNotEmpty() }?.let { service?.get(it) }?.let { it.completedTasks to it.completedTasksDelay } ?: (0 to 0) }
    }

    /** Fija la nota arriba de las listas (o la suelta). Cuenta como edición y viaja por la sync. */
    fun setPinned(id: String, pinned: Boolean) = change { it.setPinned(id, pinned) }

    /**
     * Escribe en [out] el zip con todas las notas activas y archivadas (ver `NotesExport`). Las protegidas no salen: su texto no está aquí en
     * claro. `null` si la base aún no está lista.
     */
    suspend fun exportAll(out: java.io.OutputStream, placeholder: String, omittedNote: (Int) -> String): app.aldune.domain.NotesExport.Result? =
        withContext(Dispatchers.IO) {
            val notes = io.withLock { service?.let { it.list(NoteState.ACTIVE) + it.list(NoteState.ARCHIVED) } } ?: return@withContext null
            app.aldune.domain.NotesExport.write(out, notes, placeholder, omittedNote)
        }

    /** How the last «export everything» ended: [result] is `null` when it failed. */
    class ExportOutcome(val result: app.aldune.domain.NotesExport.Result?)

    private val _exportOutcome = MutableStateFlow<ExportOutcome?>(null)
    val exportOutcome: StateFlow<ExportOutcome?> = _exportOutcome.asStateFlow()

    /**
     * Runs [exportAll] into [uri] from the ViewModel scope, not the screen's: leaving Settings or rotating must not cancel the write halfway
     * and leave a truncated ZIP. The outcome is exposed as state for the screen to announce.
     */
    fun exportAllTo(uri: android.net.Uri, placeholder: String, omittedNote: (Int) -> String) {
        viewModelScope.launch {
            _exportOutcome.value = null
            val result = try {
                getApplication<Application>().contentResolver.openOutputStream(uri)?.use { out -> exportAll(out, placeholder, omittedNote) }
            } catch (e: kotlin.coroutines.cancellation.CancellationException) {
                throw e
            } catch (_: Exception) {
                null
            }
            _exportOutcome.value = ExportOutcome(result)
        }
    }

    // ───────────── Full backup and restore (one .zip, see BackupArchive) ─────────────

    /** How the last «Back up now» ended: [notes] is `null` when it failed. */
    class BackupOutcome(val notes: Int?, val protectedNotes: Int)

    private val _backupOutcome = MutableStateFlow<BackupOutcome?>(null)
    val backupOutcome: StateFlow<BackupOutcome?> = _backupOutcome.asStateFlow()

    private fun appVersionName(): String = try {
        getApplication<Application>().let { it.packageManager.getPackageInfo(it.packageName, 0).versionName }.orEmpty()
    } catch (_: Exception) {
        ""
    }

    /** Everything a backup holds, read under the io lock so no edit lands halfway. `null` while the database is not ready. */
    private fun backupContentLocked(): BackupContent? {
        val svc = service ?: return null
        return BackupContent(svc.listByState().values.flatten(), ready?.reminders?.all().orEmpty(), settingsStore.backupValues())
    }

    /**
     * Writes the backup into [uri] from the ViewModel scope, not the screen's: leaving Settings or rotating must not cancel the write and
     * leave a truncated zip. A failed write removes the half-written document when the provider allows it.
     */
    fun backupTo(uri: android.net.Uri) {
        viewModelScope.launch(Dispatchers.IO) {
            _backupOutcome.value = null
            val resolver = getApplication<Application>().contentResolver
            val outcome = try {
                val content = io.withLock { backupContentLocked() }
                val out = resolver.openOutputStream(uri, "wt")
                if (content == null || out == null) null else {
                    out.buffered().use { BackupArchive.write(it, content, appVersionName(), Instant.now()) }
                    BackupOutcome(content.notes.size, content.notes.count { it.isProtected })
                }
            } catch (e: kotlin.coroutines.cancellation.CancellationException) {
                throw e
            } catch (_: Exception) {
                runCatching { android.provider.DocumentsContract.deleteDocument(resolver, uri) }
                null
            }
            _backupOutcome.value = outcome ?: BackupOutcome(null, 0)
        }
    }

    enum class RestorePhase { READING, PREVIEW, CONFIRM_REPLACE, RESTORING, DONE, FAILED }

    /**
     * Everything the restore dialog shows. It lives here (like [ImportUi]) so a rotation loses nothing and a restore that started keeps
     * running. Nothing is written until the user presses «Restore» (and, for «Replace everything», confirms).
     */
    data class RestoreUi(
        val phase: RestorePhase = RestorePhase.READING,
        val failure: BackupFailure? = null,
        val manifest: BackupManifest? = null,
        val content: BackupContent? = null,
        val skippedNotes: Int = 0,
        val preview: RestorePreview? = null,
        val mode: RestoreMode = RestoreMode.ADD_MISSING,
        val result: RestoreResult? = null,
        val safetyBackup: String? = null,
        val safetyFailed: Boolean = false,
    )

    private val _restore = MutableStateFlow<RestoreUi?>(null)

    /** `null` while the dialog is closed. */
    val restoreUi: StateFlow<RestoreUi?> = _restore.asStateFlow()
    private var restoreJob: Job? = null

    fun closeRestore() {
        if (_restore.value?.phase == RestorePhase.RESTORING) return // it cannot be cancelled halfway: the user would not know what was done
        restoreJob?.cancel()
        _restore.value = null
    }

    /** Reads and validates the picked file (nothing is written) and builds the preview. */
    fun restorePick(uri: android.net.Uri) {
        _restore.value = RestoreUi(RestorePhase.READING)
        restoreJob?.cancel()
        restoreJob = viewModelScope.launch(Dispatchers.IO) {
            val read = try {
                getApplication<Application>().contentResolver.openInputStream(uri)?.use { BackupArchive.read(it.buffered()) }
            } catch (e: kotlin.coroutines.cancellation.CancellationException) {
                throw e
            } catch (_: OutOfMemoryError) {
                // A hostile or huge file that got past the size caps: report it as too large instead of crashing the app.
                BackupReadResult.Failed(BackupFailure.TOO_LARGE)
            } catch (_: Exception) {
                null
            }
            when (read) {
                null -> _restore.value = RestoreUi(RestorePhase.FAILED) // could not even open it
                is BackupReadResult.Failed -> _restore.value = RestoreUi(RestorePhase.FAILED, failure = read.reason)
                is BackupReadResult.Ok -> {
                    val existing = io.withLock { service?.let(::existingNotes) }.orEmpty()
                    _restore.value = RestoreUi(
                        RestorePhase.PREVIEW, manifest = read.manifest, content = read.content, skippedNotes = read.skippedNotes,
                        preview = RestorePreview.of(read.content, existing),
                    )
                }
            }
        }
    }

    fun restoreMode(mode: RestoreMode) = _restore.update { if (it?.phase == RestorePhase.PREVIEW) it.copy(mode = mode) else it }

    /** «Restore»: adding goes straight through; replacing first asks for confirmation. */
    fun restoreRun() {
        val ui = _restore.value ?: return
        if (ui.phase != RestorePhase.PREVIEW) return
        if (ui.mode == RestoreMode.REPLACE_ALL) _restore.value = ui.copy(phase = RestorePhase.CONFIRM_REPLACE) else restoreApply()
    }

    fun restoreConfirmReplace() {
        if (_restore.value?.phase == RestorePhase.CONFIRM_REPLACE) restoreApply()
    }

    fun restoreBackToPreview() = _restore.update { if (it?.phase == RestorePhase.CONFIRM_REPLACE) it.copy(phase = RestorePhase.PREVIEW) else it }

    /** The files/backups folder where the safety backup of «Replace everything» goes. */
    private fun safetyDirectory() = java.io.File(getApplication<Application>().filesDir, SafetyBackups.DIRECTORY)

    /** Saves the current state next to the app's files, then keeps only the newest few. Returns the file name, or `null` if it failed. */
    private fun writeSafetyBackupLocked(): String? = try {
        val content = backupContentLocked()
        if (content == null) null else {
            val dir = safetyDirectory().apply { mkdirs() }
            val name = SafetyBackups.fileName(Instant.now())
            val tmp = java.io.File(dir, "$name.tmp")
            tmp.outputStream().buffered().use { BackupArchive.write(it, content, appVersionName(), Instant.now()) }
            if (!tmp.renameTo(java.io.File(dir, name))) {
                tmp.delete()
                null
            } else {
                SafetyBackups.surplus(dir.list().orEmpty().toList()).forEach { java.io.File(dir, it).delete() }
                name
            }
        }
    } catch (_: Exception) {
        null
    }

    private fun restoreApply() {
        val ui = _restore.value ?: return
        val content = ui.content ?: return
        val mode = ui.mode
        _restore.value = ui.copy(phase = RestorePhase.RESTORING)
        // Non-cancellable: leaving the screen must not stop a restore between «delete the rest» and «put the notes back».
        restoreJob = viewModelScope.launch(Dispatchers.IO + NonCancellable) {
            var safety: String? = null
            var safetyFailed = false
            var result: RestoreResult? = null
            // A store failure (disk full, say) must end in the failed state, not crash the app with the dialog stuck on «restoring».
            try {
                io.withLock {
                    val svc = service ?: return@withLock
                    if (mode == RestoreMode.REPLACE_ALL) {
                        // Without a safety copy a replace is not allowed to start: it is the only way back from a wrong file.
                        safety = writeSafetyBackupLocked()
                        if (safety == null) {
                            safetyFailed = true
                            return@withLock
                        }
                    }
                    val (done, written) = svc.restoreBackup(content.notes, mode, syncConnected = ready?.sync?.profiles?.value?.isNotEmpty() == true) { id -> ready?.database?.notes()?.deleteTombstone(id) }
                    result = done
                    ready?.reminders?.let { reminders ->
                        if (mode == RestoreMode.REPLACE_ALL) reminders.all().forEach { reminders.clear(it.noteId) }
                        val ids = if (mode == RestoreMode.REPLACE_ALL) content.notes.mapTo(HashSet()) { it.id } else written
                        BackupReminders.future(content.reminders, ids, Instant.now()).forEach { reminders.set(it.noteId, it.dueAt) }
                        reminders.reconcile()
                    }
                    // The look settings come only with a full replace: «add missing» promises not to change anything the user has.
                    if (mode == RestoreMode.REPLACE_ALL && content.settings.isNotEmpty()) applyRestoredSettings(content.settings)
                    refresh()
                }
            } catch (e: Exception) {
                result = null
            }
            val finished = result
            if (finished != null) {
                syncEvent(SyncEvent.LocalChange)
                widgetChanged()
            }
            _restore.update {
                it?.copy(
                    phase = if (finished == null) RestorePhase.FAILED else RestorePhase.DONE,
                    result = finished, safetyBackup = safety, safetyFailed = safetyFailed,
                )
            }
        }
    }

    private fun applyRestoredSettings(values: Map<String, Any>) {
        val previous = _settings.value
        settingsStore.restoreBackupValues(values)
        val next = settingsStore.load()
        _settings.value = next
        // The same side effects as updateSettings, for the settings that have any.
        if (next.tagColors != previous.tagColors) service?.tagColors = TagColors.decode(next.tagColors)
        if (next.syncInBackground != previous.syncInBackground) _sync.value?.refreshSchedule()
        if (next.sounds.enabled && !previous.sounds.enabled) sounds.preload()
    }

    // ───────────── Importar notas de otras apps ─────────────

    enum class ImportPhase { CHOOSE, READING, PREVIEW, IMPORTING, DONE }

    /**
     * Everything the import dialog shows. It lives here, not in the composable, so rotating the phone or leaving Settings in the middle of a
     * preview loses nothing, and an import that already started keeps running (the same reason as [exportAllTo]).
     */
    data class ImportUi(
        val kind: ImportSourceKind = ImportSourceKind.KEEP,
        val phase: ImportPhase = ImportPhase.CHOOSE,
        val files: Int = 0,
        val preview: ImportPreview? = null,
        val plan: ImportPlan? = null,
        val done: Int = 0,
        val result: ImportResult? = null,
    )

    private val _import = MutableStateFlow<ImportUi?>(null)

    /** `null` while the dialog is closed. */
    val importUi: StateFlow<ImportUi?> = _import.asStateFlow()
    private var importJob: Job? = null

    fun openImport() { _import.value = ImportUi() }

    fun closeImport() {
        importJob?.cancel()
        _import.value = null
    }

    fun importKind(kind: ImportSourceKind) {
        val current = _import.value ?: return
        if (current.phase == ImportPhase.IMPORTING || current.phase == ImportPhase.READING) return
        _import.value = ImportUi(kind = kind)
    }

    /** Reads the picked files (nothing is written) and builds the preview: how many notes would be added and how many are already there. */
    fun importPick(uris: List<android.net.Uri>) {
        val kind = _import.value?.kind ?: return
        if (uris.isEmpty()) return
        _import.update { it?.copy(phase = ImportPhase.READING, files = uris.size, preview = null, plan = null) }
        importJob?.cancel()
        importJob = viewModelScope.launch(Dispatchers.IO) {
            val resolver = getApplication<Application>().contentResolver
            // Reading is blocking: the streams check the job, so Cancel stops it instead of only hiding the dialog.
            val inputs = uris.map { uri -> toImportInput(resolver, uri) { ensureActive() } }
            val preview = try {
                ImportSources.of(kind).read(inputs)
            } catch (e: kotlin.coroutines.cancellation.CancellationException) {
                throw e
            } catch (_: Exception) {
                ImportPreview.failed(ImportFailure.UNREADABLE)
            }
            val plan = io.withLock { service?.let { NoteImporter.plan(preview, existingNotes(it)) } } ?: NoteImporter.plan(preview, emptyList())
            _import.update { it?.copy(phase = ImportPhase.PREVIEW, preview = preview, plan = plan) }
        }
    }

    private fun existingNotes(service: NoteService) =
        service.list(NoteState.ACTIVE) + service.list(NoteState.ARCHIVED) + service.list(NoteState.TRASHED)

    private fun toImportInput(resolver: android.content.ContentResolver, uri: android.net.Uri, check: () -> Unit): ImportInput {
        var name = uri.lastPathSegment ?: "file"
        var size = -1L
        var modified: Long? = null
        try {
            resolver.query(uri, null, null, null, null)?.use { c ->
                if (c.moveToFirst()) {
                    c.getColumnIndex(android.provider.OpenableColumns.DISPLAY_NAME).takeIf { it >= 0 }?.let { c.getString(it)?.let { n -> name = n } }
                    c.getColumnIndex(android.provider.OpenableColumns.SIZE).takeIf { it >= 0 && !c.isNull(it) }?.let { size = c.getLong(it) }
                    c.getColumnIndex(android.provider.DocumentsContract.Document.COLUMN_LAST_MODIFIED).takeIf { it >= 0 && !c.isNull(it) }?.let { modified = c.getLong(it) }
                }
            }
        } catch (_: Exception) {
            // A provider that cannot be queried still gives the stream; the name falls back to the last path segment.
        }
        return ImportInput(name, size, modified) {
            check()
            val stream = resolver.openInputStream(uri) ?: throw java.io.IOException("No stream for $uri")
            object : java.io.FilterInputStream(stream) {
                override fun read(): Int { check(); return super.read() }
                override fun read(b: ByteArray, off: Int, len: Int): Int { check(); return super.read(b, off, len) }
            }
        }
    }

    /**
     * Writes the planned notes, one `importNote` (one store write) each, off the main thread and under the same lock as every other change. The
     * plan is recomputed inside the lock so a note added since the preview is not duplicated.
     */
    fun importRun() {
        val current = _import.value ?: return
        val preview = current.preview ?: return
        if (current.phase != ImportPhase.PREVIEW) return
        _import.update { it?.copy(phase = ImportPhase.IMPORTING, done = 0) }
        importJob = viewModelScope.launch(Dispatchers.IO + NonCancellable) {
            val settings = newNoteColors()
            val policy = ImportColorPolicy(settings.theme, settings.tone, settings.rule, settings.fixedColor)
            val result = io.withLock {
                val svc = service ?: return@withLock ImportResult(0, 0)
                val plan = NoteImporter.plan(preview, existingNotes(svc))
                val result = NoteImporter.run(plan, svc, policy, Instant.now()) { n -> _import.update { it?.copy(done = n) } }
                ready?.reminders?.reconcile()
                refresh()
                result
            }
            syncEvent(SyncEvent.LocalChange)
            widgetChanged()
            _import.update { it?.copy(phase = ImportPhase.DONE, result = result) }
        }
    }

    fun setNoteColor(noteId: String, color: String) = change { it.setColor(noteId, color) }

    /**
     * Vuelve a colorear todas las notas activas con el tema, el tono y la regla actuales, en el orden del mazo y como si se crearan una tras
     * otra (`ApplyThemeToActiveNotes` de Windows): así «rotar sin repetir el vecino» no deja dos vecinas iguales. Archivadas y papelera no se
     * tocan. Cada cambio es un `setColor` normal y se sincroniza.
     */
    fun applyColorRuleToActive() = change { service ->
        val colors = newNoteColors()
        val assigned = ArrayList<String>()
        for (note in service.list(NoteState.ACTIVE)) {
            val color = NoteColorAssigner.assign(colors.theme, colors.tone, colors.rule, colors.fixedColor, assigned)
            assigned += color
            if (!color.equals(note.color, ignoreCase = true)) service.setColor(note.id, color)
        }
    }

    private val _update = MutableStateFlow<AndroidReleaseUpdate.Update?>(null)

    /** La versión nueva de Android de la que avisar (`null` si no hay o ya se descartó). */
    val update: StateFlow<AndroidReleaseUpdate.Update?> = _update.asStateFlow()

    /**
     * Mira en GitHub si hay una versión nueva, como mucho una vez cada 24 h y solo si el ajuste lo permite. Un fallo de red no es un error:
     * simplemente no se avisa. Solo se lee la lista pública de releases; descargar e instalar es `startUpdate`, y solo cuando la persona pulsa «Actualizar».
     */
    fun checkForUpdates(currentVersion: String, now: Long = System.currentTimeMillis()) {
        val s = _settings.value
        if (!s.checkUpdates || currentVersion.isBlank()) { _update.value = null; return }
        viewModelScope.launch(Dispatchers.IO) {
            // The request (up to ~16 s on a bad network) is made outside the `io` lock: inside it, opening a note or saving waited for it.
            val json = if (now - s.lastUpdateCheck >= UPDATE_CHECK_INTERVAL_MS) runCatching { fetchReleases() }.getOrNull() else null
            io.withLock {
            if (json != null) {
                val found = AndroidReleaseUpdate.latest(json, currentVersion)
                updateSettings { it.copy(lastUpdateCheck = now, knownUpdate = found?.tag) }
            }
            val shown = AndroidReleaseUpdate.fromTag(_settings.value.knownUpdate, currentVersion)
            _update.value = shown?.takeIf { it.version != _settings.value.dismissedUpdate }
            }
        }
    }

    /** Qué dice una comprobación manual de actualizaciones. */
    sealed interface UpdateCheckResult {
        data object UpToDate : UpdateCheckResult
        data class Available(val version: String, val tag: String) : UpdateCheckResult
        data object Failed : UpdateCheckResult
    }

    /**
     * «Buscar actualizaciones ahora»: pregunta a GitHub sin esperar a las 24 h y devuelve qué hay, para decirlo en pantalla (la comprobación
     * automática calla si no hay nada). Funciona aunque el aviso automático esté apagado: es una petición explícita. Si hay una nueva, también
     * se enseña el aviso de la lista.
     */
    suspend fun checkForUpdatesNow(currentVersion: String): UpdateCheckResult = withContext(Dispatchers.IO) {
        val json = runCatching { fetchReleases() }.getOrNull() ?: return@withContext UpdateCheckResult.Failed
        val found = AndroidReleaseUpdate.latest(json, currentVersion)
        updateSettings { it.copy(lastUpdateCheck = System.currentTimeMillis(), knownUpdate = found?.tag, dismissedUpdate = null) }
        _update.value = found
        if (found == null) UpdateCheckResult.UpToDate else UpdateCheckResult.Available(found.version, found.tag)
    }

    private fun fetchReleases(): String {
        val override = app.aldune.update.ApkUpdater.testApi(getApplication())
        val connection = java.net.URL(override.ifEmpty { AndroidReleaseUpdate.API }).openConnection() as java.net.HttpURLConnection
        try {
            connection.connectTimeout = 8000
            connection.readTimeout = 8000
            connection.setRequestProperty("Accept", "application/vnd.github+json")
            connection.setRequestProperty("User-Agent", "Aldune-Android")
            check(connection.responseCode == 200) { "HTTP ${connection.responseCode}" }
            return connection.inputStream.bufferedReader().use { it.readText() }
        } finally {
            connection.disconnect()
        }
    }

    /** Where an in-app update stands, for the notice in the list. */
    sealed interface UpdateInstallState {
        data object Idle : UpdateInstallState
        /** «Install unknown apps» is off for Aldune: the screen explains it and opens that setting. */
        data object NeedsPermission : UpdateInstallState
        data class Downloading(val percent: Int) : UpdateInstallState
        data object Verifying : UpdateInstallState
        data object Installing : UpdateInstallState
        data class Failed(val reason: app.aldune.update.UpdateFailure) : UpdateInstallState
    }

    private val _installState = MutableStateFlow<UpdateInstallState>(UpdateInstallState.Idle)
    val installState: StateFlow<UpdateInstallState> = _installState.asStateFlow()

    /** Only the published build (signed with our key) can install itself; debug builds and forks keep opening the release page. */
    val canSelfUpdate: Boolean by lazy { app.aldune.update.ApkUpdater.canSelfUpdate(getApplication()) }

    private var updateJob: kotlinx.coroutines.Job? = null

    /** «Update»: downloads the APK of the version in [update], checks it and hands it to the system installer (see [app.aldune.update.ApkUpdater]). */
    fun startUpdate() {
        val found = _update.value ?: return
        if (_installState.value.let { it is UpdateInstallState.Downloading || it is UpdateInstallState.Verifying || it is UpdateInstallState.Installing }) return
        val ctx = getApplication<Application>()
        if (!app.aldune.update.ApkUpdater.canInstall(ctx)) { _installState.value = UpdateInstallState.NeedsPermission; return }
        app.aldune.update.UpdateInstallResult.clear()
        _installState.value = UpdateInstallState.Downloading(0)
        updateJob = viewModelScope.launch(Dispatchers.IO) {
            try {
                // The notice may come from a check made hours ago and kept as just a tag (no checksum): ask GitHub again, right now, for the
                // checksum of that very version before downloading anything.
                val fresh = if (found.apkSha256 != null) found else {
                    val current = ctx.packageManager.getPackageInfo(ctx.packageName, 0).versionName.orEmpty()
                    val latest = runCatching { AndroidReleaseUpdate.latest(fetchReleases(), current) }.getOrNull()
                    latest?.takeIf { it.tag == found.tag } ?: throw app.aldune.update.UpdateException(app.aldune.update.UpdateFailure.NoChecksum)
                }
                val file = app.aldune.update.ApkUpdater.downloadAndVerify(ctx, fresh) { percent ->
                    _installState.value = if (percent >= 100) UpdateInstallState.Verifying else UpdateInstallState.Downloading(percent)
                }
                _installState.value = UpdateInstallState.Installing
                app.aldune.update.ApkUpdater.install(ctx, file)
                // The system answers through UpdateInstallReceiver; a success replaces this process, so only a refusal or a cancel comes back.
                app.aldune.update.UpdateInstallResult.status.first { it != null }.let { status ->
                    _installState.value = if (status == android.content.pm.PackageInstaller.STATUS_FAILURE_ABORTED) UpdateInstallState.Idle
                    else UpdateInstallState.Failed(app.aldune.update.UpdateFailure.Install)
                }
            } catch (e: app.aldune.update.UpdateException) {
                _installState.value = UpdateInstallState.Failed(e.reason)
            } catch (e: kotlinx.coroutines.CancellationException) {
                throw e
            } catch (e: Exception) {
                _installState.value = UpdateInstallState.Failed(app.aldune.update.UpdateFailure.Download)
            }
        }
    }

    /** Back from Settings after being asked for the permission: carries on if it was granted. */
    fun resumeUpdateAfterPermission() {
        if (_installState.value !is UpdateInstallState.NeedsPermission) return
        _installState.value = UpdateInstallState.Idle
        if (app.aldune.update.ApkUpdater.canInstall(getApplication())) startUpdate()
    }

    fun clearUpdateState() { _installState.value = UpdateInstallState.Idle }

    fun dismissUpdate(version: String) {
        updateSettings { it.copy(dismissedUpdate = version) }
        _update.value = null
    }

    fun setNoteTags(noteId: String, tags: List<String>) = change { it.setTags(noteId, tags) }

    /** Moves a note from the tag [from] to the tag [to] (`null` = no tag): drops the first and adds the second, leaving its other tags alone. */
    fun moveNoteToTag(noteId: String, from: String?, to: String?) = change { service ->
        service.get(noteId)?.let { note -> service.setTags(noteId, TagDrop.retag(note.tags, from, to)) }
    }

    fun archive(id: String) = change { it.archive(id) }.also { sounds.play(SoundEvent.NOTE_ARCHIVED) }

    fun trash(id: String) = change { it.trash(id) }.also { sounds.play(SoundEvent.NOTE_DELETED) }

    fun restore(id: String) = change { it.restore(id) }

    /** Puts a note back in the state it had (the undo of archive, trash and restore: it may have come from the archive, not only from the active list). */
    fun setState(id: String, state: NoteState) = change { when (state) { NoteState.ACTIVE -> it.restore(id); NoteState.ARCHIVED -> it.archive(id); NoteState.TRASHED -> it.trash(id) } }

    fun deleteForever(id: String) = change { it.deleteForever(id) }.also { sounds.play(SoundEvent.NOTE_DELETED) }

    /** Bulk «delete forever» (selection in the trash, «Empty trash»): the same per-note deletion, one change, one sound. */
    fun deleteForever(ids: Collection<String>) = change { repo -> ids.forEach(repo::deleteForever) }.also { sounds.play(SoundEvent.NOTE_DELETED) }

    private fun newNoteColors() = NewNoteColorSettings(
        theme = NoteThemes.resolve(_settings.value.noteThemeId, null),
        tone = if (_settings.value.darkNotes) NoteTone.Dark else NoteTone.Light,
        rule = NoteColorAssignment.entries[_settings.value.colorRule],
        fixedColor = _settings.value.fixedNoteColor,
    )

    // ───────────── Recordatorios (F7) ─────────────

    /** El recordatorio de la nota, o `null`. */
    suspend fun reminderFor(noteId: String): Instant? = withContext(Dispatchers.IO) { ready?.reminders?.get(noteId)?.dueAt }

    fun setReminder(noteId: String, dueAt: Instant) = launchIo { ready?.reminders?.set(noteId, dueAt) }

    fun clearReminder(noteId: String) = launchIo { ready?.reminders?.clear(noteId) }

    /** Rehace las alarmas (por ejemplo, al cambiar «Hora exacta»). */
    fun reconcileReminders() = launchIo { ready?.reminders?.reconcile() }

    // Archivar, la papelera, borrar o restaurar cambian qué notas avisan: se reconcilian las alarmas (no en cada autoguardado: el texto no cuenta).
    private fun change(op: (NoteService) -> Any?) = launchIo {
        service?.let(op)
        ready?.reminders?.reconcile()
        refresh()
        syncEvent(SyncEvent.LocalChange)
        widgetChanged()
    }

    private fun update(transform: (UiState.Ready) -> UiState.Ready) {
        _state.update { (it as? UiState.Ready)?.let(transform) ?: it }
        launchIo { refresh() }
    }

    private fun launchIo(block: suspend () -> Unit) {
        viewModelScope.launch(Dispatchers.IO) { io.withLock { block() } }
    }

    private fun refresh() = refreshLocked()

    private fun refreshLocked() {
        val notes = service ?: return
        // Cada cambio en las notas (una edición, una pasada de sync) reinicia la espera de la copia automática, si está activa.
        if (AutoExportWork.isActive(_settings.value)) AutoExportWork.kick(getApplication())
        val current = _state.value as? UiState.Ready ?: return
        val order = NoteListOrder.fromCode(_settings.value.listOrder)
        // One read of the store (it decrypts every row) while holding the io lock; everything below is derived from it.
        val byState = notes.listByState()
        val inState = byState.getValue(current.filter)
        val items = NoteListing.sort(notes.matching(inState, current.query, current.tag), order).map { NoteListItem.from(it, placeholder, protectedTitle, _settings.value.liveMarkdown) }
        val counts = NoteState.entries.associateWith { byState.getValue(it).size }
        // The tags that exist: the ones on the notes plus the ones remembered. A tag whose last note moved elsewhere stays, empty, until it is
        // deleted on purpose (as on Windows); the active view is the one that lists them all, the others only list what they hold.
        val known = TagOrder.decode(_settings.value.knownTags)
        val inUse = (byState.getValue(NoteState.ACTIVE) + byState.getValue(NoteState.ARCHIVED)).flatMap { it.tags }.distinctBy { it.lowercase() }
        val fresh = KnownTags.fresh(known, inUse)
        if (fresh.isNotEmpty()) updateSettings { st -> st.copy(knownTags = TagOrder.encode(KnownTags.remember(TagOrder.decode(st.knownTags), inUse))) }
        val shownTags = inState.flatMap { it.tags } + if (current.filter == NoteState.ACTIVE) known + fresh else emptyList()
        val tags = shownTags.distinctBy { it.lowercase() }.let { TagOrder.apply(it, TagOrder.decode(_settings.value.tagOrder)) }
        val orphans = ready?.conflicts?.orphans().orEmpty().mapNotNull { conflict ->
            val note = conflict.losing.note ?: return@mapNotNull null
            val title = if (note.isProtected) ProtectedTitleRules.visible(true, note.protectedTitle) ?: protectedTitle else NoteTitleHelper.getTitle(LineEnding.normalize(note.text), placeholder)
            OrphanConflict(conflict.noteId.toString(), title, note.isProtected)
        }
        val reminders = ready?.reminders?.all().orEmpty().associate { it.noteId to it.dueAt }
        _state.update { (it as? UiState.Ready)?.copy(items = items, itemsTag = current.tag, itemsQuery = current.query, allTags = tags, counts = counts, orphans = orphans, reminders = reminders) ?: it }
    }
}
