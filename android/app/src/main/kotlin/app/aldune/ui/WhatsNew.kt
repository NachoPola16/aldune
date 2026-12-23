package app.aldune.ui

import android.content.Context
import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.aldune.R

/**
 * What each version added, for the dialog shown once after an update (and from Settings).
 *
 * To add a release: write its strings in `strings.tsv` (all eight languages), add one line here and raise `versionCode`/`versionName`.
 * Only things a person will notice belong here: a few short lines per version, not the whole changelog (that is the GitHub release).
 * Which versions to list after an update is decided by `WhatsNewPlan` (module `text`).
 */
internal object WhatsNew {
    internal class Entry(val versionCode: Int, val versionName: String, @StringRes val items: List<Int>)

    val entries: List<Entry> = listOf(
        Entry(18, "1.2.0", listOf(R.string.whatsnew_120_tasks, R.string.whatsnew_120_history, R.string.whatsnew_120_tags, R.string.whatsnew_120_links, R.string.whatsnew_120_langs)),
        Entry(19, "1.3.0", listOf(R.string.whatsnew_130_news)),
        Entry(20, "1.3.1", listOf(R.string.whatsnew_131_look, R.string.whatsnew_131_news, R.string.whatsnew_131_widget)),
        Entry(22, "3.0.0", listOf(R.string.whatsnew_300_invite, R.string.whatsnew_300_people, R.string.whatsnew_300_look, R.string.whatsnew_300_edit, R.string.whatsnew_300_group, R.string.whatsnew_300_tagcolor, R.string.whatsnew_300_widget, R.string.whatsnew_300_search, R.string.whatsnew_300_swipe, R.string.whatsnew_300_folded, R.string.whatsnew_300_plain, R.string.whatsnew_300_remember, R.string.whatsnew_300_accent)),
        Entry(23, "3.3.0", listOf(R.string.whatsnew_330_drag, R.string.whatsnew_330_menu, R.string.whatsnew_330_widget)),
        Entry(25, "3.4.1", listOf(R.string.whatsnew_400_backup, R.string.whatsnew_400_import, R.string.whatsnew_400_restore, R.string.whatsnew_400_markdown, R.string.whatsnew_400_share, R.string.whatsnew_400_battery, R.string.whatsnew_400_notefont)),
        Entry(26, "3.4.5", listOf(R.string.whatsnew_345_sync, R.string.whatsnew_345_fold, R.string.whatsnew_345_win98)),
        Entry(27, "3.4.6", listOf(R.string.whatsnew_346_notice, R.string.whatsnew_346_fold)),
        Entry(28, "3.5.0", listOf(R.string.whatsnew_400_merge, R.string.whatsnew_350_polish)),
        Entry(29, "3.5.1", listOf(R.string.whatsnew_351_rule, R.string.whatsnew_351_tasks)),
        Entry(30, "3.6.0", listOf(R.string.whatsnew_360_spaces)),
        Entry(31, "3.6.1", listOf(R.string.whatsnew_361_trash, R.string.whatsnew_361_where)),
        Entry(32, "3.6.2", listOf(R.string.whatsnew_400_selfupdate)),
        Entry(33, "3.7.0", listOf(R.string.whatsnew_400_undo, R.string.whatsnew_400_reminders)),
        Entry(34, "3.7.1", listOf(R.string.whatsnew_371_retry)),
        Entry(35, "3.7.2", listOf(R.string.whatsnew_372_sync)),
        Entry(36, "3.7.5", listOf(R.string.whatsnew_400_robust)),
        Entry(37, "3.7.7", listOf(R.string.whatsnew_377_history, R.string.whatsnew_377_writing, R.string.whatsnew_377_handy)),
    )

    val codes: List<Int> get() = entries.map { it.versionCode }

    /** The running app's `versionCode`. */
    fun currentCode(context: Context): Int =
        // PackageInfoCompat: `longVersionCode` itself needs Android 9 and the app runs from Android 8 (minSdk 26).
        androidx.core.content.pm.PackageInfoCompat.getLongVersionCode(context.packageManager.getPackageInfo(context.packageName, 0)).toInt()
}

/** The news of [codes] (newest first): a heading per version and a line per item. Dismissing it is the only action. */
@Composable
internal fun WhatsNewDialog(codes: List<Int>, onDismiss: () -> Unit) {
    val shown = codes.mapNotNull { code -> WhatsNew.entries.firstOrNull { it.versionCode == code } }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.whatsnew_title), Modifier.semantics { heading() }) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                for (entry in shown) {
                    Text(
                        stringResource(R.string.app_name) + " " + entry.versionName,
                        Modifier.padding(top = 4.dp).semantics { heading() },
                        style = MaterialTheme.typography.titleSmall,
                    )
                    for (item in entry.items) Text("•  " + stringResource(item))
                }
                Text(stringResource(R.string.whatsnew_more) + " github.com/NachoPola16/aldune/releases", color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        },
        confirmButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.whatsnew_ok)) } },
    )
}
