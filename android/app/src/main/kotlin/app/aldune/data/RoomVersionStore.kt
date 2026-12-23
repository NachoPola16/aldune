package app.aldune.data

import app.aldune.domain.EncryptedText
import app.aldune.domain.NoteCipher
import app.aldune.domain.NoteVersion
import app.aldune.domain.ProtectedVersion
import app.aldune.domain.ProtectedVersionStore
import app.aldune.domain.VersionStore
import java.time.Instant

/** `VersionStore` sobre Room: el texto va cifrado igual que el de la nota; la base nunca ve una versión en claro. */
class RoomVersionStore(private val database: AldunaDatabase, private val cipher: NoteCipher) : VersionStore {
    private val dao = database.versions()

    override fun add(noteId: String, savedAt: Instant, text: String) {
        val encrypted = cipher.encrypt(noteId, text)
        dao.add(NoteVersionEntity(noteId = noteId, savedAt = savedAt.toString(), textCipher = encrypted.cipherText, nonce = encrypted.nonce, tag = encrypted.tag))
    }

    override fun list(noteId: String): List<NoteVersion> = dao.list(noteId).map {
        NoteVersion(it.id, it.noteId, Instant.parse(it.savedAt), cipher.decrypt(noteId, EncryptedText(it.textCipher, it.nonce, it.tag)))
    }

    override fun trim(noteId: String, keep: Int) = dao.trim(noteId, keep)

    override fun deleteAll(noteId: String) = dao.deleteAll(noteId)
}

/** `ProtectedVersionStore` over Room. No extra cipher: the content is already encrypted with the note password. */
class RoomProtectedVersionStore(database: AldunaDatabase) : ProtectedVersionStore {
    private val dao = database.protectedVersions()

    override fun add(noteId: String, savedAt: Instant, salt: String, content: String) =
        dao.add(ProtectedVersionEntity(noteId = noteId, savedAt = savedAt.toString(), salt = salt, content = content))

    override fun list(noteId: String): List<ProtectedVersion> =
        dao.list(noteId).map { ProtectedVersion(it.id, it.noteId, Instant.parse(it.savedAt), it.salt, it.content) }

    override fun trim(noteId: String, keep: Int) = dao.trim(noteId, keep)

    override fun deleteAll(noteId: String) = dao.deleteAll(noteId)
}
