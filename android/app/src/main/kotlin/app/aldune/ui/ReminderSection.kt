package app.aldune.ui

import android.text.format.DateFormat
import androidx.compose.runtime.Composable
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import app.aldune.R
import app.aldune.domain.ReminderLabel
import java.time.format.DateTimeFormatter
import java.time.format.FormatStyle

/**
 * «Hoy 20:00», «Mañana 9:00», «12 may, 18:30» o «Vencido», con el idioma de la app (el de [LocalConfiguration], ya envuelto por
 * `Languages.wrap`), no el del sistema. La hora sigue el ajuste de 24 h del dispositivo.
 */
@Composable
fun reminderText(label: ReminderLabel): String {
    val context = LocalContext.current
    val locale = LocalConfiguration.current.locales[0]
    val timeFormat = if (DateFormat.is24HourFormat(context)) "HH:mm" else "h:mm a"
    val time = DateTimeFormatter.ofPattern(timeFormat, locale)
    return when (label) {
        is ReminderLabel.Today -> stringResource(R.string.reminder_today, label.time.format(time))
        is ReminderLabel.Tomorrow -> stringResource(R.string.reminder_tomorrow, label.time.format(time))
        is ReminderLabel.Date -> stringResource(
            R.string.reminder_date_time,
            label.date.format(DateTimeFormatter.ofLocalizedDate(FormatStyle.MEDIUM).withLocale(locale)),
            label.time.format(time),
        )
        ReminderLabel.Overdue -> stringResource(R.string.reminder_overdue)
    }
}
