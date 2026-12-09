package app.aldune.ui

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import app.aldune.domain.VersionLabels
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import app.aldune.R
import app.aldune.domain.NoteVersion
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.time.format.FormatStyle
import kotlinx.coroutines.launch

/**
 * Historial de versiones de una nota: las copias anteriores con su fecha, la vista previa de la elegida y Restaurar. Son locales (no se
 * sincronizan) y restaurar guarda antes el texto actual, así que se puede deshacer. [onRestored] recibe el texto para el editor abierto.
 */
@Composable
fun VersionHistoryDialog(noteId: String, viewModel: NotesViewModel, onDismiss: () -> Unit, onRestored: (String) -> Unit) {
    var versions by remember { mutableStateOf<List<NoteVersion>?>(null) }
    var selected by remember { mutableStateOf<NoteVersion?>(null) }
    val scope = rememberCoroutineScope()
    LaunchedEffect(noteId) {
        versions = viewModel.versions(noteId)
        selected = versions?.firstOrNull()
    }
    val zone = remember { ZoneId.systemDefault() }
    val minuteFormat = remember { DateTimeFormatter.ofLocalizedDateTime(FormatStyle.MEDIUM, FormatStyle.SHORT).withZone(zone) }
    val secondFormat = remember { DateTimeFormatter.ofLocalizedDateTime(FormatStyle.MEDIUM, FormatStyle.MEDIUM).withZone(zone) }
    val withSeconds = remember(versions) { versions?.let { VersionLabels.idsNeedingSeconds(it, zone) } ?: emptySet() }
    val listState = rememberLazyListState()
    val barColor = MaterialTheme.colorScheme.onSurfaceVariant
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.history_title)) },
        text = {
            Column {
                Text(stringResource(R.string.history_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                val list = versions
                if (list != null && list.isEmpty()) {
                    Text(stringResource(R.string.history_empty), Modifier.padding(top = 16.dp), color = MaterialTheme.colorScheme.onSurfaceVariant)
                } else if (list != null) {
                    Text(
                        stringResource(R.string.history_count, list.size), Modifier.padding(top = 8.dp),
                        style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                    // About five rows, with a bar that says there are more below (Compose draws no scroll bar by itself, and three rows cut at
                    // the bottom looked like the whole list).
                    LazyColumn(
                        Modifier.fillMaxWidth().heightIn(max = 240.dp).padding(top = 4.dp).drawListScrollBar(listState, barColor),
                        state = listState, contentPadding = PaddingValues(vertical = 2.dp),
                    ) {
                        items(list, key = { it.id }) { version ->
                            val isSelected = version.id == selected?.id
                            Text(
                                (if (version.id in withSeconds) secondFormat else minuteFormat).format(version.savedAt),
                                Modifier.fillMaxWidth().clickable { selected = version }.padding(start = 4.dp, end = 12.dp, top = 12.dp, bottom = 12.dp),
                                style = MaterialTheme.typography.bodyLarge,
                                color = if (isSelected) MaterialTheme.colorScheme.primary else MaterialTheme.colorScheme.onSurface,
                            )
                        }
                    }
                    // The whole text of the version, scrollable (it used to stop at six lines with no sign of more).
                    Text(
                        selected?.text?.take(PREVIEW_CHARS) ?: "",
                        Modifier.fillMaxWidth().heightIn(max = 160.dp).padding(top = 8.dp).verticalScroll(rememberScrollState()),
                        style = MaterialTheme.typography.bodyMedium,
                    )
                }
            }
        },
        confirmButton = {
            TextButton(
                enabled = selected != null,
                onClick = { selected?.let { v -> scope.launch { viewModel.restoreVersion(noteId, v.id)?.let(onRestored); onDismiss() } } },
            ) { Text(stringResource(R.string.history_restore)) }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.history_close)) } },
    )
}

/** Longest text shown for one version: a note is far shorter, and a pasted book would make the dialog heavy. */
private const val PREVIEW_CHARS = 20_000

/** A thin bar at the right edge that follows the list, drawn only when the list does not fit. */
private fun Modifier.drawListScrollBar(state: LazyListState, color: Color): Modifier = drawWithContent {
    drawContent()
    val info = state.layoutInfo
    val total = info.totalItemsCount
    val visible = info.visibleItemsInfo.size
    if (total == 0 || visible == 0 || visible >= total) return@drawWithContent
    val width = 4.dp.toPx()
    val thumb = size.height * visible / total
    val top = size.height * state.firstVisibleItemIndex / total
    drawRoundRect(color.copy(alpha = 0.6f), Offset(size.width - width, top), Size(width, thumb), CornerRadius(width / 2))
}
