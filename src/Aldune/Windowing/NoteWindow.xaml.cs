using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Aldune.Core;
using Aldune.Interop;
using Aldune.Resources;
using Microsoft.Win32;

namespace Aldune.Windowing;

public partial class NoteWindow : Window
{
    private static readonly TimeSpan AutosaveDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan TaskPruneInterval = TimeSpan.FromMinutes(1);

    /// <summary>Tras la última tecla en el cuerpo, cuánto esperar antes de borrar solas las tareas
    /// vencidas: quitar una línea mientras se escribe mueve el texto bajo el cursor.</summary>
    private static readonly TimeSpan TypingGrace = TimeSpan.FromSeconds(30);
    private DateTime _lastBodyKeyAt = DateTime.MinValue;

    /// <summary>El tamaño inicial real de esta ventana, capturado desde el XAML. Es el tamaño al que
    /// vuelve "Restaurar tamaño" y el mínimo al que puede encogerse el ajuste automático.</summary>
    private readonly double _initialWidth;
    private readonly double _initialHeight;

    /// <summary>Tope absoluto de alto para el ajuste automático — no tiene sentido que una nota crezca
    /// hasta ocupar la pantalla entera. El monitor real de la nota (no <c>SystemParameters.WorkArea</c>,
    /// que siempre da el principal) actúa como límite aparte para pantallas pequeñas, por si este valor
    /// fuera mayor que el propio monitor.</summary>
    private const double MaxAutoFitHeight = 700;

    private readonly Note _note;
    private readonly NotesRepository _repository;
    private readonly AppCoordinator _coordinator;
    private readonly AppSettings? _settings;
    private readonly MarkdownLiveLayer _markdownLayer;
    private readonly TrimmedTitle _trimmedTitle;
    private Brush _titleInk = Brushes.Black;
    private string? _protectionPassword;
    private VersionHistoryWindow? _versionHistoryWindow;
    // What this window last read from or wrote to the database. Flush compares the stored state against these before overwriting, so a text
    // or protected content that another device synced in the meantime is not replaced silently (see SaveEditedText / TryUpdateProtectedText).
    private string _baseText = string.Empty;
    private ProtectedNoteContent? _baseProtected;
    private readonly DispatcherTimer _autosaveTimer;
    private readonly DispatcherTimer _taskPruneTimer;
    private readonly DispatcherTimer _placementSaveTimer;
    private static readonly TimeSpan PlacementSaveDelay = TimeSpan.FromSeconds(1);

    /// <summary>A change the user (or the content fit) made to the window's place or size: store it a second after the last one.</summary>
    private void SchedulePlacementSave()
    {
        _placementSaveTimer.Stop();
        _placementSaveTimer.Start();
    }
    private bool _hasPendingEdit;
    // Posición anterior del cursor del cuerpo y guarda de reentrada del ajuste de cursor (ver el SelectionChanged del constructor).
    private int _lastBodyCaret;
    private bool _adjustingCaret;

    /// <summary>
    /// The pointer is over the title strip of this window (and no other window covers that spot). Minimize and maximize show only then (see
    /// WindowActionButtonStyle). It is polled from the cursor position because the empty part of the strip is a caption zone: WPF raises no
    /// mouse events there, so MouseEnter/IsMouseOver would hide the buttons just as the pointer reaches them.
    /// </summary>
    public static readonly DependencyProperty HeaderHotProperty =
        DependencyProperty.Register(nameof(HeaderHot), typeof(bool), typeof(NoteWindow), new PropertyMetadata(false));

    public bool HeaderHot
    {
        get => (bool)GetValue(HeaderHotProperty);
        set => SetValue(HeaderHotProperty, value);
    }

    private void WatchHeaderHover()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(80) };
        timer.Tick += (_, _) => HeaderHot = IsCursorOverHeader();
        Loaded += (_, _) => timer.Start();
        Closed += (_, _) => timer.Stop();
    }

    private bool IsCursorOverHeader()
    {
        if (!IsVisible || WindowState == WindowState.Minimized) return false;
        var cursor = NativeMethods.GetCursorScreenPosition();
        if (!NativeMethods.IsWindowAt((int)cursor.X, (int)cursor.Y, new WindowInteropHelper(this).Handle)) return false;
        var local = Header.PointFromScreen(cursor);
        return local.X >= 0 && local.Y >= 0 && local.X <= Header.ActualWidth && local.Y <= Header.ActualHeight;
    }

    /// <summary>El objeto de nota asociado a esta ventana.</summary>
    public Note Note => _note;

    /// <summary>Si esta nota se ha redimensionado a mano (arrastrando el borde) durante esta apertura
    /// concreta — a partir de ahí, <see cref="FitHeightToContent"/> deja de tocar el alto hasta que se
    /// pulse "Restaurar tamaño". No se guarda en ningún sitio: cada apertura empieza en modo ajuste
    /// automático de nuevo, sea cual sea el alto con el que se guardó la última vez (ver
    /// <see cref="SavePlacementOnce"/> — ese alto puede venir tanto de un ajuste automático anterior
    /// como de un arrastre real, y no hay forma barata de distinguirlos entre sesiones sin tocar el
    /// esquema; distinguirlo solo dentro de esta sesión es lo que de verdad importa en la práctica).</summary>
    private bool _hasManualSize;

    /// <summary>Si el tamaño actual viene de la sesión anterior (<see cref="ApplySize"/> / <see cref="ApplyPlacement"/>).</summary>
    private bool _sizeRestored;

    /// <summary>Evita que el propio cambio de tamaño de <see cref="FitHeightToContent"/> o
    /// <see cref="OnRestoreSizeClick"/> se malinterprete como un arrastre manual en el
    /// <c>SizeChanged</c> de más abajo.</summary>
    private bool _isAutoResizing;
    private bool _isConstrainingToMonitor;
    private string? _placementMonitorKey;
    private AutoScrollManager? _autoScroll;
    private readonly PopupToggle _menuToggle;

    /// <summary>
    /// Estado anterior de la ventana, para distinguir "acaba de minimizarse" de "acaba de volver de
    /// minimizada" en <see cref="OnWindowStateChanged"/>. Ambos casos cambian si el dock enseña la
    /// pestaña de esta nota (ver <c>EdgeDockWindow.RefreshOpenState</c>).
    /// </summary>
    private WindowState _windowStateBefore = WindowState.Normal;

    /// <summary>Si el movimiento en curso lo está haciendo el coordinador para recolocar la nota en
    /// una plantilla (cuadrícula, columnas, cascada, "restaurar posiciones originales") y no el
    /// usuario. Mientras dura, <c>OnLocationChanged</c> ni reacota la ventana contra el monitor ni
    /// guarda la posición: al cruzar de pantalla guardaba la posición de mitad de camino como si
    /// fuera la elegida, y "restaurar posiciones originales" la tomaba por buena.</summary>
    private bool _isLayoutMove;

    /// <summary>Turns live Markdown drawing on or off for this note (the Settings switch).</summary>
    internal void SetLiveMarkdown(bool on) => _markdownLayer.Enabled = on;

    private System.Windows.Markup.XmlLanguage? _bodyLanguage;

    /// <summary>
    /// Red underline for misspelled words in the body (Windows' dictionaries; it never changes the text). The spell checker follows the element's
    /// language, which is the app's, not the system's. The language is only set while the option is on, so the body's text shaping stays as it was otherwise.
    /// </summary>
    internal void SetSpellCheck(bool on)
    {
        _bodyLanguage ??= TextBody.Language;
        TextBody.Language = on ? System.Windows.Markup.XmlLanguage.GetLanguage(LanguageTag) : _bodyLanguage;
        SpellCheck.SetIsEnabled(TextBody, on);
    }

    public NoteWindow(Note note, NotesRepository repository, AppCoordinator coordinator,
        AppSettings? settings = null, string? protectionPassword = null)
    {
        InitializeComponent();
        // The title ends in an ellipsis when it does not fit (see TrimmedTitle): it lives in the title box's own cell, above it.
        // 2 px: the text box starts its text that far in from its edge.
        _trimmedTitle = new TrimmedTitle(TitleBox) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0), Visibility = Visibility.Collapsed };
        ((Grid)TitleBox.Parent).Children.Add(_trimmedTitle);
        TitleBox.TextChanged += (_, _) => UpdateTrimmedTitle();
        TitleBox.SizeChanged += (_, _) => UpdateTrimmedTitle();
        TitleBox.GotKeyboardFocus += (_, _) => UpdateTrimmedTitle();
        TitleBox.LostKeyboardFocus += (_, _) => UpdateTrimmedTitle();
        TitleBox.Loaded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(UpdateTrimmedTitle));
        // Between the text box and the find highlight, so a match is still drawn over the text.
        _markdownLayer = new MarkdownLiveLayer(TextBody) { Enabled = settings?.LiveMarkdown ?? true };
        if (settings?.SpellCheck == true) SetSpellCheck(true);
        BodyHost.Children.Insert(BodyHost.Children.IndexOf(FindLayer), _markdownLayer);
        MaximizeHook.Install(this);
        NativeMethods.CloakUntilFirstFrame(this);
        _initialWidth = Width;
        _initialHeight = Height;
        _autoScroll = new AutoScrollManager(BodyHost, null, TextBody);
        BodyHost.SizeChanged += (_, _) => RefreshPaper();
        Header.SizeChanged += (_, _) => FitPerforation();
        SizeChanged += (_, _) => FitFindBar();
        TextBody.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnBodyScrollChanged));
        _menuToggle = new PopupToggle(ActionsPopup);
        // Sin disparador el toggle no puede saber que el cierre lo provocó el propio "⋯" y el clic
        // siempre reabría el menú: PopupToggle solo consume el open si el puntero está sobre él.
        _menuToggle.SetTrigger(MenuButton);
        Closed += (_, _) => _autoScroll.Stop();
        _note = note;
        _repository = repository;
        _coordinator = coordinator;
        _settings = settings;
        _protectionPassword = protectionPassword;
        _baseText = note.Text;
        _baseProtected = note.ProtectedContent;
        WatchHeaderHover();
        coordinator.SyncProgressChanged += UpdateSyncingText;
        Closed += (_, _) => coordinator.SyncProgressChanged -= UpdateSyncingText;
        UpdateSyncingText();
        SizeChanged += (_, _) => FitSyncingText();

        ApplyColor(note.Color);
        if (LinkedNoteDisplay.IsUnavailable(note.Id)) SetFileUnavailable(LinkedNoteDisplay.PathOf(note.Id));

        // Una nota que no está activa se abre desde "Gestionar notas": lo único que se le puede
        // hacer es devolverla, así que archivar y papelera no tienen sentido ahí.
        if (note.State != NoteState.Active)
        {
            ArchiveButton.Visibility = Visibility.Collapsed;
            TrashButton.Visibility = Visibility.Collapsed;
            RestoreButton.Visibility = Visibility.Visible;
        }

        Topmost = !_repository.IsUnpinned(note.Id);
        UpdatePinButton();
        UpdatePinToTopButton();
        UpdateDoneTasksPolicyButton();
        UpdateReminderButton();
        ProtectionButton.Content = note.IsProtected ? Strings.RemoveProtection : Strings.ProtectNote;
        VisibleNameButton.Visibility = note.IsProtected ? Visibility.Visible : Visibility.Collapsed;
        // Una nota vinculada es el archivo en claro: no se protege (spec, decisión 7).
        ProtectionButton.IsEnabled = !IsLinked;
        ProtectionButton.ToolTip = IsLinked ? Strings.LinkedProtectDisabled : null;

        // La nota es un solo texto; la cabecera edita su primera línea y el cuerpo el resto.
        var (title, body) = NoteText.Split(note.Text);
        TitleBox.Text = title;
        TextBody.Text = body;
        Title = LinkedNoteDisplay.Title(note); // el de la ventana: barra de tareas, Alt+Tab

        _autosaveTimer = new DispatcherTimer { Interval = AutosaveDelay };
        _autosaveTimer.Tick += (_, _) =>
        {
            _autosaveTimer.Stop();
            Flush();
        };

        _findDebounce = new DispatcherTimer { Interval = FindDelay };
        _findDebounce.Tick += (_, _) => RunFind();

        // Las tareas pueden vencer aunque la nota permanezca abierta y no se edite. El autoguardado
        // solo se dispara tras cambios, así que hace falta una comprobación independiente para que
        // el plazo de Ajustes no dependa de cerrar y volver a abrir la nota.
        _taskPruneTimer = new DispatcherTimer { Interval = TaskPruneInterval };
        _taskPruneTimer.Tick += (_, _) => PruneExpiredTasks();
        _taskPruneTimer.Start();

        Loaded += (_, _) =>
        {
            // Una nota vacía empieza por el título, que es lo primero que se escribe; una que ya
            // tiene algo, por una línea nueva en blanco debajo del cuerpo, no encima del último
            // carácter — así reabrir una nota para añadir algo no continúa sin querer la última
            // palabra que se había dejado escrita.
            if (string.IsNullOrEmpty(note.Text))
            {
                TitleBox.Focus();
                return;
            }

            // Si la última línea ya es una tarea vacía ("☐ " sin nada detrás), ya es en sí misma
            // una línea en blanco esperando texto — igual que pedía el usuario: si se dejó una
            // casilla puesta y sin rellenar, el cursor tiene que ir justo detrás de ella, no una
            // línea más abajo, que sería un hueco de más antes de poder escribir la tarea.
            // Reabierta en la misma sesión: el cursor vuelve donde se dejó, no al final (con secciones, lo que
            // se estaba editando suele estar en medio). La primera vez, o tras reiniciar, sigue lo de abajo.
            if (_coordinator.RecallCaret(note.Id) is { } remembered)
            {
                TextBody.Focus();
                TextBody.CaretIndex = Math.Clamp(remembered, 0, TextBody.Text.Length);
                TextBody.ScrollToLine(TextBody.GetLineIndexFromCharacterIndex(TextBody.CaretIndex));
                return;
            }

            // A note longer than its window opens where reading starts, not on its last line.
            TextBody.UpdateLayout();
            if (TextBody.ExtentHeight > TextBody.ViewportHeight + 1)
            {
                TextBody.Focus();
                TextBody.CaretIndex = 0;
                TextBody.ScrollToHome();
                return;
            }

            var lastLine = TaskLines.LineContaining(TextBody.Text, TextBody.Text.Length);

            // La línea en blanco es solo de trabajo, para que el cursor tenga dónde ir: si se
            // cierra la nota sin escribir nada más, no debe guardarse de más. Por eso se deshace
            // el "hay cambios sin guardar" que el propio TextChanged dispara al añadirla — Flush
            // no tiene nada real que guardar todavía.
            if (TextBody.Text.Length > 0 && !TextBody.Text.EndsWith('\n') && !TaskLines.IsEmptyTaskLine(lastLine))
            {
                TextBody.Text += "\r\n";
                _hasPendingEdit = false;
                _autosaveTimer.Stop();
            }

            TextBody.Focus();
            TextBody.CaretIndex = TextBody.Text.Length;
            TextBody.ScrollToEnd();
        };

        // Al abrir es el único momento garantizado en el que se revisa esta nota concreta aparte
        // del arranque de la app (que solo barre todas las notas una vez, ver App.xaml.cs) — si el
        // plazo venció mientras la nota estaba cerrada, aquí es donde se nota.
        Loaded += (_, _) => PruneExpiredTasks();
        Loaded += (_, _) => UpdateAllDoneBar();
        Loaded += (_, _) => UpdateSyncSignal();
        SyncSignalText.MouseLeftButtonUp += OnSyncSignalClick;

        // Una nota que ya traía más o menos texto del que le corresponde a su alto guardado (escrito
        // antes de que existiera el ajuste automático, o el alto de la última sesión ya no encaja)
        // se ajusta también al abrirla, no solo al seguir escribiendo -- así "el alto refleja lo que
        // hay escrito" es cierto siempre, no solo a partir de ahora.
        Loaded += (_, _) =>
        {
        ConstrainToCurrentMonitor(fitContent: true);
            _placementMonitorKey = GetCurrentMonitorKey();

            // Enganchado aquí y no antes en el constructor: AppCoordinator.TryRestorePlacement fija
            // Width/Height (para restaurar la posición guardada) antes de Show(), y eso dispararía
            // SizeChanged con _isAutoResizing todavía en false -- marcaría la nota como "tamaño
            // manual" nada más abrirla, antes incluso de que se viera. Un arrastre real del borde
            // (el único SizeChanged que puede llegar a partir de aquí sin pasar por _isAutoResizing)
            // fija el tamaño para el resto de esta apertura hasta "Restaurar tamaño".
            SizeChanged += (_, _) =>
            {
                // Solo cuenta como tamaño manual si hay un arrastre del borde (botón izquierdo pulsado). Un
                // SizeChanged sin ratón —el cambio de escala al abrir la nota en un monitor con otro DPI, el
                // sistema recolocando la ventana— no es una decisión del usuario; si se tomaba por una, la
                // nota se quedaba sin ajuste de alto y el texto sobraba por abajo hasta cerrarla.
                bool dragging = NativeMethods.IsLeftButtonDown();
                if (!_isAutoResizing && !_isConstrainingToMonitor && dragging)
                    _hasManualSize = true;
                // Only changes with a known author: a drag, or the content fit. A resize the system does while the displays change is not
                // stored, or it would replace the size the note had before.
                if (IsLoaded && !_isConstrainingToMonitor && (_isAutoResizing || dragging)) SchedulePlacementSave();
            };
        };

        LocationChanged += (_, _) => OnLocationChanged();
        // Dos ventanas Topmost se ordenan por la última activada: una nota que se activa sobre el dock en reposo lo tapaba.
        Activated += (_, _) => _coordinator.RaiseDocksAboveNotes();

        // Red de seguridad: si el texto deja de caber por cualquier otra causa (la línea del prompt cambia de alto,
        // otra fuente, otro ancho, un texto que llega tarde), el alto se reajusta aunque no haya habido
        // TextChanged. Va diferido para no medir dentro del propio layout que lo avisa, y converge: con el
        // alto ya ajustado no vuelve a cambiar nada.
        TextBody.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) =>
        {
            if ((e.ExtentHeightChange == 0 && e.ViewportHeightChange == 0) || _hasManualSize || !IsLoaded) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (!_hasManualSize && IsLoaded) FitHeightToContent();
            }));
        }));

        // El espacio justo detrás de una casilla es parte de ella (ver TaskLines.ClampCaret): el cursor no se queda entre el glifo y ese espacio.
        // Hacia la izquierda con el teclado salta delante de la casilla (si no, la flecha se quedaría atascada); con el ratón o hacia
        // la derecha, pasa al otro lado del espacio.
        TextBody.SelectionChanged += (_, _) =>
        {
            if (_adjustingCaret) return;
            int caret = TextBody.CaretIndex;
            if (TextBody.SelectionLength == 0)
            {
                bool movingLeft = caret < _lastBodyCaret && (Keyboard.IsKeyDown(Key.Left) || Keyboard.IsKeyDown(Key.Home));
                int clamped = TaskLines.ClampCaret(TextBody.Text, caret, movingLeft);
                if (clamped != caret)
                {
                    _adjustingCaret = true;
                    try { TextBody.CaretIndex = clamped; }
                    finally { _adjustingCaret = false; }
                    caret = clamped;
                }
            }
            _lastBodyCaret = caret;
            UpdateOpenLinkButton();
        };

        TextBody.TextChanged += (_, _) =>
        {
            if (_dragFromLine < 0) HideGrip();
            // Y siempre queda ese espacio: una tarea con un signo pegado (llegada por pegado o por sync) lo recibe. Diferido para no
            // tocar el texto dentro del propio aviso de cambio.
            if (TaskLines.EnsureGlyphSpace(TextBody.Text, TextBody.CaretIndex).Text != TextBody.Text)
                Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
                {
                    var (spaced, caret) = TaskLines.EnsureGlyphSpace(TextBody.Text, TextBody.CaretIndex);
                    if (spaced != TextBody.Text) ReplaceBody(spaced, caret);
                }));
            OnEdited();
            // El texto puede cambiar sin que el ratón se mueva -- por ejemplo, una tarea que se
            // autoborra sola (ver PruneExpiredTasks) mientras el cursor sigue quieto encima de la
            // casilla que acaba de desaparecer. Sin esto, el resaltado se quedaba "flotando" en su
            // última posición conocida hasta el siguiente movimiento real del ratón, en vez de
            // recolocarse o desaparecer al momento. UpdateLayout fuerza el nuevo layout antes de
            // preguntar por rectángulos de caracteres, que si no reflejarían el texto anterior.
            TextBody.UpdateLayout();
            RefreshCheckboxHoverAfterTextChange();
            UpdateAllDoneBar();
            FitHeightToContent();
            ClampToWorkArea();
        };
        // El prompt de la piel bash lleva el título de la nota (cat <título>). El primer refresco va aquí
        // y no en ApplyColor: cuando esa corre en el constructor el título aún no está puesto.
        TitleBox.TextChanged += (_, _) =>
        {
            OnEdited();
            UpdatePromptLine(CurrentFace());
        };
        UpdatePromptLine(CurrentFace());

        Closing += SavePlacementOnce;
        // Keeps the stored placement as current as the window: it used to be written only on close or when the note crossed to another
        // monitor, and the restore after a display change (monitor off/on, remote session) put every open note back at that old row.
        _placementSaveTimer = new DispatcherTimer { Interval = PlacementSaveDelay };
        _placementSaveTimer.Tick += (_, _) =>
        {
            _placementSaveTimer.Stop();
            if (IsLoaded && WindowState == WindowState.Normal) SavePlacementForCurrentMonitor();
        };
        Closed += (_, _) => _placementSaveTimer.Stop();
        // Una copia al cerrar (además de las de cada 5 minutos de edición): así el historial siempre termina en lo último que se vio.
        Closing += (_, _) =>
        {
            _versionHistoryWindow?.Close();
            Flush();
            if (!_note.IsProtected) _repository.RecordVersion(_note.Id, force: true);
        };

        Closed += (_, _) => _taskPruneTimer.Stop();

        // Antes del handler de abajo: si este cancela, el guardado del otro corre igual en la
        // segunda pasada, y Flush es idempotente.
        Closing += OnClosingWithAnimation;
        Closed += (_, _) => _coordinator.RememberCaret(note.Id, TextBody.CaretIndex);

        Closing += (_, e) =>
        {
            Flush();
            if (!e.Cancel && _note.IsProtected)
            {
                // The closing animation cancels the first attempt. Derive the password key only on the final close.
                if (_protectionPassword is { } password && _baseProtected is { } expected)
                    _repository.RecordProtectedVersion(_note.Id, password, force: true, expected: expected);
                _note.Text = string.Empty;
                _note.IsUnlocked = false;
                _protectionPassword = null;
            }
            _coordinator.RefreshAll();
        };

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            // Con la búsqueda abierta, el primer Esc solo la cierra; otro Esc cierra la nota.
            if (FindBar.Visibility == Visibility.Visible) CloseFindBar();
            else CloseWithSound();
            e.Handled = true;
        };

        TextBody.PreviewKeyDown += OnBodyKeyDown;
        // Un sonido por pulsación imprimible, como mucho cada 70 ms (ver TypingThrottle); borrar y las teclas de control no suenan.
        TextBody.PreviewTextInput += (_, e) =>
        {
            if (e.Text.Length > 0 && TypingThrottle.IsPrintable(e.Text[0]) && _typingThrottle.TryAcquire(Environment.TickCount64))
                _coordinator.PlaySound(SoundEvent.Typing);
        };
        // Una pasada de goma por pulsación de Retroceso o Supr que borre algo (hay selección, o texto antes/después del cursor),
        // con el mismo freno que escribir. Sin nada que borrar no suena: sería un sonido sin efecto.
        TextBody.PreviewKeyDown += (_, e) =>
        {
            bool deletes = e.Key == Key.Back ? TextBody.SelectionLength > 0 || TextBody.CaretIndex > 0
                : e.Key == Key.Delete && (TextBody.SelectionLength > 0 || TextBody.CaretIndex < TextBody.Text.Length);
            if (deletes && _deletingThrottle.TryAcquire(Environment.TickCount64))
                _coordinator.PlaySound(SoundEvent.TextDeleted);
        };
        // Zoom del texto de esta nota: Ctrl + rueda (antes que el manejador de la rueda de abajo, que se come el gesto).
        TextBody.PreviewMouseWheel += OnBodyZoomWheel;
        // Con la barra oculta el texto cabe entero por construcción (FitHeightToContent), así que la rueda no
        // tiene nada que desplazar; sin esto movía las letras la fracción de píxel que sobraba.
        TextBody.PreviewMouseWheel += (_, e) =>
        {
            if (TextBody.VerticalScrollBarVisibility == ScrollBarVisibility.Hidden) e.Handled = true;
        };
        DataObject.AddPastingHandler(TextBody, OnBodyPasting);
        TextBody.PreviewMouseLeftButtonDown += OnBodyMouseDown;
        TextBody.MouseMove += OnBodyMouseMove;
        // The drag is followed in the tunnelling event: the TextBox captures the mouse and marks MouseMove as handled while it tracks a selection,
        // so the bubbling handler below never saw the pointer move during a drag.
        TextBody.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => { if (_dragFromLine < 0) HideGrip(); }));
        TextBody.PreviewMouseMove += (_, e) =>
        {
            if (_dragFromLine < 0) return;
            UpdateTaskDrag(e.GetPosition(TextBody));
            e.Handled = true;
        };
        TextBody.PreviewMouseLeftButtonUp += (_, e) => { if (_dragFromLine >= 0) { EndTaskDrag(drop: true); e.Handled = true; } };
        TextBody.LostMouseCapture += (_, _) => EndTaskDrag(drop: false);
        TextBody.MouseLeave += OnBodyMouseLeave;
        TitleBox.PreviewKeyDown += OnTitleKeyDown;
        TitleBox.PreviewMouseLeftButtonDown += OnTitleMouseDown;
        // A TextBox cannot show an ellipsis, so a title wider than the note ended up scrolled to its tail when typing stopped; going back to the
        // start at least shows how it begins.
        TitleBox.LostKeyboardFocus += (_, _) => TitleBox.ScrollToHome();
        Loaded += (_, _) => TitleBox.ScrollToHome();

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.ApplyRoundedCorners(hwnd);
            if (Background is System.Windows.Media.SolidColorBrush solid) NativeMethods.SetFrameColor(this, solid.Color);
        };
    }

    /// <summary>
    /// Guarda dónde y de qué tamaño está la nota justo antes de cerrarla, para que la próxima vez
    /// reaparezca ahí en esa misma pantalla (ver <see cref="AppCoordinator.OpenOrActivateNote"/>).
    /// Se guarda contra el monitor donde está el <b>centro</b> de la nota ahora mismo
    /// (<see cref="MonitorLookup.DeviceNameAt"/>), no el monitor desde el que se abrió — el usuario
    /// puede haberla arrastrado a otra pantalla mientras estaba abierta. Ya no hace falta protegerse
    /// de que <c>Closing</c> se dispare dos veces: desde que abrir y cerrar dejaron de animar
    /// <c>Left</c>/<c>Top</c> (ver <see cref="PlayOpenAnimation"/> y <see cref="OnClosingWithAnimation"/>),
    /// esos valores no cambian entre la primera y la segunda pasada — guardar dos veces sería
    /// idéntico.
    /// </summary>
    private void SavePlacementOnce(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        SavePlacementForCurrentMonitor();
    }

    private void OnLocationChanged()
    {
        if (!IsLoaded || _isConstrainingToMonitor || _isLayoutMove || WindowState != WindowState.Normal) return;

        if (NativeMethods.IsLeftButtonDown())
        {
            // Con el botón izquierdo pulsado, cualquier LocationChanged es un arrastre real del
            // usuario — tanto si viene del asa (DragMove en OnGripMouseDown) como si viene de la
            // zona de "caption" implícita del resto de la cabecera, que WindowChrome arrastra sola
            // sin pasar por ningún evento propio. Este es el único sitio que ve ambos casos a la vez.
            // La disposición global (cascada, cuadrícula...) deja de describir dónde está esta nota;
            // si no se avisa, "Desplegar todas" la recolocaría según esa disposición y perdería el
            // movimiento manual. SetDefaultNoteLayout no vuelve a tocar disco una vez ya está en
            // Normal, así que llamarlo en cada frame del arrastre no cuesta writes de más.
            _coordinator.NoteMovedManually();
            ClampDuringMonitorDrag();
            SchedulePlacementSave();
            return;
        }

        ConstrainToCurrentMonitor(fitContent: !_hasManualSize);
        var monitorKey = GetCurrentMonitorKey();
        if (monitorKey is null || monitorKey == _placementMonitorKey) return;

        // La pertenencia cambia cuando el centro cruza al otro monitor. Guardarlo en ese momento
        // hace que la nota ya pertenezca a la segunda pantalla aunque siga abierta o Aldune se
        // cierre de forma inesperada antes del siguiente cierre normal.
        _placementMonitorKey = monitorKey;
        SavePlacementForCurrentMonitor();
    }

    private void ClampDuringMonitorDrag()
    {
        var position = MonitorBounds.ClampIntoMonitorUnion(
            Left,
            Top,
            Width,
            Height,
            MonitorEnumerator.EnumerateMonitors());

        if (Math.Abs(position.Left - Left) < 0.5 && Math.Abs(position.Top - Top) < 0.5) return;

        bool wasConstraining = _isConstrainingToMonitor;
        _isConstrainingToMonitor = true;
        Left = position.Left;
        Top = position.Top;
        _isConstrainingToMonitor = wasConstraining;
    }

    private string? GetCurrentMonitorKey() =>
        MonitorLookup.DeviceNameAt(Left, Top, Width, Height, MonitorEnumerator.EnumerateMonitors());

    internal string? CurrentMonitorKey => _placementMonitorKey ?? GetCurrentMonitorKey();

    private void SavePlacementForCurrentMonitor()
    {
        // Se guarda todo si se recuerda algo: qué parte se aplica al reabrir lo decide
        // AppCoordinator.TryRestorePlacement según cada ajuste.
        if (_settings is not { } settings || !(settings.RememberNotePositions || settings.NoteSizesRemembered)) return;

        var monitor = MonitorLookup.MonitorAt(Left, Top, Width, Height, MonitorEnumerator.EnumerateMonitors());
        if (monitor is not { } m) return;

        // En disco va la clave estable de la pantalla (ver PlacementKeys); la fila con el nombre
        // antiguo, si la había, se borra para que otra pantalla que acabe llamándose igual no la herede.
        _repository.SavePlacement(_note.Id, PlacementKeys.StorageKey(m), Left, Top, Width, Height, _hasManualSize);
        if (PlacementKeys.LegacyKey(m) is { } legacy) _repository.DeletePlacement(_note.Id, legacy);
        _placementMonitorKey = m.DeviceName;
    }

    /// <summary>Pone solo el tamaño recordado, dejando la posición para quien coloque la nota (el dock o la
    /// cascada). Marcado como automático por la misma razón que <see cref="ApplyPlacement"/>.</summary>
    internal void ApplySize(double width, double height, bool manualHeight = false)
    {
        _isAutoResizing = true;
        Width = width;
        Height = height;
        _isAutoResizing = false;
        _sizeRestored = true;
        // Un alto fijado a mano se respeta aunque sea menor que el texto (con scroll); solo el alto
        // mayor que el texto se deducía antes, y encoger la nota se perdía al reabrirla.
        if (manualHeight) _hasManualSize = true;
    }

    /// <summary>
    /// Coloca la ventana en una posición y un tamaño guardados (los de la tabla <c>NotePlacement</c>).
    /// Lo usa <see cref="AppCoordinator.TryRestorePlacement"/> al abrir una nota, que es cuando la
    /// posición guardada vuelve a mandar sobre el escritorio.
    ///
    /// El cambio de tamaño va marcado como automático para que el <c>SizeChanged</c> de más arriba no
    /// lo lea como un arrastre del usuario y congele el ajuste de alto para el resto de la sesión: ese
    /// tamaño es el de la sesión anterior, no una decisión de ahora.
    /// </summary>
    internal void ApplyPlacement(double left, double top, double width, double height, bool manualHeight = false)
    {
        _isAutoResizing = true;
        Left = left;
        Top = top;
        Width = width;
        Height = height;
        _isAutoResizing = false;
        _sizeRestored = true;
        if (manualHeight) _hasManualSize = true;
    }

    /// <summary>
    /// Tope real de alto para el ajuste automático: el menor entre <see cref="MaxAutoFitHeight"/> y
    /// el <see cref="MonitorInfo.WorkArea"/> real del monitor donde está el centro de la nota ahora
    /// mismo (no <c>SystemParameters.WorkArea</c>, que siempre da el monitor principal del sistema —
    /// mismo aviso que ya deja <c>SettingsWindow</c>). Si el centro no cae en ningún monitor conocido,
    /// se queda solo con <see cref="MaxAutoFitHeight"/>.
    /// </summary>
    private void ConstrainToCurrentMonitor(bool fitContent)
    {
        if (_isConstrainingToMonitor || !IsLoaded || WindowState != WindowState.Normal) return;

        var monitors = MonitorEnumerator.EnumerateMonitors();
        var monitor = MonitorLookup.MonitorAt(Left, Top, Width, Height, monitors);
        if (monitor is not { } m) return;

        _isConstrainingToMonitor = true;
        MaxWidth = Math.Max(MinWidth, m.WorkArea.Width);
        // MaxHeight must describe the real resize/snap limit, not the smaller limit used only by
        // automatic content fitting. FancyZones and Win+Arrow read this WPF property and would
        // otherwise refuse to give the note the full height of a zone.
        MaxHeight = Math.Max(MinHeight, m.WorkArea.Height);

        if (fitContent) FitHeightToContent();
        ClampToMonitorUnion(monitors);
        _isConstrainingToMonitor = false;
    }

    private void ClampToWorkArea()
    {
        var monitors = MonitorEnumerator.EnumerateMonitors();
        var monitor = MonitorLookup.MonitorAt(Left, Top, Width, Height, monitors);
        if (monitor is not null) ClampToMonitorUnion(monitors);
    }

    private void ClampToMonitorUnion(IReadOnlyList<MonitorInfo> monitors)
    {
        if (WindowState != WindowState.Normal) return;

        var position = MonitorBounds.ClampIntoMonitorUnion(Left, Top, Width, Height, monitors);

        if (Math.Abs(position.Left - Left) < 0.5 && Math.Abs(position.Top - Top) < 0.5) return;

        bool wasConstraining = _isConstrainingToMonitor;
        _isConstrainingToMonitor = true;
        Left = position.Left;
        Top = position.Top;
        _isConstrainingToMonitor = wasConstraining;
    }

    /// <summary>
    /// Ajusta el alto al contenido actual — crece si no cabe, encoge si sobra sitio, nunca por debajo
    /// de <see cref="_initialHeight"/> ni por encima de <c>MaxHeight</c> (puesto por
    /// <see cref="ConstrainToCurrentMonitor"/>). Si <see cref="_hasManualSize"/>, no toca el alto
    /// (un arrastre real del usuario en esta apertura tiene la última palabra hasta "Restaurar
    /// tamaño"), pero sí deja la barra de scroll visible de verdad: en modo manual el ajuste
    /// automático no va a corregir nada, así que hace falta poder desplazarse.
    ///
    /// <c>Height - TextBody.ViewportHeight</c> es todo lo que NO es el propio cuerpo de texto
    /// (cabecera, márgenes) — sumado al alto real del contenido (<c>ExtentHeight</c>) da el alto de
    /// ventana que hace falta, sin tener que conocer esos números a mano.
    ///
    /// La barra de scroll de <c>TextBody</c> se mantiene oculta (<c>Hidden</c>, no <c>Auto</c>)
    /// mientras el modo automático pueda seguir corrigiendo el alto: cualquier desbordamiento en ese
    /// caso es transitorio por definición (el propio ajuste de aquí lo resuelve en el acto, cada vez
    /// que el texto cambia), así que mostrarla sería solo un parpadeo de un fotograma mientras el
    /// nuevo alto de la ventana termina de aplicarse a nivel de Windows (un <c>UpdateLayout()</c> del
    /// lado de WPF no basta para forzar ese redimensionado real a tiempo). Solo se deja <c>Auto</c>
    /// cuando el desbordamiento es real y permanente: ya en modo manual, o ya en el tope de
    /// <c>MaxHeight</c> sin que el contenido quepa ahí tampoco.
    /// </summary>
    private void FitHeightToContent()
    {
        // El ajuste automático solo deja la nota del alto del texto (nunca más alta), así que un alto
        // restaurado MAYOR que el que pide el contenido solo puede ser un tamaño elegido a mano. Sin esto
        // se recortaba al abrir y el alto se perdía en cada reinicio (solo se conservaba el ancho). Se
        // decide en la primera pasada con medidas válidas, venga de donde venga (Loaded, cambio de piel...).
        if (_sizeRestored && IsLoaded && TextBody.ViewportHeight > 0)
        {
            _sizeRestored = false;
            double needed = Math.Ceiling(TextBody.ExtentHeight + (Height - TextBody.ViewportHeight));
            if (Height > needed + 2 && Height > _initialHeight + 2) _hasManualSize = true;
        }

        if (_hasManualSize)
        {
            TextBody.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            return;
        }

        double chromeHeight = Height - TextBody.ViewportHeight;
        double neededHeight = TextBody.ExtentHeight + chromeHeight;
        double autoFitMaxHeight = AutoFitMaxHeight();
        // Al píxel entero por arriba: con un alto fraccionario WPF redondea el área visible hacia abajo y
        // el texto quedaba 0,3 px más alto que ella, justo lo bastante para que la rueda lo moviera.
        double desired = Math.Clamp(Math.Ceiling(neededHeight), _initialHeight, autoFitMaxHeight);

        TextBody.VerticalScrollBarVisibility = neededHeight > autoFitMaxHeight + 0.5
            ? ScrollBarVisibility.Auto
            : ScrollBarVisibility.Hidden;

        if (Math.Abs(desired - Height) >= 0.5)
        {
            _isAutoResizing = true;
            Height = desired;
            _isAutoResizing = false;

            TextBody.UpdateLayout();
            ClampToWorkArea();
        }

        // Si todo cabe no hay nada que desplazar: cualquier resto (el cuadro se mueve solo para que se vea
        // el cursor mientras la ventana todavía no ha crecido) se devuelve a cero.
        if (TextBody.VerticalScrollBarVisibility == ScrollBarVisibility.Hidden && TextBody.VerticalOffset != 0)
            TextBody.ScrollToVerticalOffset(0);
    }

    /// <summary>Alto máximo del ajuste automático: el tope fijo o el 90% del área de trabajo, el menor.</summary>
    private double AutoFitMaxHeight() => Math.Max(MinHeight, Math.Min(
        MaxAutoFitHeight,
        MonitorLookup.MonitorAt(Left, Top, Width, Height, MonitorEnumerator.EnumerateMonitors())
            ?.WorkArea.Height * 0.9 ?? MaxAutoFitHeight));

    /// <summary>
    /// Guarda el texto pendiente y la posición de esta nota YA, sin pasar por el ciclo normal de
    /// cierre (que cancela el primer intento para reproducir la animación de salida y solo cierra
    /// de verdad al terminar, ver <see cref="OnClosingWithAnimation"/>). Windows no espera a que esa
    /// animación termine al apagar o reiniciar el equipo — <c>App.OnSessionEnding</c> llama aquí
    /// para cada nota abierta en cuanto llega el aviso de cierre de sesión, en vez de arriesgarse a
    /// que el proceso se corte antes de que la animación complete y dispare el guardado real.
    /// </summary>
    internal void FlushForShutdown()
    {
        Flush();
        SavePlacementOnce(this, new System.ComponentModel.CancelEventArgs());
    }

    private static readonly TimeSpan OpenDuration = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan CloseDuration = TimeSpan.FromMilliseconds(140);

    private bool _closingAnimationDone;

    /// <summary>
    /// Fade-in, always already in its final position. Every note opens the same way, the first time (just taken out of the dock) and when it
    /// remembers its last position (see <see cref="AppCoordinator.TryRestorePlacement"/>).
    /// </summary>
    internal void PlayOpenAnimation()
    {
        if (!SystemParameters.ClientAreaAnimation) return;

        // Only a fade. The grow from 95 % this used to do scaled the text of the opaque window as it is drawn (Display formatting, snapped to
        // the pixel grid): for the 150 ms it lasted the note looked pixelated and then sharpened when the scale reached 1.
        var content = (UIElement)Content;
        content.RenderTransform = Transform.Identity;
        var duration = new Duration(OpenDuration);
        content.Opacity = 0;
        // Cubic, not quintic: quintic-out finished the whole fade in ~60 ms and it read as a pop.
        content.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    /// <summary>Desplaza la nota suavemente al elegir otra plantilla de disposición (o al devolverla a
    /// su posición original desde el menú del dock). Va marcado como <see cref="_isLayoutMove"/>: lo
    /// mueve el coordinador, no el usuario, así que no debe reacotarse contra el monitor de turno ni
    /// guardar la posición a mitad del recorrido.</summary>
    internal void MoveToLayoutPosition(double left, double top)
    {
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);

        if (!SystemParameters.ClientAreaAnimation || !IsVisible ||
            (Math.Abs(Left - left) < 0.5 && Math.Abs(Top - top) < 0.5))
        {
            _isLayoutMove = true;
            Left = left;
            Top = top;
            _isLayoutMove = false;
            return;
        }

        // El flag se suelta al terminar la animación. Si otra recolocación la interrumpe, esta ya no
        // dispara su Completed (sus animaciones se quitan en los BeginAnimation de arriba), pero la
        // que llega lo vuelve a poner y lo suelta ella. El único otro camino que mueve la ventana es
        // el arrastre del usuario, que lo limpia al empezar (OnGripMouseDown).
        _isLayoutMove = true;
        var duration = new Duration(TimeSpan.FromMilliseconds(220));
        var ease = new QuinticEase { EasingMode = EasingMode.EaseOut };
        var leftAnimation = new DoubleAnimation(Left, left, duration) { EasingFunction = ease };
        var topAnimation = new DoubleAnimation(Top, top, duration) { EasingFunction = ease };
        topAnimation.Completed += (_, _) =>
        {
            BeginAnimation(LeftProperty, null);
            BeginAnimation(TopProperty, null);
            Left = left;
            Top = top;
            _isLayoutMove = false;
        };
        BeginAnimation(LeftProperty, leftAnimation);
        BeginAnimation(TopProperty, topAnimation);
    }

    private void StopLayoutPositionAnimation()
    {
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);
    }

    /// <summary>
    /// Al cerrar, fundido + encogimiento simétrico a <see cref="PlayOpenAnimation"/> en vez de
    /// desaparecer de golpe.
    ///
    /// Cerrar hay que cancelarlo y repetirlo al terminar la animación, porque no existe forma de
    /// aplazar un Close en WPF. <see cref="_closingAnimationDone"/> corta el bucle. Flush corre en
    /// las dos pasadas y es idempotente (mira <c>_hasPendingEdit</c>), así que no guarda dos veces.
    /// </summary>
    private void OnClosingWithAnimation(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_closingAnimationDone || !SystemParameters.ClientAreaAnimation) return;

        _closingAnimationDone = true;
        e.Cancel = true;
        _coordinator.NoteClosingStarted(_note.Id); // the tab comes back to the deck while the note fades

        // The whole note fades as one piece (see ClosingGhost); if it cannot be photographed, the content-only fade below still runs.
        if (ClosingGhost.Play(this, CloseDuration, Close)) return;

        var content = (UIElement)Content;
        content.RenderTransformOrigin = new Point(0.5, 0.5);
        var scale = content.RenderTransform as ScaleTransform ?? new ScaleTransform(1, 1);
        content.RenderTransform = scale;

        var duration = new Duration(CloseDuration);
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseIn };

        var fade = new DoubleAnimation(1, 0, duration) { EasingFunction = ease };
        fade.Completed += (_, _) => Close();

        content.BeginAnimation(OpacityProperty, fade);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0.95, duration) { EasingFunction = ease });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0.95, duration) { EasingFunction = ease });
    }

    // --- Casillas de tarea ----------------------------------------------------------------------
    //
    // Las casillas son texto, no controles (ver Aldune.Core.TaskLines para el porqué). Aquí solo se
    // traducen gestos: un clic encima del glifo lo marca, Ctrl+L convierte la línea en tarea, y
    // Enter continúa la lista. Todo el cálculo vive en TaskLines, que es puro y está probado.

    /// <summary>
    /// Aplica un texto nuevo conservando la posición del cursor. Asignar <c>Text</c> manda el cursor y
    /// el scroll al principio durante un fotograma (el destello al pulsar Enter en una lista, con el
    /// alto de la nota fijo) y borra el historial de Ctrl+Z. Por eso solo se sustituye el tramo que
    /// cambia, a través de <c>SelectedText</c> y dentro de un único <c>BeginChange</c>: un solo paso
    /// de deshacer, un solo diseño y nada que repintar fuera de ese tramo.
    /// </summary>
    private void ReplaceBody(string text, int caret)
    {
        var old = TextBody.Text;
        int prefix = 0;
        int max = Math.Min(old.Length, text.Length);
        while (prefix < max && old[prefix] == text[prefix]) prefix++;
        int suffix = 0;
        while (suffix < max - prefix && old[old.Length - 1 - suffix] == text[text.Length - 1 - suffix]) suffix++;
        // Sin partir un par sustituto (emoji): el tramo cambiado tiene que empezar y acabar en caracteres enteros.
        if (prefix > 0 && char.IsHighSurrogate(old[prefix - 1])) prefix--;
        if (suffix > 0 && char.IsLowSurrogate(old[old.Length - suffix])) suffix--;

        if (prefix + suffix == old.Length && old.Length == text.Length)
        {
            TextBody.CaretIndex = Math.Clamp(caret, 0, old.Length);
            return;
        }

        TextBody.BeginChange();
        try
        {
            TextBody.Select(prefix, old.Length - prefix - suffix);
            TextBody.SelectedText = text.Substring(prefix, text.Length - prefix - suffix);
        }
        finally
        {
            TextBody.EndChange();
        }
        TextBody.CaretIndex = Math.Clamp(caret, 0, TextBody.Text.Length);
    }

    /// <summary>¿La selección cruza al menos un salto de línea? Entonces Tab y Mayús+Tab sangran las
    /// líneas enteras, como en cualquier editor, en vez de sustituir la selección por espacios.</summary>
    private bool SelectionSpansLines() =>
        TextBody.SelectionLength > 0 && TextBody.SelectedText.Contains('\n');

    /// <summary>
    /// Sustituye solo el tramo que cambia (las líneas sangradas) a través de <c>SelectedText</c>, no
    /// todo el texto: así Ctrl+Z deshace el sangrado de un bloque como cualquier otra edición, y la
    /// selección sigue cubriendo esas líneas para repetir el gesto.
    /// </summary>
    private void ReplaceBodyKeepingSelection(string text, int selectionStart, int selectionLength)
    {
        int oldLength = TextBody.Text.Length - text.Length + selectionLength;
        TextBody.Select(selectionStart, oldLength);
        TextBody.SelectedText = text.Substring(selectionStart, selectionLength);
        TextBody.Select(selectionStart, selectionLength);
    }

    /// <summary>El texto completo de la nota: la cabecera y el cuerpo vueltos a unir.</summary>
    private string CurrentText => NoteText.Join(TitleBox.Text, TextBody.Text);

    private void OnEdited()
    {
        Title = LinkedNoteDisplay.Title(_note.Id, CurrentText);
        _hasPendingEdit = true;
        _autosaveTimer.Stop();
        _autosaveTimer.Start();
    }

    // El cursor tiene que poder cruzar entre los dos cuadros, o se sentirían dos cosas distintas en
    // vez de una nota. Enter y Abajo bajan al cuerpo; Arriba desde la primera línea del cuerpo sube
    // al título. **No** se implementa unir con Retroceso al principio del cuerpo: hacerlo bien exige
    // fusionar líneas, y hacerlo a medias (borrar sin más) se siente roto — al principio de un
    // cuadro de texto, que Retroceso no haga nada es lo que hace cualquier control de Windows.
    private void OnTitleKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Down)
        {
            TextBody.Focus();
            TextBody.CaretIndex = 0;
            e.Handled = true;
        }
    }

    // Zoom de ESTA nota sobre el «Tamaño del texto» de Ajustes (en %, pasos de TextScale). Solo dura mientras la ventana está
    // abierta: es para leer una nota concreta, no un ajuste.
    private int _zoomPercent = TextScale.Default;

    private void OnBodyZoomWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        ChangeZoom(TextScale.Step(_zoomPercent, e.Delta > 0 ? 1 : -1));
        e.Handled = true;
    }

    private void ChangeZoom(int percent)
    {
        if (percent == _zoomPercent) return;
        _zoomPercent = percent;
        ApplyTextZoom();
        // El texto ocupa otro sitio: sin reajustar, la nota queda corta o con barra de más. Tras el layout.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, FitHeightToContent);
    }

    /// <summary>Pone el tamaño del cuerpo de la nota: el de Ajustes y, encima, el zoom de la ventana. Con zoom 100 % vuelve a seguir
    /// los recursos (así cambian en vivo con la piel y con el ajuste); con otro, valores propios.</summary>
    private void ApplyTextZoom()
    {
        if (_zoomPercent == TextScale.Default)
        {
            TextBody.SetResourceReference(System.Windows.Controls.Control.FontSizeProperty, "AlduneNoteBodySize");
            TextBody.SetResourceReference(System.Windows.Documents.TextElement.FontSizeProperty, "AlduneNoteBodySize");
            TextBody.SetResourceReference(System.Windows.Controls.TextBlock.LineHeightProperty, "AlduneNoteLineHeight");
            BodyPlaceholder.SetResourceReference(System.Windows.Controls.TextBlock.FontSizeProperty, "AlduneNoteBodySize");
            BodyPlaceholder.SetResourceReference(System.Windows.Controls.TextBlock.LineHeightProperty, "AlduneNoteLineHeight");
            RefreshPaper();
            return;
        }

        double zoom = _zoomPercent / 100.0;
        double size = Math.Round((double)FindResource("AlduneNoteBodySize") * zoom);
        double line = (double)FindResource("AlduneNoteLineHeight");
        TextBody.FontSize = size;
        BodyPlaceholder.FontSize = size;
        System.Windows.Controls.TextBlock.SetLineHeight(TextBody, double.IsNaN(line) ? double.NaN : Math.Round(line * zoom));
        BodyPlaceholder.LineHeight = double.IsNaN(line) ? double.NaN : Math.Round(line * zoom);
        RefreshPaper();
    }

    private readonly TypingThrottle _typingThrottle = new();
    private readonly TypingThrottle _deletingThrottle = new();

    private void OnBodyKeyDown(object sender, KeyEventArgs e)
    {
        _lastBodyKeyAt = DateTime.UtcNow;

        // Ctrl + más / menos / 0: el mismo zoom con teclado (el + y el − de la fila de letras y los del teclado numérico).
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.OemPlus or Key.Add or Key.OemMinus or Key.Subtract or Key.D0 or Key.NumPad0)
        {
            ChangeZoom(e.Key is Key.D0 or Key.NumPad0 ? TextScale.Default
                : TextScale.Step(_zoomPercent, e.Key is Key.OemPlus or Key.Add ? 1 : -1));
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            OpenFindBar();
            e.Handled = true;
            return;
        }

        // Ctrl+Enter: marca o desmarca la tarea de la línea del cursor, para no tener que ir al ratón
        // (hasta ahora era la única forma). En una línea que no es tarea, Enter normal.
        if (e.Key == Key.Return && Keyboard.Modifiers == ModifierKeys.Control
            && TaskLists.CheckboxOnLine(TextBody.Text, TextBody.CaretIndex) is { } glyph)
        {
            ToggleTask(glyph, fromKeyboard: true);
            e.Handled = true;
            return;
        }

        // Alt+Arriba/Alt+Abajo: sube o baja la línea del cursor, intercambiándola con la vecina
        // (ver Aldune.Core.LineMovement para el porqué de un atajo en vez de arrastrar dentro del
        // TextBox). Va antes que el resto de gestos de Arriba/Abajo para que tenga prioridad sobre
        // "cruzar al título" en la primera línea. Se marca Handled aunque no haya vecina (ya es la
        // primera o última línea): Alt+flecha no hace nada por defecto en un TextBox, así que no hay
        // comportamiento nativo al que dejar paso.
        if (e.Key is Key.Up or Key.Down && Keyboard.Modifiers == ModifierKeys.Alt)
        {
            var direction = e.Key == Key.Up ? LineDirection.Up : LineDirection.Down;
            if (LineMovement.Move(TextBody.Text, TextBody.CaretIndex, direction) is { } moved)
            {
                ReplaceBody(moved.Text, moved.Caret);
            }
            e.Handled = true;
            return;
        }

        // Arriba en la primera línea del cuerpo: el sitio de encima es el título.
        if (e.Key == Key.Up && TextBody.GetLineIndexFromCharacterIndex(TextBody.CaretIndex) == 0)
        {
            TitleBox.Focus();
            TitleBox.CaretIndex = TitleBox.Text.Length;
            e.Handled = true;
            return;
        }

        // Ctrl+L: convierte la línea en tarea, o le quita la casilla si ya lo era. Sobre una lista con
        // viñeta, la convierte en tarea en vez de apilar los dos prefijos (ver TaskLines.ToggleTaskLineAt).
        if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
        {
            var (text, caret) = TaskLines.ToggleTaskLineAt(TextBody.Text, TextBody.CaretIndex);
            ReplaceBody(text, caret);
            e.Handled = true;
            return;
        }

        // Ctrl+Shift+L: lo mismo que Ctrl+L pero para una lista con viñeta (→) en vez de una tarea —
        // atajo nuevo a propósito, no un ciclo sobre Ctrl+L, para no mezclar los dos significados.
        if (e.Key == Key.L && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            var (text, caret) = BulletLines.ToggleBulletLineAt(TextBody.Text, TextBody.CaretIndex);
            ReplaceBody(text, caret);
            e.Handled = true;
            return;
        }

        // Retroceso justo detrás de "☐ " o "→ ": quita el prefijo entero (ver ListPrefix). Con
        // selección, el retroceso nativo borra la selección, que es lo esperado.
        if (e.Key == Key.Back && Keyboard.Modifiers == ModifierKeys.None && TextBody.SelectionLength == 0
            && ListPrefix.RemoveOnBackspace(TextBody.Text, TextBody.CaretIndex) is { } unlisted)
        {
            ReplaceBody(unlisted.Text, unlisted.Caret);
            e.Handled = true;
            return;
        }

        // Tab: sube un nivel de sangría, la misma en listas y en texto libre (ver ListIndent). En texto
        // libre se escribe a través de SelectedText y no con ReplaceBody: así sustituye la selección,
        // como el Tab de cualquier editor, y queda en el historial de Ctrl+Z igual que una pulsación.
        if (e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (SelectionSpansLines())
            {
                var lines = ListIndent.IndentLines(TextBody.Text, TextBody.SelectionStart, TextBody.SelectionLength);
                ReplaceBodyKeepingSelection(lines.Text, lines.SelectionStart, lines.SelectionLength);
            }
            else if (ListIndent.IsListLineAt(TextBody.Text, TextBody.CaretIndex))
            {
                var indented = ListIndent.Indent(TextBody.Text, TextBody.CaretIndex);
                ReplaceBody(indented.Text, indented.Caret);
            }
            else
            {
                TextBody.SelectedText = ListIndent.IndentUnit;
                TextBody.CaretIndex = TextBody.SelectionStart + TextBody.SelectionLength;
            }
            e.Handled = true;
        }

        // Mayús+Tab: baja un nivel. Siempre se consume: dentro de una nota no tiene sentido que salte
        // el foco a otro control.
        if (e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.Shift)
        {
            if (SelectionSpansLines())
            {
                var lines = ListIndent.OutdentLines(TextBody.Text, TextBody.SelectionStart, TextBody.SelectionLength);
                if (lines.Text != TextBody.Text)
                    ReplaceBodyKeepingSelection(lines.Text, lines.SelectionStart, lines.SelectionLength);
            }
            else
            {
                var outdented = ListIndent.Outdent(TextBody.Text, TextBody.CaretIndex);
                if (outdented.Text != TextBody.Text) ReplaceBody(outdented.Text, outdented.Caret);
            }
            e.Handled = true;
        }

        // Enter al final de una tarea o una viñeta: la lista sigue sola. Cada clase decide si toca
        // continuar, terminar la lista (línea vacía) o no hacer nada — en ese último caso, Enter normal.
        if (e.Key == Key.Return && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (TaskLines.EnterContinuation(TextBody.Text, TextBody.CaretIndex) is { } taskResult)
            {
                ReplaceBody(taskResult.Text, taskResult.Caret);
                e.Handled = true;
            }
            else if (BulletLines.EnterContinuation(TextBody.Text, TextBody.CaretIndex, convertDash: !IsLinked) is { } bulletResult)
            {
                ReplaceBody(bulletResult.Text, bulletResult.Caret);
                e.Handled = true;
            }
        }
    }

    // --- Buscar en la nota (Ctrl+F) -----------------------------------------------------------------
    //
    // La coincidencia actual es además la selección del cuerpo (al cerrar la barra el cursor queda ahí) y
    // se resalta con FindHighlight. Todo el cálculo vive en Core.TextFinder.

    private static readonly TimeSpan FindDelay = TimeSpan.FromMilliseconds(250);
    private readonly DispatcherTimer _findDebounce;
    private IReadOnlyList<int> _findMatches = [];
    private int _findCurrent = -1;

    // La barra tiene que caber en la nota con su tamaño por defecto y con «Tamaño del texto» al 150 %: lo único elástico es el cuadro de
    // texto (entre FindBoxMinWidth y su ancho normal). El contador reserva el ancho de «Sin resultados», para que la barra no se mueva al escribir.
    private const double FindBoxMinWidth = 40;
    private const double FindBoxNormalWidth = 120;

    private void FitFindBar()
    {
        if (FindBar.Visibility != Visibility.Visible || ActualWidth <= 0) return;
        var widest = new TextBlock
        {
            Text = Strings.FindNoResults, FontSize = FindCount.FontSize, FontFamily = FindCount.FontFamily,
            FontWeight = FindCount.FontWeight,
        };
        widest.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        FindCount.MinWidth = Math.Ceiling(widest.DesiredSize.Width);
        FindBox.Width = FindBoxNormalWidth;
        FindBar.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        // DesiredSize incluye los márgenes de la barra; el hueco por la izquierda se deja igual que el de la derecha.
        double fixedPart = FindBar.DesiredSize.Width - FindBar.Margin.Left - FindBar.Margin.Right - FindBoxNormalWidth;
        double available = ActualWidth - 2 * FindBar.Margin.Right - fixedPart;
        FindBox.Width = Math.Clamp(available, FindBoxMinWidth, FindBoxNormalWidth);
    }

    private void OpenFindBar()
    {
        FindBar.Visibility = Visibility.Visible;
        FitFindBar();
        // Con texto seleccionado en el cuerpo (de una sola línea), se busca eso, como en cualquier editor.
        if (TextBody.SelectionLength > 0 && !TextBody.SelectedText.Contains('\n')) FindBox.Text = TextBody.SelectedText;
        FindBox.Focus();
        FindBox.SelectAll();
        RunFind();
    }

    private void CloseFindBar()
    {
        _findDebounce.Stop();
        FindBar.Visibility = Visibility.Collapsed;
        FindHighlight.Visibility = Visibility.Collapsed;
        _findMatches = [];
        _findCurrent = -1;
        // El cursor se queda en la última coincidencia: seguir escribiendo desde ahí.
        TextBody.Focus();
    }

    // Con una nota larga, buscar tras cada tecla ("a" y luego "al", "ald"...) recorre el texto entero cada vez y la ventana se queda
    // congelada mientras se escribe. Se espera a que se deje de teclear un momento; borrar el cuadro limpia al instante (no cuesta nada).
    private void OnFindTextChanged(object sender, TextChangedEventArgs e)
    {
        _findDebounce.Stop();
        if (FindBox.Text.Length == 0) RunFind();
        else _findDebounce.Start();
    }

    private void OnBodyScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (FindBar.Visibility == Visibility.Visible) PositionFindHighlight();
    }

    private void RunFind()
    {
        _findDebounce.Stop();
        _findMatches = TextFinder.FindAll(TextBody.Text, FindBox.Text);
        if (_findMatches.Count == 0) { ShowNoMatch(); return; }
        _findCurrent = TextFinder.NextIndex(_findMatches, TextBody.SelectionStart, forward: true);
        ShowFindMatch();
    }

    private void StepFind(bool forward)
    {
        // Intro con una búsqueda pendiente: se cuenta como el resultado de lo escrito, no se repite luego.
        _findDebounce.Stop();
        // El texto pudo cambiar desde la última búsqueda (se edita con la barra abierta).
        _findMatches = TextFinder.FindAll(TextBody.Text, FindBox.Text);
        if (_findMatches.Count == 0) { ShowNoMatch(); return; }
        int from = forward ? TextBody.SelectionStart + Math.Max(TextBody.SelectionLength, 1) : TextBody.SelectionStart;
        _findCurrent = TextFinder.NextIndex(_findMatches, from, forward);
        ShowFindMatch();
    }

    private void ShowNoMatch()
    {
        _findCurrent = -1;
        FindHighlight.Visibility = Visibility.Collapsed;
        FindCount.Text = FindBox.Text.Length == 0 ? "" : Strings.FindNoResults;
    }

    private void ShowFindMatch()
    {
        int start = _findMatches[_findCurrent];
        TextBody.Select(start, FindBox.Text.Length);
        TextBody.ScrollToLine(TextBody.GetLineIndexFromCharacterIndex(start));
        FindCount.Text = $"{_findCurrent + 1}/{_findMatches.Count}";
        // El scroll hasta la línea llega con el diseño siguiente: se coloca después de él.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => EnsureFindMatchVisible(0)));
    }

    /// <summary>
    /// ScrollToLine calcula el desplazamiento por número de línea visual, y en una nota larga con el diseño a medias
    /// (otro ancho, texto aún sin medir) puede quedarse corto: la barra decía 1/14 y la palabra no se veía. Aquí se
    /// comprueba con la posición real del carácter y, si no está a la vista, se desplaza hasta ella (con el tercio
    /// superior de aire) y se vuelve a comprobar tras el siguiente diseño, hasta <see cref="MaxFindScrollRetries"/> veces.
    /// </summary>
    private void EnsureFindMatchVisible(int attempt)
    {
        if (_findCurrent < 0 || _findCurrent >= _findMatches.Count || FindBar.Visibility != Visibility.Visible)
        {
            PositionFindHighlight();
            return;
        }

        var rect = TextBody.GetRectFromCharacterIndex(_findMatches[_findCurrent]);
        double viewport = TextBody.ViewportHeight;
        bool visible = !rect.IsEmpty && rect.Top >= 0 && rect.Bottom <= viewport;
        if (visible || rect.IsEmpty || viewport <= 0 || attempt >= MaxFindScrollRetries)
        {
            PositionFindHighlight();
            return;
        }

        AppLog.Write("find",
            $"la coincidencia {_findCurrent + 1}/{_findMatches.Count} no quedó a la vista tras ScrollToLine " +
            $"(intento {attempt + 1}, arriba={rect.Top:0}, alto visible={viewport:0}, desplazamiento={TextBody.VerticalOffset:0}); se corrige");
        TextBody.ScrollToVerticalOffset(Math.Max(0, TextBody.VerticalOffset + rect.Top - viewport / 3));
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => EnsureFindMatchVisible(attempt + 1)));
    }

    private const int MaxFindScrollRetries = 3;

    /// <summary>Coincidencias que no son la actual, resaltadas más suave mientras estén a la vista.</summary>
    private readonly List<Border> _findOthers = [];
    private const int MaxFindOthers = 120;

    private Brush FindInkBrush(double opacity)
    {
        var ink = Resources["NoteInkBrush"] as SolidColorBrush ?? Brushes.Black;
        var brush = new SolidColorBrush(ink.Color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    /// <summary>Aire del recuadro de búsqueda alrededor de la palabra, en px.</summary>
    private const double FindPadX = 3;
    private const double FindPadY = 1;

    /// <summary>
    /// Pinta todas las coincidencias que estén a la vista con el mismo resaltado (relleno y borde de la tinta de la
    /// nota: se distingue sobre cualquier cara, clara u oscura). Una que se parte en dos líneas se deja sin
    /// resaltar (queda seleccionada igualmente si es la actual).
    /// </summary>
    private void PositionFindHighlight()
    {
        foreach (var other in _findOthers) FindLayer.Children.Remove(other);
        _findOthers.Clear();

        if (_findCurrent < 0 || _findCurrent >= _findMatches.Count || FindBar.Visibility != Visibility.Visible)
        {
            FindHighlight.Visibility = Visibility.Collapsed;
            return;
        }

        int length = FindBox.Text.Length;
        bool TryRect(int start, out System.Windows.Rect rect)
        {
            var from = TextBody.GetRectFromCharacterIndex(start);
            var to = TextBody.GetRectFromCharacterIndex(start + length);
            // Un poco de aire alrededor de la palabra: ajustado a la tinta, el recuadro mordía las letras de los extremos.
            rect = new System.Windows.Rect(from.Left - FindPadX, from.Top - FindPadY, Math.Max(0, to.Left - from.Left) + 2 * FindPadX, from.Height + 2 * FindPadY);
            return !from.IsEmpty && !to.IsEmpty && Math.Abs(from.Top - to.Top) < 1 && to.Left > from.Left
                && from.Top >= 0 && from.Bottom <= BodyHost.ActualHeight;
        }

        // Todas las coincidencias a la vista se pintan igual (relleno y borde): antes la actual salía fuerte y las demás suaves, y con
        // una sola palabra en pantalla parecía otro resaltado distinto. Cuál es la actual lo dice el contador «2/5» y la selección.
        int added = 0;
        for (int i = 0; i < _findMatches.Count && added < MaxFindOthers; i++)
        {
            if (i == _findCurrent || !TryRect(_findMatches[i], out var r)) continue;
            var border = new Border
            {
                Background = FindInkBrush(0.38), BorderBrush = FindInkBrush(1), BorderThickness = new Thickness(1.5),
                Width = r.Width, Height = r.Height, CornerRadius = ThemeManager.Radius(3), IsHitTestVisible = false
            };
            Canvas.SetLeft(border, r.Left);
            Canvas.SetTop(border, r.Top);
            FindLayer.Children.Add(border);
            _findOthers.Add(border);
            added++;
        }

        bool visible = TryRect(_findMatches[_findCurrent], out var current);
        FindHighlight.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible) return;

        FindHighlight.Background = FindInkBrush(0.38);
        FindHighlight.BorderBrush = FindInkBrush(1);
        FindHighlight.Width = current.Width;
        FindHighlight.Height = current.Height;
        Canvas.SetLeft(FindHighlight, current.Left);
        Canvas.SetTop(FindHighlight, current.Top);
        PositionFindBar(current);
    }

    /// <summary>La barra va arriba; si la coincidencia actual queda justo debajo de ella, baja al pie para no tapar
    /// lo que se busca.</summary>
    private void PositionFindBar(System.Windows.Rect match)
    {
        double barBottom = FindBar.ActualHeight + FindBar.Margin.Top - BodyHost.Margin.Top + 4;
        FindBar.VerticalAlignment = match.Top < barBottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
    }

    private void OnFindKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CloseFindBar();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            StepFind(forward: Keyboard.Modifiers != ModifierKeys.Shift);
            e.Handled = true;
        }
        else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            FindBox.SelectAll();
            e.Handled = true;
        }
    }

    private void OnFindPreviousClick(object sender, RoutedEventArgs e) => StepFind(forward: false);
    private void OnFindNextClick(object sender, RoutedEventArgs e) => StepFind(forward: true);
    private void OnFindCloseClick(object sender, RoutedEventArgs e) => CloseFindBar();

    /// <summary>Una casilla de tarea localizada por un punto del ratón: dónde está el glifo (para
    /// marcarla) y el rectángulo que hay que resaltar (para el hover).</summary>
    private readonly record struct CheckboxZone(int GlyphIndex, System.Windows.Rect VisualRect);

    /// <summary>
    /// Busca la casilla de tarea "bajo" un punto, con una zona de clic más generosa que el propio
    /// glifo: toda la indentación de la línea más el glifo y el espacio que lo sigue cuentan como
    /// "la casilla", no solo el carácter exacto — el usuario pidió poder marcarla sin acertar el
    /// glifo a pixel. El rectángulo visual, en cambio, se ciñe al glifo + su espacio (lo que se ve),
    /// no a la indentación en blanco, para que el resaltado del hover no incluya hueco vacío.
    /// </summary>
    private CheckboxZone? FindCheckboxZoneAt(Point position)
    {
        int index = TextBody.GetCharacterIndexFromPoint(position, snapToText: true);
        if (index < 0) return null;

        var text = TextBody.Text;
        int lineStart = TaskLines.LineStart(text, index);
        var line = TaskLines.LineContaining(text, index);
        int glyph = TaskLines.GlyphIndex(line);
        if (glyph < 0) return null;

        int glyphIndex = lineStart + glyph;
        // El espacio detrás del glifo es opcional (ver TaskLines.PrefixLength): si el texto de la
        // tarea le va pegado sin espacio, la zona de clic no debe comerse su primera letra.
        int zoneEnd = glyphIndex + TaskLines.PrefixLength(line, glyph);
        if (index < lineStart || index > zoneEnd) return null;

        // GetRectFromCharacterIndex da rectángulos de CARET (la línea entera de alto/ancho de
        // avance, incluido el interlineado y el hueco lateral que el tipo de letra reserva
        // alrededor del glifo), no la caja visual de la tinta del propio carácter — un primer
        // intento que centraba un cuadrado de FontSize*1.3 dentro de ese rect de línea seguía
        // saliendo casi tan alto como la línea entera (18.2 de 18.62px), el doble de la tinta real
        // (9.9px), y el usuario lo vio "más grande... y desplazado" en cuanto lo probó.
        //
        // Los números de abajo (0.093/0.82 de ancho, 0.282/0.53 de alto) salen de medir la tinta
        // real del glifo ☐ en Segoe UI Variable Text a 14px píxel a píxel (renderizado en
        // aislamiento y escaneado por color, mismo tipo de técnica que ya se usó para decidir ☒
        // frente a ☑ — ver docs/STATUS.md), no de una fórmula general: si el glifo o el tamaño de
        // fuente cambiaran alguna vez, habría que volver a medir. Con FontSize=14 esto da una caja
        // de ~13x13px, ajustada al cuadrado visible más 3px de aire alrededor.
        var glyphRect = TextBody.GetRectFromCharacterIndex(glyphIndex);

        if (position.Y < glyphRect.Top || position.Y > glyphRect.Top + glyphRect.Height)
        {
            // GetCharacterIndexFromPoint con snapToText:true ignora la distancia vertical: un clic
            // muy por debajo de la última línea (en el hueco vacío del TextBox) igualmente "cae" en
            // el carácter más cercano de esa línea, así que sin esto se podía marcar una tarea desde
            // bastante más abajo, sin estar encima de verdad — reportado por el usuario tras
            // probarlo. Se descarta cualquier punto que no caiga dentro del alto real de esa línea.
            return null;
        }

        var afterGlyphRect = TextBody.GetRectFromCharacterIndex(glyphIndex + 1);
        double caretWidth = afterGlyphRect.Left - glyphRect.Left;

        const double padding = 3;
        double tightLeft = glyphRect.Left + caretWidth * 0.093;
        double tightWidth = caretWidth * 0.82;
        // «Casillas grandes»: la caja es un 25 % mayor y sube por encima de donde llegaba (mismas medidas, vueltas a tomar sobre
        // AlduneCheckLarge: 0,243 y 0,661 del alto de línea en lugar de 0,282 y 0,53; el ancho sigue siendo proporcional al avance).
        bool large = ThemeManager.LargeCheckboxes;
        double tightTop = glyphRect.Top + glyphRect.Height * (large ? 0.243 : 0.282);
        double tightHeight = glyphRect.Height * (large ? 0.661 : 0.53);

        var visualRect = new System.Windows.Rect(
            tightLeft - padding / 2, tightTop - padding / 2,
            tightWidth + padding, tightHeight + padding);

        // La zona de clic es EXACTAMENTE la caja que se resalta al pasar el ratón. Antes bastaba con
        // que el índice de carácter cayera entre el inicio de línea y el fin del prefijo, así que en
        // una tarea vacía (`- [ ] `) cualquier punto del hueco de la derecha contaba como casilla y
        // marcar en vez de escribir era lo que pasaba al clicar para poner el cursor en el texto.
        if (!visualRect.Contains(position)) return null;

        return new CheckboxZone(glyphIndex, visualRect);
    }

    /// <summary>The http(s) link under a point of the body, or null. Links are plain text (see <see cref="LinkText"/>).</summary>
    private Uri? LinkUriAt(Point position) => LinkUriAtIndex(TextBody.GetCharacterIndexFromPoint(position, snapToText: false));

    private Uri? LinkUriAtIndex(int index)
    {
        // A Markdown link opens from its text too (only while Markdown is drawn, so the plain text box behaves as before); the address still
        // has to pass the same http(s) check as a bare one.
        if (index >= 0 && _markdownLayer.IsDrawing && MarkdownLive.LinkUrlAt(TextBody.Text, index) is { } written && LinkText.TryGetUri(written, out var markdownUri))
            return markdownUri;
        if (index < 0 || LinkText.FindAt(TextBody.Text, index) is not { } span) return null;
        return LinkText.TryGetUri(TextBody.Text.Substring(span.Start, span.Length), out var uri) ? uri : null;
    }

    /// <summary>Opens an http(s) link in the default browser. Only ever called for a link that already passed <see cref="LinkText"/>.</summary>
    private static void OpenLink(Uri link)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { /* no browser: nothing to do */ }
    }

    private Uri? _caretLink;

    /// <summary>
    /// «Open &lt;site&gt;» button while the caret is inside a web link (no selection). The host is shown so the person sees where it goes; nothing opens
    /// without pressing it (or Ctrl+click), and only http(s) qualifies, the same check as Ctrl+click.
    /// </summary>
    private void UpdateOpenLinkButton()
    {
        Uri? link = null;
        if (TextBody.SelectionLength == 0)
        {
            int caret = TextBody.CaretIndex;
            link = LinkUriAtIndex(caret) ?? (caret > 0 ? LinkUriAtIndex(caret - 1) : null);
        }
        if (Equals(_caretLink, link)) return;
        _caretLink = link;
        if (link is null) OpenLinkButton.Visibility = Visibility.Collapsed;
        else
        {
            OpenLinkText.Text = Strings.OpenLinkHost(link.Host);
            OpenLinkButton.Visibility = Visibility.Visible;
        }
        // Whoever shares the strip makes room (or comes back); the button's own width is only known after layout, so it is done then.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { ApplySignalVisibility(); ApplySyncingPanel(); }));
    }

    private void OnOpenLinkClick(object sender, RoutedEventArgs e)
    {
        if (_caretLink is { } link) OpenLink(link);
    }

    private void OnBodyMouseDown(object sender, MouseButtonEventArgs e)
    {
        var position = e.GetPosition(TextBody);

        // Ctrl+click opens a link in the default browser. Never a plain click (that places the caret), never on its own, and only http(s).
        if (Keyboard.Modifiers == ModifierKeys.Control && LinkUriAt(position) is { } link)
        {
            OpenLink(link);
            e.Handled = true;
            return;
        }
        if (TryBeginTaskDrag(position))
        {
            e.Handled = true;
            return;
        }
        if (PlaceCaretFromLeftGutter(position, e.ClickCount))
        {
            e.Handled = true;
            return;
        }

        var zone = FindCheckboxZoneAt(position);
        if (zone is not { } z) return;

        // Marcar una casilla no mueve la vista: con el cursor abajo en una nota larga, WPF lo traía a la
        // vista al reasignar el texto y al dar el foco. Se anota dónde estaba el scroll y se repone.
        double offset = TextBody.VerticalOffset;
        if (!ToggleTask(z.GlyphIndex, fromKeyboard: false)) return;

        // Handled: el clic ya ha hecho su trabajo, y dejarlo pasar movería además el cursor al
        // sitio donde se pulsó, que no es lo que se pretendía al marcar una casilla.
        TextBody.Focus();
        TextBody.ScrollToVerticalOffset(offset);
        // El foco y el cambio de texto reajustan la vista tras el diseño: se repone otra vez al terminar.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => TextBody.ScrollToVerticalOffset(offset)));
        e.Handled = true;
    }

    /// <summary>
    /// Marca o desmarca la tarea de <paramref name="glyphIndex"/> (clic en la casilla o Ctrl+Enter) y,
    /// con "hechas al final" activado, la coloca en su sitio de la lista (ver
    /// <see cref="TaskLists.SettleToggled"/>). Con el ratón el cursor sigue en el mismo carácter; con el
    /// teclado se queda en la misma línea de la pantalla, que ahora ocupa la tarea siguiente, para poder
    /// ir marcando una lista seguida con Ctrl+Enter.
    /// </summary>
    private bool ToggleTask(int glyphIndex, bool fromKeyboard)
    {
        var toggled = TaskLines.ToggleCheckboxAt(TextBody.Text, glyphIndex);
        if (toggled is null) return false;

        RecordTaskToggle(toggled, glyphIndex);
        _coordinator.PlaySound(SoundEvent.TaskChecked);

        int caret = TextBody.CaretIndex;
        var settled = _settings is { } moveSettings && CompletedTasksPolicyRules.ShouldMoveToEnd(CurrentCompletedTasks(), moveSettings) && !IsLinked
            ? TaskLists.SettleToggled(toggled, glyphIndex)
            : TextEdit.Unchanged(toggled);

        int newCaret = settled.MapIndex(caret);
        if (fromKeyboard && settled.Changed)
        {
            int lineStart = TaskLines.LineStart(toggled, glyphIndex);
            newCaret = lineStart + TaskLines.LineContaining(settled.Text, lineStart).Length;
        }
        ReplaceBody(settled.Text, newCaret);
        return true;
    }

    /// <summary>
    /// Un clic en el margen izquierdo del cuerpo pone el cursor al principio de la línea visual que
    /// tiene a su altura, que en una tarea es justo delante de la casilla. Sin esto no había forma de
    /// llegar ahí con el ratón: sobre el glifo el clic marca la casilla, y el margen es Padding del
    /// TextBox, donde WPF no coloca el cursor por su cuenta (solo lo hace dentro del área de texto).
    /// Como en el margen de cualquier editor: con Mayús extiende la selección hasta ahí, y el doble
    /// clic selecciona la línea entera. Devuelve false si el punto no cae en ese margen o no hay
    /// texto a su altura.
    /// </summary>
    private bool PlaceCaretFromLeftGutter(Point position, int clickCount)
    {
        double textLeft = TextBody.BorderThickness.Left + TextBody.Padding.Left;
        var text = TextBody.Text;
        if (position.X >= textLeft || text.Length == 0) return false;

        // Se pregunta por un punto justo dentro del área de texto, a la misma altura: con snapToText
        // devuelve el primer carácter de esa línea visual, también en la segunda línea de un párrafo
        // que se ha partido al ajustar.
        int index = TextBody.GetCharacterIndexFromPoint(new Point(textLeft + 1, position.Y), snapToText: true);
        if (index < 0) return false;

        var lineRect = TextBody.GetRectFromCharacterIndex(index);
        if (position.Y > lineRect.Bottom && text.EndsWith('\n'))
        {
            // La línea vacía del final no tiene carácter propio: snapToText cae en el salto de la
            // anterior. Si el clic está a la altura de esa última línea, el cursor va al final.
            var lastRect = TextBody.GetRectFromCharacterIndex(text.Length);
            if (position.Y >= lastRect.Top && position.Y <= lastRect.Bottom)
            {
                index = text.Length;
                lineRect = lastRect;
            }
        }
        if (position.Y < lineRect.Top || position.Y > lineRect.Bottom) return false;

        TextBody.Focus();
        if (clickCount >= 2)
        {
            int lineStart = TaskLines.LineStart(text, index);
            TextBody.Select(lineStart, TaskLines.LineContaining(text, index).Length);
        }
        else if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
        {
            // El extremo que no se mueve: el opuesto al cursor si ya había selección.
            int anchor = TextBody.SelectionLength > 0 && TextBody.CaretIndex == TextBody.SelectionStart
                ? TextBody.SelectionStart + TextBody.SelectionLength
                : TextBody.SelectionStart;
            TextBody.Select(Math.Min(anchor, index), Math.Abs(anchor - index));
        }
        else
        {
            TextBody.Select(index, 0);
        }
        return true;
    }

    /// <summary>Resalta la casilla bajo un punto (ver <see cref="FindCheckboxZoneAt"/>) y cambia el
    /// cursor a una mano, para que se note que es clicable — antes solo se veía el cursor de texto
    /// normal, indistinguible de pasar por cualquier otra parte de la nota. Recibe el punto en vez
    /// de leerlo de un evento de ratón porque también se llama cuando el texto cambia sin que el
    /// ratón se haya movido (ver el <c>TextChanged</c> del constructor).</summary>
    private void UpdateCheckboxHover(Point position)
    {
        var zone = FindCheckboxZoneAt(position);
        if (zone is { } z)
        {
            TaskHoverHighlight.Visibility = Visibility.Visible;
            Canvas.SetLeft(TaskHoverHighlight, z.VisualRect.Left);
            Canvas.SetTop(TaskHoverHighlight, z.VisualRect.Top);
            TaskHoverHighlight.Width = z.VisualRect.Width;
            TaskHoverHighlight.Height = z.VisualRect.Height;
            TextBody.Cursor = Cursors.Hand;
        }
        else
        {
            TaskHoverHighlight.Visibility = Visibility.Collapsed;
            // With Ctrl held, a link under the pointer shows the hand: that is the hint that Ctrl+click opens it.
            var hoveredLink = Keyboard.Modifiers == ModifierKeys.Control ? LinkUriAt(position) : null;
            TextBody.Cursor = hoveredLink is not null ? Cursors.Hand : Cursors.IBeam;
            ShowLinkHost(hoveredLink);
        }
    }

    /// <summary>
    /// While Ctrl is held over a link, a tooltip names the site it opens. A Markdown link can show one thing and go to another
    /// ([bank.com](https://elsewhere.example)), so the destination is said before the click, not after.
    /// </summary>
    private void ShowLinkHost(Uri? link)
    {
        string? hint = link is null ? null : Strings.OpenLinkHostHint(link.Host);
        if (Equals(TextBody.ToolTip, hint)) return;
        TextBody.ToolTip = hint;
        if (hint is not null) ToolTipService.SetInitialShowDelay(TextBody, 150);
    }

    private void OnBodyMouseMove(object sender, MouseEventArgs e)
    {
        var position = e.GetPosition(TextBody);
        if (_dragFromLine >= 0)
        {
            UpdateTaskDrag(position);
            return;
        }
        UpdateCheckboxHover(position);
        ShowGripAt(position);
    }

    /// <summary>
    /// Se llama tras cualquier cambio de texto (ver el <c>TextChanged</c> del constructor), pero
    /// solo para corregir o esconder un resaltado que YA estaba visible — nunca para encenderlo de
    /// la nada. Sin esta distinción, convertir una línea en tarea con Ctrl+L (o cualquier otro
    /// cambio por teclado) podía hacer aparecer el resaltado de golpe si el ratón, quieto en
    /// cualquier sitio, resultaba estar sobre la casilla recién creada — pareciendo una casilla ya
    /// "seleccionada" sin que nadie la hubiera tocado con el ratón (reportado por el usuario,
    /// 2026-09-11). Solo un movimiento real del ratón (<see cref="OnBodyMouseMove"/>) puede pasar el
    /// resaltado de oculto a visible; un cambio de texto únicamente puede apagarlo o recolocarlo si
    /// ya estaba encendido.
    /// </summary>
    private void RefreshCheckboxHoverAfterTextChange()
    {
        if (TaskHoverHighlight.Visibility != Visibility.Visible) return;
        UpdateCheckboxHover(Mouse.GetPosition(TextBody));
    }

    // --- Reordering tasks by dragging their grip (the same gesture as on Android; Alt+Up / Alt+Down still work) -----------------------
    //
    // The grip sits in the left margin of a task line, where a click used to just place the caret. It is drawn only for the task under the
    // pointer, so a list does not wear a column of handles. The drag works in lines of the text (LineMovement.MoveTo) and measures a line as
    // all the visual lines it wraps into, so a long task is carried whole and the drop line goes before or after the whole line under the
    // pointer, never in the middle of a wrapped task.

    // Right edge of the grip's hit zone: the same as the right edge of its hover pill (3.5 + 16), so the cross cursor appears exactly
    // while the pointer is over the pill. The checkbox starts at the 20 px padding, so it stays clickable.
    private const double GripZoneRight = 19.5;
    private int _dragFromLine = -1;
    private int _dragTargetLine = -1;
    private Point _dragStart;
    private bool _dragMoved;

    /// <summary>The line (from 0) at height <paramref name="y"/>, with its top and bottom (all the visual lines it wraps into) and whether it is a task.</summary>
    private bool TryGetLineAt(double y, out int line, out double top, out double bottom, out bool isTask)
    {
        line = 0; top = bottom = 0; isTask = false;
        var text = TextBody.Text;
        int index = TextBody.GetCharacterIndexFromPoint(new Point(GripZoneRight + 40, y), snapToText: true);
        if (index < 0) return false;
        index = Math.Min(index, text.Length);

        for (int i = 0; i < index; i++) if (text[i] == '\n') line++;
        if (!TryMeasureLine(text, line, out top, out bottom)) return false;
        // A bullet ("→ ") carries the grip too, so the whole list can be reordered the same way as the tasks.
        var current = TaskLines.LineContaining(text, index);
        isTask = TaskLines.GlyphIndex(current) >= 0 || BulletLines.GlyphIndex(current) >= 0;
        return true;
    }

    /// <summary>Top and bottom of line <paramref name="line"/> across all the visual lines it wraps into.</summary>
    private bool TryMeasureLine(string text, int line, out double top, out double bottom)
    {
        top = bottom = 0;
        int start = LineIndexStart(text, line);
        int lf = text.IndexOf('\n', start);
        int end = lf < 0 ? text.Length : lf;
        if (end > start && text[end - 1] == '\r') end--;
        var first = TextBody.GetRectFromCharacterIndex(start);
        var last = end > start ? TextBody.GetRectFromCharacterIndex(end - 1) : first;
        if (first.IsEmpty || last.IsEmpty) return false;
        top = first.Top;
        bottom = Math.Max(last.Bottom, first.Bottom);
        return true;
    }

    private static int LineIndexStart(string text, int line)
    {
        int start = 0;
        for (int i = 0; i < line; i++)
        {
            int lf = text.IndexOf('\n', start);
            if (lf < 0) break;
            start = lf + 1;
        }
        return start;
    }

    private void HideGrip() => TaskGrip.Visibility = TaskGripHover.Visibility = Visibility.Collapsed;

    /// <summary>Top and bottom, in the coordinates of the text box, of the band where its text is actually visible (inside its padding and border).</summary>
    private (double Top, double Bottom) VisibleBodyBand()
    {
        if (TextBody.Template?.FindName("PART_ContentHost", TextBody) is FrameworkElement host && host.IsVisible)
        {
            double top = host.TranslatePoint(new Point(0, 0), TextBody).Y;
            return (top, top + host.ActualHeight);
        }
        return (0, TextBody.ActualHeight);
    }

    private void ShowGripAt(Point position)
    {
        if (_dragFromLine >= 0) return;
        bool inMargin = position.X >= 0 && position.X <= GripZoneRight;
        // The grip follows the task line under the pointer wherever along the line it is (not only near the margin), so it is found
        // by simply moving over the list; it is stronger, with a pill behind it, once the pointer is on it.
        if (TryGetLineAt(position.Y, out int line, out var top, out _, out var isTask) && isTask)
        {
            var firstLine = TextBody.GetRectFromCharacterIndex(LineIndexStart(TextBody.Text, line));
            double lineHeight = firstLine.IsEmpty ? 18 : firstLine.Height;
            // Centred in the margin: measured, the dots then sit 8 px from the edge of the note and 8 px from the checkbox.
            // Vertically it is centred on the ink of the checkbox of the first visual line, not on the line: the box hangs from the baseline
            // of the note font (TaskBoxMetrics), so this holds for any font. The share of the line height used before (0.565 / 0.552) was
            // measured with the system font and left the grip up to 3 px low with others; it stays as the fallback for a font without metrics.
            double fromTop = TaskBoxMetrics.CentreFromLineTop(TextBody.FontFamily.Baseline * TextBody.FontSize, TextBody.FontSize, ThemeManager.LargeCheckboxes);
            double centre = top + (double.IsNaN(fromTop) ? lineHeight * (ThemeManager.LargeCheckboxes ? 0.552 : 0.565) : fromTop);
            // A line scrolled partly or wholly out of the body has its checkbox out of sight, and the grip (drawn on a canvas that does not clip
            // to the text box) would float over the edge of the note: only a grip whose pill fits inside the visible band is drawn.
            var (visibleTop, visibleBottom) = VisibleBodyBand();
            if (centre - 10 < visibleTop || centre + 10 > visibleBottom) { HideGrip(); return; }
            // The dots are 7.4 x 12.2 and the pill 16 x 20: both are placed from their own centre so they share it exactly.
            Canvas.SetLeft(TaskGrip, 11.5 - 3.7);
            Canvas.SetTop(TaskGrip, centre - 6.1);
            Canvas.SetLeft(TaskGripHover, 3.5);
            Canvas.SetTop(TaskGripHover, centre - 10);
            TaskGrip.Visibility = Visibility.Visible;
            TaskGrip.Opacity = inMargin ? 0.95 : 0.5;
            TaskGripHover.Visibility = inMargin ? Visibility.Visible : Visibility.Collapsed;
            if (inMargin) TextBody.Cursor = Cursors.SizeAll;
        }
        else
        {
            HideGrip();
        }
    }

    /// <summary>Starts a drag if the press is on the grip of a task or bullet line. True when it took the press.</summary>
    private bool TryBeginTaskDrag(Point position)
    {
        if (position.X < 0 || position.X > GripZoneRight) return false;
        if (!TryGetLineAt(position.Y, out int line, out _, out _, out bool isTask) || !isTask) return false;

        _dragFromLine = line;
        _dragTargetLine = line;
        _dragStart = position;
        _dragMoved = false;
        TextBody.CaptureMouse();
        TextBody.Cursor = Cursors.SizeAll;
        return true;
    }

    private void UpdateTaskDrag(Point position)
    {
        if (_dragFromLine < 0) return;
        if (!_dragMoved && (position - _dragStart).Length < 4) return;
        _dragMoved = true;

        double clampedY = Math.Clamp(position.Y, 0, Math.Max(0, TextBody.ViewportHeight - 1));
        if (!TryGetLineAt(clampedY, out int target, out var targetTop, out var targetBottom, out _)) return;
        _dragTargetLine = target;

        if (TryMeasureLine(TextBody.Text, _dragFromLine, out var fromTop, out var fromBottom))
        {
            Canvas.SetLeft(TaskDragSource, 0);
            Canvas.SetTop(TaskDragSource, fromTop);
            TaskDragSource.Width = TextBody.ActualWidth;
            TaskDragSource.Height = fromBottom - fromTop;
            TaskDragSource.Visibility = Visibility.Visible;
        }

        // Before the line when going up, after it when going down: where the task will really end up.
        // The text sits a little low in its line box (the extra leading goes above it), so the boundary between two boxes is closer to the line
        // above than to the one below: nudged down by a fraction of the font size so the gap looks the same on both sides (measured at 14 px:
        // 2 px above and 4 px below before, 3 and 3 now; it scales with the text size).
        double lineY = (target >= _dragFromLine ? targetBottom : targetTop) + TextBody.FontSize * 0.075;
        Canvas.SetLeft(TaskDropLine, 0);
        Canvas.SetTop(TaskDropLine, lineY - 1.5);
        TaskDropLine.Width = TextBody.ActualWidth;
        TaskDropLine.Visibility = Visibility.Visible;
        Canvas.SetLeft(TaskDropDot, 0);
        Canvas.SetTop(TaskDropDot, lineY - 4.5);
        TaskDropDot.Visibility = Visibility.Visible;
    }

    private void EndTaskDrag(bool drop)
    {
        if (_dragFromLine < 0) return;
        int from = _dragFromLine, target = _dragTargetLine;
        bool moved = _dragMoved;
        _dragFromLine = _dragTargetLine = -1;
        _dragMoved = false;
        TaskDragSource.Visibility = TaskDropLine.Visibility = TaskDropDot.Visibility = Visibility.Collapsed;
        HideGrip();
        if (TextBody.IsMouseCaptured) TextBody.ReleaseMouseCapture();
        TextBody.Cursor = Cursors.IBeam;
        if (!drop || !moved) return;

        if (LineMovement.MoveTo(TextBody.Text, from, target) is { } result)
        {
            double offset = TextBody.VerticalOffset;
            ReplaceBody(result.Text, result.Caret);
            TextBody.Focus();
            TextBody.ScrollToVerticalOffset(offset);
            _coordinator.PlaySound(SoundEvent.TaskChecked);
        }
    }

    private void OnBodyMouseLeave(object sender, MouseEventArgs e)
    {
        if (_dragFromLine < 0) HideGrip();
        TaskHoverHighlight.Visibility = Visibility.Collapsed;
        TextBody.Cursor = Cursors.IBeam;
    }

    /// <summary>
    /// Guarda o borra cuándo se marcó esta línea concreta como hecha (ver
    /// <see cref="Aldune.Core.TaskCompletion"/>). El hash se calcula sobre el texto sin el glifo, así que
    /// desmarcar y volver a marcar la misma tarea más tarde reinicia el reloj en vez de arrastrar el
    /// momento en que se marcó la primera vez. Se apunta aunque el borrado automático esté apagado: si
    /// no, al encenderlo contaba una marca vieja de antes de apagarlo (una tarea recién vuelta a marcar
    /// se borraba en el acto).
    /// </summary>
    private void RecordTaskToggle(string afterText, int glyphIndex)
    {
        var line = TaskLines.LineContaining(afterText, glyphIndex);
        var hash = TaskCompletion.HashLine(line);
        bool nowChecked = afterText[glyphIndex] == TaskLines.Checked || afterText[glyphIndex] == TaskLines.CheckedAlternate;

        if (nowChecked) _repository.RecordTaskCompletion(_note.Id, hash, DateTimeOffset.UtcNow);
        else _repository.ClearTaskCompletion(_note.Id, hash);
    }

    /// <summary>
    /// Borra del cuerpo las tareas marcadas cuyo plazo ya venció (ver <see cref="Aldune.Core.TaskCompletion"/>).
    /// Solo opera sobre <c>TextBody</c>, no sobre el texto completo de la nota: igual que Ctrl+L o el
    /// clic en la casilla, las tareas solo importan en el cuerpo — el título casi nunca lo es.
    ///
    /// No borra mientras se está escribiendo (<see cref="TypingGrace"/>), ni antes de la primera sync
    /// si está activa (<see cref="AppCoordinator.TaskPruningAllowed"/>). Al borrar, el cursor y la
    /// selección se trasladan al texto nuevo en vez de quedarse en el mismo índice.
    /// </summary>
    private void PruneExpiredTasks()
    {
        if (IsLinked) return;   // no se borran líneas del archivo solas (spec, decisión 4)
        // The rule of the note: its own delay (policy 3) wins over the device switch, «stay» / «to the end» never delete, and «as in my settings» follows this device.
        var (policy, noteMinutes) = CurrentCompletedRule();
        if (CompletedTasksPolicyRules.DeleteDelay(policy, noteMinutes, _settings is null ? null : CompletedTasksPolicyRules.DeviceDelay(_settings)) is not { } delay) return;
        if (!_coordinator.TaskPruningAllowed) return;
        if (TextBody.IsKeyboardFocusWithin && DateTime.UtcNow - _lastBodyKeyAt < TypingGrace) return;

        var now = DateTimeOffset.UtcNow;
        var result = TaskCompletion.Prune(TextBody.Text, _repository.GetTaskCompletions(_note.Id), now, delay);
        foreach (var hash in result.HashesToClear) _repository.ClearTaskCompletion(_note.Id, hash);
        foreach (var hash in result.HashesToStart) _repository.RecordTaskCompletion(_note.Id, hash, now);

        if (result.Changed)
        {
            // Same rule as the sweep of closed notes: what the automatic deletion removes is kept in the version history first, ignoring the gap
            // between automatic versions. (Anything typed and not yet saved is not in the store; the deletion is skipped while typing, see TypingGrace.)
            _repository.RecordVersion(_note.Id, force: true);
            ApplyEdit(result.Edit);
        }
    }

    /// <summary>Sustituye el cuerpo por un cambio hecho por la app (no tecleado), llevando el cursor y la
    /// selección al mismo texto en su nueva posición. Pasa por <c>Text</c>, que WPF guarda en el
    /// historial: Ctrl+Z lo deshace como cualquier otra edición.</summary>
    private void ApplyEdit(TextEdit edit)
    {
        if (!edit.Changed) return;
        int start = edit.MapIndex(TextBody.SelectionStart);
        int end = edit.MapIndex(TextBody.SelectionStart + TextBody.SelectionLength);
        TextBody.Text = edit.Text;
        TextBody.Select(start, Math.Max(0, end - start));
    }

    /// <summary>El asa de la cabecera es un elemento normal (no zona de "caption" de WindowChrome) para
    /// que el cursor pueda cambiar a mano encima — así que el arrastre en sí hay que dispararlo aquí,
    /// en vez de dejar que WindowChrome lo maneje solo como con el resto de la cabecera.</summary>
    private void OnGripMouseDown(object sender, MouseButtonEventArgs e)
    {
        // El asa es un elemento normal y no la «caption» de WindowChrome, así que el doble clic de maximizar no llega solo.
        if (e.ClickCount == 2)
        {
            e.Handled = true;
            ToggleMaximized();
            return;
        }

        if (e.LeftButton == MouseButtonState.Pressed)
        {
            StopLayoutPositionAnimation();
            // El arrastre es del usuario: si venía de una recolocación del coordinador, esta deja de
            // mandar (ver _isLayoutMove).
            _isLayoutMove = false;
            // El aviso a AppCoordinator de que esto es un movimiento manual vive en OnLocationChanged
            // (ve también el arrastre por la cabecera normal, no solo el asa) — no hace falta
            // duplicarlo aquí.
            try
            {
                DragMove();
            }
            finally
            {
                // Durante DragMove no se limita la posición, para que la nota pueda cruzar el
                // borde entre monitores. Al soltarla se recalculan el monitor propietario, los
                // límites de tamaño y la posición visible, y se guarda el nuevo monitor.
                OnLocationChanged();
                _coordinator.RaiseDocksAboveNotes();
            }
        }
    }

    /// <summary>
    /// El cuadro del título ocupa todo el ancho de la cabecera (así un clic en cualquier punto pone el cursor), y por eso el doble clic
    /// de maximizar solo funcionaba en los márgenes. Ahora, un doble clic más allá del final del texto maximiza; sobre las letras
    /// sigue seleccionando la palabra.
    /// </summary>
    private void OnTitleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2 || e.ChangedButton != MouseButton.Left) return;

        double textEnd = TitleBox.Text.Length == 0 ? 0 : TitleBox.GetRectFromCharacterIndex(TitleBox.Text.Length).Right;
        if (e.GetPosition(TitleBox).X <= textEnd + 6) return;

        e.Handled = true;
        ToggleMaximized();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => CloseWithSound();

    /// <summary>Cerrar por gesto del usuario (botón o Esc). Archivar, borrar o los cierres en bloque de la app no
    /// pasan por aquí: ya suenan a su manera o no deben sonar una vez por nota.</summary>
    private void CloseWithSound()
    {
        _coordinator.PlaySound(SoundEvent.NoteClosed);
        Close();
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e) =>
        ToggleMaximized();

    private void ToggleMaximized()
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
            ConstrainToCurrentMonitor(fitContent: !_hasManualSize);
            return;
        }

        // El tope de ajuste automático protege el tamaño normal de una nota, pero no debe impedir
        // que el usuario elija ocupar toda la pantalla de forma explícita.
        MaxHeight = double.PositiveInfinity;
        MaxWidth = double.PositiveInfinity;
        WindowState = WindowState.Maximized;
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (MaximizeGlyph is not null)
        {
            if (WindowState == WindowState.Maximized)
            {
                MaxHeight = double.PositiveInfinity;
                MaxWidth = double.PositiveInfinity;
            }
            MaximizeGlyph.IsRestore = WindowState == WindowState.Maximized;
        }
        if (MaximizeButton is not null)
        {
            MaximizeButton.ToolTip = WindowState == WindowState.Maximized
                ? Strings.RestoreWindowTooltip
                : Strings.MaximizeWindowTooltip;
        }

        // Minimizar es sacar la nota de la mesa: el dock vuelve a enseñar su pestaña mientras esté
        // minimizada (ver EdgeDockWindow.RefreshOpenState), así que hay que repintarlo en los dos
        // sentidos — al minimizar y al volver.
        if (WindowState == WindowState.Minimized || _windowStateBefore == WindowState.Minimized)
        {
            _coordinator.RefreshAll();
        }

        _windowStateBefore = WindowState;
    }

    /// <summary>
    /// While the title is not being edited and is wider than its box, the box's glyphs go transparent and <see cref="TrimmedTitle"/> draws the same
    /// text ending in an ellipsis; in every other case the box shows its own text as before.
    /// </summary>
    private void UpdateTrimmedTitle()
    {
        bool overflows = TitleBox.Text.Length > 0 && TitleBox.ExtentWidth > TitleBox.ViewportWidth + 0.5;
        bool show = overflows && !TitleBox.IsKeyboardFocusWithin;
        _trimmedTitle.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        var wanted = show ? Brushes.Transparent : _titleInk;
        if (!ReferenceEquals(TitleBox.Foreground, wanted)) TitleBox.Foreground = wanted;
        if (show) _trimmedTitle.Refresh();
    }

    /// <summary>
    /// Opens the actions menu where it fits. It sits under the "..." button; on a short screen (or with the note low on it) it does not fit there, so
    /// its height is capped to the room below and the list scrolls (never flips upwards, so it always opens in the same place). Before this the menu
    /// simply ran off the bottom of the screen and its last entries could not be reached.
    /// </summary>
    private void FitActionsMenu()
    {
        ActionsScroll.MaxHeight = double.PositiveInfinity;
        ActionsPopup.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        ActionsMenuRoot.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double need = ActionsMenuRoot.DesiredSize.Height;

        var topLeft = MenuButton.PointToScreen(new Point(0, 0));
        var bottomRight = MenuButton.PointToScreen(new Point(MenuButton.ActualWidth, MenuButton.ActualHeight));
        var centre = new Point((topLeft.X + bottomRight.X) / 2, (topLeft.Y + bottomRight.Y) / 2);
        foreach (var monitor in MonitorEnumerator.EnumerateMonitors())
        {
            double scale = monitor.DpiScale > 0 ? monitor.DpiScale : 1.0;
            var area = monitor.WorkArea;   // in DIPs: back to pixels to compare with the screen position
            double left = area.X * scale, top = area.Y * scale, right = left + area.Width * scale, bottom = top + area.Height * scale;
            if (centre.X < left || centre.X >= right || centre.Y < top || centre.Y >= bottom) continue;

            double below = (bottom - bottomRight.Y) / scale;
            if (need <= below) return;

            // Vertically the menu never flips to the other side of the button (it would open in a different place each time): it stays below and
            // scrolls. Only horizontally does it move to the side with room (the popup does that by itself).
            double chrome = need - ((FrameworkElement)ActionsScroll.Content).DesiredSize.Height;
            ActionsScroll.MaxHeight = Math.Max(160, below - chrome);
            return;
        }
    }

    private void OnMenuClick(object sender, RoutedEventArgs e)
    {
        // El descarte de StaysOpen=False ocurre en el mouse-down, antes de este Click: si ese
        // descarte lo provocó el propio disparador, este clic es el que cierra, no hay que abrir.
        if (_menuToggle is not null && _menuToggle.ShouldConsumeOpen())
        {
            ActionsPopup.IsOpen = false;
            e.Handled = true;
            return;
        }

        PopulateColorSwatches();
        UpdateColorNotice();
        var listActions = TaskLists.HasChecked(TextBody.Text) ? Visibility.Visible : Visibility.Collapsed;
        UncheckAllButton.Visibility = listActions;
        RemoveCheckedButton.Visibility = listActions;
        UpdateLinkedMenu();
        UpdateDoneTasksPolicyButton();
        ShowMoreActions(false);
        FitActionsMenu();
        ActionsPopup.IsOpen = true;
    }

    private void ShowMoreActions(bool show)
    {
        MorePanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        MoreButton.Content = $"{Strings.SyncMore}  {(show ? "▴" : "▾")}";
    }

    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        bool show = MorePanel.Visibility != Visibility.Visible;
        ShowMoreActions(show);
        FitActionsMenu();
        if (show) MorePanel.BringIntoView();
    }

    // Las entradas de nota vinculada solo existen para ella; "Guardar como archivo vinculado…" solo para una
    // normal sin proteger (una protegida no se vincula: el archivo estaría en claro, spec decisión 7).
    private void UpdateLinkedMenu()
    {
        bool linked = IsLinked;
        var visible = linked ? Visibility.Visible : Visibility.Collapsed;
        LinkedSyncButton.Visibility = OpenInEditorButton.Visibility = ShowInExplorerButton.Visibility =
            CopyPathButton.Visibility = ConvertToNormalButton.Visibility = visible;
        bool canSaveAs = !linked && !_note.IsProtected;
        SaveAsLinkedButton.Visibility = canSaveAs ? Visibility.Visible : Visibility.Collapsed;
        // Same rule as quick find: a protected note is never put on a clipboard that history tools read.
        CopyTextButton.Visibility = _note.IsProtected ? Visibility.Collapsed : Visibility.Visible;
        LinkedSeparator.Visibility = linked || canSaveAs ? Visibility.Visible : Visibility.Collapsed;
        if (linked) UpdateLinkedSyncButton();
    }

    private void UpdateLinkedSyncButton()
    {
        bool on = _repository.GetFileLink(_note.Id)?.SyncEnabled == true;
        LinkedSyncButton.Content = (on ? "✓ " : "    ") + Strings.LinkedSyncThisNote;
    }

    private void OnLinkedSyncClick(object sender, RoutedEventArgs e)
    {
        bool enabled = _repository.GetFileLink(_note.Id)?.SyncEnabled != true;
        _coordinator.LinkedFiles.SetSync(_note.Id, enabled);
        UpdateLinkedSyncButton();
        UpdateSyncSignal();
    }

    private void OnOpenInEditorClick(object sender, RoutedEventArgs e)
    {
        ActionsPopup.IsOpen = false;
        if (LinkedNoteDisplay.PathOf(_note.Id) is { } path) LinkedFileActions.OpenInEditor(path);
    }

    private void OnCopyPathClick(object sender, RoutedEventArgs e)
    {
        ActionsPopup.IsOpen = false;
        if (LinkedNoteDisplay.PathOf(_note.Id) is { } path) LinkedFileActions.CopyPath(path);
    }

    private void OnShowInExplorerClick(object sender, RoutedEventArgs e)
    {
        ActionsPopup.IsOpen = false;
        if (LinkedNoteDisplay.PathOf(_note.Id) is { } path) LinkedFileActions.ShowInExplorer(path);
    }

    private void OnConvertToNormalClick(object sender, RoutedEventArgs e)
    {
        ActionsPopup.IsOpen = false;
        _coordinator.ConvertLinkedToNormal(_note.Id, this);
    }

    private void OnSaveAsLinkedClick(object sender, RoutedEventArgs e)
    {
        ActionsPopup.IsOpen = false;
        _coordinator.SaveNoteAsLinkedFile(_note.Id, this);
    }

    /// <summary>Desmarca todas las tareas: volver a empezar una lista que se repite. Se puede deshacer
    /// con Ctrl+Z, igual que cualquier edición.</summary>
    private void OnUncheckAllClick(object sender, RoutedEventArgs e)
    {
        ForgetCheckedTasks();
        ApplyEdit(TaskLists.UncheckAll(TextBody.Text));
        ActionsPopup.IsOpen = false;
        TextBody.Focus();
    }

    /// <summary>Quita ya las tareas hechas, sin esperar al borrado automático (o sin tenerlo activado).
    /// Se puede deshacer con Ctrl+Z mientras la nota siga abierta.</summary>
    private void OnRemoveCheckedClick(object sender, RoutedEventArgs e)
    {
        ForgetCheckedTasks();
        ApplyEdit(TaskLists.RemoveChecked(TextBody.Text));
        ActionsPopup.IsOpen = false;
        TextBody.Focus();
    }

    /// <summary>Las tareas hechas van a dejar de estarlo: su reloj del borrado automático ya no vale.</summary>
    private void ForgetCheckedTasks()
    {
        foreach (var raw in TextBody.Text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (TaskLines.IsChecked(line)) _repository.ClearTaskCompletion(_note.Id, TaskCompletion.HashLine(line));
        }
    }

    /// <summary>La franja "Todo hecho" se ve cuando todas las tareas están hechas (no en la papelera ni
    /// en el archivo: ahí archivar no pinta nada). Cambia el alto de la nota, así que se reajusta.</summary>
    private void UpdateAllDoneBar()
    {
        var visibility = _note.State == NoteState.Active && TaskLists.IsAllDone(TextBody.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (AllDoneBar.Visibility == visibility) return;
        AllDoneBar.Visibility = visibility;
        UpdateSyncSignal();
        UpdateLayout();
        FitHeightToContent();
    }

    /// <summary>Una lista pegada con la sintaxis de tareas de Markdown (<c>- [ ]</c>, la que exporta la
    /// propia app) entra ya con casillas.</summary>
    private void OnBodyPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetData(DataFormats.UnicodeText) is not string pasted) return;
        var converted = ListPrefix.AdaptPaste(TextBody.Text, TextBody.SelectionStart, TaskLists.ConvertMarkdownTasks(pasted));
        if (converted == pasted) return;

        var data = new DataObject();
        data.SetData(DataFormats.UnicodeText, converted);
        e.DataObject = data;
    }

    /// <summary>Lo mismo que Ctrl+L, para quien no conoce el atajo (que es casi todo el mundo).</summary>
    private void OnTaskClick(object sender, RoutedEventArgs e)
    {
        var (text, caret) = TaskLines.ToggleTaskLineAt(TextBody.Text, TextBody.CaretIndex);
        ReplaceBody(text, caret);
        ActionsPopup.IsOpen = false;
        TextBody.Focus();
    }

    /// <summary>Lo mismo que Ctrl+Shift+L, para quien no conoce el atajo.</summary>
    private void OnBulletClick(object sender, RoutedEventArgs e)
    {
        var (text, caret) = BulletLines.ToggleBulletLineAt(TextBody.Text, TextBody.CaretIndex);
        ReplaceBody(text, caret);
        ActionsPopup.IsOpen = false;
        TextBody.Focus();
    }

    /// <summary>Devuelve la nota a su sitio junto al dock, el mismo que le tocaría en la "Cascada junto al
    /// dock": para recogerla después de haberla arrastrado lejos, sin tocar las demás.</summary>
    private void OnReturnToDockClick(object sender, RoutedEventArgs e)
    {
        ActionsPopup.IsOpen = false;
        _coordinator.ReturnNoteToDock(this, _note.Id);
    }

    /// <summary>Devuelve la ventana al tamaño inicial con el que se creó, sin autoagrandarla en ese
    /// mismo clic. El ajuste automático queda reactivado para los siguientes cambios de texto.</summary>
    private void OnRestoreSizeClick(object sender, RoutedEventArgs e)
    {
        RestoreDefaultSize();
        ActionsPopup.IsOpen = false;
    }

    /// <summary>Back to the size the window was born with (also used by "restore size and position of all notes").</summary>
    internal void RestoreDefaultSize()
    {
        _hasManualSize = false;

        _isAutoResizing = true;
        Width = _initialWidth;
        Height = _initialHeight;
        _isAutoResizing = false;

        // Al volver al tamaño original el contenido puede dejar de caber. Medimos con la barra
        // oculta para no contar su propio ancho y la mostramos solo si el desbordamiento es real.
        TextBody.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        TextBody.UpdateLayout();
        TextBody.VerticalScrollBarVisibility = TextBody.ExtentHeight > TextBody.ViewportHeight + 0.5
            ? ScrollBarVisibility.Auto
            : ScrollBarVisibility.Hidden;
    }

    /// <summary>
    /// Quita o devuelve el "siempre encima" de esta nota.
    ///
    /// Toda nota nace fijada, que es lo que se espera de un post-it. Lo que el usuario suelta se recuerda por
    /// nota (tabla NoteUnpinned, local y aparte de Note: no viaja por la sync ni cuenta como edición), así que
    /// al reabrirla o reiniciar sigue como la dejó.
    /// </summary>
    private void OnPinClick(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        _repository.SetUnpinned(_note.Id, !Topmost);
        UpdatePinButton();
        ActionsPopup.IsOpen = false;
    }

    /// <summary>
    /// El botón dice qué está pasando ahora, no qué hará al pulsarlo, y debajo se explica en una
    /// línea: "siempre encima" a secas no dice nada a quien no conoce el concepto — el usuario
    /// preguntó literalmente qué hacía.
    /// </summary>
    private void UpdatePinButton()
    {
        PinButton.Content = Topmost ? Strings.PinnedOn : Strings.PinnedOff;
        PinHint.Text = Topmost ? Strings.PinnedOnHint : Strings.PinnedOffHint;
    }

    /// <summary>
    /// «Fijar arriba en la lista»: la nota va la primera del dock y del gestor, y el hecho viaja por la sync. Es otra cosa que
    /// «Siempre encima» (<see cref="OnPinClick"/>, local): por eso el texto nunca dice solo «fijar».
    /// </summary>
    private void OnPinToTopClick(object sender, RoutedEventArgs e)
    {
        // Antes de escribir, por si lo que se teclea aún no se ha guardado: el guardado reescribe la fila entera.
        Flush();
        _note.IsPinnedToTop = !_note.IsPinnedToTop;
        _repository.SetPinnedToTop(_note.Id, _note.IsPinnedToTop);
        UpdatePinToTopButton();
        ActionsPopup.IsOpen = false;
        _coordinator.RefreshAll();
    }

    /// <summary>
    /// Opens the dialog of the note's done-task rule (as in my settings / stay / to the bottom / delete after its own delay). The menu closes first: a dialog over an open
    /// menu would leave it hanging. See <see cref="CompletedTasksPolicy"/>.
    /// </summary>
    private void OnDoneTasksPolicyClick(object sender, RoutedEventArgs e)
    {
        Flush();
        ActionsPopup.IsOpen = false;
        var (policy, minutes) = CurrentCompletedRule();
        if (DoneTasksRuleWindow.Show(this, policy, minutes, _settings) is not { } rule) return;
        _note.CompletedTasks = rule.Policy;
        _note.CompletedTasksDelayMinutes = rule.Minutes;
        _repository.SetCompletedTasksPolicy(_note.Id, rule.Policy, rule.Minutes);
        UpdateDoneTasksPolicyButton();
        _coordinator.RefreshAll();
    }

    /// <summary>Abre el historial de versiones. Antes se guarda lo tecleado, para que la última edición ya cuente como texto actual.</summary>
    private void OnHistoryClick(object sender, RoutedEventArgs e)
    {
        ActionsPopup.IsOpen = false;
        if (_versionHistoryWindow is { } existing)
        {
            existing.Activate();
            return;
        }

        Flush();
        VersionHistoryWindow history;
        if (_note.IsProtected)
        {
            if (_protectionPassword is not { } password || _baseProtected is not { } expected) return;
            var versions = _repository.GetProtectedVersions(_note.Id, password, expected);
            if (versions.Count == 0 && !HasCurrentProtectedContent(expected))
            {
                ShowProtectedHistoryChanged();
                return;
            }
            history = new VersionHistoryWindow(OtherThanCurrent(versions), this, version => RestoreProtectedVersion(version, expected));
        }
        else
        {
            history = new VersionHistoryWindow(OtherThanCurrent(_repository.GetVersions(_note.Id)), this, version =>
            {
                if (!_repository.RestoreVersion(_note.Id, version.Id)) return;
                ReloadFromRepository();
                _coordinator.RefreshAll();
            });
        }

        _versionHistoryWindow = history;
        history.Closed += (_, _) => _versionHistoryWindow = null;
        if (_note.IsProtected) history.ShowDialog();
        else history.Show();
    }

    private void RestoreProtectedVersion(NoteVersion version, ProtectedNoteContent expected)
    {
        if (_protectionPassword is not { } password) return;
        var result = _repository.RestoreProtectedVersion(_note.Id, version.Id, password, expected);
        if (!result.Saved)
        {
            ShowProtectedHistoryChanged();
            return;
        }
        _baseProtected = result.Content;
        _note.ProtectedContent = result.Content;
        ShowReloadedText(version.Text);
        UpdateSyncSignal();
        _coordinator.NoteSaved();
        _coordinator.RefreshAll();
    }

    private bool HasCurrentProtectedContent(ProtectedNoteContent expected) =>
        _repository.GetById(_note.Id)?.ProtectedContent is { } stored && NotesRepository.SameProtectedContent(stored, expected);

    // Closing a note saves a version, so the newest one is usually the text already on screen: nothing to go back to.
    private IReadOnlyList<NoteVersion> OtherThanCurrent(IEnumerable<NoteVersion> versions) =>
        versions.Where(version => version.Text != TextBody.Text).ToList();

    private void ShowProtectedHistoryChanged()
    {
        ReloadProtectedIfChangedBySync();
        AppDialog.Show(this, Strings.ProtectedHistoryChanged, Strings.HistoryTitle,
            MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void UpdateDoneTasksPolicyButton()
    {
        var (policy, minutes) = CurrentCompletedRule();
        DoneTasksPolicyButton.Content = Strings.DoneTasksPolicyLabel(policy, minutes, _settings);
    }

    /// <summary>
    /// The done-tasks policy as stored now. It is chosen per note and travels by sync, so another device can change it while this window stays open;
    /// <see cref="ReloadIfChangedBySync"/> only looks at the text, and a window that kept the old value kept deleting done tasks (auto-delete) in a note
    /// that had been set to «stay in place» elsewhere, and its menu showed the old choice. Every decision about done tasks reads it through here.
    /// </summary>
    private CompletedTasksPolicy CurrentCompletedTasks() => CurrentCompletedRule().Policy;

    /// <summary>The policy and the note's own delay as stored now (the delay only means something with policy 3).</summary>
    private (CompletedTasksPolicy Policy, int Minutes) CurrentCompletedRule()
    {
        if (_repository.GetById(_note.Id) is { } stored)
        {
            _note.CompletedTasks = stored.CompletedTasks;
            _note.CompletedTasksDelayMinutes = stored.CompletedTasksDelayMinutes;
        }
        return (_note.CompletedTasks, _note.CompletedTasksDelayMinutes);
    }

    private void UpdatePinToTopButton() =>
        PinToTopButton.Content = _note.IsPinnedToTop ? Strings.UnpinFromTop : Strings.PinToTop;

    private void OnProtectionClick(object sender, RoutedEventArgs e)
    {
        if (_note.IsProtected)
        {
            Flush();
            if (_protectionPassword is null || !_repository.RemoveProtection(_note.Id, _protectionPassword))
            {
                AppDialog.Show(this, Strings.WrongPassword, Strings.AppName,
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _versionHistoryWindow?.Close();
            _note.IsProtected = false;
            _note.ProtectedContent = null;
            _baseProtected = null;
            _baseText = CurrentText;
            _note.ProtectedTitle = null;
            VisibleNameButton.Visibility = Visibility.Collapsed;
            _note.IsUnlocked = true;
            _protectionPassword = null;
            ProtectionButton.Content = Strings.ProtectNote;
            ActionsPopup.IsOpen = false;
            return;
        }

        var password = PasswordPromptWindow.ShowProtect(this, out var visibleName);
        if (password is null) return;

        try
        {
            _versionHistoryWindow?.Close();
            Flush();
            _note.ProtectedContent = _repository.Protect(_note.Id, password);
            _baseProtected = _note.ProtectedContent;
            if (visibleName is not null) _repository.SetProtectedTitle(_note.Id, visibleName);
            _note.ProtectedTitle = visibleName;
            _note.IsProtected = true;
            VisibleNameButton.Visibility = Visibility.Visible;
            _note.IsUnlocked = true;
            _protectionPassword = password;
            ProtectionButton.Content = Strings.RemoveProtection;
            ActionsPopup.IsOpen = false;
            _coordinator.RefreshAll();
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, Strings.UnexpectedErrorMessage(ex.Message), Strings.UnexpectedErrorTitle,
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnVisibleNameClick(object sender, RoutedEventArgs e)
    {
        if (!_note.IsProtected) return;
        ActionsPopup.IsOpen = false;
        if (!PasswordPromptWindow.ShowVisibleName(this, _note.ProtectedTitle, out var visibleName)) return;
        _repository.SetProtectedTitle(_note.Id, visibleName);
        _note.ProtectedTitle = visibleName;
        _coordinator.RefreshAll();
    }

    private bool IsLinked => _coordinator.IsLinked(_note.Id);

    /// <summary>Guarda ya lo tecleado. Antes de mirar el archivo: así lo escrito cuenta como pendiente y un
    /// cambio externo da conflicto en vez de pisarlo.</summary>
    internal void FlushPending()
    {
        _autosaveTimer.Stop();
        Flush();
    }

    /// <summary>
    /// A sync pass may have brought a newer text for this note (edited on another device). If nothing is waiting to be saved here, the window
    /// shows it; before, the window kept the old text and the next keystroke saved it over the remote edit, which was then lost without a conflict.
    /// With an edit pending nothing is touched (what is being typed is not discarded), and protected notes are left alone (the stored text is encrypted).
    /// </summary>
    internal void ReloadIfChangedBySync()
    {
        if (_note.IsProtected)
        {
            ReloadProtectedIfChangedBySync();
            return;
        }
        if (_hasPendingEdit && _versionHistoryWindow is null) return;
        var fresh = _repository.GetById(_note.Id);
        if (fresh is null || fresh.IsProtected)
            _versionHistoryWindow?.Close();
        if (_hasPendingEdit || fresh is null || fresh.Text == CurrentText) return;
        ReloadFromRepository();
    }

    /// <summary>
    /// The protected counterpart: with no edit pending, a protected content that arrived by sync is decrypted again with the password the window
    /// kept and shown, so the next keystroke is not made on top of the old text. If the password no longer opens it (it was changed elsewhere)
    /// nothing is shown and the next save is refused as stale instead of overwriting it.
    /// </summary>
    private void ReloadProtectedIfChangedBySync()
    {
        if ((_hasPendingEdit && _versionHistoryWindow is null) || _protectionPassword is null || _baseProtected is null) return;
        var stored = _repository.GetById(_note.Id)?.ProtectedContent;
        if (stored is not null && NotesRepository.SameProtectedContent(stored, _baseProtected)) return;
        _versionHistoryWindow?.Close();
        if (_hasPendingEdit || stored is null) return;
        if (!stored.TryUnprotect(_protectionPassword, out var plaintext)) return;
        _baseProtected = stored;
        ShowReloadedText(plaintext);
    }

    /// <summary>The window had pending typing over a stale protected note (or one protected elsewhere): the typed text goes to a new note so it is
    /// never lost, and the window shows what is stored now.</summary>
    private void SaveTypedTextAsCopy(bool protectedCopy)
    {
        var typed = CurrentText;
        var copy = _repository.Create(typed, _note.Color, _note.ScreenOrigin);
        if (protectedCopy && _protectionPassword is not null) _repository.Protect(copy.Id, _protectionPassword);
        _hasPendingEdit = false;
        _autosaveTimer.Stop();
        if (protectedCopy && _repository.GetById(_note.Id) is { IsProtected: true, ProtectedContent: { } stored })
        {
            _baseProtected = stored;
            if (_protectionPassword is not null && stored.TryUnprotect(_protectionPassword, out var plaintext)) ShowReloadedText(plaintext);
        }
        else if (_repository.GetById(_note.Id) is { IsProtected: false } fresh)
        {
            ShowReloadedText(fresh.Text);
        }
        _coordinator.RefreshAll();
        AppDialog.Show(this, protectedCopy ? Strings.ProtectedEditSavedAsCopy : Strings.EditSavedAsCopyBecauseProtected, Strings.AppName,
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>El archivo cambió por fuera y la nota ya tiene su texto: se pone en la ventana sin marcarla
    /// como editada, con el cursor en la misma línea si existe.</summary>
    internal void ReloadFromRepository()
    {
        if (_hasPendingEdit)
        {
            // Se tecleó sobre el texto viejo mientras llegaba la recarga. Ni se descarta lo tecleado ni se deja
            // que luego se escriba encima del archivo nuevo: se guarda y se olvida lo que se sabía del archivo,
            // de modo que la siguiente comprobación lo vea como cambiado con cambios pendientes y dé conflicto
            // (la versión de la ventana a "⚠ Conflicto", el archivo intacto).
            _autosaveTimer.Stop();
            _hasPendingEdit = false;
            var known = _repository.GetFileLink(_note.Id);
            _repository.UpdateFileLinkKnownState(_note.Id, null, null, known?.KnownTextHash);
            _repository.UpdateText(_note.Id, CurrentText);
            _coordinator.RequestLinkedCheck(_note.Id);
            return;
        }
        if (_repository.GetById(_note.Id) is not { } fresh) return;
        ShowReloadedText(fresh.Text);
    }

    /// <summary>Puts <paramref name="text"/> (already stored) in the window without marking it as edited, keeping the caret line and the scroll.</summary>
    private void ShowReloadedText(string text)
    {
        int line = TextBody.GetLineIndexFromCharacterIndex(TextBody.CaretIndex);
        double scroll = TextBody.VerticalOffset;
        var (title, body) = NoteText.Split(text);
        TitleBox.Text = title;
        TextBody.Text = body;
        _note.Text = text;
        _baseText = text;
        // Los TextChanged de arriba marcan "hay cambios": no los hay, lo que se ve es lo guardado.
        _hasPendingEdit = false;
        _autosaveTimer.Stop();
        if (line >= 0 && line < TextBody.LineCount) TextBody.CaretIndex = TextBody.GetCharacterIndexFromLineIndex(line);
        // After the layout of the new text: a text that arrived by sync must not send the reader back to the top.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => TextBody.ScrollToVerticalOffset(scroll)));
    }

    /// <summary>Con <paramref name="path"/>: archivo no disponible, solo lectura. Con null: normal.</summary>
    internal void SetFileUnavailable(string? path)
    {
        bool unavailable = path is not null;
        TextBody.IsReadOnly = TitleBox.IsReadOnly = unavailable;
        // También al convertir en nota normal: el vínculo acaba de desaparecer y Proteger vuelve a valer.
        ProtectionButton.IsEnabled = !IsLinked;
        ProtectionButton.ToolTip = IsLinked ? Strings.LinkedProtectDisabled : null;
        bool wasVisible = UnavailableBar.Visibility == Visibility.Visible;
        UnavailableBar.Visibility = unavailable ? Visibility.Visible : Visibility.Collapsed;
        if (!unavailable)
        {
            if (wasVisible) FitHeightToContent();
            return;
        }
        UnavailableText.Text = Strings.LinkedUnavailable(path!);
        UnavailableRetryButton.Content = Strings.LinkedRetry;
        UnavailableLocateButton.Content = Strings.LinkedLocate;
        UnavailableConvertButton.Content = Strings.LinkedConvert;
        FitHeightToContent();
    }

    private void OnUnavailableRetryClick(object sender, RoutedEventArgs e) => _coordinator.RequestLinkedCheck(_note.Id);

    private void OnUnavailableLocateClick(object sender, RoutedEventArgs e) => _coordinator.LocateLinkedFile(_note.Id, this);

    private void OnUnavailableConvertClick(object sender, RoutedEventArgs e) => _coordinator.ConvertLinkedToNormal(_note.Id, this);

    private void Flush()
    {
        if (!_hasPendingEdit) return;
        if (_note.IsProtected)
        {
            if (_protectionPassword is null) throw new InvalidOperationException("The protected note is locked.");
            // The base is set on open and on protecting; reading the stored content is only a safety net.
            if (_baseProtected is null) _baseProtected = _repository.GetById(_note.Id)?.ProtectedContent;
            var result = _baseProtected is null
                ? throw new InvalidOperationException("The protected note has no content to save over.")
                : _repository.TryUpdateProtectedText(_note.Id, CurrentText, _protectionPassword, _baseProtected);
            if (!result.Saved)
            {
                SaveTypedTextAsCopy(protectedCopy: true);
                return;
            }
            _baseProtected = result.Content;
        }
        else
        {
            if (!_repository.SaveEditedText(_note.Id, CurrentText, _baseText))
            {
                // The note stopped being an unprotected one (another device protected it) between the last read and this write.
                SaveTypedTextAsCopy(protectedCopy: false);
                return;
            }
            _baseText = CurrentText;
            // La nota vinculada se guarda primero en la base de datos (a salvo aunque el disco falle) y luego
            // se pide escribir el archivo, en segundo plano.
            if (IsLinked) _coordinator.RequestLinkedCheck(_note.Id);
        }
        // Only after the save went through: if it throws (database busy, disk full) the edit stays pending and the close handler tries again.
        _hasPendingEdit = false;
        // Recién guardada, la nota ya no coincide con la base de la sync: pasa a pendiente.
        UpdateSyncSignal();
        _coordinator.NoteSaved();
    }

    /// <summary>La señal ▂▄▆█ del pie; el estado se calcula siempre en el coordinador (base, conflictos y
    /// alcance viven en el repositorio), aquí solo se pinta.</summary>
    private void UpdateSyncSignal()
    {
        // Comparte fila y esquina con la franja "Todo hecho": en una nota estrecha se pisarían, y esa
        // franja es pasajera (hasta archivar o desmarcar), así que cede el sitio.
        bool room = AllDoneBar.Visibility != Visibility.Visible;
        var state = _settings?.SyncSignalVisible == true && room
            ? _coordinator.SyncSignalFor(_note.Id)
            : SyncSignalState.Hidden;
        // A saved conflict holds the only copy of the version that lost, so it is shown even when the look hides the signal, and it is the one
        // state that can be clicked (it opens the conflicts window).
        if (room && state != SyncSignalState.Conflict && _coordinator.NoteHasSyncConflict(_note.Id)) state = SyncSignalState.Conflict;
        bool conflict = state == SyncSignalState.Conflict;
        _signalWanted = state != SyncSignalState.Hidden;
        SyncSignalText.Text = $"{NoteSyncSignal.Glyph(state)} {Strings.SyncSignalLabel(state)}";
        ApplySignalVisibility();
        SyncSignalText.IsHitTestVisible = conflict;
        SyncSignalText.Cursor = conflict ? System.Windows.Input.Cursors.Hand : null;
        SyncSignalText.TextDecorations = conflict ? TextDecorations.Underline : null;
        SyncSignalText.ToolTip = conflict ? Strings.SyncConflictNoteTooltip : null;
        SyncSignalText.Opacity = conflict ? 1 : 0.7;
    }

    /// <summary>Height of the empty strip under the text where «Syncing…», the sync signal and the «Open» button are drawn (it was 26 and left them hugging the edge).</summary>
    private const double BodyBottomStrip = 32;

    private bool _signalWanted;

    /// <summary>
    /// The sync signal (right) and the «Open» button (centre) share the bottom strip. On a narrow note they would be drawn over each other: the
    /// button, which is only there while the caret is in a link and can be pressed, wins, and the signal comes back when it goes.
    /// </summary>
    private void ApplySignalVisibility()
    {
        bool collides = false;
        if (_signalWanted && OpenLinkButton.Visibility == Visibility.Visible && SyncSignalText.Parent is FrameworkElement strip && strip.ActualWidth > 0)
        {
            var infinite = new Size(double.PositiveInfinity, double.PositiveInfinity);
            // A collapsed element measures as nothing: Hidden keeps its layout size without drawing it.
            if (SyncSignalText.Visibility == Visibility.Collapsed) SyncSignalText.Visibility = Visibility.Hidden;
            SyncSignalText.Measure(infinite);
            OpenLinkButton.Measure(infinite);
            double buttonRight = (strip.ActualWidth + OpenLinkButton.DesiredSize.Width) / 2;
            double signalLeft = strip.ActualWidth - SyncSignalText.Margin.Right - SyncSignalText.DesiredSize.Width;
            collides = buttonRight + 8 > signalLeft;
        }
        SyncSignalText.Visibility = _signalWanted && !collides ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSyncSignalClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (SyncSignalText.IsHitTestVisible) _coordinator.OpenSyncConflicts();
    }

    /// <summary>El color de esta nota ha cambiado fuera de su ventana (aplicar un tema desde
    /// Ajustes). Sin esto la ventana abierta seguiría pintada con el color viejo hasta cerrarla.</summary>
    internal void ApplyExternalColor(string color)
    {
        _note.Color = color;
        ApplyColor(color);
        NoteSwatchPanel.MarkSelected(ColorSwatches, color);
    }

    /// <summary>Repinta con los ajustes de aspecto actuales (color único y, desde la señal, su estado).</summary>
    internal void ReapplyAppearance()
    {
        ApplyColor(_note.Color);
        ApplyTextZoom();
        UpdateSyncSignal();
        // Otra piel cambia las fuentes y el prompt (user@aldune:~/notes$) y con ello cuánto sitio ocupa el
        // texto; sin reajustar, el cuerpo se pasaba unos píxeles de la ventana y la rueda lo desplazaba
        // (con la barra oculta no se ve por qué). Tras el layout, que es cuando se conocen las medidas nuevas.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, FitHeightToContent);
    }

    // Canal con el que se pintó la ventana por última vez (ver RefreshChannel).
    private int _appliedChannel = -1;

    /// <summary>
    /// Repinta si el canal de la nota cambió desde que se pintó. El canal sale del puesto en el mazo, que
    /// cambia al reordenar, archivar o sincronizar; los docks lo recalculan al refrescarse, y sin esto la
    /// ventana abierta seguiría con el canal viejo mientras su pestaña ya muestra el nuevo.
    /// </summary>
    internal void RefreshChannel()
    {
        if (NoteChannelDisplay.Of(_note.Id) != _appliedChannel) ApplyColor(_note.Color);
    }

    // La cara de la nota según la piel; ApplyColor y el refresco del prompt la comparten para no discrepar.
    private NoteFaceColors CurrentFace(string? color = null) =>
        NoteFace.For(ThemeManager.NoteSkin.Card, color ?? _note.Color, NoteColorDisplay.Uniform,
            NoteChannelDisplay.Of(_note.Id), ThemeManager.Palette);

    private void ApplyColor(string color)
    {
        var skin = ThemeManager.NoteSkin;
        int channel = NoteChannelDisplay.Of(_note.Id);
        _appliedChannel = channel;
        var face = CurrentFace(color);
        var brush = BrushOf(face.Face);
        var rim = BrushOf(face.Rim);
        var ink = BrushOf(face.Ink);

        Background = brush;
        // El marco de DWM sigue a la cara: si no, la franja que aparece al crecer sale blanca (ver SetFrameColor).
        NativeMethods.SetFrameColor(this, ((System.Windows.Media.SolidColorBrush)brush).Color);
        // Con retícula (osciloscopio) el cuadro de texto deja ver la cuadrícula del fondo.
        TextBody.Background = skin.NoteGrid || skin.Paper != SkinPaper.None ? Brushes.Transparent : brush;
        _gridInk = skin.NoteGrid ? face.Ink : null;
        BodyHost.Background = null;
        // La retícula no llega al borde de la nota: margen a la izquierda igual que a la derecha, y el texto entra un poco dentro de la primera
        // cuadrícula en vez de pegarse a su borde superior.
        _bodyPadding ??= TextBody.Padding;
        _placeholderMargin ??= BodyPlaceholder.Margin;
        var hostMargin = skin.NoteGrid ? new Thickness(16, 14, 16, BodyBottomStrip) : new Thickness(0, 14, 20, BodyBottomStrip);
        BodyHost.Margin = hostMargin;
        double gridInset = skin.NoteGrid ? 6 : 0;
        // The text box reaches the right and bottom edges of the body row (a negative margin the size of the host's) and takes the same amount as padding,
        // so the text and the scroll bar stay where they were but a click or a drag start in that strip lands in the text instead of on nothing.
        // Left and top are not extended: the origin of the box stays put, and the find and task highlights are laid out from it.
        TextBody.Margin = new Thickness(0, 0, -hostMargin.Right, -hostMargin.Bottom);
        TextBody.Padding = new Thickness(_bodyPadding.Value.Left, _bodyPadding.Value.Top + gridInset, _bodyPadding.Value.Right + hostMargin.Right, _bodyPadding.Value.Bottom + hostMargin.Bottom);
        BodyPlaceholder.Margin = new Thickness(_placeholderMargin.Value.Left, _placeholderMargin.Value.Top + gridInset, _placeholderMargin.Value.Right, _placeholderMargin.Value.Bottom);
        // Las libretas: el papel (pliegues o renglones) bajo el texto, del tamaño del cuerpo; se rehace al cambiar el tamaño (ver RefreshPaper).
        _paper = skin.Paper;
        _paperInk = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(face.Ink);
        var faceColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(face.Face);
        _paperLight = (0.2126 * faceColor.R + 0.7152 * faceColor.G + 0.0722 * faceColor.B) / 255 > 0.5;
        RefreshPaper();
        Resources["NoteInkBrush"] = ink;
        Resources["NotePlaceholderBrush"] = ink;
        // Move hover away from the foreground so text retains contrast on middle tones too.
        // Muy clara (L ≥ 0.8) o con tinta blanca: aclarar no se vería, así que el hover oscurece.
        // Cubre la paleta de fábrica (L 0.87) igual que antes y los claros de los temas nuevos.
        bool darkenHover = face.Ink == NoteColorContrast.White
            || (OklchColor.TryFromHex(face.Face, out var faceLch) && faceLch.L >= 0.8);
        Resources["NoteHoverBrush"] = BrushOf(darkenHover ? "#40000000" : "#40FFFFFF");
        Resources["NotePressedBrush"] = BrushOf(darkenHover ? "#66000000" : "#66FFFFFF");
        Resources["NoteTaskHoverBrush"] = BrushOf(darkenHover ? "#26000000" : "#26FFFFFF");
        _markdownLayer.SetInk(ink);   // also sets the box's own foreground (transparent while the layer draws the text)
        TextBody.CaretBrush = ink;
        // La selección NO puede ser la tinta opaca: un bloque macizo del color del texto tapa lo
        // seleccionado y se lee como un rectángulo negro (reportado por el usuario). Translúcida se
        // ve la selección, y el texto seleccionado va del color de la nota, así que el contraste se
        // invierte en los dos sentidos: tinta oscura bajo texto claro en notas claras, y al revés en
        // las oscuras.
        TextBody.SelectionBrush = TitleBox.SelectionBrush = TranslucentInk(ink);
        TextBody.SelectionTextBrush = TitleBox.SelectionTextBrush = brush;
        Foreground = ink;
        WindowRim.BorderBrush = rim;

        // El troquelado va en el tono oscuro del propio hue — igual que la pestaña del dock de la
        // que viene, que es lo que sigue diciendo que esta cabecera es esa pestaña.
        Perforation.Stroke = rim;

        // Cabecera: en degradado lleva el texto de la barra y pierde el troquelado (la barra ya separa);
        // con tinte de canal, el título va en el color del canal. Con la barra plana y cara llena es la
        // tinta de la nota, como siempre.
        Brush headerInk = skin.TitleBar != SkinTitleBar.Plain
            ? (Brush)FindResource("AlduneOnTitleBarBrush")
            : skin.Card == SkinCard.Tinted ? BrushOf(face.Label) : ink;
        Resources["NoteHeaderInkBrush"] = headerInk;
        _titleInk = headerInk;
        TitleBox.CaretBrush = headerInk;
        _trimmedTitle.SetInk(headerInk);
        UpdateTrimmedTitle();
        Perforation.Visibility = skin.TitleBar == SkinTitleBar.Plain ? Visibility.Visible : Visibility.Collapsed;

        FaceStripe.Visibility = skin.Card == SkinCard.Stripe ? Visibility.Visible : Visibility.Collapsed;
        if (face.Accent is not null) FaceStripe.Background = BrushOf(face.Accent);

        ChannelPrefix.Visibility = skin.Adornment == SkinTitleAdornment.Channel ? Visibility.Visible : Visibility.Collapsed;
        ChannelPrefix.Text = NoteChannels.Number(channel);
        ChannelPrefix.Foreground = headerInk;

        UpdatePromptLine(face);
    }

    // «Sincronizando…» mientras corre una pasada: la nota sigue editable (sin red no se podría escribir) y, si llega algo, se repinta al acabar.
    /// <summary>
    /// The dashed rule under the title: a whole number of dashes (3 on, 3 off) centred in the header, so it starts and ends with a dash and the
    /// gap to the note's edge is the same on both sides. Stretched to the full width it ended on a gap, 2 px short on the right.
    /// </summary>
    private void FitPerforation()
    {
        double available = Header.ActualWidth - 28;
        if (available < 9) return;
        int dashes = (int)Math.Floor((available - 3) / 6) + 1;
        Perforation.HorizontalAlignment = HorizontalAlignment.Center;
        Perforation.Margin = new Thickness(0);
        Perforation.Width = 6 * (dashes - 1) + 3;
    }

    private void UpdateSyncingText()
    {
        // «Sincronizando…» (left) and the signal with its label (right) share the bottom strip and overlap on a narrow note. They say the same
        // thing, so with the signal on (or a saved conflict showing in its place) the signal is enough and the text stays hidden.
        UpdateSyncSignal();
        ApplySyncingPanel();
    }

    private void ApplySyncingPanel()
    {
        bool syncing = _coordinator.SyncInProgress && SyncSignalText.Visibility != Visibility.Visible;
        SyncingPanel.Visibility = syncing ? Visibility.Visible : Visibility.Collapsed;
        // The icon turns only while it is on screen (a forever-running animation of a hidden element would still cost frames), and not at all
        // when Windows has animations off.
        SyncingSpin.BeginAnimation(RotateTransform.AngleProperty, syncing && SystemParameters.ClientAreaAnimation
            ? new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.4)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever }
            : null);
        FitSyncingText();
    }

    /// <summary>
    /// The «Syncing…» text shares the bottom strip with the «Open» button (centre) and the sync signal (right). It takes the room left of them:
    /// shortened with an ellipsis when it only just fits, and dropped (the turning icon stays) when what is left is too small to read.
    /// </summary>
    private void FitSyncingText()
    {
        if (SyncingPanel.Visibility != Visibility.Visible || SyncingPanel.Parent is not FrameworkElement strip || strip.ActualWidth <= 0) return;
        double right = strip.ActualWidth;
        if (OpenLinkButton.Visibility == Visibility.Visible)
            right = Math.Min(right, (strip.ActualWidth - OpenLinkButton.ActualWidth) / 2);
        // Whatever is needed before the text: the left margin, the icon and the gap to the text, plus a breathing space before the next thing.
        SyncingGlyph.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double free = right - SyncingPanel.Margin.Left - SyncingGlyph.DesiredSize.Width - SyncingText.Margin.Left - 10;
        // Fewer than ~5 characters is not a word: icon only.
        SyncingText.Visibility = free < 36 ? Visibility.Collapsed : Visibility.Visible;
        SyncingText.MaxWidth = Math.Max(free, 0);
    }

    private static Brush BrushOf(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

    // Retícula de osciloscopio: líneas de 1 px cada 24, de la tinta muy translúcida, para que se lea
    // como fondo y no compita con el texto.
    // Cuánto por debajo del fondo de la línea de texto cae el renglón: con 0 el cursor (alto de línea entero) tocaba el renglón de abajo.
    private const double RuleClearance = 1.5;
    private SkinPaper _paper = SkinPaper.None;
    private string? _gridInk;
    private Thickness? _bodyPadding, _placeholderMargin;
    private System.Windows.Media.Color _paperInk;
    private bool _paperLight;

    /// <summary>Repinta el papel de la libreta con el tamaño actual del cuerpo (no hace nada en los demás aspectos: ahí manda la retícula o nada).</summary>
    private void RefreshPaper()
    {
        // El alto de línea REAL del cuerpo, con el zoom de la nota (Ctrl + rueda) y el «Tamaño del texto» ya aplicados: así los renglones y la retícula
        // se redimensionan con el texto y cada línea sigue apoyada en el suyo.
        double lineHeight = System.Windows.Controls.TextBlock.GetLineHeight(TextBody) is var lh && lh > 0 && !double.IsNaN(lh) ? lh : 22;
        if (_gridInk is not null)
        {
            BodyHost.Background = GridBrush(_gridInk, lineHeight, 6 + lineHeight + RuleClearance);
            return;
        }
        if (_paper == SkinPaper.None) return;
        // El primer renglón cae bajo la primera línea del texto: su altura de línea menos lo que la letra queda por encima del renglón.
        BodyHost.Background = NotePaper.Create(_paper, _paperInk, _paperLight, BodyHost.ActualWidth, BodyHost.ActualHeight, lineHeight, firstRule: lineHeight + RuleClearance);
    }

    /// <summary>La retícula del osciloscopio: cuadros del alto de línea, con las horizontales justo bajo cada línea de texto (<paramref name="firstRule"/> es dónde cae la primera).</summary>
    private static Brush GridBrush(string inkHex, double cell, double firstRule)
    {
        double offset = ((firstRule % cell) + cell) % cell;
        var ink = (Color)ColorConverter.ConvertFromString(inkHex);
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(0x26, ink.R, ink.G, ink.B)), 1);
        var lines = new GeometryGroup();
        lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(cell, 0)));
        lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(0, cell)));
        var brush = new DrawingBrush(new GeometryDrawing(null, pen, lines))
        {
            TileMode = TileMode.Tile,
            Viewport = new System.Windows.Rect(0, offset, cell, cell),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new System.Windows.Rect(0, 0, cell, cell),
            ViewboxUnits = BrushMappingMode.Absolute,
        };
        brush.Freeze();
        return brush;
    }

    // Con franja (bash) la nota es la terminal, así que usuario y ruta llevan sus colores de la
    // paleta; sobre una nota de color, la tinta de la nota (los de la paleta podrían no leerse).
    private void UpdatePromptLine(NoteFaceColors face)
    {
        var skin = ThemeManager.Skin;
        PromptPanel.Visibility = skin.PromptLine ? Visibility.Visible : Visibility.Collapsed;
        if (!skin.PromptLine) return;

        var parts = NoteLabels.Prompt(Environment.UserName, Strings.PromptNotesFolder, TitleBox.Text,
            System.Globalization.CultureInfo.CurrentCulture);
        PromptUser.Text = parts.User;
        PromptPath.Text = parts.Path;
        PromptCommandLine.Text = parts.Command;
        PromptCommandLine.Visibility = parts.Command.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        var ink = BrushOf(face.Ink);
        bool terminal = skin.Card == SkinCard.Stripe;
        PromptUser.Foreground = terminal ? (Brush)FindResource("AldunePromptUserBrush") : ink;
        PromptPath.Foreground = terminal ? (Brush)FindResource("AldunePromptPathBrush") : ink;
        PromptLine.Foreground = ink;
        PromptCommandLine.Foreground = ink;
    }

    /// <summary>Opacidad del lavado de selección: ni 1.0 (tapa lo seleccionado) ni casi nada (no se ve).</summary>
    private const byte SelectionWashAlpha = 0x66;

    /// <summary>
    /// La misma tinta, translúcida, para el lavado de selección. Si el color no llegara como
    /// <see cref="SolidColorBrush"/> se devuelve tal cual: pintar la selección con la tinta opaca es
    /// mejor que no tener ninguna.
    /// </summary>
    private static Brush TranslucentInk(Brush ink) =>
        ink is SolidColorBrush solid
            ? new SolidColorBrush(Color.FromArgb(SelectionWashAlpha, solid.Color.R, solid.Color.G, solid.Color.B))
            : ink;

    /// <summary>Se rellena en cada apertura del menú: si el tema cambia con la nota abierta, el menú
    /// enseña ya los colores nuevos.</summary>
    private void PopulateColorSwatches() =>
        NoteSwatchPanel.Fill(ColorSwatches, _coordinator.ActiveTheme, _note.Color, OnColorSwatchClick);

    private void OnColorNoticeClick(object sender, MouseButtonEventArgs e)
    {
        _coordinator.OpenColorNoticeSetting(NoteDisplayColor.IsActive(_settings?.UniformNoteColor));
        e.Handled = true;
    }

    private void UpdateColorNotice()
    {
        var kind = SkinColorNotice.For(ThemeManager.Skin.Card, _note.Color, _settings?.UniformNoteColor);
        ColorNotice.Text = Strings.SkinColorNotice(kind);
        ColorNotice.Visibility = kind == SkinColorNoticeKind.None ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnColorSwatchClick(object sender, RoutedEventArgs e)
    {
        var color = (string)((FrameworkElement)sender).Tag;
        // The swatch of the colour in use is also a way to pick another one (the same picker as «Choose color…»).
        if (color == _note.Color) { OnCustomColorClick(sender, e); return; }

        _note.Color = color;
        _repository.SetColor(_note.Id, color);
        ApplyColor(color);

        NoteSwatchPanel.MarkSelected(ColorSwatches, color);

        _coordinator.RefreshAll();
        UpdateSyncSignal(); // el cambio deja la nota pendiente: la señal lo dice ya
        ActionsPopup.IsOpen = false;
    }

    private void OnCustomColorClick(object sender, RoutedEventArgs e)
    {
        var color = CustomColorWindow.Show(this, _note.Color);
        if (color is null) return;

        _note.Color = color;
        _repository.SetColor(_note.Id, color);
        ApplyColor(color);
        _coordinator.RefreshAll();
        UpdateSyncSignal();
        ActionsPopup.IsOpen = false;
    }

    private void OnTagsClick(object sender, RoutedEventArgs e)
    {
        NoteTagPanel.Bind(_repository, _note, _coordinator.TagDisplayName);
        ActionsPopup.IsOpen = false;
        TagsPopup.IsOpen = true;
        TagsPopup.Focus();
    }

    /// <summary>El panel guarda al marcar; el dock se refresca una sola vez, al cerrarlo.</summary>
    private void OnTagsPopupClosed(object? sender, EventArgs e)
    {
        if (!NoteTagPanel.Changed) return;
        _coordinator.RefreshAll();
        UpdateSyncSignal();
    }

    /// <summary>The «⋯» menu opened on the reminder panel (from the dock's tab menu).</summary>
    internal void ShowReminderPanel()
    {
        if (!ActionsPopup.IsOpen) OnMenuClick(this, new RoutedEventArgs());
        // The menu's toggle may swallow that first open (it reads it as the click that closed it): ask once more.
        if (!ActionsPopup.IsOpen) OnMenuClick(this, new RoutedEventArgs());
        if (ReminderPanel.Visibility != Visibility.Visible) OnReminderMenuClick(this, new RoutedEventArgs());
    }

    /// <summary>The version history (from the dock's tab menu).</summary>
    internal void ShowHistory() => OnHistoryClick(this, new RoutedEventArgs());

    private void OnReminderMenuClick(object sender, RoutedEventArgs e)
    {
        bool opening = ReminderPanel.Visibility != Visibility.Visible;
        ReminderPanel.Visibility = opening ? Visibility.Visible : Visibility.Collapsed;
        if (opening) PrepareReminderPanel();
        FitActionsMenu();
    }

    /// <summary>The app's language as a tag that spell checking and date names understand.</summary>
    private static string LanguageTag => Strings.Current switch { "pt" => "pt-BR", "zh" => "zh-CN", var code => code };

    /// <summary>
    /// The panel opens on what is set, so changing a reminder is editing it rather than clearing it and starting over: the calendar on its
    /// day and the boxes on its time; with none, today and the next full hour. The quick-hour chips are built once.
    /// </summary>
    private void PrepareReminderPanel()
    {
        // Month and weekday names follow the app's language, not the one Windows is in.
        var names = System.Globalization.CultureInfo.GetCultureInfo(LanguageTag);
        ReminderCalendar.Language = System.Windows.Markup.XmlLanguage.GetLanguage(LanguageTag);
        ReminderCalendar.FirstDayOfWeek = names.DateTimeFormat.FirstDayOfWeek;
        var due = _repository.GetReminder(_note.Id)?.ToLocalTime();
        var shown = due ?? DateTimeOffset.Now.AddHours(1);
        // The presets say the time they set: "Tonight" alone left it to guess.
        var now = DateTimeOffset.Now;
        ReminderTonightButton.Content = $"{Strings.ReminderTonight}  ·  {ReminderPresets.Tonight(now):t}";
        ReminderWeekendButton.Content = $"{Strings.ReminderThisWeekend}  ·  {ReminderPresets.ThisWeekend(now).ToString("ddd", names)}";
        ReminderCalendar.SelectedDate = shown.Date;
        ReminderCalendar.DisplayDate = shown.Date;
        ReminderHourBox.Text = shown.Hour.ToString("00");
        ReminderMinuteBox.Text = due is null ? "00" : shown.Minute.ToString("00");

        if (ReminderQuickHours.Children.Count > 0) return;
        foreach (int hour in ReminderPresets.QuickHours)
        {
            var chip = new Button
            {
                Content = $"{hour}:00", // same form as «Tomorrow 9:00»
                Margin = new Thickness(2),
                // The dialog button look (a raised chip), not the menu row's: as plain menu text the four hours did not read as buttons.
                Style = (Style)FindResource("ColorDialogButtonStyle"),
                Padding = new Thickness(9, 4, 9, 4),
            };
            chip.Click += (_, _) =>
            {
                var day = DateOnly.FromDateTime(ReminderCalendar.SelectedDate ?? DateTime.Today);
                if (ReminderPresets.AtHour(day, hour, DateTimeOffset.Now) is { } at) SaveReminder(at);
            };
            ReminderQuickHours.Children.Add(chip);
        }
    }

    private void OnReminderPresetClick(object sender, RoutedEventArgs e)
    {
        var now = DateTimeOffset.Now;
        var dueAt = sender == ReminderInFifteenButton ? ReminderPresets.InFifteenMinutes(now)
            : sender == ReminderInOneHourButton ? ReminderPresets.InOneHour(now)
            : sender == ReminderTonightButton ? ReminderPresets.Tonight(now)
            : sender == ReminderWeekendButton ? ReminderPresets.ThisWeekend(now)
            : ReminderPresets.TomorrowMorning(now);

        SaveReminder(dueAt);
    }

    private void OnReminderSaveClick(object sender, RoutedEventArgs e)
    {
        if (ReminderCalendar.SelectedDate is not { } date) return;
        if (!int.TryParse(ReminderHourBox.Text, out int hour) || hour is < 0 or > 23) return;
        if (!int.TryParse(ReminderMinuteBox.Text, out int minute) || minute is < 0 or > 59) return;

        var local = new DateTimeOffset(date.Year, date.Month, date.Day, hour, minute, 0, DateTimeOffset.Now.Offset);
        // A time already gone would fire at once and look like a bug; the boxes stay as typed so it can be corrected.
        if (local <= DateTimeOffset.Now) return;
        SaveReminder(local);
    }

    private void SaveReminder(DateTimeOffset dueAt)
    {
        _repository.SetReminder(_note.Id, dueAt);
        ReminderPanel.Visibility = Visibility.Collapsed;
        UpdateReminderButton();
        _coordinator.RefreshAll(); // para que el badge del dock (Task 5) se actualice ya
    }

    private void OnReminderClearClick(object sender, RoutedEventArgs e)
    {
        _repository.ClearReminder(_note.Id);
        ReminderPanel.Visibility = Visibility.Collapsed;
        UpdateReminderButton();
        _coordinator.RefreshAll();
    }

    private void UpdateReminderButton()
    {
        var dueAt = _repository.GetReminder(_note.Id);
        ReminderButton.Content = dueAt is { } due ? Strings.ReminderSet(due.ToLocalTime()) : Strings.ReminderMenuEntry;
        ReminderClearButton.Visibility = dueAt is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// Exporta el texto en vivo de la nota (título+cuerpo, tal como están en pantalla ahora mismo,
    /// no lo último guardado) — ver <see cref="MarkdownExport"/> para la conversión.
    /// </summary>
    private void OnExportClick(object sender, RoutedEventArgs e)
    {
        ActionsPopup.IsOpen = false;
        var text = NoteText.Join(TitleBox.Text, TextBody.Text);

        var dialog = new SaveFileDialog
        {
            FileName = MarkdownExport.SuggestedFileName(text),
            Filter = Strings.MarkdownFileFilter,
            DefaultExt = ".md"
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            File.WriteAllText(dialog.FileName, MarkdownExport.ToMarkdown(text));
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, Strings.UnexpectedErrorMessage(ex.Message), Strings.UnexpectedErrorTitle,
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnCopyTextClick(object sender, RoutedEventArgs e)
    {
        ActionsPopup.IsOpen = false;
        Flush();
        if (_repository.GetById(_note.Id) is { } saved) _coordinator.CopyNoteText(saved);
    }

    private void OnArchiveClick(object sender, RoutedEventArgs e)
    {
        Flush();
        var was = _repository.GetById(_note.Id)?.State ?? NoteState.Active;
        _repository.SetState(_note.Id, NoteState.Archived);
        _coordinator.NotifyNotesLeft([(_note.Id, was)], AppCoordinator.LinkedLeave.Archived);
        _coordinator.PlaySound(SoundEvent.NoteArchived);
        _coordinator.RefreshAll();
        Close();
    }

    private void OnTrashClick(object sender, RoutedEventArgs e)
    {
        _hasPendingEdit = false; // discard any pending edit — the note is being trashed, not saved
        var was = _repository.GetById(_note.Id)?.State ?? NoteState.Active;
        _repository.SetState(_note.Id, NoteState.Trashed);
        _coordinator.NotifyNotesLeft([(_note.Id, was)], AppCoordinator.LinkedLeave.Trashed);
        _coordinator.PlaySound(SoundEvent.NoteDeleted);
        _coordinator.RefreshAll();
        Close();
    }

    private void OnRestoreClick(object sender, RoutedEventArgs e)
    {
        Flush();
        _repository.SetState(_note.Id, NoteState.Active);
        _coordinator.RefreshAll();
        Close();
    }
}
