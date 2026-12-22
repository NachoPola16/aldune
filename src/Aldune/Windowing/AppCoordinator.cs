using System.Collections.Concurrent;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Aldune.Core;
using Aldune.Interop;
using Aldune.Resources;

namespace Aldune.Windowing;

/// <summary>
/// One instance for the whole app (not one per dock/monitor). Owns what used to live inside
/// EdgeDockWindow: which notes already have an open NoteWindow (so clicking the same note's tab
/// from two different docks never opens it twice), the single shared NotesManagerWindow, and
/// telling every dock to refresh together (with several docks all mirroring the same note list —
/// see Phase 3a spec — archiving a note from any one of them has to update all of them).
/// </summary>
public sealed class AppCoordinator
{
    private const int MaxTemplateNotes = 12;
    private const double TemplateMargin = 24;
    private const double TemplateGap = 18;

    private readonly NotesRepository _repository;
    private readonly AppSettings? _settings;
    private readonly SettingsService? _settingsService;
    private readonly SyncService? _syncService;
    private readonly Dictionary<Guid, NoteWindow> _openNoteWindows = new();
    private readonly List<EdgeDockWindow> _docks = new();
    private Dictionary<Guid, bool>? _noteTopmostBeforeSuspension;

    // Ids de las notas con ventana abierta, legibles desde el hilo del sondeo de archivos (el diccionario
    // de ventanas es solo del hilo de la interfaz).
    private readonly ConcurrentDictionary<Guid, byte> _openNoteIds = new();
    private LinkedFileCoordinator? _linkedWatch;

    public LinkedFileService LinkedFiles { get; }

    /// <summary>Enseña un aviso con texto; lo inyecta App (el coordinador no conoce el centro de avisos).</summary>
    internal Action<ToastContent>? ToastSink { get; set; }

    public bool IsLinked(Guid noteId) => LinkedNoteDisplay.IsLinked(noteId);

    /// <summary>Hace sonar un evento si el usuario lo tiene activado (apagado de fábrica, ver SoundPlan).</summary>
    internal void PlaySound(SoundEvent soundEvent)
    {
        if (_settings is not null) AppSounds.Play(SoundPlan.Resolve(_settings, soundEvent), SoundPlan.VolumeFactor(_settings));
    }

    // Dónde estaba el cursor al cerrar cada nota, para volver ahí al reabrirla en la misma sesión.
    private readonly Dictionary<Guid, int> _lastCaret = new();

    internal void RememberCaret(Guid noteId, int caret) => _lastCaret[noteId] = caret;

    internal int? RecallCaret(Guid noteId) => _lastCaret.TryGetValue(noteId, out var caret) ? caret : null;

    /// <summary>Lo llama App tras crear el coordinador, ya con el Dispatcher en marcha.</summary>
    public void StartLinkedFiles(Dispatcher dispatcher)
    {
        LinkedNoteDisplay.Set(_repository.GetFileLinks());
        _linkedWatch = new LinkedFileCoordinator(LinkedFiles, _repository, dispatcher,
            id => _openNoteIds.ContainsKey(id),
            id => { if (_openNoteWindows.TryGetValue(id, out var window)) window.FlushPending(); },
            OnLinkedFileResult);
        _linkedWatch.Start();
    }

    public void RequestLinkedCheck(Guid noteId) => _linkedWatch?.RequestCheck(noteId);

    public void ShowOpenLinkedFileDialog(Window? owner)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = Strings.LinkedFileFilter, Multiselect = true, CheckFileExists = true };
        if (dialog.ShowDialog(owner) != true) return;
        OpenLinkedFiles(dialog.FileNames, owner);
    }

    /// <summary>
    /// Abre como notas vinculadas los archivos dados (diálogo, arrastrar, "Abrir con"). Uno ya vinculado
    /// muestra su nota; uno nuevo entra al final del mazo, con la etiqueta de la vista si la hay, y se abre
    /// el último. Los rechazados se explican juntos al final.
    /// </summary>
    public void OpenLinkedFiles(IEnumerable<string> paths, Window? owner)
    {
        Guid? last = null;
        var errors = new List<string>();
        foreach (var path in paths)
        {
            var result = LinkedFiles.Open(path);
            if (result.NoteId is { } id)
            {
                last = id;
                if (result.Outcome == LinkOutcome.Linked &&
                    _settings is { DockView: DockViewKind.Tag, DockTagFilter: { } viewTag })
                    _repository.SetTags(id, [viewTag]);
            }
            else if (LinkMessage(result, path) is { } error)
            {
                errors.Add(error);
            }
        }

        LinkedNoteDisplay.Set(_repository.GetFileLinks());
        RefreshAll();
        if (last is { } open) OpenNoteById(open);
        if (errors.Count > 0)
            AppDialog.Show(owner, string.Join("\n", errors), Strings.LinkedOpenFile, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>Las cuatro ideas básicas en un cuadro; sale desde el aviso de bienvenida y desde la bandeja.</summary>
    public void ShowHowToUse(Window? owner) =>
        AppDialog.Show(owner, Strings.HowToUseBody, Strings.HowToUseButton, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowImportMarkdownDialog(Window? owner, string? tag)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = Strings.LinkedFileFilter, Multiselect = true, CheckFileExists = true };
        if (dialog.ShowDialog(owner) != true) return;
        ImportMarkdownFiles(dialog.FileNames, owner, tag);
    }

    /// <summary>
    /// Importa archivos Markdown como notas normales: el texto se copia y la nota ya no sabe del archivo
    /// (a diferencia de <see cref="OpenLinkedFiles"/>). Con una etiqueta de vista activa, las notas nacen con ella.
    /// </summary>
    public void ImportMarkdownFiles(IEnumerable<string> paths, Window? owner, string? tag)
    {
        Guid? last = null;
        int imported = 0;
        var errors = new List<string>();
        foreach (var path in paths)
        {
            var name = System.IO.Path.GetFileName(path);
            if (!LinkedFileFormat.IsSupportedExtension(path)) { errors.Add(Strings.LinkedUnsupported(name)); continue; }
            byte[] bytes;
            try
            {
                if (new System.IO.FileInfo(path).Length > LinkedFileFormat.MaxBytes) { errors.Add(Strings.LinkedTooLarge(name)); continue; }
                bytes = System.IO.File.ReadAllBytes(path);
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
            {
                errors.Add(Strings.LinkedUnreadable(name));
                continue;
            }

            var (text, rejection) = MarkdownImport.Read(bytes);
            if (text is null)
            {
                errors.Add(rejection == LinkedFileRejection.TooLarge ? Strings.LinkedTooLarge(name) : Strings.LinkedBadEncoding(name));
                continue;
            }
            var note = _repository.Create(text, NextNoteColor(), screenOrigin: "primary");
            if (tag is not null) _repository.SetTags(note.Id, [tag]);
            last = note.Id;
            imported++;
        }

        if (imported > 0)
        {
            PlaySound(SoundEvent.NoteCreated);
            RefreshAll();
            if (last is { } open) OpenNoteById(open);
        }
        if (errors.Count > 0)
            AppDialog.Show(owner, string.Join("\n", errors), Strings.ImportMarkdown, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>El texto de un vínculo rechazado, o null si salió bien.</summary>
    internal static string? LinkMessage(LinkResult result, string path)
    {
        var name = System.IO.Path.GetFileName(path);
        return result.Outcome switch
        {
            LinkOutcome.UnsupportedExtension => Strings.LinkedUnsupported(name),
            LinkOutcome.TooLarge => Strings.LinkedTooLarge(name),
            LinkOutcome.UnsupportedEncoding => Strings.LinkedBadEncoding(name),
            LinkOutcome.Unreadable => Strings.LinkedUnreadable(name),
            _ => null,
        };
    }

    public void LocateLinkedFile(Guid noteId, Window owner)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = Strings.LinkedFileFilter, CheckFileExists = true };
        if (dialog.ShowDialog(owner) != true) return;

        var result = LinkedFiles.Relink(noteId, dialog.FileName);
        if (result.Outcome == LinkOutcome.AlreadyLinked)
        {
            AppDialog.Show(owner, Strings.LinkedAlreadyLinkedElsewhere(System.IO.Path.GetFileName(dialog.FileName)),
                Strings.LinkedLocate, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (LinkMessage(result, dialog.FileName) is { } error)
        {
            AppDialog.Show(owner, error, Strings.LinkedLocate, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        LinkedNoteDisplay.Set(_repository.GetFileLinks());
        RefreshAll();
        RequestLinkedCheck(noteId);
    }

    public void SaveNoteAsLinkedFile(Guid noteId, Window owner)
    {
        if (_repository.GetById(noteId) is not { IsProtected: false } note) return;
        if (_openNoteWindows.TryGetValue(noteId, out var window)) window.FlushPending();
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = Strings.LinkedFileFilter,
            FileName = MarkdownExport.SuggestedFileName(note.Text),
            DefaultExt = ".md",
            OverwritePrompt = false,   // Aldune no reemplaza archivos: si existe, se avisa abajo
        };
        if (dialog.ShowDialog(owner) != true) return;
        if (System.IO.File.Exists(dialog.FileName))
        {
            AppDialog.Show(owner, Strings.LinkedSaveAsExists(System.IO.Path.GetFileName(dialog.FileName)),
                Strings.LinkedSaveAs, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (LinkMessage(LinkedFiles.SaveAs(noteId, dialog.FileName), dialog.FileName) is { } error)
        {
            AppDialog.Show(owner, error, Strings.LinkedSaveAs, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        LinkedNoteDisplay.Set(_repository.GetFileLinks());
        RefreshAll();
    }

    public void ConvertLinkedToNormal(Guid noteId, Window owner)
    {
        if (LinkedNoteDisplay.PathOf(noteId) is not { } path) return;
        if (AppDialog.Show(owner, Strings.LinkedConvertWarning(path), Strings.LinkedConvert,
                MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK) return;

        LinkedFiles.Unlink(noteId);
        LinkedNoteDisplay.Set(_repository.GetFileLinks());
        LinkedNoteDisplay.SetUnavailable(noteId, false);
        if (_openNoteWindows.TryGetValue(noteId, out var window)) window.SetFileUnavailable(null);
        RefreshAll();
    }

    private void OnLinkedFileResult(Guid noteId, ReconcileResult result)
    {
        _openNoteWindows.TryGetValue(noteId, out var window);
        bool unavailable = result.Outcome == ReconcileOutcome.Unavailable;
        bool changedState = LinkedNoteDisplay.IsUnavailable(noteId) != unavailable;
        LinkedNoteDisplay.SetUnavailable(noteId, unavailable);
        window?.SetFileUnavailable(unavailable ? LinkedNoteDisplay.PathOf(noteId) : null);

        switch (result.Outcome)
        {
            case ReconcileOutcome.Reloaded:
                window?.ReloadFromRepository();
                RefreshAll();
                break;
            case ReconcileOutcome.Conflict:
                window?.ReloadFromRepository();
                RefreshAll();
                if (_repository.GetById(noteId) is { } note)
                    ToastSink?.Invoke(new ToastContent(Strings.AppName, Strings.LinkedConflictToast(LinkedNoteDisplay.Title(note)),
                        AutoDismiss: TimeSpan.FromSeconds(15)));
                break;
            case ReconcileOutcome.Written:
                window?.ReapplyAppearance();   // la señal de sync pasa a pendiente si la nota se sincroniza
                // Fecha de escritura nueva: sin refrescar, el sondeo creería cada 3 s que el archivo cambió.
                _linkedWatch?.Refresh();
                break;
            default:
                if (changedState) RefreshAll();
                break;
        }
    }

    /// <summary>
    /// Cuántas ventanas han pedido a la vez que las notas dejen de estar "siempre encima". Es un
    /// contador y no un booleano porque los dueños se solapan: el menú de una pestaña del dock puede
    /// estar abierto mientras también lo está el gestor de notas, y el primero en cerrarse no debe
    /// devolver la capa superior a las notas del segundo. Con el contador, la instantánea de estados
    /// se toma al entrar el primero y se restaura al salir el último.
    /// </summary>
    private int _alwaysOnTopSuspensions;
    private readonly HashSet<Window> _windowsAboveNotes = new();
    private NotesManagerWindow? _notesManagerWindow;
    private SettingsWindow? _settingsWindow;
    private bool _openingSettings;
    private SyncConflictsWindow? _syncConflictsWindow;
    private System.Threading.Timer? _autoSyncTimer;
    private volatile bool _syncedSinceStart;
    private readonly Dictionary<Guid, string?> _noteMonitorsBeforeDisplayChange = new();

    /// <summary>
    /// Si ya se pueden borrar solas las tareas vencidas. Con la sync activa, no hasta la primera
    /// sincronización correcta de esta sesión: un equipo que llevaba días apagado borraba la tarea sobre
    /// su copia vieja, eso le ponía fecha nueva, y en la sync esa copia ganaba a lo que se había escrito
    /// después en otro equipo (reproducido con una sonda, 2026-09-26; lo perdido quedaba solo en
    /// Conflictos).
    /// </summary>
    public bool TaskPruningAllowed => _settings is not { SyncEnabled: true } || _syncedSinceStart;

    /// <summary>
    /// Barrido del ajuste "borrar tareas completadas solas" en las notas activas que no estén abiertas
    /// (las abiertas lo hacen desde su ventana, ver NoteWindow.PruneExpiredTasks). Lo llaman el arranque
    /// y cada sincronización correcta.
    /// </summary>
    public void PruneCompletedTasksInClosedNotes()
    {
        if (_settings is null || !TaskPruningAllowed) return;
        // A cheap check first: with the device switch off and no note with a delete rule of its own there is nothing to do, and the sweep reads every note.
        if (!_settings.AutoHideCompletedTasks && !_repository.HasActiveNotesWithDeleteRule()) return;
        var open = _openNoteWindows.Keys.ToHashSet();
        // En una nota vinculada no se reescriben líneas solas: borrarían líneas del archivo sin que el usuario
        // haga nada (spec, decisión 4).
        open.UnionWith(_repository.GetFileLinks().Select(link => link.NoteId));
        if (_repository.PruneExpiredCompletedTasksInActiveNotes(_settings, open) > 0)
        {
            RefreshAll();
        }
    }

    /// <summary>
    /// Tras una pasada que trajo cambios o salió bien: se repintan las ventanas con lo que haya ganado el merge. Solo con un éxito COMPLETO
    /// (<paramref name="fullySucceeded"/>) se habilita la poda (ver <see cref="TaskPruningAllowed"/>) y suena «hecho»: con varios perfiles, uno
    /// sin red puede fallar mientras otro trae cambios, y entonces no debe sonar «hecho» a la vez que «fallo» ni darse por sincronizado.
    /// </summary>
    private void AfterSync(bool fullySucceeded, bool silent = false)
    {
        if (fullySucceeded) _syncedSinceStart = true;
        // La pasada de abrir una nota es de fondo: no suena cada vez que se abre una.
        if (fullySucceeded && !silent) PlaySound(SoundEvent.SyncDone);
        PruneCompletedTasksInClosedNotes();
        foreach (var window in _openNoteWindows.Values.ToList()) window.ReloadIfChangedBySync();
        // Lo que llegó por la sync a una nota vinculada es un cambio pendiente que hay que escribir en el archivo.
        foreach (var link in _repository.GetFileLinks().Where(link => link.SyncEnabled)) RequestLinkedCheck(link.NoteId);
        // Con las señales de sync de las notas abiertas incluidas: su estado acaba de cambiar.
        RefreshNoteAppearance();
    }

    /// <summary>Fabrica de la ventana de ajustes, inyectada por App: el coordinador no tiene por
    /// que saber de SettingsService ni del atajo global, solo de que hay una ventana unica.</summary>
    public Func<SettingsWindow>? SettingsWindowFactory { get; set; }

    /// <summary>The Settings window if one is open (it may be closing), so a window that opened it can follow it.</summary>
    internal SettingsWindow? CurrentSettingsWindow => _settingsWindow;

    /// <summary>
    /// Accion para reconstruir los docks en caliente (inyectada por App), usada al cambiar
    /// la pantalla elegida en Ajustes sin necesidad de reiniciar la app.
    /// </summary>
    public Action? RebuildDocksAction { get; set; }

    public void RebuildDocks() => RebuildDocksAction?.Invoke();

    /// <summary>
    /// For a setting that only changes how the tabs look (not where the dock is): every dock rebuilds its tabs behind a soft fade instead of being closed
    /// and created again. A change of edge, alignment or screen still needs <see cref="RebuildDocks"/>: the window itself moves.
    /// </summary>
    /// <summary>Fades every dock out, for a rebuild that moves the windows, and calls <paramref name="done"/> when the last one is gone (at once without animations).</summary>
    public void FadeOutDocks(Action done)
    {
        var docks = _docks.ToList();
        if (docks.Count == 0 || !DockMotionRuntime.On(_settings)) { done(); return; }
        int left = docks.Count;
        foreach (var dock in docks) dock.FadeOutThen(() => { if (--left == 0) done(); });
    }

    public void ReloadDocksLook()
    {
        foreach (var dock in _docks) dock.ReloadLookSoftly();
        _notesManagerWindow?.Refresh();
    }

    /// <summary>Tras activar, arrastrar o redimensionar una nota: los docks vuelven a quedar por encima de ella.</summary>
    internal void RaiseDocksAboveNotes()
    {
        foreach (var dock in _docks) dock.RaiseAboveNotes();
    }

    public AppCoordinator(
        NotesRepository repository,
        AppSettings? settings = null,
        SyncService? syncService = null,
        SettingsService? settingsService = null)
    {
        _repository = repository;
        _settings = settings;
        _syncService = syncService;
        _settingsService = settingsService;
        _repository.CustomTagOrder = settings?.TagOrder ?? [];
        _repository.TagColors = settings?.TagColors ?? new();
        LinkedFiles = new LinkedFileService(repository, NextNoteColor, () => Strings.LinkedConflictPrefix);
    }

    /// <summary>The colours the active note theme offers (what a tag colour is picked from).</summary>
    public NoteTheme ActiveNoteTheme => _settings is null ? NoteThemes.BuiltIn.First() : NoteThemes.Resolve(_settings.ActiveThemeId, _settings.CustomThemes);

    /// <summary>The colour of a tag, or null if it has none.</summary>
    public string? TagColor(string tag) => _settings?.TagColors.FirstOrDefault(p => string.Equals(p.Key, tag, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>Renames a tag everywhere: its notes, its colour, its place in the order and the dock view if it is showing it. False if nothing was renamed.</summary>
    public bool RenameTag(string from, string to)
    {
        var name = to.Trim();
        if (!_repository.RenameTag(from, name)) return false;
        if (_settings is not null)
        {
            if (TagColor(from) is { } colour) { SetTagColorOnly(from, null); SetTagColorOnly(name, colour); }
            _settings.TagOrder = _settings.TagOrder.Select(t => string.Equals(t, from, StringComparison.OrdinalIgnoreCase) ? name : t).ToList();
            _repository.CustomTagOrder = _settings.TagOrder;
            if (string.Equals(_settings.DockTagFilter, from, StringComparison.OrdinalIgnoreCase)) _settings.DockTagFilter = name;
            _settingsService?.Save(_settings);
        }
        _notesManagerWindow?.FollowTagRename(from, name);
        RefreshAll();
        return true;
    }

    // The colour map without repainting any note (used when a tag only changes its name).
    private void SetTagColorOnly(string tag, string? colour)
    {
        if (_settings is null) return;
        foreach (var key in _settings.TagColors.Keys.Where(k => string.Equals(k, tag, StringComparison.OrdinalIgnoreCase)).ToList())
            _settings.TagColors.Remove(key);
        if (colour is not null) _settings.TagColors[tag] = colour;
        _repository.TagColors = _settings.TagColors;
    }

    /// <summary>Sets (or, with null, removes) the colour of a tag. Setting one repaints the notes that carry the tag; removing it leaves them as they are.</summary>
    public void SetTagColor(string tag, string? color)
    {
        if (_settings is null) return;
        foreach (var key in _settings.TagColors.Keys.Where(k => string.Equals(k, tag, StringComparison.OrdinalIgnoreCase)).ToList())
            _settings.TagColors.Remove(key);
        if (color is not null) _settings.TagColors[tag] = color;
        _repository.TagColors = _settings.TagColors;
        _settingsService?.Save(_settings);
        if (color is not null)
        {
            _repository.ApplyTagColor(tag, color);
            RefreshAll();
        }
    }

    /// <summary>
    /// Moves a tag one place up (-1) or down (+1) in the order the app lists tags in. The order is a setting of this device (not synced); the
    /// dock, the manager and the tag panel all read it through <see cref="NotesRepository.GetAllTags"/>.
    /// </summary>
    public void MoveTag(string tag, int delta)
    {
        if (_settings is null) return;
        var moved = TagOrder.Move(_repository.GetAllTags(), tag, delta);
        _settings.TagOrder = moved;
        _repository.CustomTagOrder = moved;
        _settingsService?.Save(_settings);
        RefreshAll();
    }

    public int OpenNoteWindowCount => _openNoteWindows.Count;

    /// <summary>
    /// Cuántos docks hay ahora mismo (uno por pantalla que deba mostrarlo). El menú de "abrir todas"
    /// solo ofrece elegir pantalla cuando alguna se queda sin dock: con un dock en cada monitor, la
    /// pantalla ya la decide el dock que se pulsa; donde no hay dock no habría forma de pedirlo.
    /// </summary>
    public int DockCount => _docks.Count;

    /// <summary>
    /// El mismo ajuste que la casilla de Ajustes, a mano desde el botón derecho del "+". Guarda el
    /// valor y repinta docks y ajustes: si el usuario lo fija desde ese menú con Ajustes abierto, la
    /// casilla tiene que reflejarlo en el acto y no solo al reabrir la ventana.
    /// </summary>
    public NoteListOrder NotesManagerOrder
    {
        get => _settings?.NotesManagerOrder ?? NoteListOrder.Dock;
        set
        {
            if (_settings is null || _settings.NotesManagerOrder == value) return;
            _settings.NotesManagerOrder = value;
            _settingsService?.Save(_settings);
        }
    }

    /// <summary>A setting that also has a control in Settings was changed from the dock (its menus): an open Settings window refreshes that control.</summary>
    public event Action? DockSettingsChanged;

    public void SetKeepDockOpen(bool keepOpen)
    {
        if (_settings is null) return;

        _settings.KeepDockOpen = keepOpen;
        _settingsService?.Save(_settings);
        RefreshAll();
        DockSettingsChanged?.Invoke();
    }

    /// <summary>Cuándo enseña el dock el nombre de su vista (el menú del botón de vistas): se guarda y se repinta todo al momento.</summary>
    public void SetDockViewLabel(DockViewLabelMode mode)
    {
        if (_settings is null || _settings.DockViewLabel == mode) return;

        _settings.DockViewLabel = mode;
        _settingsService?.Save(_settings);
        RefreshAll();
        DockSettingsChanged?.Invoke();
    }

    /// <param name="owner">Quien lo abre como parte de su tarea (Ajustes): la ventana queda por
    /// encima de ella y se cierra con ella, en vez de quedarse suelta al cerrar Ajustes.</param>
    public void OpenSyncConflicts(Window? owner = null)
    {
        if (_syncService is null) return;
        if (_syncConflictsWindow is { IsVisible: true })
        {
            RaiseAppWindow(_syncConflictsWindow);
            return;
        }

        _syncConflictsWindow = new SyncConflictsWindow(_syncService, this) { Owner = owner };
        _syncConflictsWindow.Closed += (_, _) => _syncConflictsWindow = null;
        _syncConflictsWindow.Show();

        // Igual que el gestor de notas: los docks y las notas son Topmost, así que una ventana normal
        // puede quedar por debajo aunque se acabe de abrir. Sin esto, sus botones "no dejan clicar"
        // cuando el dock de ese canto se cruza con la ventana.
        RaiseAppWindow(_syncConflictsWindow);
    }

    /// <summary>
    /// Si esta nota ya tiene ventana abierta. El dock lo consulta para ocultar su pestaña: al
    /// abrirse, la nota se lleva esa pestaña consigo como lomo, así que dejarla también en el mazo
    /// mostraría la misma etiqueta dos veces.
    /// </summary>
    public bool IsNoteOpen(Guid noteId) => _openNoteWindows.ContainsKey(noteId);

    // Notes whose window is fading out: their tab is already back in the deck (fading in), the reverse of what happens when one opens.
    private readonly HashSet<Guid> _closingNotes = [];

    public bool IsNoteClosing(Guid noteId) => _closingNotes.Contains(noteId);

    internal void NoteClosingStarted(Guid noteId)
    {
        if (_closingNotes.Add(noteId)) RefreshOpenState();
    }

    /// <summary>
    /// Si la ventana de esa nota está abierta pero minimizada.
    ///
    /// El dock lo necesita para decidir si enseña su pestaña: minimizar una nota es sacarla de la mesa
    /// sin cerrarla, así que la ficha tiene que volver al mazo. Antes solo miraba si la ventana
    /// existía, y minimizarla la hacía desaparecer del dock sin forma de recuperarla desde ahí.
    /// </summary>
    public bool IsNoteMinimized(Guid noteId) =>
        _openNoteWindows.TryGetValue(noteId, out var window) && window.WindowState == WindowState.Minimized;

    /// <summary>
    /// Si el dock está a la vista. No se guarda en los ajustes a propósito: ocultarlo es una acción
    /// de un momento (una película a pantalla completa), no una preferencia, y persistirla significaría
    /// arrancar algún día sin dock y sin recordar por qué.
    /// </summary>
    public bool DocksVisible { get; private set; } = true;

    /// <summary>
    /// Oculta o vuelve a mostrar todos los docks sin cerrarlos: al volver, cada uno recupera su
    /// sitio, su monitor y su capa superior.
    ///
    /// Hace falta porque la detección de pantalla completa no cubre todo: el caso que lo pidió es
    /// poner un vídeo a pantalla completa en el navegador, que a veces Windows no reporta como tal
    /// (pasa con la pantalla completa sin bordes de algunos reproductores web), y entonces el dock
    /// se queda encima del vídeo. Con esto el usuario lo aparta y lo devuelve cuando quiere.
    /// </summary>
    public void SetDocksVisible(bool visible)
    {
        if (DocksVisible == visible) return;

        DocksVisible = visible;
        foreach (var dock in _docks)
        {
            dock.SetUserHidden(!visible);
        }
    }

    /// <summary>Interruptor para el atajo global y la bandeja.</summary>
    public void ToggleDocksVisible() => SetDocksVisible(!DocksVisible);

    /// <summary>Ctrl+Alt+D: shows the dock if it was hidden and hands the keyboard to the one on the screen with the cursor.</summary>
    public void FocusDockWithKeyboard()
    {
        SetDocksVisible(true);
        DockNearCursor()?.EnterKeyboardMode();
    }

    public void RegisterDock(EdgeDockWindow dock) => _docks.Add(dock);


    /// <summary>
    /// Fuerza el guardado inmediato (texto + posición) de todas las notas abiertas, sin pasar por su
    /// animación de cierre — usado por <c>App.OnSessionEnding</c> cuando Windows avisa de que la
    /// sesión va a terminar (apagar, reiniciar, cerrar sesión), porque no da tiempo a esperar a que
    /// cada nota complete su cierre normal.
    /// </summary>
    public void FlushAllOpenNotes()
    {
        foreach (var window in _openNoteWindows.Values)
        {
            window.FlushForShutdown();
        }
    }

    /// <summary>
    /// Cierra todos los docks actuales. Lo usa <c>App</c> al cambiar la configuración de pantallas
    /// para reconstruirlos contra los monitores que haya ahora.
    ///
    /// Las ventanas de nota abiertas <b>no</b> se tocan: no guardan referencia a ningún dock (solo
    /// al coordinador), así que sobreviven al recambio. Lo único que se pierde es que una nota
    /// abierta ya no vuelve a "su" dock, cosa que tampoco tenía sentido si su monitor ha
    /// desaparecido.
    /// </summary>
    public void CloseAllDocks()
    {
        foreach (var dock in _docks.ToList())
        {
            dock.PrepareForClose();
            dock.Close();
        }
        _docks.Clear();
    }

    public void RememberOpenNoteMonitors()
    {
        _noteMonitorsBeforeDisplayChange.Clear();
        foreach (var pair in _openNoteWindows)
            _noteMonitorsBeforeDisplayChange[pair.Key] = pair.Value.CurrentMonitorKey;
    }

    public void RestoreOpenNotesAfterDisplayChange()
    {
        foreach (var pair in _noteMonitorsBeforeDisplayChange.ToList())
        {
            if (pair.Value is null || !_openNoteWindows.TryGetValue(pair.Key, out var window)) continue;
            var placement = _repository.GetPlacement(pair.Key, pair.Value);
            if (placement is null) continue;
            if (PlacementValidation.IsVisibleOnMonitors(
                    placement.Left, placement.Top, placement.Width, placement.Height,
                    MonitorEnumerator.EnumerateMonitors()))
                window.ApplyPlacement(placement.Left, placement.Top, placement.Width, placement.Height);
        }
        _noteMonitorsBeforeDisplayChange.Clear();
    }

    private void RefreshOpenState()
    {
        foreach (var dock in _docks) dock.RefreshOpenState();
    }

    /// <summary>
    /// El dock que vive en el monitor donde está el cursor ahora mismo, o el primero registrado si
    /// no se encuentra ninguno (arranque sin movimiento de ratón, o el cursor ya no está en ningún
    /// monitor conocido). Lo usan los tres caminos que no tienen "su" monitor propio porque entran
    /// desde la bandeja, no desde un dock concreto: Ajustes, "Gestionar notas" y la nota nueva por
    /// atajo global — antes los tres usaban siempre <c>_docks[0]</c>, así que en un sistema
    /// multimonitor podían abrirse en la pantalla equivocada.
    /// </summary>
    private EdgeDockWindow? DockNearCursor()
    {
        var cursorMonitor = NativeMethods.MonitorFromCursor();
        return _docks.FirstOrDefault(d => d.IsOnMonitor(cursorMonitor)) ?? _docks.FirstOrDefault();
    }

    /// <summary>
    /// Opens <paramref name="note"/> in a new window, or activates its already-open one.
    /// <paramref name="originRect"/> (the clicked tab's on-screen rect) is where the note slides
    /// out from, and also what its vertical position is aligned to. Ignored when the note is
    /// already open — that path just activates the existing window, wherever the user put it.
    ///
    /// <paramref name="targetMonitorKey"/> abre la nota en otra pantalla que la de
    /// <paramref name="requestingDock"/> — solo lo usan las opciones del menú que se pueden mandar a
    /// otra pantalla (ver <see cref="OpenAllNotes"/>).
    /// </summary>
    public void OpenOrActivateNote(
        Note note,
        EdgeDockWindow requestingDock,
        System.Windows.Rect? originRect = null,
        string? targetMonitorKey = null,
        bool arrangeAfterOpen = true)
    {
        if (_openNoteWindows.TryGetValue(note.Id, out var existing))
        {
            if (existing.WindowState == WindowState.Minimized)
                existing.WindowState = WindowState.Normal;

            existing.Activate();
            NativeMethods.ForceActivate(existing);
            return;
        }

        string? protectionPassword = null;
        if (note.IsProtected)
        {
            Note? unlocked = null;
            var password = PasswordPromptWindow.Show(requestingDock, PasswordPromptMode.Unlock,
                candidate => _repository.TryUnlock(note.Id, candidate, out unlocked) && unlocked is not null);
            if (password is null || unlocked is null) return;

            note = unlocked;
            protectionPassword = password;
        }

        var noteWindow = new NoteWindow(note, _repository, this, _settings, protectionPassword);
        SyncForOpenedNote();

        // Si la nota tiene una posición guardada PARA ESA PANTALLA y sigue a la vista, reaparece ahí
        // directamente — sensación de post-it real, no de "otra ventana que se abre desde el dock".
        // Por pantalla y no una posición única: abrirla desde el dock del monitor vertical no debe
        // traerla desde donde se dejó en el horizontal (o viceversa) — cada pantalla tiene su propio
        // recuerdo.
        string placementKey = targetMonitorKey ?? requestingDock.MonitorKey;
        bool restoredPlacement = TryRestorePlacement(noteWindow, note.Id, placementKey);
        if (!restoredPlacement)
        {
            // Sin posición guardada, el camino de siempre es la cascada junto a la pestaña que se
            // pulsó, pero eso solo vale si la nota sale en la pantalla de ESE dock. Si se pidió otra,
            // el reparto exacto lo hace ArrangeOpenNotes un momento después: aquí basta con que nazca
            // dentro de la pantalla elegida, en vez de asomar por la del dock.
            if (placementKey == requestingDock.MonitorKey) requestingDock.PositionNoteWindow(noteWindow);
            else PositionNearMonitorEdge(noteWindow, placementKey);
        }

        _openNoteWindows[note.Id] = noteWindow;
        EnsureOpenNotePoll();
        PlaySound(SoundEvent.NoteOpened);
        _openNoteIds[note.Id] = 0;
        noteWindow.Closed += (_, _) =>
        {
            _openNoteWindows.Remove(note.Id);
            _openNoteIds.TryRemove(note.Id, out _);
            _closingNotes.Remove(note.Id);
            DiscardIfLeftEmpty(note.Id);
            // Devuelve la pestaña a su hueco en el mazo. Va aquí y no en el Closing de NoteWindow
            // porque Closing se dispara *antes* de que esta entrada se quite del diccionario, así
            // que un refresco desde allí seguiría viendo la nota como abierta.
            RefreshOpenState();
        };

        // El orden importa: la pestaña tiene que desaparecer del mazo antes de que la ventana se
        // muestre, o durante la aparición se vería la etiqueta duplicada (en el lomo y en el mazo).
        RefreshOpenState();
        noteWindow.Show();
        noteWindow.PlayOpenAnimation();

        NativeMethods.ForceActivate(noteWindow);

        // Si hay una disposición elegida (cuadrícula, columnas o cascada), la nota entra en ella en
        // vez de caer en cascada junto a su pestaña: se redistribuyen las abiertas de esa pantalla
        // para que quepa. Es lo que convierte "abrir todas en columnas" en un estado del escritorio y
        // no en una acción de un instante — al abrir cualquiera después, encaja donde toca. Con la
        // disposición Normal (la de fábrica) no se toca nada: manda la cascada de siempre.
        // arrangeAfterOpen=false cuando quien abre es un lote (abrir todas, cascada): el lote hace UN
        // reparto al final. Con uno por nota, N repartos concurrentes sobre ventanas que aún se
        // animan pisaban las posiciones unos a otros y el orden final dependía de las carreras.
        if (arrangeAfterOpen
            && _settings?.DefaultNoteLayout is { } layout && layout != NoteLayoutTemplate.Normal)
        {
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                ArrangeOpenNotes(layout, requestingDock, targetMonitorKey)));
        }
    }

    /// <summary>
    /// Abre (o activa) una nota a partir de solo su Id, sin que lo pida un dock concreto — el mismo
    /// patrón que <see cref="CreateAndOpenNote"/>/<see cref="OpenNotesManager"/>, usado por
    /// <see cref="ReminderScheduler"/> cuando un recordatorio se dispara: solo conoce el NoteId, no
    /// una referencia al dock que originó la petición.
    /// </summary>
    public void OpenNoteById(Guid noteId)
    {
        var dock = DockNearCursor();
        if (dock is null) return;

        var note = _repository.GetById(noteId);
        if (note is null) return; // la nota se borró entre que sonó el recordatorio y el clic

        OpenOrActivateNote(note, dock);
    }

    /// <summary>
    /// Atajo global "abrir la última nota": la activa editada más recientemente (ver
    /// <see cref="NoteListing.MostRecentlyEdited"/>), o la trae al frente si ya está abierta.
    /// </summary>
    public void OpenMostRecentNote()
    {
        if (NoteListing.MostRecentlyEdited(_repository.GetByState(NoteState.Active)) is { } note)
        {
            OpenNoteById(note.Id);
        }
    }

    /// <summary>
    /// Si el ajuste está activado y hay una posición guardada para <paramref name="noteId"/> en
    /// <paramref name="monitorKey"/> que siga siendo visible ahora mismo, la aplica a
    /// <paramref name="noteWindow"/> y devuelve <c>true</c>. La validez de "sigue siendo visible"
    /// se comprueba contra todos los monitores actuales (no solo <paramref name="monitorKey"/>) por
    /// si ese monitor cambió de resolución; la búsqueda en sí sí es específica de esa pantalla — ver
    /// el comentario en <see cref="OpenOrActivateNote"/>.
    /// </summary>
    private bool TryRestorePlacement(NoteWindow noteWindow, Guid noteId, string monitorKey)
    {
        if (_settings is null) return false;
        bool positions = _settings.RememberNotePositions;
        bool sizes = _settings.NoteSizesRemembered;
        if (!positions && !sizes) return false;

        // monitorKey es el nombre de la pantalla (así circula por la app); en disco la clave es la
        // estable, con el nombre como respaldo para lo guardado antes de usarla.
        var targetMonitor = MonitorLookup.ForDeviceName(monitorKey, MonitorEnumerator.EnumerateMonitors());
        IReadOnlyList<string> keys = targetMonitor is { } tm ? PlacementKeys.LookupKeys(tm) : [monitorKey];
        NotePlacement? placement = null;
        foreach (var key in keys)
        {
            placement = _repository.GetPlacement(noteId, key);
            if (placement is not null) break;
        }
        if (placement is null) return false;

        // Posición y tamaño son ajustes separados: lo que no se recuerda se queda como lo deja la ventana
        // recién creada (el tamaño estándar) o como lo coloca quien la abre (el dock).
        double width = sizes ? placement.Width : noteWindow.Width;
        double height = sizes ? placement.Height : noteWindow.Height;

        if (!positions)
        {
            noteWindow.ApplySize(width, height, sizes && placement.ManualHeight);
            return false;
        }

        var monitors = MonitorEnumerator.EnumerateMonitors();
        if (!PlacementValidation.IsVisibleOnMonitors(placement.Left, placement.Top, width, height, monitors))
        {
            return false;
        }

        noteWindow.ApplyPlacement(placement.Left, placement.Top, width, height, sizes && placement.ManualHeight);
        return true;
    }

    /// <summary>
    /// Abre el gestor de notas, o activa el que ya haya.
    ///
    /// <paramref name="requestingDock"/> decide en qué pantalla sale. Sin él, la ventana no fijaba
    /// posición y Windows la ponía en (0,0) — o sea, siempre en el monitor principal, aunque
    /// hubieras pulsado el engranaje en el otro.
    /// </summary>
    public void OpenOrActivateNotesManager(EdgeDockWindow requestingDock, string? tagFilter = null)
    {
        // Uno que se está cerrando (su animación dura un instante) cuenta como cerrado: pulsar otra
        // vez justo entonces abre uno nuevo en vez de "activar" el que se va.
        if (_notesManagerWindow is not null && !WindowCloseAnimation.IsClosing(_notesManagerWindow))
        {
            if (_notesManagerWindow.WindowState == WindowState.Minimized)
                _notesManagerWindow.WindowState = WindowState.Normal;

            // Pedir "gestionar" desde la vista de una etiqueta tiene que enseñar esa etiqueta aunque
            // el gestor ya estuviera abierto enseñando otra cosa.
            if (tagFilter is not null) _notesManagerWindow.ApplyTagFilter(tagFilter);
            else if (_settings is not null) _notesManagerWindow.ApplyDockView(_settings.DockView, _settings.DockTagFilter);

            // Por encima de todo, no solo activado: una nota activada después tapa el gestor, y eso
            // es justo lo que obligaba a pulsar dos veces (ver RaiseAppWindow).
            RaiseAppWindow(_notesManagerWindow);
            return;
        }

        // Opened from a button that names no tag while the dock shows a tag view: the window must open on that tag.
        tagFilter ??= _settings is { DockView: DockViewKind.Tag } ? _settings.DockTagFilter : null;
        var manager = new NotesManagerWindow(_repository, this, tagFilter, _settings?.DockView ?? DockViewKind.Active);
        _notesManagerWindow = manager;
        requestingDock.PlaceFixedWindowOnThisMonitor(manager);
        manager.Closed += (_, _) =>
        {
            if (ReferenceEquals(_notesManagerWindow, manager)) _notesManagerWindow = null;
        };
        _notesManagerWindow.Show();
        _notesManagerWindow.PlayOpenAnimation();
        RaiseAppWindow(_notesManagerWindow);
    }

    internal string TagDisplayName(string tag) =>
        _settings?.SyncProfiles?.FirstOrDefault(profile => profile.SyncEnabled && profile.SyncScope == SyncScopeKind.Tag &&
            string.Equals(profile.SyncTag, tag, StringComparison.OrdinalIgnoreCase))?.Name ?? tag;

    public IReadOnlyList<string> GetSyncTags() => _repository.GetAllTags();
    /// <summary>
    /// Abre el gestor sin que lo pida un dock — desde el menu de la bandeja. Se coloca sobre el
    /// primer dock disponible, que es lo mas parecido a "donde vive la app" cuando la peticion no
    /// viene de una pantalla concreta.
    /// </summary>
    public void OpenNotesManager()
    {
        var dock = DockNearCursor();
        if (dock is null) return;
        OpenOrActivateNotesManager(dock);
    }

    private QuickFindWindow? _quickFind;

    /// <summary>
    /// The global quick-find shortcut: a small palette over whatever program has the focus. A second press while it is open closes it, so
    /// the same shortcut toggles it. The notes are read when it opens (not kept), so it never lists a note that was trashed a minute ago.
    /// </summary>
    public void OpenQuickFind()
    {
        if (_quickFind is { } open)
        {
            open.Close();
            return;
        }

        var window = new QuickFindWindow(_repository.GetByState(NoteState.Active), OpenFromQuickFind, CopyFromQuickFind);
        _quickFind = window;
        window.Closed += (_, _) => { if (ReferenceEquals(_quickFind, window)) _quickFind = null; };
        window.ShowCentredOnCursorMonitor();
    }

    // The palette closes itself before calling this, so a protected note's password prompt does not open under it.
    private void OpenFromQuickFind(QuickFindHit hit) => OpenNoteById(hit.Note.Id);

    private bool CopyFromQuickFind(QuickFindHit hit) => CopyNoteText(hit.Note, hit.Title);

    /// <summary>Copies the note's whole text and says so (quick find's Ctrl+Enter and the note's «Copy text»). Returns false (and copies
    /// nothing) for a protected note.</summary>
    internal bool CopyNoteText(Note note, string? title = null)
    {
        if (QuickFind.CopyText(note) is not { } text) return false;
        // A note with no title is stored with an empty first line: it should not reach the clipboard as a leading blank line.
        text = text.TrimStart('\r', '\n');
        title ??= NoteTitleHelper.GetTitle(note.Text);

        // The clipboard is shared with every program and can be held open by one for a few milliseconds: try a few times, then give up quietly.
        for (int attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                Clipboard.SetText(text);
                ToastSink?.Invoke(new ToastContent(Strings.AppName, Strings.QuickFindCopiedToast(title),
                    AutoDismiss: TimeSpan.FromSeconds(4)));
                return true;
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                System.Threading.Thread.Sleep(40);
            }
        }
        // Every attempt failed: say so instead of closing the palette as if the text were on the clipboard.
        ToastSink?.Invoke(new ToastContent(Strings.AppName, Strings.QuickFindCopyFailed, AutoDismiss: TimeSpan.FromSeconds(5)));
        return true;
    }

    /// <summary>Opens the note (or brings it forward) and, once it is laid out, runs <paramref name="then"/> on its window: the dock's tab
    /// menu uses it to land straight on the reminder panel or the version history. Nothing runs if the note did not open (a protected one
    /// whose password was not given).</summary>
    internal void OpenNoteThen(Guid noteId, Action<NoteWindow> then)
    {
        if (DockNearCursor() is { } dock && _repository.GetById(noteId) is { } note) OpenNoteThen(note, dock, then);
    }

    internal void OpenNoteThen(Note note, EdgeDockWindow dock, Action<NoteWindow> then)
    {
        OpenOrActivateNote(note, dock);
        if (!_openNoteWindows.TryGetValue(note.Id, out var window)) return;
        // ApplicationIdle, not Loaded: the note's own activation runs in between and closes a popup (the «⋯» menu) opened earlier.
        window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => { if (window.IsLoaded) then(window); }));
    }

    // Notes created by «+» or the shortcut in this session: only these are discarded if their window closes with no text (EmptyNoteDiscard).
    private readonly HashSet<Guid> _freshNoteIds = [];

    private void DiscardIfLeftEmpty(Guid noteId)
    {
        if (!_freshNoteIds.Remove(noteId) || _repository.GetById(noteId) is not { } note) return;
        bool linked = LinkedNoteDisplay.PathOf(noteId) is not null;
        switch (EmptyNoteDiscard.For(note, isFresh: true, linked, wasSynced: _repository.GetSyncBase(noteId) is not null))
        {
            case EmptyNoteDiscard.Action.Delete: _repository.Delete(noteId); break;
            case EmptyNoteDiscard.Action.Trash: _repository.SetState(noteId, NoteState.Trashed); break;
            default: return;
        }
        RefreshAll();
    }

    /// <summary>
    /// Opens the new note beside the dock that requested it, or the one near the cursor for global actions.
    /// </summary>
    public void CreateAndOpenNote(string? tag = null, EdgeDockWindow? requestingDock = null, string content = "")
    {
        var dock = requestingDock ?? DockNearCursor();
        if (dock is null) return;

        var note = _repository.Create(content, NextNoteColor(), screenOrigin: "primary");
        _freshNoteIds.Add(note.Id);
        PlaySound(SoundEvent.NoteCreated);

        // En la vista de una etiqueta la nota nace ya con ella, igual que con el "+" del dock: si no,
        // desaparecería del dock nada más crearla y su color se habría calculado con otras vecinas.
        if (string.IsNullOrWhiteSpace(tag) && _settings is { DockView: DockViewKind.Tag, DockTagFilter: { } viewTag })
            tag = viewTag;
        if (!string.IsNullOrWhiteSpace(tag))
            _repository.SetTags(note.Id, new[] { tag });

        RefreshAll();

        // Se abre para escribir directamente: crear una nota y tener que buscarla luego en el
        // abanico no ahorra nada frente a no tener atajo.
        OpenOrActivateNote(note, dock);
    }

    /// <summary>
    /// Abre todas las notas activas de golpe, para verlas a todas a la vez como una mesa de
    /// post-its — pedido explícito del usuario. Las que ya están abiertas no se tocan: activarlas
    /// una a una de paso no ganaría nada, solo dejaría el foco en la última. Las que no, se
    /// cascadean solas: <see cref="EdgeDockWindow.PositionNoteWindow"/> ya calcula su paso de
    /// cascada a partir de cuántas ventanas de nota hay abiertas en cada momento, así que no hace
    /// falta ningún cálculo nuevo aquí para que no queden todas exactamente superpuestas.
    ///
    /// <paramref name="targetMonitorKey"/> manda la disposición a otra pantalla que la del dock que
    /// pidió la acción; sin él, a la de ese dock (ver <see cref="ArrangeOpenNotes"/>).
    /// </summary>
    public void OpenAllNotes(
        EdgeDockWindow requestingDock,
        NoteLayoutTemplate layout = NoteLayoutTemplate.Normal,
        string? targetMonitorKey = null)
    {
        // La cascada junto al dock es una plantilla más (se recuerda como las demás): el clic izquierdo
        // del botón vuelve a abrir en ella, no en la cascada por defecto de cada pestaña.
        if (layout == NoteLayoutTemplate.DockCascade)
        {
            CascadeNotesNearDock(requestingDock, targetMonitorKey);
            return;
        }

        foreach (var note in NotesForCurrentDockView())
        {
            if (IsNoteOpen(note.Id)) continue;
            OpenOrActivateNote(note, requestingDock, targetMonitorKey: targetMonitorKey, arrangeAfterOpen: false);
        }

        // Con Normal no se reparte nada mas: cada nota ya cayo donde tocaba dentro del bucle de arriba
        // (su posicion recordada por pantalla via TryRestorePlacement, o si no la tenia, en cascada
        // junto a su pestana - ver OpenOrActivateNote). Antes esto llamaba a ArrangeOpenNotes tambien
        // para Normal, que reparte TODAS las notas abiertas (incluidas las que ya estaban) en una
        // cascada diagonal centrada en la pantalla, pisando sin excepcion cualquier posicion movida a
        // mano - justo lo que "Desplegar todas" no debia hacer. Grid/Columns/DockCascade si necesitan
        // este reparto porque colocan varias notas a la vez segun su hueco disponible, algo que no se
        // puede calcular nota a nota segun se van abriendo.
        if (layout == NoteLayoutTemplate.Normal) return;

        var dock = requestingDock;
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            ArrangeOpenNotes(layout, dock, targetMonitorKey);
        }));
    }

    /// <summary>
    /// "Restore size and position of all notes": forgets what every note remembered (so closed ones reopen at the standard size and place) and
    /// puts the open ones back at the standard size, in the cascade next to the dock. The text of the notes is never touched.
    /// </summary>
    public void RestoreAllNotePlacements()
    {
        _repository.DeleteAllPlacements();
        var open = OpenWindowsInDeckOrder();
        if (open.Count == 0) return;

        foreach (var window in open) window.RestoreDefaultSize();

        var dock = _docks.FirstOrDefault();
        if (dock is null) return;
        if (MonitorLookup.TargetOrFallback(null, dock.MonitorKey, MonitorEnumerator.EnumerateMonitors()) is not { } target) return;
        CascadeOpenNotesNearDock(target.WorkArea, _settings?.DockEdge ?? EdgePosition.Right, NotesForCurrentDockView().Count);
    }

    /// <summary>What happened to a note that follows a file on disk.</summary>
    internal enum LinkedLeave { Trashed, Archived, Deleted }

    /// <summary>
    /// A note linked to a file leaves the dock (trash, archive or deletion) but Aldune never touches the file: say so, because from the dock
    /// it looks like the note and the file are one thing. Nothing is shown for ordinary notes. Call it BEFORE a deletion (the link row goes with the note).
    /// </summary>
    internal void NotifyLinkedFilesKept(IEnumerable<Guid> noteIds, LinkedLeave leave)
    {
        var paths = noteIds.Select(LinkedNoteDisplay.PathOf).Where(path => path is not null).Select(path => path!).ToList();
        if (paths.Count == 0) return;
        string path = paths[0];
        string message = leave switch
        {
            LinkedLeave.Trashed => Strings.LinkedKeptTrashed(paths.Count, path),
            LinkedLeave.Archived => Strings.LinkedKeptArchived(paths.Count, path),
            _ => Strings.LinkedKeptDeleted(paths.Count, path)
        };
        ToastSink?.Invoke(new ToastContent(Strings.AppName, message, AutoDismiss: TimeSpan.FromSeconds(12)));
    }

    /// <summary>A short notice in the corner for something that finished quietly (export done, notes restored), with an optional action.</summary>
    internal void ShowDoneToast(string message, ToastAction? action = null) =>
        ToastSink?.Invoke(new ToastContent(Strings.AppName, message, action is null ? null : [action], AutoDismiss: TimeSpan.FromSeconds(action is null ? 6 : 10)));

    /// <summary>
    /// After archiving or trashing: one notice with «Undo» that puts each note back in the state it had, so a slip of the menu costs one
    /// click instead of a trip to Manage notes. A note linked to a file adds that the file is untouched (what <see cref="NotifyLinkedFilesKept"/>
    /// says). Undo leaves alone a note that changed state again in the meantime (restored by hand, or by another device).
    /// </summary>
    internal void NotifyNotesLeft(IReadOnlyList<(Guid Id, NoteState Was)> notes, LinkedLeave leave)
    {
        if (notes.Count == 0 || leave == LinkedLeave.Deleted) return;
        var now = leave == LinkedLeave.Archived ? NoteState.Archived : NoteState.Trashed;
        var paths = notes.Select(n => LinkedNoteDisplay.PathOf(n.Id)).Where(path => path is not null).Select(path => path!).ToList();
        string message = paths.Count == 0
            ? (leave == LinkedLeave.Archived ? Strings.NotesArchivedToast(notes.Count) : Strings.NotesTrashedToast(notes.Count))
            : leave == LinkedLeave.Archived ? Strings.LinkedKeptArchived(paths.Count, paths[0]) : Strings.LinkedKeptTrashed(paths.Count, paths[0]);
        var undo = new ToastAction(Strings.Undo, () =>
        {
            foreach (var (id, was) in notes)
                if (_repository.GetById(id) is { } note && note.State == now) _repository.SetState(id, was);
            RefreshAll();
        }, Primary: true);
        ToastSink?.Invoke(new ToastContent(Strings.AppName, message, [undo], AutoDismiss: TimeSpan.FromSeconds(paths.Count == 0 ? 8 : 12)));
    }

    public void OpenSyncNotesSelector(Window owner)
    {
        if (_settings is null || _settingsService is null) return;

        var selector = new SyncNotesWindow(_repository, _settings, _settingsService)
        {
            Owner = owner
        };
        selector.ShowDialog();
    }

    /// <summary>
    /// Las ventanas de nota abiertas, en el orden del MAZO (el de las pestañas del dock), no en el de
    /// apertura. `_openNoteWindows` es un diccionario y su orden es el de inserción: repartir en ese
    /// orden hacía que la nota que caía en cada celda de una disposición pareciera aleatoria y que la
    /// cuadrícula no se correspondiera con el abanico. Con el mismo orden que el dock, la primera celda
    /// es la primera pestaña. Las que no estén en la vista actual (no pueden, porque las cierra
    /// <c>CloseNotesOutsideCurrentView</c>) quedarían al final, pero se deja la defensa por si algún
    /// día cambia esa regla.
    /// </summary>
    private List<NoteWindow> OpenWindowsInDeckOrder()
    {
        var deckOrder = NotesForCurrentDockView()
            .Select((note, index) => (note.Id, index))
            .ToDictionary(entry => entry.Id, entry => entry.index);

        return _openNoteWindows
            .OrderBy(pair => deckOrder.TryGetValue(pair.Key, out int index) ? index : int.MaxValue)
            .Select(pair => pair.Value)
            .ToList();
    }

    /// <summary>
    /// Reparte las notas abiertas con la plantilla elegida, todas en la misma pantalla: la del dock
    /// que pidió la acción, o <paramref name="targetMonitorKey"/> si se pidió otra de las que no
    /// tienen dock (ver <see cref="DockCount"/>).
    ///
    /// Antes agrupaba las ventanas por el monitor en el que estuvieran y repartía cada grupo en el
    /// suyo, así que con notas en las dos pantallas "cuadrícula" dejaba dos cuadrículas de una columna
    /// y no se veía ninguna disposición. Una disposición es una: si se pide desde un dock, o para una
    /// pantalla concreta, todas van ahí.
    /// </summary>
    private void ArrangeOpenNotes(
        NoteLayoutTemplate layout,
        EdgeDockWindow preferredDock,
        string? targetMonitorKey = null)
    {
        var monitors = MonitorEnumerator.EnumerateMonitors();
        if (MonitorLookup.TargetOrFallback(targetMonitorKey, preferredDock.MonitorKey, monitors) is not { } target)
        {
            return; // ni la pantalla pedida ni la del dock existen ahora mismo
        }

        if (layout == NoteLayoutTemplate.DockCascade)
        {
            CascadeOpenNotesNearDock(
                target.WorkArea, _settings?.DockEdge ?? EdgePosition.Right, NotesForCurrentDockView().Count);
            return;
        }

        var windows = OpenWindowsInDeckOrder();

        foreach (var window in windows)
        {
            if (window.WindowState == WindowState.Minimized)
            {
                window.WindowState = WindowState.Normal;
            }
            window.UpdateLayout();
        }

        // Con el dock en un lateral el abanico se lee de arriba abajo, así que las celdas se rellenan
        // por columnas para que la primera columna sea la primera tanda de pestañas. Con el dock
        // arriba o abajo, la lectura natural es por filas.
        bool columnMajor = (_settings?.DockEdge ?? EdgePosition.Right) is EdgePosition.Left or EdgePosition.Right;
        ArrangeWindowsOnMonitor(windows, target.WorkArea, layout, columnMajor);
    }

    private static void ArrangeWindowsOnMonitor(
        IReadOnlyList<NoteWindow> windows,
        WorkingArea area,
        NoteLayoutTemplate layout,
        bool columnMajor)
    {
        if (windows.Count == 0) return;

        double availableWidth = Math.Max(1, area.Width - TemplateMargin * 2);
        double availableHeight = Math.Max(1, area.Height - TemplateMargin * 2);
        var templateWindows = windows.Take(MaxTemplateNotes).ToList();
        var overflowWindows = windows.Skip(MaxTemplateNotes).ToList();

        switch (layout)
        {
            case NoteLayoutTemplate.Grid:
                int gridColumns = GridColumnsFor(
                    templateWindows.Count,
                    availableWidth,
                    availableHeight,
                    maxColumns: 4);
                PlaceInCells(templateWindows, area, TemplateMargin, availableWidth, availableHeight, gridColumns, columnMajor);
                break;

            case NoteLayoutTemplate.Columns:
                int columnCount = GridColumnsFor(
                    templateWindows.Count,
                    availableWidth,
                    availableHeight,
                    maxColumns: availableWidth >= availableHeight ? 3 : 2);
                PlaceInCells(templateWindows, area, TemplateMargin, availableWidth, availableHeight, columnCount, columnMajor);
                break;

            default:
                double maxWidth = windows.Max(window => Math.Max(window.Width, window.MinWidth));
                double maxHeight = windows.Max(window => Math.Max(window.Height, window.MinHeight));
                double step = Math.Min(
                    TemplateGap,
                    Math.Min(
                        availableWidth > maxWidth ? (availableWidth - maxWidth) / Math.Max(1, windows.Count - 1) : 0,
                        availableHeight > maxHeight ? (availableHeight - maxHeight) / Math.Max(1, windows.Count - 1) : 0));
                double totalWidth = maxWidth + step * (windows.Count - 1);
                double totalHeight = maxHeight + step * (windows.Count - 1);
                double startLeft = area.X + Math.Max(TemplateMargin, (area.Width - totalWidth) / 2);
                double startTop = area.Y + Math.Max(TemplateMargin, (area.Height - totalHeight) / 2);

                for (int index = 0; index < windows.Count; index++)
                {
                    SetWindowPosition(windows[index], area, startLeft + index * step, startTop + index * step);
                }
                break;
        }

        if (overflowWindows.Count > 0)
        {
            // Más allá del límite la plantilla deja de intentar comprimir la pantalla. Las notas
            // restantes siguen abiertas y se colocan en una pequeña cascada, con sus cabeceras
            // visibles, para que nunca parezca que han desaparecido.
            double overflowLeft = area.X + area.Width - TemplateMargin - overflowWindows.Max(window => window.Width);
            double overflowTop = area.Y + TemplateMargin;
            for (int index = 0; index < overflowWindows.Count; index++)
            {
                SetWindowPosition(
                    overflowWindows[index],
                    area,
                    overflowLeft - index * TemplateGap,
                    overflowTop + index * TemplateGap);
            }
        }
    }

    private static int GridColumnsFor(int count, double availableWidth, double availableHeight, int maxColumns)
    {
        if (count <= 1) return 1;

        bool landscape = availableWidth >= availableHeight;
        int columns = (int)Math.Ceiling(Math.Sqrt(count * availableWidth / availableHeight));

        // En una pantalla vertical conviene conservar una columna mientras haya pocas notas. En
        // una horizontal, dos notas ya forman una fila natural. A partir de ahí la raíz cuadrada
        // mantiene las celdas equilibradas sin crear filas excesivamente altas o anchas.
        if (count == 2) columns = landscape ? 2 : 1;
        else if (count == 3) columns = landscape ? 3 : 1;

        return Math.Clamp(columns, 1, Math.Min(maxColumns, count));
    }

    private static void PlaceInCells(
        IReadOnlyList<NoteWindow> windows,
        WorkingArea area,
        double margin,
        double availableWidth,
        double availableHeight,
        int columnCount,
        bool columnMajor)
    {
        int rowCount = (int)Math.Ceiling(windows.Count / (double)columnCount);
        double cellWidth = availableWidth / columnCount;
        double cellHeight = availableHeight / rowCount;

        for (int index = 0; index < windows.Count; index++)
        {
            int column = columnMajor ? index / rowCount : index % columnCount;
            int row = columnMajor ? index % rowCount : index / columnCount;
            var window = windows[index];
            double left = area.X + margin + column * cellWidth + (cellWidth - window.Width) / 2;
            double top = area.Y + margin + row * cellHeight + (cellHeight - window.Height) / 2;
            SetWindowPosition(window, area, left, top);
        }
    }

    private static void SetWindowPosition(NoteWindow window, WorkingArea area, double left, double top)
    {
        double targetLeft = Math.Clamp(
            left,
            area.X,
            Math.Max(area.X, area.X + area.Width - window.Width));
        double targetTop = Math.Clamp(
            top,
            area.Y,
            Math.Max(area.Y, area.Y + area.Height - window.Height));
        window.MoveToLayoutPosition(targetLeft, targetTop);
    }

    /// <summary>
    /// Coloca una nota recién creada cerca del borde del dock de la pantalla indicada. Es el reparto por defecto
    /// cuando la nota se abre en una pantalla que no es la del dock que la pidió:
    /// <see cref="EdgeDockWindow.PositionNoteWindow"/> la pega a ESE dock, que está en otra. El reparto
    /// definitivo (cascada, cuadrícula, columnas) lo hace <see cref="ArrangeOpenNotes"/> un momento
    /// después.
    /// </summary>
    private void PositionNearMonitorEdge(NoteWindow noteWindow, string monitorKey)
    {
        if (MonitorLookup.ForDeviceName(monitorKey, MonitorEnumerator.EnumerateMonitors()) is not { } monitor) return;

        var area = monitor.WorkArea;
        const double gap = 42;
        var edge = _settings?.DockEdge ?? EdgePosition.Right;
        double left = edge == EdgePosition.Left ? area.X + gap
            : edge == EdgePosition.Right ? area.X + area.Width - noteWindow.Width - gap
            : area.X + (area.Width - noteWindow.Width) / 2;
        double top = edge == EdgePosition.Top ? area.Y + gap
            : edge == EdgePosition.Bottom ? area.Y + area.Height - noteWindow.Height - gap
            : area.Y + (area.Height - noteWindow.Height) / 2;
        noteWindow.Left = Math.Clamp(left, area.X, Math.Max(area.X, area.X + area.Width - noteWindow.Width));
        noteWindow.Top = Math.Clamp(top, area.Y, Math.Max(area.Y, area.Y + area.Height - noteWindow.Height));
    }

    /// <summary>
    /// Cierra todas las notas que estén abiertas ahora mismo, sin importar cómo se abrieran (por el
    /// botón, o una a una a mano). <c>ToList()</c> antes de recorrer: cerrar cada ventana dispara su
    /// <c>Closed</c>, que se quita a sí misma de <c>_openNoteWindows</c> — recorrer el diccionario
    /// en directo mientras se modifica lanzaría.
    /// </summary>
    public void CloseAllNoteWindows()
    {
        foreach (var window in _openNoteWindows.Values.ToList())
        {
            window.Close();
        }
    }

    /// <summary>El tema de color elegido en Ajustes, o Clásico si no hay ajustes o el id no existe.</summary>
    internal NoteTheme ActiveTheme => NoteThemes.Resolve(_settings?.ActiveThemeId, _settings?.CustomThemes);

    /// <summary>
    /// El color de una nota que se va a crear. Mira la vista actual del dock y no todas las notas:
    /// en la vista de una etiqueta, las vecinas de la nota nueva son las de esa etiqueta.
    /// </summary>
    internal string NextNoteColor() => NoteColorAssigner.Assign(
        ActiveTheme,
        _settings?.NewNoteTone ?? NoteTone.Light,
        _settings?.ColorAssignment ?? NoteColorAssignment.RotateAvoidNeighbors,
        _settings?.FixedNoteColor,
        NotesForCurrentDockView().Select(note => note.Color).ToList());

    /// <summary>The colour rules imported notes follow: the same theme, tone and assignment as a new note, so an import looks like the rest.</summary>
    internal Aldune.Core.Importing.ImportColorPolicy ImportColorPolicy => new(
        ActiveTheme,
        _settings?.NewNoteTone ?? NoteTone.Light,
        _settings?.ColorAssignment ?? NoteColorAssignment.RotateAvoidNeighbors,
        _settings?.FixedNoteColor);

    /// <summary>
    /// Vuelve a colorear todas las notas activas con el tema, el tono y la regla actuales, en el
    /// orden del dock y como si se crearan una tras otra: así "rotar sin repetir el de al lado"
    /// deja un dock sin dos vecinas iguales. Archivadas y papelera no se tocan. Cada cambio es un
    /// SetColor normal, así que se sincroniza como si se hubiera hecho a mano.
    /// </summary>
    internal int ApplyThemeToActiveNotes()
    {
        var theme = ActiveTheme;
        var tone = _settings?.NewNoteTone ?? NoteTone.Light;
        var rule = _settings?.ColorAssignment ?? NoteColorAssignment.RotateAvoidNeighbors;
        var assigned = new List<string>();
        int changed = 0;

        foreach (var note in _repository.GetByState(NoteState.Active))
        {
            var color = NoteColorAssigner.Assign(theme, tone, rule, _settings?.FixedNoteColor, assigned);
            assigned.Add(color);
            if (string.Equals(color, note.Color, StringComparison.OrdinalIgnoreCase)) continue;

            _repository.SetColor(note.Id, color);
            if (_openNoteWindows.TryGetValue(note.Id, out var window)) window.ApplyExternalColor(color);
            changed++;
        }

        RefreshAll();
        return changed;
    }

    /// <summary>
    /// Una nota ha cambiado de color fuera de su propia ventana (menú de la pestaña del dock). Si está
    /// abierta se repinta: si no, seguiría con la cara, el borde y la tinta viejos hasta reabrirla.
    /// </summary>
    internal void NotifyNoteColorChanged(Guid noteId, string color)
    {
        if (_openNoteWindows.TryGetValue(noteId, out var window)) window.ApplyExternalColor(color);
    }

    /// <summary>How many active notes have their own choice for done tasks (their ⋯ menu), which overrides the device settings.</summary>
    internal int CountNotesWithOwnTaskPolicy() =>
        _repository.GetByState(NoteState.Active).Count(note => note.CompletedTasks != CompletedTasksPolicy.Default);

    /// <summary>Cuántas notas activas hay, para el mensaje de confirmación de Ajustes.</summary>
    internal int ActiveNoteCount => _repository.GetByState(NoteState.Active).Count;

    /// <summary>
    /// El botón "abrir todas" del dock, convertido en interruptor: si hay alguna nota abierta ahora
    /// mismo (todas o solo algunas — no importa cómo se llegara a ese estado), cierra todas; si no
    /// hay ninguna, las abre todas. Más predecible que un estado de tres vías ("ninguna/algunas/
    /// todas"): la pregunta que responde siempre es la misma, "¿hay algo abierto ahora mismo?".
    /// </summary>
    /// <summary>
    /// Notas que el dock está enseñando en este momento. En la vista por etiqueta son solo las de esa
    /// etiqueta, así que "abrir todas" desde ahí abre esas y no el mazo entero: desparramar por la
    /// pantalla notas que el usuario acaba de decidir no ver rompería el filtro que acaba de elegir.
    /// </summary>
    private IReadOnlyList<Note> NotesForCurrentDockView()
    {
        var tag = _settings?.DockTagFilter;
        if (_settings?.DockView == DockViewKind.Tag && !string.IsNullOrWhiteSpace(tag))
            return _repository.GetByTag(tag, NoteState.Active);

        return _repository.GetByState(NoteState.Active);
    }

    /// <summary>
    /// El botón "abrir todas" del dock, convertido en interruptor: si hay alguna nota abierta ahora
    /// mismo (todas o solo algunas — no importa cómo se llegara a ese estado), cierra todas; si no
    /// hay ninguna, las abre todas. Más predecible que un estado de tres vías ("ninguna/algunas/
    /// todas"): la pregunta que responde siempre es la misma, "¿hay algo abierto ahora mismo?".
    ///
    /// "Todas" significa las de la vista en curso: en la vista de una etiqueta el interruptor abre y
    /// cierra solo esas, igual que el resto de botones del pie. "Cerrar todas" del menú contextual
    /// sigue siendo global, porque ahí el usuario está pidiendo cerrarlo todo explícitamente.
    ///
    /// El dock que pide decide la pantalla: abrir desde la pestaña de un dock tiene que pintar en
    /// esa pantalla, no en la del cursor. Con dos docks, uno en cada monitor, el cursor casi nunca
    /// está sobre el dock que se acaba de pulsar — está sobre la pantalla donde se está trabajando —
    /// y adivinar por cursor abre las notas en el monitor equivocado.
    /// </summary>
    public void ToggleAllNotes(EdgeDockWindow requestingDock)
    {
        var view = NotesForCurrentDockView();
        var openInView = view.Where(note => IsNoteOpen(note.Id)).ToList();

        if (openInView.Count > 0)
        {
            // ToList antes de cerrar: cada Close dispara el Closed que la quita del diccionario, y
            // recorrerlo en directo mientras se modifica lanzaría.
            var windows = openInView.Select(note => _openNoteWindows[note.Id]).ToList();
            if (windows.Count < 3 || !SystemParameters.ClientAreaAnimation)
            {
                foreach (var window in windows) window.Close();
                return;
            }

            // They are gathered back one after another in deck order (a short ripple, 130 ms in all) instead of all in the same frame: each
            // closing note is photographed for its fade, and doing that for every note at once stalled the first frames of the animation.
            double step = Math.Min(30, 130.0 / (windows.Count - 1));
            for (int index = 0; index < windows.Count; index++)
            {
                var window = windows[index];
                if (index == 0) { window.Close(); continue; }
                var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(step * index) };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    if (_openNoteWindows.ContainsValue(window)) window.Close();
                };
                timer.Start();
            }
            return;
        }

        OpenAllNotes(requestingDock, _settings?.DefaultNoteLayout ?? NoteLayoutTemplate.Normal);
    }

    public void SetDefaultNoteLayout(NoteLayoutTemplate layout)
    {
        if (_settings is null) return;

        _settings.DefaultNoteLayout = layout;
        _settingsService?.Save(_settings);
    }

    /// <summary>
    /// Aviso de que el usuario acaba de arrastrar una nota a mano (ver <see cref="NoteWindow.OnGripMouseDown"/>).
    /// Si la disposición global activa era una plantilla automática (cascada, cuadrícula, columnas), deja de
    /// describir dónde está de verdad esa nota: sin este aviso, "Desplegar todas" volvía a recalcular esa
    /// disposición desde cero la próxima vez y sobrescribía la posición recién elegida a mano.
    /// </summary>
    internal void NoteMovedManually()
    {
        if (_settings is { DefaultNoteLayout: not NoteLayoutTemplate.Normal })
        {
            SetDefaultNoteLayout(NoteLayoutTemplate.Normal);
        }
    }

    internal void SuspendNotesAboveDockMenu()
    {
        _alwaysOnTopSuspensions++;
        if (_alwaysOnTopSuspensions > 1) return;

        _noteTopmostBeforeSuspension = _openNoteWindows.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Topmost);

        foreach (var window in _openNoteWindows.Values)
        {
            window.Topmost = false;
        }
    }

    internal void RestoreNotesAboveDockMenu()
    {
        if (_alwaysOnTopSuspensions == 0) return;

        _alwaysOnTopSuspensions--;
        if (_alwaysOnTopSuspensions > 0) return;

        if (_noteTopmostBeforeSuspension is not null)
        {
            foreach (var pair in _noteTopmostBeforeSuspension)
            {
                if (_openNoteWindows.TryGetValue(pair.Key, out var window))
                {
                    window.Topmost = pair.Value;
                }
            }
        }

        _noteTopmostBeforeSuspension = null;
    }

    /// <summary>
    /// Deja una ventana propia (gestor de notas, Ajustes, conflictos) por encima de todo durante su
    /// vida útil.
    ///
    /// Las notas y los docks son <c>Topmost</c> porque ese es el comportamiento de un post-it, así que
    /// una ventana de la app que no lo fuera quedaba siempre debajo y había que pulsarla dos veces:
    /// la primera la abría detrás de las notas, la segunda la activaba. Aquí se apartan las notas
    /// mientras la ventana vive (mismo mecanismo que ya usaba el menú de una pestaña del dock) y se
    /// sube la ventana al frente de la capa superior.
    ///
    /// La suspensión se toma una sola vez por ventana y se devuelve sola al cerrarse. Antes se tomaba
    /// en cada llamada, y esto se llama también al pulsar "Gestionar notas" o "Ajustes" con la
    /// ventana ya abierta: el contador subía dos veces, bajaba una al cerrar, y las notas se quedaban
    /// sin "siempre encima" hasta reiniciar la app.
    ///
    /// Solo mientras está activa: al cambiar a otra aplicación deja la capa superior (ver
    /// <see cref="OnAppWindowDeactivated"/>). Antes seguía encima de todo, y al pulsar "Descargar"
    /// desde Ajustes el selector de idioma del instalador quedaba tapado por Ajustes y el gestor.
    /// </summary>
    internal void RaiseAppWindow(Window window)
    {
        // Minimizada no se ve aunque se active: se restaura (pulsar «Ajustes» o «Gestionar notas» con la ventana ya abierta y minimizada la trae de vuelta).
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        if (_windowsAboveNotes.Add(window))
        {
            SuspendNotesAboveDockMenu();
            window.Closed += (_, _) => ReleaseAppWindow(window);
            window.Deactivated += OnAppWindowDeactivated;
            window.Activated += OnAppWindowActivated;
        }
        window.Activate();
        NativeMethods.RaiseTopmostWindow(window);
        NativeMethods.ForceActivate(window);
    }

    private static void OnAppWindowDeactivated(object? sender, EventArgs e)
    {
        if (sender is not Window window) return;

        window.Topmost = false;
        // Al recibir Deactivated la activación aún está a medias y el primer plano puede no ser
        // todavía la ventana nueva: se coloca cuando Windows ha terminado de cambiarlo.
        window.Dispatcher.BeginInvoke(DispatcherPriority.Background,
            () => { if (!window.IsActive) NativeMethods.PlaceBelowForegroundOfOtherApp(window); });
    }

    private static void OnAppWindowActivated(object? sender, EventArgs e)
    {
        if (sender is not Window { Topmost: false } window) return;

        window.Topmost = true;
        NativeMethods.RaiseTopmostWindow(window);
    }

    private void ReleaseAppWindow(Window window)
    {
        if (_windowsAboveNotes.Remove(window)) RestoreNotesAboveDockMenu();
    }

    /// <summary>
    /// Abre todas las notas de la vista en cascada junto al dock que pidió la acción — solapadas en
    /// diagonal desde el canto del dock, en el orden del mazo. Es la opción "Cascada junto al dock"
    /// del menú del dock: la forma rápida de recoger el escritorio sin decidir una disposición (para
    /// una disposición pensada están "Cuadrícula" y "Columnas").
    ///
    /// Va en la pantalla del dock que la pidió (o <paramref name="targetMonitorKey"/> si se eligió
    /// otra), igual que el resto de disposiciones del menú.
    /// </summary>
    internal void CascadeNotesNearDock(EdgeDockWindow requestingDock, string? targetMonitorKey = null)
    {
        var monitors = MonitorEnumerator.EnumerateMonitors();
        if (MonitorLookup.TargetOrFallback(targetMonitorKey, requestingDock.MonitorKey, monitors) is not { } target)
        {
            return; // ni la pantalla pedida ni la del dock existen ahora mismo
        }

        foreach (var note in NotesForCurrentDockView())
        {
            if (!IsNoteOpen(note.Id))
                OpenOrActivateNote(note, requestingDock, targetMonitorKey: target.DeviceName, arrangeAfterOpen: false);
        }

        int deckSize = NotesForCurrentDockView().Count;
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            CascadeOpenNotesNearDock(target.WorkArea, _settings?.DockEdge ?? EdgePosition.Right, deckSize)));
    }

    /// <summary>
    /// Devuelve UNA nota al sitio que le toca en la "Cascada junto al dock" (el de su turno en el mazo),
    /// en la pantalla donde está ahora. Es la versión de una sola nota de esa plantilla: quien movió una
    /// nota lejos y la quiere de vuelta no tiene por qué recolocar todas las demás. Va por
    /// <see cref="SetWindowPosition"/>, así que es un movimiento del coordinador (animado, sin guardar
    /// posiciones a mitad de camino).
    /// </summary>
    internal void ReturnNoteToDock(NoteWindow window, Guid noteId)
    {
        var monitors = MonitorEnumerator.EnumerateMonitors();
        // La pantalla donde está la nota; si ya no hay ninguna que la contenga, la de algún dock.
        var found = MonitorLookup.MonitorAt(window.Left, window.Top, window.Width, window.Height, monitors)
            ?? _docks.Select(d => MonitorLookup.TargetOrFallback(null, d.MonitorKey, monitors)).FirstOrDefault(m => m is not null);
        if (found is not { } monitor) return;

        var deck = NotesForCurrentDockView();
        // El turno entre las notas ABIERTAS, en el orden del mazo: sola es la primera (el mismo sitio donde se
        // abre una nota suelta), y con otras abiertas ocupa su escalón de la cascada.
        int index = Math.Max(0, OpenWindowsInDeckOrder().IndexOf(window));

        if (window.WindowState != WindowState.Normal) window.WindowState = WindowState.Normal;
        var (left, top) = NoteCascade.Position(
            monitor.WorkArea, _settings?.DockEdge ?? EdgePosition.Right, Math.Max(1, deck.Count),
            window.Width, window.Height, index, _settings?.DockAlignment ?? DockAlignment.Center,
            DockDesigns.MetricsFor(_settings?.DockDesign ?? DockDesign.Classic, _settings?.DockEdge ?? EdgePosition.Right));
        SetWindowPosition(window, monitor.WorkArea, left, top);
        NativeMethods.ForceActivate(window);
    }

    /// <summary>
    /// Cascada junto al dock que indica <paramref name="edge"/>, dejando libre el hueco donde se
    /// despliega su abanico (ver <see cref="NoteCascade"/>). Cada ventana deja asomar la cabecera de la
    /// anterior (el paso es menor que la ventana), así que es fácil coger cualquiera sin adivinar qué
    /// hay debajo. Con muchas notas la cascada se comprime a partir de la sexta: no hay pantalla donde
    /// quepa una en escalera eterna de una en una.
    /// </summary>
    private void CascadeOpenNotesNearDock(WorkingArea area, EdgePosition edge, int deckSize)
    {
        // ToList antes de mover: fijar Left/Top dispara LocationChanged, que puede tocar la posición
        // mientras se recorre el diccionario. Orden del mazo, igual que las plantillas: la cascada lee
        // la primera pestaña más cerca del dock y así sucesivamente.
        var windows = OpenWindowsInDeckOrder();
        if (windows.Count == 0) return;

        for (int index = 0; index < windows.Count; index++)
        {
            var window = windows[index];
            if (window.WindowState != WindowState.Normal) window.WindowState = WindowState.Normal;

            var (left, top) = NoteCascade.Position(area, edge, deckSize, window.Width, window.Height, index,
                _settings?.DockAlignment ?? DockAlignment.Center, DockDesigns.MetricsFor(_settings?.DockDesign ?? DockDesign.Classic, edge));
            SetWindowPosition(window, area, left, top);
        }

        // El apilado también es parte de la cascada: cada nota tapa el cuerpo de la anterior y deja
        // asomar su cabecera. Abriéndolas desde cerradas sale solo (cada una se activa al abrirse, en
        // orden del mazo), pero si ya estaban abiertas —por ejemplo en columnas, donde se tocó alguna—
        // conservaban el apilado de antes y la última activada tapaba las cabeceras de las demás.
        // Se fija aquí para que la cascada sea idéntica venga de donde venga.
        foreach (var window in windows)
            NativeMethods.BringToTopWithoutActivating(window);
        NativeMethods.ForceActivate(windows[^1]);
    }

    /// <summary>Sends the person to the setting a colour notice talks about: «Same colour on all notes» when that is what hides the colour, the look otherwise.</summary>
    public void OpenColorNoticeSetting(bool uniform)
    {
        if (uniform) OpenSettings("Appearance", "UniformColorCheck");
        else OpenSettings("Appearance");
    }

    internal void OpenJoinLink(string link)
    {
        OpenSettings("Sync");
        _settingsWindow?.OpenJoinLink(link);
    }

    /// <summary>Abre Ajustes (o la trae al frente), en <paramref name="page"/> si se indica: por
    /// ejemplo, el clic derecho en el botón de sincronizar del dock va directo a Sincronización.</summary>
    public void OpenSettings(string? page = null, string? option = null)
    {
        if (_openingSettings) return;

        if (_settingsWindow is not null && !WindowCloseAnimation.IsClosing(_settingsWindow))
        {
            if (page is not null) _settingsWindow.ShowOption(page, option);
            RaiseAppWindow(_settingsWindow);
            return;
        }

        if (SettingsWindowFactory is null) return;

        _openingSettings = true;
        try
        {
            var settingsDock = DockNearCursor();
            var created = SettingsWindowFactory();
            if (page is not null) created.ShowOption(page, option);
            _settingsWindow = created;
            if (settingsDock is not null) settingsDock.PlaceFixedWindowOnThisMonitor(created);
            else
            {
                // No dock yet (they are being rebuilt after a screen change): centred on the main screen rather than wherever Windows
                // drops a «Manual» window with no position.
                created.Height = Math.Min(created.Height, SystemParameters.WorkArea.Height * 0.9);
                created.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            created.Closed += (_, _) =>
            {
                if (ReferenceEquals(_settingsWindow, created)) _settingsWindow = null;
            };
            created.Show();
            created.PlayOpenAnimation();
            RaiseAppWindow(created);
            // Solo protege la construcción: antes se quedaba en true mientras Ajustes estuviera
            // abierta, y pulsar "Ajustes" otra vez no la traía al frente.
            _openingSettings = false;
        }
        catch
        {
            // Si llegó a subirse, la suspensión de las notas se devuelve aquí: la ventana no se va a
            // cerrar por el camino normal. Si estalló antes, no hay nada que devolver.
            if (_settingsWindow is not null) ReleaseAppWindow(_settingsWindow);
            _settingsWindow = null;
            _openingSettings = false;
            throw;
        }
    }

    /// <summary>
    /// ¿Tiene esta nota un conflicto de sync guardado sin resolver? Es independiente de si el aspecto muestra la señal ▂▄▆█: un conflicto guarda la
    /// única copia de la versión perdida, así que la nota lo dice siempre que la sync esté activa.
    /// </summary>
    internal bool NoteHasSyncConflict(Guid noteId) => _settings?.SyncEnabled == true && _repository.HasSyncConflict(noteId);

    /// <summary>Estado de la señal de sincronización de una nota (ver <see cref="NoteSyncSignal"/>).</summary>
    internal SyncSignalState SyncSignalFor(Guid noteId)
    {
        if (_settings is null || _repository.GetById(noteId) is not { } note) return SyncSignalState.Hidden;
        bool hasConflict = _repository.HasSyncConflict(noteId);
        var localOnly = _repository.GetUnsyncedLinkedNoteIds();
        var keys = SyncProfileStore.BaseKeysCovering(_settings, note, localOnly);
        return NoteSyncSignal.For(note, _settings, _repository.GetSyncBase(noteId, keys), hasConflict, localOnly);
    }

    /// <summary>Tras cambiar una opción de aspecto de las notas: notas abiertas, docks y gestor.</summary>
    /// <param name="softDocks">The change is only in how things look: the docks take it up through <see cref="ReloadDocksLook"/> (a soft fade) instead of an
    /// immediate rebuild of their tabs, which would cut that fade short.</param>
    public void RefreshNoteAppearance(bool softDocks = false)
    {
        foreach (var window in _openNoteWindows.Values) window.ReapplyAppearance();
        if (softDocks) ReloadDocksLook();
        else RefreshAll();
    }

    /// <summary>
    /// After the settings of the wheel change: if the dock shows a view that WAS a stop of the wheel and no longer is (its switch was turned off, or its
    /// tag was left out; a view chosen by hand that was never a stop is left alone), it moves on to the next stop now, with the swap of any change of view, instead of staying on it until the wheel is used.
    /// </summary>
    public void EnsureDockViewIsAWheelStop(DockViewCycle.Stops before) => _docks.FirstOrDefault()?.EnsureViewIsAnEnabledWheelStop(before);

    /// <summary>Everything was repainted after notes or tags changed: Settings re-reads the tag lists it shows (wheel tags, sync by tag).</summary>
    public event Action? NotesRefreshed;

    public void RefreshAll()
    {
        foreach (var dock in _docks) dock.Refresh();
        // Después de los docks: su Refresh recalcula el canal de cada nota, y la ventana abierta tiene
        // que mostrar el mismo que su pestaña.
        foreach (var window in _openNoteWindows.Values) window.RefreshChannel();
        _notesManagerWindow?.Refresh();
        _linkedWatch?.Refresh();
        NotesRefreshed?.Invoke();
    }

    /// <param name="save">False cuando quien llama ya ha guardado los ajustes (importar configuración):
    /// un segundo guardado que fallase dejaría las notas sin cerrar ni repintar.</param>
    public void SetDockView(DockViewKind view, string? tag = null, bool save = true)
    {
        if (_settings is null) return;
        _settings.DockView = view;
        _settings.DockTagFilter = view == DockViewKind.Tag ? tag : null;
        if (save) _settingsService?.Save(_settings);

        FlushDockViewRefresh();
    }

    // A wheel turning over the dock changes the view several times in a row, and every rebuild of the list costs about 1.5 ms per tab
    // (40 ms with 10 notes, 240 ms with 150). The first notch of a burst refreshes at once; the ones that follow only change the setting
    // (so the label and the next step are right) and the list is rebuilt once the wheel pauses.
    private static readonly TimeSpan ViewBurstGap = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan ViewRefreshQuiet = TimeSpan.FromMilliseconds(90);
    private static readonly TimeSpan ViewRefreshMaxDelay = TimeSpan.FromMilliseconds(300);
    private DispatcherTimer? _viewRefreshTimer;
    private DateTime _lastViewChange = DateTime.MinValue;
    private DateTime _viewRefreshPendingSince;
    private bool _viewRefreshPending;

    /// <summary><see cref="SetDockView"/> for a wheel gesture: chained changes are grouped into one rebuild (see above).</summary>
    public void SetDockViewCoalesced(DockViewKind view, string? tag = null)
    {
        if (_settings is null) return;
        var now = DateTime.UtcNow;
        bool inBurst = now - _lastViewChange < ViewBurstGap;
        _lastViewChange = now;
        if (!inBurst && !_viewRefreshPending)
        {
            SetDockView(view, tag);
            return;
        }

        _settings.DockView = view;
        _settings.DockTagFilter = view == DockViewKind.Tag ? tag : null;
        _settingsService?.Save(_settings);
        if (!_viewRefreshPending) { _viewRefreshPending = true; _viewRefreshPendingSince = now; }
        if (now - _viewRefreshPendingSince >= ViewRefreshMaxDelay)
        {
            FlushDockViewRefresh();
            return;
        }
        _viewRefreshTimer ??= new DispatcherTimer(DispatcherPriority.Input);
        _viewRefreshTimer.Stop();
        _viewRefreshTimer.Interval = ViewRefreshQuiet;
        _viewRefreshTimer.Tick -= OnViewRefreshTimer;
        _viewRefreshTimer.Tick += OnViewRefreshTimer;
        _viewRefreshTimer.Start();
    }

    private void OnViewRefreshTimer(object? sender, EventArgs e) => FlushDockViewRefresh();

    private void FlushDockViewRefresh()
    {
        _viewRefreshTimer?.Stop();
        _viewRefreshPending = false;
        CloseNotesOutsideCurrentView();
        // Before RefreshAll, which reloads the manager's rows: that way the list changes once, with its entrance, not twice.
        if (_settings is not null) _notesManagerWindow?.ApplyDockView(_settings.DockView, _settings.DockTagFilter);
        RefreshAll();
    }

    /// <summary>The dock's current view, for the Manage notes window to decide what its tabs ask of it (see <see cref="ManagerDockSync"/>).</summary>
    internal DockViewKind CurrentDockView => _settings?.DockView ?? DockViewKind.Active;

    internal DockViewCycle.Stops WheelStops => _settings?.WheelStops ?? new DockViewCycle.Stops();

    /// <summary>The manager's state/tag filter was changed by the user: the dock shows the same view (no-op if it already does).</summary>
    internal void SetDockViewFromManager(DockViewKind view, string? tag)
    {
        if (_settings is null) return;
        if (_settings.DockView == view && string.Equals(_settings.DockTagFilter, view == DockViewKind.Tag ? tag : null, StringComparison.OrdinalIgnoreCase)) return;
        SetDockView(view, tag);
    }

    /// <summary>
    /// Cierra las notas abiertas que ya no pertenecen a la vista en curso del dock. Cambiar de vista o
    /// de etiqueta es cambiar de mesa de trabajo: una nota abierta que ya no está en lo que el dock
    /// enseña cerraría sola su ventana — se guarda al cerrar, no se pierde nada — en vez de quedarse en
    /// la pantalla representando un filtro que el dock ya no aplica. Lo pidió el usuario para el cambio
    /// entre etiquetas; la regla es la misma para cualquier vista.
    ///
    /// ToList antes de cerrar: cada Close dispara el Closed que la quita del diccionario.
    /// </summary>
    private void CloseNotesOutsideCurrentView()
    {
        var inView = NotesForCurrentDockView().Select(note => note.Id).ToHashSet();

        foreach (var window in _openNoteWindows.Values
                     .Where(window => !inView.Contains(window.Note.Id))
                     .ToList())
        {
            window.Close();
        }
    }

    /// <summary>
    /// Activa o desactiva el sondeo automático según los ajustes actuales. Con
    /// <paramref name="firstRunIn"/> (el arranque) la primera sincronización no espera al intervalo
    /// entero: así lo que se escribió en otro equipo llega antes de ponerse a editar una copia vieja, y
    /// el borrado automático de tareas, que espera a la primera sync (<see cref="TaskPruningAllowed"/>),
    /// no se queda parado hasta 15 minutos o más.
    /// </summary>
    public void ConfigureAutomaticSync(TimeSpan? firstRunIn = null)
    {
        _autoSyncTimer?.Dispose();
        _autoSyncTimer = null;

        if (_syncService is null || _settings is null) return;

        // El sondeo cubre todos los perfiles activados (SyncService.Synchronize los recorre), no solo el elegido en
        // Ajustes. Los campos sueltos de _settings son los del elegido y los demás se leen de la lista, así que se
        // vuelca primero el elegido. El intervalo es el más corto de los perfiles automáticos.
        SyncProfileStore.SaveActiveFromLegacy(_settings);
        var automatic = _settings.SyncProfiles.Where(profile => profile is { SyncEnabled: true, SyncAutomatically: true }).ToList();
        if (automatic.Count == 0) return;

        int minutes = Math.Clamp(automatic.Min(profile => profile.SyncIntervalMinutes), 1, 1440);
        _autoSyncTimer = new System.Threading.Timer(_ =>
        {
            // Este callback corre en un hilo del pool: una excepción que se escape aquí cierra la aplicación
            // entera, y una sincronización en segundo plano nunca debe poder hacerlo. Synchronize ya devuelve los
            // fallos esperados como resultado; esto cubre lo que no se haya previsto. Si la aplicación se está
            // cerrando, no hay a quién avisar.
            try
            {
                var result = RunSyncTracked(automaticOnly: true);
                if (Application.Current?.Dispatcher is not { } dispatcher) return;
                // Con varios perfiles un fallo (otro sin red) no quita que los demás hayan traído cambios: hay que repintar igual.
                if (result.Succeeded || result.AppliedChanges)
                    dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => AfterSync(result.Succeeded)));
                if (!result.Succeeded)
                    dispatcher.BeginInvoke(DispatcherPriority.Background, () => PlaySound(SoundEvent.SyncFailed));
            }
            catch (Exception ex)
            {
                AppLog.Write("sync", "la sincronización automática falló sin controlar: " + ex.GetType().Name + ": " + ex.Message);
            }
        }, null, firstRunIn ?? TimeSpan.FromMinutes(minutes), TimeSpan.FromMinutes(minutes));
    }

    private int _syncRuns;
    private DateTimeOffset? _lastSyncAttemptAt;

    /// <summary>Hay una pasada de sync en curso (la de cualquier origen). Las ventanas de nota lo enseñan como «Sincronizando…».</summary>
    public bool SyncInProgress => Volatile.Read(ref _syncRuns) > 0;

    /// <summary>Una pasada empieza o termina. Se avisa en el hilo de la interfaz.</summary>
    public event Action? SyncProgressChanged;

    /// <summary>
    /// The sync state shown in Settings changed outside it (a pass finished, a conflict was resolved or dismissed): an open Settings window
    /// re-reads its conflicts and last-sync lines instead of keeping what it read when it was opened. UI thread.
    /// </summary>
    public event Action? SyncStateChanged;

    public void NotifySyncStateChanged() => SyncStateChanged?.Invoke();

    private void RaiseSyncProgressChanged()
    {
        if (Application.Current?.Dispatcher is { } dispatcher)
            dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => SyncProgressChanged?.Invoke()));
    }

    /// <summary>Toda pasada pasa por aquí para que se sepa que hay una en curso y desde cuándo.</summary>
    private SyncResult RunSyncTracked(bool automaticOnly = false)
    {
        Interlocked.Increment(ref _syncRuns);
        _lastSyncAttemptAt = DateTimeOffset.UtcNow;
        RaiseSyncProgressChanged();
        try
        {
            return _syncService!.Synchronize(automaticOnly);
        }
        finally
        {
            Interlocked.Decrement(ref _syncRuns);
            RaiseSyncProgressChanged();
            if (Application.Current?.Dispatcher is { } stateDispatcher)
                stateDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(NotifySyncStateChanged));
        }
    }

    /// <summary>
    /// Al abrir una nota se trae antes lo escrito en otro equipo (ver <see cref="NoteOpenSync"/>). En segundo plano y sin sonido: no se
    /// bloquea la edición, y si llega algo y no se ha tocado, las ventanas se repintan al terminar.
    /// </summary>
    /// <summary>Al borrar un perfil de sync se olvidan sus bases y conflictos (si no, la señal de sync de sus notas se queda en pendiente).</summary>
    public void ForgetSyncProfile(string baseKey) => _repository.DeleteSyncProfile(baseKey);

    private System.Threading.Timer? _editSyncTimer;

    /// <summary>
    /// A note's text was just saved: push it to the other devices after a quiet period (see <see cref="LocalEditSync"/>) instead of waiting for
    /// the polling interval. Each save re-arms the timer, so a burst of typing makes one pass.
    /// </summary>
    public void NoteSaved()
    {
        if (_syncService is null || _settings is null) return;
        if (!_settings.SyncProfiles.Any(profile => profile is { SyncEnabled: true, SyncAutomatically: true })) return;

        var delay = LocalEditSync.DelayUntilRun(_lastSyncAttemptAt, DateTimeOffset.UtcNow);
        if (_editSyncTimer is null) _editSyncTimer = new System.Threading.Timer(_ => RunEditSync(), null, delay, Timeout.InfiniteTimeSpan);
        else _editSyncTimer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void RunEditSync()
    {
        try
        {
            // A pass already running will not carry an edit saved after it read the notes: try again once it is done.
            if (SyncInProgress) { _editSyncTimer?.Change(LocalEditSync.QuietPeriod, Timeout.InfiniteTimeSpan); return; }
            var result = RunSyncTracked(automaticOnly: true);
            if ((result.Succeeded || result.AppliedChanges) && Application.Current?.Dispatcher is { } dispatcher)
                dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => AfterSync(result.Succeeded, silent: true)));
        }
        catch (Exception ex)
        {
            AppLog.Write("sync", "la sync tras guardar una nota falló sin controlar: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private DispatcherTimer? _openNotePoll;

    /// <summary>
    /// While any note window is open, pulls what other devices wrote every <see cref="OpenNoteLiveSync.Interval"/>: a shared note kept open
    /// on two devices would otherwise drift until the next save or the slow polling interval, and end in a conflict. Runs on the UI thread,
    /// where <c>_openNoteWindows</c> lives; the pass itself goes to the pool.
    /// </summary>
    private void EnsureOpenNotePoll()
    {
        if (_openNotePoll is not null) return;
        _openNotePoll = new DispatcherTimer { Interval = OpenNoteLiveSync.Interval };
        _openNotePoll.Tick += (_, _) => SyncForOpenedNote(requireOpenNote: true);
        _openNotePoll.Start();
    }

    public void SyncForOpenedNote(bool requireOpenNote = false)
    {
        if (_syncService is null || _settings is null) return;
        // Solo con algún perfil activado Y automático: quien eligió sincronizar a mano no quiere que cada apertura de nota llame al servidor.
        bool configured = _settings.SyncProfiles.Any(profile => profile is { SyncEnabled: true, SyncAutomatically: true });
        if (requireOpenNote
                ? !OpenNoteLiveSync.ShouldRun(_openNoteWindows.Count, configured, _lastSyncAttemptAt, DateTimeOffset.UtcNow, SyncInProgress)
                : !NoteOpenSync.ShouldRun(configured, _lastSyncAttemptAt, DateTimeOffset.UtcNow, SyncInProgress)) return;
        Task.Run(() =>
        {
            try
            {
                var result = RunSyncTracked(automaticOnly: true);
                if ((result.Succeeded || result.AppliedChanges) && Application.Current?.Dispatcher is { } dispatcher)
                    dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => AfterSync(result.Succeeded, silent: true)));
            }
            catch (Exception ex)
            {
                AppLog.Write("sync", "la sync al abrir una nota falló sin controlar: " + ex.GetType().Name + ": " + ex.Message);
            }
        });
    }

    /// <summary>Sincroniza y repinta las ventanas abiertas con los datos que haya ganado el merge.</summary>
    public SyncResult Synchronize()
    {
        if (_syncService is null) return new(0, 0, 0, 0, "Sync is not available.");
        var result = RunSyncTracked();
        if (result.Succeeded || result.AppliedChanges)
        {
            if (Application.Current.Dispatcher.CheckAccess()) AfterSync(result.Succeeded);
            else Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => AfterSync(result.Succeeded)));
        }
        if (!result.Succeeded)
        {
            PlaySound(SoundEvent.SyncFailed);
        }
        return result;
    }

    public void Dispose()
    {
        _autoSyncTimer?.Dispose();
        _autoSyncTimer = null;
        _editSyncTimer?.Dispose();
        _editSyncTimer = null;
        _openNotePoll?.Stop();
        _openNotePoll = null;
        _linkedWatch?.Dispose();
        _linkedWatch = null;
    }
}
