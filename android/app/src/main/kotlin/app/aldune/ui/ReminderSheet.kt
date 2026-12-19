package app.aldune.ui

import android.Manifest
import android.content.pm.PackageManager
import android.os.Build
import android.text.format.DateFormat
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.AssistChip
import androidx.compose.material3.DatePicker
import androidx.compose.material3.DatePickerDialog
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.SelectableDates
import androidx.compose.material3.Text
import androidx.compose.material3.TimeInput
import androidx.compose.material3.rememberDatePickerState
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.material3.rememberTimePickerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.core.content.ContextCompat
import app.aldune.R
import android.content.Intent
import android.provider.Settings
import app.aldune.domain.NoteState
import app.aldune.domain.ReminderLabel
import app.aldune.domain.ReminderPresets
import java.time.Instant
import java.time.LocalDate
import java.time.LocalTime
import java.time.ZoneId
import java.time.ZoneOffset
import java.time.ZonedDateTime
import java.time.format.DateTimeFormatter
import java.time.format.FormatStyle

/**
 * The one place a reminder is set, changed or removed (editor bell, list long-press menu and the options row all open it). Presets are one tap
 * each; «Other time» puts date and time in the same sheet so nothing needs two dialogs in a row. Rules for the presets live in
 * [ReminderPresets] (the same as Windows), so both clients propose the same moments.
 */
@OptIn(ExperimentalMaterial3Api::class, ExperimentalLayoutApi::class)
@Composable
fun ReminderSheet(noteId: String, viewModel: NotesViewModel, onClose: () -> Unit) {
    val context = LocalContext.current
    val locale = LocalConfiguration.current.locales[0]
    var due by remember(noteId) { mutableStateOf<Instant?>(null) }
    var loaded by remember(noteId) { mutableStateOf(false) }
    LaunchedEffect(noteId) { due = viewModel.reminderFor(noteId); loaded = true }

    fun permissionMissing() = Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
        ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
    var needsPermission by remember { mutableStateOf(permissionMissing()) }
    val setTemplate = stringResource(R.string.reminder_set_toast)
    val notificationsOffText = stringResource(R.string.reminder_notifications_off)
    val settingsLabel = stringResource(R.string.settings)
    var pending by remember { mutableStateOf<ZonedDateTime?>(null) }
    // The reminder is saved silently otherwise: say when it will ring (with Undo), or, if Android will not let it ring, say that and offer the way out.
    fun confirm(at: ZonedDateTime, before: Instant?) {
        if (permissionMissing()) {
            viewModel.notify(NotesViewModel.UndoNotice(notificationsOffText, noteId, NoteState.ACTIVE, settingsLabel) {
                context.startActivity(Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE, context.packageName).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
            })
            return
        }
        val whenText = if (at.toLocalDate() == LocalDate.now()) DateTimeFormatter.ofLocalizedTime(FormatStyle.SHORT).withLocale(locale).format(at)
        else DateTimeFormatter.ofLocalizedDateTime(FormatStyle.MEDIUM, FormatStyle.SHORT).withLocale(locale).format(at)
        viewModel.notify(NotesViewModel.UndoNotice(String.format(setTemplate, whenText), noteId, NoteState.ACTIVE) {
            if (before != null) viewModel.setReminder(noteId, before) else viewModel.clearReminder(noteId)
        })
    }
    // The sheet closes in the result callback: closing first would drop the launcher with the sheet before the answer came back.
    val notifications = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) {
        needsPermission = permissionMissing()
        pending?.let { confirm(it, due) }
        onClose()
    }

    // Without the permission (API 33+) the alert would never show, so it is asked when the first reminder is set, after the sheet has said why.
    fun set(at: ZonedDateTime) {
        val before = due
        viewModel.setReminder(noteId, at.toInstant())
        if (permissionMissing()) { pending = at; notifications.launch(Manifest.permission.POST_NOTIFICATIONS) }
        else { confirm(at, before); onClose() }
    }

    var otherOpen by remember { mutableStateOf(false) }
    // Start of the «Other time» controls: the current reminder if there is one, else the next full hour.
    val now = remember { ZonedDateTime.now() }
    val seed = remember(due) {
        due?.atZone(ZoneId.systemDefault()) ?: now.plusHours(1).withMinute(0).withSecond(0).withNano(0)
    }
    var date by remember(seed) { mutableStateOf(seed.toLocalDate()) }
    var time by remember(seed) { mutableStateOf(seed.toLocalTime().withSecond(0).withNano(0)) }
    var pickingDate by remember { mutableStateOf(false) }
    var typingTime by remember { mutableStateOf(false) }

    val time24 = DateFormat.is24HourFormat(context)
    val clock = DateTimeFormatter.ofPattern(if (time24) "HH:mm" else "h:mm a", locale)
    val chosen = date.atTime(time).atZone(ZoneId.systemDefault())
    val inThePast = !chosen.isAfter(ZonedDateTime.now())

    ModalBottomSheet(onDismissRequest = onClose, sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true), shape = sheetShape(), dragHandle = null) {
        Column(
            Modifier.verticalScroll(rememberScrollState()).padding(horizontal = 24.dp).padding(top = 28.dp, bottom = 24.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            Text(stringResource(R.string.reminder_title), Modifier.semantics { heading() }, style = MaterialTheme.typography.titleLarge)
            due?.let { current ->
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Text(
                        reminderText(ReminderLabel.of(current, Instant.now(), ZoneId.systemDefault())), Modifier.weight(1f),
                        style = MaterialTheme.typography.bodyLarge,
                    )
                    TextButton(onClick = { otherOpen = true }) { Text(stringResource(R.string.reminder_change)) }
                    TextButton(onClick = { viewModel.clearReminder(noteId); due = null; onClose() }) { Text(stringResource(R.string.reminder_remove)) }
                }
            }
            // The reason comes before the system prompt, not after it: one line, shown only while the permission is still missing.
            if (needsPermission && loaded) {
                Text(stringResource(R.string.reminder_notifications_why), style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
            FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                AssistChip(onClick = { set(ReminderPresets.inFifteenMinutes(ZonedDateTime.now())) }, label = { Text(stringResource(R.string.reminder_in_15_min)) })
                AssistChip(onClick = { set(ReminderPresets.inOneHour(ZonedDateTime.now())) }, label = { Text(stringResource(R.string.reminder_in_one_hour)) })
                AssistChip(onClick = { set(ReminderPresets.tonight(ZonedDateTime.now())) }, label = { Text(stringResource(R.string.reminder_tonight)) })
                AssistChip(onClick = { set(ReminderPresets.tomorrowMorning(ZonedDateTime.now())) }, label = { Text(stringResource(R.string.reminder_snooze_morning)) })
                AssistChip(onClick = { set(ReminderPresets.thisWeekend(ZonedDateTime.now())) }, label = { Text(stringResource(R.string.reminder_weekend)) })
                if (!otherOpen) AssistChip(onClick = { otherOpen = true }, label = { Text(stringResource(R.string.reminder_other_time)) })
            }
            if (otherOpen) {
                Text(stringResource(R.string.reminder_other_time), style = MaterialTheme.typography.labelLarge, modifier = Modifier.padding(top = 8.dp))
                TextButton(onClick = { pickingDate = true }) {
                    Text(stringResource(R.string.reminder_date_row, date.format(DateTimeFormatter.ofLocalizedDate(FormatStyle.MEDIUM).withLocale(locale))))
                }
                FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    for (hour in ReminderPresets.QUICK_HOURS) {
                        FilterChip(
                            selected = time == LocalTime.of(hour, 0),
                            onClick = {
                                // Today with that hour already gone means the next day: the rule is shared with Windows.
                                ReminderPresets.atHour(date, hour, ZonedDateTime.now())?.let { at -> date = at.toLocalDate(); time = at.toLocalTime() }
                            },
                            label = { Text(LocalTime.of(hour, 0).format(clock)) },
                        )
                    }
                    AssistChip(onClick = { typingTime = true }, label = { Text(stringResource(R.string.reminder_type_time)) })
                }
                Text(time.format(clock), style = MaterialTheme.typography.bodyLarge)
                if (inThePast) Text(stringResource(R.string.reminder_past), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                TextButton(onClick = { set(chosen) }, enabled = !inThePast) { Text(stringResource(R.string.reminder_save)) }
            }
            Text(stringResource(R.string.reminder_device_only), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }

    if (pickingDate) {
        val today = LocalDate.now()
        val state = rememberDatePickerState(
            initialSelectedDateMillis = date.atStartOfDay(ZoneOffset.UTC).toInstant().toEpochMilli(),
            // A past day can never hold a future reminder, so it is not offered.
            selectableDates = object : SelectableDates {
                override fun isSelectableDate(utcTimeMillis: Long) = !Instant.ofEpochMilli(utcTimeMillis).atZone(ZoneOffset.UTC).toLocalDate().isBefore(today)
            },
        )
        DatePickerDialog(
            onDismissRequest = { pickingDate = false },
            confirmButton = {
                TextButton(
                    onClick = { state.selectedDateMillis?.let { date = Instant.ofEpochMilli(it).atZone(ZoneOffset.UTC).toLocalDate() }; pickingDate = false },
                    enabled = state.selectedDateMillis != null,
                ) { Text(stringResource(R.string.reminder_ok)) }
            },
            dismissButton = { TextButton(onClick = { pickingDate = false }) { Text(stringResource(R.string.cancel)) } },
        ) { DatePicker(state) }
    }

    if (typingTime) {
        // Keyboard mode (TimeInput), not the dial: typing «18:45» is quicker than dragging a hand to the minute.
        val state = rememberTimePickerState(time.hour, time.minute, time24)
        AlertDialog(
            onDismissRequest = { typingTime = false },
            text = { TimeInput(state) },
            confirmButton = { TextButton(onClick = { time = LocalTime.of(state.hour, state.minute); typingTime = false }) { Text(stringResource(R.string.reminder_ok)) } },
            dismissButton = { TextButton(onClick = { typingTime = false }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}
