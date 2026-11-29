package app.aldune.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.aldune.R
import app.aldune.data.AppSettings
import app.aldune.domain.CompletedTasksPolicy
import app.aldune.domain.DoneTaskDelay

/**
 * What a note does with its done tasks, in one place: as in my settings / stay in place / move to the bottom / delete after a delay of its own.
 * The last one travels with the note and acts on every device that has it, so choosing it always says so (and where to get the tasks back).
 * The delay of a note is hours, days or weeks, one hour at least: a delay of seconds on a shared list would be a trap for the others.
 */
@Composable
internal fun DoneTasksRuleDialog(
    policy: Int, delayMinutes: Int, settings: AppSettings,
    onDismiss: () -> Unit, onSave: (policy: Int, delayMinutes: Int) -> Unit,
) {
    val (startPolicy, startDelay) = remember { CompletedTasksPolicy.resolve(policy, delayMinutes) }
    var choice by remember { mutableIntStateOf(startPolicy) }
    // A note with no delay of its own starts at one day, a sensible value for a shared list.
    var delay by remember { mutableIntStateOf(if (startDelay >= CompletedTasksPolicy.MIN_NOTE_DELAY_MINUTES) startDelay else DoneTaskDelay.Unit.DAYS.minutes) }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.done_rule_title), Modifier.semantics { heading() }) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState())) {
                RuleOption(choice == CompletedTasksPolicy.DEFAULT, stringResource(R.string.done_rule_default), deviceSummaryText(settings)) { choice = CompletedTasksPolicy.DEFAULT }
                RuleOption(choice == CompletedTasksPolicy.KEEP_IN_PLACE, stringResource(R.string.done_rule_keep), null) { choice = CompletedTasksPolicy.KEEP_IN_PLACE }
                RuleOption(choice == CompletedTasksPolicy.MOVE_TO_END, stringResource(R.string.done_rule_end), null) { choice = CompletedTasksPolicy.MOVE_TO_END }
                RuleOption(choice == CompletedTasksPolicy.DELETE_AFTER_DELAY, stringResource(R.string.done_rule_delete), null) { choice = CompletedTasksPolicy.DELETE_AFTER_DELAY }
                if (choice == CompletedTasksPolicy.DELETE_AFTER_DELAY) {
                    Text(stringResource(R.string.done_rule_after), Modifier.padding(start = 16.dp, top = 4.dp), style = MaterialTheme.typography.labelLarge)
                    DelayPicker(delay, units = NOTE_DELAY_UNITS) { delay = it }
                    Text(
                        stringResource(R.string.done_rule_delete_notice, doneDelayText(delay)),
                        Modifier.padding(horizontal = 16.dp, vertical = 4.dp),
                        style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                }
            }
        },
        confirmButton = {
            TextButton(onClick = { onSave(choice, if (choice == CompletedTasksPolicy.DELETE_AFTER_DELAY) delay else 0) }) { Text(stringResource(R.string.sync_edit_save)) }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}

/** Hours, days and weeks: the units a note's own delay accepts (minutes are only for the device-wide setting). */
internal val NOTE_DELAY_UNITS = listOf(DoneTaskDelay.Unit.HOURS, DoneTaskDelay.Unit.DAYS, DoneTaskDelay.Unit.WEEKS)

@Composable
private fun RuleOption(selected: Boolean, label: String, detail: String?, onClick: () -> Unit) {
    Row(
        Modifier.fillMaxWidth().heightIn(min = 48.dp).selectable(selected = selected, role = Role.RadioButton, onClick = onClick),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        RadioButton(selected = selected, onClick = null)
        Column(Modifier.padding(vertical = 6.dp)) {
            Text(label)
            if (detail != null) Text(detail, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }
}
