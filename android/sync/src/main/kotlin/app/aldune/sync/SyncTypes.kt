package app.aldune.sync

import app.aldune.core.SyncEnvelope
import app.aldune.core.SyncNote
import java.time.OffsetDateTime
import java.util.UUID

/** Alcance de la sincronización (`SyncScopeKind` de Core: 0 todas, 1 elegidas, 2 etiqueta). */
sealed interface SyncScope {
    data object All : SyncScope

    data class SelectedNotes(val noteIds: Set<UUID>) : SyncScope

    /** Una etiqueta nula o en blanco cuenta como «todas», igual que en `SyncScopeFilter`. */
    data class Tag(val tag: String?) : SyncScope
}

/** Una nota de este equipo con el autor de su versión: null = la editó este equipo (sube con su `deviceId`). */
data class LocalNote(val note: SyncNote, val authorDeviceId: String? = null)

/**
 * Borrado hecho aquí o recibido. Los hechos aquí se guardan con el marcador `"local"` (o vacío) y
 * suben firmados con el `deviceId` propio; los recibidos conservan el de su autor.
 */
data class LocalTombstone(val noteId: UUID, val deletedAt: OffsetDateTime, val deviceId: String)

/** Última versión en la que los dos lados estuvieron de acuerdo (`SyncBaseVersion` de Core). */
data class SyncBase(val updatedAt: OffsetDateTime, val deviceId: String) {
    /** Fecha por instante (el desfase no cuenta) y `deviceId` ordinal, como `SyncBaseVersion.Matches`. */
    fun matches(envelope: SyncEnvelope): Boolean =
        envelope.updatedAt.toInstant() == updatedAt.toInstant() && envelope.deviceId == deviceId

    companion object {
        fun of(envelope: SyncEnvelope) = SyncBase(envelope.updatedAt, envelope.deviceId)
    }
}

/**
 * Todo lo que el motor necesita para decidir, sin tocar nada. [remote] son los objetos que el
 * transporte pudo leer (el formato desconocido ya se descartó al deserializar). [now] es el reloj
 * leído una sola vez por quien llama: entra como dato porque el plan contiene la nota mandada a la
 * papelera ya con su fecha nueva, y así `planSync` sigue siendo una función pura.
 */
data class SyncInput(
    val deviceId: String,
    val scope: SyncScope,
    val localNotes: List<LocalNote>,
    val localTombstones: List<LocalTombstone>,
    val bases: Map<UUID, SyncBase>,
    /** Notas vinculadas a un archivo sin «sincronizar esta nota»: ni suben ni las toca nada que llegue de fuera. */
    val excludedIds: Set<UUID>,
    val remote: List<SyncEnvelope>,
    val now: OffsetDateTime,
    /**
     * El contenido de la última versión acordada de cada nota (la base de la fusión automática). Solo vale si su fecha es la de
     * [bases]: una copia de otra versión se ignora. Sin copia, dos ediciones concurrentes siguen siendo un conflicto.
     */
    val baseNotes: Map<UUID, SyncNote> = emptyMap(),
    val otherProfileBases: Map<UUID, List<SyncBase>> = emptyMap(),
)

/** Una de las dos versiones de un conflicto. De la ganadora solo importan fecha y dispositivo: la nota viva es ella. */
data class ConflictVersion(
    val updatedAt: OffsetDateTime,
    val deviceId: String,
    val tombstone: Boolean,
    val note: SyncNote?,
)

data class SyncConflict(
    val noteId: UUID,
    val detectedAt: OffsetDateTime,
    val winner: ConflictVersion,
    val losing: ConflictVersion,
)

/** Lo que hay que hacer, en el orden en que `SynchronizeCore` lo haría. */
sealed interface SyncAction {
    /** Sube una nota o un borrado ya cifrado y firmado (`envelope.tombstone`). */
    data class Upload(val envelope: SyncEnvelope, val previousText: String? = null) : SyncAction

    /** Aplica aquí la versión remota; [authorDeviceId] es quien la escribió, para no resubirla después. */
    data class ApplyNote(val note: SyncNote, val authorDeviceId: String) : SyncAction

    data class ApplyTombstone(val noteId: UUID, val deletedAt: OffsetDateTime, val deviceId: String) : SyncAction

    /** Borrado remoto sin firma: la nota va a la papelera con fecha [at] y se vuelve a publicar. Nunca se borra. */
    data class TrashNote(val noteId: UUID, val at: OffsetDateTime) : SyncAction

    /** Quita el objeto del almacén (borrado sin firma con fecha futura: es falso seguro). */
    data class DeleteRemote(val noteId: UUID) : SyncAction

    data class SaveConflict(val conflict: SyncConflict) : SyncAction

    /**
     * El resultado de fusionar dos ediciones que no chocan: se escribe aquí como edición propia (sin autor remoto) y se sube
     * con el [Upload] que lo acompaña. Con la fecha nueva, estrictamente posterior a las dos versiones. [remoteText] es el texto
     * que traía la versión remota: quien aplica lo guarda en el historial junto al local, para que ningún lado se pierda.
     */
    data class ApplyMerged(val note: SyncNote, val remoteText: String) : SyncAction
}

/**
 * Resultado de decidir. Si [error] no es null no hay acciones ni bases: la pasada no escribe nada.
 * Los contadores salen de las acciones y son los de `SyncResult` de Core.
 */
data class SyncPlan(
    val actions: List<SyncAction> = emptyList(),
    /** Solo las bases que cambian; las demás siguen como estaban. */
    val newBases: Map<UUID, SyncBase> = emptyMap(),
    val error: String? = null,
    /** Las versiones acordadas cuyo contenido hay que guardar como base de la próxima fusión (ver [SyncInput.baseNotes]). */
    val newBaseNotes: Map<UUID, SyncNote> = emptyMap(),
) {
    val merged: Int get() = actions.count { it is SyncAction.ApplyMerged }
    val uploaded: Int get() = actions.count { it is SyncAction.Upload }
    val downloaded: Int get() = actions.count { it is SyncAction.ApplyNote || it is SyncAction.ApplyTombstone }
    val tombstonesApplied: Int get() = actions.count { it is SyncAction.ApplyTombstone }
    val conflictsResolved: Int get() = actions.count { it is SyncAction.SaveConflict }
}

/** Equivale a `SyncResult` de Core. */
data class SyncResult(
    val uploaded: Int,
    val downloaded: Int,
    val conflictsResolved: Int,
    val tombstonesApplied: Int,
    val error: String? = null,
) {
    val succeeded: Boolean get() = error == null
}

/** El lado local: en la app lo implementa Room (una transacción); aquí, un doble en memoria. */
interface LocalStore {
    fun applyNote(note: SyncNote, authorDeviceId: String)

    fun applyTombstone(noteId: UUID, deletedAt: OffsetDateTime, deviceId: String)

    /** Estado «papelera», `updatedAt` = [at] y autor «este equipo» (como `SetState`). */
    fun trashNote(noteId: UUID, at: OffsetDateTime)

    fun saveConflict(conflict: SyncConflict)

    /** Se llama una sola vez, al final de la pasada, solo con las bases que cambian. */
    fun setBases(bases: Map<UUID, SyncBase>)

    /** Escribe una nota fusionada como edición propia. Por defecto, como una recibida con el autor en blanco (en blanco = este equipo). */
    fun applyMerged(note: SyncNote) = applyNote(note, "")

    /** Guarda el contenido de las versiones acordadas (la base de la próxima fusión). Los dobles de prueba pueden ignorarlo. */
    fun setBaseNotes(notes: Map<UUID, SyncNote>) = Unit
}

/** The store refused one object (413 too large, 507 no room). The rest of the pass can still go on. */
class RejectedUploadException(message: String) : java.io.IOException(message)

/** El almacén remoto, sea carpeta, servidor o WebDAV. */
interface SyncTransport {
    /** Los objetos legibles; los de formato desconocido los trata el transporte, no el motor. */
    fun readAll(): List<SyncEnvelope>

    /**
     * Ids de objetos que SÍ existen en el almacén pero que la última [readAll] no pudo leer (WebDAV por encima del tope de respuesta).
     * Se tratan como excluidos: darlos por inexistentes subiría encima la copia local y pisaría lo de otro dispositivo.
     */
    val unreadableIds: Set<UUID> get() = emptySet()

    fun write(envelope: SyncEnvelope)

    fun delete(noteId: UUID)
}

/**
 * Un almacén que además guarda el documento del aspecto (docs/specs/2026-11-01-sync-look-design.md): un blob sellado de a lo sumo [MAX_LOOK_BYTES]
 * en la raíz del almacén, junto a los objetos y nunca entre ellos, de modo que las versiones que no lo conocen no lo listan.
 */
interface LookStore {
    /** El documento sellado, o `null` si no hay (o pasa del tope). */
    fun readLook(): ByteArray?

    fun writeLook(sealedLook: ByteArray)

    companion object {
        const val MAX_LOOK_BYTES = 64 * 1024
    }
}
