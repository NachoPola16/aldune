package app.aldune.ui

import app.aldune.capture.QuickList
import app.aldune.capture.CaptureNotification
import androidx.activity.compose.BackHandler
import app.aldune.domain.SoundEvent
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.isImeVisible
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi
import androidx.compose.material3.adaptive.layout.AnimatedPane
import androidx.compose.material3.adaptive.layout.ListDetailPaneScaffoldRole
import androidx.compose.material3.adaptive.layout.PaneAdaptedValue
import androidx.compose.material3.adaptive.navigation.NavigableListDetailPaneScaffold
import androidx.compose.material3.adaptive.navigation.rememberListDetailPaneScaffoldNavigator
import androidx.compose.runtime.Composable
import android.widget.Toast
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.aldune.R
import app.aldune.capture.CaptureRequest
import kotlinx.coroutines.launch

/** Marca del panel de detalle para «nota nueva, todavía sin texto»: la nota no existe hasta que se escribe el primer carácter. */
private const val NEW_NOTE = ""

@Composable
fun NotesApp(viewModel: NotesViewModel) {
    val state by viewModel.state.collectAsStateWithLifecycle()
    var showSettings by rememberSaveable { mutableStateOf(false) }
    // Una petición de captura saca de Ajustes: el editor está en la pantalla de notas. (No se atiende aquí: lo hace el andamio.)
    val capture by viewModel.capture.collectAsStateWithLifecycle()
    // Un código de perfil compartido lleva a Ajustes (a «Añadir perfil», que lo recoge); el resto de peticiones salen de Ajustes al editor.
    // A code that arrives from outside (another app's Share) is never opened silently: any app can craft one pointing at its own server.
    // The confirmation lives in the view model's request, so it survives rotation; pasting or scanning a code never goes through here.
    val pendingCode = (capture as? CaptureRequest.ProfileCode)?.takeUnless { it.confirmed }
    val preview = remember(pendingCode?.code) { pendingCode?.let { app.aldune.syncclient.SharedProfileCodePreview.of(it.code) } }
    LaunchedEffect(capture) {
        val c = capture
        if (c is CaptureRequest.ProfileCode && !c.confirmed && preview == null) viewModel.requestCapture(c.copy(confirmed = true)) // nothing to confirm
        else if (c != null && !(c is CaptureRequest.ProfileCode && !c.confirmed)) showSettings = c is CaptureRequest.ProfileCode
    }
    if (pendingCode != null && preview != null) {
        AlertDialog(
            onDismissRequest = viewModel::captureHandled,
            title = { Text(stringResource(R.string.shared_code_title)) },
            text = {
                Text(
                    preview.profileName?.let { stringResource(R.string.shared_code_message_named, it, preview.host) }
                        ?: stringResource(R.string.shared_code_message, preview.host),
                )
            },
            confirmButton = { TextButton(onClick = { viewModel.requestCapture(pendingCode.copy(confirmed = true)) }) { Text(stringResource(R.string.sync_continue)) } },
            dismissButton = { TextButton(onClick = viewModel::captureHandled) { Text(stringResource(R.string.cancel)) } },
        )
    }
    val settings by viewModel.settings.collectAsStateWithLifecycle()
    viewModel.setPlaceholder(stringResource(R.string.new_note_title))
    viewModel.setProtectedTitle(stringResource(R.string.protected_note_title))
    Surface(Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
        when (val s = state) {
            UiState.Loading -> Box(Modifier.fillMaxSize(), Alignment.Center) {
                CircularProgressIndicator()
            }
            is UiState.KeyLost -> KeyLostScreen(onStartOver = viewModel::startOver)
            is UiState.Ready -> {
                if (showSettings) SettingsScreen(viewModel, onClose = { showSettings = false })
                else NotesScaffold(s, viewModel, onOpenSettings = { showSettings = true })
                // The pop-ups of an in-app update (permission, failure): here once, so they show over the list and over Settings alike.
                UpdateInstallDialogs(viewModel)
                // Bienvenida solo en una instalación nueva: quien ya tiene notas (una actualización, o un perfil ya sincronizado) no la necesita.
                val firstRun = !settings.welcomeSeen && s.counts.values.sum() == 0
                LaunchedEffect(settings.welcomeSeen, firstRun) {
                    if (!settings.welcomeSeen && !firstRun) viewModel.updateSettings { it.copy(welcomeSeen = true) }
                }
                // What's new: once after an update, the news of the versions skipped (never on a fresh install). The version is remembered right
                // away, so if something fails the next start does not try again forever.
                val newsContext = LocalContext.current
                var news by remember { mutableStateOf<List<Int>?>(null) }
                LaunchedEffect(settings.lastSeenVersionCode, firstRun) {
                    if (news != null) return@LaunchedEffect
                    val current = WhatsNew.currentCode(newsContext)
                    val plan = app.aldune.text.WhatsNewPlan.toShow(settings.lastSeenVersionCode, firstRun, current, WhatsNew.codes, app.aldune.text.WhatsNewPlan.OLDEST_LISTED)
                    if (settings.lastSeenVersionCode != current) viewModel.updateSettings { it.copy(lastSeenVersionCode = current) }
                    news = plan
                }
                if (news?.isNotEmpty() == true && !firstRun && !showSettings) WhatsNewDialog(news!!, onDismiss = { news = emptyList() })
                // El título de la lista rápida va guardado para la notificación: se actualiza si la nota se renombró.
                val context = LocalContext.current
                LaunchedEffect(s.items, settings.quickListId) {
                    val id = settings.quickListId ?: return@LaunchedEffect
                    val title = s.items.firstOrNull { it.id == id }?.title ?: return@LaunchedEffect
                    if (title != settings.quickListTitle) {
                        viewModel.updateSettings { it.copy(quickListTitle = title) }
                        CaptureNotification.sync(context, settings.captureNotification, QuickList(id, title))
                    }
                }
                if (firstRun && !showSettings) WelcomeDialog(onDismiss = { viewModel.updateSettings { it.copy(welcomeSeen = true) } })
            }
        }
    }
}

@OptIn(ExperimentalMaterial3AdaptiveApi::class, ExperimentalMaterial3Api::class, androidx.compose.foundation.layout.ExperimentalLayoutApi::class)
@Composable
private fun NotesScaffold(state: UiState.Ready, viewModel: NotesViewModel, onOpenSettings: () -> Unit) {
    // A phone on its side with the keyboard up while a note is being typed: the list would be a strip with nothing but its search box, so
    // the note takes the width (the list pane shrinks to a sliver) until the keyboard goes. Typing in the search box keeps the list, of course.
    var searchFocused by remember { mutableStateOf(false) }
    val typingNote = LocalConfiguration.current.screenHeightDp < 480 && WindowInsets.isImeVisible && !searchFocused
    val navigator = rememberListDetailPaneScaffoldNavigator<String>()
    val scope = rememberCoroutineScope()
    val openNote: (String) -> Unit = { id -> scope.launch { navigator.navigateTo(ListDetailPaneScaffoldRole.Detail, id) } }
    val detailVisible = navigator.scaffoldValue[ListDetailPaneScaffoldRole.Detail] == PaneAdaptedValue.Expanded
    val listVisible = navigator.scaffoldValue[ListDetailPaneScaffoldRole.List] == PaneAdaptedValue.Expanded

    // Acceso directo, mosaico, notificación: abren el editor con una nota nueva. Si ya se está en una nota nueva no se hace nada: reabrirla
    // tiraría su borrador y lo que se estuviera escribiendo no se guardaría.
    val capture by viewModel.capture.collectAsStateWithLifecycle()
    val context = LocalContext.current
    LaunchedEffect(capture) {
        when (capture) {
            CaptureRequest.NewNote -> if (navigator.currentDestination?.contentKey != NEW_NOTE) {
                viewModel.startNewNote()
                navigator.navigateTo(ListDetailPaneScaffoldRole.Detail, NEW_NOTE)
            }
            is CaptureRequest.SharedText -> {
                // Se marca atendida antes de guardar: si la actividad se recrea a mitad, no se crea una segunda nota. Pero eso cambia la
                // clave de este efecto y lo cancela, así que el trabajo va en `scope` (no depende de la clave): guardar y abrir la nota.
                val shared = capture as CaptureRequest.SharedText
                viewModel.captureHandled()
                scope.launch {
                    when (val outcome = viewModel.createShared(shared.text, shared.subject)) {
                        is NotesViewModel.SharedOutcome.Created -> navigator.navigateTo(ListDetailPaneScaffoldRole.Detail, outcome.id)
                        NotesViewModel.SharedOutcome.Empty -> Toast.makeText(context, R.string.share_empty, Toast.LENGTH_SHORT).show()
                        NotesViewModel.SharedOutcome.TooLong -> Toast.makeText(context, R.string.share_too_long, Toast.LENGTH_LONG).show()
                    }
                }
                return@LaunchedEffect
            }
            is CaptureRequest.OpenNote -> {
                val open = capture as CaptureRequest.OpenNote
                viewModel.captureHandled()
                scope.launch {
                    when (viewModel.resolveOpen(open.id)) {
                        // Una protegida también se abre: el editor pide su contraseña.
                        NotesViewModel.OpenOutcome.OPEN -> navigator.navigateTo(ListDetailPaneScaffoldRole.Detail, open.id)
                        NotesViewModel.OpenOutcome.GONE -> {
                            navigator.navigateTo(ListDetailPaneScaffoldRole.List)
                            Toast.makeText(context, R.string.note_gone, Toast.LENGTH_SHORT).show()
                        }
                    }
                }
                return@LaunchedEffect
            }
            // Lo recoge SyncSection en Ajustes y lo da por atendido.
            is CaptureRequest.ProfileCode, null -> return@LaunchedEffect
        }
        viewModel.captureHandled()
    }

    // En pantalla compacta, atrás desde el editor vuelve a la lista; en ancha no hay a dónde volver.
    BackHandler(enabled = detailVisible && !listVisible) {
        viewModel.playSound(SoundEvent.NOTE_CLOSED)
        scope.launch { navigator.navigateBack() }
    }

    NavigableListDetailPaneScaffold(
        navigator = navigator,
        listPane = {
            AnimatedPane(if (typingNote && detailVisible) Modifier.preferredWidth(1.dp) else Modifier) {
                NoteListPane(
                    state = state, viewModel = viewModel,
                    // The open note is marked in the list only when the editor sits beside it (wide screens). On a phone the editor replaces the
                    // list, and the last opened note stayed ringed in the theme colour when coming back.
                    selectedId = if (detailVisible && listVisible) navigator.currentDestination?.contentKey else null,
                    onOpen = openNote, onNew = { viewModel.startNewNote(); openNote(NEW_NOTE) }, onOpenSettings = onOpenSettings,
                    onSearchFocus = { searchFocused = it },
                )
            }
        },
        detailPane = {
            AnimatedPane {
                val id = navigator.currentDestination?.contentKey
                if (id == null) {
                    Box(Modifier.fillMaxSize(), Alignment.Center) {
                        Text(stringResource(R.string.select_a_note), color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                } else {
                    NoteEditorPane(
                        key = id, viewModel = viewModel,
                        onBack = { scope.launch { navigator.navigateBack() } },
                        showBack = !listVisible,
                    )
                }
            }
        },
    )
}

/** Tres cosas, no un recorrido: crear una nota, hacer una lista y sincronizar. */
@Composable
internal fun WelcomeDialog(onDismiss: () -> Unit, withKeys: Boolean = false) {
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.welcome_title), Modifier.semantics { heading() }) },
        text = {
            Column(verticalArrangement = androidx.compose.foundation.layout.Arrangement.spacedBy(12.dp)) {
                Text(stringResource(R.string.welcome_add))
                Text(stringResource(R.string.welcome_lists))
                Text(stringResource(R.string.welcome_sync))
                if (withKeys) Text(stringResource(R.string.welcome_keys))
            }
        },
        confirmButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.welcome_ok)) } },
    )
}

@Composable
private fun KeyLostScreen(onStartOver: () -> Unit) {
    var confirming by remember { mutableStateOf(false) }
    Column(Modifier.fillMaxSize().padding(24.dp), verticalArrangement = androidx.compose.foundation.layout.Arrangement.Center) {
        Text(stringResource(R.string.key_lost_title), style = MaterialTheme.typography.headlineSmall)
        Text(stringResource(R.string.key_lost_body), Modifier.padding(vertical = 16.dp))
        Row(Modifier.fillMaxWidth()) {
            Button(onClick = { confirming = true }) { Text(stringResource(R.string.start_over)) }
        }
    }
    if (confirming) {
        AlertDialog(
            onDismissRequest = { confirming = false },
            title = { Text(stringResource(R.string.start_over_title), Modifier.semantics { heading() }) },
            text = { Text(stringResource(R.string.start_over_body)) },
            confirmButton = {
                TextButton(onClick = { confirming = false; onStartOver() }) { Text(stringResource(R.string.start_over_confirm)) }
            },
            dismissButton = { TextButton(onClick = { confirming = false }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}
