package app.aldune.domain

import java.time.Duration
import java.time.LocalDate
import java.time.ZoneId
import java.time.ZonedDateTime
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull

class ReminderPresetsTest {
    private val madrid = ZoneId.of("Europe/Madrid")

    private fun at(text: String, zone: ZoneId = madrid): ZonedDateTime = ZonedDateTime.of(java.time.LocalDateTime.parse(text), zone)

    @Test
    fun `dentro de una hora es una hora despues`() {
        assertEquals(at("2026-05-10T15:30:00"), ReminderPresets.inOneHour(at("2026-05-10T14:30:00")))
    }

    @Test
    fun `esta noche antes de las 20 es hoy a las 20`() {
        assertEquals(at("2026-05-10T20:00:00"), ReminderPresets.tonight(at("2026-05-10T09:15:00")))
        assertEquals(at("2026-05-10T20:00:00"), ReminderPresets.tonight(at("2026-05-10T19:59:59")))
    }

    @Test
    fun `esta noche a las 20 en punto o despues es manana a las 20`() {
        assertEquals(at("2026-05-11T20:00:00"), ReminderPresets.tonight(at("2026-05-10T20:00:00")))
        assertEquals(at("2026-05-11T20:00:00"), ReminderPresets.tonight(at("2026-05-10T23:59:59")))
    }

    @Test
    fun `manana por la manana es el dia siguiente a las 9 sea la hora que sea`() {
        for (hour in listOf("00:00:00", "08:59:59", "09:00:00", "23:59:59")) {
            assertEquals(at("2026-05-11T09:00:00"), ReminderPresets.tomorrowMorning(at("2026-05-10T$hour")), hour)
        }
    }

    @Test
    fun `trabaja en la zona de now y no en UTC`() {
        // En Tokio ya es 11 de mayo (00:30), aunque en UTC sean las 15:30 del día 10.
        val tokyo = at("2026-05-11T00:30:00", ZoneId.of("Asia/Tokyo"))
        assertEquals(at("2026-05-11T20:00:00", ZoneId.of("Asia/Tokyo")), ReminderPresets.tonight(tokyo))
        assertEquals(at("2026-05-12T09:00:00", ZoneId.of("Asia/Tokyo")), ReminderPresets.tomorrowMorning(tokyo))
    }

    @Test
    fun `el cambio de hora de primavera no desplaza las 9 de la manana`() {
        // 2026-03-29 en Madrid: a las 02:00 los relojes saltan a las 03:00 (ese día dura 23 h).
        val now = at("2026-03-28T22:00:00")
        val morning = ReminderPresets.tomorrowMorning(now)
        assertEquals(at("2026-03-29T09:00:00"), morning)
        assertEquals(9, morning.hour)
        assertEquals(Duration.ofHours(10), Duration.between(now, morning))
    }

    @Test
    fun `el cambio de hora de otono no desplaza las 9 de la manana`() {
        // 2026-10-25: a las 03:00 los relojes vuelven a las 02:00 (ese día dura 25 h).
        val now = at("2026-10-24T22:00:00")
        val morning = ReminderPresets.tomorrowMorning(now)
        assertEquals(at("2026-10-25T09:00:00"), morning)
        assertEquals(Duration.ofHours(12), Duration.between(now, morning))
    }

    @Test
    fun `esta noche el dia del cambio de hora sigue siendo las 20`() {
        assertEquals(at("2026-03-29T20:00:00"), ReminderPresets.tonight(at("2026-03-29T10:00:00")))
        assertEquals(at("2026-10-25T20:00:00"), ReminderPresets.tonight(at("2026-10-25T10:00:00")))
        // Pasadas las 20:00 del día anterior al cambio, «mañana a las 20:00» es la hora de pared del día del cambio.
        assertEquals(at("2026-03-29T20:00:00"), ReminderPresets.tonight(at("2026-03-28T21:00:00")))
    }

    @Test
    fun `dentro de una hora son 60 minutos reales aunque cruce el cambio de hora`() {
        val now = at("2026-03-29T01:30:00")
        assertEquals(Duration.ofHours(1), Duration.between(now, ReminderPresets.inOneHour(now)))
    }

    // Mirrors ReminderPresetsTests.cs (2026-01-02 is a Friday, 01-03 a Saturday, 01-04 a Sunday).

    @Test
    fun `dentro de 15 minutos es now mas quince`() {
        assertEquals(at("2026-09-11T15:45:00"), ReminderPresets.inFifteenMinutes(at("2026-09-11T15:30:00")))
    }

    @Test
    fun `el fin de semana es la proxima manana de fin de semana aun por delante`() {
        val cases = listOf(
            "2026-01-02T18:00:00" to "2026-01-03T10:00:00", // Friday evening -> Saturday 10:00
            "2026-01-03T09:00:00" to "2026-01-03T10:00:00", // Saturday before ten -> that morning
            "2026-01-03T10:00:00" to "2026-01-04T10:00:00", // Saturday from ten on -> Sunday
            "2026-01-04T09:00:00" to "2026-01-04T10:00:00", // Sunday before ten -> that morning
            "2026-01-04T12:00:00" to "2026-01-10T10:00:00", // Sunday afternoon -> next Saturday
            "2026-01-05T08:00:00" to "2026-01-10T10:00:00", // Monday -> Saturday
        )
        for ((now, expected) in cases) assertEquals(at(expected), ReminderPresets.thisWeekend(at(now)), now)
    }

    @Test
    fun `a una hora en un dia futuro es ese dia a esa hora`() {
        assertEquals(at("2026-01-05T13:00:00"), ReminderPresets.atHour(LocalDate.of(2026, 1, 5), 13, at("2026-01-02T18:00:00")))
    }

    @Test
    fun `a una hora hoy con la hora por delante es hoy y si ya paso es manana`() {
        val now = at("2026-01-02T12:30:00")
        val today = LocalDate.of(2026, 1, 2)
        assertEquals(at("2026-01-02T18:00:00"), ReminderPresets.atHour(today, 18, now))
        assertEquals(at("2026-01-03T09:00:00"), ReminderPresets.atHour(today, 9, now))
    }

    @Test
    fun `a una hora en un dia pasado es nulo`() {
        assertNull(ReminderPresets.atHour(LocalDate.of(2026, 1, 1), 18, at("2026-01-02T12:00:00")))
    }

    @Test
    fun `las horas rapidas son 9 13 18 y 21`() {
        assertEquals(listOf(9, 13, 18, 21), ReminderPresets.QUICK_HOURS)
    }
}
