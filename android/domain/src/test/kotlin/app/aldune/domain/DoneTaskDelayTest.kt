package app.aldune.domain

import kotlin.test.Test
import kotlin.test.assertEquals

/**
 * The delay of «hide» and «delete» done tasks is a number and a unit (minutes, hours, days, weeks), as on Windows, and is stored as minutes. These
 * tests fix the conversion both ways and the limits, so the Settings field can show what was typed and never store nonsense.
 */
class DoneTaskDelayTest {
    @Test fun `a number and a unit become minutes`() {
        assertEquals(5, DoneTaskDelay.toMinutes(5, DoneTaskDelay.Unit.MINUTES))
        assertEquals(180, DoneTaskDelay.toMinutes(3, DoneTaskDelay.Unit.HOURS))
        assertEquals(4_320, DoneTaskDelay.toMinutes(3, DoneTaskDelay.Unit.DAYS))
        assertEquals(20_160, DoneTaskDelay.toMinutes(2, DoneTaskDelay.Unit.WEEKS))
    }

    @Test fun `minutes are shown in the largest unit that divides them exactly`() {
        assertEquals(1 to DoneTaskDelay.Unit.MINUTES, DoneTaskDelay.split(1))
        assertEquals(90 to DoneTaskDelay.Unit.MINUTES, DoneTaskDelay.split(90))
        assertEquals(2 to DoneTaskDelay.Unit.HOURS, DoneTaskDelay.split(120))
        assertEquals(1 to DoneTaskDelay.Unit.DAYS, DoneTaskDelay.split(1_440))
        assertEquals(36 to DoneTaskDelay.Unit.HOURS, DoneTaskDelay.split(2_160))
        assertEquals(1 to DoneTaskDelay.Unit.WEEKS, DoneTaskDelay.split(10_080))
        assertEquals(2 to DoneTaskDelay.Unit.WEEKS, DoneTaskDelay.split(20_160))
    }

    @Test fun `split and toMinutes agree`() {
        for (minutes in listOf(1, 7, 59, 60, 61, 1_440, 1_441, 10_080, 10_081, 525_600)) {
            val (value, unit) = DoneTaskDelay.split(minutes)
            assertEquals(minutes, DoneTaskDelay.toMinutes(value, unit))
        }
    }

    @Test fun `the stored value stays between one minute and one year`() {
        assertEquals(1, DoneTaskDelay.clamp(0))
        assertEquals(1, DoneTaskDelay.clamp(-30))
        assertEquals(DoneTaskDelay.MAX_MINUTES, DoneTaskDelay.clamp(Int.MAX_VALUE))
        assertEquals(1_440, DoneTaskDelay.clamp(1_440))
    }

    @Test fun `a huge number typed in a field cannot overflow`() {
        assertEquals(DoneTaskDelay.MAX_MINUTES, DoneTaskDelay.toMinutes(Int.MAX_VALUE, DoneTaskDelay.Unit.WEEKS))
        // Zero (or less) typed in the field is at least one of the chosen unit, not one minute: «0 days» reads as «1 day».
        assertEquals(1_440, DoneTaskDelay.toMinutes(0, DoneTaskDelay.Unit.DAYS))
        assertEquals(1, DoneTaskDelay.toMinutes(-5, DoneTaskDelay.Unit.MINUTES))
    }

    @Test fun `delays saved in hours by earlier builds are read as minutes`() {
        assertEquals(60, DoneTaskDelay.fromLegacyHours(1))
        assertEquals(1_440, DoneTaskDelay.fromLegacyHours(24))
        assertEquals(10_080, DoneTaskDelay.fromLegacyHours(168))
        assertEquals(DoneTaskDelay.MAX_MINUTES, DoneTaskDelay.fromLegacyHours(24 * 365))
    }
}
