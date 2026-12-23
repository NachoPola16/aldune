package app.aldune.syncclient

import app.aldune.core.UnlockedProtectedNote
import app.aldune.domain.InMemoryNoteStore
import app.aldune.domain.InMemoryProtectedVersionStore
import app.aldune.domain.Note
import app.aldune.domain.NoteHistory
import app.aldune.domain.InMemoryVersionStore
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertIs
import kotlin.test.assertTrue

class ProtectedHistoryTest {
    private val password = "password-1234"
    private val clock = TestClock()
    private val store = InMemoryNoteStore()
    private val versions = InMemoryProtectedVersionStore()
    private val service = ProtectionService(store, clock, versions = versions)

    private fun protect(text: String = "first"): UnlockedProtectedNote {
        store.put(note(id = ID1, text = text))
        clock.advanceSeconds(10)
        assertIs<ProtectionResult.Ok<Note>>(service.protect(ID1, password, password))
        return assertIs<ProtectionResult.Ok<UnlockedProtectedNote>>(service.unlock(ID1, password)).value
    }

    private fun save(session: UnlockedProtectedNote, text: String) =
        assertIs<ProtectionResult.Ok<Note>>(service.save(ID1, session, text))

    private fun texts(session: UnlockedProtectedNote) = service.versions(ID1, session).map { it.text }

    @Test fun `the first edit keeps the original text, later ones at most every five minutes`() {
        val session = protect()
        save(session, "second")
        clock.advanceSeconds(60)
        save(session, "third")
        assertEquals(listOf("first"), texts(session))

        clock.advanceSeconds(300)
        save(session, "fourth")
        assertEquals(listOf("third", "first"), texts(session))
    }

    @Test fun `closing keeps the current text once`() {
        val session = protect()
        service.recordVersion(ID1, session)
        service.recordVersion(ID1, session)
        assertEquals(listOf("first"), texts(session))
    }

    @Test fun `what is stored never contains the text or the password`() {
        val session = protect("very-secret-text")
        service.recordVersion(ID1, session)
        val row = versions.list(ID1).single()
        assertFalse("very-secret-text" in row.content)
        assertFalse(password in row.content)
    }

    @Test fun `no more than twenty versions are kept`() {
        val session = protect()
        repeat(30) { clock.advanceSeconds(301); save(session, "text $it") }
        assertEquals(NoteHistory.MAX_VERSIONS, texts(session).size)
    }

    @Test fun `restoring keeps the current text first and writes the old one encrypted`() {
        val session = protect()
        save(session, "second")
        val original = service.versions(ID1, session).single()

        val restored = assertIs<ProtectionResult.Ok<String>>(service.restoreVersion(ID1, session, original.id)).value

        assertEquals("first", restored)
        assertEquals(listOf("second", "first"), texts(session))
        assertEquals("", store.get(ID1)!!.text)
        val reopened = assertIs<ProtectionResult.Ok<UnlockedProtectedNote>>(service.unlock(ID1, password)).value
        assertEquals("first", reopened.text)
    }

    @Test fun `removing the protection deletes the protected history`() {
        val session = protect()
        service.recordVersion(ID1, session)
        assertIs<ProtectionResult.Ok<Note>>(service.removeProtection(ID1, password))
        assertTrue(versions.list(ID1).isEmpty())
    }

    @Test fun `versions of an earlier password are not listed`() {
        val session = protect()
        service.recordVersion(ID1, session)
        versions.add(ID1, clock.now(), "another-salt", "{}")
        assertEquals(listOf("first"), texts(session))
    }

    @Test fun `forgetting a note drops both histories, a protected note arriving by sync keeps the protected one`() {
        val plain = InMemoryVersionStore()
        val history = NoteHistory(plain, versions)
        val session = protect()
        service.recordVersion(ID1, session)
        plain.add(ID1, clock.now(), "plain copy")

        history.keepBeforeOverwrite(ID1, "", true, "", true, clock.now())
        assertTrue(plain.list(ID1).isEmpty())
        assertEquals(1, versions.list(ID1).size)

        history.keepBeforeOverwrite(ID1, "", true, "now readable", false, clock.now())
        assertTrue(versions.list(ID1).isEmpty())

        service.recordVersion(ID1, session)
        history.forget(ID1)
        assertTrue(versions.list(ID1).isEmpty())
    }
}
