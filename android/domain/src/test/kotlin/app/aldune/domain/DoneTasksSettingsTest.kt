package app.aldune.domain

import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue

/**
 * «Delete done tasks» (off by default) and the summary a note shows when it is left on «as in my settings»: what the device settings do to its
 * done tasks, in words, instead of leaving the person to guess.
 */
class DoneTasksSettingsTest {
    @Test fun `delete acts only on a note left on as in my settings and only with the device switch on`() {
        assertTrue(CompletedTasksPolicy.mayDelete(CompletedTasksPolicy.DEFAULT, deviceSetting = true))
        assertFalse(CompletedTasksPolicy.mayDelete(CompletedTasksPolicy.DEFAULT, deviceSetting = false))
        assertFalse(CompletedTasksPolicy.mayDelete(CompletedTasksPolicy.KEEP_IN_PLACE, deviceSetting = true))
        assertFalse(CompletedTasksPolicy.mayDelete(CompletedTasksPolicy.MOVE_TO_END, deviceSetting = true))
    }

    @Test fun `an unknown policy from a newer version is read as the default for delete too`() {
        assertTrue(CompletedTasksPolicy.mayDelete(99, deviceSetting = true))
    }

    @Test fun `with everything off the summary says tasks stay in place and nothing is hidden or deleted`() {
        val s = CompletedTasksPolicy.deviceSummary(reorderOnCheck = false, hideDone = false, hideAfterMinutes = 1_440, deleteDone = false, deleteAfterMinutes = 10_080)
        assertEquals(CompletedTasksPolicy.DeviceSummary(moveToEnd = false, hideAfterMinutes = null, deleteAfterMinutes = null), s)
    }

    @Test fun `the delays only show when their switch is on`() {
        val s = CompletedTasksPolicy.deviceSummary(reorderOnCheck = true, hideDone = true, hideAfterMinutes = 1_440, deleteDone = true, deleteAfterMinutes = 10_080)
        assertEquals(CompletedTasksPolicy.DeviceSummary(moveToEnd = true, hideAfterMinutes = 1_440, deleteAfterMinutes = 10_080), s)
        val onlyDelete = CompletedTasksPolicy.deviceSummary(reorderOnCheck = false, hideDone = false, hideAfterMinutes = 1_440, deleteDone = true, deleteAfterMinutes = 90)
        assertEquals(CompletedTasksPolicy.DeviceSummary(moveToEnd = false, hideAfterMinutes = null, deleteAfterMinutes = 90), onlyDelete)
    }
}
