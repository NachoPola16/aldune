namespace Aldune.Core;

public sealed class AppSettings
{
    public byte[]? WrappedDatabaseKey { get; set; }

    /// <summary>Si la sincronización está activada. Desactivada por defecto hasta configurarla.</summary>
    public bool SyncEnabled { get; set; }

    /// <summary>Transporte de sincronización: carpeta local/UNC/NAS o servidor HTTP propio.</summary>
    public SyncTransportKind SyncTransport { get; set; } = SyncTransportKind.Folder;

    /// <summary>Ruta de la carpeta compartida para el transporte de carpeta.</summary>
    public string? SyncFolderPath { get; set; }

    /// <summary>URL base del servidor autohosteable, por ejemplo http://192.168.1.20:8087/.</summary>
    public string? SyncServerUrl { get; set; }

    /// <summary>Token de acceso al servidor, protegido localmente por DPAPI.</summary>
    public byte[]? WrappedSyncServerToken { get; set; }

    /// <summary>Usuario de la cuenta WebDAV, si el perfil usa ese transporte.</summary>
    public string? SyncWebDavUsername { get; set; }

    /// <summary>Contraseña o contraseña de aplicación WebDAV protegida localmente por DPAPI.</summary>
    public byte[]? WrappedSyncWebDavPassword { get; set; }

    /// <summary>Ya se asignaron las bases de sync antiguas al perfil que las usaba (ver <see cref="SyncBaseMigration"/>). Un settings.json antiguo carga en falso.</summary>
    public bool SyncBasesKeyed { get; set; }

    /// <summary>Si se debe intentar sincronizar automáticamente de forma periódica.</summary>
    public bool SyncAutomatically { get; set; } = true;

    /// <summary>Intervalo del sondeo automático, en minutos. Quince es el valor de fábrica.</summary>
    public int SyncIntervalMinutes { get; set; } = 15;

    /// <summary>Último intento completado correctamente, guardado en UTC.</summary>
    public DateTimeOffset? LastSyncAt { get; set; }

    /// <summary>Identificador estable de esta instalación, compartido solo como metadato de desempate.</summary>
    public string? SyncDeviceId { get; set; }

    /// <summary>Clave de sincronización protegida para este usuario y equipo, nunca subida al transporte.</summary>
    public byte[]? WrappedSyncKey { get; set; }

    /// <summary>Clave nueva pendiente de publicar durante una revocación segura.</summary>
    public byte[]? WrappedPendingSyncKey { get; set; }

    /// <summary>Indica que hay una rotación de clave que debe poder reanudarse tras un cierre.</summary>
    public bool SyncKeyRotationPending { get; set; }

    /// <summary>Si este vínculo sincroniza todo el cuaderno o solo una selección local.</summary>
    public SyncScopeKind SyncScope { get; set; } = SyncScopeKind.AllNotes;

    /// <summary>Identificadores incluidos cuando <see cref="SyncScope"/> es selectivo.</summary>
    public List<Guid> SyncNoteIds { get; set; } = new();

    /// <summary>Señal de sincronización al pie de cada nota. Nulo = lo que diga el aspecto
    /// (<see cref="AppSkin.SyncSignal"/>: encendida en los de terminal, apagada en el resto).</summary>
    public bool? ShowSyncSignal { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool SyncSignalVisible => ShowSyncSignal ?? AppSkin.For(Appearance).SyncSignal;

    /// <summary>Esquinas rectas en notas, dock y ventanas. Nulo = lo que diga el aspecto
    /// (<see cref="AppSkin.SquareCorners"/>: rectas en los de terminal y en XP + 95, redondeadas en el resto).</summary>
    public bool? SquareCorners { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool CornersSquare => SquareCorners ?? AppSkin.For(Appearance).SquareCorners;

    /// <summary>Etiqueta incluida cuando <see cref="SyncScope"/> es <see cref="SyncScopeKind.Tag"/>.</summary>
    public string? SyncTag { get; set; }

    /// <summary>Perfiles independientes de sincronización. El perfil activo se refleja en los campos anteriores.</summary>
    public List<SyncProfileSettings> SyncProfiles { get; set; } = new();

    /// <summary>Identificador del perfil de sincronización que usan los botones y la sincronización automática.</summary>
    public string? ActiveSyncProfileId { get; set; }

    /// <summary>
    /// Si el atajo global de crear nota debe registrarse al arrancar.
    ///
    /// Por defecto <c>true</c>, y eso importa para los ficheros de ajustes que ya existen: un
    /// settings.json escrito antes de que este campo existiera no lo trae, System.Text.Json deja
    /// entonces el valor por defecto de la propiedad, y sale activado — que es lo que se quiere.
    /// Si el defecto fuera false, actualizar la app apagaria el atajo en silencio.
    /// </summary>
    public bool GlobalHotkeyEnabled { get; set; } = true;

    /// <summary>
    /// Modificadores y tecla del atajo global, en valores Win32. Nulos significa "el de fabrica":
    /// asi un settings.json anterior a este campo sigue funcionando, y ademas cambiar el atajo por
    /// defecto en una version futura llega a quien nunca lo toco, sin pisar a quien si lo hizo.
    /// </summary>
    public uint? HotkeyModifiers { get; set; }
    public uint? HotkeyKey { get; set; }

    /// <summary>La combinacion efectiva, resolviendo los nulos al valor de fabrica.</summary>
    public HotkeyBinding Hotkey =>
        HotkeyModifiers is { } mods && HotkeyKey is { } key && new HotkeyBinding(mods, key).IsValid
            ? new HotkeyBinding(mods, key)
            : HotkeyBinding.Default;

    /// <summary>
    /// Atajo global para abrir la última nota editada. Mismo esquema que el de crear nota: activado
    /// por defecto (un settings.json antiguo lo trae encendido) y nulos = combinación de fábrica.
    /// </summary>
    public bool RecentNoteHotkeyEnabled { get; set; } = true;
    public uint? RecentNoteHotkeyModifiers { get; set; }
    public uint? RecentNoteHotkeyKey { get; set; }

    public HotkeyBinding RecentNoteHotkey =>
        RecentNoteHotkeyModifiers is { } mods && RecentNoteHotkeyKey is { } key && new HotkeyBinding(mods, key).IsValid
            ? new HotkeyBinding(mods, key)
            : HotkeyBinding.RecentNoteDefault;

    /// <summary>
    /// Atajo global para abrir el gestor de notas: la ruta por teclado a cualquier nota sin pasar por el dock (que se abre con el
    /// ratón). Apagado de fábrica: un atajo global se lo quita a otra aplicación que ya lo use. Nulos = combinación de fábrica.
    /// </summary>
    public bool ManagerHotkeyEnabled { get; set; }
    public uint? ManagerHotkeyModifiers { get; set; }
    public uint? ManagerHotkeyKey { get; set; }

    public HotkeyBinding ManagerHotkey =>
        ManagerHotkeyModifiers is { } mods && ManagerHotkeyKey is { } key && new HotkeyBinding(mods, key).IsValid
            ? new HotkeyBinding(mods, key)
            : HotkeyBinding.ManagerDefault;

    /// <summary>
    /// Global shortcut for the quick-find palette (a small search window over any program). On by default since 4.0.0 (owner's decision, 2026-12-18:
    /// search is the quickest way back to a note); a settings.json that saved it off keeps it off, one from before the field loads it on.
    /// Nulls = the factory combination.
    /// </summary>
    public bool QuickFindHotkeyEnabled { get; set; } = true;
    public uint? QuickFindHotkeyModifiers { get; set; }
    public uint? QuickFindHotkeyKey { get; set; }

    /// <summary>
    /// Draw Markdown in the note body as it is typed (bold, italic, headings, code, links; the syntax stays visible but dimmed). The text is
    /// never changed, so it is a display option only. A settings.json from before this field loads with it on.
    /// </summary>
    public bool LiveMarkdown { get; set; } = true;

    /// <summary>Underline misspelled words in the body of a note (Windows' own dictionaries, in the language of the app). Only marks them, never changes the text. Off by default.</summary>
    public bool SpellCheck { get; set; }

    public HotkeyBinding QuickFindHotkey =>
        QuickFindHotkeyModifiers is { } mods && QuickFindHotkeyKey is { } key && new HotkeyBinding(mods, key).IsValid
            ? new HotkeyBinding(mods, key)
            : HotkeyBinding.QuickFindDefault;

    /// <summary>«Tamaño del texto» en porcentaje (<see cref="TextScale.Steps"/>); 100 = el de siempre. Un settings.json anterior no lo
    /// trae y carga como 100.</summary>
    public int TextScalePercent { get; set; } = TextScale.Default;

    /// <summary>
    /// Índice 0-based del monitor al que restringir Aldune, según la enumeración de Win32.
    /// <c>null</c> significa mostrar el dock en todas las pantallas conectadas (por defecto).
    /// </summary>
    public int? TargetMonitorIndex { get; set; }

    /// <summary>
    /// Identificador de hardware de la pantalla elegida (<see cref="MonitorInfo.StableId"/>). Manda
    /// sobre <see cref="TargetMonitorIndex"/>, que se conserva para ajustes antiguos: la posición en la
    /// lista de Windows cambia al apagar y encender pantallas, y el dock se quedaba en la otra. Ver
    /// <see cref="DockMonitorSelection"/>.
    /// </summary>
    public string? TargetMonitorId { get; set; }

    /// <summary>
    /// El dock va a la pantalla donde está el ratón, en vez de a una fija. Es el respaldo para quien
    /// apaga pantallas con su botón y tiene monitores que no dicen por DDC/CI que están apagados (ver
    /// <see cref="MonitorPowerTracker"/>). Falso por defecto: un ajuste antiguo carga igual.
    /// </summary>
    public bool DockFollowsMouse { get; set; }

    /// <summary>
    /// Si el dock debe ocultarse automáticamente cuando una aplicación o juego pase a pantalla
    /// completa real en ese monitor. Por defecto <c>true</c>.
    /// </summary>
    public bool HideOnFullscreen { get; set; } = true;

    /// <summary>Si el dock debe permanecer desplegado aunque el cursor salga de él.</summary>
    public bool KeepDockOpen { get; set; }

    /// <summary>
    /// Si la rueda se interpreta como gesto continuo (paso proporcional al delta) en vez de como
    /// muescas de ratón. Solo tiene sentido con trackpad de precisión: con un ratón los deltas ya son
    /// muescas completas y el resultado es el mismo. Ajustes lo deja deshabilitado y apagado cuando no
    /// detecta trackpad (ver <c>TouchpadDetector</c>), así que un <c>true</c> guardado en un equipo sin
    /// trackpad no supone nada: el ajuste solo se lee cuando hay gestos que interpretar.
    /// </summary>
    public bool TrackpadGestures { get; set; } = true;

    /// <summary>Cambiar de vista del dock con la rueda: sobre el engranaje siempre; sobre las pestañas solo cuando caben todas (sin barra de
    /// scroll), y con Ctrl+rueda en cualquier caso. Ver <see cref="DockViewCycle"/>. Activado por defecto; se apaga para quien la toca sin querer.</summary>
    public bool WheelChangesDockView { get; set; } = true;

    /// <summary>Qué vistas fijas entran en la rueda cuando tienen notas (ver <see cref="DockViewCycle.Stops"/>). Las vacías se saltan siempre; una vista
    /// quitada de la rueda sigue en el menú del engranaje y se puede elegir con un clic. Las tres entran por defecto.</summary>
    public bool WheelStopArchived { get; set; } = true;

    public bool WheelStopTrash { get; set; } = true;

    /// <summary>Whether «Active notes» is a stop of the wheel (on by default; with it off the wheel goes round the other stops).</summary>
    public bool WheelStopActive { get; set; } = true;

    public bool WheelStopAll { get; set; } = true;

    /// <summary>Whether the tags (those with notes) are stops of the wheel; off, it only goes round the views (Active, Archived, Trash, All).</summary>
    public bool WheelStopTags { get; set; } = true;

    /// <summary>Tags the wheel passes over (they stay in the gear menu and can be chosen by hand). Empty by default: every tag with notes is a stop.</summary>
    public List<string> WheelSkipTags { get; set; } = [];

    /// <summary>Las paradas de la rueda según los ajustes.</summary>
    public DockViewCycle.Stops WheelStops => new(WheelStopArchived, WheelStopTrash, WheelStopAll, WheelStopTags, WheelSkipTags, WheelStopActive);

    /// <summary>
    /// Borde de la pantalla donde se ancla el dock de Aldune. Por defecto derecha (EdgePosition.Right).
    /// </summary>
    public EdgePosition DockEdge { get; set; } = EdgePosition.Right;

    /// <summary>Dónde va el dock a lo largo de su borde (centro, inicio o final). Un ajuste antiguo sin el
    /// campo carga como centro, la colocación de siempre.</summary>
    public DockAlignment DockAlignment { get; set; } = DockAlignment.Center;

    /// <summary>When the dock shows the name of its view above the notes (see <see cref="DockViewLabelMode"/>). Windows only.</summary>
    public DockViewLabelMode DockViewLabel { get; set; } = DockViewLabelMode.WhenFiltered;

    /// <summary>
    /// Si las notas deben recordar su última posición en el escritorio cuando el usuario las mueve
    /// (comportamiento libre tipo post-it). Por defecto <c>true</c>. El tamaño es otro ajuste
    /// (<see cref="RememberNoteSizes"/>).
    /// </summary>
    public bool RememberNotePositions { get; set; } = true;

    /// <summary>Si las notas recuerdan el tamaño al que se dejaron. Nulo = lo mismo que
    /// <see cref="RememberNotePositions"/>: antes eran un solo ajuste, y un settings.json de entonces no trae
    /// este campo, así que cada uno conserva lo que ya tenía.</summary>
    public bool? RememberNoteSizes { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool NoteSizesRemembered => RememberNoteSizes ?? RememberNotePositions;

    /// <summary>Distribución que usa el botón de abrir todas por defecto.</summary>
    public NoteLayoutTemplate DefaultNoteLayout { get; set; } = NoteLayoutTemplate.Normal;

    /// <summary>
    /// Idioma de la interfaz: "es" o "en". <c>null</c> significa "sigue el idioma de Windows" —
    /// mientras el usuario nunca elija uno explícitamente en Ajustes, la app sigue el idioma del
    /// sistema aunque este cambie entre arranques. Se fija de forma explícita y permanente en
    /// cuanto se elige uno en el selector de Ajustes, igual que <see cref="TargetMonitorIndex"/> o
    /// <see cref="DockEdge"/>.
    /// </summary>
    public string? Language { get; set; }

    /// <summary>Si Ajustes muestra solo las opciones esenciales para una interfaz más sencilla.</summary>
    public bool SimplifiedMode { get; set; }

    /// <summary>
    /// Si las tareas marcadas como hechas (☒) deben borrarse solas de la nota pasado un tiempo. Por
    /// defecto desactivado: es una edición automática del texto de la nota, así que nadie la sufre
    /// sin haberla pedido explícitamente en Ajustes.
    /// </summary>
    public bool AutoHideCompletedTasks { get; set; }

    /// <summary>
    /// Si una tarea recién marcada baja al final de su lista (y vuelve a subir al desmarcarla), como en
    /// una lista de la compra: lo pendiente queda arriba y junto. Es lo más parecido a "ocultar lo
    /// hecho" que permite el texto plano, y no borra nada. Desactivado por defecto: mueve líneas del
    /// texto, así que nadie lo sufre sin pedirlo (ver <see cref="TaskLists.SettleToggled"/>).
    /// </summary>
    public bool MoveCompletedTasksToEnd { get; set; }

    /// <summary>
    /// Casillas de tarea un 25 % mayores (y su zona de clic), para acertarlas con más facilidad. Es solo cómo se
    /// dibujan: el texto guardado no cambia. Desactivado por defecto.
    /// </summary>
    public bool LargeCheckboxes { get; set; }

    /// <summary>The font of the note text (see <see cref="NoteFontChoice"/>). System by default: an old settings.json loads unchanged. Local to the device.</summary>
    public NoteFontChoice NoteFontChoice { get; set; }

    /// <summary>The family chosen under <see cref="NoteFontChoice.Installed"/>, or the name shown for the <see cref="NoteFontChoice.Imported"/> font.</summary>
    public string? NoteFontName { get; set; }

    /// <summary>File name (no folder) of the imported font inside the app's <c>fonts</c> folder. Never exported or synced: a path is local.</summary>
    public string? NoteFontFile { get; set; }

    /// <summary>
    /// El color de la nota como una franja lateral sobre el fondo de la app, en vez de teñir la nota entera. Solo afecta a
    /// los aspectos de cara llena (ver <see cref="AppSkin.For(AppearanceMode, bool)"/>). Apagado: la nota entera de su color, como siempre.
    /// </summary>
    public bool NoteColorAsStripe { get; set; }

    /// <summary>The note window is drawn with the look's own background (the colour only as a strip) while the dock and Manage notes keep the full colour. Only matters in the looks with a full-colour card.</summary>
    public bool PlainNoteWindow { get; set; }

    /// <summary>
    /// Consulta diaria a GitHub para avisar de versiones nuevas. Es lo único que sale del equipo sin
    /// que el usuario lo pida, así que se puede apagar (la política de firma de SignPath exige
    /// declararlo). Activada por defecto: un settings.json anterior sigue avisando como siempre.
    /// </summary>
    public bool CheckForUpdatesAutomatically { get; set; } = true;

    /// <summary>Si el aviso de un recordatorio lista las primeras tareas pendientes de la nota. El recordatorio es
    /// siempre de la nota entera; esto solo decide si el aviso las enseña.</summary>
    public bool ReminderIncludesTasks { get; set; } = true;

    /// <summary>The app version whose news this install has already shown (see <see cref="WhatsNewPlan"/>). Local to this device.</summary>
    public string? LastSeenVersion { get; set; }

    /// <summary>The user's own order for the tags (dock menu, manager, tag panel); empty = alphabetical. Local to this device: it never
    /// travels with the sync, so the sync format does not change. See <see cref="TagOrder"/>.</summary>
    public List<string> TagOrder { get; set; } = new();

    /// <summary>The colour each tag gives the notes that carry it (tag name, any case → #RRGGBB). Local to this device: the colour lands in
    /// each note's own colour, which is what syncs, so the sync format does not change. See <see cref="NotesRepository.ApplyTagColor"/>.</summary>
    public Dictionary<string, string> TagColors { get; set; } = new();

    /// <summary>Interruptor general de los sonidos de la app. Apagado de fábrica (ver <see cref="SoundPlan"/>).</summary>
    public bool SoundsEnabled { get; set; }

    /// <summary>Copia automática de las notas en una carpeta (spec de la fase 4). Apagada de fábrica. La carpeta es de este equipo.</summary>
    public bool AutoExportEnabled { get; set; }

    public string? AutoExportFolder { get; set; }

    /// <summary>Incluir también las notas archivadas en la copia automática (en <c>archivadas/</c>).</summary>
    public bool AutoExportArchived { get; set; } = true;

    /// <summary>Volumen de los sonidos de la app, de 0 a 100 (mismo nombre en Android).</summary>
    public int SoundVolume { get; set; } = 100;

    /// <summary>Elección de sonido por evento, por la clave de <see cref="SoundPlan.Id"/>. Lo que falta toma la
    /// elección de partida. No viaja en exportar/importar: las rutas de los .wav son de cada equipo.</summary>
    public Dictionary<string, SoundSetting> Sounds { get; set; } = new();

    /// <summary>Último orden elegido en "Gestionar notas". Por defecto el del mazo, el de siempre.</summary>
    public NoteListOrder NotesManagerOrder { get; set; }

    /// <summary>
    /// Segunda línea con el principio del texto en las pestañas del dock y en "Gestionar notas".
    /// Hay quien solo quiere ver títulos. Activada por defecto: es como se diseñaron las pestañas.
    /// </summary>
    public bool ShowNotePreview { get; set; } = true;

    /// <summary>
    /// Sombra que cada tarjeta del dock proyecta sobre la de al lado. Activada por defecto (es el aspecto de siempre);
    /// apagada, las tarjetas quedan planas. Solo Windows: Android no tiene dock.
    /// </summary>
    public bool DockCardShadow { get; set; } = true;

    /// <summary>
    /// How fast the dock's animations run (Normal, Off, Calm, Quick; see <see cref="DockMotion"/>). Local to this device, never synced. Normal is 0 so an
    /// old settings.json keeps today's animations. Windows' own «animation effects» switch still wins over it.
    /// </summary>
    public DockAnimationMode DockAnimation { get; set; } = DockAnimationMode.Normal;

    /// <summary>
    /// The shape of the dock's corners (see <see cref="DockCorners"/>), apart from the app's «square corners». Local to this device, never synced.
    /// <see cref="DockCornerStyle.FollowLook"/> is 0: an old settings.json keeps today's dock.
    /// </summary>
    public DockCornerStyle DockCorners { get; set; } = DockCornerStyle.FollowLook;

    /// <summary>
    /// The look of the dock as a whole (see <see cref="DockDesign"/>): the shape of its tabs and of its folded state. Local to this device, never synced.
    /// <see cref="DockDesign.Classic"/> is 0: an old settings.json keeps today's dock. There is no setting for it in the window until a second design exists.
    /// </summary>
    public DockDesign DockDesign { get; set; } = DockDesign.Classic;

    /// <summary>A fifth round button in the dock's bar (a tag) that opens the list of views and changes view with the wheel. Off by default: the wheel on the gear and the fixed view label already do it.</summary>
    public bool DockViewButton { get; set; }

    /// <summary>
    /// Oscuro, claro o como Windows. Solo el chrome: las notas conservan su tema. Un archivo antiguo sin el campo sigue en
    /// Dark (0); el aspecto de marca solo se pone en instalaciones nuevas (<see cref="SettingsService.Load"/>).
    /// </summary>
    public AppearanceMode Appearance { get; set; }

    /// <summary>
    /// Colores elegidos para cada aspecto retro: id del aspecto → id del hueco → #RRGGBB (ver
    /// <see cref="AspectCatalog"/>). Nulo o sin entrada = los de fábrica. Se guardan los de todos los
    /// aspectos, no solo el activo: volver a uno ya personalizado lo encuentra como se dejó.
    /// </summary>
    public Dictionary<string, Dictionary<string, string>>? AspectColors { get; set; }

    /// <summary>Lo elegido para <paramref name="mode"/>, o null. Sin validar: eso lo hace AspectCatalog.Resolve.</summary>
    public IReadOnlyDictionary<string, string>? ColorsFor(AppearanceMode mode) =>
        AspectCatalog.For(mode) is { } aspect && AspectColors?.GetValueOrDefault(aspect.Id) is { } colors ? colors : null;

    /// <summary>Cuántas unidades de <see cref="AutoHideCompletedTasksDelayUnit"/> esperar. Por defecto 1.</summary>
    public int AutoHideCompletedTasksDelayValue { get; set; } = 1;

    /// <summary>Por defecto días: "1 día" es el plazo de fábrica si se activa el ajuste sin tocar nada más.</summary>
    public TaskDelayUnit AutoHideCompletedTasksDelayUnit { get; set; } = TaskDelayUnit.Days;

    /// <summary>Los dos campos de arriba ya convertidos a <see cref="TimeSpan"/>.</summary>
    public TimeSpan AutoHideCompletedTasksDelay => AutoHideCompletedTasksDelayUnit switch
    {
        TaskDelayUnit.Minutes => TimeSpan.FromMinutes(AutoHideCompletedTasksDelayValue),
        TaskDelayUnit.Hours => TimeSpan.FromHours(AutoHideCompletedTasksDelayValue),
        TaskDelayUnit.Weeks => TimeSpan.FromDays(7 * AutoHideCompletedTasksDelayValue),
        _ => TimeSpan.FromDays(AutoHideCompletedTasksDelayValue),
    };

    /// <summary>
    /// Días que una nota se queda en la papelera antes de que la purga automática la borre para
    /// siempre (ver <see cref="NotesRepository.PurgeExpiredTrash"/>). Era una constante fija
    /// (<see cref="NotesRepository.DefaultTrashRetentionDays"/>, todavía el valor de fábrica aquí) —
    /// pasó a Ajustes tras revisar qué otros valores fijos del código tenía sentido dejar elegir al
    /// usuario, ya que no hay ningún motivo técnico para que 30 sea mejor que otro número para
    /// alguien en concreto.
    /// </summary>
    public int TrashRetentionDays { get; set; } = NotesRepository.DefaultTrashRetentionDays;

    /// <summary>Vista persistente del dock. La papelera nunca entra en la vista normal por accidente.</summary>
    public DockViewKind DockView { get; set; } = DockViewKind.Active;

    /// <summary>Etiqueta seleccionada cuando <see cref="DockView"/> es <see cref="DockViewKind.Tag"/>.</summary>
    public string? DockTagFilter { get; set; }

    /// <summary>
    /// Tema de color de las notas. Nulo = Clásico, la paleta de siempre: un settings.json anterior
    /// a los temas carga así y nada cambia hasta que el usuario elige otro. Un id que ya no existe
    /// también cae a Clásico (ver <see cref="NoteThemes.Resolve"/>).
    /// </summary>
    public string? ActiveThemeId { get; set; }

    /// <summary>De qué tono nacen las notas nuevas. Por defecto claras, como siempre.</summary>
    public NoteTone NewNoteTone { get; set; } = NoteTone.Light;

    /// <summary>Cómo se elige el color de una nota nueva dentro del tema.</summary>
    public NoteColorAssignment ColorAssignment { get; set; } = NoteColorAssignment.RotateAvoidNeighbors;

    /// <summary>Color de <see cref="NoteColorAssignment.Fixed"/>. Nulo = el primero del tono pedido.</summary>
    public string? FixedNoteColor { get; set; }

    /// <summary>
    /// "Mismo color en todas las notas": nulo = desactivado (cada nota con el suyo, como siempre).
    /// Solo cambia cómo se pintan; ver <see cref="NoteDisplayColor"/>.
    /// </summary>
    public string? UniformNoteColor { get; set; }

    /// <summary>Ya se pasaron las notas del Sereno antiguo al renovado (1.5). Ver ThemeMigrations.</summary>
    public bool SereneRecolored { get; set; }

    /// <summary>Temas creados por el usuario. Locales a este equipo: no se sincronizan en la 1.0.</summary>
    public List<NoteTheme> CustomThemes { get; set; } = new();
}
