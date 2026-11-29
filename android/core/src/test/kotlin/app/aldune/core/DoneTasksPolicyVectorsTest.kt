package app.aldune.core

import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.int
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import java.io.File
import java.time.OffsetDateTime
import java.util.UUID

/**
 * `tests/vectors/done-tasks-policy.json` (written by Core): the per-note done-task rule. Kotlin has to read every envelope into the same policy and
 * delay, and to write for «delete after 3 hours» the same note JSON as Core. Policy 3 without a valid delay reads as 0, never as «delete now».
 */
class DoneTasksPolicyVectorsTest {
    private val key = Vectors.keyBytes
    private val vectors: List<JsonObject> by lazy {
        Json.parseToJsonElement(File(Vectors.dir, "done-tasks-policy.json").readText(Charsets.UTF_8)).jsonObject
            .getValue("vectors").jsonArray.map { it.jsonObject }
    }

    @Test
    fun `kotlin reads every vector into the policy and delay the file says`() {
        assertTrue(vectors.size >= 10)
        for (vector in vectors) {
            val name = vector.str("name")
            val note = SyncEnvelopeCodec.decryptNote(SyncEnvelopeCodec.deserialize(vector.str("envelopeJson")), key)
            val expected = vector.getValue("expected").jsonObject
            assertEquals(expected.getValue("completedTasks").jsonPrimitive.int, note.completedTasks, "$name: completedTasks")
            assertEquals(expected.getValue("completedTasksDelay").jsonPrimitive.int, note.completedTasksDelay, "$name: completedTasksDelay")
        }
    }

    @Test
    fun `kotlin writes for delete after 3 hours the same note json as core`() {
        val note = SyncNote(
            id = UUID.fromString("6d1f2a3b-4c5d-4e6f-8a9b-0c1d2e3f4a5b"), text = "Compra\n☒ leche", color = "#EBD38B",
            createdAt = OffsetDateTime.parse("2026-11-29T10:00:00+00:00"), updatedAt = OffsetDateTime.parse("2026-11-29T10:00:00+00:00"),
            state = 0, screenOrigin = "primary", tags = emptyList(), isProtected = false, protectedContent = null, dockPosition = null,
            completedTasks = 3, completedTasksDelay = 180,
        )

        val written = Json.parseToJsonElement(SyncEnvelopeCodec.noteToJson(note))
        val core = Json.parseToJsonElement(vectors.first().str("payloadJson"))

        // Parsed, not compared as text: .NET writes non-ASCII as \uXXXX and Kotlin writes the character.
        assertEquals(core, written)
    }

    private fun readWithExtra(extra: String): SyncNote {
        val base = SyncNote(
            id = UUID.fromString("6d1f2a3b-4c5d-4e6f-8a9b-0c1d2e3f4a5b"), text = "Compra", color = "#EBD38B",
            createdAt = OffsetDateTime.parse("2026-11-29T10:00:00+00:00"), updatedAt = OffsetDateTime.parse("2026-11-29T10:00:00+00:00"),
            state = 0, screenOrigin = "primary", tags = emptyList(), isProtected = false, protectedContent = null, dockPosition = null,
        )
        val json = SyncEnvelopeCodec.noteToJson(base).trimEnd().removeSuffix("}") + "," + extra + "}"
        val encrypted = ContentCipher.encrypt(key, SyncEnvelopeCodec.base64Text(json))
        val b64 = java.util.Base64.getEncoder()
        val envelope = SyncEnvelope(
            noteId = base.id, tombstone = false, updatedAt = base.updatedAt, deviceId = "device-a",
            cipherText = b64.encodeToString(encrypted.cipherText), nonce = b64.encodeToString(encrypted.nonce), tag = b64.encodeToString(encrypted.tag),
        )
        return SyncEnvelopeCodec.decryptNote(envelope, key)
    }

    // The same payloads as Core's AMalformedRuleStillReadsTheNote_AsAsInMySettings: the note is read and the rule is 0, never a failure and never «delete now».
    @Test
    fun `a malformed rule still reads the note as as in my settings`() {
        for (extra in listOf(
            "\"completedTasks\":3,\"completedTasksDelay\":99999999999",
            "\"completedTasks\":3,\"completedTasksDelay\":180.5",
            "\"completedTasks\":3,\"completedTasksDelay\":null",
            "\"completedTasks\":99999999999,\"completedTasksDelay\":180",
            "\"completedTasks\":1.5",
            "\"completedTasks\":{\"a\":1},\"completedTasksDelay\":[1,2]",
        )) {
            val note = readWithExtra(extra)
            assertEquals(0 to 0, note.completedTasks to note.completedTasksDelay, extra)
        }
    }

    // And a number written as text reads as the number, like Core's ANumberWrittenAsTextReadsAsTheNumber_LikeKotlin.
    @Test
    fun `a number written as text reads as the number`() {
        val note = readWithExtra("\"completedTasks\":\"3\",\"completedTasksDelay\":\" 180 \"")
        assertEquals(3 to 180, note.completedTasks to note.completedTasksDelay)
    }
}
