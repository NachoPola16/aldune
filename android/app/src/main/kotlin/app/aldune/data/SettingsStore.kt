package app.aldune.data

import android.content.Context
import android.content.res.Configuration
import app.aldune.capture.QuickList
import app.aldune.domain.DoneTaskDelay
import app.aldune.domain.KeyboardOnOpen
import app.aldune.domain.SoundEvent
import app.aldune.domain.SoundSettings
import app.aldune.text.AppPalette
import app.aldune.text.AspectColorsJson
import app.aldune.text.AspectSkin
import app.aldune.text.NoteDisplayColor
import app.aldune.text.NoteThemes
import java.util.Locale

/**
 * Ajustes de la app (spec de Android §2.6, los de F4). Sin migración: un campo que falta toma su valor por defecto, que es el de Windows
 * cuando existe el equivalente (papelera 30 días, «reordenar al marcar» apagado).
 */
data class AppSettings(
    /** Los números de `AppearanceMode`: Oscuro 0, Claro 1, Sistema 2, Pastel 3, Medianoche 4, XP claro 5, XP oscuro 6, Telecom claro 7, Telecom oscuro 8, Bash 9, Fósforo 10. */
    val appearance: Int = AppPalette.ALDUNE,
    /** Los colores que el usuario eligió para cada aspecto retro (id de aspecto → id de hueco → `#RRGGBB`); vacío = los de fábrica. */
    val aspectColors: Map<String, Map<String, String>> = emptyMap(),
    /** Etiqueta de idioma (`en`, `es`, `de`, `fr`, `pt-BR`); vacío = el del sistema. */
    val language: String = "",
    val trashDays: Int = 30,
    val reorderOnCheck: Boolean = false,
    /** Casillas de tarea un 25 % mayores (fuente AlduneCheckLarge). Solo cambia cómo se dibujan. En una instalación nueva viene activado (ver `load`). */
    val largeCheckboxes: Boolean = false,
    /** The note text font (`NoteFonts`: system 0, serif 1, easy to read 2, monospace 3, imported 5). Local to the device, never synced or exported. */
    val noteFont: Int = 0,
    /** The family name of the imported font, shown in Settings. */
    val noteFontName: String? = null,
    /** File name (no folder) of the imported font inside `filesDir/fonts`. */
    val noteFontFile: String? = null,
    /** Running text justified to both edges, with words split at syllables (the system's hyphenation dictionary). Off by default; editor only. */
    val justifyText: Boolean = false,
    /** Bold, italic, headings, code and links drawn as Markdown while editing; the text itself is never changed. On by default. */
    val liveMarkdown: Boolean = true,
    /** The note editor uses the app's own background even when the notes are filled with their colour in the list. */
    val plainEditor: Boolean = false,
    /** Tono de las notas nuevas: claros (por defecto, como Windows) u oscuros. */
    val darkNotes: Boolean = false,
    /** Tema de las notas nuevas y de la hoja de color (`ActiveThemeId` de Windows). Un id que no existe se resuelve a Clásico. */
    val noteThemeId: String = NoteThemes.CLASSIC_ID,
    /** La notificación fija «Nota nueva» (spec de F6 §2.2). Apagada por defecto. */
    val captureNotification: Boolean = false,
    /** El widget enseña también una vista previa del texto, no solo el título (spec de F6 §2.3). Apagado: el texto llega al lanzador. */
    val widgetPreview: Boolean = false,
    /** Las primeras tareas pendientes de cada lista en el widget, con su casilla para marcarla desde ahí. */
    val widgetTasks: Boolean = true,
    /** Recordatorios a la hora exacta, si el sistema concede el permiso (spec madre §2.9). Apagado: alarma no exacta. */
    val exactReminders: Boolean = false,
    /** «Mismo color en todas las notas»: `#RRGGBB` o `null` (apagado). Solo cambia cómo se ven; cada nota conserva el suyo. */
    val uniformNoteColor: String? = null,
    /** Color de la nota como fondo de toda la tarjeta (como en Windows) o solo como tira lateral; `null` = lo que decida el aspecto (`AspectSkin`). */
    val fillNoteColor: Boolean? = null,
    /** Esquinas rectas; `null` = lo que decida el aspecto (`AspectSkin`). Se vuelve a `null` al cambiar de aspecto, como en Windows. */
    val squareCorners: Boolean? = null,
    /** Señal de sincronización en cada nota; `null` = lo que decida el aspecto. */
    val showSyncSignal: Boolean? = null,
    /** Forma del botón de nota nueva (el «+» de la app y los widgets): 0 como las esquinas de las notas (por defecto), 1 redondeado, 2 recto. */
    val newButtonShape: Int = 0,
    /** Mirar en GitHub, como mucho una vez al día, si hay una versión nueva de Android y avisarlo en la lista. */
    val checkUpdates: Boolean = true,
    /** Cuándo fue la última consulta (ms desde 1970) y la versión de la que el usuario ya descartó el aviso. */
    val lastUpdateCheck: Long = 0L,
    val dismissedUpdate: String? = null,
    /** El tag de la versión más nueva vista en la última consulta (así el aviso sobrevive entre arranques sin volver a consultar). */
    val knownUpdate: String? = null,
    /** The version whose pop-up was already shown: the pop-up appears once per version (the banner in the list stays). */
    val announcedUpdate: String? = null,
    /** Orden de la lista: los números de `NoteListOrder` (mazo 0, recientes 1, antiguas 2, título 3). Solo en el mazo se puede arrastrar. */
    val listOrder: Int = 0,
    /** Regla de color de las notas nuevas: los números de `NoteColorAssignment` (rotar evitando vecinas 0, rotar 1, más distinto 2, fijo 3). */
    val colorRule: Int = 0,
    /** Color de la regla «fijo»; `null` = el primero del tono pedido. */
    val fixedNoteColor: String? = null,
    /** El aviso de un recordatorio enseña las tareas que faltan (Windows: `ReminderIncludesTasks`, por defecto sí). */
    val reminderIncludesTasks: Boolean = true,
    /** Sincronizar también en segundo plano (el trabajo periódico de WorkManager). Apagado: solo al abrir, al editar y a mano. */
    val syncInBackground: Boolean = true,
    /** Esconder en el editor las tareas hechas pasado un plazo (`HiddenTasks`). El texto no cambia: se pueden volver a enseñar. */
    val hideDoneTasks: Boolean = false,
    /**
     * Quitar del texto las tareas hechas pasado un plazo (`HiddenTasks.removeOverdue`). Apagado de fábrica: es una edición automática del texto
     * de la nota y la sync la lleva a los demás dispositivos. Actúa al abrir la nota (y mientras está abierta), no en segundo plano.
     */
    val deleteDoneTasks: Boolean = false,
    /** Minutos que una tarea hecha se queda en el texto antes de borrarse (`DoneTaskDelay`). Por defecto una semana. */
    val deleteDoneAfterMinutes: Int = 7 * 24 * 60,
    /** Orden propio de las etiquetas (codificado con `TagOrder.encode`); vacío = alfabético. Local: no viaja por la sync. */
    val tagOrder: String = "",
    /** El color que cada etiqueta da a sus notas (`TagColors.encode`). Local: no viaja por la sync; lo que viaja es el color de cada nota. */
    val tagColors: String = "",
    /** The tags that exist (`TagOrder.encode`), so one that loses its last note stays (empty) until it is deleted. Local, like on Windows, where tags are a table of their own. */
    val knownTags: String = "",
    /** The tag groups folded in the grouped list (`CollapsedGroups.encode`), kept between runs. Local: it is how this device shows the list. */
    val collapsedGroups: String = "",
    /** «#» delante de las etiquetas (por defecto sí, como en Windows); apagado, un icono pequeño de etiqueta. */
    val showTagHash: Boolean = true,
    /** Settings tabs as one row of emoji (the name of the open one is the heading below) instead of the grid of named chips. Android only; off by default. */
    val compactSettingsTabs: Boolean = false,
    /** The settings tabs at the bottom of the screen (thumb reach) instead of under the title. Android only; off by default. */
    val settingsTabsAtBottom: Boolean = false,
    /** «Todas las notas» repartida en secciones plegables por etiqueta. Solo Android; apagado por defecto. */
    val groupByTag: Boolean = false,
    /** Cuándo se abre el teclado solo al abrir una nota (`KeyboardOnOpen`): 0 nunca, 1 solo en las nuevas (por defecto), 2 siempre. */
    val keyboardOnOpen: Int = KeyboardOnOpen.DEFAULT,
    /** Horas que una tarea hecha sigue a la vista antes de esconderse. */
    val hideDoneAfterMinutes: Int = 24 * 60,
    /** La bienvenida de la primera vez ya se enseñó (o no hacía falta: ya había notas). */
    val welcomeSeen: Boolean = false,
    /** El `versionCode` cuyas novedades ya se enseñaron (0 = nunca guardado). Local. */
    val lastSeenVersionCode: Int = 0,
    /** El aviso de «sin sincronización no hay copia» de la lista se descartó (no vuelve a salir). */
    val backupNoticeDismissed: Boolean = false,
    /** La nota elegida como lista rápida (se le añaden artículos desde la notificación de captura); `null` = ninguna. */
    val quickListId: String? = null,
    /** El título que tenía esa nota la última vez que se vio: es lo que enseña la notificación sin abrir la base. */
    val quickListTitle: String = "",
    /** Modo simplificado: Ajustes enseña solo lo esencial (ver `SettingsSections`). Los demás ajustes no cambian al activarlo. */
    val simplifiedMode: Boolean = false,
    /** Los sonidos de la app (papel y pluma): mismo interruptor, volumen y claves que en Windows. Apagado de fábrica. */
    val sounds: SoundSettings = SoundSettings(),
    /** Copia automática de las notas en una carpeta (spec de la fase 4). Apagada de fábrica. La carpeta es un `content://` del selector del sistema, con permiso persistente. */
    val autoExportEnabled: Boolean = false,
    val autoExportUri: String? = null,
    /** Incluir también las archivadas (en `archivadas/`). */
    val autoExportArchived: Boolean = true,
) {
    val quickList: QuickList? get() = quickListId?.let { QuickList(it, quickListTitle) }
    val colorFill: Boolean get() = if (AspectSkin.colorLocked(appearance)) false else fillNoteColor ?: AspectSkin.colorFill(appearance)
    val cornersSquare: Boolean get() = squareCorners ?: AspectSkin.squareCorners(appearance)
    val syncSignalVisible: Boolean get() = showSyncSignal ?: AspectSkin.syncSignal(appearance)
    val newButtonSquare: Boolean get() = when (newButtonShape) { 1 -> false; 2 -> true; else -> cornersSquare }
}

object Languages {
    /** Idiomas de la interfaz y cómo se llama cada uno en su propio idioma (no se traduce: así se reconoce en cualquier idioma). */
    val all: List<Pair<String, String>> = listOf(
        "en" to "English", "es" to "Español", "de" to "Deutsch", "fr" to "Français", "it" to "Italiano", "pt-BR" to "Português (Brasil)", "ja" to "日本語", "zh-CN" to "简体中文",
    )

    fun locale(tag: String): Locale? = if (tag.isEmpty()) null else Locale.forLanguageTag(tag)

    /** El contexto con el idioma elegido; sin elección, el mismo. Se aplica en `attachBaseContext`, antes de que exista ninguna pantalla. */
    fun wrap(base: Context, tag: String): Context {
        val locale = locale(tag) ?: return base
        val config = Configuration(base.resources.configuration)
        config.setLocale(locale)
        return base.createConfigurationContext(config)
    }
}

class SettingsStore(context: Context) {
    private val prefs = context.applicationContext.getSharedPreferences(FILE, Context.MODE_PRIVATE)

    /**
     * Where the list was left: the state tab (Notes / Archived / Trash) and the tag. The tag is kept for good; the tab only for
     * [VIEW_MEMORY_MS], so that coming back after a while starts at the notes and not in the trash, while leaving for a minute and returning
     * (to copy something, say) finds the list as it was. Kept apart from [AppSettings]: it is state, not a setting, and never syncs.
     */
    fun saveView(filter: Int, tag: String?, now: Long = System.currentTimeMillis()) {
        prefs.edit().putInt(VIEW_FILTER, filter).putLong(VIEW_FILTER_AT, now).putString(VIEW_TAG, tag).apply()
    }

    /** The saved tab (its ordinal) if it is recent enough, else 0 (Notes), and the saved tag. */
    fun loadView(now: Long = System.currentTimeMillis()): Pair<Int, String?> {
        val filter = if (now - prefs.getLong(VIEW_FILTER_AT, 0L) < VIEW_MEMORY_MS) prefs.getInt(VIEW_FILTER, 0) else 0
        return filter to prefs.getString(VIEW_TAG, null)
    }

    fun load(): AppSettings {
        val d = AppSettings()
        return AppSettings(
            appearance = prefs.getInt(APPEARANCE, d.appearance).takeIf { it in AppPalette.DARK..AppPalette.ALDUNE } ?: d.appearance,
            aspectColors = AspectColorsJson.parse(prefs.getString(ASPECT_COLORS, null)),
            language = prefs.getString(LANGUAGE, d.language).takeIf { tag -> tag == "" || Languages.all.any { it.first == tag } } ?: d.language,
            trashDays = prefs.getInt(TRASH_DAYS, d.trashDays).coerceIn(1, 365),
            reorderOnCheck = prefs.getBoolean(REORDER_ON_CHECK, d.reorderOnCheck),
            // En un móvil táctil las casillas grandes son lo cómodo: una instalación nueva (sin ningún ajuste guardado) las trae activadas. Quien ya
            // tenía la app sin ese ajuste conserva lo que veía (apagado); `save` escribe el valor y, desde entonces, manda lo guardado.
            plainEditor = prefs.getBoolean(PLAIN_EDITOR, false),
            liveMarkdown = prefs.getBoolean(LIVE_MARKDOWN, true),
            largeCheckboxes = if (prefs.contains(LARGE_CHECKBOXES)) prefs.getBoolean(LARGE_CHECKBOXES, false) else prefs.all.isEmpty(),
            justifyText = prefs.getBoolean(JUSTIFY_TEXT, d.justifyText),
            noteFont = prefs.getInt(NOTE_FONT, 0),
            noteFontName = prefs.getString(NOTE_FONT_NAME, null),
            noteFontFile = prefs.getString(NOTE_FONT_FILE, null),
            darkNotes = prefs.getBoolean(DARK_NOTES, d.darkNotes),
            noteThemeId = prefs.getString(NOTE_THEME_ID, d.noteThemeId) ?: d.noteThemeId,
            captureNotification = prefs.getBoolean(CAPTURE_NOTIFICATION, d.captureNotification),
            widgetPreview = prefs.getBoolean(WIDGET_PREVIEW, d.widgetPreview),
            widgetTasks = prefs.getBoolean(WIDGET_TASKS, d.widgetTasks),
            exactReminders = prefs.getBoolean(EXACT_REMINDERS, d.exactReminders),
            uniformNoteColor = prefs.getString(UNIFORM_NOTE_COLOR, null)?.takeIf { NoteDisplayColor.isActive(it) },
            fillNoteColor = nullableBoolean(FILL_NOTE_COLOR),
            squareCorners = nullableBoolean(SQUARE_CORNERS),
            showSyncSignal = nullableBoolean(SHOW_SYNC_SIGNAL),
            newButtonShape = prefs.getInt(NEW_BUTTON_SHAPE, d.newButtonShape).takeIf { it in 0..2 } ?: d.newButtonShape,
            checkUpdates = prefs.getBoolean(CHECK_UPDATES, d.checkUpdates),
            lastUpdateCheck = prefs.getLong(LAST_UPDATE_CHECK, d.lastUpdateCheck),
            dismissedUpdate = prefs.getString(DISMISSED_UPDATE, null),
            knownUpdate = prefs.getString(KNOWN_UPDATE, null),
            announcedUpdate = prefs.getString(ANNOUNCED_UPDATE, null),
            listOrder = prefs.getInt(LIST_ORDER, d.listOrder).takeIf { it in 0..3 } ?: d.listOrder,
            colorRule = prefs.getInt(COLOR_RULE, d.colorRule).takeIf { it in 0..3 } ?: d.colorRule,
            fixedNoteColor = prefs.getString(FIXED_NOTE_COLOR, null)?.takeIf { NoteDisplayColor.isActive(it) },
            reminderIncludesTasks = prefs.getBoolean(REMINDER_INCLUDES_TASKS, d.reminderIncludesTasks),
            syncInBackground = prefs.getBoolean(SYNC_IN_BACKGROUND, d.syncInBackground),
            hideDoneTasks = prefs.getBoolean(HIDE_DONE_TASKS, d.hideDoneTasks),
            deleteDoneTasks = prefs.getBoolean(DELETE_DONE_TASKS, d.deleteDoneTasks),
            deleteDoneAfterMinutes = DoneTaskDelay.clamp(prefs.getInt(DELETE_DONE_AFTER_MINUTES, d.deleteDoneAfterMinutes)),
            tagOrder = prefs.getString(TAG_ORDER, d.tagOrder) ?: d.tagOrder,
            tagColors = prefs.getString(TAG_COLORS, d.tagColors) ?: d.tagColors,
            knownTags = prefs.getString(KNOWN_TAGS, d.knownTags) ?: d.knownTags,
            collapsedGroups = prefs.getString(COLLAPSED_GROUPS, d.collapsedGroups) ?: d.collapsedGroups,
            showTagHash = prefs.getBoolean(SHOW_TAG_HASH, d.showTagHash),
            compactSettingsTabs = prefs.getBoolean(COMPACT_SETTINGS_TABS, d.compactSettingsTabs),
            settingsTabsAtBottom = prefs.getBoolean(SETTINGS_TABS_AT_BOTTOM, d.settingsTabsAtBottom),
            groupByTag = prefs.getBoolean(GROUP_BY_TAG, d.groupByTag),
            keyboardOnOpen = KeyboardOnOpen.fromStored(
                if (prefs.contains(KEYBOARD_ON_OPEN)) prefs.getInt(KEYBOARD_ON_OPEN, d.keyboardOnOpen) else null,
                prefs.getBoolean(KEYBOARD_MIGRATED, false),
            ),
            // Earlier builds stored hours: read them as minutes until the new key has been written once.
            hideDoneAfterMinutes = DoneTaskDelay.clamp(
                if (prefs.contains(HIDE_DONE_AFTER_MINUTES)) prefs.getInt(HIDE_DONE_AFTER_MINUTES, d.hideDoneAfterMinutes)
                else if (prefs.contains(HIDE_DONE_AFTER_HOURS)) DoneTaskDelay.fromLegacyHours(prefs.getInt(HIDE_DONE_AFTER_HOURS, 24))
                else d.hideDoneAfterMinutes,
            ),
            welcomeSeen = prefs.getBoolean(WELCOME_SEEN, d.welcomeSeen),
            lastSeenVersionCode = prefs.getInt(LAST_SEEN_VERSION_CODE, d.lastSeenVersionCode),
            backupNoticeDismissed = prefs.getBoolean(BACKUP_NOTICE_DISMISSED, d.backupNoticeDismissed),
            quickListId = prefs.getString(QUICK_LIST_ID, null),
            quickListTitle = prefs.getString(QUICK_LIST_TITLE, d.quickListTitle) ?: d.quickListTitle,
            simplifiedMode = prefs.getBoolean(SIMPLIFIED_MODE, d.simplifiedMode),
            autoExportEnabled = prefs.getBoolean(AUTO_EXPORT_ENABLED, d.autoExportEnabled),
            autoExportUri = prefs.getString(AUTO_EXPORT_URI, null),
            autoExportArchived = prefs.getBoolean(AUTO_EXPORT_ARCHIVED, d.autoExportArchived),
            sounds = SoundSettings(
                enabled = prefs.getBoolean(SOUNDS_ENABLED, false),
                volume = prefs.getInt(SOUND_VOLUME, 100).coerceIn(0, 100),
                choices = SoundEvent.entries.mapNotNull { e -> if (prefs.contains(SOUND_PREFIX + e.id)) e.id to prefs.getInt(SOUND_PREFIX + e.id, 0) else null }.toMap(),
            ),
        )
    }

    /**
     * The preferences that travel in a backup (`BackupArchive`): how the app looks and behaves. Left out on purpose: language (applying it
     * needs a restart of the activity), everything that is bound to this phone or to a permission (the capture notification, exact alarms,
     * the auto-export folder and its grant, the quick list, update-check state, the welcome flags) and the view state. No secret lives in
     * these preferences; sync keys are in the vault, not here.
     */
    fun backupValues(): Map<String, Any> {
        val out = LinkedHashMap<String, Any>()
        for ((key, value) in prefs.all) {
            val kind = portableKind(key) ?: continue
            when {
                kind == 'i' && value is Int -> out[key] = value
                kind == 'b' && value is Boolean -> out[key] = value
                kind == 's' && value is String -> out[key] = value
            }
        }
        return out
    }

    /**
     * Writes back what [backupValues] produced. A key that is not portable, or whose value has the wrong kind (a hand-edited or newer file), is
     * ignored; `load()` then clamps ranges as it always does. Keys the backup does not mention keep their current value.
     */
    fun restoreBackupValues(values: Map<String, Any>) {
        val editor = prefs.edit()
        for ((key, value) in values) {
            when (portableKind(key)) {
                'i' -> if (value is Int) editor.putInt(key, value)
                'b' -> if (value is Boolean) editor.putBoolean(key, value)
                's' -> if (value is String) editor.putString(key, value)
                else -> {}
            }
        }
        editor.apply()
    }

    private fun portableKind(key: String): Char? = if (key.startsWith(SOUND_PREFIX)) 'i' else PORTABLE[key]

    private fun nullableBoolean(key: String): Boolean? = if (prefs.contains(key)) prefs.getBoolean(key, false) else null

    fun save(settings: AppSettings) {
        prefs.edit()
            .putInt(APPEARANCE, settings.appearance)
            .putString(ASPECT_COLORS, AspectColorsJson.write(settings.aspectColors))
            .putString(LANGUAGE, settings.language)
            .putInt(TRASH_DAYS, settings.trashDays)
            .putBoolean(REORDER_ON_CHECK, settings.reorderOnCheck)
            .putBoolean(LARGE_CHECKBOXES, settings.largeCheckboxes)
            .putBoolean(JUSTIFY_TEXT, settings.justifyText)
            .putInt(NOTE_FONT, settings.noteFont)
            .putString(NOTE_FONT_NAME, settings.noteFontName)
            .putString(NOTE_FONT_FILE, settings.noteFontFile)
            .putBoolean(PLAIN_EDITOR, settings.plainEditor)
            .putBoolean(LIVE_MARKDOWN, settings.liveMarkdown)
            .putBoolean(DARK_NOTES, settings.darkNotes)
            .putString(NOTE_THEME_ID, settings.noteThemeId)
            .putBoolean(CAPTURE_NOTIFICATION, settings.captureNotification)
            .putBoolean(WIDGET_PREVIEW, settings.widgetPreview)
            .putBoolean(WIDGET_TASKS, settings.widgetTasks)
            .putBoolean(EXACT_REMINDERS, settings.exactReminders)
            .putOrRemove(UNIFORM_NOTE_COLOR, settings.uniformNoteColor)
            .putOrRemove(FILL_NOTE_COLOR, settings.fillNoteColor)
            .putOrRemove(SQUARE_CORNERS, settings.squareCorners)
            .putOrRemove(SHOW_SYNC_SIGNAL, settings.showSyncSignal)
            .putInt(NEW_BUTTON_SHAPE, settings.newButtonShape)
            .putBoolean(CHECK_UPDATES, settings.checkUpdates)
            .putLong(LAST_UPDATE_CHECK, settings.lastUpdateCheck)
            .putOrRemove(DISMISSED_UPDATE, settings.dismissedUpdate)
            .putOrRemove(KNOWN_UPDATE, settings.knownUpdate)
            .putOrRemove(ANNOUNCED_UPDATE, settings.announcedUpdate)
            .putInt(LIST_ORDER, settings.listOrder)
            .putInt(COLOR_RULE, settings.colorRule)
            .putOrRemove(FIXED_NOTE_COLOR, settings.fixedNoteColor)
            .putBoolean(REMINDER_INCLUDES_TASKS, settings.reminderIncludesTasks)
            .putBoolean(SYNC_IN_BACKGROUND, settings.syncInBackground)
            .putBoolean(HIDE_DONE_TASKS, settings.hideDoneTasks)
            .putBoolean(DELETE_DONE_TASKS, settings.deleteDoneTasks)
            .putInt(DELETE_DONE_AFTER_MINUTES, settings.deleteDoneAfterMinutes)
            .putString(TAG_ORDER, settings.tagOrder)
            .putString(TAG_COLORS, settings.tagColors)
            .putString(KNOWN_TAGS, settings.knownTags)
            .putString(COLLAPSED_GROUPS, settings.collapsedGroups)
            .putBoolean(SHOW_TAG_HASH, settings.showTagHash)
            .putBoolean(COMPACT_SETTINGS_TABS, settings.compactSettingsTabs)
            .putBoolean(SETTINGS_TABS_AT_BOTTOM, settings.settingsTabsAtBottom)
            .putBoolean(GROUP_BY_TAG, settings.groupByTag)
            .putInt(KEYBOARD_ON_OPEN, settings.keyboardOnOpen)
            .putBoolean(KEYBOARD_MIGRATED, true)
            .putInt(HIDE_DONE_AFTER_MINUTES, settings.hideDoneAfterMinutes)
            .putBoolean(WELCOME_SEEN, settings.welcomeSeen)
            .putInt(LAST_SEEN_VERSION_CODE, settings.lastSeenVersionCode)
            .putBoolean(BACKUP_NOTICE_DISMISSED, settings.backupNoticeDismissed)
            .putOrRemove(QUICK_LIST_ID, settings.quickListId)
            .putString(QUICK_LIST_TITLE, settings.quickListTitle)
            .putBoolean(SIMPLIFIED_MODE, settings.simplifiedMode)
            .putBoolean(AUTO_EXPORT_ENABLED, settings.autoExportEnabled)
            .putOrRemove(AUTO_EXPORT_URI, settings.autoExportUri)
            .putBoolean(AUTO_EXPORT_ARCHIVED, settings.autoExportArchived)
            .putBoolean(SOUNDS_ENABLED, settings.sounds.enabled)
            .putInt(SOUND_VOLUME, settings.sounds.volume)
            .also { editor -> for (e in SoundEvent.entries) settings.sounds.choices[e.id]?.let { editor.putInt(SOUND_PREFIX + e.id, it) } ?: editor.remove(SOUND_PREFIX + e.id) }
            .apply() // apply ya deja el valor visible en este proceso: el `recreate()` del cambio de idioma lo lee al instante.
    }

    private fun android.content.SharedPreferences.Editor.putOrRemove(key: String, value: String?) = if (value == null) remove(key) else putString(key, value)

    private fun android.content.SharedPreferences.Editor.putOrRemove(key: String, value: Boolean?) = if (value == null) remove(key) else putBoolean(key, value)

    private companion object {
        const val FILE = "settings"
        /** Portable preference keys and the kind of value each holds: i = Int, b = Boolean, s = String (see [backupValues]). */
        val PORTABLE: Map<String, Char> = mapOf(
            APPEARANCE to 'i', TRASH_DAYS to 'i', NEW_BUTTON_SHAPE to 'i', LIST_ORDER to 'i', COLOR_RULE to 'i', KEYBOARD_ON_OPEN to 'i',
            // The hours key is kept so a backup made by an earlier build still restores its hide delay (read as hours when no minutes key exists).
            HIDE_DONE_AFTER_HOURS to 'i', HIDE_DONE_AFTER_MINUTES to 'i', DELETE_DONE_AFTER_MINUTES to 'i', SOUND_VOLUME to 'i',
            REORDER_ON_CHECK to 'b', LARGE_CHECKBOXES to 'b', JUSTIFY_TEXT to 'b', PLAIN_EDITOR to 'b', DARK_NOTES to 'b', WIDGET_PREVIEW to 'b', WIDGET_TASKS to 'b',
            FILL_NOTE_COLOR to 'b', SQUARE_CORNERS to 'b', SHOW_SYNC_SIGNAL to 'b', REMINDER_INCLUDES_TASKS to 'b', SYNC_IN_BACKGROUND to 'b',
            HIDE_DONE_TASKS to 'b', DELETE_DONE_TASKS to 'b', SHOW_TAG_HASH to 'b', COMPACT_SETTINGS_TABS to 'b', SETTINGS_TABS_AT_BOTTOM to 'b', GROUP_BY_TAG to 'b',
            SIMPLIFIED_MODE to 'b', SOUNDS_ENABLED to 'b', CHECK_UPDATES to 'b',
            ASPECT_COLORS to 's', NOTE_THEME_ID to 's', UNIFORM_NOTE_COLOR to 's', FIXED_NOTE_COLOR to 's', TAG_ORDER to 's', TAG_COLORS to 's',
            KNOWN_TAGS to 's',
        )
        const val WELCOME_SEEN = "welcomeSeen"
        const val LAST_SEEN_VERSION_CODE = "lastSeenVersionCode"
        const val BACKUP_NOTICE_DISMISSED = "backupNoticeDismissed"
        const val QUICK_LIST_ID = "quickListId"
        const val QUICK_LIST_TITLE = "quickListTitle"
        const val SIMPLIFIED_MODE = "simplifiedMode"
        const val SOUNDS_ENABLED = "soundsEnabled"
        const val AUTO_EXPORT_ENABLED = "autoExportEnabled"
        const val AUTO_EXPORT_URI = "autoExportUri"
        const val AUTO_EXPORT_ARCHIVED = "autoExportArchived"
        const val SOUND_VOLUME = "soundVolume"
        const val SOUND_PREFIX = "sound_"
        const val APPEARANCE = "appearance"
        const val ASPECT_COLORS = "aspectColors"
        const val LANGUAGE = "language"
        const val TRASH_DAYS = "trashDays"
        const val REORDER_ON_CHECK = "reorderOnCheck"
        const val LARGE_CHECKBOXES = "largeCheckboxes"
        const val NOTE_FONT = "noteFont"
        const val NOTE_FONT_NAME = "noteFontName"
        const val NOTE_FONT_FILE = "noteFontFile"
        const val JUSTIFY_TEXT = "justifyText"
        const val PLAIN_EDITOR = "plainEditor"
        const val LIVE_MARKDOWN = "liveMarkdown"
        const val DARK_NOTES = "darkNotes"
        const val NOTE_THEME_ID = "noteThemeId"
        const val CAPTURE_NOTIFICATION = "captureNotification"
        const val WIDGET_PREVIEW = "widgetPreview"
        const val WIDGET_TASKS = "widgetTasks"
        const val EXACT_REMINDERS = "exactReminders"
        const val UNIFORM_NOTE_COLOR = "uniformNoteColor"
        const val FILL_NOTE_COLOR = "fillNoteColor"
        const val SQUARE_CORNERS = "squareCorners"
        const val SHOW_SYNC_SIGNAL = "showSyncSignal"
        const val NEW_BUTTON_SHAPE = "newButtonShape"
        const val CHECK_UPDATES = "checkUpdates"
        const val LAST_UPDATE_CHECK = "lastUpdateCheck"
        const val DISMISSED_UPDATE = "dismissedUpdate"
        const val KNOWN_UPDATE = "knownUpdate"
        const val ANNOUNCED_UPDATE = "announcedUpdate"
        const val LIST_ORDER = "listOrder"
        const val COLOR_RULE = "colorRule"
        const val FIXED_NOTE_COLOR = "fixedNoteColor"
        const val REMINDER_INCLUDES_TASKS = "reminderIncludesTasks"
        const val SYNC_IN_BACKGROUND = "syncInBackground"
        const val HIDE_DONE_TASKS = "hideDoneTasks"
        const val DELETE_DONE_TASKS = "deleteDoneTasks"
        const val DELETE_DONE_AFTER_MINUTES = "deleteDoneAfterMinutes"
        const val TAG_ORDER = "tagOrder"
        const val TAG_COLORS = "tagColors"
        const val KNOWN_TAGS = "knownTags"
        const val COLLAPSED_GROUPS = "collapsedGroups"
        const val VIEW_FILTER = "viewFilter"
        const val VIEW_FILTER_AT = "viewFilterAt"
        const val VIEW_TAG = "viewTag"
        const val VIEW_MEMORY_MS = 15 * 60 * 1000L
        const val SHOW_TAG_HASH = "showTagHash"
        const val COMPACT_SETTINGS_TABS = "compactSettingsTabs"
        const val SETTINGS_TABS_AT_BOTTOM = "settingsTabsAtBottom"
        const val GROUP_BY_TAG = "groupByTag"
        const val KEYBOARD_ON_OPEN = "keyboardOnOpen"
        const val KEYBOARD_MIGRATED = "keyboardOnOpenMigrated"
        const val HIDE_DONE_AFTER_HOURS = "hideDoneAfterHours"
        const val HIDE_DONE_AFTER_MINUTES = "hideDoneAfterMinutes"
    }
}
