package app.aldune.ui

import androidx.annotation.StringRes
import androidx.compose.runtime.Composable
import androidx.compose.ui.res.stringResource
import app.aldune.R
import app.aldune.data.AppSettings
import app.aldune.domain.CompletedTasksPolicy
import app.aldune.domain.DoneTaskDelay

/** El texto del elemento de menú que cicla el ajuste de tareas hechas de una nota; el propio texto dice el estado, sin avisos. */
@StringRes
fun doneTasksPolicyLabel(policy: Int): Int = when (CompletedTasksPolicy.normalize(policy)) {
    CompletedTasksPolicy.KEEP_IN_PLACE -> R.string.done_tasks_keep
    CompletedTasksPolicy.MOVE_TO_END -> R.string.done_tasks_end
    else -> R.string.done_tasks_default
}

/**
 * The same text, but a note left on «as in my settings» also says what those settings are right now («…: as in my settings (stay in place, hidden
 * after 1 day)»), so nobody has to go to Settings to find out what it will do. A note with a choice of its own already says it.
 */
@Composable
fun doneTasksPolicyText(policy: Int, delayMinutes: Int, settings: AppSettings): String {
    val (resolved, minutes) = CompletedTasksPolicy.resolve(policy, delayMinutes)
    if (resolved == CompletedTasksPolicy.DELETE_AFTER_DELAY) return stringResource(R.string.done_tasks_delete_after, doneDelayText(minutes))
    if (resolved != CompletedTasksPolicy.DEFAULT) return stringResource(doneTasksPolicyLabel(resolved))
    return stringResource(R.string.done_tasks_default_detail, deviceSummaryText(settings))
}

/** What the device settings do with done tasks, as one phrase («stay in place, deleted after 1 day»). */
@Composable
fun deviceSummaryText(settings: AppSettings): String {
    val summary = CompletedTasksPolicy.deviceSummary(
        reorderOnCheck = settings.reorderOnCheck,
        hideDone = settings.hideDoneTasks, hideAfterMinutes = settings.hideDoneAfterMinutes,
        deleteDone = settings.deleteDoneTasks, deleteAfterMinutes = settings.deleteDoneAfterMinutes,
    )
    val parts = buildList {
        add(stringResource(if (summary.moveToEnd) R.string.done_part_move else R.string.done_part_stay))
        summary.hideAfterMinutes?.let { add(stringResource(R.string.done_part_hide, doneDelayText(it))) }
        summary.deleteAfterMinutes?.let { add(stringResource(R.string.done_part_delete, doneDelayText(it))) }
    }
    val join = stringResource(R.string.done_parts_join, "\u0001", "\u0002")
    return parts.reduce { a, b -> join.replace("\u0001", a).replace("\u0002", b) }
}

/** «1 hour», «1 day», «1 week» when it is exactly that, otherwise «90 min», «3 h», «2 d», «2 w» (the largest unit that divides it exactly). */
@Composable
fun doneDelayText(minutes: Int): String {
    val (value, unit) = DoneTaskDelay.split(minutes)
    return when {
        value == 1 && unit == DoneTaskDelay.Unit.HOURS -> stringResource(R.string.hide_after_hour)
        value == 1 && unit == DoneTaskDelay.Unit.DAYS -> stringResource(R.string.hide_after_day)
        value == 1 && unit == DoneTaskDelay.Unit.WEEKS -> stringResource(R.string.hide_after_week)
        unit == DoneTaskDelay.Unit.MINUTES -> stringResource(R.string.done_delay_minutes, value)
        unit == DoneTaskDelay.Unit.HOURS -> stringResource(R.string.done_delay_hours, value)
        unit == DoneTaskDelay.Unit.DAYS -> stringResource(R.string.done_delay_days, value)
        else -> stringResource(R.string.done_delay_weeks, value)
    }
}
