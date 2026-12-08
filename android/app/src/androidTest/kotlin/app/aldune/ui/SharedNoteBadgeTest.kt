package app.aldune.ui

import androidx.compose.runtime.mutableStateOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.test.platform.app.InstrumentationRegistry
import app.aldune.R
import app.aldune.domain.NoteListItem
import app.aldune.domain.NoteState
import app.aldune.text.NoteSyncSignal
import org.junit.Rule
import org.junit.Test

class SharedNoteBadgeTest {
    @get:Rule val rule = createComposeRule()

    @Test fun sharingShowsAnAccessibleBadge() {
        val shared = mutableStateOf(false)
        val label = InstrumentationRegistry.getInstrumentation().targetContext.getString(R.string.shared_note_cd)
        val note = NoteListItem("a", "Note", "", "#FFE08A", 0, 0, emptyList(), NoteState.ACTIVE)
        rule.setContent {
            AldunaTheme {
                SwipeableRow(
                    Modifier, note, selected = false, conflicted = false, reminder = null, onOpen = {},
                    signal = NoteSyncSignal.State.HIDDEN, channel = 0, onMenu = {}, moves = emptySet(), onMove = {},
                    onArchive = {}, onTrash = {}, onRestore = {}, onDelete = {}, shared = shared.value,
                )
            }
        }
        rule.onNodeWithContentDescription(label).assertDoesNotExist()
        rule.runOnIdle { shared.value = true }
        rule.onNodeWithContentDescription(label).assertExists()
        rule.runOnIdle { shared.value = false }
        rule.onNodeWithContentDescription(label).assertDoesNotExist()
    }
}
