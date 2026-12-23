package app.aldune.syncclient

import app.aldune.core.PasswordProblem
import app.aldune.core.PasswordRules
import app.aldune.core.ProtectedNoteContent
import app.aldune.core.ProtectedNotes
import app.aldune.core.UnlockedProtectedNote
import app.aldune.domain.Clock
import app.aldune.domain.LineEnding
import app.aldune.domain.NoteHistory
import app.aldune.domain.NoteVersion
import app.aldune.domain.ProtectedVersion
import app.aldune.domain.ProtectedVersionStore
import app.aldune.domain.Note
import app.aldune.domain.NoteStore
import app.aldune.text.ProtectedTitleRules
import java.time.Duration
import java.time.Instant

/** Por qué no se pudo proteger, abrir, guardar o desproteger una nota. Cada caso lleva lo que la interfaz necesita; sin textos. */
sealed class ProtectionError {
    data class NotFound(val id: String) : ProtectionError()

    data class AlreadyProtected(val id: String) : ProtectionError()

    data class NotProtected(val id: String) : ProtectionError()

    /** Al proteger: la contraseña (o su repetición) no cumple [PasswordRules]. */
    data class InvalidPassword(val problem: PasswordProblem) : ProtectionError()

    data object WrongPassword : ProtectionError()

    /** El contenido protegido lo escribió un cliente más nuevo (versión que esta app no entiende): no es una contraseña mala. */
    data class UnsupportedVersion(val id: String) : ProtectionError()

    /** El contenido protegido guardado no se puede leer (dato dañado). La nota se deja como está. */
    data class UnreadableContent(val id: String) : ProtectionError()

    /** La nota cambió por debajo mientras se trabajaba con ella (otra edición, otra versión llegada por sync); no se escribe. */
    data class StaleWrite(val id: String) : ProtectionError()
}

sealed class ProtectionResult<out T> {
    data class Ok<out T>(val value: T) : ProtectionResult<T>()
    data class Err(val error: ProtectionError) : ProtectionResult<Nothing>()
}

/**
 * Proteger, abrir, editar y desproteger notas con contraseña (port de `Protect`/`TryUnlock`/`UpdateProtectedText`/`RemoveProtection` de
 * `NotesRepository`) sobre el mismo [NoteStore] que [app.aldune.domain.NoteService].
 *
 * Toda escritura sigue la regla de Core: `updatedAt = clock.now()` y `syncAuthorDeviceId = null`, y el texto normal de una protegida
 * queda **vacío** (el texto sólo existe cifrado). Lo demás —color, etiquetas, posición, estado, origen de pantalla— se conserva porque
 * se parte siempre de la nota guardada con `copy`.
 *
 * **Derivar la clave tarda** (600.000 iteraciones de PBKDF2, más de un segundo en una tableta lenta), así que no se hace con el cerrojo
 * cogido ni con una copia vieja de la nota: se vuelve a leer la nota después y se escribe sobre lo último guardado. Si lo que se iba a
 * cifrar cambió mientras tanto, [ProtectionError.StaleWrite] y no se escribe nada.
 *
 * No recuerda ninguna contraseña: [unlock] devuelve una sesión ([UnlockedProtectedNote]) con la clave ya derivada y quien la abre la cierra.
 */
class ProtectionService(
    private val store: NoteStore,
    private val clock: Clock,
    private val lock: Any = Any(),
    /** Local history of protected notes (`null`: none is kept). */
    private val versions: ProtectedVersionStore? = null,
) {

    /** Última hora de edición aceptada por nota (ver [save]); en memoria, como en `NoteService`. */
    private val lastEdit = HashMap<String, Instant>()

    /**
     * El contenido cifrado de cada nota tal como lo leyó [unlock] o lo escribió [save] por última vez. Si al guardar ya es otro (llegó una
     * edición por sync que **conserva la sal**, como el `Reprotect` de Windows) se rechaza: sólo comparar la sal dejaba pisar esa edición.
     */
    private val known = HashMap<String, String?>()

    /**
     * Cifra el texto de la nota con la contraseña. Se cifra con los saltos de línea originales de la nota (`wireText`): es lo que ve
     * Windows al abrirla. [visibleName] es el nombre visible opcional (en claro: ver [ProtectedTitleRules]); se guarda en la misma escritura.
     */
    fun protect(id: String, password: String, confirmation: String, visibleName: String? = null): ProtectionResult<Note> {
        val problem = PasswordRules.check(password, confirmation)
        if (problem != PasswordProblem.None) return err(ProtectionError.InvalidPassword(problem))
        // Pasa las reglas pero core no acepta una contraseña de sólo espacios: para el usuario es como no haber escrito ninguna.
        if (password.isBlank()) return err(ProtectionError.InvalidPassword(PasswordProblem.Empty))

        val note = store.get(id) ?: return err(ProtectionError.NotFound(id))
        if (note.isProtected) return err(ProtectionError.AlreadyProtected(id))
        val content = ProtectedNotes.protect(note.wireText, password)

        return synchronized(lock) {
            val current = store.get(id) ?: return@synchronized err(ProtectionError.NotFound(id))
            if (current.isProtected) return@synchronized err(ProtectionError.AlreadyProtected(id))
            if (current.wireText != note.wireText) return@synchronized err(ProtectionError.StaleWrite(id))
            ok(write(current, protectedContentToJson(content), ProtectedTitleRules.normalize(visibleName)))
        }
    }

    /**
     * Abre la nota. El texto de la sesión (`text`) viene con los saltos de línea con los que se cifró; quien lo edita lo pasa por
     * `LineEnding.normalize` y [save] los devuelve a su forma original.
     */
    fun unlock(id: String, password: String): ProtectionResult<UnlockedProtectedNote> {
        val note = store.get(id) ?: return err(ProtectionError.NotFound(id))
        if (!note.isProtected) return err(ProtectionError.NotProtected(id))
        val content = readContent(note) ?: return err(ProtectionError.UnreadableContent(id))
        if (content.version != ProtectedNoteContent.CURRENT_VERSION) return err(ProtectionError.UnsupportedVersion(id))
        val unlocked = ProtectedNotes.unlock(content, password) ?: return err(ProtectionError.WrongPassword)
        synchronized(lock) { known[id] = note.protectedContentJson }
        return ok(unlocked)
    }

    /**
     * Guarda el texto que devuelve el editor de una protegida abierta. Reutiliza la clave de la sesión (no deriva otra vez), así que sirve
     * para cada autoguardado. Los saltos de línea se devuelven a los del texto con el que se abrió (una nota de Windows con CRLF sigue
     * siendo CRLF). [editedAt] y [ProtectionError.StaleWrite] igual que en `NoteService.edit`; además, si la nota guardada ya es otra
     * versión (otra sal: se cambió la contraseña en otro equipo y llegó por sync), tampoco se escribe.
     */
    fun save(id: String, unlocked: UnlockedProtectedNote, newText: String, editedAt: Instant? = null): ProtectionResult<Note> =
        synchronized(lock) {
            val note = store.get(id) ?: return err(ProtectionError.NotFound(id))
            if (!note.isProtected) return err(ProtectionError.NotProtected(id))
            val stored = readContent(note) ?: return err(ProtectionError.UnreadableContent(id))

            // Una sesión ya cerrada (se salió de la nota, o la app pasó a segundo plano y llega un autoguardado tardío) lanza
            // IllegalStateException: no hay clave con la que cifrar, así que no se escribe nada y se avisa como una escritura rechazada.
            val content = try {
                val plain = LineEnding.normalize(newText).let {
                    if (LineEnding.detect(unlocked.text) == LineEnding.CRLF) it.replace("\n", "\r\n") else it
                }
                unlocked.reprotect(plain)
            } catch (e: IllegalStateException) {
                return err(ProtectionError.StaleWrite(id))
            }
            if (content.salt != stored.salt) return err(ProtectionError.StaleWrite(id))
            if (known.containsKey(id) && known[id] != note.protectedContentJson) return err(ProtectionError.StaleWrite(id))

            // Después de las comprobaciones que pueden rechazar: una escritura rechazada no debe quedar anotada como «última edición».
            if (editedAt != null) {
                val last = lastEdit[id]
                if (last != null && editedAt < last) return err(ProtectionError.StaleWrite(id))
                lastEdit[id] = editedAt
            }
            // The text being replaced goes to the history, at most every five minutes (same rule as unprotected notes).
            val previous = unlocked.read(stored)
            if (previous != null && previous != unlocked.read(content)) keepVersion(note, unlocked, force = false)
            val json = protectedContentToJson(content)
            val saved = write(note, json)
            known[id] = saved.protectedContentJson
            ok(saved)
        }

    /** Quita la protección: el texto vuelve a ser el normal y desaparece el contenido cifrado. Con la contraseña equivocada no cambia nada. */
    fun removeProtection(id: String, password: String): ProtectionResult<Note> {
        val note = store.get(id) ?: return err(ProtectionError.NotFound(id))
        if (!note.isProtected) return err(ProtectionError.NotProtected(id))
        val content = readContent(note) ?: return err(ProtectionError.UnreadableContent(id))
        if (content.version != ProtectedNoteContent.CURRENT_VERSION) return err(ProtectionError.UnsupportedVersion(id))
        val plain = ProtectedNotes.tryUnprotect(content, password) ?: return err(ProtectionError.WrongPassword)

        return synchronized(lock) {
            val current = store.get(id) ?: return@synchronized err(ProtectionError.NotFound(id))
            if (!current.isProtected) return@synchronized err(ProtectionError.NotProtected(id))
            if (current.protectedContentJson != note.protectedContentJson) return@synchronized err(ProtectionError.StaleWrite(id))

            val restored = current.copy(
                text = LineEnding.normalize(plain), lineEnding = LineEnding.detect(plain),
                isProtected = false, protectedContentJson = null, protectedTitle = null,
                updatedAt = clock.now(), syncAuthorDeviceId = null,
            )
            store.put(restored)
            lastEdit.remove(id)
            versions?.deleteAll(id)
            ok(restored)
        }
    }

    // ---- History of a protected note (port of `NotesRepository.ProtectedHistory.cs`) ----

    /** Earlier texts, newest first. Only the ones written under the password of this session. */
    fun versions(id: String, unlocked: UnlockedProtectedNote): List<NoteVersion> = synchronized(lock) {
        versions?.list(id).orEmpty().mapNotNull { row ->
            readVersion(row, unlocked)?.let { NoteVersion(row.id, id, row.savedAt, LineEnding.normalize(it)) }
        }
    }

    /** Keeps the current text now (when the note is closed). The same text twice in a row is not stored. */
    fun recordVersion(id: String, unlocked: UnlockedProtectedNote): Unit = synchronized(lock) {
        val note = store.get(id) ?: return@synchronized
        if (note.isProtected) keepVersion(note, unlocked, force = true)
    }

    /** Goes back to an earlier text, keeping the current one first. Returns the restored text for the editor. */
    fun restoreVersion(id: String, unlocked: UnlockedProtectedNote, versionId: Long): ProtectionResult<String> = synchronized(lock) {
        val note = store.get(id) ?: return err(ProtectionError.NotFound(id))
        if (!note.isProtected) return err(ProtectionError.NotProtected(id))
        val row = versions?.list(id)?.firstOrNull { it.id == versionId } ?: return err(ProtectionError.NotFound(id))
        val text = readVersion(row, unlocked)?.let(LineEnding::normalize) ?: return err(ProtectionError.UnreadableContent(id))
        keepVersion(note, unlocked, force = true)
        when (val saved = save(id, unlocked, text)) {
            is ProtectionResult.Ok -> ok(text)
            is ProtectionResult.Err -> saved
        }
    }

    private fun readVersion(row: ProtectedVersion, unlocked: UnlockedProtectedNote): String? = try {
        unlocked.read(parseProtectedContent(row.content, row.noteId))
    } catch (e: IllegalStateException) {
        null
    }

    // Stores the envelope the note already has: it is the previous text, already encrypted with the password.
    private fun keepVersion(note: Note, unlocked: UnlockedProtectedNote, force: Boolean) {
        val history = versions ?: return
        val content = readContent(note) ?: return
        val text = unlocked.read(content) ?: return
        val latest = history.list(note.id).firstOrNull { it.salt == content.salt }
        val now = clock.now()
        if (latest != null) {
            if (!force && Duration.between(latest.savedAt, now) < NoteHistory.MIN_INTERVAL) return
            if (readVersion(latest, unlocked) == text) return
        }
        history.add(note.id, now, content.salt, note.protectedContentJson!!)
        history.trim(note.id, NoteHistory.MAX_VERSIONS)
    }

    /**
     * Pone (o quita, si queda vacío) el nombre visible de una protegida. No pide contraseña: el nombre es público por diseño. Cuenta
     * como edición (fecha nueva, autor este equipo) para que viaje por la sync; repetir el mismo nombre no escribe nada.
     */
    fun setProtectedTitle(id: String, title: String?): ProtectionResult<Note> = synchronized(lock) {
        val note = store.get(id) ?: return err(ProtectionError.NotFound(id))
        if (!note.isProtected) return err(ProtectionError.NotProtected(id))
        val name = ProtectedTitleRules.normalize(title)
        if (name == ProtectedTitleRules.normalize(note.protectedTitle)) return ok(note)
        val written = note.copy(protectedTitle = name, updatedAt = clock.now(), syncAuthorDeviceId = null)
        store.put(written)
        ok(written)
    }

    // El texto normal de una protegida va siempre vacío: si no, viajaría en claro por la sync.
    private fun write(note: Note, protectedJson: String, visibleName: String? = note.protectedTitle): Note {
        val written = note.copy(
            text = "", isProtected = true, protectedContentJson = protectedJson, protectedTitle = visibleName,
            updatedAt = clock.now(), syncAuthorDeviceId = null,
        )
        store.put(written)
        return written
    }

    private fun readContent(note: Note) = try {
        parseProtectedContent(note.protectedContentJson ?: error("sin contenido"), note.id)
    } catch (e: IllegalStateException) {
        null
    }

    private fun <T> ok(value: T): ProtectionResult<T> = ProtectionResult.Ok(value)

    private fun err(error: ProtectionError): ProtectionResult.Err = ProtectionResult.Err(error)
}
