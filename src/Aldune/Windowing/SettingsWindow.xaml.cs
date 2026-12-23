using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Aldune.Core;
using Aldune.Interop;
using Aldune.Resources;

namespace Aldune.Windowing;

/// <summary>
/// Los ajustes de la app. Existe porque el sitio de un ajuste no es ni el menú contextual de la
/// bandeja (donde nadie lo busca) ni la cabecera del gestor de notas, donde el interruptor de
/// arranque competía visualmente con los filtros y parecía uno más.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly AppSettings _settings;
    private readonly GlobalHotkey _hotkey;
    private readonly GlobalHotkey? _recentHotkey;
    private readonly GlobalHotkey? _managerHotkey;
    private readonly GlobalHotkey? _quickFindHotkey;
    private readonly AppCoordinator? _coordinator;
    private readonly SyncService? _syncService;
    private readonly Action? _checkForUpdates;
    private bool _recording;
    // Qué atajo está escuchando el botón de grabar: el de crear nota o el de abrir la última.
    private bool _recordingRecent;
    // Y el tercero: abrir la lista de notas.
    private bool _recordingManager;
    // And the fourth: the quick-find palette.
    private bool _recordingQuickFind;
    private bool _syncUiReady;
    private bool _loadingSyncProfile;

    // Constructor interno, no publico: GlobalHotkey es internal, y la ventana solo se crea desde
    // AppCoordinator.SettingsWindowFactory. El XAML generado solo llama a InitializeComponent, asi
    // que no necesita un constructor accesible desde fuera.
    internal SettingsWindow(
        SettingsService settingsService,
        AppSettings settings,
        GlobalHotkey hotkey,
        AppCoordinator? coordinator = null,
        SyncService? syncService = null,
        Action? checkForUpdates = null,
        GlobalHotkey? recentHotkey = null,
        GlobalHotkey? managerHotkey = null,
        GlobalHotkey? quickFindHotkey = null)
    {
        InitializeComponent();
        PageScroller.ScrollChanged += (_, _) => UpdatePageFades();
        AboutLogo.Source = ToastWindow.LoadLogo();
        // Con «Tamaño del texto» al 130 o 150 % la ventana crece con él (ver ThemeManager.ScaleWindowToText).
        ThemeManager.ScaleWindowToText(this);
        NativeMethods.CloakUntilFirstFrame(this);
        WindowCloseAnimation.Attach(this);
        _settingsService = settingsService;
        _settings = settings;
        _hotkey = hotkey;
        _recentHotkey = recentHotkey;
        _managerHotkey = managerHotkey;
        _quickFindHotkey = quickFindHotkey;
        _coordinator = coordinator;
        if (coordinator is not null)
        {
            // The dock's own menus change «keep open» and the view-name mode: show the new value here without reopening Settings.
            coordinator.DockSettingsChanged += OnDockSettingsChanged;
            Closed += (_, _) => coordinator.DockSettingsChanged -= OnDockSettingsChanged;
            // A background pass or the conflicts window changes what the Sync page says (conflicts, last sync): refresh it live.
            coordinator.SyncStateChanged += OnSyncStateChanged;
            Closed += (_, _) => coordinator.SyncStateChanged -= OnSyncStateChanged;
            // A tag created, renamed or deleted in Manage notes (or a note that brings a new one) while Settings is open.
            coordinator.NotesRefreshed += OnNotesRefreshed;
            Closed += (_, _) => coordinator.NotesRefreshed -= OnNotesRefreshed;
        }
        _syncService = syncService;
        _checkForUpdates = checkForUpdates;

        StartupCheck.IsChecked = StartupRegistration.IsEnabled();
        // El mismo camino que tras importar una configuración: un ajuste nuevo con control propio se
        // añade allí una vez y sale bien en los dos casos.
        RefreshControlsFromSettings(languageChanged: false);
        PopulateMonitors();
        PopulateLanguages();
        // The page where it was left, but only for a while: opened again hours later it starts at General.
        ShowPage(DateTime.UtcNow - s_lastPageAt < LastPageMemory ? s_lastPage : "General");
        SyncProfileStore.Ensure(_settings);
        PopulateSyncProfiles();
        PopulateSyncTags();
        LoadSyncProfileFields();
        _syncUiReady = true;

        PreviewKeyDown += OnPreviewKeyDown;
        // Esc cierra Ajustes. En KeyDown, no en Preview: mientras se graba un atajo, o con un
        // desplegable abierto, el Esc ya lo ha consumido quien toca y no llega aquí.
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || e.Handled) return;
            e.Handled = true;
            Close();
        };

        SourceInitialized += (_, _) =>
            NativeMethods.ApplyRoundedCorners(new WindowInteropHelper(this).Handle);
        MaximizeHook.Install(this);
    }

    private static readonly TimeSpan OpenDuration = TimeSpan.FromMilliseconds(180);

    internal void PlayOpenAnimation()
    {
        if (!SystemParameters.ClientAreaAnimation) return;

        ((UIElement)Content).BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, OpenDuration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        });
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnCheckForUpdatesClick(object sender, RoutedEventArgs e) => _checkForUpdates?.Invoke();

    private void OnExitClick(object sender, RoutedEventArgs e) =>
        Application.Current.Shutdown();

    /// <summary>The news of the last few versions (up to and including the running one), on demand.</summary>
    private void OnWhatsNewClick(object sender, RoutedEventArgs e)
    {
        var current = Version.Parse(AppInfo.Version);
        var recent = WhatsNew.Versions.Where(v => v <= current).OrderByDescending(v => v).Take(3).ToList();
        AppDialog.Show(this, WhatsNew.Compose(recent), Strings.WhatsNewTitle(AppInfo.Version), MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OnRestartClick(object sender, RoutedEventArgs e)
    {
        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable)) return;

        _settingsService.Save(_settings);
        Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true });
        Application.Current.Shutdown();
    }

    private void OnInterfaceModeClick(object sender, RoutedEventArgs e)
    {
        _settings.SimplifiedMode = !_settings.SimplifiedMode;
        _settingsService.Save(_settings);
        UpdateInterfaceModeUi();
    }

    /// <summary>
    /// El modo simplificado deja lo esencial: arranque, atajo e idioma; en qué pantalla y borde va el
    /// dock; y el tema de colores. Esconde las páginas de notas y tareas y de sincronización, y lo avanzado
    /// del dock y de los colores. Antes escondía todos los ajustes, aunque su texto dijera "deja lo
    /// esencial". Los valores por defecto de lo escondido ya valen para empezar.
    /// </summary>
    private void UpdateInterfaceModeUi()
    {
        var advanced = _settings.SimplifiedMode ? Visibility.Collapsed : Visibility.Visible;
        NavNotes.Visibility = advanced;
        NavSounds.Visibility = advanced;
        NavSync.Visibility = advanced;
        DockDesignPanel.Visibility = advanced;
        DockWheelPanel.Visibility = advanced;
        DockBehaviorPanel.Visibility = advanced;
        NotesLookAdvancedPanel.Visibility = advanced;
        ThemeAdvancedPanel.Visibility = advanced;
        InterfaceModeButton.Content = _settings.SimplifiedMode
            ? Strings.SwitchToCompleteMode
            : Strings.SwitchToSimplifiedMode;

        if (_currentPage is { } page && PageNav(page).Visibility != Visibility.Visible) ShowPage("General");
    }

    /// <summary>La última página vista en esta sesión: al reabrir Ajustes se vuelve a ella.</summary>
    private static string s_lastPage = "General";
    private static DateTime s_lastPageAt = DateTime.MinValue;
    private static readonly TimeSpan LastPageMemory = TimeSpan.FromMinutes(10);
    private string? _currentPage;

    private RadioButton PageNav(string page) => (RadioButton)FindName("Nav" + page);

    /// <summary>Enseña una página del menú lateral ("General", "Appearance", "Notes", "Colors", "Dock", "Sync", "Help"
    /// o "About"). Si está escondida por el modo simplificado, va a General.</summary>
    internal void ShowPage(string page)
    {
        if (FindName(page + "Page") is not FrameworkElement || PageNav(page).Visibility != Visibility.Visible)
            page = "General";

        foreach (var name in new[] { "General", "Appearance", "Notes", "Sounds", "Colors", "Dock", "Sync", "Help", "About" })
            ((FrameworkElement)FindName(name + "Page")).Visibility = name == page ? Visibility.Visible : Visibility.Collapsed;

        _currentPage = page;
        _peekSyncDetails = false;
        _peekSyncTarget = null;
        s_lastPage = page;
        s_lastPageAt = DateTime.UtcNow;
        PageNav(page).IsChecked = true;
        ClearFlash();
        PageScroller.ScrollToTop();
    }

    // The soft edges of the page (see PageFadeTop/PageFadeBottom in the XAML) show only where there is more content to scroll to.
    private void UpdatePageFades()
    {
        PageFadeTop.Opacity = PageScroller.VerticalOffset > 1 ? 1 : 0;
        PageFadeBottom.Opacity = PageScroller.VerticalOffset < PageScroller.ScrollableHeight - 1 ? 1 : 0;
    }

    private void OnPageChecked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string page } && page != _currentPage) ShowPage(page);
    }

    // Al activarlo sin color elegido, parte del primer color del tema activo en el tono de las notas
    // nuevas: el usuario ve enseguida el efecto y lo cambia si quiere.
    private void OnUniformColorToggled(object sender, RoutedEventArgs e)
    {
        if (UniformColorCheck.IsChecked == true)
        {
            var theme = ActiveTheme;
            var preferred = _settings.NewNoteTone == NoteTone.Dark ? theme.DarkColors : theme.LightColors;
            _settings.UniformNoteColor = preferred.FirstOrDefault()
                ?? theme.LightColors.Concat(theme.DarkColors).First();
        }
        else
        {
            _settings.UniformNoteColor = null;
        }
        ApplyUniformColor();
    }

    private void OnSquareCornersToggled(object sender, RoutedEventArgs e)
    {
        _settings.SquareCorners = SquareCornersCheck.IsChecked == true;
        _settingsService.Save(_settings);
        ThemeManager.ApplyShape(Application.Current, _settings);
        RedrawDockMiniatures();
        // Las pestañas del dock fijan su forma por código al crearse: hay que rehacerlas (con el fundido suave, sin recrear la ventana).
        _coordinator?.ReloadDocksLook();
    }

    /// <summary>
    /// Los aspectos que ya deciden cómo llevan el color (Bash: franja; Telecom: tinte de canal; Fósforo: sin color) ignoran
    /// el interruptor. En vez de dejar una casilla que no hace nada, se apaga y enseña lo que ese aspecto hace.
    /// </summary>
    private void UpdateNoteColorStripeUi()
    {
        var own = AppSkin.For(_settings.Appearance).Card;
        bool decidedBySkin = own != SkinCard.Filled;
        NoteColorStripeCheck.IsEnabled = !decidedBySkin;
        NoteColorStripeCheck.IsChecked = decidedBySkin ? own == SkinCard.Stripe : _settings.NoteColorAsStripe;
        NoteColorStripeCheck.ToolTip = decidedBySkin ? Strings.AppearanceNoteColorStripeLocked : null;
        // Without a full-colour card (a look that decides, or the strip already chosen) there is nothing to make plain.
        bool fullCard = !decidedBySkin && !_settings.NoteColorAsStripe;
        PlainNoteWindowCheck.IsChecked = fullCard ? _settings.PlainNoteWindow : (decidedBySkin ? own == SkinCard.Stripe : true);
        PlainNoteWindowCheck.IsEnabled = fullCard;
        PlainNoteWindowCheck.ToolTip = decidedBySkin ? Strings.AppearanceNoteColorStripeLocked : null;
    }

    private void OnNoteColorStripeToggled(object sender, RoutedEventArgs e)
    {
        _settings.NoteColorAsStripe = NoteColorStripeCheck.IsChecked == true;
        _settingsService.Save(_settings);
        UpdateNoteColorStripeUi();
        ThemeManager.ApplySkin(Application.Current, AppSkin.For(_settings.Appearance, _settings.NoteColorAsStripe));
        // Las ventanas de nota se repintan con RefreshNoteAppearance; las pestañas del dock, al rehacerlas.
        _coordinator?.RefreshNoteAppearance(softDocks: true);
    }

    private void OnPlainNoteWindowToggled(object sender, RoutedEventArgs e)
    {
        _settings.PlainNoteWindow = PlainNoteWindowCheck.IsChecked == true;
        ThemeManager.PlainNoteWindow = _settings.PlainNoteWindow;
        _settingsService.Save(_settings);
        _coordinator?.RefreshNoteAppearance();
    }

    private void OnSyncSignalToggled(object sender, RoutedEventArgs e)
    {
        _settings.ShowSyncSignal = SyncSignalCheck.IsChecked == true;
        _settingsService.Save(_settings);
        _coordinator?.RefreshNoteAppearance();
    }

    private void OnPickUniformColorClick(object sender, RoutedEventArgs e)
    {
        var picked = CustomColorWindow.Show(this, _settings.UniformNoteColor ?? "#EBD38B");
        if (picked is null) return;
        _settings.UniformNoteColor = picked;
        ApplyUniformColor();
    }

    private void ApplyUniformColor()
    {
        _settingsService.Save(_settings);
        NoteColorDisplay.Uniform = _settings.UniformNoteColor;
        _coordinator?.RefreshNoteAppearance();
        UpdateUniformColorUi();
    }

    private void UpdateUniformColorUi()
    {
        // Mismo criterio que NoteDisplayColor: un color inválido (settings.json a mano) no está activo.
        bool on = _settings.UniformNoteColor is { } uniform
            && NoteDisplayColor.Resolve(string.Empty, uniform).Length > 0;
        UniformColorCheck.IsChecked = on;
        UniformColorButton.IsEnabled = on;
        UpdateColorsLookNotice();
        UniformColorSwatch.Background = on
            ? (Brush)new BrushConverter().ConvertFromString(_settings.UniformNoteColor!)!
            : Brushes.Transparent;
        // El color se elige entre los del tema activo (o uno libre con el botón).
        UniformSwatches.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on) NoteSwatchPanel.Fill(UniformSwatches, ActiveTheme, _settings.UniformNoteColor, OnUniformSwatchClick);
    }

    private void OnUniformSwatchClick(object sender, RoutedEventArgs e)
    {
        var color = (string)((FrameworkElement)sender).Tag;
        // The swatch of the colour already in use is also a way to choose another one (the same picker as «Choose color…»).
        if (string.Equals(color, _settings.UniformNoteColor, StringComparison.OrdinalIgnoreCase)) { OnPickUniformColorClick(sender, e); return; }
        _settings.UniformNoteColor = color;
        ApplyUniformColor();
    }

    private void OnUniformPreviewClick(object sender, MouseButtonEventArgs e)
    {
        if (UniformColorButton.IsEnabled) OnPickUniformColorClick(sender, e);
    }

    private void OnManageNotesClick(object sender, RoutedEventArgs e) => _coordinator?.OpenNotesManager();

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e) =>
        ToggleMaximized();

    private void ToggleMaximized()
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
            RestoreNormalHeightLimit();
            return;
        }

        // MaxHeight es útil en modo normal para no cortar Ajustes, pero interfiere con el estado
        // maximizado: lo dejaría en el límite del 90% en vez de ocupar el área de trabajo completa.
        MaxHeight = double.PositiveInfinity; MaxWidth = double.PositiveInfinity;
        WindowState = WindowState.Maximized;
    }

    private void RestoreNormalHeightLimit() => (MaxWidth, MaxHeight) = MaximizeHook.SnapCap();

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (MaximizeButton is not null)
        {
            if (WindowState == WindowState.Maximized)
            {
                MaxHeight = double.PositiveInfinity; MaxWidth = double.PositiveInfinity;
            }
            MaximizeButton.ToolTip = WindowState == WindowState.Maximized
                ? Strings.RestoreWindowTooltip
                : Strings.MaximizeWindowTooltip;
            MaximizeGlyph.IsRestore = WindowState == WindowState.Maximized;
        }

        // Restaurada con el doble clic de la barra (no con el botón): el tope normal también hay que ponerlo.
        if (WindowState == WindowState.Normal) RestoreNormalHeightLimit();
    }

    /// <summary>
    /// La casilla refleja lo que de verdad quedó en el registro, no lo que se pidió: si una
    /// directiva de grupo lo impide, marcarla igualmente sería mentir.
    /// </summary>
    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        StartupCheck.IsChecked = StartupRegistration.SetEnabled(StartupCheck.IsChecked == true);
    }

    private void OnHotkeyToggled(object sender, RoutedEventArgs e)
    {
        bool wanted = HotkeyCheck.IsChecked == true;

        if (wanted) _hotkey.Enable(_settings.Hotkey);
        else _hotkey.Disable();

        // Igual que arriba: se guarda y se muestra lo que se consiguió. Windows no comparte una
        // combinación entre aplicaciones — se la queda la primera que la pide —, así que activarla
        // puede fallar por causas ajenas a Aldune.
        _settings.GlobalHotkeyEnabled = wanted;
        HotkeyCheck.IsChecked = wanted;
        _settingsService.Save(_settings);

        UpdateHotkeyUi();
    }

    /// <summary>
    /// Captura la siguiente combinación que se pulse. Se hace con un botón que escucha, y no con
    /// dos desplegables de modificador y tecla: elegir de una lista obliga a traducir mentalmente
    /// lo que uno ya sabe pulsar.
    /// </summary>
    private void OnRecordHotkeyClick(object sender, RoutedEventArgs e)
    {
        _recording = true;
        _recordingRecent = false;
        _recordingManager = false;
        _recordingQuickFind = false;
        UpdateRecentHotkeyUi();
        UpdateManagerHotkeyUi();
        UpdateQuickFindHotkeyUi();
        HotkeyButton.Content = Strings.HotkeyRecording;
        HotkeyButton.Focus();
    }

    private void OnResetHotkeyClick(object sender, RoutedEventArgs e)
    {
        _recording = false;
        ApplyBinding(HotkeyBinding.Default);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_recording) { TryHandleSearchShortcut(e); return; }
        e.Handled = true;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Escape)
        {
            _recording = false;
            UpdateHotkeyUi();
            UpdateRecentHotkeyUi();
            UpdateManagerHotkeyUi();
            UpdateQuickFindHotkeyUi();
            return;
        }

        // Un modificador suelto no es una combinación: mientras el usuario mantiene Ctrl y aún no
        // ha elegido tecla, se sigue escuchando en vez de registrar "Ctrl + Ctrl".
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;

        uint modifiers = 0;
        var active = Keyboard.Modifiers;
        if (active.HasFlag(ModifierKeys.Control)) modifiers |= HotkeyBinding.ModControl;
        if (active.HasFlag(ModifierKeys.Alt)) modifiers |= HotkeyBinding.ModAlt;
        if (active.HasFlag(ModifierKeys.Shift)) modifiers |= HotkeyBinding.ModShift;
        if (active.HasFlag(ModifierKeys.Windows)) modifiers |= HotkeyBinding.ModWin;

        var candidate = new HotkeyBinding(modifiers, (uint)KeyInterop.VirtualKeyFromKey(key));
        if (!candidate.IsValid)
        {
            // Sin modificador, el atajo se tragaria esa tecla en todo el sistema.
            (_recordingQuickFind ? QuickFindHotkeyHint : _recordingManager ? ManagerHotkeyHint : _recordingRecent ? RecentHotkeyHint : HotkeyHint).Text = Strings.HotkeyNeedsModifier;
            return;
        }

        _recording = false;
        if (_recordingQuickFind) ApplyQuickFindBinding(candidate);
        else if (_recordingManager) ApplyManagerBinding(candidate);
        else if (_recordingRecent) ApplyRecentBinding(candidate);
        else ApplyBinding(candidate);
    }

    private void OnRecentHotkeyToggled(object sender, RoutedEventArgs e)
    {
        bool wanted = RecentHotkeyCheck.IsChecked == true;

        if (wanted) _recentHotkey?.Enable(_settings.RecentNoteHotkey);
        else _recentHotkey?.Disable();

        _settings.RecentNoteHotkeyEnabled = wanted;
        _settingsService.Save(_settings);

        UpdateRecentHotkeyUi();
    }

    private void OnRecordRecentHotkeyClick(object sender, RoutedEventArgs e)
    {
        _recording = true;
        _recordingRecent = true;
        _recordingManager = false;
        _recordingQuickFind = false;
        UpdateHotkeyUi();
        UpdateManagerHotkeyUi();
        UpdateQuickFindHotkeyUi();
        RecentHotkeyButton.Content = Strings.HotkeyRecording;
        RecentHotkeyButton.Focus();
    }

    private void OnResetRecentHotkeyClick(object sender, RoutedEventArgs e)
    {
        _recording = false;
        ApplyRecentBinding(HotkeyBinding.RecentNoteDefault);
    }

    private void ApplyRecentBinding(HotkeyBinding binding)
    {
        _settings.RecentNoteHotkeyModifiers = binding.Modifiers;
        _settings.RecentNoteHotkeyKey = binding.Key;

        if (_settings.RecentNoteHotkeyEnabled) _recentHotkey?.Enable(binding);
        _settingsService.Save(_settings);

        UpdateRecentHotkeyUi();
    }

    private void UpdateRecentHotkeyUi()
    {
        bool on = RecentHotkeyCheck.IsChecked == true;
        RecentHotkeyButton.Content = _settings.RecentNoteHotkey.DisplayName;
        RecentHotkeyButton.IsEnabled = on;
        RecentHotkeyResetButton.IsEnabled = on;

        RecentHotkeyHint.Text = !on ? Strings.HotkeyDisabled
            : _recentHotkey?.IsRegistered == true ? Strings.HotkeyWorks
            : Strings.HotkeyConflict(_settings.RecentNoteHotkey.DisplayName);
    }

    private void OnManagerHotkeyToggled(object sender, RoutedEventArgs e)
    {
        bool wanted = ManagerHotkeyCheck.IsChecked == true;

        if (wanted) _managerHotkey?.Enable(_settings.ManagerHotkey);
        else _managerHotkey?.Disable();

        _settings.ManagerHotkeyEnabled = wanted;
        _settingsService.Save(_settings);

        UpdateManagerHotkeyUi();
    }

    private void OnRecordManagerHotkeyClick(object sender, RoutedEventArgs e)
    {
        _recording = true;
        _recordingRecent = false;
        _recordingManager = true;
        _recordingQuickFind = false;
        UpdateHotkeyUi();
        UpdateRecentHotkeyUi();
        UpdateQuickFindHotkeyUi();
        ManagerHotkeyButton.Content = Strings.HotkeyRecording;
        ManagerHotkeyButton.Focus();
    }

    private void OnResetManagerHotkeyClick(object sender, RoutedEventArgs e)
    {
        _recording = false;
        ApplyManagerBinding(HotkeyBinding.ManagerDefault);
    }

    private void ApplyManagerBinding(HotkeyBinding binding)
    {
        _settings.ManagerHotkeyModifiers = binding.Modifiers;
        _settings.ManagerHotkeyKey = binding.Key;

        if (_settings.ManagerHotkeyEnabled) _managerHotkey?.Enable(binding);
        _settingsService.Save(_settings);

        UpdateManagerHotkeyUi();
    }

    private void UpdateManagerHotkeyUi()
    {
        bool on = ManagerHotkeyCheck.IsChecked == true;
        ManagerHotkeyButton.Content = _settings.ManagerHotkey.DisplayName;
        ManagerHotkeyButton.IsEnabled = on;
        ManagerHotkeyResetButton.IsEnabled = on;

        ManagerHotkeyHint.Text = !on ? Strings.HotkeyDisabled
            : _managerHotkey?.IsRegistered == true ? Strings.HotkeyWorks
            : Strings.HotkeyConflict(_settings.ManagerHotkey.DisplayName);
        UpdateQuickHelp();
    }

    private void OnQuickFindHotkeyToggled(object sender, RoutedEventArgs e)
    {
        bool wanted = QuickFindHotkeyCheck.IsChecked == true;

        if (wanted) _quickFindHotkey?.Enable(_settings.QuickFindHotkey);
        else _quickFindHotkey?.Disable();

        _settings.QuickFindHotkeyEnabled = wanted;
        _settingsService.Save(_settings);

        UpdateQuickFindHotkeyUi();
    }

    private void OnRecordQuickFindHotkeyClick(object sender, RoutedEventArgs e)
    {
        _recording = true;
        _recordingRecent = false;
        _recordingManager = false;
        _recordingQuickFind = true;
        UpdateHotkeyUi();
        UpdateRecentHotkeyUi();
        UpdateManagerHotkeyUi();
        QuickFindHotkeyButton.Content = Strings.HotkeyRecording;
        QuickFindHotkeyButton.Focus();
    }

    private void OnResetQuickFindHotkeyClick(object sender, RoutedEventArgs e)
    {
        _recording = false;
        ApplyQuickFindBinding(HotkeyBinding.QuickFindDefault);
    }

    private void ApplyQuickFindBinding(HotkeyBinding binding)
    {
        _settings.QuickFindHotkeyModifiers = binding.Modifiers;
        _settings.QuickFindHotkeyKey = binding.Key;

        if (_settings.QuickFindHotkeyEnabled) _quickFindHotkey?.Enable(binding);
        _settingsService.Save(_settings);

        UpdateQuickFindHotkeyUi();
    }

    private void UpdateQuickFindHotkeyUi()
    {
        bool on = QuickFindHotkeyCheck.IsChecked == true;
        QuickFindHotkeyButton.Content = _settings.QuickFindHotkey.DisplayName;
        QuickFindHotkeyButton.IsEnabled = on;
        QuickFindHotkeyResetButton.IsEnabled = on;

        QuickFindHotkeyHint.Text = !on ? Strings.HotkeyDisabled
            : _quickFindHotkey?.IsRegistered == true ? Strings.HotkeyWorks
            : Strings.HotkeyConflict(_settings.QuickFindHotkey.DisplayName);
        UpdateQuickHelp();
    }

    private void ApplyBinding(HotkeyBinding binding)
    {
        _settings.HotkeyModifiers = binding.Modifiers;
        _settings.HotkeyKey = binding.Key;

        if (_settings.GlobalHotkeyEnabled) _hotkey.Enable(binding);
        _settingsService.Save(_settings);

        UpdateHotkeyUi();
    }

    private void UpdateHotkeyUi()
    {
        HotkeyButton.Content = _settings.Hotkey.DisplayName;
        HotkeyButton.IsEnabled = HotkeyCheck.IsChecked == true;
        HotkeyResetButton.IsEnabled = HotkeyCheck.IsChecked == true;

        if (HotkeyCheck.IsChecked != true)
        {
            HotkeyHint.Text = Strings.HotkeyDisabled;
            UpdateQuickHelp();
            return;
        }

        HotkeyHint.Text = _hotkey.IsRegistered
            ? Strings.HotkeyWorks
            : Strings.HotkeyConflict(_settings.Hotkey.DisplayName);
        UpdateQuickHelp();
    }

    /// <summary>
    /// Texto de la sección "Ayuda rápida". Se recalcula tras cualquier cambio del atajo (ver
    /// <see cref="UpdateHotkeyUi"/>) porque uno de los gestos lo menciona por su nombre.
    /// </summary>
    private void UpdateQuickHelp()
    {
        string hotkeyLine = _settings.GlobalHotkeyEnabled
            ? Strings.QuickHelpHotkeyOn(_settings.Hotkey.DisplayName)
            : Strings.QuickHelpHotkeyOff;

        // Por temas y no una lista de dieciséis líneas seguidas: quien busca cómo hacer algo con las
        // tareas no tiene que leerse lo del dock.
        var groups = new (string Title, string[] Lines)[]
        {
            (Strings.QuickHelpDockGroup, new[]
            {
                Strings.QuickHelpHover, Strings.QuickHelpDrag, Strings.QuickHelpRightClick,
                Strings.QuickHelpDockMenus, hotkeyLine, Strings.QuickHelpHideDock, Strings.QuickHelpTray,
            }),
            (Strings.QuickHelpNotesGroup, new[]
            {
                Strings.QuickHelpMenu, Strings.QuickHelpReminder, Strings.QuickHelpEscape,
                Strings.QuickHelpMoveLine, Strings.QuickHelpAutoScroll, Strings.QuickHelpSearch,
            }),
            (Strings.QuickHelpTasksGroup, new[]
            {
                Strings.QuickHelpTask, Strings.QuickHelpBullets, Strings.QuickHelpLists,
                Strings.QuickHelpAutoHideTasks,
            }),
            (Strings.QuickHelpSyncGroup, new[] { Strings.QuickHelpSync, Strings.QuickHelpConflicts }),
            (Strings.QuickHelpKeyboardGroup, new[]
            {
                _settings.ManagerHotkeyEnabled ? Strings.QuickHelpKeyboardManagerOn(_settings.ManagerHotkey.DisplayName) : Strings.QuickHelpKeyboardManagerOff,
                _settings.QuickFindHotkeyEnabled ? Strings.QuickHelpKeyboardQuickFindOn(_settings.QuickFindHotkey.DisplayName) : Strings.QuickHelpKeyboardQuickFindOff,
                Strings.QuickHelpKeyboardDock, Strings.QuickHelpKeyboardZoom, Strings.QuickHelpKeyboardFocus,
            }),
        };

        QuickHelpText.Inlines.Clear();
        for (int i = 0; i < groups.Length; i++)
        {
            if (i > 0) QuickHelpText.Inlines.Add(new System.Windows.Documents.LineBreak());
            var groupTitle = new System.Windows.Documents.Run(groups[i].Title) { FontWeight = FontWeights.SemiBold };
            // Por referencia, no copiado: así cambia en vivo con el modo claro u oscuro.
            groupTitle.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "AlduneTextSoftBrush");
            QuickHelpText.Inlines.Add(groupTitle);
            foreach (var line in groups[i].Lines)
            {
                QuickHelpText.Inlines.Add(new System.Windows.Documents.LineBreak());
                QuickHelpText.Inlines.Add(new System.Windows.Documents.Run(line));
            }
        }
    }

    private void PopulateMonitors()
    {
        MonitorListContainer.Children.Clear();

        var monitors = MonitorEnumerator.EnumerateMonitors();

        var allScreensRadio = new RadioButton
        {
            GroupName = "MonitorGroup",
            Style = (Style)FindResource("MonitorRadioStyle"),
            Tag = null,
            Content = Strings.AllScreens,
            IsChecked = !_settings.DockFollowsMouse
                && _settings.TargetMonitorId == null
                && (_settings.TargetMonitorIndex == null || _settings.TargetMonitorIndex >= monitors.Count)
        };
        allScreensRadio.Checked += OnMonitorSelectionChanged;
        MonitorListContainer.Children.Add(allScreensRadio);

        // Para quien apaga pantallas con su botón y su monitor no dice que está apagado: el dock va
        // con el ratón (ver DockScreenWatcher).
        var mouseScreenRadio = new RadioButton
        {
            GroupName = "MonitorGroup",
            Style = (Style)FindResource("MonitorRadioStyle"),
            Content = Strings.MouseScreen,
            IsChecked = _settings.DockFollowsMouse
        };
        mouseScreenRadio.Checked += OnMouseScreenChecked;
        MonitorListContainer.Children.Add(mouseScreenRadio);

        for (int i = 0; i < monitors.Count; i++)
        {
            var m = monitors[i];
            int monitorIndex = i;
            string labelText = Strings.ScreenLabel(i + 1, m.IsPrimary, m.PixelWidth, m.PixelHeight);

            var radio = new RadioButton
            {
                GroupName = "MonitorGroup",
                Style = (Style)FindResource("MonitorRadioStyle"),
                Tag = monitorIndex,
                Content = labelText,
                // Por identificador si lo hay: la posición de cada pantalla en la lista puede cambiar.
                IsChecked = !_settings.DockFollowsMouse && (_settings.TargetMonitorId is { } id
                    ? m.StableId == id
                    : _settings.TargetMonitorIndex == monitorIndex)
            };
            radio.Checked += OnMonitorSelectionChanged;
            MonitorListContainer.Children.Add(radio);
        }
    }

    private void OnMonitorSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { IsChecked: true } radio)
        {
            var targetIndex = (int?)radio.Tag;
            var targetId = targetIndex is { } index
                ? DockMonitorSelection.IdForLegacyIndex(MonitorEnumerator.EnumerateMonitors(), index)
                : null;
            if (_settings.DockFollowsMouse || _settings.TargetMonitorIndex != targetIndex || _settings.TargetMonitorId != targetId)
            {
                _settings.DockFollowsMouse = false;
                _settings.TargetMonitorIndex = targetIndex;
                _settings.TargetMonitorId = targetId;
                _settingsService.Save(_settings);
                _coordinator?.RebuildDocks();
            }
        }
    }

    private void OnMouseScreenChecked(object sender, RoutedEventArgs e)
    {
        if (_settings.DockFollowsMouse) return;
        _settings.DockFollowsMouse = true;
        _settingsService.Save(_settings);
        _coordinator?.RebuildDocks();
    }

    private void OnHideOnFullscreenToggled(object sender, RoutedEventArgs e)
    {
        _settings.HideOnFullscreen = HideOnFullscreenCheck.IsChecked == true;
        _settingsService.Save(_settings);
    }

    /// <summary>Guía para montar el servidor propio: la de GitHub, en el idioma de la interfaz si existe (hay inglés y español).</summary>
    private void OnSyncGuideClick(object sender, RoutedEventArgs e)
    {
        string file = Strings.Current == "es" ? "SYNC.es.md" : "SYNC.md";
        try { Process.Start(new ProcessStartInfo("https://github.com/NachoPola16/aldune/blob/main/docs/" + file) { UseShellExecute = true }); }
        catch (Exception) { /* sin navegador predeterminado: no hay nada útil que hacer */ }
    }

    private void OnDockCardShadowToggled(object sender, RoutedEventArgs e)
    {
        _settings.DockCardShadow = DockCardShadowCheck.IsChecked == true;
        _settingsService.Save(_settings);
        // Cada pestaña lleva su sombra en la plantilla: se rehacen para que OnTabLoaded la quite o la ponga (con el fundido suave).
        _coordinator?.ReloadDocksLook();
    }

    private void OnDockViewButtonToggled(object sender, RoutedEventArgs e)
    {
        _settings.DockViewButton = DockViewButtonCheck.IsChecked == true;
        _settingsService.Save(_settings);
        _coordinator?.ReloadDocksLook();
    }

    private void OnShowNotePreviewToggled(object sender, RoutedEventArgs e)
    {
        _settings.ShowNotePreview = ShowNotePreviewCheck.IsChecked == true;
        _settingsService.Save(_settings);
        NoteSnippetConverter.Enabled = _settings.ShowNotePreview;
        _coordinator?.ReloadDocksLook();
    }

    // --- Sonidos -------------------------------------------------------------------------------------

    private bool _buildingSounds;

    /// <summary>Rehace las filas de sonidos con lo guardado. Una fila por evento: etiqueta, elección y "Probar".</summary>
    private void BuildSoundRows()
    {
        _buildingSounds = true;
        SoundRowsPanel.Children.Clear();
        foreach (var soundEvent in SoundPlan.All)
        {
            var setting = SoundPlan.SettingFor(_settings, soundEvent);
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Round(150 * ThemeManager.TextFactor)) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new TextBlock { Text = Strings.SoundEventName(soundEvent), VerticalAlignment = VerticalAlignment.Center };
            label.SetResourceReference(TextBlock.FontSizeProperty, "AlduneTextBody");
            label.SetResourceReference(TextBlock.ForegroundProperty, "AlduneTextBrush");
            label.TextWrapping = TextWrapping.Wrap;
            label.TextTrimming = TextTrimming.None;
            label.Margin = new Thickness(0, 0, 8, 0);

            var combo = new ComboBox
            {
                Style = (Style)FindResource("SyncProfileComboStyle"),
                ItemContainerStyle = (Style)FindResource("SyncProfileItemStyle"),
                Margin = new Thickness(0, 0, 8, 0),
                Tag = soundEvent,
            };
            foreach (var choice in Enum.GetValues<SoundChoice>())
            {
                combo.Items.Add(choice == SoundChoice.File && setting.Choice == SoundChoice.File && !string.IsNullOrEmpty(setting.FilePath)
                    ? Strings.SoundFileChoiceName(Path.GetFileName(setting.FilePath))
                    : Strings.SoundChoiceName(choice));
            }
            combo.SelectedIndex = (int)setting.Choice;
            combo.SelectionChanged += OnSoundChoiceChanged;

            var test = new Button
            {
                Content = Strings.SoundTest,
                Padding = new Thickness(10, 5, 10, 5),
                Style = (Style)FindResource("RecordButtonStyle"),
                Tag = soundEvent,
            };
            test.Click += OnSoundTestClick;

            Grid.SetColumn(combo, 1);
            Grid.SetColumn(test, 2);
            row.Children.Add(label);
            row.Children.Add(combo);
            row.Children.Add(test);
            SoundRowsPanel.Children.Add(row);
        }
        SoundVolumeSlider.Value = Math.Clamp(_settings.SoundVolume, 0, 100);
        _buildingSounds = false;
        SoundRowsPanel.IsEnabled = SoundExtrasPanel.IsEnabled = _settings.SoundsEnabled;
        SoundRowsPanel.Opacity = SoundExtrasPanel.Opacity = _settings.SoundsEnabled ? 1 : 0.5;
    }

    // --- Copia automática ---------------------------------------------------------------------------

    private void RefreshAutoExport()
    {
        AutoExportCheck.IsChecked = _settings.AutoExportEnabled;
        AutoExportArchivedCheck.IsChecked = _settings.AutoExportArchived;
        AutoExportFolderText.Text = string.IsNullOrWhiteSpace(_settings.AutoExportFolder) ? Strings.AutoExportNoFolder : _settings.AutoExportFolder;
        AutoExportDetails.Visibility = _settings.AutoExportEnabled ? Visibility.Visible : Visibility.Collapsed;
        var error = AutoExportService.LastError;
        AutoExportErrorText.Text = error is null ? "" : Strings.AutoExportFailed(error);
        AutoExportErrorText.Visibility = error is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnAutoExportToggled(object sender, RoutedEventArgs e)
    {
        _settings.AutoExportEnabled = AutoExportCheck.IsChecked == true;
        // Sin carpeta elegida no hay nada que hacer: al encender se pide ahí mismo; si se cancela, vuelve a apagarse.
        if (_settings.AutoExportEnabled && string.IsNullOrWhiteSpace(_settings.AutoExportFolder) && !ChooseAutoExportFolder())
            _settings.AutoExportEnabled = false;
        _settingsService.Save(_settings);
        RefreshAutoExport();
    }

    private void OnAutoExportChooseFolderClick(object sender, RoutedEventArgs e)
    {
        if (ChooseAutoExportFolder()) _settingsService.Save(_settings);
        RefreshAutoExport();
    }

    private bool ChooseAutoExportFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Strings.AutoExportChooseFolder, Multiselect = false };
        if (!string.IsNullOrWhiteSpace(_settings.AutoExportFolder) && Directory.Exists(_settings.AutoExportFolder)) dialog.InitialDirectory = _settings.AutoExportFolder;
        if (dialog.ShowDialog(this) != true) return false;
        _settings.AutoExportFolder = dialog.FolderName;
        return true;
    }

    private void OnAutoExportArchivedToggled(object sender, RoutedEventArgs e)
    {
        _settings.AutoExportArchived = AutoExportArchivedCheck.IsChecked == true;
        _settingsService.Save(_settings);
    }

    private void OnSoundsEnabledToggled(object sender, RoutedEventArgs e)
    {
        _settings.SoundsEnabled = SoundsEnabledCheck.IsChecked == true;
        // La primera vez, ya con los sonidos sugeridos: encender el interruptor sin elegir nada no sonaba a nada.
        bool applied = _settings.SoundsEnabled && SoundPlan.ApplyPaperAndPenIfUnset(_settings);
        _settingsService.Save(_settings);
        if (applied) BuildSoundRows();
        SoundRowsPanel.IsEnabled = SoundExtrasPanel.IsEnabled = _settings.SoundsEnabled;
        SoundRowsPanel.Opacity = SoundExtrasPanel.Opacity = _settings.SoundsEnabled ? 1 : 0.5;
    }

    private void OnSoundVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_buildingSounds) return;
        _settings.SoundVolume = (int)Math.Round(SoundVolumeSlider.Value);
        _settingsService.Save(_settings);
    }

    private void OnSoundPaperAndPenClick(object sender, RoutedEventArgs e)
    {
        SoundPlan.ApplyPaperAndPen(_settings);
        _settingsService.Save(_settings);
        BuildSoundRows();
        AppSounds.Play(SoundPlan.Resolve(new AppSettings { SoundsEnabled = true, Sounds = _settings.Sounds }, SoundEvent.NoteOpened), SoundPlan.VolumeFactor(_settings));
    }

    private void OnSoundChoiceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_buildingSounds || sender is not ComboBox { Tag: SoundEvent soundEvent } combo || combo.SelectedIndex < 0) return;

        var choice = (SoundChoice)combo.SelectedIndex;
        var setting = new SoundSetting { Choice = choice };
        if (choice == SoundChoice.File)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = Strings.SoundFileFilter, CheckFileExists = true };
            if (dialog.ShowDialog(this) != true)
            {
                Dispatcher.BeginInvoke(BuildSoundRows);   // sin archivo, vuelve a lo que había
                return;
            }
            if (!SoundPlan.IsUsableFile(dialog.FileName))
            {
                AppDialog.Show(this, Strings.SoundFileRejected, Strings.SoundChoiceName(SoundChoice.File),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                Dispatcher.BeginInvoke(BuildSoundRows);
                return;
            }
            setting.FilePath = dialog.FileName;
        }

        _settings.Sounds[SoundPlan.Id(soundEvent)] = setting;
        _settingsService.Save(_settings);
        // Escuchar lo elegido nada más elegirlo, aunque sea el interruptor general el que lo silencie luego.
        AppSounds.Play(SoundPlan.Resolve(new AppSettings { SoundsEnabled = true, Sounds = _settings.Sounds }, soundEvent), SoundPlan.VolumeFactor(_settings));
        if (choice == SoundChoice.File) Dispatcher.BeginInvoke(BuildSoundRows);   // para ver el nombre del archivo
    }

    private void OnSoundTestClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: SoundEvent soundEvent }) return;
        // "Probar" suena aunque el interruptor general esté apagado: es la forma de oír qué hay elegido.
        AppSounds.Play(SoundPlan.Resolve(new AppSettings { SoundsEnabled = true, Sounds = _settings.Sounds }, soundEvent), SoundPlan.VolumeFactor(_settings));
    }

    private void OnReminderIncludesTasksToggled(object sender, RoutedEventArgs e)
    {
        _settings.ReminderIncludesTasks = ReminderIncludesTasksCheck.IsChecked == true;
        _settingsService.Save(_settings);
    }

    private void OnKeepDockOpenToggled(object sender, RoutedEventArgs e)
    {
        _settings.KeepDockOpen = KeepDockOpenCheck.IsChecked == true;
        _settingsService.Save(_settings);
        _coordinator?.RefreshAll();
    }

    /// <summary>
    /// El ajuste de gestos de trackpad solo se deja tocar si de verdad hay uno: sin hardware no hay
    /// nada que interpretar, y un interruptor que se puede encender sin efecto es peor que uno que
    /// explica por qué no está disponible. Se apaga también el valor guardado, para que no quede un
    /// <c>true</c> heredado de otro equipo dando vueltas.
    /// </summary>
    private void PopulateTrackpadGestures()
    {
        bool hasTouchpad = TouchpadDetector.HasPrecisionTouchpad();
        TrackpadGesturesCheck.IsEnabled = hasTouchpad;

        if (!hasTouchpad && _settings.TrackpadGestures)
        {
            _settings.TrackpadGestures = false;
            // Es una corrección sin más: si el disco falla, se vuelve a intentar la próxima vez que se
            // abra Ajustes, y no tiene por qué dejar sin poner al día el resto de controles.
            try { _settingsService.Save(_settings); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        TrackpadGesturesCheck.IsChecked = hasTouchpad && _settings.TrackpadGestures;
        TrackpadGesturesHint.Text = hasTouchpad
            ? Strings.TrackpadGesturesHint
            : Strings.TrackpadGesturesNotFound;
    }

    private void OnWheelChangesViewToggled(object sender, RoutedEventArgs e)
    {
        _settings.WheelChangesDockView = WheelChangesViewCheck.IsChecked == true;
        _settingsService.Save(_settings);
        UpdateWheelStopSwitchesEnabled();
    }

    /// <summary>With the wheel turned off its stops mean nothing: the switches are dimmed and moving them leaves the dock alone.</summary>
    private void UpdateWheelStopSwitchesEnabled()
    {
        bool on = WheelChangesViewCheck.IsChecked == true;
        foreach (var check in new[] { WheelStopActiveCheck, WheelStopArchivedCheck, WheelStopTrashCheck, WheelStopAllCheck, WheelStopTagsCheck })
            check.IsEnabled = on;
        foreach (var check in WheelTagList.Children.OfType<CheckBox>()) check.IsEnabled = on && WheelStopTagsCheck.IsChecked == true;
    }

    /// <summary>The stops as they are right now, with their own copy of the skipped tags (the setting's list is edited in place).</summary>
    private DockViewCycle.Stops WheelStopsSnapshot() =>
        _settings.WheelStops with { SkipTags = _settings.WheelSkipTags.ToList() };

    /// <summary>One switch per tag: unticked, the wheel of the dock passes over it (it stays in the gear menu and can still be chosen by hand).</summary>
    private void PopulateWheelTags()
    {
        WheelTagList.Children.Clear();
        var tags = _coordinator?.GetSyncTags() ?? [];
        _shownTags = tags;
        WheelTagsHint.Visibility = WheelTagList.Visibility = tags.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        foreach (var tag in tags)
        {
            var check = new CheckBox
            {
                Content = "#" + tag,
                Tag = tag,
                Margin = new Thickness(0, 8, 0, 0),
                IsChecked = !_settings.WheelSkipTags.Contains(tag, StringComparer.OrdinalIgnoreCase),
                IsEnabled = _settings.WheelStopTags,
                FontSize = (double)FindResource("AlduneTextBody"),
                Style = (Style)FindResource("SettingsSwitchStyle"),
            };
            check.SetResourceReference(Control.ForegroundProperty, "AlduneTextBrush");
            check.SetResourceReference(Control.BackgroundProperty, "AlduneGroundBrush");
            check.Click += OnWheelTagToggled;
            WheelTagList.Children.Add(check);
        }
    }

    private void OnWheelTagToggled(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { Tag: string tag } check) return;
        var before = WheelStopsSnapshot();
        _settings.WheelSkipTags.RemoveAll(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
        if (check.IsChecked != true) _settings.WheelSkipTags.Add(tag);
        _settingsService.Save(_settings);
        if (_settings.WheelChangesDockView) _coordinator?.EnsureDockViewIsAWheelStop(before);
    }

    private void OnWheelStopsToggled(object sender, RoutedEventArgs e)
    {
        var before = WheelStopsSnapshot();
        foreach (var check in WheelTagList.Children.OfType<CheckBox>()) check.IsEnabled = WheelStopTagsCheck.IsChecked == true;
        _settings.WheelStopActive = WheelStopActiveCheck.IsChecked == true;
        _settings.WheelStopArchived = WheelStopArchivedCheck.IsChecked == true;
        _settings.WheelStopTrash = WheelStopTrashCheck.IsChecked == true;
        _settings.WheelStopAll = WheelStopAllCheck.IsChecked == true;
        _settings.WheelStopTags = WheelStopTagsCheck.IsChecked == true;
        _settingsService.Save(_settings);
        // A dock showing a view that has just left the wheel moves on at once (with the same swap as any other change of view).
        if (_settings.WheelChangesDockView) _coordinator?.EnsureDockViewIsAWheelStop(before);
    }

    private void OnTrackpadGesturesToggled(object sender, RoutedEventArgs e)
    {
        _settings.TrackpadGestures = TrackpadGesturesCheck.IsChecked == true;
        _settingsService.Save(_settings);
    }

    /// <summary>«Tamaño del texto»: un botón de opción por paso (100, 115, 130, 150 %).</summary>
    private void PopulateTextScale()
    {
        TextScaleContainer.Children.Clear();
        int current = TextScale.Normalize(_settings.TextScalePercent);
        foreach (int step in TextScale.Steps)
        {
            var radio = new RadioButton
            {
                GroupName = "TextScaleGroup",
                Style = (Style)FindResource("MonitorRadioStyle"),
                Tag = step,
                Content = step + " %",
                Margin = new Thickness(0, 0, 14, 0),
                IsChecked = step == current
            };
            radio.Checked += OnTextScaleChanged;
            TextScaleContainer.Children.Add(radio);
        }
    }

    private void OnTextScaleChanged(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { IsChecked: true, Tag: int percent } || _settings.TextScalePercent == percent) return;
        _settings.TextScalePercent = percent;
        _settingsService.Save(_settings);
        ThemeManager.ApplyTextScale(Application.Current, percent);
        _coordinator?.RefreshNoteAppearance();
        // Las filas que se construyen por código llevan medidas en píxeles (columnas, muestras): se rehacen con el tamaño nuevo.
        PopulateAspectColors();
        BuildSoundRows();
    }

    // The gap between the choices that sit in a row (the style brings the one below).
    private static readonly Thickness InRow = new(0, 0, 8, 0);

    private void PopulateEdges()
    {
        EdgeListContainer.Children.Clear();
        AddEdgeRadio(EdgePosition.Right, Strings.EdgeRight);
        AddEdgeRadio(EdgePosition.Left, Strings.EdgeLeft);
        AddEdgeRadio(EdgePosition.Top, Strings.EdgeTop);
        AddEdgeRadio(EdgePosition.Bottom, Strings.EdgeBottom);
        PopulateAlignment();
        PopulateViewLabelModes();
        PopulateDockDesigns();
        PopulateDockAnimationModes();
        PopulateDockCornerStyles();
    }

    /// <summary>Dónde va el dock a lo largo de su borde. Los extremos se llaman según el borde: en los
    /// laterales Arriba/Abajo, y en los de arriba y abajo Izquierda/Derecha.</summary>
    private void PopulateAlignment()
    {
        AlignListContainer.Children.Clear();
        bool side = _settings.DockEdge is EdgePosition.Left or EdgePosition.Right;
        AddAlignRadio(DockAlignment.Start, side ? Strings.EdgeTop : Strings.EdgeLeft);
        AddAlignRadio(DockAlignment.Center, Strings.AlignCenter);
        AddAlignRadio(DockAlignment.End, side ? Strings.EdgeBottom : Strings.EdgeRight);
    }

    /// <summary>When the dock shows the name of its view above the notes (Core: <see cref="DockViewLabelMode"/>).</summary>
    private void PopulateViewLabelModes()
    {
        ViewLabelListContainer.Children.Clear();
        AddViewLabelRadio(DockViewLabelMode.WhenFiltered, Strings.ViewLabelWhenFiltered);
        AddViewLabelRadio(DockViewLabelMode.Always, Strings.ViewLabelAlways);
        AddViewLabelRadio(DockViewLabelMode.WhenChanging, Strings.ViewLabelWhenChanging);
        AddViewLabelRadio(DockViewLabelMode.Hidden, Strings.ViewLabelHidden);
    }

    private void AddViewLabelRadio(DockViewLabelMode mode, string label)
    {
        var radio = new RadioButton
        {
            GroupName = "ViewLabelGroup",
            Style = (Style)FindResource("MonitorRadioStyle"),
            Tag = mode,
            Content = label,
            IsChecked = _settings.DockViewLabel == mode
        };
        radio.Checked += OnViewLabelModeChanged;
        ViewLabelListContainer.Children.Add(radio);
    }

    private void OnDockSettingsChanged()
    {
        KeepDockOpenCheck.IsChecked = _settings.KeepDockOpen;
        PopulateViewLabelModes();
        PopulateDockDesigns();
        PopulateDockAnimationModes();
        PopulateDockCornerStyles();
    }

    /// <summary>The look of the dock's tabs: size, text and shape (Core: <see cref="DockDesign"/>).</summary>
    private void PopulateDockDesigns()
    {
        DockDesignListContainer.Children.Clear();
        _dockMiniatures.Clear();
        AddDockDesignRadio(DockDesign.Classic, Strings.DockDesignClassic);
        AddDockDesignRadio(DockDesign.Compact, Strings.DockDesignCompact);
        AddDockDesignRadio(DockDesign.Round, Strings.DockDesignRound);
        AddDockDesignRadio(DockDesign.Minimal, Strings.DockDesignMinimal);
        AddDockDesignRadio(DockDesign.Rail, Strings.DockDesignRail);
        AddDockDesignRadio(DockDesign.Chips, Strings.DockDesignChips);
        AddDockDesignRadio(DockDesign.Bookmarks, Strings.DockDesignBookmarks);
        AddDockDesignRadio(DockDesign.Handle, Strings.DockDesignHandle);
        AddDockDesignRadio(DockDesign.Grid, Strings.DockDesignGrid);
        AddDockDesignRadio(DockDesign.Masonry, Strings.DockDesignMasonry);
        AddDockDesignRadio(DockDesign.IndexTabs, Strings.DockDesignIndexTabs);
    }

    private void AddDockDesignRadio(DockDesign design, string label)
    {
        var radio = new RadioButton
        {
            GroupName = "DockDesignGroup",
            Style = (Style)FindResource("DockDesignCardStyle"),
            Tag = design,
            Content = DockDesignCard(design, label),
            IsChecked = _settings.DockDesign == design
        };
        System.Windows.Automation.AutomationProperties.SetName(radio, label);
        radio.Checked += OnDockDesignChanged;
        DockDesignListContainer.Children.Add(radio);
    }

    private void OnDockDesignChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { IsChecked: true, Tag: DockDesign design } && _settings.DockDesign != design)
        {
            _settings.DockDesign = design;
            _settingsService.Save(_settings);
            // The Round design brings its corners with it, and the tabs change size: the window itself changes, so the docks are made again
            // (not just repainted like a change of corners).
            ThemeManager.ApplyShape(Application.Current, _settings);
            _coordinator?.RebuildDocks();
        }
    }

    /// <summary>The shape of the dock's corners, apart from the app's «square corners» (Core: <see cref="DockCornerStyle"/>).</summary>
    private void PopulateDockCornerStyles()
    {
        DockCornersListContainer.Children.Clear();
        AddDockCornersRadio(DockCornerStyle.FollowLook, Strings.DockCornersFollowLook);
        AddDockCornersRadio(DockCornerStyle.Square, Strings.DockCornersSquare);
        AddDockCornersRadio(DockCornerStyle.Soft, Strings.DockCornersSoft);
        AddDockCornersRadio(DockCornerStyle.Round, Strings.DockCornersRound);
    }

    private void AddDockCornersRadio(DockCornerStyle style, string label)
    {
        var radio = new RadioButton
        {
            GroupName = "DockCornersGroup",
            Style = (Style)FindResource("MonitorRadioStyle"),
            Margin = InRow,
            Tag = style,
            Content = label,
            IsChecked = _settings.DockCorners == style
        };
        radio.Checked += OnDockCornersChanged;
        DockCornersListContainer.Children.Add(radio);
    }

    private void OnDockCornersChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { IsChecked: true, Tag: DockCornerStyle style } && _settings.DockCorners != style)
        {
            _settings.DockCorners = style;
            _settingsService.Save(_settings);
            ThemeManager.ApplyShape(Application.Current, _settings);
            RedrawDockMiniatures();
            // The tabs fix their shape in code when they are made (the cards of the top and bottom docks, the bar's padding): they are rebuilt
            // behind the soft swap, without recreating the window.
            _coordinator?.ReloadDocksLook();
        }
    }

    /// <summary>How fast the dock's animations run (Core: <see cref="DockAnimationMode"/>); read by the dock whenever it animates, so nothing is reloaded.</summary>
    private void PopulateDockAnimationModes()
    {
        DockAnimationListContainer.Children.Clear();
        AddDockAnimationRadio(DockAnimationMode.Normal, Strings.DockAnimationNormal);
        AddDockAnimationRadio(DockAnimationMode.Calm, Strings.DockAnimationCalm);
        AddDockAnimationRadio(DockAnimationMode.Quick, Strings.DockAnimationQuick);
        AddDockAnimationRadio(DockAnimationMode.Off, Strings.DockAnimationOff);
    }

    private void AddDockAnimationRadio(DockAnimationMode mode, string label)
    {
        var radio = new RadioButton
        {
            GroupName = "DockAnimationGroup",
            Style = (Style)FindResource("MonitorRadioStyle"),
            Margin = InRow,
            Tag = mode,
            Content = label,
            IsChecked = _settings.DockAnimation == mode
        };
        radio.Checked += OnDockAnimationModeChanged;
        DockAnimationListContainer.Children.Add(radio);
    }

    private void OnDockAnimationModeChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { IsChecked: true, Tag: DockAnimationMode mode } && _settings.DockAnimation != mode)
        {
            _settings.DockAnimation = mode;
            _settingsService.Save(_settings);
        }
    }

    private void OnViewLabelModeChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { IsChecked: true, Tag: DockViewLabelMode mode } && _settings.DockViewLabel != mode)
        {
            _settings.DockViewLabel = mode;
            _settingsService.Save(_settings);
            _coordinator?.RefreshAll();
        }
    }

    private void AddAlignRadio(DockAlignment alignment, string label)
    {
        var radio = new RadioButton
        {
            GroupName = "AlignGroup",
            Style = (Style)FindResource("MonitorRadioStyle"),
            Margin = InRow,
            Tag = alignment,
            Content = label,
            IsChecked = _settings.DockAlignment == alignment
        };
        radio.Checked += OnAlignSelectionChanged;
        AlignListContainer.Children.Add(radio);
    }

    private void OnAlignSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { IsChecked: true, Tag: DockAlignment alignment } && _settings.DockAlignment != alignment)
        {
            _settings.DockAlignment = alignment;
            _settingsService.Save(_settings);
            _coordinator?.RebuildDocks();
        }
    }

    private void AddEdgeRadio(EdgePosition edge, string label)
    {
        var radio = new RadioButton
        {
            GroupName = "EdgeGroup",
            Style = (Style)FindResource("MonitorRadioStyle"),
            Margin = InRow,
            Tag = edge,
            Content = label,
            IsChecked = _settings.DockEdge == edge
        };
        radio.Checked += OnEdgeSelectionChanged;
        EdgeListContainer.Children.Add(radio);
    }

    private void OnEdgeSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { IsChecked: true, Tag: EdgePosition edge } && _settings.DockEdge != edge)
        {
            _settings.DockEdge = edge;
            _settingsService.Save(_settings);
            _coordinator?.RebuildDocks();
            PopulateAlignment(); // los extremos se llaman distinto según el borde
        }
    }

    private void OnRememberPositionsToggled(object sender, RoutedEventArgs e)
    {
        _settings.RememberNotePositions = RememberPositionsCheck.IsChecked == true;
        _settingsService.Save(_settings);
    }

    private void OnRestoreAllPlacementsClick(object sender, RoutedEventArgs e)
    {
        var answer = AppDialog.Show(this, Strings.RestoreAllPlacementsConfirm, Title,
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes) _coordinator?.RestoreAllNotePlacements();
    }

    private void OnRememberSizesToggled(object sender, RoutedEventArgs e)
    {
        _settings.RememberNoteSizes = RememberSizesCheck.IsChecked == true;
        _settingsService.Save(_settings);
    }

    private void OnLiveMarkdownToggled(object sender, RoutedEventArgs e)
    {
        _settings.LiveMarkdown = LiveMarkdownCheck.IsChecked == true;
        _settingsService.Save(_settings);
        ApplyLiveMarkdownToOpenNotes();
        _coordinator?.ReloadDocksLook(); // the previews follow the setting too
    }

    // Open notes switch at once: the layer is a display option, so there is nothing to reload.
    private void ApplyLiveMarkdownToOpenNotes()
    {
        NotePreview.Markdown = _settings.LiveMarkdown;
        foreach (var note in Application.Current.Windows.OfType<NoteWindow>()) note.SetLiveMarkdown(_settings.LiveMarkdown);
    }

    private void OnSpellCheckToggled(object sender, RoutedEventArgs e)
    {
        _settings.SpellCheck = SpellCheckCheck.IsChecked == true;
        _settingsService.Save(_settings);
        ApplySpellCheckToOpenNotes();
    }

    private void ApplySpellCheckToOpenNotes()
    {
        foreach (var note in Application.Current.Windows.OfType<NoteWindow>()) note.SetSpellCheck(_settings.SpellCheck);
    }

    private void OnLargeCheckboxesToggled(object sender, RoutedEventArgs e)
    {
        _settings.LargeCheckboxes = LargeCheckboxesCheck.IsChecked == true;
        _settingsService.Save(_settings);
        // Las notas abiertas toman la fuente nueva solas: su cuerpo usa DynamicResource.
        ThemeManager.LargeCheckboxes = _settings.LargeCheckboxes;
        ThemeManager.ApplySkin(Application.Current, ThemeManager.Skin);
    }

    private void OnMoveCompletedTasksToggled(object sender, RoutedEventArgs e)
    {
        _settings.MoveCompletedTasksToEnd = MoveCompletedTasksCheck.IsChecked == true;
        UpdateTaskPolicyNotes();
        _settingsService.Save(_settings);
    }

    private void OnCheckForUpdatesAutomaticallyToggled(object sender, RoutedEventArgs e)
    {
        _settings.CheckForUpdatesAutomatically = CheckForUpdatesAutomaticallyCheck.IsChecked == true;
        _settingsService.Save(_settings);
    }

    private void OnAutoHideTasksToggled(object sender, RoutedEventArgs e)
    {
        bool turningOn = AutoHideTasksCheck.IsChecked == true;
        // The deletion reaches every device and every person the note is shared with: say so at the moment it is turned on, and let it be cancelled.
        if (turningOn && !_settings.AutoHideCompletedTasks && _settings.SyncProfiles.Any(profile => profile.SyncEnabled)
            && AppDialog.Show(this, Strings.TaskAutoDeleteConfirm, Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            AutoHideTasksCheck.IsChecked = false;   // raises this handler again with the switch off: nothing else to do now
            return;
        }
        _settings.AutoHideCompletedTasks = turningOn;
        _settingsService.Save(_settings);
        UpdateAutoHideTasksUi();
    }

    /// <summary>El campo de plazo solo tiene sentido con el ajuste activado.</summary>
    private void UpdateAutoHideTasksUi()
    {
        AutoHideTasksDelayPanel.IsEnabled = AutoHideTasksCheck.IsChecked == true;
        UpdateTaskPolicyNotes();
    }

    /// <summary>
    /// Says what the two switches will not do: a note with its own choice for done tasks (its ⋯ menu) ignores them, and with sync on a
    /// deletion reaches the other devices as any edit does. Both used to be discovered by surprise (a task that did not move, a task that
    /// vanished from the phone).
    /// </summary>
    private void UpdateTaskPolicyNotes()
    {
        int own = _coordinator?.CountNotesWithOwnTaskPolicy() ?? 0;
        TaskPolicyOverrideNote.Visibility = own > 0 ? Visibility.Visible : Visibility.Collapsed;
        TaskPolicyOverrideNote.Text = own > 0 ? Strings.TaskPolicyOverrides(own) : "";

        bool syncOn = _settings.SyncProfiles.Any(profile => profile.SyncEnabled);
        TaskPolicySyncNote.Visibility = AutoHideTasksCheck.IsChecked == true && syncOn ? Visibility.Visible : Visibility.Collapsed;
        TaskPolicySyncNote.Text = Strings.TaskDeleteSyncs;
    }

    // Solo digitos: un desplegable de unidad al lado ya cubre "cuanto tiempo", y dejar pasar
    // letras o signos obligaria a validar despues en vez de evitarlo al teclear.
    private void OnDelayValuePreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }

    private void OnDelayValueChanged(object sender, TextChangedEventArgs e)
    {
        // Mientras el numero no sea valido (cuadro vacio a mitad de borrar, o "0") no hay nada que
        // guardar todavia -- se guarda en cuanto vuelva a serlo, sin forzar un valor por defecto a
        // mitad de escritura.
        if (!int.TryParse(AutoHideTasksDelayValueBox.Text, out var value) || value < 1) return;

        if (_settings.AutoHideCompletedTasksDelayValue == value) return;
        _settings.AutoHideCompletedTasksDelayValue = value;
        _settingsService.Save(_settings);
    }

    private void OnTrashRetentionPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }

    private void OnTrashRetentionChanged(object sender, TextChangedEventArgs e)
    {
        if (!int.TryParse(TrashRetentionValueBox.Text, out var value) || value < 1) return;

        if (_settings.TrashRetentionDays == value) return;
        _settings.TrashRetentionDays = value;
        _settingsService.Save(_settings);
    }

    private void OnSyncEnabledToggled(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady) return;
        _settings.SyncEnabled = SyncEnabledCheck.IsChecked == true;
        _settingsService.Save(_settings);
        _coordinator?.ConfigureAutomaticSync();
        UpdateSyncUi();
    }

    private void OnSyncProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncUiReady || _loadingSyncProfile || SyncProfileBox.SelectedItem is not ComboBoxItem { Tag: string id }) return;

        // Persistir antes de cambiar evita que los cambios escritos en el perfil anterior se
        // mezclen con el nuevo (en especial la clave envuelta y las notas seleccionadas).
        _settingsService.Save(_settings);
        _settings.ActiveSyncProfileId = id;
        SyncProfileStore.LoadActiveToLegacy(_settings);

        _loadingSyncProfile = true;
        _syncUiReady = false;
        try
        {
            LoadSyncProfileFields();
            _settingsService.Save(_settings);
        }
        finally
        {
            _syncUiReady = true;
            _loadingSyncProfile = false;
        }
        _coordinator?.ConfigureAutomaticSync();
    }

    private void OnSyncNewProfileClick(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady) return;
        _settingsService.Save(_settings);
        SyncProfileStore.Create(_settings, Strings.SyncProfileNewName(_settings.SyncProfiles.Count + 1));
        _settingsService.Save(_settings);
        ReloadSyncProfileUi();
        _coordinator?.ConfigureAutomaticSync();
    }

    private void OnSyncJoinInviteClick(object sender, RoutedEventArgs e) => OpenJoinLink(null);

    internal void OpenJoinLink(string? link)
    {
        if (!_syncUiReady || _syncService is null) return;
        _settingsService.Save(_settings);
        bool joined = InviteWindow.ShowJoin(this, _syncService, (url, token, share) =>
        {
            _syncService.JoinWithInvitation(share?.ProfileName ?? share?.Tag ?? Strings.InviteProfileName,
                url, token, share?.Tag, share?.Key);
        }, link);
        if (joined) RefreshAfterSpaceChange();
    }

    private void OnSyncCreateInviteClick(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady) return;
        InviteWindow.ShowCreate(this, SyncServerUrlBox.Text.Trim());
    }

    private void OnSyncCreateSpaceClick(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady || _syncService is null) return;
        if (InviteWindow.ShowCreateSpace(this, SyncServerUrlBox.Text.Trim(), _syncService)) RefreshAfterSpaceChange();
    }

    private void OnSyncInviteToSpaceClick(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady || _syncService is null || !TryGetSpaceServer(out var url)) return;
        var token = _syncService.GetServerToken();
        if (!IsLockedSpaceProfile || string.IsNullOrWhiteSpace(token))
        {
            AppDialog.Show(this, Strings.SharedSpaceSelect, Strings.SharedSpaces, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        InviteWindow.ShowShareSpace(this, url, token, _syncService.GetOrCreateShareCode());
    }

    private bool TryGetSpaceServer(out string url)
    {
        url = SyncServerUrlBox.Text.Trim();
        if (InviteWindow.IsSharedSpaceServer(url)) return true;
        AppDialog.Show(this, Strings.SharedSpaceServer, Strings.SharedSpaces, MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    private void RefreshAfterSpaceChange()
    {
        ReloadSyncProfileUi();
        _coordinator?.ConfigureAutomaticSync();
        _coordinator?.RefreshAll();
    }

    /// <summary>«Personas de este servidor»: los espacios creados con invitaciones y su «Revocar» (también con el token de administrador).</summary>
    private void OnSyncPeopleClick(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady) return;
        PeopleWindow.Show(this, SyncServerUrlBox.Text.Trim());
    }

    /// <summary>«Sincronizar el aspecto con este perfil»: es del perfil elegido (cada perfil decide si lleva el aspecto), no de todo el equipo.</summary>
    private void OnSyncLookToggled(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady) return;
        var profile = SyncProfileStore.GetActive(_settings);
        profile.SyncLook = SyncLookCheck.IsChecked == true;
        // Sin esto, activarlo no llevaría nada hasta que algo cambiase: la primera pasada toma el aspecto del almacén si ya hay uno, o sube el de aquí.
        profile.LookHash = null;
        profile.LookStamp = null;
        _settingsService.Save(_settings);
    }

    private void OnSyncDeleteProfileClick(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady) return;
        if (_settings.SyncProfiles.Count <= 1)
        {
            AppDialog.Show(this, Strings.SyncProfileLastRemaining, Strings.SyncSectionTitle,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (AppDialog.Show(this, Strings.SyncProfileDeleteConfirm, Strings.SyncSectionTitle,
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        _settingsService.Save(_settings);
        var removedKey = SyncProfileStore.BaseKeyOfActive(_settings);
        if (SyncProfileStore.DeleteActive(_settings)) _coordinator?.ForgetSyncProfile(removedKey);
        _settingsService.Save(_settings);
        ReloadSyncProfileUi();
        _coordinator?.ConfigureAutomaticSync();
    }

    private void OnSyncProfileNameLostFocus(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady) return;
        var profile = SyncProfileStore.GetActive(_settings);
        var name = SyncProfileNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) name = Strings.SyncProfileNewName(1);
        if (profile.Name == name || Strings.SyncProfileDisplayName(profile.Name) == name) return; // the translated default shown in the box is not an edit

        profile.Name = name;
        _settingsService.Save(_settings);
        PopulateSyncProfiles();
    }

    private void PopulateSyncProfiles()
    {
        _loadingSyncProfile = true;
        try
        {
            SyncProfileBox.Items.Clear();
            foreach (var profile in _settings.SyncProfiles)
            {
                SyncProfileBox.Items.Add(new ComboBoxItem { Content = Strings.SyncProfileDisplayName(profile.Name), Tag = profile.Id });
            }

            var index = _settings.SyncProfiles.FindIndex(profile => profile.Id == _settings.ActiveSyncProfileId);
            SyncProfileBox.SelectedIndex = index < 0 ? 0 : index;
            var activeName = Strings.SyncProfileDisplayName(SyncProfileStore.GetActive(_settings).Name);
            SyncProfileNameBox.Text = activeName;
            SyncProfileNameDisplayText.Text = activeName;
            bool hasProfileChoices = _settings.SyncProfiles.Count > 1;
            SyncProfileBox.Visibility = hasProfileChoices ? Visibility.Visible : Visibility.Collapsed;
            SyncProfileNameDisplay.Visibility = hasProfileChoices ? Visibility.Collapsed : Visibility.Visible;
        }
        finally
        {
            _loadingSyncProfile = false;
        }
    }

    private void ReloadSyncProfileUi()
    {
        _loadingSyncProfile = true;
        _syncUiReady = false;
        try
        {
            PopulateSyncProfiles();
            LoadSyncProfileFields();
        }
        finally
        {
            _syncUiReady = true;
            _loadingSyncProfile = false;
        }
    }

    private void LoadSyncProfileFields()
    {
        // El nombre también es del perfil activo: sin esto, al cambiar de perfil la caja se quedaba con el del anterior y, al perder el foco,
        // OnSyncProfileNameLostFocus le ponía ese nombre al perfil nuevo.
        var activeName = Strings.SyncProfileDisplayName(SyncProfileStore.GetActive(_settings).Name);
        SyncProfileNameBox.Text = activeName;
        SyncProfileNameDisplayText.Text = activeName;
        SyncEnabledCheck.IsChecked = _settings.SyncEnabled;
        SyncLookCheck.IsChecked = SyncProfileStore.GetActive(_settings).SyncLook;
        SyncAllNotesRadio.IsChecked = _settings.SyncScope == SyncScopeKind.AllNotes;
        SyncSelectedNotesRadio.IsChecked = _settings.SyncScope == SyncScopeKind.SelectedNotes;
        SyncTagRadio.IsChecked = _settings.SyncScope == SyncScopeKind.Tag;
        SyncFolderRadio.IsChecked = _settings.SyncTransport == SyncTransportKind.Folder;
        SyncServerRadio.IsChecked = _settings.SyncTransport == SyncTransportKind.Server;
        SyncWebDavRadio.IsChecked = _settings.SyncTransport == SyncTransportKind.WebDav;
        SyncFolderPathBox.Text = _settings.SyncFolderPath ?? string.Empty;
        SyncServerUrlBox.Text = _settings.SyncServerUrl ?? string.Empty;
        SyncServerTokenBox.Text = _syncService?.GetServerToken() ?? string.Empty;
        SyncWebDavUsernameBox.Text = _settings.SyncWebDavUsername ?? string.Empty;
        SyncWebDavPasswordBox.Password = _syncService?.GetWebDavPassword() ?? string.Empty;
        SyncCodeBox.Clear();
        SyncAutomaticCheck.IsChecked = _settings.SyncAutomatically;
        SyncIntervalValueBox.Text = Math.Clamp(_settings.SyncIntervalMinutes, 1, 1440).ToString();
        UpdateSyncLastSyncUi();
        UpdateSyncConflictsUi();
        UpdateSyncUi();
    }

    private void PopulateSyncTags()
    {
        SyncTagBox.Items.Clear();
        foreach (var tag in _coordinator?.GetSyncTags() ?? Array.Empty<string>())
            SyncTagBox.Items.Add(new ComboBoxItem { Content = _coordinator?.TagDisplayName(tag) ?? tag, Tag = tag });
        SyncTagBox.SelectedIndex = SyncTagBox.Items.OfType<ComboBoxItem>()
            .ToList().FindIndex(item => string.Equals(item.Tag as string, _settings.SyncTag,
                StringComparison.OrdinalIgnoreCase));
    }

    private bool IsLockedSpaceProfile => _settings.SyncTransport == SyncTransportKind.Server &&
        _settings.SyncScope == SyncScopeKind.Tag && SyncInvite.IsSharedSpaceTag(_settings.SyncTag);

    private void OnSyncScopeChanged(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady || IsLockedSpaceProfile || sender is not RadioButton { IsChecked: true } radio) return;

        _settings.SyncScope = radio == SyncSelectedNotesRadio ? SyncScopeKind.SelectedNotes
            : radio == SyncTagRadio ? SyncScopeKind.Tag : SyncScopeKind.AllNotes;
        _settingsService.Save(_settings);
        UpdateSyncUi();
    }

    private void OnSyncChooseNotesClick(object sender, RoutedEventArgs e)
    {
        _coordinator?.OpenSyncNotesSelector(this);
        UpdateSyncUi();
    }

    private void OnSyncTagChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncUiReady || IsLockedSpaceProfile || SyncTagBox.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        _settings.SyncTag = tag;
        _settingsService.Save(_settings);
        UpdateSyncUi();
    }

    private void OnSyncProviderChanged(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady || IsLockedSpaceProfile || sender is not RadioButton { IsChecked: true } radio) return;
        _settings.SyncTransport = radio == SyncServerRadio
            ? SyncTransportKind.Server
            : radio == SyncWebDavRadio
                ? SyncTransportKind.WebDav
                : SyncTransportKind.Folder;
        _settingsService.Save(_settings);
        UpdateSyncUi();
    }

    private void OnSyncValueChanged(object sender, TextChangedEventArgs e)
    {
        if (!_syncUiReady) return;
        _settings.SyncFolderPath = SyncFolderPathBox.Text.Trim();
        _settings.SyncServerUrl = SyncServerUrlBox.Text.Trim();
        _settingsService.Save(_settings);
        UpdateInsecureUrlWarning();
    }

    private void UpdateInsecureUrlWarning()
    {
        bool usesUrl = SyncServerRadio.IsChecked == true || SyncWebDavRadio.IsChecked == true;
        SyncInsecureUrlText.Visibility = usesUrl && SyncEndpointSecurity.ExposesCredentials(SyncServerUrlBox.Text.Trim())
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OnSyncTokenLostFocus(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady || _syncService is null) return;
        _syncService.SetServerToken(SyncServerTokenBox.Text);
        SyncServerTokenBox.Text = _syncService.GetServerToken();
        _settingsService.Save(_settings);
    }

    private void OnSyncWebDavUsernameLostFocus(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady) return;
        _settings.SyncWebDavUsername = SyncWebDavUsernameBox.Text.Trim();
        _settingsService.Save(_settings);
    }

    private void OnSyncWebDavPasswordLostFocus(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady || _syncService is null) return;
        _syncService.SetWebDavPassword(SyncWebDavPasswordBox.Password);
        SyncWebDavPasswordBox.Password = _syncService.GetWebDavPassword();
    }

    private void OnSyncAutomaticToggled(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady) return;
        _settings.SyncAutomatically = SyncAutomaticCheck.IsChecked == true;
        _settingsService.Save(_settings);
        _coordinator?.ConfigureAutomaticSync();
        UpdateSyncUi();
    }

    private void OnSyncIntervalPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }

    private void OnSyncIntervalLostFocus(object sender, RoutedEventArgs e)
    {
        if (!_syncUiReady) return;
        if (!int.TryParse(SyncIntervalValueBox.Text, out var minutes))
            minutes = _settings.SyncIntervalMinutes;

        _settings.SyncIntervalMinutes = Math.Clamp(minutes, 1, 1440);
        SyncIntervalValueBox.Text = _settings.SyncIntervalMinutes.ToString();
        _settingsService.Save(_settings);
        _coordinator?.ConfigureAutomaticSync();
    }

    private void OnSyncBrowseClick(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = Strings.SyncFolderLabel,
            SelectedPath = SyncFolderPathBox.Text
        };
        if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

        SyncFolderPathBox.Text = dialog.SelectedPath;
        _settings.SyncFolderPath = dialog.SelectedPath;
        _settingsService.Save(_settings);
    }

    private void OnSyncGenerateCodeClick(object sender, RoutedEventArgs e)
    {
        if (_syncService is null) return;
        try
        {
            SyncCodeBox.Text = _syncService.GetOrCreateSyncCode();
            SecretClipboard.SetText(SyncCodeBox.Text);
            SyncStatusText.Text = Strings.SyncCodeCopiedStatus;
        }
        catch (Exception ex)
        {
            SyncStatusText.Text = Strings.SyncErrorStatus(ex.Message);
        }
    }

    private void OnSyncShareProfileClick(object sender, RoutedEventArgs e)
    {
        if (_syncService is null) return;
        try
        {
            SyncCodeBox.Text = _syncService.GetOrCreateShareCode();
            SecretClipboard.SetText(SyncCodeBox.Text);
            SyncStatusText.Text = Strings.SyncShareCodeCopiedStatus;
        }
        catch (Exception ex)
        {
            SyncStatusText.Text = Strings.SyncErrorStatus(ex.Message);
        }
    }

    private void OnSyncShowQrClick(object sender, RoutedEventArgs e)
    {
        if (_syncService is null) return;
        try
        {
            // El código no se copia al portapapeles ni se deja en el cuadro de texto: el QR es solo para enseñarlo un momento.
            var qr = ShareQr.Build(_syncService.GetOrCreateShareCode());
            if (qr.TooLarge)
            {
                SyncStatusText.Text = Strings.QrTooLargeStatus;
                return;
            }
            new ShareQrWindow(this, qr).ShowDialog();
        }
        catch (Exception ex)
        {
            SyncStatusText.Text = Strings.SyncErrorStatus(ex.Message);
        }
    }

    private void OnSyncRevokeAccessClick(object sender, RoutedEventArgs e)
    {
        if (_syncService is null || _settings.SyncEnabled != true) return;

        var answer = AppDialog.Show(this, Strings.SyncRevokeAccessConfirm, Strings.SyncSectionTitle,
            MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (answer != MessageBoxResult.OK) return;

        try
        {
            if (_syncService.RevokeSharedAccess(out var error))
            {
                SyncCodeBox.Clear();
                SyncStatusText.Text = Strings.SyncRevokeAccessCompletedStatus;
            }
            else
            {
                SyncStatusText.Text = Strings.SyncErrorStatus(error ?? "The old profile codes could not be revoked.");
            }
        }
        catch (Exception ex)
        {
            SyncStatusText.Text = Strings.SyncErrorStatus(ex.Message);
        }
    }

    private void OnSyncImportCodeClick(object sender, RoutedEventArgs e)
    {
        if (_syncService is null || IsLockedSpaceProfile) return;
        try
        {
            // «New» creates the profile with an automatic name; the code's own name ("Familia") replaces it, so you can tell what you joined.
            var joined = _syncService.ImportSyncCode(SyncCodeBox.Text, Strings.SyncProfileNewName(_settings.SyncProfiles.Count));
            ReloadSyncProfileUi();
            SyncStatusText.Text = Strings.SyncCodeImportedStatus(joined);
        }
        catch (FormatException)
        {
            SyncStatusText.Text = Strings.SyncInvalidCode;
        }
        catch (Exception ex)
        {
            SyncStatusText.Text = Strings.SyncErrorStatus(ex.Message);
        }
    }

    private void OnSyncNowClick(object sender, RoutedEventArgs e)
    {
        if (_syncService is null || _coordinator is null) return;
        try
        {
            var result = _coordinator.Synchronize();
            // The message asks for a code: show the buttons that make or take one, which sit under «More».
            if (result.Error == SyncService.NoSyncCodeError)
            {
                _syncMoreOpen = true;
                UpdateSyncUi();
            }
            SyncStatusText.Text = result.Succeeded
                ? Strings.SyncCompletedStatus(result.Uploaded, result.Downloaded, result.Merged)
                : result.Error?.Contains("401", StringComparison.Ordinal) == true
                    ? Strings.SyncUnauthorizedStatus
                    : Strings.SyncErrorStatus(result.Error ?? "Unknown error");
            UpdateSyncLastSyncUi();
            UpdateSyncConflictsUi();
        }
        catch (Exception ex)
        {
            SyncStatusText.Text = Strings.SyncErrorStatus(ex.Message);
        }
    }

    private void OnSyncCopyReportClick(object sender, RoutedEventArgs e)
    {
        if (_syncService is null) return;
        try
        {
            Clipboard.SetText(_syncService.BuildDiagnosticsReport(AppInfo.Version, Environment.OSVersion.VersionString));
            SyncStatusText.Text = Strings.SyncReportCopiedStatus;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
        {
            // The clipboard can be held by another program for a moment.
            SyncStatusText.Text = Strings.SyncCopyReportFailed;
        }
    }

    // Sync's advanced actions (device code, share, QR, revoke, import, report) sit behind «More»; a search hit or notice inside opens it.
    private bool _syncMoreOpen;

    private void OnSyncMoreClick(object sender, RoutedEventArgs e)
    {
        _syncMoreOpen = !_syncMoreOpen;
        ApplySyncMore();
    }

    private void ApplySyncMore()
    {
        SyncMoreDetails.Visibility = _syncMoreOpen ? Visibility.Visible : Visibility.Collapsed;
        SyncMoreButton.Content = Strings.SyncMore + (_syncMoreOpen ? "  \u25B4" : "  \u25BE");
    }

    private void UpdateSyncUi()
    {
        bool enabled = SyncEnabledCheck.IsChecked == true;
        bool folder = SyncFolderRadio.IsChecked == true;
        bool server = SyncServerRadio.IsChecked == true;
        bool webDav = SyncWebDavRadio.IsChecked == true;
        bool editableScope = enabled && !IsLockedSpaceProfile;
        SyncDetails.Visibility = enabled || _peekSyncDetails ? Visibility.Visible : Visibility.Collapsed;
        ApplySyncMore();
        SyncFolderRadio.IsEnabled = editableScope;
        SyncServerRadio.IsEnabled = editableScope;
        SyncWebDavRadio.IsEnabled = editableScope;
        SyncFolderPathBox.IsEnabled = enabled && folder;
        SyncBrowseButton.IsEnabled = enabled && folder;
        SyncServerUrlBox.IsEnabled = enabled && !folder;
        SyncServerTokenGrid.Visibility = server ? Visibility.Visible : Visibility.Collapsed;
        SyncServerTokenBox.IsEnabled = enabled && server;
        SyncWebDavUsernameGrid.Visibility = webDav ? Visibility.Visible : Visibility.Collapsed;
        SyncWebDavPasswordGrid.Visibility = webDav ? Visibility.Visible : Visibility.Collapsed;
        SyncWebDavHintText.Visibility = webDav ? Visibility.Visible : Visibility.Collapsed;
        // Only the chosen method's fields: the others read as things still to be filled in.
        ShowIfApplies(SyncFolderGrid, folder);
        ShowIfApplies(SyncServerUrlGrid, !folder);
        ShowIfApplies(SyncGuideText, !folder);
        ShowIfApplies(SyncCreateInviteButton, server);
        ShowIfApplies(SyncPeopleButton, server);
        ShowIfApplies(SyncSpacesPanel, server);
        ShowIfApplies(SyncChooseNotesButton, _settings.SyncScope == SyncScopeKind.SelectedNotes);
        // "All notes" is already on the pressed button just above.
        ShowIfApplies(SyncSelectionSummary, _settings.SyncScope != SyncScopeKind.AllNotes);
        UpdateInsecureUrlWarning();
        SyncWebDavUsernameBox.IsEnabled = enabled && webDav;
        SyncWebDavPasswordBox.IsEnabled = enabled && webDav;
        SyncCodeBox.IsEnabled = enabled;
        SyncGenerateCodeButton.IsEnabled = enabled;
        SyncShareProfileButton.IsEnabled = enabled;
        SyncRevokeAccessButton.IsEnabled = enabled && _settings.WrappedSyncKey is not null;
        SyncImportCodeButton.IsEnabled = editableScope;
        SyncNowButton.IsEnabled = enabled;
        SyncAllNotesRadio.IsEnabled = editableScope;
        SyncSelectedNotesRadio.IsEnabled = editableScope;
        SyncTagRadio.IsEnabled = editableScope;
        SyncChooseNotesButton.IsEnabled = editableScope;
        SyncTagBox.Visibility = _settings.SyncScope == SyncScopeKind.Tag ? Visibility.Visible : Visibility.Collapsed;
        SyncTagBox.IsEnabled = editableScope;
        SyncAutomaticCheck.IsEnabled = enabled;
        SyncIntervalValueBox.IsEnabled = enabled && _settings.SyncAutomatically;
        SyncNewProfileButton.IsEnabled = true;
        SyncDeleteProfileButton.IsEnabled = _settings.SyncProfiles.Count > 1;
        SyncProfileNameBox.IsEnabled = true;
        if (!enabled) SyncStatusText.Text = Strings.SyncDisabledStatus;
        else if (string.IsNullOrWhiteSpace(SyncStatusText.Text) || SyncStatusText.Text == Strings.SyncDisabledStatus) SyncStatusText.Text = Strings.SyncReadyStatus;
        SyncSelectionSummary.Text = _settings.SyncScope == SyncScopeKind.SelectedNotes
            ? Strings.SyncSelectedCount(_settings.SyncNoteIds.Count)
            : _settings.SyncScope == SyncScopeKind.Tag && _settings.SyncTag is { } tag ? (_coordinator?.TagDisplayName(tag) ?? tag)
            : _settings.SyncScope == SyncScopeKind.Tag ? Strings.SyncChooseTag
            : Strings.SyncScopeAll;
    }

    /// <summary>Shows an option only where it applies, or when a settings search points at it.</summary>
    private void ShowIfApplies(FrameworkElement element, bool applies)
    {
        bool searched = _peekSyncTarget is { } target && (target == element || target.IsDescendantOf(element));
        element.Visibility = applies || searched ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateSyncLastSyncUi()
    {
        SyncLastSyncText.Text = _settings.LastSyncAt is { } at
            ? Strings.SyncLastSyncAt(at)
            : Strings.SyncLastSyncNever;
    }

    private IReadOnlyList<string>? _shownTags;

    private void OnNotesRefreshed()
    {
        if (_coordinator is null) return;
        var tags = _coordinator.GetSyncTags();
        // Rebuilding a list under the pointer (an open drop-down) is only worth it when the tags really changed.
        if (_shownTags is not null && _shownTags.SequenceEqual(tags, StringComparer.Ordinal)) return;
        PopulateWheelTags();
        PopulateSyncTags();
    }

    private void OnSyncStateChanged()
    {
        UpdateSyncLastSyncUi();
        UpdateSyncConflictsUi();
    }

    private void UpdateSyncConflictsUi()
    {
        var count = _syncService?.GetConflicts().Count ?? 0;
        SyncConflictsText.Text = count == 0 ? Strings.SyncNoConflicts : Strings.SyncConflictsCount(count);
        SyncConflictsButton.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        SyncConflictsButton.IsEnabled = _settings.SyncEnabled;
    }

    private void OnSyncConflictsClick(object sender, RoutedEventArgs e)
    {
        _coordinator?.OpenSyncConflicts(this);
    }

    private void PopulateDelayUnits()
    {
        DelayUnitContainer.Children.Clear();
        AddDelayUnitRadio(TaskDelayUnit.Minutes, Strings.TaskDelayMinutesUnit);
        AddDelayUnitRadio(TaskDelayUnit.Hours, Strings.TaskDelayHoursUnit);
        AddDelayUnitRadio(TaskDelayUnit.Days, Strings.TaskDelayDaysUnit);
        AddDelayUnitRadio(TaskDelayUnit.Weeks, Strings.TaskDelayWeeksUnit);
    }

    private void AddDelayUnitRadio(TaskDelayUnit unit, string label)
    {
        var radio = new RadioButton
        {
            GroupName = "DelayUnitGroup",
            Style = (Style)FindResource("DelayUnitToggleStyle"),
            Tag = unit,
            Content = label,
            IsChecked = _settings.AutoHideCompletedTasksDelayUnit == unit
        };
        radio.Checked += OnDelayUnitChanged;
        DelayUnitContainer.Children.Add(radio);
    }

    private void OnDelayUnitChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { IsChecked: true, Tag: TaskDelayUnit unit } && _settings.AutoHideCompletedTasksDelayUnit != unit)
        {
            _settings.AutoHideCompletedTasksDelayUnit = unit;
            _settingsService.Save(_settings);
        }
    }

    private void PopulateAppearance()
    {
        AppearanceListContainer.Children.Clear();
        foreach (var (mode, label) in new[]
                 {
                     // Same order as the Android list: the "follow the system" choice first, then the plain looks, then the retro ones.
                     (AppearanceMode.System, Strings.AppearanceSystem),
                     (AppearanceMode.Dark, Strings.AppearanceDark),
                     (AppearanceMode.Light, Strings.AppearanceLight),
                     (AppearanceMode.Pastel, Strings.AppearancePastel),
                     (AppearanceMode.Midnight, Strings.AppearanceMidnight),
                     (AppearanceMode.Aldune, Strings.AppearanceAldune),
                     (AppearanceMode.XpLight, Strings.AppearanceXpLight),
                     (AppearanceMode.XpDark, Strings.AppearanceXpDark),
                     (AppearanceMode.TelecomLight, Strings.AppearanceTelecomLight),
                     (AppearanceMode.TelecomDark, Strings.AppearanceTelecomDark),
                     (AppearanceMode.Bash, Strings.AppearanceBash),
                     (AppearanceMode.Phosphor, Strings.AppearancePhosphor),
                     (AppearanceMode.TravelNotebookLight, Strings.AppearanceTravelNotebookLight),
                     (AppearanceMode.TravelNotebookDark, Strings.AppearanceTravelNotebookDark),
                     (AppearanceMode.FieldNotebookLight, Strings.AppearanceFieldNotebookLight),
                     (AppearanceMode.FieldNotebookDark, Strings.AppearanceFieldNotebookDark),
                     (AppearanceMode.GridNotebookLight, Strings.AppearanceGridNotebookLight),
                     (AppearanceMode.GridNotebookDark, Strings.AppearanceGridNotebookDark)
                 })
        {
            var radio = new RadioButton
            {
                GroupName = "AppearanceGroup",
                Style = (Style)FindResource("AppearanceCardStyle"),
                Tag = mode,
                Content = AppearanceCard(mode, label),
                IsChecked = _settings.Appearance == mode
            };
            System.Windows.Automation.AutomationProperties.SetName(radio, label);
            radio.Checked += OnAppearanceSelectionChanged;
            AppearanceListContainer.Children.Add(radio);
        }
        PopulateAspectColors();
    }

    /// <summary>
    /// A miniature of the app in <paramref name="mode"/>'s own palette (title bar, a card with two lines of text, an accent pill) above its name,
    /// so a look can be chosen by seeing it. Colours come from the palette the look really applies, never from literals.
    /// </summary>
    private UIElement AppearanceCard(AppearanceMode mode, string label)
    {
        // "Same as Windows" is shown half dark and half light; the other looks have a single miniature.
        UIElement preview = LookMiniature(mode, ThemeManager.WindowsUsesLightTheme());
        if (mode == AppearanceMode.System)
        {
            var light = LookMiniature(mode, true);
            var rightHalf = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            foreach (var (color, offset) in new[] { (Colors.Transparent, 0.0), (Colors.Transparent, 0.5), (Colors.Black, 0.5), (Colors.Black, 1.0) })
                rightHalf.GradientStops.Add(new GradientStop(color, offset));
            light.OpacityMask = rightHalf;
            preview = new Grid { Children = { LookMiniature(mode, false), light } };
        }

        var name = new TextBlock { Text = label, Margin = new Thickness(2, 6, 2, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        name.SetResourceReference(TextBlock.ForegroundProperty, "AlduneTextBrush");
        return new StackPanel { Children = { preview, name } };
    }

    private Border LookMiniature(AppearanceMode mode, bool windowsUsesLight)
    {
        var palette = AppPalette.For(mode, windowsUsesLight, _settings.ColorsFor(mode));
        SolidColorBrush Brush(string token)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette[token]));
            brush.Freeze();
            return brush;
        }
        Border Bar(string token, double width, double height, double opacity = 1) => new()
        {
            Width = width, Height = height, Background = Brush(token), CornerRadius = new CornerRadius(2), Opacity = opacity,
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 4),
        };

        var card = new StackPanel { Margin = new Thickness(8, 6, 8, 8) };
        card.Children.Add(Bar("Text", 70, 5));
        card.Children.Add(Bar("MutedText", 108, 4, 0.8));
        card.Children.Add(Bar("MutedText", 84, 4, 0.8));
        card.Children.Add(new Border { Width = 34, Height = 11, Background = Brush("Accent"), CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 2, 0, 0) });

        var preview = new Border
        {
            Background = Brush("Ground"), BorderBrush = Brush("Border"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Height = 84, ClipToBounds = true,
            Child = new DockPanel
            {
                Children =
                {
                    new Border { Height = 14, Background = Brush("TitleBar"), Child = new Border { Width = 28, Height = 4, Background = Brush("MutedText"), CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(8, 0, 0, 0) } },
                    new Border { Background = Brush("Surface"), CornerRadius = new CornerRadius(3), Margin = new Thickness(8, 6, 8, 6), Child = card },
                },
            },
        };
        DockPanel.SetDock(((DockPanel)preview.Child).Children[0], Dock.Top);
        return preview;
    }

    /// <summary>Los huecos de color del aspecto elegido (solo los retro tienen): cada uno con su muestra,
    /// su valor, muestras de un clic y «Elegir color…»; las paletas predefinidas y restablecer.</summary>
    private void PopulateAspectColors()
    {
        AspectColorsContainer.Children.Clear();
        if (AspectCatalog.For(_settings.Appearance) is not { } aspect) return;
        var colors = AspectCatalog.Resolve(aspect.Mode, _settings.ColorsFor(aspect.Mode));

        if (aspect.Presets.Count > 0)
        {
            var presets = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            presets.Children.Add(Label(Strings.AspectPalettePresets));
            foreach (var preset in aspect.Presets)
            {
                var button = AspectButton(preset.Name);
                button.Click += (_, _) => SetAspectColors(aspect, preset.Colors);
                presets.Children.Add(button);
            }
            AspectColorsContainer.Children.Add(presets);
        }

        foreach (var slot in aspect.Slots)
        {
            var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            row.Children.Add(Label(Strings.AspectSlotName(slot.Id)));
            var current = Swatch(colors[slot.Id], selected: true);
            // The square of the colour in use opens the same picker as «Choose color…».
            current.Cursor = Cursors.Hand;
            current.ToolTip = Strings.AppearanceUniformColorPick;
            row.Children.Add(current);
            var value = new TextBlock
            {
                Text = colors[slot.Id], FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0),
            };
            value.SetResourceReference(TextBlock.FontSizeProperty, "AlduneTextSmall");
            value.SetResourceReference(TextBlock.ForegroundProperty, "AlduneTextBrush");
            row.Children.Add(value);
            foreach (var suggestion in slot.Suggestions)
            {
                var swatch = Swatch(suggestion, selected: false);
                swatch.Cursor = Cursors.Hand;
                swatch.ToolTip = suggestion;
                swatch.MouseLeftButtonUp += (_, _) => SetAspectColors(aspect, new Dictionary<string, string> { [slot.Id] = suggestion });
                row.Children.Add(swatch);
            }
            var pick = AspectButton(Strings.AppearanceUniformColorPick);
            void Pick()
            {
                var picked = CustomColorWindow.Show(this, colors[slot.Id]);
                if (picked is not null) SetAspectColors(aspect, new Dictionary<string, string> { [slot.Id] = picked });
            }
            pick.Click += (_, _) => Pick();
            current.MouseLeftButtonUp += (_, _) => Pick();
            row.Children.Add(pick);
            AspectColorsContainer.Children.Add(row);
        }

        var reset = AspectButton(Strings.AspectResetColors);
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        reset.Click += (_, _) =>
        {
            _settings.AspectColors?.Remove(aspect.Id);
            SaveAndApplyAppearance();
        };
        AspectColorsContainer.Children.Add(reset);

        TextBlock Label(string text)
        {
            var label = new TextBlock
            {
                Text = text, Width = Math.Round(110 * ThemeManager.TextFactor), VerticalAlignment = VerticalAlignment.Center,
            };
            label.SetResourceReference(TextBlock.FontSizeProperty, "AlduneTextBody");
            label.SetResourceReference(TextBlock.ForegroundProperty, "AlduneTextBrush");
            return label;
        }
    }

    // La muestra pinta el color del hueco del aspecto (eso es dato, no chrome); solo el borde sale de la paleta.
    private static Border Swatch(string color, bool selected)
    {
        var swatch = new Border
        {
            Width = Math.Round(22 * ThemeManager.TextFactor), Height = Math.Round(16 * ThemeManager.TextFactor), Margin = new Thickness(0, 0, 4, 0),
            BorderThickness = new Thickness(selected ? 2 : 1),
            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),
        };
        swatch.SetResourceReference(Border.BorderBrushProperty, "AlduneBorderBrush");
        return swatch;
    }

    private Button AspectButton(string text) => new()
    {
        Content = text, Style = (Style)FindResource("RecordButtonStyle"),
        Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0),
    };

    private void SetAspectColors(AspectDefinition aspect, IReadOnlyDictionary<string, string> changes)
    {
        _settings.AspectColors ??= [];
        if (!_settings.AspectColors.TryGetValue(aspect.Id, out var colors))
            _settings.AspectColors[aspect.Id] = colors = [];
        foreach (var (slot, value) in changes) colors[slot] = value;
        SaveAndApplyAppearance();
    }

    // A diferencia del idioma, se aplica en el acto: todas las ventanas usan los pinceles de la
    // paleta por referencia (DynamicResource), así que cambian solas.
    private void OnAppearanceSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { IsChecked: true, Tag: AppearanceMode mode } || _settings.Appearance == mode) return;
        var suggestedTheme = AppearanceChoice.Select(_settings, mode);
        SaveAndApplyAppearance();

        // Cada aspecto propone su tema de notas, pero nunca lo cambia sin preguntar.
        if (suggestedTheme is not null &&
            AppDialog.Show(this, Strings.AspectSuggestTheme(Strings.ThemeDisplayName(NoteThemes.Resolve(suggestedTheme, _settings.CustomThemes))),
                Strings.AppearanceSectionTitle, MessageBoxButton.YesNo) == MessageBoxResult.Yes)
        {
            ActivateTheme(suggestedTheme, rebuild: true);
        }
    }

    private void SaveAndApplyAppearance()
    {
        _settingsService.Save(_settings);
        ApplyAppearance();
        UpdateColorsLookNotice();
        UpdateNoteFontLookNotice();
        RefreshAppearanceCards();
    }

    /// <summary>The look miniatures are drawn once from each look's palette: when a look's colours are edited they are drawn again, so a card never shows the old ones.</summary>
    private void RefreshAppearanceCards()
    {
        foreach (var radio in AppearanceListContainer.Children.OfType<RadioButton>())
            if (radio.Tag is AppearanceMode mode)
                radio.Content = AppearanceCard(mode, System.Windows.Automation.AutomationProperties.GetName(radio));
    }

    private void OnColorsLookNoticeClick(object sender, MouseButtonEventArgs e)
    {
        if (NoteDisplayColor.IsActive(_settings.UniformNoteColor)) ShowOption("Appearance", "UniformColorCheck");
        else ShowOption("Appearance", null);
    }

    /// <summary>Tells, at the top of the note colours page, when the look in use will not show them as chosen.</summary>
    private void UpdateColorsLookNotice()
    {
        var kind = SkinColorNotice.For(AppSkin.For(ThemeManager.SkinMode(_settings.Appearance), _settings.NoteColorAsStripe).Card, "#A8E0B4", _settings.UniformNoteColor);
        string? text = NoteDisplayColor.IsActive(_settings.UniformNoteColor) ? Strings.UniformColorNotice
            : kind is SkinColorNoticeKind.ColorsNotShown or SkinColorNoticeKind.ChannelColors ? Strings.SkinColorNotice(kind) : null;
        ColorsLookNotice.Text = text ?? string.Empty;
        ColorsLookNoticeBox.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplyAppearance()
    {
        var mode = _settings.Appearance;
        ThemeManager.Apply(Application.Current, mode, _settings.ColorsFor(mode));
        ThemeManager.ApplySkin(Application.Current, AppSkin.For(ThemeManager.SkinMode(mode), _settings.NoteColorAsStripe));
        ThemeManager.ApplyShape(Application.Current, _settings);
        RedrawDockMiniatures();
        // Las casillas usan Click, no Checked: fijarlas desde código no dispara sus manejadores.
        SquareCornersCheck.IsChecked = _settings.CornersSquare;
        UpdateNoteColorStripeUi();
        SyncSignalCheck.IsChecked = _settings.SyncSignalVisible;
        // Esquinas y pestañas espejadas se fijan al crear cada pestaña: hay que rehacer las pestañas (con el fundido suave, sin recrear la ventana).
        _coordinator?.RefreshNoteAppearance(softDocks: true);
        PopulateAspectColors();
    }

    // Los nombres de los idiomas ("Español"/"English") no se traducen: un idioma se nombra a sí
    // mismo igual sea cual sea el idioma activo de la interfaz, que es la convención de cualquier
    // selector de idioma.
    private ComboBox? _languageBox;
    private bool _loadingLanguages;

    /// <summary>The language picker: a drop-down (eight tall radio cards took a third of the page) with each language in its own name and, in grey,
    /// its name in the current language, as before.</summary>
    private void PopulateLanguages()
    {
        LanguageListContainer.Children.Clear();
        _loadingLanguages = true;
        _languageBox = new ComboBox { MinWidth = 300, HorizontalAlignment = HorizontalAlignment.Left, Style = (Style)FindResource("DarkComboBoxStyle") };
        System.Windows.Automation.AutomationProperties.SetName(_languageBox, Strings.LanguageSectionTitle);
        foreach (var language in UiLanguages.All)
            _languageBox.Items.Add(new ComboBoxItem { Content = LanguageLabelText(language.Code, language.Name), Tag = language.Code });
        SelectLanguage(Strings.Current);
        _languageBox.SelectionChanged += OnLanguageSelectionChanged;
        LanguageListContainer.Children.Add(_languageBox);
        _loadingLanguages = false;
    }

    private void SelectLanguage(string? code)
    {
        if (_languageBox is null) return;
        _loadingLanguages = true;
        _languageBox.SelectedItem = _languageBox.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string?)i.Tag == code);
        _loadingLanguages = false;
    }

    /// <summary>"Deutsch · Alemán": the language in its own name (how its speakers look for it) and the same name in the current language for
    /// those who do not recognise it. The active one goes alone: repeating it ("Español · Español") adds nothing.</summary>
    private static string LanguageLabelText(string code, string ownName)
    {
        var translated = Strings.LanguageNameIn(code);
        return string.Equals(translated, ownName, StringComparison.Ordinal) ? ownName : ownName + "  ·  " + translated;
    }

    private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingLanguages || _languageBox?.SelectedItem is not ComboBoxItem { Tag: string code } || _settings.Language == code) return;

        _settings.Language = code;
        _settingsService.Save(_settings);
        // A question with its options (restart now or later) instead of a line that was easy to miss; «later» leaves the row as a reminder.
        if (AppDialog.Show(this, Strings.LanguageRestartNotice + "\n\n" + Strings.RestartNowQuestion, Strings.LanguageSectionTitle,
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) == MessageBoxResult.Yes)
        {
            OnRestartClick(this, new RoutedEventArgs());
            return;
        }
        LanguageRestartRow.Visibility = Visibility.Visible;
        // No se recarga en caliente: los enlaces {x:Static} del XAML se resuelven al construir
        // cada ventana, así que un cambio de idioma solo se ve entero tras reiniciar (ver
        // Aldune.Resources.Strings). Rehacer todas las ventanas abiertas —incluidas notas con
        // texto sin guardar— para simular un cambio en caliente sería más frágil que pedir un
        // reinicio, así que no se intenta.
    }

    // --- Temas ---------------------------------------------------------------------------------

    private bool _loadingThemes;

    private NoteTheme ActiveTheme => NoteThemes.Resolve(_settings.ActiveThemeId, _settings.CustomThemes);

    /// <summary>Rehace la sección entera a partir de los ajustes. Se llama al abrir y cuando cambia
    /// la lista de temas (nuevo, duplicar, editar, eliminar). Los cambios de una opción no pasan por
    /// aquí: reconstruir el radio o el desplegable que se está usando le quitaba el foco de teclado a
    /// quien navega con las flechas.</summary>
    internal void RefreshThemeSection()
    {
        _loadingThemes = true;
        try
        {
            var active = ActiveTheme;
            ThemeCombo.Items.Clear();
            foreach (var theme in NoteThemes.All(_settings.CustomThemes))
            {
                ThemeCombo.Items.Add(new ComboBoxItem
                {
                    Content = Strings.ThemeDisplayName(theme),
                    Tag = theme.Id,
                    Style = (Style)FindResource("SyncProfileItemStyle"),
                    IsSelected = theme.Id == active.Id,
                });
            }

            RefreshActiveThemeDetails();

            FillRadios(ToneListContainer, "ToneGroup", _settings.NewNoteTone,
                (NoteTone.Light, Strings.ToneLight), (NoteTone.Dark, Strings.ToneDark), (NoteTone.Both, Strings.ToneBoth));
            FillRadios(AssignmentListContainer, "AssignmentGroup", _settings.ColorAssignment,
                (NoteColorAssignment.RotateAvoidNeighbors, Strings.AssignAvoidNeighbors),
                (NoteColorAssignment.Rotate, Strings.AssignRotate),
                (NoteColorAssignment.MostDistinct, Strings.AssignMostDistinct),
                (NoteColorAssignment.Fixed, Strings.AssignFixed));
        }
        finally
        {
            _loadingThemes = false;
        }
    }

    /// <summary>Lo que depende del tema activo y de la regla, sin tocar el desplegable ni los
    /// radios: la tira del tema, los botones de editar y eliminar, las pastillas del color fijo y el
    /// botón de aplicar.</summary>
    private void RefreshActiveThemeDetails()
    {
        var active = ActiveTheme;
        NoteSwatchPanel.Fill(ThemePreview, active, selectedColor: null, onClick: null);
        ThemeEditButton.IsEnabled = ThemeDeleteButton.IsEnabled = !active.IsBuiltIn;
        ApplyThemeButton.IsEnabled = _coordinator is { ActiveNoteCount: > 0 };

        bool isFixed = _settings.ColorAssignment == NoteColorAssignment.Fixed;
        FixedColorSwatches.Visibility = isFixed ? Visibility.Visible : Visibility.Collapsed;
        if (isFixed)
        {
            var fixedColor = NoteColorAssigner.Assign(active, _settings.NewNoteTone,
                NoteColorAssignment.Fixed, _settings.FixedNoteColor, []);
            NoteSwatchPanel.Fill(FixedColorSwatches, active, fixedColor, OnFixedColorClick);
        }
    }

    private void FillRadios<T>(Panel host, string group, T current, params (T Value, string Label)[] options)
        where T : struct, Enum
    {
        host.Children.Clear();
        foreach (var (value, label) in options)
        {
            var radio = new RadioButton
            {
                GroupName = group,
                Style = (Style)FindResource("MonitorRadioStyle"),
                Content = label,
                Tag = value,
                IsChecked = EqualityComparer<T>.Default.Equals(value, current),
            };
            radio.Checked += OnThemeRadioChecked;
            host.Children.Add(radio);
        }
    }

    private void OnThemeRadioChecked(object sender, RoutedEventArgs e)
    {
        if (_loadingThemes || sender is not RadioButton { Tag: var tag }) return;
        if (tag is NoteTone tone) _settings.NewNoteTone = tone;
        if (tag is NoteColorAssignment rule) _settings.ColorAssignment = rule;
        SaveThemeSettings(rebuild: false);
        OfferApplyToExistingNotes();
    }

    private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingThemes || ThemeCombo.SelectedItem is not ComboBoxItem { Tag: string id }) return;
        ActivateTheme(id);
    }

    /// <summary>Activa un tema de notas. <paramref name="rebuild"/> cuando el desplegable no es quien lo
    /// ha elegido (p. ej. la pregunta del aspecto): hay que rehacer la sección para que lo muestre.</summary>
    private void ActivateTheme(string id, bool rebuild = false)
    {
        _settings.ActiveThemeId = id;
        SaveThemeSettings(rebuild);
        if (!rebuild) OfferApplyToExistingNotes();
    }

    private void OnFixedColorClick(object sender, RoutedEventArgs e)
    {
        _settings.FixedNoteColor = (string)((FrameworkElement)sender).Tag;
        SaveThemeSettings(rebuild: false);
    }

    private void OnThemeNewClick(object sender, RoutedEventArgs e)
    {
        var created = ThemeEditorWindow.Show(this, new NoteTheme
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = Strings.ThemeNewName,
        }, isNew: true);
        if (created is null) return;

        _settings.CustomThemes.Add(created);
        _settings.ActiveThemeId = created.Id;
        SaveThemeSettings();
    }

    private void OnThemeDuplicateClick(object sender, RoutedEventArgs e)
    {
        var source = ActiveTheme;
        var copy = NoteThemes.Duplicate(source, Strings.ThemeCopyName(Strings.ThemeDisplayName(source)));
        _settings.CustomThemes.Add(copy);
        _settings.ActiveThemeId = copy.Id;
        SaveThemeSettings();
    }

    private void OnThemeEditClick(object sender, RoutedEventArgs e)
    {
        var current = ActiveTheme;
        if (current.IsBuiltIn) return;

        var edited = ThemeEditorWindow.Show(this, current, isNew: false);
        if (edited is null) return;

        int index = _settings.CustomThemes.FindIndex(theme => theme.Id == current.Id);
        if (index >= 0) _settings.CustomThemes[index] = edited;
        SaveThemeSettings();
    }

    private void OnThemeDeleteClick(object sender, RoutedEventArgs e)
    {
        var current = ActiveTheme;
        if (current.IsBuiltIn) return;

        var answer = AppDialog.Show(this, Strings.ThemeDeleteConfirm(current.Name), Strings.AppName,
            MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (answer != MessageBoxResult.OK) return;

        _settings.CustomThemes.RemoveAll(theme => theme.Id == current.Id);
        _settings.ActiveThemeId = null;
        SaveThemeSettings();
    }

    private void OnApplyThemeClick(object sender, RoutedEventArgs e) => OfferApplyToExistingNotes();

    /// <summary>Asks whether the colours just chosen (set, tone or rule) should also repaint the notes that already
    /// exist; the same question as the button, offered right after the change so it is not missed.</summary>
    private void OfferApplyToExistingNotes()
    {
        if (_coordinator is null) return;

        int count = _coordinator.ActiveNoteCount;
        if (count == 0) return;

        var answer = AppDialog.Show(this, Strings.ApplyThemeConfirm(count),
            Strings.ApplyThemeConfirmTitle, MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (answer != MessageBoxResult.OK) return;

        _coordinator.ApplyThemeToActiveNotes();
    }

    /// <summary>Guarda y repinta. <paramref name="rebuild"/> solo cuando cambia la lista de temas; si
    /// no, se actualiza lo que depende de la opción sin quitar el foco al control que se usa.</summary>
    private void SaveThemeSettings(bool rebuild = true)
    {
        _settingsService.Save(_settings);
        if (rebuild) RefreshThemeSection();
        else RefreshActiveThemeDetails();
        _coordinator?.RefreshAll();
    }

    // --- Exportar e importar la configuración ----------------------------------------------------
    //
    // Los manejadores de los botones solo abren los diálogos de archivo; todo lo demás va en métodos
    // internos que reciben la ruta o el plan, para ejercitarlos sin diálogos modales.

    private const string ConfigFileFilter = "Aldune (*.aldune-config.json)|*.aldune-config.json";
    // Al importar también se ofrece cualquier .json: quien renombró el archivo o lo recibió sin la doble extensión.
    private const string ConfigImportFileFilter = ConfigFileFilter + "|JSON (*.json)|*.json";
    // Un archivo de configuración son unos pocos KB; más de 1 MB no es uno y no se lee entero a memoria.
    private const long ConfigFileMaxBytes = 1_048_576;
    private const string ConfigFileExtension = ".aldune-config.json";

    private void OnExportConfigClick(object sender, RoutedEventArgs e)
    {
        if (ConfigExportWindow.Show(this) is not { } sections) return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = ConfigFileFilter,
            FileName = "aldune" + ConfigFileExtension,
            DefaultExt = ConfigFileExtension,
            AddExtension = true,
            OverwritePrompt = true,
        };
        if (dialog.ShowDialog(this) != true) return;
        ExportConfiguration(sections, dialog.FileName);
    }

    /// <summary>Escribe la configuración de las secciones dadas. Devuelve false (tras avisar) si no se pudo escribir.</summary>
    internal bool ExportConfiguration(ConfigSections sections, string path)
    {
        try
        {
            // Sin BOM: es JSON, y algunos lectores lo rechazan con él.
            File.WriteAllText(path, ConfigExport.Build(_settings, sections, AppInfo.Version), new UTF8Encoding(false));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDialog.Show(this, Strings.ConfigExportFailed, Strings.ConfigExportTitle,
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private void OnImportConfigClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = ConfigImportFileFilter,
            DefaultExt = ConfigFileExtension,
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) != true) return;

        var plan = PlanConfigurationImport(dialog.FileName, out var error);
        if (plan is null)
        {
            AppDialog.Show(this, error!, Strings.ConfigImportTitle, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        // Cancelar la vista previa no toca nada: ni copia, ni guardado.
        if (!ConfigImportWindow.Show(this, plan, _settings)) return;

        if (!ApplyConfigurationImport(plan)) return;
        if (!plan.ChangesLanguage)
        {
            AppDialog.Show(this, Strings.ConfigImportDone, Strings.ConfigImportTitle, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (AppDialog.Show(this, Strings.ConfigImportDone + "\n" + Strings.ConfigImportRestartForLanguage + "\n\n" + Strings.RestartNowQuestion,
                Strings.ConfigImportTitle, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) == MessageBoxResult.Yes)
            OnRestartClick(this, new RoutedEventArgs());
    }

    /// <summary>Lee el archivo y calcula qué cambiaría, sin tocar nada. Con un archivo ilegible o que no
    /// es de Aldune devuelve null y en <paramref name="error"/> un texto ya traducido (el detalle de Core
    /// va en español fijo y no se enseña).</summary>
    internal ConfigImportPlan? PlanConfigurationImport(string path, out string? error)
    {
        string text;
        try
        {
            if (new FileInfo(path).Length > ConfigFileMaxBytes)
            {
                error = Strings.ConfigImportInvalidFile;
                return null;
            }
            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = Strings.ConfigImportUnreadable;
            return null;
        }
        catch (OutOfMemoryException)
        {
            // Por si el tamaño cambia entre medir y leer: un archivo así tampoco es una configuración.
            error = Strings.ConfigImportInvalidFile;
            return null;
        }

        var plan = ConfigImport.Plan(text, _settings);
        error = plan.IsValid ? null : Strings.ConfigImportInvalidFile;
        return plan.IsValid ? plan : null;
    }

    /// <summary>
    /// Aplica un plan ya confirmado: copia previa (si falla, no se aplica nada), cambios, guardado y
    /// aplicación en vivo. Devuelve false, tras avisar, si no se pudo hacer la copia o guardar.
    /// </summary>
    internal bool ApplyConfigurationImport(ConfigImportPlan plan)
    {
        try
        {
            ConfigBackup.Create(_settingsService.SettingsPath, DateTimeOffset.Now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDialog.Show(this, Strings.ConfigImportBackupFailed, Strings.ConfigImportTitle,
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }

        var dockViewBefore = (_settings.DockView, _settings.DockTagFilter);
        plan.ApplyTo(_settings);

        bool saved = true;
        try
        {
            _settingsService.Save(_settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            saved = false;
        }

        // Lo que ya está en memoria se aplica igual: dejar la app a medias entre lo viejo y lo nuevo
        // sería peor que avisar de que no se pudo guardar. Por eso aplicar no vuelve a guardar: un fallo
        // de disco a mitad cortaría los pasos que quedan.
        ApplyImportedSettingsLive(plan, dockViewChanged: dockViewBefore != (_settings.DockView, _settings.DockTagFilter));

        if (saved) return true;
        AppDialog.Show(this, Strings.ConfigImportSaveFailed, Strings.ConfigImportTitle,
            MessageBoxButton.OK, MessageBoxImage.Warning);
        return false;
    }

    /// <summary>
    /// Lleva lo importado a la app en marcha reutilizando los caminos de cuando cada ajuste se cambia a
    /// mano. El idioma no: se aplica al reiniciar, como al elegirlo en Ajustes.
    /// </summary>
    private void ApplyImportedSettingsLive(ConfigImportPlan plan, bool dockViewChanged)
    {
        var changed = plan.Changes.Select(change => change.FieldId).ToHashSet();
        bool Changed(params string[] ids) => ids.Any(changed.Contains);

        // Estado estático que leen los convertidores de XAML (no se enteran solos de un cambio).
        NoteSnippetConverter.Enabled = _settings.ShowNotePreview;
        NotePreview.Markdown = _settings.LiveMarkdown;
        NoteColorDisplay.Uniform = _settings.UniformNoteColor;
        ThemeManager.PlainNoteWindow = _settings.PlainNoteWindow;

        // Atajos globales: volver a registrar lo que haya ahora, como al editarlos en Ajustes.
        if (Changed("hotkeyEnabled", "hotkeyModifiers", "hotkeyKey"))
        {
            if (_settings.GlobalHotkeyEnabled) _hotkey.Enable(_settings.Hotkey);
            else _hotkey.Disable();
        }
        if (Changed("recentHotkeyEnabled", "recentHotkeyModifiers", "recentHotkeyKey"))
        {
            if (_settings.RecentNoteHotkeyEnabled) _recentHotkey?.Enable(_settings.RecentNoteHotkey);
            else _recentHotkey?.Disable();
        }
        if (Changed("managerHotkeyEnabled", "managerHotkeyModifiers", "managerHotkeyKey"))
        {
            if (_settings.ManagerHotkeyEnabled) _managerHotkey?.Enable(_settings.ManagerHotkey);
            else _managerHotkey?.Disable();
        }
        if (Changed("quickFindHotkeyEnabled", "quickFindHotkeyModifiers", "quickFindHotkeyKey"))
        {
            if (_settings.QuickFindHotkeyEnabled) _quickFindHotkey?.Enable(_settings.QuickFindHotkey);
            else _quickFindHotkey?.Disable();
        }

        // Otra vista del dock es otra mesa de trabajo: SetDockView cierra las notas que ya no pertenecen
        // a ella, igual que al cambiarla desde el dock. Va antes de rehacer los docks.
        if (dockViewChanged) _coordinator?.SetDockView(_settings.DockView, _settings.DockTagFilter, save: false);

        if (Changed("textScale")) ThemeManager.ApplyTextScale(Application.Current, _settings.TextScalePercent);
        if (Changed("liveMarkdown")) ApplyLiveMarkdownToOpenNotes();
        if (Changed("spellCheck")) ApplySpellCheckToOpenNotes();
        if (Changed("largeCheckboxes"))
        {
            ThemeManager.LargeCheckboxes = _settings.LargeCheckboxes;
            ThemeManager.ApplySkin(Application.Current, ThemeManager.Skin);
        }

        if (Changed("appearance", "aspectColors", "squareCorners", "syncSignal"))
        {
            ApplyAppearance();   // aplica tema, piel y esquinas, rehace docks y repinta las notas
        }
        else
        {
            if (Changed("dockEdge")) _coordinator?.RebuildDocks();
            _coordinator?.RefreshNoteAppearance();   // temas, colores, vista previa y «mantener abierto»
        }

        RefreshControlsFromSettings(languageChanged: changed.Contains("language"));
    }

    /// <summary>Pone al día los controles de Ajustes con lo que hay ahora en los ajustes, al abrir la ventana
    /// y tras importar. Las casillas usan Click y los radios se rehacen con su estado ya puesto, así que
    /// nada de esto guarda de nuevo. La lista de pantallas y la de idiomas van aparte: no se importan.</summary>
    private void RefreshControlsFromSettings(bool languageChanged)
    {
        HotkeyCheck.IsChecked = _settings.GlobalHotkeyEnabled;
        RecentHotkeyCheck.IsChecked = _settings.RecentNoteHotkeyEnabled;
        ManagerHotkeyCheck.IsChecked = _settings.ManagerHotkeyEnabled;
        QuickFindHotkeyCheck.IsChecked = _settings.QuickFindHotkeyEnabled;
        HideOnFullscreenCheck.IsChecked = _settings.HideOnFullscreen;
        KeepDockOpenCheck.IsChecked = _settings.KeepDockOpen;
        ShowNotePreviewCheck.IsChecked = _settings.ShowNotePreview;
        DockCardShadowCheck.IsChecked = _settings.DockCardShadow;
        DockViewButtonCheck.IsChecked = _settings.DockViewButton;
        ReminderIncludesTasksCheck.IsChecked = _settings.ReminderIncludesTasks;
        SoundsEnabledCheck.IsChecked = _settings.SoundsEnabled;
        BuildSoundRows();
        RefreshAutoExport();
        RememberPositionsCheck.IsChecked = _settings.RememberNotePositions;
        RememberSizesCheck.IsChecked = _settings.NoteSizesRemembered;
        PopulateTrackpadGestures();
        WheelChangesViewCheck.IsChecked = _settings.WheelChangesDockView;
        WheelStopActiveCheck.IsChecked = _settings.WheelStopActive;
        WheelStopArchivedCheck.IsChecked = _settings.WheelStopArchived;
        WheelStopTrashCheck.IsChecked = _settings.WheelStopTrash;
        WheelStopAllCheck.IsChecked = _settings.WheelStopAll;
        WheelStopTagsCheck.IsChecked = _settings.WheelStopTags;
        PopulateWheelTags();
        UpdateWheelStopSwitchesEnabled();
        UpdateUniformColorUi();
        UpdateColorsLookNotice();
        SyncSignalCheck.IsChecked = _settings.SyncSignalVisible;
        SquareCornersCheck.IsChecked = _settings.CornersSquare;
        UpdateNoteColorStripeUi();
        MoveCompletedTasksCheck.IsChecked = _settings.MoveCompletedTasksToEnd;
        LargeCheckboxesCheck.IsChecked = _settings.LargeCheckboxes;
        PopulateNoteFont();
        LiveMarkdownCheck.IsChecked = _settings.LiveMarkdown;
        SpellCheckCheck.IsChecked = _settings.SpellCheck;
        CheckForUpdatesAutomaticallyCheck.IsChecked = _settings.CheckForUpdatesAutomatically;
        AutoHideTasksCheck.IsChecked = _settings.AutoHideCompletedTasks;
        AutoHideTasksDelayValueBox.Text = _settings.AutoHideCompletedTasksDelayValue.ToString();
        TrashRetentionValueBox.Text = _settings.TrashRetentionDays.ToString();
        UpdateHotkeyUi(); // tambien deja lista la seccion de Ayuda rapida, ver UpdateQuickHelp
        UpdateRecentHotkeyUi();
        UpdateManagerHotkeyUi();
        UpdateQuickFindHotkeyUi();
        PopulateTextScale();
        PopulateEdges();
        PopulateAppearance();
        RefreshThemeSection();
        PopulateDelayUnits();
        UpdateAutoHideTasksUi();
        UpdateInterfaceModeUi();

        // El radio de idioma se marca contra lo elegido (aún no cambia el idioma en marcha); con un idioma
        // sin elegir, contra el efectivo, como PopulateLanguages.
        if (languageChanged)
        {
            SelectLanguage(_settings.Language ?? Strings.Current);
        }
    }
}
