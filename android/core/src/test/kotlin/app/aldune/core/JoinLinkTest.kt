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

    // A missing property reads as null: the older vectors have no "check".
    private fun JsonObject.str(name: String): String? = get(name)?.let { if (it is JsonNull) null else it.jsonPrimitive.content }

    @Test
    fun `the check of a space key matches every vector`() {
        assertTrue(list("check").size >= 4)
        for (vector in list("check")) {
            val key = vector.str("keyHex")!!.chunked(2).map { it.toInt(16).toByte() }.toByteArray()
            val tag = vector.str("tag")!!
            assertEquals(vector.str("check"), SpaceKeyCheck.compute(key, tag), vector.str("name"))
            assertTrue(SpaceKeyCheck.matches(key, tag, vector.str("check")), vector.str("name"))
        }
    }

    @Test
    fun `a key or a tag that is not the one of the check does not match`() {
        val key = ByteArray(32) { it.toByte() }
        val check = SpaceKeyCheck.compute(key, "space-u-abcd1234")
        assertTrue(!SpaceKeyCheck.matches(ByteArray(32), "space-u-abcd1234", check))
        assertTrue(!SpaceKeyCheck.matches(key, "space-u-00ff00ff", check))
        assertTrue(!SpaceKeyCheck.matches(key, "space-u-abcd1234", null))
        assertTrue(!SpaceKeyCheck.matches(key, "space-u-abcd1234", "short"))
        assertTrue(!SpaceKeyCheck.matches(key, null, check))
        assertEquals(11, check.length)
        assertTrue(SpaceKeyCheck.isWellFormed("FGnRRVJ8eas") && !SpaceKeyCheck.isWellFormed("FGnRRVJ8e+s"))
    }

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
            assertEquals(vector.str("check"), link.check, vector.str("name"))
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
            val built = JoinLink.build(vector.str("profileCode"), vector.str("invitation"), vector.str("webBase"), vector.str("check"))
            assertEquals(vector.str("link"), built, vector.str("name"))
            val read = JoinLink.find(built)!!
            assertEquals(vector.str("profileCode"), read.profileCode)
            assertEquals(vector.str("invitation"), read.invitation)
            assertEquals(vector.str("check"), read.check)
        }
    }

    @Test
    fun `building with nothing or with an invalid text fails`() {
        assertThrows(IllegalArgumentException::class.java) { JoinLink.build(null, null) }
        assertThrows(IllegalArgumentException::class.java) { JoinLink.build("not-a-code", null) }
        assertThrows(IllegalArgumentException::class.java) { JoinLink.build(null, "aldune-invite:ab+cd") }
        assertThrows(IllegalArgumentException::class.java) { JoinLink.build(null, "aldune-invite:abc", check = "short") }
    }

    @Test
    fun `a link longer than the limit is refused`() {
        assertNull(JoinLink.find("aldune://join#v=1&p=" + "a".repeat(9_000)))
    }
}
