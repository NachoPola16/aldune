package app.aldune.core

import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertNotNull
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Assertions.assertThrows
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import java.io.File

/** The join link against the shared vectors (`tests/vectors/join-link.json`), which `Aldune.Core` checks too. */
class JoinLinkTest {
    private val root: JsonObject by lazy { Json.parseToJsonElement(File(Vectors.dir, "join-link.json").readText(Charsets.UTF_8)).jsonObject }

    private fun JsonObject.str(name: String): String? = getValue(name).let { if (it is JsonNull) null else it.jsonPrimitive.content }

    private fun list(name: String) = root.getValue(name).jsonArray.map { it.jsonObject }

    @Test
    fun `the prefixes are the ones of the real codes`() {
        assertEquals(root.str("profilePrefix"), JoinLink.PROFILE_PREFIX)
        assertEquals(root.str("invitePrefix"), JoinLink.INVITE_PREFIX)
    }

    @Test
    fun `reads every vector link`() {
        assertTrue(list("find").size >= 10)
        for (vector in list("find")) {
            val link = JoinLink.find(vector.str("text"))
            assertNotNull(link, vector.str("name"))
            assertEquals(vector.str("profileCode"), link!!.profileCode, vector.str("name"))
            assertEquals(vector.str("invitation"), link.invitation, vector.str("name"))
        }
    }

    @Test
    fun `refuses what is not a link`() {
        assertTrue(list("notLinks").size >= 10)
        for (vector in list("notLinks")) assertNull(JoinLink.find(vector.str("text")), vector.str("name"))
        assertNull(JoinLink.find(null))
    }

    @Test
    fun `writes every vector link and reads it back`() {
        for (vector in list("build")) {
            val built = JoinLink.build(vector.str("profileCode"), vector.str("invitation"), vector.str("webBase"))
            assertEquals(vector.str("link"), built, vector.str("name"))
            val read = JoinLink.find(built)!!
            assertEquals(vector.str("profileCode"), read.profileCode)
            assertEquals(vector.str("invitation"), read.invitation)
        }
    }

    @Test
    fun `building with nothing or with an invalid text fails`() {
        assertThrows(IllegalArgumentException::class.java) { JoinLink.build(null, null) }
        assertThrows(IllegalArgumentException::class.java) { JoinLink.build("not-a-code", null) }
        assertThrows(IllegalArgumentException::class.java) { JoinLink.build(null, "aldune-invite:ab+cd") }
    }

    @Test
    fun `a link longer than the limit is refused`() {
        assertNull(JoinLink.find("aldune://join#v=1&p=" + "a".repeat(9_000)))
    }
}
