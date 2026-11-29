package app.aldune.ui

import androidx.compose.material3.MaterialTheme
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.test.platform.app.InstrumentationRegistry
import app.aldune.R
import app.aldune.data.AppSettings
import app.aldune.domain.CompletedTasksPolicy
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test

/** The dialog of a note's done-task rule: four choices, and «delete after» always says that it acts on every device and asks for a delay. */
class DoneTasksRuleDialogTest {
    @get:Rule val rule = createComposeRule()

    private fun string(id: Int, vararg args: Any) = InstrumentationRegistry.getInstrumentation().targetContext.getString(id, *args)

    private var saved: Pair<Int, Int>? = null

    private fun show(policy: Int, delay: Int) {
        saved = null
        rule.setContent {
            MaterialTheme { DoneTasksRuleDialog(policy, delay, AppSettings(), onDismiss = {}, onSave = { p, d -> saved = p to d }) }
        }
    }

    @Test fun choosingDeleteAfterShowsTheNoticeForEveryDeviceAndSavesPolicy3WithADayByDefault() {
        show(CompletedTasksPolicy.DEFAULT, 0)
        rule.onNodeWithText(string(R.string.done_rule_title)).assertIsDisplayed()
        rule.onNodeWithText(string(R.string.done_rule_delete_notice, string(R.string.hide_after_day))).assertDoesNotExist()

        rule.onNodeWithText(string(R.string.done_rule_delete)).performClick()

        rule.onNodeWithText(string(R.string.done_rule_delete_notice, string(R.string.hide_after_day))).assertIsDisplayed()
        rule.onNodeWithText(string(R.string.sync_edit_save)).performClick()
        assertEquals(CompletedTasksPolicy.DELETE_AFTER_DELAY to 1_440, saved)
    }

    @Test fun aNoteThatAlreadyDeletesAfterThreeHoursShowsItAndKeepsItWhenSavedAsIs() {
        show(CompletedTasksPolicy.DELETE_AFTER_DELAY, 180)
        rule.onNodeWithText(string(R.string.done_rule_delete_notice, string(R.string.done_delay_hours, 3))).assertIsDisplayed()
        rule.onNodeWithText(string(R.string.sync_edit_save)).performClick()
        assertEquals(CompletedTasksPolicy.DELETE_AFTER_DELAY to 180, saved)
    }

    @Test fun keepSavesNoDelayAndShowsNoNotice() {
        show(CompletedTasksPolicy.DELETE_AFTER_DELAY, 180)
        rule.onNodeWithText(string(R.string.done_rule_keep)).performClick()
        rule.onNodeWithText(string(R.string.done_rule_delete_notice, string(R.string.done_delay_hours, 3))).assertDoesNotExist()
        rule.onNodeWithText(string(R.string.sync_edit_save)).performClick()
        assertEquals(CompletedTasksPolicy.KEEP_IN_PLACE to 0, saved)
    }

    @Test fun moveToTheEndSavesNoDelay() {
        show(CompletedTasksPolicy.DEFAULT, 0)
        rule.onNodeWithText(string(R.string.done_rule_end)).performClick()
        rule.onNodeWithText(string(R.string.sync_edit_save)).performClick()
        assertEquals(CompletedTasksPolicy.MOVE_TO_END to 0, saved)
    }

    @Test fun asInMySettingsSavesNoRuleOfItsOwn() {
        show(CompletedTasksPolicy.KEEP_IN_PLACE, 0)
        rule.onNodeWithText(string(R.string.done_rule_default)).performClick()
        rule.onNodeWithText(string(R.string.sync_edit_save)).performClick()
        assertEquals(CompletedTasksPolicy.DEFAULT to 0, saved)
    }
}
