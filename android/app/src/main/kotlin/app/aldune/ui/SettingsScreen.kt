package app.aldune.ui

import androidx.compose.ui.draw.alpha
import app.aldune.domain.NoteState
import app.aldune.domain.NoteListItem
import app.aldune.capture.QuickList
import android.Manifest
import android.app.Activity
import android.app.StatusBarManager
import android.appwidget.AppWidgetManager
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.graphics.drawable.Icon
import android.os.Build
import android.os.PowerManager
import android.provider.Settings
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.annotation.RequiresApi
import androidx.compose.material3.AlertDialog
import app.aldune.text.AndroidReleaseUpdate
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalContext
import app.aldune.capture.CaptureNotification
import app.aldune.capture.NewNoteTileService
import app.aldune.widget.DockWidgetReceiver
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Column
import androidx.compose.ui.graphics.Color
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.ui.draw.clip
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.IntrinsicSize
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.ArrowDropDown
import androidx.compose.material.icons.filled.Search
import androidx.compose.material.icons.filled.Settings
import androidx.compose.ui.focus.focusRequester
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.Notifications
import androidx.compose.material.icons.filled.Edit
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.foundation.layout.Spacer
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.material3.Switch
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.foundation.shape.CircleShape
import androidx.activity.compose.LocalActivity
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.launch
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.aldune.R
import android.net.Uri
import app.aldune.reminders.ReminderScheduler
import androidx.lifecycle.compose.LifecycleEventEffect
import androidx.lifecycle.Lifecycle
import app.aldune.data.AppSettings
import app.aldune.domain.DoneTaskDelay
import app.aldune.domain.KeyboardOnOpen
import app.aldune.domain.SettingsSection
import app.aldune.domain.SettingsSections
import app.aldune.data.Languages
import app.aldune.text.AppPalette
import app.aldune.text.AspectCatalog
import app.aldune.text.NoteThemes

private val TRASH_OPTIONS = listOf(7, 14, 30, 60, 90)

/** Pestañas por fila en Ajustes. */
private const val TAB_COLUMNS = 3

/** The icon of each settings tab in the compact row: monochrome, so it takes the colour of the theme. */
private val TAB_ICON = mapOf(
    R.string.settings_tab_general to Icons.Filled.Settings, R.string.settings_tab_appearance to EyeIcon, R.string.settings_tab_notes to Icons.Filled.Edit,
    R.string.settings_tab_colors to PaletteIcon, R.string.settings_tab_alerts to Icons.Filled.Notifications, R.string.settings_tab_sync to Icons.Filled.Refresh,
)
private const val LAST_TAB_MEMORY_MS = 10 * 60 * 1000L
private var lastTab = 0
private var lastTabAt = 0L

/** Ajustes (spec §2.6): sincronización, aspecto, idioma y notas. Captura y recordatorios llegan con sus fases. */
@Composable
fun SettingsScreen(viewModel: NotesViewModel, onClose: () -> Unit) {
    val settings by viewModel.settings.collectAsStateWithLifecycle()
    val activity = LocalActivity.current
    BackHandler(onBack = onClose)
    // Qué bloques se enseñan: la regla vive en `SettingsSections` (domain) para poder probarla; aquí solo se pregunta.
    fun show(section: SettingsSection) = SettingsSections.isVisible(section, settings.simplifiedMode)
    // Con todo a la vista Ajustes ocupa varias pantallas: se reparte en pestañas (General, Aspecto, Notas, Colores, Avisos, Sincronización). El modo simplificado es corto y
    // sigue siendo una sola pantalla. rememberSaveable: girar el móvil no vuelve a la primera pestaña.
    val tabs = !settings.simplifiedMode
    // The tab where Settings was left, but only for ten minutes: opened again later it starts at General (same rule as Windows).
    var tab by rememberSaveable { mutableIntStateOf(if (System.currentTimeMillis() - lastTabAt < LAST_TAB_MEMORY_MS) lastTab else 0) }
    // One scroll for all tabs: a new tab starts at the top instead of where the previous one was. `shownTab` tells a real tab change from the
    // effect re-running after a rotation, which must keep the position.
    val settingsScroll = rememberScrollState()
    var shownTab by rememberSaveable { mutableIntStateOf(0) }
    LaunchedEffect(tab) { if (shownTab != tab) { settingsScroll.scrollTo(0); shownTab = tab } }
    // The search over the options: while it has text the results take the place of the tab's content (`inTab` is false for every tab), and
    // touching one goes to its tab.
    var searchOpen by rememberSaveable { mutableStateOf(false) }
    var searchQuery by rememberSaveable { mutableStateOf("") }
    val searching = tabs && searchOpen && searchQuery.isNotBlank()
    val searchFocus = remember { androidx.compose.ui.focus.FocusRequester() }
    LaunchedEffect(searchOpen) { if (searchOpen) searchFocus.requestFocus() }
    // Back closes the search first (the last BackHandler composed wins), so one back does not throw away the whole screen with the search in it.
    BackHandler(enabled = searchOpen) { searchOpen = false; searchQuery = "" }
    fun inTab(index: Int) = !searching && (!tabs || tab == index)

    // En una pantalla ancha (tableta) los ajustes van en una columna centrada, no estirados a todo el ancho.
    // En horizontal (poca altura) las pestañas caben en una sola fila, ancha: en dos filas se comían casi la mitad de la pantalla.
    val shortScreen = androidx.compose.ui.platform.LocalConfiguration.current.screenHeightDp < 480
    // Short but also narrow (split screen, a small window): six named tabs in one row broke every label mid-word, so they become icons.
    val iconTabs = settings.compactSettingsTabs || (shortScreen && androidx.compose.ui.platform.LocalConfiguration.current.screenWidthDp < 600)
    val labels = buildList {
        add(R.string.settings_tab_general); add(R.string.settings_tab_appearance); add(R.string.settings_tab_notes); add(R.string.settings_tab_colors); add(R.string.settings_tab_alerts)
        if (show(SettingsSection.SYNC) || show(SettingsSection.BACKUP)) add(R.string.settings_tab_sync)
    }
    Column(Modifier.fillMaxSize().safeDrawingPadding(), horizontalAlignment = Alignment.CenterHorizontally) {
        Column(Modifier.widthIn(max = if (shortScreen) 840.dp else 640.dp).fillMaxWidth()) {
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                IconButton(onClick = onClose) { Icon(Icons.AutoMirrored.Filled.ArrowBack, contentDescription = stringResource(R.string.back)) }
                // With the compact row (emoji only) the title also says which tab is open.
                val openTab = if (tabs && iconTabs) " · " + stringResource(labels[tab.coerceAtMost(labels.lastIndex)]) else ""
                Text(stringResource(R.string.settings) + openTab, Modifier.weight(1f), style = MaterialTheme.typography.titleLarge)
                if (tabs) IconButton(onClick = { searchOpen = !searchOpen; if (!searchOpen) searchQuery = "" }, Modifier.padding(end = 8.dp)) {
                    Icon(Icons.Filled.Search, contentDescription = stringResource(R.string.settings_search))
                }
            }
            if (tabs && searchOpen) {
                androidx.compose.material3.OutlinedTextField(
                    value = searchQuery, onValueChange = { searchQuery = it },
                    modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp).focusRequester(searchFocus),
                    singleLine = true, placeholder = { Text(stringResource(R.string.settings_search)) },
                    keyboardOptions = androidx.compose.foundation.text.KeyboardOptions(imeAction = androidx.compose.ui.text.input.ImeAction.Search),
                )
            }
            val atBottom = tabs && settings.settingsTabsAtBottom
            // The bar of tabs, drawn under the title or (option) at the bottom of the screen.
            val tabBar: @Composable () -> Unit = { if (tabs) {
                // Mismo orden que Ajustes de Windows para lo que comparten: lo general primero, la sincronización al final. Sin ella
                // (modo simplificado) la pestaña no aparece.
                // Rejilla de TAB_COLUMNS columnas, no una fila que se desplaza: con seis pestañas la fila cortaba las últimas y nada decía que había más a
                // la derecha. Cada chip ocupa el mismo ancho y la última fila se completa con huecos, así que queda ordenada con 4, 6, 7 u 8 pestañas.
                val selectedTab = tab.coerceAtMost(labels.lastIndex)
                // Chips de 48 dp (el alto del toque) y 8 dp de hueco en los dos sentidos: con el chip de 32 dp inflado por el objetivo táctil, el hueco entre filas era casi el triple que entre columnas.
                androidx.compose.runtime.CompositionLocalProvider(androidx.compose.material3.LocalMinimumInteractiveComponentSize provides androidx.compose.ui.unit.Dp.Unspecified) {
                if (atBottom) HorizontalDivider()
                Column(Modifier.fillMaxWidth().padding(start = 12.dp, end = 12.dp, top = 8.dp, bottom = if (atBottom) 8.dp else 20.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    // Compact: one row, an icon per tab (the name is spoken by TalkBack and shown as the heading of the open tab).
                    val compact = iconTabs
                    // With a very large system font three columns are too narrow for "Appearance" (it broke mid-word as "Appear/ance"): two columns.
                    val bigFont = androidx.compose.ui.platform.LocalDensity.current.fontScale >= 1.5f
                    val columns = if (shortScreen || compact) labels.size else if (bigFont) 2 else TAB_COLUMNS
                    labels.withIndex().chunked(columns).forEach { row ->
                        // IntrinsicSize.Min: when a long label wraps to two lines the chips of the row grow together.
                        Row(Modifier.fillMaxWidth().height(IntrinsicSize.Min), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                            for ((index, label) in row) {
                                // Aspecto Aldune: las pestañas sin borde y con un fondo tonal suave, para que el contenido pese más que el marco (en Windows la barra
                                // lateral tampoco los lleva). Los aspectos retro conservan el borde: es parte de su estética.
                                val quiet = settings.appearance == AppPalette.ALDUNE
                                FilterChip(
                                    selected = selectedTab == index, onClick = { tab = index; lastTab = index; lastTabAt = System.currentTimeMillis() }, modifier = Modifier.weight(1f).fillMaxHeight().heightIn(min = 48.dp),
                                    label = {
                                        val name = stringResource(label)
                                        if (compact) Icon(
                                            TAB_ICON.getValue(label), contentDescription = name, Modifier.size(22.dp),
                                            // The open tab in the accent colour of the theme, the others in the plain text colour.
                                            tint = if (selectedTab == index) MaterialTheme.colorScheme.primary else androidx.compose.material3.LocalContentColor.current,
                                        )
                                        else Text(name, Modifier.fillMaxWidth(), textAlign = TextAlign.Center, maxLines = 2, overflow = TextOverflow.Ellipsis)
                                    },
                                    colors = if (quiet) FilterChipDefaults.filterChipColors(containerColor = MaterialTheme.colorScheme.surfaceContainerLow) else FilterChipDefaults.filterChipColors(),
                                    border = if (quiet) null else FilterChipDefaults.filterChipBorder(enabled = true, selected = selectedTab == index),
                                )
                            }
                            repeat(columns - row.size) { Spacer(Modifier.weight(1f)) }
                        }
                    }
                }
                }
                if (!atBottom) HorizontalDivider()
            } }
            if (!atBottom) tabBar()
            // The options thin out at the bottom instead of being cut by the system bar (or by the tab bar when the tabs are at the bottom).
            Column(Modifier.weight(1f).fadeBottomEdge().verticalScroll(settingsScroll).padding(bottom = 24.dp)) {
                if (searching) SettingsSearchResults(searchQuery, labels) { picked, title ->
                    tab = picked; lastTab = picked; lastTabAt = System.currentTimeMillis()
                    searchQuery = ""; searchOpen = false
                    SettingsFocus.target = title
                }
                if (show(SettingsSection.SYNC) && inTab(5)) SyncSection(viewModel)
                if (show(SettingsSection.BACKUP) && inTab(5)) BackupSection(viewModel)
                if (show(SettingsSection.CAPTURE) && inTab(4)) CaptureSection(viewModel, settings.captureNotification)
                if (show(SettingsSection.REMINDERS) && inTab(4)) RemindersSection(viewModel, settings.exactReminders)
                // Sounds belong with the alerts (on Windows they have a page of their own; a seventh tab here broke the grid of chips).
                if (show(SettingsSection.NOTES) && inTab(4)) {
                    HorizontalDivider(Modifier.padding(vertical = 12.dp))
                    Section(R.string.sounds_section)
                    SoundSettingsSection(settings, onChange = viewModel::updateSettings, onPreview = viewModel::previewSound)
                }

                if (inTab(1)) {
                Section(R.string.settings_appearance)
                val appearances = listOf(
                    AppPalette.SYSTEM to R.string.appearance_system, AppPalette.DARK to R.string.appearance_dark,
                    AppPalette.LIGHT to R.string.appearance_light, AppPalette.PASTEL to R.string.appearance_pastel,
                    AppPalette.MIDNIGHT to R.string.appearance_midnight, AppPalette.ALDUNE to R.string.appearance_aldune,
                    AppPalette.XP_LIGHT to R.string.appearance_xp_light, AppPalette.XP_DARK to R.string.appearance_xp_dark,
                    AppPalette.TELECOM_LIGHT to R.string.appearance_telecom_light, AppPalette.TELECOM_DARK to R.string.appearance_telecom_dark,
                    AppPalette.BASH to R.string.appearance_bash, AppPalette.PHOSPHOR to R.string.appearance_phosphor,
                    AppPalette.TRAVEL_NOTEBOOK_LIGHT to R.string.appearance_travel_notebook_light, AppPalette.TRAVEL_NOTEBOOK_DARK to R.string.appearance_travel_notebook_dark,
                    AppPalette.FIELD_NOTEBOOK_LIGHT to R.string.appearance_field_notebook_light, AppPalette.FIELD_NOTEBOOK_DARK to R.string.appearance_field_notebook_dark,
                    AppPalette.GRID_NOTEBOOK_LIGHT to R.string.appearance_grid_notebook_light, AppPalette.GRID_NOTEBOOK_DARK to R.string.appearance_grid_notebook_dark,
                )
                // Los aspectos retro proponen un tema de notas; se pregunta, no se impone (como en Windows).
                // rememberSaveable: girar la pantalla no debe cerrar la pregunta sin avisar.
                var suggestedTheme by rememberSaveable { mutableStateOf<String?>(null) }
                for ((mode, label) in appearances) {
                    Choice(stringResource(label), settings.appearance == mode, preview = { AspectPreview(mode) }, onClick = {
                        // Volver a pulsar el aspecto activo no repite la pregunta.
                        val changed = settings.appearance != mode
                        // Elegir un aspecto vuelve a sus esquinas, su señal y su forma de llevar el color (como Windows): lo ajustado a mano no se arrastra al siguiente.
                        viewModel.updateSettings { it.copy(appearance = mode, squareCorners = null, showSyncSignal = null, fillNoteColor = null) }
                        if (changed) AspectCatalog.forMode(mode)?.suggestedThemeId?.takeIf { it != settings.noteThemeId }?.let { suggestedTheme = it }
                    })
                }
                if (show(SettingsSection.APPEARANCE_ADVANCED)) {
                    AspectSection(settings, onChange = viewModel::updateSettings)
                    NoteLookSection(settings, onChange = viewModel::updateSettings)
                }
                SwitchRow(stringResource(R.string.show_tag_hash), stringResource(R.string.show_tag_hash_hint), settings.showTagHash) { on ->
                    viewModel.updateSettings { it.copy(showTagHash = on) }
                }
                SwitchRow(stringResource(R.string.group_by_tag), stringResource(R.string.group_by_tag_hint), settings.groupByTag) { on ->
                    viewModel.updateSettings { it.copy(groupByTag = on) }
                }
                suggestedTheme?.let { themeId ->
                    val themeName = themeNameRes(themeId)?.let { stringResource(it) } ?: themeId
                    AlertDialog(
                        onDismissRequest = { suggestedTheme = null },
                        title = { Text(stringResource(R.string.note_theme), Modifier.semantics { heading() }) },
                        text = { Text(stringResource(R.string.aspect_suggest_body, themeName)) },
                        confirmButton = {
                            TextButton(onClick = {
                                viewModel.updateSettings { it.copy(noteThemeId = themeId) }
                                suggestedTheme = null
                            }) { Text(stringResource(R.string.aspect_suggest_apply)) }
                        },
                        dismissButton = { TextButton(onClick = { suggestedTheme = null }) { Text(stringResource(R.string.aspect_suggest_keep)) } },
                    )
                }
                }

                if (show(SettingsSection.NOTES) && inTab(2)) {
                    Section(R.string.settings_notes)
                    NoteOrderSettings(settings, onChange = viewModel::updateSettings)
                    GroupLabel(stringResource(R.string.trash_days))
                    for (days in TRASH_OPTIONS) {
                        Choice(stringResource(R.string.trash_days_value, days), settings.trashDays == days) { viewModel.updateSettings { it.copy(trashDays = days) } }
                    }
                    HorizontalDivider(Modifier.padding(vertical = 12.dp))
                    GroupLabel(stringResource(R.string.keyboard_on_open))
                    Choice(stringResource(R.string.keyboard_never), settings.keyboardOnOpen == KeyboardOnOpen.NEVER) { viewModel.updateSettings { it.copy(keyboardOnOpen = KeyboardOnOpen.NEVER) } }
                    Choice(stringResource(R.string.keyboard_new_only), settings.keyboardOnOpen == KeyboardOnOpen.NEW_NOTES) { viewModel.updateSettings { it.copy(keyboardOnOpen = KeyboardOnOpen.NEW_NOTES) } }
                    Choice(stringResource(R.string.keyboard_always), settings.keyboardOnOpen == KeyboardOnOpen.ALWAYS) { viewModel.updateSettings { it.copy(keyboardOnOpen = KeyboardOnOpen.ALWAYS) } }
                    HorizontalDivider(Modifier.padding(vertical = 12.dp))
                    SwitchRow(stringResource(R.string.large_checkboxes), stringResource(R.string.large_checkboxes_hint), settings.largeCheckboxes) { on ->
                        viewModel.updateSettings { it.copy(largeCheckboxes = on) }
                    }
                    NoteFontSection(viewModel)
                    SwitchRow(stringResource(R.string.justify_text), stringResource(R.string.justify_text_hint), settings.justifyText) { on ->
                        viewModel.updateSettings { it.copy(justifyText = on) }
                    }
                    SwitchRow(stringResource(R.string.live_markdown), stringResource(R.string.live_markdown_hint), settings.liveMarkdown) { on ->
                        viewModel.updateSettings { it.copy(liveMarkdown = on) }
                    }
                    // The three switches for done tasks together under their own heading: «hide» used to be the last row of a long list and was hard
                    // to find. A note can override all of them from its menu («Done tasks: …»).
                    HorizontalDivider(Modifier.padding(vertical = 12.dp))
                    GroupLabel(stringResource(R.string.done_tasks_section))
                    SwitchRow(stringResource(R.string.reorder_on_check), stringResource(R.string.reorder_on_check_hint), settings.reorderOnCheck) { on ->
                        viewModel.updateSettings { it.copy(reorderOnCheck = on) }
                    }
                    SwitchRow(stringResource(R.string.hide_done_tasks), stringResource(R.string.hide_done_tasks_hint), settings.hideDoneTasks) { on ->
                        viewModel.updateSettings { it.copy(hideDoneTasks = on) }
                    }
                    if (settings.hideDoneTasks) {
                        GroupLabel(stringResource(R.string.hide_done_after))
                        DelayPicker(settings.hideDoneAfterMinutes) { minutes -> viewModel.updateSettings { it.copy(hideDoneAfterMinutes = minutes) } }
                    }
                    SwitchRow(stringResource(R.string.delete_done_tasks), stringResource(R.string.delete_done_tasks_hint), settings.deleteDoneTasks) { on ->
                        viewModel.updateSettings { it.copy(deleteDoneTasks = on) }
                    }
                    if (settings.deleteDoneTasks) {
                        GroupLabel(stringResource(R.string.delete_done_after))
                        DelayPicker(settings.deleteDoneAfterMinutes) { minutes -> viewModel.updateSettings { it.copy(deleteDoneAfterMinutes = minutes) } }
                    }
                }

                if (show(SettingsSection.NOTES) && inTab(3)) {
                    Section(R.string.settings_tab_colors)
                    GroupLabel(stringResource(R.string.note_theme))
                    for (theme in NoteThemes.builtIn) {
                        val name = themeNameRes(theme.id)?.let { stringResource(it) } ?: theme.name
                        // The colours of each theme in the tone new notes use: a name like «Meadow» says little by itself.
                        val colors = if (settings.darkNotes) theme.darkColors.ifEmpty { theme.lightColors } else theme.lightColors.ifEmpty { theme.darkColors }
                        Choice(name, settings.noteThemeId == theme.id, preview = { ThemeSwatches(colors) }) { viewModel.updateSettings { it.copy(noteThemeId = theme.id) } }
                    }
                    GroupLabel(stringResource(R.string.new_note_tone))
                    Choice(stringResource(R.string.tone_light), !settings.darkNotes) { viewModel.updateSettings { it.copy(darkNotes = false) } }
                    Choice(stringResource(R.string.tone_dark), settings.darkNotes) { viewModel.updateSettings { it.copy(darkNotes = true) } }
                    NoteColorRuleSettings(settings, onChange = viewModel::updateSettings, onApplyToExisting = viewModel::applyColorRuleToActive)
                }
                if (inTab(0)) {
                Section(R.string.settings_language)
                // A drop-down: nine radio rows took most of the General tab (Windows did the same).
                var languageOpen by remember { mutableStateOf(false) }
                val systemLabel = stringResource(R.string.language_system)
                val currentLanguage = if (settings.language.isEmpty()) systemLabel else Languages.all.firstOrNull { it.first == settings.language }?.second ?: systemLabel
                Box(Modifier.padding(horizontal = 16.dp)) {
                    OutlinedButton(onClick = { languageOpen = true }) {
                        Text(currentLanguage)
                        Icon(Icons.Filled.ArrowDropDown, contentDescription = null)
                    }
                    androidx.compose.material3.DropdownMenu(expanded = languageOpen, onDismissRequest = { languageOpen = false }) {
                        androidx.compose.material3.DropdownMenuItem(
                            text = { Text(systemLabel) }, onClick = { languageOpen = false; changeLanguage(viewModel, activity, "") },
                        )
                        for ((tag, name) in Languages.all) {
                            androidx.compose.material3.DropdownMenuItem(
                                text = { Text(name) }, onClick = { languageOpen = false; changeLanguage(viewModel, activity, tag) },
                            )
                        }
                    }
                }
                HorizontalDivider(Modifier.padding(vertical = 12.dp))
                if (tabs) SwitchRow(stringResource(R.string.settings_tabs_bottom), stringResource(R.string.settings_tabs_bottom_hint), settings.settingsTabsAtBottom) { on ->
                    viewModel.updateSettings { it.copy(settingsTabsAtBottom = on) }
                }
                if (tabs) SwitchRow(stringResource(R.string.compact_settings_tabs), stringResource(R.string.compact_settings_tabs_hint), settings.compactSettingsTabs) { on ->
                    viewModel.updateSettings { it.copy(compactSettingsTabs = on) }
                }
                SwitchRow(stringResource(R.string.check_updates), stringResource(R.string.check_updates_hint), settings.checkUpdates) { on ->
                    viewModel.updateSettings { it.copy(checkUpdates = on, dismissedUpdate = null) }
                    if (on) viewModel.checkForUpdates(versionName(activity))
                }
                // Una petición explícita: dice el resultado en la propia pantalla (la comprobación automática calla cuando no hay nada).
                var checking by remember { mutableStateOf(false) }
                var checkResult by remember { mutableStateOf<NotesViewModel.UpdateCheckResult?>(null) }
                val checkScope = rememberCoroutineScope()
                OutlinedButton(
                    onClick = {
                        checking = true; checkResult = null
                        checkScope.launch { checkResult = viewModel.checkForUpdatesNow(versionName(activity)); checking = false }
                    },
                    modifier = Modifier.padding(horizontal = 16.dp, vertical = 8.dp), enabled = !checking,
                ) { Text(stringResource(if (checking) R.string.update_checking else R.string.update_check_now)) }
                // The same pop-up as in the list, here too: the person who pressed the button is looking at this screen, not at the list.
                (checkResult as? NotesViewModel.UpdateCheckResult.Available)?.let { found ->
                    AlertDialog(
                        onDismissRequest = { checkResult = null },
                        title = { Text(stringResource(R.string.update_available, found.version), Modifier.semantics { heading() }) },
                        text = { Text(stringResource(R.string.update_dialog_body)) },
                        confirmButton = {
                            TextButton(onClick = {
                                checkResult = null
                                viewModel.updateSettings { it.copy(announcedUpdate = found.version) }
                                if (viewModel.canSelfUpdate) viewModel.startUpdate()
                                else activity?.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse(AndroidReleaseUpdate.PAGE + found.tag)))
                            }) { Text(stringResource(if (viewModel.canSelfUpdate) R.string.update_install else R.string.update_open)) }
                        },
                        dismissButton = { TextButton(onClick = { checkResult = null }) { Text(stringResource(R.string.update_dismiss)) } },
                    )
                }
                checkResult?.let { result ->
                    Text(
                        when (result) {
                            NotesViewModel.UpdateCheckResult.UpToDate -> stringResource(R.string.update_up_to_date)
                            is NotesViewModel.UpdateCheckResult.Available -> stringResource(R.string.update_available_now, result.version)
                            NotesViewModel.UpdateCheckResult.Failed -> stringResource(R.string.update_check_failed)
                        },
                        Modifier.padding(horizontal = 16.dp), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                }
                // El botón de modo no se esconde nunca: sin él no habría forma de volver al modo completo. Aplica al instante y no toca otros ajustes.
                Text(
                    stringResource(if (settings.simplifiedMode) R.string.interface_mode_hint_simple else R.string.interface_mode_hint_full),
                    Modifier.padding(horizontal = 16.dp), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
                OutlinedButton(onClick = { viewModel.updateSettings { it.copy(simplifiedMode = !it.simplifiedMode) } }, Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) {
                    Text(stringResource(if (settings.simplifiedMode) R.string.interface_mode_full else R.string.interface_mode_simplify))
                }
                if (show(SettingsSection.ABOUT)) {
                    // The news of the last two versions, on demand.
                    var showNews by remember { mutableStateOf(false) }
                    OutlinedButton(onClick = { showNews = true }, Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) { Text(stringResource(R.string.whatsnew_open)) }
                    // The welcome hints, again: they only showed once, on an empty first start, so a phone that got its notes by sync never saw them.
                    var showTips by remember { mutableStateOf(false) }
                    OutlinedButton(onClick = { showTips = true }, Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) { Text(stringResource(R.string.tips_open)) }
                    if (showTips) WelcomeDialog(onDismiss = { showTips = false }, withKeys = true)
                    if (showNews) {
                        val currentCode = WhatsNew.currentCode(androidx.compose.ui.platform.LocalContext.current)
                        WhatsNewDialog(WhatsNew.codes.filter { it <= currentCode }.sortedDescending().take(2), onDismiss = { showNews = false })
                    }
                    // The app's own mark and name, once, in the About section.
                    androidx.compose.foundation.layout.Row(Modifier.padding(16.dp), verticalAlignment = Alignment.CenterVertically) {
                        androidx.compose.foundation.Image(
                            androidx.compose.ui.res.painterResource(R.drawable.ic_aldune_symbol), contentDescription = null, Modifier.size(44.dp),
                        )
                        Column(Modifier.padding(start = 12.dp)) {
                            Text(stringResource(R.string.app_name), style = MaterialTheme.typography.titleMedium)
                            Text(
                                stringResource(R.string.about_version, versionName(activity)),
                                color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodyMedium,
                            )
                        }
                    }
                }
                }
            }
            if (atBottom) tabBar()
        }
    }
}

/**
 * La copia local: un .zip con una nota Markdown por nota (activas y archivadas), por el selector de documentos del sistema (sin permisos
 * nuevos: el usuario elige dónde se guarda). Las protegidas se dejan fuera y el resultado dice cuántas.
 */
@Composable
private fun BackupSection(viewModel: NotesViewModel) {
    val context = LocalContext.current
    val placeholder = stringResource(R.string.new_note_title)
    // The export messages are read here (configuration-aware) and formatted when the export ends.
    val omittedFileTpl = stringResource(R.string.export_all_omitted_file)
    val failedMsg = stringResource(R.string.export_all_failed)
    val emptyMsg = stringResource(R.string.export_all_empty)
    val doneSkippedTpl = stringResource(R.string.export_all_done_skipped)
    val doneTpl = stringResource(R.string.export_all_done)
    val exportFileName = stringResource(R.string.export_file_name)
    val launcher = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/zip")) { uri ->
        if (uri == null) return@rememberLauncherForActivityResult
        viewModel.exportAllTo(uri, placeholder) { count -> String.format(omittedFileTpl, count) }
    }
    val outcome by viewModel.exportOutcome.collectAsStateWithLifecycle()
    val message = outcome?.let { done ->
        val result = done.result
        when {
            result == null -> failedMsg
            result.exported == 0 && result.omittedProtected == 0 -> emptyMsg
            result.omittedProtected > 0 -> String.format(doneSkippedTpl, result.exported, result.omittedProtected)
            else -> String.format(doneTpl, result.exported)
        }
    }
    Section(R.string.backup_section)
    Text(
        stringResource(R.string.export_all_hint), Modifier.padding(horizontal = 16.dp),
        style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
    )
    OutlinedButton(
        onClick = { launcher.launch(exportFileName + ".zip") },
        Modifier.padding(horizontal = 16.dp, vertical = 8.dp),
    ) { Text(stringResource(R.string.export_all)) }
    OutlinedButton(
        onClick = { viewModel.openImport() },
        Modifier.padding(horizontal = 16.dp, vertical = 4.dp),
    ) { Text(stringResource(R.string.import_notes)) }
    ImportDialog(viewModel)
    // El resultado se anuncia solo (región viva): el selector de documentos se cierra y quien usa TalkBack no ve otra señal.
    message?.let {
        Text(
            it, Modifier.padding(horizontal = 16.dp).semantics { liveRegion = androidx.compose.ui.semantics.LiveRegionMode.Polite },
            style = MaterialTheme.typography.bodyMedium,
        )
    }
    HorizontalDivider(Modifier.padding(vertical = 12.dp))
    FullBackupSection(viewModel)
    HorizontalDivider(Modifier.padding(vertical = 12.dp))
    AutoExportSection(viewModel)
}

/**
 * Captura rápida (spec de F6 §2.2): la notificación fija y el mosaico. Activar la notificación en Android 13+ pide el permiso; si se deniega
 * (o las notificaciones de la app están bloqueadas) el interruptor se queda apagado y se explica, con un botón a los ajustes del sistema.
 */
@Composable
private fun CaptureSection(viewModel: NotesViewModel, notificationOn: Boolean) {
    val context = LocalContext.current
    var blocked by remember { mutableStateOf(false) }
    fun turnOn() {
        blocked = false
        viewModel.updateSettings { it.copy(captureNotification = true) }
        CaptureNotification.sync(context, true)
    }
    val permission = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
        if (granted && CaptureNotification.canPost(context)) turnOn() else blocked = true
    }

    Section(R.string.capture_section)
    SwitchRow(stringResource(R.string.capture_notification), stringResource(R.string.capture_notification_hint), notificationOn) { on ->
        when {
            !on -> {
                blocked = false
                viewModel.updateSettings { it.copy(captureNotification = false) }
                CaptureNotification.sync(context, false)
            }
            CaptureNotification.canPost(context) -> turnOn()
            // Sin permiso se pregunta; con el permiso pero las notificaciones bloqueadas en el sistema, solo se puede explicar.
            !CaptureNotification.hasPermission(context) -> permission.launch(Manifest.permission.POST_NOTIFICATIONS)
            else -> blocked = true
        }
    }
    if (blocked && !notificationOn) {
        Text(
            stringResource(R.string.capture_notification_denied), Modifier.padding(horizontal = 16.dp),
            style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error,
        )
        TextButton(
            onClick = {
                context.startActivity(
                    Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE, context.packageName),
                )
            },
            Modifier.padding(horizontal = 8.dp),
        ) { Text(stringResource(R.string.open_system_settings)) }
    }

    QuickListRow(viewModel, notificationOn)

    val widgetPreview by viewModel.settings.collectAsStateWithLifecycle()
    SwitchRow(stringResource(R.string.widget_preview), stringResource(R.string.widget_preview_hint), widgetPreview.widgetPreview) { on ->
        viewModel.updateSettings { it.copy(widgetPreview = on) }
    }
    SwitchRow(stringResource(R.string.widget_tasks), stringResource(R.string.widget_tasks_hint), widgetPreview.widgetTasks) { on ->
        viewModel.updateSettings { it.copy(widgetTasks = on) }
    }

    // Poner el widget sin ir al selector del lanzador: el sistema enseña su diálogo y el lanzador lo coloca. Si no lo admite, no se ofrece.
    val widgets = remember { AppWidgetManager.getInstance(context) }
    if (widgets.isRequestPinAppWidgetSupported) {
        Column(
            Modifier.fillMaxWidth().clickable { widgets.requestPinAppWidget(ComponentName(context, DockWidgetReceiver::class.java), null, null) }
                .padding(horizontal = 16.dp, vertical = 10.dp),
        ) {
            Text(stringResource(R.string.add_widget))
            Text(stringResource(R.string.add_widget_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }

    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
        TileRow(context)
    } else {
        Text(
            stringResource(R.string.add_tile_manual), Modifier.padding(horizontal = 16.dp, vertical = 8.dp),
            style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
        )
    }
}

/**
 * Recordatorios: «Hora exacta». Sin el permiso de alarmas exactas (API 31+) se manda al usuario a la pantalla del sistema y, al volver, se
 * activa si lo concedió; así el interruptor nunca queda encendido sin que la alarma pueda ser exacta.
 */
@Composable
private fun RemindersSection(viewModel: NotesViewModel, exactOn: Boolean) {
    val context = LocalContext.current
    var waiting by remember { mutableStateOf(false) }
    var exactDenied by remember { mutableStateOf(false) }
    // Read again on every return from the system screen, so the row disappears as soon as the restriction is lifted.
    var batteryRestricted by remember { mutableStateOf(isBatteryRestricted(context)) }
    fun apply(on: Boolean) {
        viewModel.updateSettings { it.copy(exactReminders = on) }
        viewModel.reconcileReminders()
    }
    LifecycleEventEffect(Lifecycle.Event.ON_RESUME) {
        batteryRestricted = isBatteryRestricted(context)
        if (waiting) {
            waiting = false
            if (ReminderScheduler.canScheduleExact(context)) { exactDenied = false; apply(true) } else exactDenied = true
        }
    }

    Section(R.string.reminders_section)
    val withTasks by viewModel.settings.collectAsStateWithLifecycle()
    SwitchRow(stringResource(R.string.reminder_includes_tasks), stringResource(R.string.reminder_includes_tasks_hint), withTasks.reminderIncludesTasks) { on ->
        viewModel.updateSettings { it.copy(reminderIncludesTasks = on) }
    }
    SwitchRow(stringResource(R.string.reminder_exact), stringResource(R.string.reminder_exact_hint), exactOn && ReminderScheduler.canScheduleExact(context)) { on ->
        when {
            !on -> apply(false)
            ReminderScheduler.canScheduleExact(context) -> apply(true)
            else -> {
                waiting = true
                context.startActivity(Intent(Settings.ACTION_REQUEST_SCHEDULE_EXACT_ALARM, Uri.parse("package:${context.packageName}")))
            }
        }
    }
    // The switch just stays off when Android says no: say why, and what it means for the reminders.
    if (exactDenied && !ReminderScheduler.canScheduleExact(context)) {
        Text(stringResource(R.string.exact_alarm_denied), Modifier.padding(horizontal = 16.dp), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
    if (batteryRestricted) {
        // The list of apps, not a direct "allow" prompt: the direct one needs REQUEST_IGNORE_BATTERY_OPTIMIZATIONS, which stores restrict, and the
        // user stays in charge of the choice. Phones with their own power manager (Xiaomi, Huawei...) have a second switch the user finds from there.
        Column(
            Modifier.fillMaxWidth()
                .clickable { runCatching { context.startActivity(Intent(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS)) } }
                .padding(horizontal = 16.dp, vertical = 10.dp),
        ) {
            Text(stringResource(R.string.reminder_battery))
            Text(stringResource(R.string.reminder_battery_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }
}

/** True while the system may put the app to sleep (the default). Reminders still work, but can come minutes late on some phones. */
private fun isBatteryRestricted(context: Context): Boolean =
    !context.getSystemService(PowerManager::class.java).isIgnoringBatteryOptimizations(context.packageName)

/**
 * La lista rápida: una nota a la que la notificación de captura añade artículos sin abrir la app. Hace falta la notificación activada
 * (es ahí donde vive el campo de respuesta). Solo se ofrecen notas activas y sin proteger.
 */
@Composable
private fun QuickListRow(viewModel: NotesViewModel, notificationOn: Boolean) {
    val context = LocalContext.current
    val settings by viewModel.settings.collectAsStateWithLifecycle()
    val state by viewModel.state.collectAsStateWithLifecycle()
    var picking by remember { mutableStateOf(false) }
    val candidates = (state as? UiState.Ready)?.items.orEmpty().filter { it.state == NoteState.ACTIVE && !it.isProtected }
    fun choose(item: NoteListItem?) {
        picking = false
        viewModel.updateSettings { it.copy(quickListId = item?.id, quickListTitle = item?.title.orEmpty()) }
        CaptureNotification.sync(context, notificationOn, item?.let { QuickList(it.id, it.title) })
    }
    Column(
        Modifier.fillMaxWidth().clickable(enabled = notificationOn) { picking = true }
            .padding(horizontal = 16.dp, vertical = 10.dp).alpha(if (notificationOn) 1f else 0.5f),
    ) {
        Text(stringResource(R.string.quick_list))
        val current = if (settings.quickListId == null) stringResource(R.string.quick_list_none) else settings.quickListTitle
        Text(if (notificationOn) current else stringResource(R.string.quick_list_needs_notification), style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.primary)
        Text(stringResource(R.string.quick_list_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
    if (picking) {
        AlertDialog(
            onDismissRequest = { picking = false },
            title = { Text(stringResource(R.string.quick_list_pick), Modifier.semantics { heading() }) },
            text = {
                Column(Modifier.verticalScroll(rememberScrollState())) {
                    for ((item, label) in listOf<Pair<NoteListItem?, String>>(null to stringResource(R.string.quick_list_none)) + candidates.map { it to it.title }) {
                        Row(
                            Modifier.fillMaxWidth().selectable(selected = settings.quickListId == item?.id, role = Role.RadioButton, onClick = { choose(item) }),
                            verticalAlignment = Alignment.CenterVertically,
                        ) {
                            RadioButton(selected = settings.quickListId == item?.id, onClick = null)
                            Text(label, Modifier.padding(start = 12.dp, top = 10.dp, bottom = 10.dp), maxLines = 1)
                        }
                    }
                }
            },
            confirmButton = { TextButton(onClick = { picking = false }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}

/** «Añadir el mosaico»: desde la 13 el sistema enseña su propio diálogo de confirmación; no hace falta ningún permiso. */
@RequiresApi(Build.VERSION_CODES.TIRAMISU)
@Composable
private fun TileRow(context: Context) {
    Column(
        Modifier.fillMaxWidth().clickable {
            context.getSystemService(StatusBarManager::class.java).requestAddTileService(
                ComponentName(context, NewNoteTileService::class.java), context.getString(R.string.new_note),
                Icon.createWithResource(context, R.drawable.ic_new_note), context.mainExecutor,
            ) { }
        }.padding(horizontal = 16.dp, vertical = 10.dp),
    ) {
        Text(stringResource(R.string.add_tile))
        Text(stringResource(R.string.add_tile_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
}

private fun changeLanguage(viewModel: NotesViewModel, activity: Activity?, tag: String) {
    viewModel.updateSettings { it.copy(language = tag) }
    // El idioma se aplica al crear la actividad (`attachBaseContext`): hay que recrearla para ver el cambio.
    activity?.recreate()
}

private fun versionName(activity: Activity?): String =
    runCatching { activity?.packageManager?.getPackageInfo(activity.packageName, 0)?.versionName }.getOrNull() ?: ""

/** Rótulo de un grupo de opciones dentro de una sección (p. ej. «Orden de la lista»): con aire por encima para que no quede pegado a la opción de arriba. */
@Composable
internal fun GroupLabel(text: String) {
    Text(text, Modifier.settingsTarget(text).padding(start = 16.dp, end = 16.dp, top = 16.dp, bottom = 2.dp), style = MaterialTheme.typography.labelLarge)
}

@Composable
internal fun Section(title: Int) {
    // heading(): TalkBack salta de bloque en bloque por las cabeceras en vez de recorrer los ajustes uno a uno.
    Text(
        stringResource(title), Modifier.settingsTarget(stringResource(title)).padding(start = 16.dp, end = 16.dp, top = 20.dp, bottom = 4.dp).semantics { heading() },
        style = MaterialTheme.typography.titleSmall, color = MaterialTheme.colorScheme.primary,
    )
}

@Composable
internal fun Choice(label: String, selected: Boolean, preview: (@Composable () -> Unit)? = null, onClick: () -> Unit) {
    Row(
        Modifier.fillMaxWidth().settingsTarget(label).selectable(selected = selected, role = Role.RadioButton, onClick = onClick).padding(horizontal = 16.dp, vertical = 2.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        RadioButton(selected = selected, onClick = null)
        // The end padding keeps a long label ("Telekom dunkel (Oszilloskop)") from touching the swatch.
        Text(label, Modifier.padding(start = 16.dp, end = if (preview != null) 12.dp else 0.dp).padding(vertical = 10.dp).weight(1f))
        preview?.invoke()
    }
}

/** The colours of a note theme as small dots. Decorative: the theme is already named by its row. */
@Composable
private fun ThemeSwatches(colors: List<String>) {
    Row(horizontalArrangement = Arrangement.spacedBy(3.dp)) {
        for (hex in colors) Box(Modifier.size(14.dp).clip(CircleShape).background(noteFace(hex)))
    }
}

/**
 * A free delay, as on Windows: a number and a unit (minutes, hours, days, weeks), stored as minutes (`DoneTaskDelay`). The field and the unit are
 * local state so that typing «24» in hours does not turn into «1 day» under the person's fingers; only a valid number (1 or more) is written back.
 */
@Composable
internal fun DelayPicker(minutes: Int, units: List<DoneTaskDelay.Unit> = DoneTaskDelay.Unit.entries, onChange: (Int) -> Unit) {
    // A delay that the offered units cannot show exactly (a minutes value in a hours-and-up picker) is shown rounded up to the smallest offered unit.
    val (initialValue, initialUnit) = remember {
        val (value, unit) = DoneTaskDelay.split(minutes)
        if (unit in units) value to unit else ((minutes + units.first().minutes - 1) / units.first().minutes).coerceAtLeast(1) to units.first()
    }
    var text by remember { mutableStateOf(initialValue.toString()) }
    var unit by remember { mutableStateOf(initialUnit) }
    var unitOpen by remember { mutableStateOf(false) }
    fun write(newText: String, newUnit: DoneTaskDelay.Unit) {
        val number = newText.toIntOrNull()
        if (number != null && number >= 1) onChange(DoneTaskDelay.toMinutes(number, newUnit))
    }
    Row(Modifier.padding(horizontal = 16.dp, vertical = 4.dp), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        androidx.compose.material3.OutlinedTextField(
            value = text,
            onValueChange = { new -> text = new.filter { it.isDigit() }.take(6); write(text, unit) },
            modifier = Modifier.widthIn(min = 96.dp, max = 120.dp),
            singleLine = true,
            keyboardOptions = androidx.compose.foundation.text.KeyboardOptions(keyboardType = androidx.compose.ui.text.input.KeyboardType.Number),
        )
        Box {
            OutlinedButton(onClick = { unitOpen = true }) {
                Text(stringResource(delayUnitLabel(unit)))
                Icon(Icons.Filled.ArrowDropDown, contentDescription = null)
            }
            androidx.compose.material3.DropdownMenu(expanded = unitOpen, onDismissRequest = { unitOpen = false }) {
                for (option in units) {
                    androidx.compose.material3.DropdownMenuItem(
                        text = { Text(stringResource(delayUnitLabel(option))) },
                        onClick = { unit = option; unitOpen = false; write(text, option) },
                    )
                }
            }
        }
    }
}

private fun delayUnitLabel(unit: DoneTaskDelay.Unit): Int = when (unit) {
    DoneTaskDelay.Unit.MINUTES -> R.string.delay_unit_minutes
    DoneTaskDelay.Unit.HOURS -> R.string.delay_unit_hours
    DoneTaskDelay.Unit.DAYS -> R.string.delay_unit_days
    DoneTaskDelay.Unit.WEEKS -> R.string.delay_unit_weeks
}

/**
 * Una miniatura del aspecto: el fondo, la superficie y el acento reales de su paleta. Con solo el nombre («Telecom Dark (oscilloscope)»,
 * «Phosphor (old monitor)») no se sabe qué se va a elegir. «Sistema» enseña las dos mitades, la clara y la oscura.
 */
@Composable
internal fun AspectPreview(mode: Int) {
    fun colorsOf(light: Boolean): Triple<Color, Color, Color> {
        val palette = AppPalette.forMode(mode, systemUsesLight = light, aspectColors = null)
        return Triple(paletteColor(palette.getValue("Ground")), paletteColor(palette.getValue("Surface")), paletteColor(palette.getValue("Accent")))
    }
    val (ground, surface, accent) = colorsOf(light = mode != AppPalette.DARK)
    val system = mode == AppPalette.SYSTEM
    Box(Modifier.size(width = 56.dp, height = 32.dp).clip(RoundedCornerShape(6.dp)).border(1.dp, MaterialTheme.colorScheme.outline, RoundedCornerShape(6.dp))) {
        Box(Modifier.fillMaxSize().background(ground))
        if (system) {
            val (darkGround, _, _) = colorsOf(light = false)
            Box(Modifier.size(28.dp, 32.dp).align(Alignment.CenterEnd).background(darkGround))
        }
        Box(Modifier.padding(start = 6.dp, top = 6.dp).size(28.dp, 8.dp).clip(RoundedCornerShape(2.dp)).background(surface))
        Box(Modifier.padding(start = 6.dp, top = 18.dp).size(14.dp, 8.dp).clip(RoundedCornerShape(2.dp)).background(accent))
    }
}

@Composable
internal fun SwitchRow(label: String, hint: String, checked: Boolean, enabled: Boolean = true, onChange: (Boolean) -> Unit) {
    Row(
        Modifier.fillMaxWidth().settingsTarget(label).toggleable(value = checked, enabled = enabled, role = Role.Switch, onValueChange = onChange).padding(horizontal = 16.dp, vertical = 8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        // El margen a la derecha: sin él, una descripción larga llega hasta el interruptor y se ve pegada a él.
        Column(Modifier.weight(1f).padding(end = 16.dp)) {
            Text(label, color = if (enabled) Color.Unspecified else MaterialTheme.colorScheme.onSurfaceVariant)
            if (hint.isNotEmpty()) Text(hint, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
        Switch(checked = checked, onCheckedChange = null, enabled = enabled)
    }
}
