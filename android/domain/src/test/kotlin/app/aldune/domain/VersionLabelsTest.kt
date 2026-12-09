package app.aldune.domain

import java.time.Instant
import java.time.ZoneOffset
import kotlin.test.Test
import kotlin.test.assertEquals

class VersionLabelsTest {
    private fun v(id: Long, at: String) = NoteVersion(id, "n", Instant.parse(at), "t$id")

    @Test fun `dos versiones del mismo minuto necesitan segundos y las demas no`() {
        val list = listOf(
            v(3, "2026-11-30T10:05:40Z"),
            v(2, "2026-11-30T10:05:10Z"),
            v(1, "2026-11-30T09:00:00Z"),
        )
        assertEquals(setOf(3L, 2L), VersionLabels.idsNeedingSeconds(list, ZoneOffset.UTC))
    }

    @Test fun `sin coincidencias no hay segundos`() {
        val list = listOf(v(2, "2026-11-30T10:06:00Z"), v(1, "2026-11-30T10:05:59Z"))
        assertEquals(emptySet(), VersionLabels.idsNeedingSeconds(list, ZoneOffset.UTC))
    }

    @Test fun `lista vacia`() {
        assertEquals(emptySet(), VersionLabels.idsNeedingSeconds(emptyList(), ZoneOffset.UTC))
    }
}
