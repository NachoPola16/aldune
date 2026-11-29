package app.aldune.ui

import androidx.annotation.StringRes
import androidx.compose.runtime.Composable
import androidx.compose.ui.res.stringResource
import app.aldune.R
import app.aldune.data.AppSettings
import app.aldune.domain.CompletedTasksPolicy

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
fun doneTasksPolicyText(policy: Int, settings: AppSettings): String {
    if (CompletedTasksPolicy.normalize(policy) != CompletedTasksPolicy.DEFAULT) return stringResource(doneTasksPolicyLabel(policy))
    val summary = CompletedTasksPolicy.deviceSummary(
        reorderOnCheck = settings.reorderOnCheck,
        hideDone = settings.hideDoneTasks, hideAfterHours = settings.hideDoneAfterHours,
        deleteDone = settings.deleteDoneTasks, deleteAfterHours = settings.deleteDoneAfterHours,
    )
    val parts = buildList {
        add(stringResource(if (summary.moveToEnd) R.string.done_part_move else R.string.done_part_stay))
        summary.hideAfterHours?.let { add(stringResource(R.string.done_part_hide, doneDelayText(it))) }
        summary.deleteAfterHours?.let { add(stringResource(R.string.done_part_delete, doneDelayText(it))) }
    }
    val join = stringResource(R.string.done_parts_join, "\u0001", "\u0002")
    return stringResource(R.string.done_tasks_default_detail, parts.reduce { a, b -> join.replace("\u0001", a).replace("\u0002", b) })
}

/** «1 hour», «1 day», «1 week» (the choices Settings offers), or the hours as they are. */
@Composable
private fun doneDelayText(hours: Int): String = when (hours) {
    1 -> stringResource(R.string.hide_after_hour)
    24 -> stringResource(R.string.hide_after_day)
    24 * 7 -> stringResource(R.string.hide_after_week)
    else -> stringResource(R.string.done_hours, hours)
}
