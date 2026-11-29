package app.aldune.domain

import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue

/** Policy 3: delete the done tasks after the note's OWN delay (1 hour to 1 year). Mirrors the C# `CompletedTasksPolicyTests`. */
class PerNoteDoneDelayTest {
    @Test fun `a note delay is valid from one hour to one year`() {
        for ((minutes, valid) in listOf(0 to false, 59 to false, 60 to true, 1_440 to true, 525_600 to true, 525_601 to false, -5 to false))
            assertEquals(valid, CompletedTasksPolicy.isValidNoteDelay(minutes), "$minutes")
    }

    @Test fun `the menu cycle never lands on delete after`() {
        assertEquals(CompletedTasksPolicy.DEFAULT, CompletedTasksPolicy.next(CompletedTasksPolicy.MOVE_TO_END))
        assertEquals(CompletedTasksPolicy.DEFAULT, CompletedTasksPolicy.next(CompletedTasksPolicy.DELETE_AFTER_DELAY))
    }

    @Test fun `the note delay wins over the device switch both ways`() {
        assertEquals(180, CompletedTasksPolicy.deleteDelayMinutes(CompletedTasksPolicy.DELETE_AFTER_DELAY, 180, deviceDeleteMinutes = null)) // switch off
        assertEquals(180, CompletedTasksPolicy.deleteDelayMinutes(CompletedTasksPolicy.DELETE_AFTER_DELAY, 180, deviceDeleteMinutes = 1_440)) // its own delay, not the device's
        assertNull(CompletedTasksPolicy.deleteDelayMinutes(CompletedTasksPolicy.KEEP_IN_PLACE, 0, deviceDeleteMinutes = 1_440))
        assertNull(CompletedTasksPolicy.deleteDelayMinutes(CompletedTasksPolicy.MOVE_TO_END, 0, deviceDeleteMinutes = 1_440))
        assertEquals(1_440, CompletedTasksPolicy.deleteDelayMinutes(CompletedTasksPolicy.DEFAULT, 0, deviceDeleteMinutes = 1_440))
        assertNull(CompletedTasksPolicy.deleteDelayMinutes(CompletedTasksPolicy.DEFAULT, 0, deviceDeleteMinutes = null))
    }

    @Test fun `delete after without a valid delay reads as as in my settings and never as delete now`() {
        for (minutes in listOf(0, 30, -1, 600_000)) {
            assertNull(CompletedTasksPolicy.deleteDelayMinutes(CompletedTasksPolicy.DELETE_AFTER_DELAY, minutes, deviceDeleteMinutes = null), "$minutes")
            assertEquals(2_880, CompletedTasksPolicy.deleteDelayMinutes(CompletedTasksPolicy.DELETE_AFTER_DELAY, minutes, deviceDeleteMinutes = 2_880), "$minutes")
            assertEquals(CompletedTasksPolicy.DEFAULT to 0, CompletedTasksPolicy.resolve(CompletedTasksPolicy.DELETE_AFTER_DELAY, minutes), "$minutes")
        }
    }

    @Test fun `a delay only belongs to delete after`() {
        assertEquals(3 to 180, CompletedTasksPolicy.resolve(3, 180))
        assertEquals(1 to 0, CompletedTasksPolicy.resolve(1, 180))
        assertEquals(0 to 0, CompletedTasksPolicy.resolve(0, 180))
        assertEquals(0 to 0, CompletedTasksPolicy.resolve(9, 180))
    }

    @Test fun `the older hide and delete helpers treat policy 3 as a choice of its own`() {
        assertFalse(CompletedTasksPolicy.mayHide(CompletedTasksPolicy.DELETE_AFTER_DELAY, deviceSetting = true)) // hiding is never per note
        assertTrue(CompletedTasksPolicy.mayHide(CompletedTasksPolicy.DEFAULT, deviceSetting = true))
    }

    @Test fun `the service stores policy and delay and counts it as an edit`() {
        val f = Fixture()
        val note = f.create("☐ a")
        f.clock.advance(java.time.Duration.ofMinutes(1))

        f.service.setCompletedTasks(note.id, CompletedTasksPolicy.DELETE_AFTER_DELAY, 180)

        val stored = f.stored(note.id)
        assertEquals(CompletedTasksPolicy.DELETE_AFTER_DELAY, stored.completedTasks)
        assertEquals(180, stored.completedTasksDelay)
        assertTrue(stored.updatedAt > note.updatedAt)
    }

    @Test fun `a small delay is not stored and another policy clears the delay`() {
        val f = Fixture()
        val note = f.create("☐ a")

        f.service.setCompletedTasks(note.id, CompletedTasksPolicy.DELETE_AFTER_DELAY, 5)
        assertEquals(CompletedTasksPolicy.DEFAULT, f.stored(note.id).completedTasks)
        assertEquals(0, f.stored(note.id).completedTasksDelay)

        f.service.setCompletedTasks(note.id, CompletedTasksPolicy.DELETE_AFTER_DELAY, 180)
        f.service.setCompletedTasks(note.id, CompletedTasksPolicy.KEEP_IN_PLACE)
        assertEquals(0, f.stored(note.id).completedTasksDelay)
    }
}
