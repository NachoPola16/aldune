using Aldune.Core;

namespace Aldune.Resources;

/// <summary>
/// Todos los textos de la interfaz, en todos los idiomas, uno al lado del otro: inglés, español,
/// alemán, francés, portugués de Brasil, italiano, japonés y chino simplificado (ver <see cref="UiLanguages"/>).
///
/// No son ficheros .resx: con dos idiomas y un puñado de cadenas, un diccionario a mano evita la
/// maquinaria de generación de código de recursos (que además depende de herramientas de Visual
/// Studio que no están garantizadas en cualquier máquina donde se compile esto) y sobre todo evita
/// el error más común de .resx — traducir un fichero satélite y olvidarse del otro — porque las dos
/// versiones de cada texto están en la misma línea.
///
/// <c>Current</c> se fija una sola vez al arrancar (<c>App.OnStartup</c>), antes de construir
/// cualquier ventana, a partir de <c>AppSettings.Language</c>. Los enlaces <c>{x:Static}</c> del
/// XAML se resuelven en el momento en que cada ventana se construye — por eso un cambio de idioma
/// en Ajustes no se ve en las ventanas ya abiertas hasta reiniciar la app: no hay nada más simple y
/// consistente que ofrecer sin meter un sistema de notificación de cambios en cada TextBlock.
/// </summary>
public static class Strings
{
    /// <summary>Código de <see cref="UiLanguages"/>. Por defecto inglés; <c>App.OnStartup</c> lo resuelve de verdad.</summary>
    public static string Current { get; set; } = "en";

    // Orden fijo: inglés, español, alemán, francés, portugués (de Brasil), italiano, japonés, chino simplificado. Una traducción que falte
    // cae al inglés, nunca a un texto vacío.
    private static string T(string en, string es, string? de = null, string? fr = null, string? pt = null, string? it = null, string? ja = null, string? zh = null) => Current switch
    {
        "es" => es,
        "de" => de ?? en,
        "fr" => fr ?? en,
        "pt" => pt ?? en,
        "it" => it ?? en,
        "ja" => ja ?? en,
        "zh" => zh ?? en,
        _ => en
    };

    // --- General / compartido entre ventanas -----------------------------------------------------

    public static string AppName => BrandIdentity.AppName;
    public static string ReminderToastTitle => T("Reminder", "Recordatorio",
        "Erinnerung", "Rappel", "Lembrete", "Promemoria", "リマインダー", "提醒");
    public static string ReminderIncludeTasksCheckbox => T("Show pending tasks in the reminder", "Mostrar las tareas pendientes en el recordatorio",
        "Offene Aufgaben in der Erinnerung anzeigen", "Afficher les tâches en attente dans le rappel", "Mostrar as tarefas pendentes no lembrete", "Mostra le attività in sospeso nel promemoria", "リマインダーに未完了のタスクを表示する", "在提醒中显示待办任务");
    public static string ReminderIncludeTasksHint => T("The reminder is always for the whole note. This only decides whether its notification lists the first tasks left to do.",
        "El recordatorio es siempre de la nota entera. Esto solo decide si el aviso enseña las primeras tareas que quedan por hacer.",
        "Die Erinnerung gilt immer für die ganze Notiz. Das entscheidet nur, ob die Benachrichtigung die ersten offenen Aufgaben auflistet.",
        "Le rappel concerne toujours toute la note. Cela décide seulement si la notification liste les premières tâches restantes.",
        "O lembrete é sempre da nota inteira. Isto só decide se o aviso lista as primeiras tarefas que faltam.", "Il promemoria riguarda sempre l'intera nota. Qui si decide solo se la notifica elenca le prime attività ancora da fare.", "リマインダーは常にノート全体が対象です。ここでは、通知に残りの最初のタスクを一覧表示するかどうかだけを決めます。", "提醒始终针对整条笔记。这里只决定通知中是否列出前几项尚未完成的任务。");
    public static string SkinColorNotice(SkinColorNoticeKind kind) => kind switch
    {
        SkinColorNoticeKind.ColorsNotShown => T(
            "This look doesn't show note colors.",
            "Este aspecto no muestra los colores de las notas.",
            "Dieses Aussehen zeigt keine Notizfarben.",
            "Cet aspect n'affiche pas les couleurs des notes.",
            "Este visual não mostra as cores das notas.", "Questo aspetto non mostra i colori delle note.", "このデザインではノートの色は表示されません。", "此外观不显示笔记颜色。"),
        SkinColorNoticeKind.ChannelColors => T(
            "With this look each note takes the color of its channel; to use one color, turn on \"same color for every note\".",
            "Con este aspecto cada nota toma el color de su canal; para usar un color, activa \"mismo color en todas las notas\".",
            "Mit diesem Aussehen übernimmt jede Notiz die Farbe ihres Kanals; für eine einheitliche Farbe \"gleiche Farbe für alle Notizen\" aktivieren.",
            "Avec cet aspect, chaque note prend la couleur de son canal ; pour une seule couleur, activez « même couleur pour toutes les notes ».",
            "Com este visual cada nota usa a cor do seu canal; para usar uma cor, ative \"mesma cor em todas as notas\".", "Con questo aspetto ogni nota prende il colore del suo canale; per usare un solo colore, attiva \"stesso colore per tutte le note\".", "このデザインでは、各ノートがそのチャンネルの色になります。1色にしたい場合は「すべてのノートを同じ色にする」をオンにしてください。", "使用此外观时，每条笔记采用其频道的颜色；若要使用单一颜色，请开启“所有笔记使用同一颜色”。"),
        _ => "",
    };
    // --- Sonidos ---
    public static string SoundsEnabledCheckbox => T("Play sounds", "Activar sonidos", "Töne abspielen", "Activer les sons", "Ativar sons", "Riproduci suoni", "サウンドを再生する", "播放声音");
    public static string SoundsHint => T(
        "Off by default. Each event has its own sound, or none: turn the switch off to mute everything at once.",
        "Apagado de fábrica. Cada evento tiene su propio sonido, o ninguno: apaga el interruptor para silenciar todo de golpe.",
        "Standardmäßig aus. Jedes Ereignis hat seinen eigenen Ton oder keinen: Schalter ausschalten, um alles stummzuschalten.",
        "Désactivé par défaut. Chaque événement a son propre son, ou aucun : désactivez l'interrupteur pour tout couper d'un coup.",
        "Desligado por padrão. Cada evento tem seu próprio som, ou nenhum: desligue o interruptor para silenciar tudo de uma vez.", "Disattivato per impostazione predefinita. Ogni evento ha il suo suono, oppure nessuno: disattiva l'interruttore per silenziare tutto in una volta.", "初期設定ではオフです。イベントごとに専用のサウンドを設定できます（なしも可）。スイッチをオフにすると、すべてをまとめてミュートできます。", "默认关闭。每个事件都有各自的声音，也可以不设声音：关闭开关即可一次性全部静音。");
    public static string SoundEventName(SoundEvent soundEvent) => soundEvent switch
    {
        SoundEvent.Reminder => T("Reminder", "Recordatorio", "Erinnerung", "Rappel", "Lembrete", "Promemoria", "リマインダー", "提醒"),
        SoundEvent.SyncDone => T("Sync finished", "Sincronización terminada", "Synchronisierung abgeschlossen", "Synchronisation terminée", "Sincronização concluída", "Sincronizzazione completata", "同期が完了しました", "同步完成"),
        SoundEvent.SyncFailed => T("Sync failed", "Sincronización fallida", "Synchronisierung fehlgeschlagen", "Échec de la synchronisation", "Falha na sincronização", "Sincronizzazione non riuscita", "同期に失敗しました", "同步失败"),
        SoundEvent.NoteCreated => T("New note", "Nota nueva", "Neue Notiz", "Nouvelle note", "Nova nota", "Nuova nota", "新しいノート", "新笔记"),
        SoundEvent.NoteArchived => T("Note archived", "Nota archivada", "Notiz archiviert", "Note archivée", "Nota arquivada", "Nota archiviata", "ノートをアーカイブしました", "笔记已归档"),
        SoundEvent.NoteOpened => T("Note opened", "Nota abierta", "Notiz geöffnet", "Note ouverte", "Nota aberta", "Nota aperta", "ノートを開きました", "笔记已打开"),
        SoundEvent.NoteClosed => T("Note closed", "Nota cerrada", "Notiz geschlossen", "Note fermée", "Nota fechada", "Nota chiusa", "ノートを閉じました", "笔记已关闭"),
        SoundEvent.TaskChecked => T("Task checked", "Casilla marcada", "Aufgabe abgehakt", "Case cochée", "Caixa marcada", "Attività completata", "タスクを完了しました", "任务已勾选"),
        SoundEvent.NoteDeleted => T("Note deleted", "Nota borrada", "Notiz gelöscht", "Note supprimée", "Nota excluída", "Nota eliminata", "ノートを削除しました", "笔记已删除"),
        SoundEvent.Typing => T("Typing", "Escribir", "Tippen", "Saisie", "Digitação", "Digitazione", "入力", "输入"),
        SoundEvent.TextDeleted => T("Deleting text", "Borrar texto", "Text löschen", "Effacement du texte", "Apagar texto", "Cancellazione del testo", "テキストの削除", "删除文字"),
        _ => "",
    };
    public static string SoundChoiceName(SoundChoice choice) => choice switch
    {
        SoundChoice.None => T("No sound", "Sin sonido", "Kein Ton", "Aucun son", "Sem som", "Nessun suono", "サウンドなし", "无声音"),
        SoundChoice.Asterisk => T("Windows: information", "Windows: información", "Windows: Information", "Windows : information", "Windows: informação", "Windows: informazione", "Windows: 情報", "Windows：信息"),
        SoundChoice.Exclamation => T("Windows: warning", "Windows: aviso", "Windows: Warnung", "Windows : avertissement", "Windows: aviso", "Windows: avviso", "Windows: 警告", "Windows：警告"),
        SoundChoice.Beep => T("Windows: beep", "Windows: pitido", "Windows: Signalton", "Windows : bip", "Windows: bipe", "Windows: segnale acustico", "Windows: ビープ音", "Windows：蜂鸣声"),
        SoundChoice.Hand => T("Windows: error", "Windows: error", "Windows: Fehler", "Windows : erreur", "Windows: erro", "Windows: errore", "Windows: エラー", "Windows：错误"),
        SoundChoice.Question => T("Windows: question", "Windows: pregunta", "Windows: Frage", "Windows : question", "Windows: pergunta", "Windows: domanda", "Windows: 質問", "Windows：询问"),
        SoundChoice.File => T("A .wav file…", "Un archivo .wav…", "Eine .wav-Datei…", "Un fichier .wav…", "Um arquivo .wav…", "Un file .wav…", ".wav ファイル…", ".wav 文件…"),
        SoundChoice.PageTurn => T("Aldune: turning a page", "Aldune: pasar hoja", "Aldune: Seite umblättern", "Aldune : tourner la page", "Aldune: virar a página", "Aldune: pagina che si volta", "Aldune: ページをめくる音", "Aldune：翻页声"),
        SoundChoice.PaperFold => T("Aldune: folding paper", "Aldune: papel que se pliega", "Aldune: Papier falten", "Aldune : papier qui se plie", "Aldune: papel dobrando", "Aldune: carta che si piega", "Aldune: 紙を折る音", "Aldune：折纸声"),
        SoundChoice.PenTap => T("Aldune: pen tap", "Aldune: toque de pluma", "Aldune: Federtupfer", "Aldune : touche de plume", "Aldune: toque de caneta", "Aldune: colpetto di penna", "Aldune: ペンで軽く叩く音", "Aldune：笔尖轻点声"),
        SoundChoice.PaperCrumple => T("Aldune: crumpling paper", "Aldune: papel que se arruga", "Aldune: Papier zerknüllen", "Aldune : papier froissé", "Aldune: papel amassando", "Aldune: carta accartocciata", "Aldune: 紙を丸める音", "Aldune：揉纸声"),
        SoundChoice.PenScratch => T("Aldune: pen scratch", "Aldune: rasguño de pluma", "Aldune: Federkratzen", "Aldune : grattement de plume", "Aldune: rabisco de caneta", "Aldune: graffio di penna", "Aldune: ペンで引っかく音", "Aldune：笔尖划过声"),
        SoundChoice.Eraser => T("Aldune: eraser", "Aldune: goma de borrar", "Aldune: Radiergummi", "Aldune : gomme", "Aldune: borracha", "Aldune: gomma", "Aldune: 消しゴム", "Aldune：橡皮擦声"),
        _ => "",
    };
    public static string SoundFileChoiceName(string name) => T($"File: {name}", $"Archivo: {name}", $"Datei: {name}", $"Fichier : {name}", $"Arquivo: {name}", $"File: {name}", $"ファイル: {name}", $"文件：{name}");
    // --- Copia automática -----------------------------------------------------------------------------
    public static string AutoExportCheckbox => T("Automatic copy of my notes in a folder", "Copia automática de mis notas en una carpeta", "Automatische Kopie meiner Notizen in einem Ordner", "Copie automatique de mes notes dans un dossier", "Cópia automática das minhas notas em uma pasta", "Copia automatica delle mie note in una cartella", "ノートをフォルダーに自動コピー", "自动将我的笔记复制到文件夹");
    public static string AutoExportHint => T(
        "Off by default. Writes one Markdown file per note a few seconds after each change and when you quit. Aldune only creates and rewrites its own files and never deletes anything: removed notes move to a _eliminadas folder, and a file you edited by hand is kept (the new copy is saved beside it). Notes with a password are left out. These files are NOT encrypted: choose the folder knowing that.",
        "Apagada de fábrica. Escribe un archivo Markdown por nota unos segundos después de cada cambio y al cerrar. Aldune solo crea y reescribe sus propios archivos y nunca borra nada: las notas eliminadas pasan a la carpeta _eliminadas, y un archivo que hayas editado a mano se respeta (la copia nueva se guarda a su lado). Las notas con contraseña quedan fuera. Estos archivos NO están cifrados: elige la carpeta sabiéndolo.",
        "Standardmäßig aus. Schreibt wenige Sekunden nach jeder Änderung und beim Beenden eine Markdown-Datei pro Notiz. Aldune erstellt und überschreibt nur eigene Dateien und löscht nie etwas: entfernte Notizen wandern in den Ordner _eliminadas, und eine von Hand bearbeitete Datei bleibt erhalten (die neue Kopie wird daneben gespeichert). Notizen mit Passwort bleiben außen vor. Diese Dateien sind NICHT verschlüsselt: Wähle den Ordner mit diesem Wissen.",
        "Désactivée par défaut. Écrit un fichier Markdown par note quelques secondes après chaque modification et à la fermeture. Aldune ne crée et ne réécrit que ses propres fichiers et ne supprime jamais rien : les notes supprimées vont dans le dossier _eliminadas, et un fichier modifié à la main est conservé (la nouvelle copie est enregistrée à côté). Les notes protégées par mot de passe sont exclues. Ces fichiers ne sont PAS chiffrés : choisissez le dossier en le sachant.",
        "Desligada por padrão. Grava um arquivo Markdown por nota alguns segundos após cada alteração e ao fechar. O Aldune só cria e reescreve os próprios arquivos e nunca apaga nada: as notas removidas vão para a pasta _eliminadas, e um arquivo editado à mão é preservado (a cópia nova é salva ao lado). Notas com senha ficam de fora. Esses arquivos NÃO são criptografados: escolha a pasta sabendo disso.", "Disattivata per impostazione predefinita. Scrive un file Markdown per nota pochi secondi dopo ogni modifica e quando esci. Aldune crea e riscrive solo i propri file e non cancella mai nulla: le note rimosse vengono spostate in una cartella _eliminadas e un file che hai modificato a mano viene conservato (la nuova copia viene salvata accanto). Le note con password sono escluse. Questi file NON sono cifrati: scegli la cartella tenendone conto.", "初期設定ではオフです。変更の数秒後と終了時に、ノートごとに 1 つの Markdown ファイルを書き出します。Aldune は自分のファイルの作成と上書きだけを行い、何も削除しません。削除したノートは _eliminadas フォルダーに移され、手動で編集したファイルは残されます（新しいコピーはその横に保存されます）。パスワード付きのノートは対象外です。これらのファイルは暗号化されていません。その点を理解したうえでフォルダーを選んでください。", "默认关闭。每次修改几秒后以及退出时，为每条笔记写出一个 Markdown 文件。Aldune 只创建和重写自己的文件，绝不删除任何内容：被移除的笔记会移到 _eliminadas 文件夹，您手动编辑过的文件会被保留（新副本保存在它旁边）。设有密码的笔记不会包含在内。这些文件没有加密：请在了解这一点的前提下选择文件夹。");
    public static string AutoExportChooseFolder => T("Choose folder…", "Elegir carpeta…", "Ordner wählen…", "Choisir un dossier…", "Escolher pasta…", "Scegli cartella…", "フォルダーを選択…", "选择文件夹…");
    public static string AutoExportNoFolder => T("No folder chosen", "Ninguna carpeta elegida", "Kein Ordner gewählt", "Aucun dossier choisi", "Nenhuma pasta escolhida", "Nessuna cartella scelta", "フォルダーが選択されていません", "未选择文件夹");
    public static string AutoExportArchivedCheckbox => T("Include archived notes", "Incluir las notas archivadas", "Archivierte Notizen einbeziehen", "Inclure les notes archivées", "Incluir as notas arquivadas", "Includi le note archiviate", "アーカイブしたノートを含める", "包含已归档的笔记");
    public static string AutoExportFailed(string error) => T($"The last copy failed: {error}", $"La última copia falló: {error}", $"Die letzte Kopie ist fehlgeschlagen: {error}", $"La dernière copie a échoué : {error}", $"A última cópia falhou: {error}", $"L'ultima copia non è riuscita: {error}", $"直前のコピーに失敗しました: {error}", $"上一次复制失败：{error}");
    public static string SoundVolumeLabel => T("Volume", "Volumen", "Lautstärke", "Volume", "Volume", "Volume", "音量", "音量");
    public static string SoundPaperAndPenButton => T("Use the suggested sounds", "Usar los sonidos sugeridos", "Empfohlene Töne verwenden", "Utiliser les sons suggérés", "Usar os sons sugeridos", "Usa i suoni suggeriti", "おすすめのサウンドを使う", "使用推荐的声音");
    public static string SoundTest => T("Test", "Probar", "Testen", "Tester", "Testar", "Prova", "テスト", "试听");
    public static string SoundFileFilter => T("WAV sound", "Sonido WAV", "WAV-Ton", "Son WAV", "Som WAV", "Suono WAV", "WAV サウンド", "WAV 声音") + " (*.wav)|*.wav";
    public static string SoundFileRejected => T(
        "Only .wav files up to 5 MB can be used as a sound.",
        "Solo se pueden usar como sonido archivos .wav de hasta 5 MB.",
        "Als Ton sind nur .wav-Dateien bis 5 MB möglich.",
        "Seuls les fichiers .wav jusqu'à 5 Mo peuvent servir de son.",
        "Só arquivos .wav de até 5 MB podem ser usados como som.", "Come suono si possono usare solo file .wav fino a 5 MB.", "サウンドに使えるのは 5 MB までの .wav ファイルだけです。", "只能使用不超过 5 MB 的 .wav 文件作为声音。");
    public static string ReminderSnooze10 => T("Snooze 10 min", "Posponer 10 min", "10 Min. später", "Reporter de 10 min", "Adiar 10 min", "Posticipa di 10 min", "10 分後に再通知", "10 分钟后再提醒");
    public static string ReminderSnooze60 => T("Snooze 1 h", "Posponer 1 h", "1 Std. später", "Reporter d'1 h", "Adiar 1 h", "Posticipa di 1 h", "1 時間後に再通知", "1 小时后再提醒");
    public static string ReminderOpenNote => T("Open note", "Abrir nota",
        "Notiz öffnen", "Ouvrir la note", "Abrir nota", "Apri nota", "ノートを開く", "打开笔记");
    public static string ReminderShowNotes => T("Show notes", "Ver notas",
        "Notizen anzeigen", "Afficher les notes", "Ver notas", "Mostra le note", "ノートを表示", "显示笔记");
    public static string WelcomeCreateNote => T("Write a note", "Escribir una nota", "Notiz schreiben", "Écrire une note", "Escrever uma nota", "Scrivi una nota", "ノートを書く", "写笔记");
    public static string ReminderPendingTasks(int pending, IReadOnlyList<string> first)
    {
        var list = string.Join(", ", first) + (pending > first.Count ? "…" : "");
        return T($"Still to do ({pending}): {list}", $"Falta ({pending}): {list}",
            $"Noch zu erledigen ({pending}): {list}",
            $"Reste à faire ({pending}) : {list}",
            $"Ainda por fazer ({pending}): {list}", $"Ancora da fare ({pending}): {list}", $"残り {pending} 件: {list}", $"还剩 {pending} 项：{list}");
    }
    public static string ReminderManyDue(int count) => T($"{count} reminders pending", $"{count} recordatorios pendientes",
        $"{count} Erinnerungen ausstehend", $"{count} rappels en attente", $"{count} lembretes pendentes", $"{count} promemoria in sospeso", $"{count} 件のリマインダーが保留中", $"{count} 个提醒待处理");
    public static string Cut => T("Cut", "Cortar",
        "Ausschneiden", "Couper", "Recortar", "Taglia", "切り取り", "剪切");
    public static string Copy => T("Copy", "Copiar",
        "Kopieren", "Copier", "Copiar", "Copia", "コピー", "复制");
    public static string Paste => T("Paste", "Pegar",
        "Einfügen", "Coller", "Colar", "Incolla", "貼り付け", "粘贴");
    public static string Archive => T("Archive", "Archivar",
        "Archivieren", "Archiver", "Arquivar", "Archivia", "アーカイブ", "归档");
    public static string Restore => T("Restore", "Restaurar",
        "Wiederherstellen", "Restaurer", "Restaurar", "Ripristina", "元に戻す", "恢复");
    public static string MoveToTrash => T("Move to trash", "Mover a la papelera",
        "In den Papierkorb verschieben", "Déplacer vers la corbeille", "Mover para a lixeira", "Sposta nel cestino", "ごみ箱に移動", "移到回收站");
    public static string Trash => T("Trash", "Papelera",
        "Papierkorb", "Corbeille", "Lixeira", "Cestino", "ごみ箱", "回收站");
    public static string Archived => T("Archived", "Archivada",
        "Archiviert", "Archivée", "Arquivada", "Archiviate", "アーカイブ済み", "已归档");

    /// <summary>
    /// El título que muestran la pestaña del dock y la barra de tareas para una nota sin texto
    /// todavía. Se copia a <see cref="Aldune.Core.NoteTitleHelper.PlaceholderTitle"/> al arrancar
    /// (Core no depende de idiomas) — ver <c>App.OnStartup</c>.
    /// </summary>
    public static string NewNotePlaceholder => T("Untitled", "Sin título",
        "Ohne Titel", "Sans titre", "Sem título", "Senza titolo", "無題", "无标题");

    // --- Ventana de nota --------------------------------------------------------------------------

    public static string TitlePlaceholder => T("Title", "Título",
        "Titel", "Titre", "Título", "Titolo", "タイトル", "标题");
    public static string BodyPlaceholder => T("Write something…  ·  Ctrl+L for a task", "Escribe algo…  ·  Ctrl+L para una tarea",
        "Schreib etwas…  ·  Ctrl+L für eine Aufgabe",
        "Écrivez quelque chose…  ·  Ctrl+L pour une tâche",
        "Escreva algo…  ·  Ctrl+L para uma tarefa", "Scrivi qualcosa…  ·  Ctrl+L per un'attività", "何か書いてください…  ·  Ctrl+L でタスクに", "写点什么吧…  ·  Ctrl+L 转为任务");
    public static string MoreActionsTooltip => T("More actions", "Más acciones",
        "Weitere Aktionen", "Plus d'actions", "Mais ações", "Altre azioni", "その他の操作", "更多操作");
    public static string CloseTooltip => T("Close (Esc)", "Cerrar (Esc)",
        "Schließen (Esc)", "Fermer (Esc)", "Fechar (Esc)", "Chiudi (Esc)", "閉じる (Esc)", "关闭 (Esc)");
    public static string ConvertToTask => T("Convert to task", "Convertir en tarea",
        "In Aufgabe umwandeln", "Convertir en tâche", "Converter em tarefa", "Converti in attività", "タスクに変換", "转换为任务");
    public static string ConvertToBullet => T("Convert to list", "Convertir en lista",
        "In Liste umwandeln", "Convertir en liste", "Converter em liste", "Converti in elenco", "リストに変換", "转换为列表");
    public static string UncheckAllTasks => T("Uncheck all", "Desmarcar todas",
        "Alle abwählen", "Tout décocher", "Desmarcar todas", "Deseleziona tutto", "すべてのチェックを外す", "取消全部勾选");
    public static string RemoveCheckedTasks => T("Remove checked tasks", "Borrar las tareas hechas",
        "Erledigte Aufgaben entfernen", "Supprimer les tâches terminées", "Remover tarefas concluídas", "Rimuovi le attività completate", "完了したタスクを削除", "删除已勾选的任务");
    public static string AllTasksDone => T("✓ All done", "✓ Todo hecho",
        "✓ Alles erledigt", "✓ Tout est fait", "✓ Tudo pronto", "✓ Tutto fatto", "✓ すべて完了", "✓ 全部完成");
    public static string CustomColor => T("Choose another color…", "Elegir otro color…",
        "Andere Farbe wählen…", "Choisir une autre couleur…", "Escolher outra cor…", "Scegli un altro colore…", "別の色を選択…", "选择其他颜色…");
    public static string CustomColorContrastError => T(
        "Enter a valid HEX color.",
        "Escribe un color HEX válido.",
        "Gib eine gültige HEX-Farbe ein.", "Entrez une couleur HEX valide.", "Digite uma cor HEX válida.", "Inserisci un colore HEX valido.", "有効な HEX カラーを入力してください。", "请输入有效的 HEX 颜色。");
    public static string CustomColorWindowTitle => T("Custom note color", "Color personalizado de la nota",
        "Benutzerdefinierte Notizfarbe", "Couleur de note personnalisée", "Cor personalizada da nota", "Colore personalizzato della nota", "ノートのカスタムカラー", "自定义笔记颜色");
    public static string CustomColorWindowHint => T(
        "Text color adapts to keep your note readable.",
        "El color del texto se adapta para que la nota siga siendo legible.",
        "Die Textfarbe passt sich an, damit deine Notiz lesbar bleibt.",
        "La couleur du texte s'adapte pour que votre note reste lisible.",
        "A cor do texto se adapta para manter sua nota legível.", "Il colore del testo si adatta per mantenere leggibile la nota.", "ノートが読みやすいように、文字色は自動で調整されます。", "文字颜色会自动调整，以保证笔记清晰易读。");
    public static string CustomColorPreview => T("Preview", "Vista previa",
        "Vorschau", "Aperçu", "Visualização", "Anteprima", "プレビュー", "预览");
    public static string CustomColorSpectrumHint => T(
        "Pick a tone visually, then fine-tune it below.",
        "Elige un tono visualmente y ajústalo debajo.",
        "Wähle visuell einen Farbton und passe ihn unten an.",
        "Choisissez une nuance visuellement, puis ajustez-la ci-dessous.",
        "Escolha um tom visualmente e ajuste-o abaixo.", "Scegli un tono visivamente, poi rifiniscilo qui sotto.", "色合いを視覚的に選び、下で微調整します。", "先直观地挑选色调，再在下方微调。");
    public static string CustomColorHexLabel => T("HEX color", "Color HEX",
        "HEX-Farbe", "Couleur HEX", "Cor HEX", "Colore HEX", "HEX カラー", "HEX 颜色");
    public static string CustomColorRgbLabel => T("Fine tune with RGB", "Ajuste fino con RGB",
        "Feinabstimmung mit RGB", "Affiner avec RVB", "Ajuste fino com RGB", "Rifinisci con RGB", "RGB で微調整", "用 RGB 微调");
    public static string CustomColorReadable => T("Readable text", "Texto legible",
        "Lesbarer Text", "Texte lisible", "Texto legível", "Testo leggibile", "読みやすい文字", "清晰的文字");
    public static string CustomColorInvalidHex => T("Enter a color like #F5E3B3.", "Escribe un color como #F5E3B3.",
        "Gib eine Farbe wie #F5E3B3 ein.",
        "Entrez une couleur comme #F5E3B3.",
        "Digite uma cor como #F5E3B3.", "Inserisci un colore come #F5E3B3.", "#F5E3B3 のような色を入力してください。", "请输入类似 #F5E3B3 的颜色。");
    public static string DialogOk => T("OK", "Aceptar",
        "OK", "OK", "OK", "OK", "OK", "确定");
    public static string DialogCancel => T("Cancel", "Cancelar",
        "Abbrechen", "Annuler", "Cancelar", "Annulla", "キャンセル", "取消");
    public static string DialogYes => T("Yes", "Sí",
        "Ja", "Oui", "Sim", "Sì", "はい", "是");
    public static string DialogNo => T("No", "No",
        "Nein", "Non", "Não", "No", "いいえ", "否");
    public static string CustomColorCancel => T("Cancel", "Cancelar",
        "Abbrechen", "Annuler", "Cancelar", "Annulla", "キャンセル", "取消");
    public static string CustomColorApply => T("Use this color", "Usar este color",
        "Diese Farbe verwenden", "Utiliser cette couleur", "Usar esta cor", "Usa questo colore", "この色を使う", "使用此颜色");
    // Not «Restore size»: the same menu has «Restore» (out of the archive or the trash), and the two read as one action.
    public static string RestoreSize => T("Back to the original size", "Volver al tamaño inicial",
        "Zurück zur ursprünglichen Größe", "Revenir à la taille d'origine", "Voltar ao tamanho inicial", "Torna alla dimensione iniziale", "最初のサイズに戻す", "恢复为初始大小");
    public static string ReturnToDock => T("Return next to the dock", "Volver junto al dock",
        "Zurück neben das Dock", "Remettre près du dock", "Voltar para junto do dock", "Torna accanto al dock", "ドックの横に戻す", "回到程序坞旁边");
    public static string ExportToMarkdown => T("Export to Markdown", "Exportar a Markdown",
        "Nach Markdown exportieren", "Exporter vers Markdown", "Exportar para Markdown", "Esporta in Markdown", "Markdown にエクスポート", "导出为 Markdown");
    public static string MarkdownFileFilter => T("Markdown file (*.md)|*.md", "Archivo Markdown (*.md)|*.md",
        "Markdown-Datei (*.md)|*.md", "Fichier Markdown (*.md)|*.md", "Arquivo Markdown (*.md)|*.md", "File Markdown (*.md)|*.md", "Markdown ファイル (*.md)|*.md", "Markdown 文件 (*.md)|*.md");

    // --- Actualizaciones ---------------------------------------------------------------------------

    public static string TrayCheckForUpdates => T("Check for updates…", "Buscar actualizaciones…",
        "Nach Updates suchen…", "Rechercher des mises à jour…", "Verificar atualizações…", "Cerca aggiornamenti…", "アップデートを確認…", "检查更新…");
    public static string CheckForUpdatesAutomaticallyCheckbox => T("Check for new versions automatically", "Buscar versiones nuevas automáticamente",
        "Automatisch nach neuen Versionen suchen",
        "Rechercher automatiquement les nouvelles versions",
        "Verificar novas versões automaticamente", "Cerca automaticamente nuove versioni", "新しいバージョンを自動的に確認する", "自动检查新版本");
    public static string CheckForUpdatesAutomaticallyHint => T("Once a day Aldune asks GitHub for the list of releases. Nothing about you or your notes is sent. Turned off, it only checks when you press the button.", "Una vez al día Aldune pide a GitHub la lista de versiones publicadas. No se envía nada tuyo ni de tus notas. Si lo desactivas, solo se comprueba al pulsar el botón.",
        "Einmal täglich fragt Aldune bei GitHub nach der Liste veröffentlichter Versionen. Es werden keine Daten über dich oder deine Notizen gesendet. Wenn deaktiviert, wird nur geprüft, wenn du auf die Schaltfläche klickst.",
        "Une fois par jour, Aldune demande à GitHub la liste des versions publiées. Rien sur vous ou vos notes n'est envoyé. Si désactivé, la vérification ne se fait que lorsque vous appuyez sur le bouton.",
        "Uma vez por dia o Aldune consulta o GitHub para obter a lista de versões. Nada sobre você ou suas notas é enviado. Quando desativado, só verifica ao clicar no botão.", "Una volta al giorno Aldune chiede a GitHub l'elenco delle versioni. Non viene inviato nulla su di te o sulle tue note. Se è disattivato, controlla solo quando premi il pulsante.", "1 日に 1 回、Aldune が GitHub にリリース一覧を問い合わせます。あなたやノートに関する情報は一切送信されません。オフの場合は、ボタンを押したときだけ確認します。", "Aldune 每天会向 GitHub 请求一次发布列表，不会发送任何关于您或您笔记的信息。关闭后，只有按下按钮时才会检查。");
    // --- Exportar e importar la configuración (Ajustes, Acerca de) -----------------------------------

    public static string ConfigSectionTitle => T("Configuration", "Configuración",
        "Konfiguration", "Configuration", "Configuração", "Configurazione", "設定ファイル", "配置");
    public static string ConfigAboutHint => T(
        "Save your appearance and settings to a file, or load them from one: to use them on another computer or to come back to them later.",
        "Guarda tu aspecto y tus ajustes en un archivo, o cárgalos desde uno: para usarlos en otro equipo o volver a ellos más adelante.",
        "Speichere Erscheinungsbild und Einstellungen in einer Datei oder lade sie aus einer Datei: für einen anderen Computer oder um später darauf zurückzukommen.",
        "Enregistrez votre apparence et vos paramètres dans un fichier, ou chargez-les depuis un fichier : pour les utiliser sur un autre ordinateur ou y revenir plus tard.",
        "Salve sua aparência e suas configurações em um arquivo, ou carregue-as de um arquivo: para usá-las em outro computador ou voltar a elas mais tarde.", "Salva aspetto e impostazioni in un file, oppure caricali da uno: per usarli su un altro computer o ritrovarli più avanti.", "外観と設定をファイルに保存したり、ファイルから読み込んだりします。別のパソコンで使う場合や、後で元に戻す場合に便利です。", "将您的外观和设置保存到文件，或从文件中载入：可在另一台电脑上使用，或日后恢复。");
    public static string ConfigExportButton => T("Export settings…", "Exportar configuración…",
        "Einstellungen exportieren…", "Exporter la configuration…", "Exportar configuração…", "Esporta impostazioni…", "設定をエクスポート…", "导出设置…");
    public static string ConfigImportButton => T("Import settings…", "Importar configuración…",
        "Einstellungen importieren…", "Importer la configuration…", "Importar configuração…", "Importa impostazioni…", "設定をインポート…", "导入设置…");
    public static string ConfigExportTitle => T("Export settings", "Exportar configuración",
        "Einstellungen exportieren", "Exporter la configuration", "Exportar configuração", "Esporta impostazioni", "設定のエクスポート", "导出设置");
    public static string ConfigExportHint => T(
        "Saves your choices to a file you can import on another computer. Sync settings, keys and passwords, the chosen screen and note positions are never included.",
        "Guarda tus preferencias en un archivo que puedes importar en otro equipo. La sincronización, las claves y contraseñas, la pantalla elegida y las posiciones de las notas nunca se incluyen.",
        "Speichert deine Einstellungen in einer Datei, die du auf einem anderen Computer importieren kannst. Synchronisierung, Schlüssel und Passwörter, der gewählte Bildschirm und die Notizpositionen werden nie exportiert.",
        "Enregistre vos préférences dans un fichier que vous pouvez importer sur un autre ordinateur. La synchronisation, les clés et mots de passe, l'écran choisi et la position des notes ne sont jamais inclus.",
        "Salva suas preferências em um arquivo que você pode importar em outro computador. A sincronização, as chaves e senhas, a tela escolhida e as posições das notas nunca são incluídas.", "Salva le tue scelte in un file che puoi importare su un altro computer. Le impostazioni di sincronizzazione, le chiavi e le password, lo schermo scelto e le posizioni delle note non sono mai incluse.", "選択内容を、別のパソコンでインポートできるファイルに保存します。同期の設定、キー、パスワード、選択した画面、ノートの位置は含まれません。", "将您的选择保存到一个文件中，可在另一台电脑上导入。同步设置、密钥和密码、所选屏幕以及笔记位置不会包含在内。");
    public static string ConfigSectionAppearance => T("Appearance", "Aspecto",
        "Erscheinungsbild", "Apparence", "Aparência", "Aspetto", "外観", "外观");
    public static string ConfigSectionAppearanceHint => T(
        "Look, colors, corners, sync signal, note theme and your own themes.",
        "Aspecto, colores, esquinas, señal de sincronización, tema de notas y temas propios.",
        "Aussehen, Farben, Ecken, Sync-Signal, Notizthema und eigene Themen.",
        "Apparence, couleurs, coins, signal de synchronisation, thème des notes et thèmes personnalisés.",
        "Aparência, cores, cantos, sinal de sincronização, tema das notas e temas próprios.", "Stile, colori, angoli, segnale di sincronizzazione, tema delle note e temi personalizzati.", "デザイン、色、角、同期の表示、ノートのテーマ、独自のテーマ。", "样式、颜色、边角、同步指示、笔记主题和您自己的主题。");
    public static string ConfigSectionSettings => T("Settings", "Ajustes",
        "Einstellungen", "Paramètres", "Configurações", "Impostazioni", "設定", "设置");
    public static string ConfigSectionSettingsHint => T(
        "Language, shortcuts, dock, tasks, trash and more.",
        "Idioma, atajos, dock, tareas, papelera y más.",
        "Sprache, Tastenkürzel, Dock, Aufgaben, Papierkorb und mehr.",
        "Langue, raccourcis, dock, tâches, corbeille et plus.",
        "Idioma, atalhos, dock, tarefas, lixeira e mais.", "Lingua, scorciatoie, dock, attività, cestino e altro.", "言語、ショートカット、ドック、タスク、ごみ箱など。", "语言、快捷键、程序坞、任务、回收站等。");
    public static string ConfigExportSave => T("Export", "Exportar",
        "Exportieren", "Exporter", "Exportar", "Esporta", "エクスポート", "导出");
    public static string ConfigExportFailed => T(
        "Couldn't save the file. Check that the location can be written to.",
        "No se pudo guardar el archivo. Comprueba que se puede escribir en esa ubicación.",
        "Die Datei konnte nicht gespeichert werden. Prüfe, ob an diesem Ort geschrieben werden darf.",
        "Impossible d'enregistrer le fichier. Vérifiez que l'on peut écrire à cet emplacement.",
        "Não foi possível salvar o arquivo. Verifique se é possível gravar nesse local.", "Impossibile salvare il file. Controlla che nella posizione si possa scrivere.", "ファイルを保存できませんでした。保存先に書き込めることを確認してください。", "无法保存文件。请检查该位置是否可写入。");
    public static string ConfigImportTitle => T("Import settings", "Importar configuración",
        "Einstellungen importieren", "Importer la configuration", "Importar configuração", "Importa impostazioni", "設定のインポート", "导入设置");
    public static string ConfigImportNoChanges => T(
        "The file has nothing different from your current settings.",
        "El archivo no trae nada distinto de tu configuración actual.",
        "Die Datei enthält nichts, was von deinen aktuellen Einstellungen abweicht.",
        "Le fichier ne contient rien de différent de votre configuration actuelle.",
        "O arquivo não traz nada diferente da sua configuração atual.", "Il file non contiene nulla di diverso dalle tue impostazioni attuali.", "このファイルには、現在の設定と異なる項目がありません。", "此文件与您当前的设置没有任何不同。");
    public static string ConfigImportSummary(int count) => count == 1
        ? T("This file changes 1 setting:", "Este archivo cambia 1 ajuste:",
            "Diese Datei ändert 1 Einstellung:", "Ce fichier modifie 1 paramètre :", "Este arquivo altera 1 configuração:", "Questo file modifica 1 impostazione:", "このファイルは 1 件の設定を変更します:", "此文件将更改 1 项设置：")
        : T($"This file changes {count} settings:", $"Este archivo cambia {count} ajustes:",
            $"Diese Datei ändert {count} Einstellungen:", $"Ce fichier modifie {count} paramètres :",
            $"Este arquivo altera {count} configurações:", $"Questo file modifica {count} impostazioni:", $"このファイルは {count} 件の設定を変更します:", $"此文件将更改 {count} 项设置：");
    public static string ConfigImportApply => T("Apply", "Aplicar",
        "Anwenden", "Appliquer", "Aplicar", "Applica", "適用", "应用");
    public static string ConfigImportClose => T("Close", "Cerrar",
        "Schließen", "Fermer", "Fechar", "Chiudi", "閉じる", "关闭");
    public static string ConfigImportRestartForLanguage => T(
        "The language changes when you restart Aldune.",
        "El idioma cambia al reiniciar Aldune.",
        "Die Sprache ändert sich beim Neustart von Aldune.",
        "La langue change au redémarrage d'Aldune.",
        "O idioma muda ao reiniciar o Aldune.", "La lingua cambia al riavvio di Aldune.", "言語の変更は Aldune を再起動すると反映されます。", "语言将在您重新启动 Aldune 后更改。");
    public static string ConfigImportBackupNote => T(
        "A copy of your current settings is saved first.",
        "Antes se guarda una copia de tu configuración actual.",
        "Vorher wird eine Kopie deiner aktuellen Einstellungen gespeichert.",
        "Une copie de votre configuration actuelle est d'abord enregistrée.",
        "Antes, uma cópia da sua configuração atual é salva.", "Prima viene salvata una copia delle tue impostazioni attuali.", "先に現在の設定のコピーを保存します。", "会先保存一份您当前设置的副本。");
    public static string ConfigImportFromVersion(string app) => T(
        $"File from Aldune {app}", $"Archivo de Aldune {app}",
        $"Datei aus Aldune {app}", $"Fichier d'Aldune {app}", $"Arquivo do Aldune {app}", $"File di Aldune {app}", $"Aldune {app} のファイル", $"来自 Aldune {app} 的文件");
    // Genérico a propósito: el detalle que da Core va en español fijo y no es para enseñarlo.
    public static string ConfigImportInvalidFile => T(
        "Couldn't read the file: it isn't a valid Aldune settings file.",
        "No se pudo leer el archivo: no es un archivo de configuración de Aldune válido.",
        "Die Datei konnte nicht gelesen werden: Es ist keine gültige Aldune-Konfigurationsdatei.",
        "Impossible de lire le fichier : ce n'est pas un fichier de configuration Aldune valide.",
        "Não foi possível ler o arquivo: não é um arquivo de configuração do Aldune válido.", "Impossibile leggere il file: non è un file di impostazioni di Aldune valido.", "ファイルを読み込めませんでした。有効な Aldune の設定ファイルではありません。", "无法读取该文件：它不是有效的 Aldune 设置文件。");
    public static string ConfigImportUnreadable => T(
        "Couldn't open the file. Check that it exists and that you have permission to read it.",
        "No se pudo abrir el archivo. Comprueba que existe y que tienes permiso para leerlo.",
        "Die Datei konnte nicht geöffnet werden. Prüfe, ob sie existiert und du sie lesen darfst.",
        "Impossible d'ouvrir le fichier. Vérifiez qu'il existe et que vous avez le droit de le lire.",
        "Não foi possível abrir o arquivo. Verifique se ele existe e se você tem permissão para lê-lo.", "Impossibile aprire il file. Controlla che esista e di avere il permesso di leggerlo.", "ファイルを開けませんでした。ファイルが存在し、読み取りの権限があることを確認してください。", "无法打开该文件。请检查文件是否存在以及您是否有读取权限。");
    public static string ConfigImportBackupFailed => T(
        "Couldn't save a copy of your current settings, so nothing was imported.",
        "No se pudo guardar una copia de tu configuración actual, así que no se ha importado nada.",
        "Es konnte keine Kopie deiner aktuellen Einstellungen gespeichert werden, daher wurde nichts importiert.",
        "Impossible d'enregistrer une copie de votre configuration actuelle : rien n'a été importé.",
        "Não foi possível salvar uma cópia da sua configuração atual, então nada foi importado.", "Impossibile salvare una copia delle tue impostazioni attuali, quindi non è stato importato nulla.", "現在の設定のコピーを保存できなかったため、何もインポートされませんでした。", "无法保存当前设置的副本，因此没有导入任何内容。");
    public static string ConfigImportSaveFailed => T(
        "The settings were applied but couldn't be saved, so they will be lost when Aldune closes.",
        "Los ajustes se aplicaron pero no se pudieron guardar, así que se perderán al cerrar Aldune.",
        "Die Einstellungen wurden angewendet, konnten aber nicht gespeichert werden und gehen beim Beenden von Aldune verloren.",
        "Les paramètres ont été appliqués mais n'ont pas pu être enregistrés : ils seront perdus à la fermeture d'Aldune.",
        "As configurações foram aplicadas, mas não puderam ser salvas, então serão perdidas ao fechar o Aldune.", "Le impostazioni sono state applicate ma non è stato possibile salvarle, quindi andranno perse alla chiusura di Aldune.", "設定は適用されましたが保存できなかったため、Aldune を閉じると失われます。", "设置已应用，但无法保存，因此在 Aldune 关闭后会丢失。");
    public static string ConfigValueOn => T("On", "Activado", "Ein", "Activé", "Ativado", "Sì", "オン", "开");
    public static string ConfigValueOff => T("Off", "Desactivado", "Aus", "Désactivé", "Desativado", "No", "オフ", "关");
    // Una sola fila por atajo en la vista previa (modificadores y tecla juntos).
    public static string ConfigFieldHotkeyCombo => T("New note shortcut (combination)", "Atajo de nota nueva (combinación)",
        "Tastenkürzel für neue Notiz (Kombination)", "Raccourci de nouvelle note (combinaison)", "Atalho de nova nota (combinação)", "Scorciatoia nuova nota (combinazione)", "新しいノートのショートカット（組み合わせ）", "新建笔记快捷键（组合键）");
    public static string ConfigFieldRecentHotkeyCombo => T("Last note shortcut (combination)", "Atajo de la última nota (combinación)",
        "Tastenkürzel für letzte Notiz (Kombination)", "Raccourci de la dernière note (combinaison)", "Atalho da última nota (combinação)", "Scorciatoia ultima nota (combinazione)", "最後のノートのショートカット（組み合わせ）", "最近笔记快捷键（组合键）");
    public static string ConfigFieldManagerHotkeyCombo => T("Open notes shortcut (combination)", "Atajo de abrir las notas (combinación)",
        "Tastenkürzel zum Öffnen der Notizen (Kombination)", "Raccourci d'ouverture des notes (combinaison)", "Atalho para abrir as notas (combinação)", "Scorciatoia apri note (combinazione)", "ノート一覧を開くショートカット（組み合わせ）", "打开笔记快捷键（组合键）");
    public static string ConfigFieldQuickFindHotkeyCombo => T("Quick find shortcut (combination)", "Atajo de búsqueda rápida (combinación)",
        "Tastenkürzel für die Schnellsuche (Kombination)", "Raccourci de recherche rapide (combinaison)", "Atalho da busca rápida (combinação)", "Scorciatoia ricerca rapida (combinazione)", "クイック検索のショートカット（組み合わせ）", "快速查找快捷键（组合键）");
    public static string ConfigImportDone => T("Settings imported.", "Configuración importada.",
        "Einstellungen importiert.", "Configuration importée.", "Configuração importada.", "Impostazioni importate.", "設定をインポートしました。", "设置已导入。");

    /// <summary>Nombre visible de cada campo del archivo de configuración (el id es la clave del JSON,
    /// ver ConfigFields). Un id desconocido se devuelve tal cual. Los de atajo llevan además la parte
    /// (modificadores / tecla) para que dos filas seguidas no se llamen igual.</summary>
    public static string ConfigFieldName(string id) => id switch
    {
        "appearance" => T("Appearance", "Aspecto", "Erscheinungsbild", "Apparence", "Aparência", "Aspetto", "外観", "外观"),
        "aspectColors" => T("Aspect colors", "Colores del aspecto", "Farben des Erscheinungsbilds", "Couleurs de l'apparence", "Cores da aparência", "Colori dell'aspetto", "デザインの色", "外观颜色"),
        "squareCorners" => T("Square corners", "Esquinas rectas", "Eckige Ecken", "Coins carrés", "Cantos retos", "Angoli squadrati", "角を四角にする", "方形边角"),
        "syncSignal" => T("Sync signal", "Señal de sincronización", "Sync-Signal", "Signal de synchronisation", "Sinal de sincronização", "Segnale di sincronizzazione", "同期の表示", "同步指示"),
        "uniformNoteColor" => T("Same color for every note", "Mismo color para todas las notas", "Gleiche Farbe für alle Notizen", "Même couleur pour toutes les notes", "Mesma cor para todas as notas", "Stesso colore per tutte le note", "すべてのノートを同じ色にする", "所有笔记使用同一颜色"),
        "noteTheme" => T("Note theme", "Tema de notas", "Notizthema", "Thème des notes", "Tema das notas", "Tema delle note", "ノートのテーマ", "笔记主题"),
        "customThemes" => T("Custom themes", "Temas propios", "Eigene Themen", "Thèmes personnalisés", "Temas próprios", "Temi personalizzati", "カスタムテーマ", "自定义主题"),
        "newNoteTone" => T("New note tone", "Tono de las notas nuevas", "Farbton neuer Notizen", "Ton des nouvelles notes", "Tom das notas novas", "Tono delle nuove note", "新しいノートのトーン", "新笔记色调"),
        "colorAssignment" => T("Color for new notes", "Color de las notas nuevas", "Farbe neuer Notizen", "Couleur des nouvelles notes", "Cor das notas novas", "Colore delle nuove note", "新しいノートの色", "新笔记的颜色"),
        "fixedNoteColor" => T("Fixed note color", "Color fijo de las notas", "Feste Notizfarbe", "Couleur fixe des notes", "Cor fixa das notas", "Colore fisso della nota", "ノートの固定色", "固定笔记颜色"),
        "language" => T("Language", "Idioma", "Sprache", "Langue", "Idioma", "Lingua", "言語", "语言"),
        "simplifiedMode" => T("Simple interface", "Interfaz simple", "Einfache Oberfläche", "Interface simple", "Interface simples", "Interfaccia semplice", "シンプルなインターフェース", "简洁界面"),
        "hotkeyEnabled" => T("New note shortcut", "Atajo de nota nueva", "Tastenkürzel für neue Notiz", "Raccourci de nouvelle note", "Atalho de nova nota", "Scorciatoia nuova nota", "新しいノートのショートカット", "新建笔记快捷键"),
        "hotkeyModifiers" => T("New note shortcut (modifier keys)", "Atajo de nota nueva (modificadores)", "Tastenkürzel für neue Notiz (Zusatztasten)", "Raccourci de nouvelle note (touches modificatrices)", "Atalho de nova nota (teclas modificadoras)", "Scorciatoia nuova nota (tasti modificatori)", "新しいノートのショートカット（修飾キー）", "新建笔记快捷键（修饰键）"),
        "hotkeyKey" => T("New note shortcut (key)", "Atajo de nota nueva (tecla)", "Tastenkürzel für neue Notiz (Taste)", "Raccourci de nouvelle note (touche)", "Atalho de nova nota (tecla)", "Scorciatoia nuova nota (tasto)", "新しいノートのショートカット（キー）", "新建笔记快捷键（按键）"),
        "recentHotkeyEnabled" => T("Last note shortcut", "Atajo de la última nota", "Tastenkürzel für letzte Notiz", "Raccourci de la dernière note", "Atalho da última nota", "Scorciatoia ultima nota", "最後のノートのショートカット", "最近笔记快捷键"),
        "recentHotkeyModifiers" => T("Last note shortcut (modifier keys)", "Atajo de la última nota (modificadores)", "Tastenkürzel für letzte Notiz (Zusatztasten)", "Raccourci de la dernière note (touches modificatrices)", "Atalho da última nota (teclas modificadoras)", "Scorciatoia ultima nota (tasti modificatori)", "最後のノートのショートカット（修飾キー）", "最近笔记快捷键（修饰键）"),
        "recentHotkeyKey" => T("Last note shortcut (key)", "Atajo de la última nota (tecla)", "Tastenkürzel für letzte Notiz (Taste)", "Raccourci de la dernière note (touche)", "Atalho da última nota (tecla)", "Scorciatoia ultima nota (tasto)", "最後のノートのショートカット（キー）", "最近笔记快捷键（按键）"),
        "managerHotkeyEnabled" => T("Open notes shortcut", "Atajo de abrir las notas", "Tastenkürzel zum Öffnen der Notizen", "Raccourci d'ouverture des notes", "Atalho para abrir as notas", "Scorciatoia apri note", "ノート一覧を開くショートカット", "打开笔记快捷键"),
        "managerHotkeyModifiers" => T("Open notes shortcut (modifier keys)", "Atajo de abrir las notas (modificadores)", "Tastenkürzel zum Öffnen der Notizen (Zusatztasten)", "Raccourci d'ouverture des notes (touches modificatrices)", "Atalho para abrir as notas (teclas modificadoras)", "Scorciatoia apri note (tasti modificatori)", "ノート一覧を開くショートカット（修飾キー）", "打开笔记快捷键（修饰键）"),
        "managerHotkeyKey" => T("Open notes shortcut (key)", "Atajo de abrir las notas (tecla)", "Tastenkürzel zum Öffnen der Notizen (Taste)", "Raccourci d'ouverture des notes (touche)", "Atalho para abrir as notas (tecla)", "Scorciatoia apri note (tasto)", "ノート一覧を開くショートカット（キー）", "打开笔记快捷键（按键）"),
        "spellCheck" => T("Check spelling", "Revisar la ortografía", "Rechtschreibung prüfen", "Vérifier l'orthographe", "Verificar a ortografia", "Controlla l'ortografia", "スペルチェック", "检查拼写"),
        "liveMarkdown" => T("Markdown as you type", "Markdown al escribir", "Markdown beim Tippen", "Markdown pendant la saisie", "Markdown ao escrever", "Markdown mentre scrivi", "入力中の Markdown 表示", "输入时的 Markdown"),
        "quickFindHotkeyEnabled" => T("Quick find shortcut", "Atajo de búsqueda rápida", "Tastenkürzel für die Schnellsuche", "Raccourci de recherche rapide", "Atalho da busca rápida", "Scorciatoia ricerca rapida", "クイック検索のショートカット", "快速查找快捷键"),
        "quickFindHotkeyModifiers" => T("Quick find shortcut (modifier keys)", "Atajo de búsqueda rápida (modificadores)", "Tastenkürzel für die Schnellsuche (Zusatztasten)", "Raccourci de recherche rapide (touches modificatrices)", "Atalho da busca rápida (teclas modificadoras)", "Scorciatoia ricerca rapida (tasti modificatori)", "クイック検索のショートカット（修飾キー）", "快速查找快捷键（修饰键）"),
        "quickFindHotkeyKey" => T("Quick find shortcut (key)", "Atajo de búsqueda rápida (tecla)", "Tastenkürzel für die Schnellsuche (Taste)", "Raccourci de recherche rapide (touche)", "Atalho da busca rápida (tecla)", "Scorciatoia ricerca rapida (tasto)", "クイック検索のショートカット（キー）", "快速查找快捷键（按键）"),
        "textScale" => T("Text size", "Tamaño del texto", "Textgröße", "Taille du texte", "Tamanho do texto", "Dimensione del testo", "文字サイズ", "文字大小"),
        "dockEdge" => T("Dock edge", "Borde del dock", "Dock-Rand", "Bord du dock", "Borda do dock", "Bordo del dock", "ドックの端", "程序坞边缘"),
        "dockView" => T("Dock view", "Vista del dock", "Dock-Ansicht", "Vue du dock", "Visualização do dock", "Vista del dock", "ドックの表示", "程序坞视图"),
        "keepDockOpen" => T("Keep dock open", "Mantener el dock abierto", "Dock geöffnet lassen", "Garder le dock ouvert", "Manter o dock aberto", "Mantieni il dock aperto", "ドックを開いたままにする", "保持程序坞展开"),
        "showNotePreview" => T("Note preview", "Vista previa de notas", "Notizvorschau", "Aperçu des notes", "Pré-visualização das notas", "Anteprima delle note", "ノートのプレビュー", "笔记预览"),
        "hideOnFullscreen" => T("Hide in fullscreen", "Ocultar a pantalla completa", "Im Vollbild ausblenden", "Masquer en plein écran", "Ocultar em tela cheia", "Nascondi a schermo intero", "全画面表示中は隠す", "全屏时隐藏"),
        "trackpadGestures" => T("Trackpad gestures", "Gestos del trackpad", "Trackpad-Gesten", "Gestes du pavé tactile", "Gestos do trackpad", "Gesti del trackpad", "トラックパッドのジェスチャー", "触控板手势"),
        "moveCompletedTasksToEnd" => T("Move completed tasks to the end", "Mover las tareas completadas al final", "Erledigte Aufgaben ans Ende verschieben", "Déplacer les tâches terminées à la fin", "Mover as tarefas concluídas para o fim", "Sposta le attività completate in fondo", "完了したタスクを末尾に移動", "将已完成的任务移到末尾"),
        "autoHideCompletedTasks" => T("Hide completed tasks automatically", "Ocultar tareas completadas automáticamente", "Erledigte Aufgaben automatisch ausblenden", "Masquer automatiquement les tâches terminées", "Ocultar tarefas concluídas automaticamente", "Nascondi automaticamente le attività completate", "完了したタスクを自動的に隠す", "自动隐藏已完成的任务"),
        "autoHideDelayValue" => T("Hide completed tasks after (amount)", "Ocultar completadas tras (cantidad)", "Erledigte nach (Anzahl) ausblenden", "Masquer les terminées après (quantité)", "Ocultar concluídas após (quantidade)", "Nascondi le attività completate dopo (quantità)", "完了したタスクを隠すまでの時間（数値）", "隐藏已完成任务的时间（数值）"),
        "autoHideDelayUnit" => T("Hide completed tasks after (unit)", "Ocultar completadas tras (unidad)", "Erledigte nach (Einheit) ausblenden", "Masquer les terminées après (unité)", "Ocultar concluídas após (unidade)", "Nascondi le attività completate dopo (unità)", "完了したタスクを隠すまでの時間（単位）", "隐藏已完成任务的时间（单位）"),
        "trashRetentionDays" => T("Days in the trash", "Días en la papelera", "Tage im Papierkorb", "Jours dans la corbeille", "Dias na lixeira", "Giorni nel cestino", "ごみ箱に残す日数", "在回收站中保留的天数"),
        "rememberNotePositions" => T("Remember note positions", "Recordar la posición de las notas", "Notizpositionen merken", "Mémoriser la position des notes", "Lembrar a posição das notas", "Ricorda le posizioni delle note", "ノートの位置を記憶する", "记住笔记位置"),
        "checkForUpdates" => T("Check for updates automatically", "Buscar actualizaciones automáticamente", "Automatisch nach Updates suchen", "Rechercher les mises à jour automatiquement", "Verificar atualizações automaticamente", "Cerca aggiornamenti automaticamente", "アップデートを自動的に確認する", "自动检查更新"),
        "reminderIncludesTasks" => T("Pending tasks in reminders", "Tareas pendientes en los recordatorios", "Offene Aufgaben in Erinnerungen", "Tâches en attente dans les rappels", "Tarefas pendentes nos lembretes", "Attività in sospeso nei promemoria", "リマインダーの未完了タスク", "提醒中的待办任务"),
        _ => id,
    };

    public static string UpdateChecking => T("Checking for updates…", "Buscando actualizaciones…",
        "Nach Updates wird gesucht…", "Recherche de mises à jour…", "Verificando atualizações…", "Ricerca degli aggiornamenti…", "アップデートを確認しています…", "正在检查更新…");
    public static string UpdateCurrentMessage => T("Aldune is up to date.", "Aldune está actualizado.",
        "Aldune ist auf dem neuesten Stand.", "Aldune est à jour.", "Aldune está atualizado.", "Aldune è aggiornato.", "Aldune は最新です。", "Aldune 已是最新版本。");
    public static string UpdateErrorMessage => T(
        "The update check failed. Try again later.",
        "No se ha podido comprobar si hay actualizaciones. Inténtalo más tarde.",
        "Die Update-Prüfung ist fehlgeschlagen. Versuche es später erneut.",
        "Échec de la recherche de mises à jour. Réessayez plus tard.",
        "Não foi possível verificar atualizações. Tente novamente mais tarde.", "Il controllo degli aggiornamenti non è riuscito. Riprova più tardi.", "アップデートの確認に失敗しました。後でもう一度お試しください。", "检查更新失败。请稍后再试。");
    public static string UpdateAvailableMessage(string version) =>
        T($"Aldune {version} is available.",
          $"Aldune {version} está disponible.",
            $"Aldune {version} ist verfügbar.",
            $"Aldune {version} est disponible.",
            $"Aldune {version} está disponível.", $"È disponibile Aldune {version}.", $"Aldune {version} が利用できます。", $"Aldune {version} 现已推出。");
    public static string UpdateAvailableTitle => T("Update available", "Actualización disponible",
        "Update verfügbar", "Mise à jour disponible", "Atualização disponível", "Aggiornamento disponibile", "アップデートがあります", "有可用更新");
    public static string UpdateDownload => T("Download", "Descargar",
        "Herunterladen", "Télécharger", "Baixar", "Scarica", "ダウンロード", "下载");
    public static string UpdateInstall => T("Update", "Actualizar",
        "Aktualisieren", "Mettre à jour", "Atualizar", "Aggiorna", "アップデート", "更新");
    public static string UpdateOpenPage => T("Open the page", "Abrir la página",
        "Seite öffnen", "Ouvrir la page", "Abrir a página", "Apri la pagina", "ページを開く", "打开页面");
    public static string UpdateDownloadingMessage(int percent) =>
        T($"Downloading the update… {percent} %", $"Descargando la actualización… {percent} %",
            $"Update wird heruntergeladen… {percent} %", $"Téléchargement de la mise à jour… {percent} %",
            $"Baixando a atualização… {percent} %", $"Download dell'aggiornamento… {percent} %",
            $"アップデートをダウンロードしています… {percent} %", $"正在下载更新… {percent} %");
    public static string UpdateRestartingMessage(string version) =>
        T($"Restarting Aldune to install {version}. It will open again by itself in a few seconds.",
            $"Reiniciando Aldune para instalar la {version}. Se volverá a abrir sola en unos segundos.",
            $"Aldune wird neu gestartet, um {version} zu installieren. Es öffnet sich in wenigen Sekunden von selbst wieder.",
            $"Redémarrage d’Aldune pour installer la {version}. Elle se rouvrira toute seule dans quelques secondes.",
            $"Reiniciando o Aldune para instalar a {version}. Ele vai abrir de novo sozinho em alguns segundos.",
            $"Riavvio di Aldune per installare la {version}. Si riaprirà da sola tra pochi secondi.",
            $"{version} をインストールするため Aldune を再起動します。数秒後に自動で再び開きます。",
            $"正在重新启动 Aldune 以安装 {version}，几秒后会自动重新打开。");
    public static string UpdatedMessage(string version) =>
        T($"Aldune was updated to {version}.", $"Aldune se actualizó a la {version}.", $"Aldune wurde auf {version} aktualisiert.",
            $"Aldune a été mise à jour vers la {version}.", $"O Aldune foi atualizado para a {version}.", $"Aldune è stato aggiornato alla {version}.",
            $"Aldune を {version} に更新しました。", $"Aldune 已更新到 {version}。");
    public static string UpdateInstallingMessage => T(
        "Installing. Aldune will close and open again by itself.",
        "Instalando. Aldune se cerrará y se abrirá sola otra vez.",
        "Wird installiert. Aldune schließt sich und startet von selbst neu.",
        "Installation en cours. Aldune va se fermer puis se rouvrir toute seule.",
        "Instalando. O Aldune vai fechar e abrir de novo sozinho.",
        "Installazione in corso. Aldune si chiuderà e si riaprirà da sola.",
        "インストール中です。Aldune は自動的に閉じて、もう一度起動します。",
        "正在安装。Aldune 将自动关闭并重新打开。");
    public static string UpdateInstallFailedMessage => T(
        "The update couldn't be installed from here. Nothing was changed; you can download it from the page.",
        "No se ha podido instalar la actualización desde aquí. No se ha cambiado nada; puedes descargarla desde la página.",
        "Das Update konnte hier nicht installiert werden. Es wurde nichts geändert; du kannst es auf der Seite herunterladen.",
        "La mise à jour n'a pas pu être installée d'ici. Rien n'a été modifié ; vous pouvez la télécharger depuis la page.",
        "Não foi possível instalar a atualização por aqui. Nada foi alterado; você pode baixá-la pela página.",
        "Non è stato possibile installare l'aggiornamento da qui. Non è stato modificato nulla; puoi scaricarlo dalla pagina.",
        "ここからはアップデートをインストールできませんでした。何も変更されていません。ページからダウンロードできます。",
        "无法从这里安装更新。未做任何更改；你可以从页面下载。");
    public static string UpdateLater => T("Later", "Más tarde",
        "Später", "Plus tard", "Mais tarde", "Più tardi", "後で", "稍后");
    public static string UpdateWindowTitle => T("Aldune update", "Actualización de Aldune",
        "Aldune-Update", "Mise à jour d'Aldune", "Atualização do Aldune", "Aggiornamento di Aldune", "Aldune のアップデート", "Aldune 更新");
    public static string UpdateOpenErrorMessage => T(
        "The download page couldn't be opened.",
        "No se ha podido abrir la página de descarga.",
        "Die Download-Seite konnte nicht geöffnet werden.",
        "Impossible d'ouvrir la page de téléchargement.",
        "Não foi possível abrir a página de download.", "Impossibile aprire la pagina di download.", "ダウンロードページを開けませんでした。", "无法打开下载页面。");
    public static string ReminderMenuEntry => T("Reminder", "Recordatorio",
        "Erinnerung", "Rappel", "Lembrete", "Promemoria", "リマインダー", "提醒");
    public static string ReminderSet(DateTimeOffset dueAt) =>
        T($"Reminder: {dueAt:dd/MM HH:mm}", $"Recordatorio: {dueAt:dd/MM HH:mm}",
            $"Erinnerung: {dueAt:dd/MM HH:mm}",
            $"Rappel : {dueAt:dd/MM HH:mm}",
            $"Lembrete: {dueAt:dd/MM HH:mm}", $"Promemoria: {dueAt:dd/MM HH:mm}", $"リマインダー: {dueAt:dd/MM HH:mm}", $"提醒：{dueAt:dd/MM HH:mm}");
    public static string ReminderInFifteenMinutes => T("In 15 minutes", "En 15 minutos", "In 15 Minuten", "Dans 15 minutes", "Em 15 minutos", "Tra 15 minuti", "15 分後", "15 分钟后");
    public static string ReminderThisWeekend => T("This weekend (10:00)", "Este fin de semana (10:00)", "Dieses Wochenende (10:00)", "Ce week-end (10:00)",
        "Neste fim de semana (10:00)", "Questo fine settimana (10:00)", "今週末(10:00)", "本周末(10:00)");
    public static string ReminderInOneHour => T("In 1 hour", "En 1 hora",
        "In 1 Stunde", "Dans 1 heure", "Em 1 hora", "Tra 1 ora", "1 時間後", "1 小时后");
    public static string ReminderTonight => T("Tonight", "Esta noche",
        "Heute Abend", "Ce soir", "Hoje à noite", "Stasera", "今夜", "今晚");
    public static string ReminderTomorrowMorning => T("Tomorrow 9:00", "Mañana 9:00",
        "Morgen 9:00", "Demain 9:00", "Amanhã às 9:00", "Domani alle 9:00", "明日 9:00", "明天 9:00");
    public static string ReminderSave => T("Save", "Guardar",
        "Speichern", "Enregistrer", "Salvar", "Salva", "保存", "保存");
    public static string ReminderClear => T("Remove reminder", "Quitar recordatorio",
        "Erinnerung entfernen", "Supprimer le rappel", "Remover lembrete", "Rimuovi promemoria", "リマインダーを削除", "移除提醒");
    public static string PinnedOn => T("✓  Always on top", "✓  Siempre encima",
        "✓  Immer im Vordergrund", "✓  Toujours au premier plan", "✓  Sempre no topo", "✓  Sempre in primo piano", "✓  常に手前に表示", "✓  始终置顶");
    public static string PinnedOff => T("Always on top", "Siempre encima",
        "Immer im Vordergrund", "Toujours au premier plan", "Sempre no topo", "Sempre in primo piano", "常に手前に表示", "始终置顶");
    public static string PinnedOnHint => T("The note stays in front of other windows.", "La nota se queda por delante de las demás ventanas.",
        "Die Notiz bleibt vor anderen Fenstern.",
        "La note reste devant les autres fenêtres.",
        "A nota fica à frente de outras janelas.", "La nota resta davanti alle altre finestre.", "ノートを他のウィンドウの前面に保ちます。", "笔记始终显示在其他窗口前面。");
    public static string PinnedOffHint => T("The note goes behind when you click another window.", "La nota se queda detrás al pinchar en otra ventana.",
        "Die Notiz tritt in den Hintergrund, wenn du auf ein anderes Fenster klickst.",
        "La note passe à l'arrière-plan lorsque vous cliquez sur une autre fenêtre.",
        "A nota vai para trás quando você clica em outra janela.", "La nota passa dietro quando fai clic su un'altra finestra.", "別のウィンドウをクリックすると、ノートが背面に移ります。", "点击其他窗口时，笔记会移到后面。");

    // --- Dock (mazo anclado al borde) -------------------------------------------------------------

    public static string ManageNotesTooltip => T("Manage notes", "Gestionar notas",
        "Notizen verwalten", "Gérer les notes", "Gerenciar notas", "Gestisci le note", "ノートを管理", "管理笔记");
    public static string ManageNotesTaggedTooltip(string tag) => T(
        $"Manage the notes with the tag \"{tag}\"", $"Gestionar las notas con la etiqueta \"{tag}\"",
        $"Notizen mit dem Tag \"{tag}\" verwalten",
        $"Gérer les notes avec l'étiquette \"{tag}\"",
        $"Gerenciar as notas com a etiqueta \"{tag}\"", $"Gestisci le note con l'etichetta \"{tag}\"", $"タグ「{tag}」のノートを管理", $"管理带有标签“{tag}”的笔记");
    public static string OpenAllNotesTooltip => T("Open all notes (closes them all if they're already open)", "Abrir todas las notas (las cierra todas si ya están abiertas)",
        "Alle Notizen öffnen (schließt alle, wenn sie bereits geöffnet sind)",
        "Ouvrir toutes les notes (les ferme toutes si elles sont déjà ouvertes)",
        "Abrir todas as notas (fecha todas se já estiverem abertas)", "Apri tutte le note (le chiude tutte se sono già aperte)", "すべてのノートを開く（すでに開いている場合はすべて閉じる）", "打开所有笔记（如果已全部打开，则全部关闭）");
    public static string OpenAllMenuTitle => T("Open all with...", "Abrir todas con...",
        "Alle öffnen mit...", "Tout ouvrir avec...", "Abrir todas com...", "Apri tutte con...", "次の方法ですべて開く...", "打开全部笔记的方式...");
    public static string OpenAllModeTitle => T("Opening mode", "Modo de apertura",
        "Öffnungsmodus", "Mode d'ouverture", "Modo de abertura", "Modalità di apertura", "開き方", "打开方式");
    public static string OpenAllMonitorTitle => T("Open notes on", "Abrir las notas en",
        "Notizen öffnen auf", "Ouvrir les notes sur", "Abrir notas em", "Apri le note su", "ノートを開く画面", "在以下位置打开笔记");
    public static string CloseAllNotes => T("Close all notes", "Cerrar todas las notas",
        "Alle Notizen schließen", "Fermer toutes les notes", "Fechar todas as notas", "Chiudi tutte le note", "すべてのノートを閉じる", "关闭所有笔记");
    public static string OpenAllGrid => T("Grid", "Cuadrícula",
        "Raster", "Grille", "Grade", "Griglia", "グリッド", "网格");
    public static string OpenAllColumns => T("Columns", "Columnas",
        "Spalten", "Colonnes", "Colunas", "Colonne", "列", "列");
    public static string CascadeNearDock => T("Cascade by the dock", "Cascada junto al dock",
        "Kaskadierend am Dock", "En cascade près du dock", "Cascata junto ao dock", "A cascata accanto al dock", "ドックの横にカスケード表示", "在程序坞旁层叠");
    public static string TrayToggleDock => T("Hide the dock", "Ocultar el dock",
        "Dock ausblenden", "Masquer le dock", "Ocultar o dock", "Nascondi il dock", "ドックを隠す", "隐藏程序坞");
    public static string TrayShowDock => T("Show the dock", "Mostrar el dock",
        "Dock einblenden", "Afficher le dock", "Mostrar o dock", "Mostra il dock", "ドックを表示", "显示程序坞");
    public static string TrackpadGesturesCheckbox => T("Trackpad gestures",
        "Gestos de trackpad",
        "Touchpad-Gesten", "Gestes du pavé tactile", "Gestos do touchpad", "Gesti del trackpad", "トラックパッドのジェスチャー", "触控板手势");
    public static string TrackpadGesturesHint => T(
        "Scrolls with the trackpad are read as continuous gestures instead of mouse notches, so two fingers move the list in proportion instead of jumping. Only available when a precision trackpad is detected.",
        "Los deslizamientos del trackpad se leen como gestos continuos en vez de muescas de ratón, así que dos dedos mueven la lista en proporción en vez de a saltos. Solo está disponible cuando se detecta un trackpad de precisión.",
        "Das Scrollen mit dem Touchpad wird als kontinuierliche Geste statt in Mausrad-Schritten erfasst, sodass zwei Finger die Liste gleichmäßig statt sprunghaft bewegen. Nur verfügbar, wenn ein Präzisions-Touchpad erkannt wird.",
        "Les défilements au pavé tactile sont interprétés comme des gestes continus et non des crans de souris, de sorte que deux doigts déplacent la liste proportionnellement sans sauts. Disponible uniquement lorsqu'un pavé tactile de précision est détecté.",
        "A rolagem com o touchpad é lida como gestos contínuos em vez de etapas do mouse, permitindo que dois dedos movam a lista suavemente em vez de saltos. Disponível apenas quando um touchpad de precisão for detectado.", "Lo scorrimento con il trackpad viene letto come gesto continuo invece che a scatti del mouse, così due dita muovono l'elenco in modo proporzionale senza saltare. Disponibile solo se viene rilevato un trackpad di precisione.", "トラックパッドのスクロールを、マウスホイールの段階的な操作ではなく連続したジェスチャーとして扱います。2 本の指でリストが飛ばずになめらかに動きます。高精度トラックパッドが検出された場合のみ利用できます。", "将触控板的滚动视为连续手势，而不是鼠标滚轮的一格一格，这样双指滑动时列表会按比例平滑移动，而不会跳动。仅在检测到精确式触控板时可用。");
    public static string TrackpadGesturesNotFound => T(
        "No precision trackpad detected on this PC, so it can't be turned on.",
        "No se ha detectado un trackpad de precisión en este equipo, así que no se puede activar.",
        "Auf diesem PC wurde kein Präzisions-Touchpad erkannt, daher kann es nicht aktiviert werden.",
        "Aucun pavé tactile de précision n'a été détecté sur ce PC, impossible de l'activer.",
        "Nenhum touchpad de precisão detectado neste PC, portanto não pode ser ativado.", "Su questo PC non è stato rilevato alcun trackpad di precisione, quindi non si può attivare.", "このパソコンでは高精度トラックパッドが検出されないため、オンにできません。", "此电脑上未检测到精确式触控板，因此无法开启。");
    public static string NewNoteTooltip => T("New note", "Nueva nota",
        "Neue Notiz", "Nouvelle note", "Nova nota", "Nuova nota", "新しいノート", "新笔记");

    // Segunda línea de los tooltips del pie: los cuatro botones tienen clic derecho y nada lo decía.
    public static string OpenAllRightClickHint => T("Right-click: layout and screen", "Clic derecho: disposición y pantalla",
        "Rechtsklick: Layout und Bildschirm",
        "Clic droit : disposition et écran",
        "Clique direito: layout e tela", "Clic destro: disposizione e schermo", "右クリック: 配置と画面", "右键：布局和屏幕");
    public static string ManageNotesRightClickHint => T("Right-click: view and tags", "Clic derecho: vista y etiquetas",
        "Rechtsklick: Ansicht und Tags",
        "Clic droit : affichage et étiquettes",
        "Clique direito: exibição e etiquetas", "Clic destro: vista ed etichette", "右クリック: 表示とタグ", "右键：视图和标签");
    public static string SyncRightClickHint => T("Right-click: sync settings", "Clic derecho: ajustes de sincronización",
        "Rechtsklick: Synchronisierungseinstellungen",
        "Clic droit : paramètres de synchronisation",
        "Clique direito: configurações de sincronização", "Clic destro: impostazioni di sincronizzazione", "右クリック: 同期の設定", "右键：同步设置");
    /// <summary>Carpeta de la línea de prompt de la piel bash (<c>usuario@aldune:~/notas$</c>).</summary>
    public static string PromptNotesFolder => T("notes", "notas", "notizen", "notes", "notas", "note", "ノート", "笔记");
    public static string NewNoteRightClickHint => T("Right-click: from the clipboard", "Clic derecho: desde el portapapeles",
        "Rechtsklick: aus der Zwischenablage",
        "Clic droit : depuis le presse-papiers",
        "Clique direito: da área de transferência", "Clic destro: dagli appunti", "右クリック: クリップボードから", "右键：来自剪贴板");
    public static string WithHint(string tooltip, string hint) => tooltip + Environment.NewLine + hint;
    public static string NewNoteFromClipboard => T("New note from clipboard", "Nueva nota desde el portapapeles",
        "Neue Notiz aus der Zwischenablage",
        "Nouvelle note depuis le presse-papiers",
        "Nova nota da área de transferência", "Nuova nota dagli appunti", "クリップボードから新しいノート", "从剪贴板新建笔记");
    public static string KeepDockOpenOn => T("✓  Keep dock open", "✓  Mantener el dock abierto",
        "✓  Dock geöffnet lassen", "✓  Garder le dock ouvert", "✓  Manter o dock aberto", "✓  Mantieni il dock aperto", "✓  ドックを開いたままにする", "✓  保持程序坞展开");
    public static string KeepDockOpenOff => T("Keep dock open", "Mantener el dock abierto",
        "Dock geöffnet lassen", "Garder le dock ouvert", "Manter o dock aberto", "Mantieni il dock aperto", "ドックを開いたままにする", "保持程序坞展开");
    public static string NewNoteTaggedTooltip(string tag) => T(
        $"New note with the tag \"{tag}\"", $"Nueva nota con la etiqueta \"{tag}\"",
        $"Neue Notiz mit dem Tag \"{tag}\"",
        $"Nouvelle note avec l'étiquette \"{tag}\"",
        $"Nova nota com a etiqueta \"{tag}\"", $"Nuova nota con l'etichetta \"{tag}\"", $"タグ「{tag}」の新しいノート", $"新建带有标签“{tag}”的笔记");
    public static string OpenAllNotesTaggedTooltip(string tag) => T(
        $"Open the notes with the tag \"{tag}\" (closes them if they're already open)",
        $"Abrir las notas con la etiqueta \"{tag}\" (las cierra si ya están abiertas)",
        $"Notizen mit dem Tag \"{tag}\" öffnen (schließt sie, falls sie bereits geöffnet sind)",
        $"Ouvrir les notes avec l'étiquette \"{tag}\" (les ferme si elles sont déjà ouvertes)",
        $"Abrir as notas com a etiqueta \"{tag}\" (fecha se já estiverem abertas)", $"Apri le note con l'etichetta \"{tag}\" (le chiude se sono già aperte)", $"タグ「{tag}」のノートを開く（すでに開いている場合は閉じる）", $"打开带有标签“{tag}”的笔记（如果已打开，则关闭）");
    public static string ExitAppTooltip => T("Exit Aldune", "Salir de Aldune",
        "Aldune beenden", "Quitter Aldune", "Sair do Aldune", "Esci da Aldune", "Aldune を終了", "退出 Aldune");
    public static string ScrollNotesUpTooltip => T("Show earlier notes", "Ver notas anteriores",
        "Vorherige Notizen anzeigen", "Afficher les notes précédentes", "Ver notas anteriores", "Mostra le note precedenti", "前のノートを表示", "显示更早的笔记");
    public static string ScrollNotesDownTooltip => T("Show later notes", "Ver notas siguientes",
        "Nächste Notizen anzeigen", "Afficher les notes suivantes", "Ver notas seguintes", "Mostra le note successive", "次のノートを表示", "显示更新的笔记");
    public static string OpenNote => T("Open", "Abrir",
        "Öffnen", "Ouvrir", "Abrir", "Apri", "開く", "打开");
    // «Fijar arriba» (la nota va la primera de las listas y viaja por la sync): distinto del «siempre encima» de arriba.
    public static string PinToTop => T("Pin to the top of the list", "Fijar arriba en la lista",
        "Oben in der Liste anheften", "Épingler en haut de la liste", "Fixar no topo da lista", "Fissa in cima all'elenco", "リストの先頭に固定", "固定在列表顶部");
    public static string UnpinFromTop => T("Unpin from the top of the list", "Quitar de arriba en la lista",
        "Von der Listenspitze lösen", "Détacher du haut de la liste", "Soltar do topo da lista", "Togli dalla cima dell'elenco", "リストの先頭への固定を解除", "取消固定在列表顶部");
    // Historial de versiones de una nota (local, 20 como mucho).
    public static string HistoryMenu => T("Version history…", "Historial de versiones…",
        "Versionsverlauf…", "Historique des versions…", "Histórico de versões…", "Cronologia delle versioni…", "バージョン履歴…", "版本历史…");
    public static string HistoryTitle => T("Version history", "Historial de versiones",
        "Versionsverlauf", "Historique des versions", "Histórico de versões", "Cronologia delle versioni", "バージョン履歴", "版本历史");
    public static string HistoryHint => T("Up to 20 earlier versions of this note, kept on this device only. Restoring first saves the current text, so you can undo it.",
        "Hasta 20 versiones anteriores de esta nota, guardadas solo en este dispositivo. Restaurar guarda antes el texto actual, así se puede deshacer.",
        "Bis zu 20 frühere Versionen dieser Notiz, nur auf diesem Gerät gespeichert. Beim Wiederherstellen wird zuerst der aktuelle Text gesichert, sodass man es rückgängig machen kann.",
        "Jusqu'à 20 versions précédentes de cette note, conservées sur cet appareil uniquement. Restaurer enregistre d'abord le texte actuel, ce qui permet d'annuler.",
        "Até 20 versões anteriores desta nota, guardadas apenas neste dispositivo. Restaurar guarda antes o texto atual, então dá para desfazer.", "Fino a 20 versioni precedenti di questa nota, conservate solo su questo dispositivo. Il ripristino salva prima il testo attuale, così puoi annullarlo.", "このノートの過去のバージョンを最大 20 件、このデバイスにのみ保存します。復元すると、先に現在のテキストが保存されるので、元に戻せます。", "保留这条笔记最多 20 个早期版本，仅保存在此设备上。恢复时会先保存当前文本，因此可以撤销。");
    public static string HistoryEmpty => T("No earlier versions yet. They appear as you edit the note.", "Aún no hay versiones anteriores. Aparecen al editar la nota.",
        "Noch keine früheren Versionen. Sie erscheinen beim Bearbeiten der Notiz.", "Pas encore de versions précédentes. Elles apparaissent quand vous modifiez la note.",
        "Ainda não há versões anteriores. Elas aparecem ao editar a nota.", "Ancora nessuna versione precedente. Compaiono mentre modifichi la nota.", "過去のバージョンはまだありません。ノートを編集すると表示されます。", "还没有早期版本。编辑笔记后会逐渐出现。");
    public static string ProtectedHistoryChanged => T(
        "The note has changed. Reopen it to view its version history.",
        "La nota ha cambiado. Vuelve a abrirla para ver su historial de versiones.",
        "Die Notiz wurde geändert. Öffne sie erneut, um ihren Versionsverlauf zu sehen.",
        "La note a été modifiée. Rouvrez-la pour consulter son historique.",
        "A nota foi alterada. Abra-a novamente para ver o histórico de versões.",
        "La nota è stata modificata. Riaprila per vedere la cronologia delle versioni.",
        "ノートが変更されました。バージョン履歴を表示するには、ノートを開き直してください。",
        "笔记已更改。请重新打开笔记以查看版本历史记录。");
    public static string HistoryRestore => T("Restore", "Restaurar", "Wiederherstellen", "Restaurer", "Restaurar", "Ripristina", "復元", "恢复");
    public static string HistoryClose => T("Close", "Cerrar", "Schließen", "Fermer", "Fechar", "Chiudi", "閉じる", "关闭");
    // Ajuste de «tareas hechas» por nota (un elemento de menú que cicla; las dos últimas nunca borran). Ver CompletedTasksPolicy.
    public static string DoneTasksFollowSettings => T("Done tasks: as in my settings", "Tareas hechas: según mis ajustes",
        "Erledigte Aufgaben: wie in meinen Einstellungen", "Tâches faites : selon mes réglages", "Tarefas feitas: conforme minhas configurações", "Attività completate: come nelle mie impostazioni", "完了したタスク: 設定に従う", "已完成任务：按我的设置");
    public static string DoneTasksKeepInPlace => T("Done tasks: stay in place", "Tareas hechas: se quedan en su sitio",
        "Erledigte Aufgaben: bleiben an ihrem Platz", "Tâches faites : restent en place", "Tarefas feitas: ficam no lugar", "Attività completate: restano dove sono", "完了したタスク: そのまま残す", "已完成任务：保持原位");
    public static string DoneTasksMoveToEnd => T("Done tasks: move to the bottom", "Tareas hechas: bajan al final",
        "Erledigte Aufgaben: wandern nach unten", "Tâches faites : descendent en bas", "Tarefas feitas: descem para o fim", "Attività completate: vanno in fondo", "完了したタスク: 末尾に移動", "已完成任务：移到底部");
    // The rule of a note: «delete after» is its own delay and acts on every device that has the note (policy 3, see CompletedTasksPolicy).
    public static string DoneTasksPolicyLabel(Aldune.Core.CompletedTasksPolicy policy, int delayMinutes, Aldune.Core.AppSettings? settings)
    {
        var (resolved, minutes) = Aldune.Core.CompletedTasksPolicyRules.Resolve(policy, delayMinutes);
        return resolved switch
        {
            Aldune.Core.CompletedTasksPolicy.KeepInPlace => DoneTasksKeepInPlace,
            Aldune.Core.CompletedTasksPolicy.MoveToEnd => DoneTasksMoveToEnd,
            Aldune.Core.CompletedTasksPolicy.DeleteAfterDelay => DoneTasksDeleteAfter(minutes),
            _ => $"{DoneTasksFollowSettings} ({DoneTasksDeviceSummary(settings)})"
        };
    }
    public static string DoneTasksDeviceSummary(Aldune.Core.AppSettings? settings)
    {
        var order = settings?.MoveCompletedTasksToEnd == true ? DoneRuleEnd : DoneRuleKeep;
        if (settings?.AutoHideCompletedTasks != true) return order;

        var delay = DoneDelayText(settings.AutoHideCompletedTasksDelayValue, settings.AutoHideCompletedTasksDelayUnit);
        return T($"{order} · delete after {delay}", $"{order} · se borran tras {delay}", $"{order} · Löschen nach {delay}",
            $"{order} · suppression après {delay}", $"{order} · apagar após {delay}", $"{order} · elimina dopo {delay}",
            $"{order}・{delay}後に削除", $"{order} · {delay}后删除");
    }
    /// <summary>A note delay as short text, in the largest exact unit: «3 h», «2 d», «1 w».</summary>
    public static string DoneDelayText(int minutes)
    {
        var (value, unit) = Aldune.Core.CompletedTasksPolicyRules.SplitNoteDelay(minutes);
        return DoneDelayText(value, unit);
    }
    private static string DoneDelayText(int v, Aldune.Core.TaskDelayUnit unit)
    {
        // A no-break space keeps the number with its unit when the notice wraps («after 3 / h»).
        return (unit switch
        {
            Aldune.Core.TaskDelayUnit.Weeks => T($"{v} w", $"{v} sem", $"{v} Wochen", $"{v} sem", $"{v} sem", $"{v} sett", $"{v} 週間", $"{v} 周"),
            Aldune.Core.TaskDelayUnit.Minutes => T($"{v} min", $"{v} min", $"{v} Min.", $"{v} min", $"{v} min", $"{v} min", $"{v} 分", $"{v} 分钟"),
            Aldune.Core.TaskDelayUnit.Hours => T($"{v} h", $"{v} h", $"{v} Std.", $"{v} h", $"{v} h", $"{v} h", $"{v} 時間", $"{v} 小时"),
            _ => T($"{v} d", $"{v} d", $"{v} Tage", $"{v} j", $"{v} d", $"{v} gg", $"{v} 日", $"{v} 天")
        }).Replace(' ', ' ');
    }
    public static string DoneTasksDeleteAfter(int minutes)
    {
        var t = DoneDelayText(minutes);
        return T($"Done tasks: delete after {t}", $"Tareas hechas: se borran tras {t}", $"Erledigte Aufgaben: Löschen nach {t}", $"Tâches faites : suppression après {t}",
            $"Tarefas feitas: apagar após {t}", $"Attività completate: elimina dopo {t}", $"完了したタスク: {t}後に削除", $"已完成任务：{t}后删除");
    }
    public static string DoneRuleTitle => T("Done tasks", "Tareas hechas", "Erledigte Aufgaben", "Tâches faites", "Tarefas feitas", "Attività completate", "完了したタスク", "已完成任务");
    public static string DoneRuleDefault => T("As in my settings", "Según mis ajustes", "Wie in meinen Einstellungen", "Selon mes réglages", "Conforme minhas configurações",
        "Come nelle mie impostazioni", "設定に従う", "按我的设置");
    public static string DoneRuleKeep => T("Stay in place", "Se quedan en su sitio", "Bleiben an ihrem Platz", "Restent à leur place", "Ficam no lugar",
        "Restano al loro posto", "その場所に残す", "保持原位");
    public static string DoneRuleEnd => T("Move to the bottom", "Bajan al final", "Rutschen ans Ende", "Descendent en bas", "Vão para o fim",
        "Scendono in fondo", "末尾に移動", "移到末尾");
    public static string DoneRuleDelete => T("Delete after…", "Borrar tras…", "Löschen nach …", "Supprimer après…", "Apagar após…", "Elimina dopo…", "一定時間後に削除…", "经过一段时间后删除…");
    public static string DoneRuleAfter => T("After:", "Después de:", "Nach:", "Après :", "Após:", "Dopo:", "削除までの時間:", "等待时间：");
    public static string DoneRuleNotice(int minutes)
    {
        var t = DoneDelayText(minutes);
        return T($"Done tasks of this note will be deleted, on every device that has it, after {t}. You can recover them from the note's version history.",
            $"Las tareas hechas de esta nota se borrarán, en todos los dispositivos que la tengan, tras {t}. Puedes recuperarlas desde el historial de versiones de la nota.",
            $"Die erledigten Aufgaben dieser Notiz werden auf allen Geräten, die sie haben, nach {t} gelöscht. Du kannst sie über den Versionsverlauf der Notiz wiederherstellen.",
            $"Les tâches faites de cette note seront supprimées, sur tous les appareils qui l'ont, après {t}. Vous pouvez les récupérer depuis l'historique des versions de la note.",
            $"As tarefas feitas desta nota serão apagadas, em todos os dispositivos que a têm, após {t}. Você pode recuperá-las pelo histórico de versões da nota.",
            $"Le attività completate di questa nota verranno eliminate, su tutti i dispositivi che la hanno, dopo {t}. Puoi recuperarle dalla cronologia delle versioni della nota.",
            $"このノートの完了したタスクは、ノートを持つすべての端末で{t}後に削除されます。ノートのバージョン履歴から復元できます。",
            $"此便笺的已完成任务将在所有拥有该便笺的设备上于{t}后删除。可从便笺的版本历史中恢复。");
    }
    public static string DoneRuleTooltip => T("Click to choose what this note does with its done tasks. A choice of its own wins over this device's settings; «Delete after…» acts on every device that has the note.",
        "Pulsa para elegir qué hace esta nota con sus tareas hechas. Su elección manda sobre los ajustes de este dispositivo; «Borrar tras…» actúa en todos los dispositivos que tengan la nota.",
        "Klicken, um zu wählen, was diese Notiz mit erledigten Aufgaben tut. Eine eigene Wahl geht vor die Einstellungen dieses Geräts; „Löschen nach …“ gilt auf allen Geräten, die die Notiz haben.",
        "Cliquez pour choisir ce que cette note fait de ses tâches faites. Son choix l'emporte sur les réglages de cet appareil ; « Supprimer après… » agit sur tous les appareils qui ont la note.",
        "Clique para escolher o que esta nota faz com as tarefas feitas. A escolha dela vale mais que as configurações deste dispositivo; «Apagar após…» vale em todos os dispositivos que têm a nota.",
        "Fai clic per scegliere cosa fa questa nota delle attività completate. La sua scelta prevale sulle impostazioni di questo dispositivo; «Elimina dopo…» vale su tutti i dispositivi che hanno la nota.",
        "クリックして、このノートが完了したタスクをどう扱うかを選びます。ノート自身の選択がこの端末の設定より優先され、「一定時間後に削除…」はノートを持つすべての端末に適用されます。",
        "点击选择此便笺如何处理已完成的任务。便笺自己的选择优先于本设备的设置；“经过一段时间后删除…”对所有拥有该便笺的设备生效。");
    public static string PinnedToTopMarker => T("Pinned to the top of the list", "Fijada arriba en la lista",
        "Oben in der Liste angeheftet", "Épinglée en haut de la liste", "Fixada no topo da lista", "Fissata in cima all'elenco", "リストの先頭に固定済み", "已固定在列表顶部");
    public static string ProtectNote => T("Protect with password…", "Proteger con contraseña…",
        "Mit Passwort schützen…", "Protéger par mot de passe…", "Proteger com senha…", "Proteggi con password…", "パスワードで保護…", "用密码保护…");
    public static string VisibleNameMenu => T("Visible name…", "Nombre visible…",
        "Sichtbarer Name…", "Nom visible…", "Nome visível…", "Nome visibile…", "表示名…", "可见名称…");
    public static string VisibleNameTitle => T("Visible name", "Nombre visible",
        "Sichtbarer Name", "Nom visible", "Nome visível", "Nome visibile", "表示名", "可见名称");
    public static string VisibleNameHint => T(
        "Shown in the dock and in Manage notes instead of \"Protected note\", even while the note is locked. Anyone who sees your screen will see it. Leave it empty to hide it.",
        "Se muestra en el dock y en Gestionar notas en lugar de «Nota protegida», aunque la nota esté bloqueada. Cualquiera que vea tu pantalla lo verá. Déjalo vacío para ocultarlo.",
        "Wird im Dock und unter „Notizen verwalten“ statt „Geschützte Notiz“ angezeigt, auch wenn die Notiz gesperrt ist. Wer auf deinen Bildschirm schaut, sieht ihn. Leer lassen, um ihn auszublenden.",
        "S'affiche dans le dock et dans Gérer les notes à la place de « Note protégée », même verrouillée. Quiconque voit votre écran le verra. Laissez vide pour le masquer.",
        "Aparece no dock e em Gerenciar notas no lugar de \"Nota protegida\", mesmo com a nota bloqueada. Qualquer pessoa que veja sua tela o verá. Deixe vazio para ocultá-lo.", "Mostrato nel dock e in Gestisci le note al posto di \"Nota protetta\", anche mentre la nota è bloccata. Chiunque veda il tuo schermo lo vedrà. Lascialo vuoto per nasconderlo.", "ノートがロックされている間も、「保護されたノート」の代わりにドックと「ノートを管理」に表示されます。画面を見た人には誰でも見えます。隠すには空のままにしてください。", "即使笔记处于锁定状态，也会在程序坞和“管理笔记”中显示，以代替“受保护的笔记”。任何看到您屏幕的人都能看到。留空则隐藏。");
    public static string VisibleNameLabel => T("Visible name (optional)", "Nombre visible (opcional)",
        "Sichtbarer Name (optional)", "Nom visible (facultatif)", "Nome visível (opcional)", "Nome visibile (facoltativo)", "表示名（任意）", "可见名称（可选）");
    public static string VisibleNameAction => T("Save", "Guardar", "Speichern", "Enregistrer", "Salvar", "Salva", "保存", "保存");
    public static string RemoveProtection => T("Remove password protection", "Quitar protección con contraseña",
        "Passwortschutz aufheben", "Supprimer la protection par mot de passe", "Remover proteção por senha", "Rimuovi la protezione con password", "パスワード保護を解除", "取消密码保护");
    public static string UnlockNote => T("Unlock note", "Desbloquear nota",
        "Notiz entsperren", "Déverrouiller la note", "Desbloquear nota", "Sblocca nota", "ノートのロックを解除", "解锁笔记");
    public static string ProtectedNote => T("Protected note", "Nota protegida",
        "Geschützte Notiz", "Note protégée", "Nota protegida", "Nota protetta", "保護されたノート", "受保护的笔记");
    public static string ProtectedNoteHint => T("Enter the password to open this note. It is not stored by Aldune.", "Escribe la contraseña para abrir esta nota. Aldune no la guarda.",
        "Gib das Passwort ein, um diese Notiz zu öffnen. Es wird von Aldune nicht gespeichert.",
        "Entrez le mot de passe pour ouvrir cette note. Il n'est pas enregistré par Aldune.",
        "Digite a senha para abrir esta nota. Ela não é salva pelo Aldune.", "Inserisci la password per aprire questa nota. Aldune non la memorizza.", "このノートを開くにはパスワードを入力してください。パスワードは Aldune には保存されません。", "输入密码以打开这条笔记。Aldune 不会保存该密码。");
    public static string ProtectNoteHint => T("Choose a password for this note. If you lose it, the note cannot be recovered.", "Elige una contraseña para esta nota. Si la pierdes, no se podrá recuperar.",
        "Wähle ein Passwort für diese Notiz. Wenn du es verlierst, kann die Notiz nicht wiederhergestellt werden.",
        "Choisissez un mot de passe pour cette note. Si vous le perdez, la note ne pourra pas être récupérée.",
        "Escolha uma senha para esta nota. Se você a perder, a nota não poderá ser recuperada.", "Scegli una password per questa nota. Se la perdi, la nota non si può recuperare.", "このノートのパスワードを決めてください。忘れた場合、ノートは復元できません。", "为这条笔记设置密码。如果丢失密码，笔记将无法恢复。");
    public static string PasswordLabel => T("Password", "Contraseña",
        "Passwort", "Mot de passe", "Senha", "Password", "パスワード", "密码");
    public static string ConfirmPasswordLabel => T("Repeat password", "Repite la contraseña",
        "Passwort wiederholen", "Répétez le mot de passe", "Repita a senha", "Ripeti la password", "パスワードを再入力", "重复密码");
    public static string PasswordTooShort => T("Use at least 8 characters.", "Usa al menos 8 caracteres.",
        "Verwende mindestens 8 Zeichen.", "Utilisez au moins 8 caractères.", "Use pelo menos 8 caracteres.", "Usa almeno 8 caratteri.", "8 文字以上にしてください。", "至少使用 8 个字符。");
    public static string PasswordsDoNotMatch => T("The passwords do not match.", "Las contraseñas no coinciden.",
        "Die Passwörter stimmen nicht überein.",
        "Les mots de passe ne correspondent pas.",
        "As senhas não coincidem.", "Le password non coincidono.", "パスワードが一致しません。", "两次输入的密码不一致。");
    public static string WrongPassword => T("That password is not correct.", "Esa contraseña no es correcta.",
        "Dieses Passwort ist nicht korrekt.",
        "Ce mot de passe est incorrect.",
        "Essa senha não está correta.", "La password non è corretta.", "パスワードが正しくありません。", "密码不正确。");
    public static string ProtectedEditSavedAsCopy => T(
        "This protected note was changed on another device while you were editing it. Your text was saved as a new protected note (same password), and this window now shows the synced version.",
        "Esta nota protegida se cambió en otro dispositivo mientras la editabas. Tu texto se guardó como una nota protegida nueva (con la misma contraseña) y esta ventana muestra ahora la versión sincronizada.",
        "Diese geschützte Notiz wurde auf einem anderen Gerät geändert, während Sie sie bearbeitet haben. Ihr Text wurde als neue geschützte Notiz (gleiches Passwort) gespeichert, und dieses Fenster zeigt jetzt die synchronisierte Version.",
        "Cette note protégée a été modifiée sur un autre appareil pendant que vous la modifiiez. Votre texte a été enregistré dans une nouvelle note protégée (même mot de passe), et cette fenêtre affiche maintenant la version synchronisée.",
        "Esta nota protegida foi alterada em outro dispositivo enquanto você a editava. Seu texto foi salvo como uma nova nota protegida (mesma senha), e esta janela agora mostra a versão sincronizada.",
        "Questa nota protetta è stata modificata su un altro dispositivo mentre la modificavi. Il tuo testo è stato salvato come nuova nota protetta (stessa password) e questa finestra ora mostra la versione sincronizzata.",
        "この保護されたノートは、編集中に別のデバイスで変更されました。入力した内容は新しい保護ノート(同じパスワード)として保存され、このウィンドウには同期されたバージョンが表示されています。",
        "这条受保护的便笺在你编辑时已在另一台设备上被修改。你输入的内容已保存为一条新的受保护便笺(密码相同),此窗口现在显示的是已同步的版本。");
    public static string EditSavedAsCopyBecauseProtected => T(
        "This note was protected on another device while you were editing it. Your last edit was saved as a new note.",
        "Esta nota se protegió en otro dispositivo mientras la editabas. Tu última edición se guardó como una nota nueva.",
        "Diese Notiz wurde auf einem anderen Gerät geschützt, während Sie sie bearbeitet haben. Ihre letzte Änderung wurde als neue Notiz gespeichert.",
        "Cette note a été protégée sur un autre appareil pendant que vous la modifiiez. Votre dernière modification a été enregistrée dans une nouvelle note.",
        "Esta nota foi protegida em outro dispositivo enquanto você a editava. Sua última edição foi salva como uma nova nota.",
        "Questa nota è stata protetta su un altro dispositivo mentre la modificavi. La tua ultima modifica è stata salvata come nuova nota.",
        "このノートは、編集中に別のデバイスで保護されました。最後の編集は新しいノートとして保存されました。",
        "这条便笺在你编辑时已在另一台设备上被设为受保护。你最后的编辑已保存为一条新便笺。");
    public static string ExportSkippedProtected(int count) => T(
        $"{count} protected note(s) were not exported: their text is encrypted.",
        $"{count} nota(s) protegida(s) no se exportaron: su texto está cifrado.",
        $"{count} geschützte Notiz(en) wurden nicht exportiert: Ihr Text ist verschlüsselt.",
        $"{count} note(s) protégée(s) n'ont pas été exportée(s) : leur texte est chiffré.",
        $"{count} nota(s) protegida(s) não foram exportadas: o texto delas está criptografado.",
        $"{count} nota/e protetta/e non sono state esportate: il loro testo è cifrato.",
        $"保護されたノート {count} 件はエクスポートされませんでした(本文が暗号化されているため)。",
        $"有 {count} 条受保护的便笺未导出:它们的内容已加密。");
    public static string Accept => T("Accept", "Aceptar",
        "Bestätigen", "Accepter", "Aceitar", "Accetta", "同意する", "接受");
    public static string ProtectNoteTitle => T("Protect with a password", "Proteger con contraseña",
        "Mit einem Passwort schützen", "Protéger par un mot de passe", "Proteger com uma senha", "Proteggi con una password", "パスワードで保護", "用密码保护");
    public static string ProtectAction => T("Protect", "Proteger",
        "Schützen", "Protéger", "Proteger", "Proteggi", "保護", "保护");
    public static string UnlockAction => T("Unlock", "Desbloquear",
        "Entsperren", "Déverrouiller", "Desbloquear", "Sblocca", "ロック解除", "解锁");
    public static string RemoveProtectionTitle => T("Remove protection", "Quitar la protección",
        "Schutz aufheben", "Supprimer la protection", "Remover a proteção", "Rimuovi la protezione", "保護を解除", "取消保护");
    public static string RemoveProtectionHint => T("Enter this note's password. It will stay encrypted with Aldune's own key, like any other note.", "Escribe la contraseña de esta nota. Seguirá cifrada con la clave de Aldune, como el resto de notas.",
        "Gib das Passwort dieser Notiz ein. Sie bleibt mit dem eigenen Schlüssel von Aldune verschlüsselt, wie jede andere Notiz auch.",
        "Entrez le mot de passe de cette note. Elle restera chiffrée avec la clé propre d'Aldune, comme toute autre note.",
        "Digite a senha desta nota. Ela continuará criptografada com a própria chave do Aldune, como qualquer outra nota.", "Inserisci la password di questa nota. Resterà cifrata con la chiave di Aldune, come qualsiasi altra nota.", "このノートのパスワードを入力してください。他のノートと同様に、Aldune 独自のキーで暗号化されたままです。", "输入这条笔记的密码。它仍会像其他笔记一样，使用 Aldune 自己的密钥加密。");
    public static string RemoveProtectionAction => T("Remove protection", "Quitar protección",
        "Schutz aufheben", "Supprimer la protection", "Remover proteção", "Rimuovi la protezione", "保護を解除", "取消保护");
    public static string PasswordEmpty => T("Type the password.", "Escribe la contraseña.",
        "Gib das Passwort ein.", "Tapez le mot de passe.", "Digite a senha.", "Digita la password.", "パスワードを入力してください。", "请输入密码。");
    public static string ShowPassword => T("Show password", "Mostrar contraseña",
        "Passwort anzeigen", "Afficher le mot de passe", "Mostrar senha", "Mostra la password", "パスワードを表示", "显示密码");
    public static string HidePassword => T("Hide password", "Ocultar contraseña",
        "Passwort ausblenden", "Masquer le mot de passe", "Ocultar senha", "Nascondi la password", "パスワードを隠す", "隐藏密码");
    public static string CapsLockOn => T("Caps Lock is on.", "Bloq Mayús está activado.",
        "Feststelltaste ist aktiviert.", "Verr Maj est activé.", "O Caps Lock está ativado.", "Il Blocco maiuscole è attivo.", "Caps Lock がオンです。", "大写锁定已开启。");
    public static string DockViewTooltip => T("Dock view", "Vista del dock",
        "Dock-Ansicht", "Vue du dock", "Exibição do dock", "Vista del dock", "ドックの表示", "程序坞视图");
    public static string DockViewTitle => T("Show in dock", "Mostrar en el dock",
        "Im Dock anzeigen", "Afficher dans le dock", "Mostrar no dock", "Mostra nel dock", "ドックに表示", "在程序坞中显示");
    public static string DockViewActive => T("Active notes", "Notas activas",
        "Aktive Notizen", "Notes actives", "Notas ativas", "Note attive", "アクティブなノート", "活动笔记");
    public static string WheelChangesViewCheckbox => T("Change view with the mouse wheel", "Cambiar de vista con la rueda",
        "Ansicht mit dem Mausrad wechseln", "Changer de vue avec la molette", "Trocar de exibição com a roda do mouse", "Cambia vista con la rotellina del mouse", "マウスホイールで表示を切り替える", "用鼠标滚轮切换视图");
    public static string WheelStopTags => T("Tags", "Etiquetas", "Tags", "Tags", "Tags", "Etichette", "タグ", "标签");
    public static string ViewButtonTooltip => T("Views: click for the list, wheel to change", "Vistas: clic para la lista, rueda para cambiar", "Ansichten: Klick für die Liste, Rad zum Wechseln", "Vues : clic pour la liste, molette pour changer", "Vistas: clique para a lista, roda para trocar", "Viste: clic per l’elenco, rotellina per cambiare", "表示：クリックで一覧、ホイールで切り替え", "视图：点击查看列表，滚轮切换");

    public static string DockViewButtonCheckbox => T("Show a button for the views in the dock", "Mostrar en el dock un botón para las vistas", "Eine Schaltfläche für die Ansichten im Dock anzeigen", "Afficher dans le dock un bouton pour les vues", "Mostrar no dock um botão para as vistas", "Mostra nel dock un pulsante per le viste", "ドックに表示切り替えボタンを表示する", "在停靠栏中显示视图按钮");

    public static string DockViewButtonHint => T("A tag button in the dock's bar: click it for the list of views (Active, each tag, Archived, Trash, All) and turn the wheel over it to change view. Useful when the view name is not kept on screen.", "Un botón con una etiqueta en la barra del dock: haz clic para ver la lista de vistas (Activas, cada etiqueta, Archivadas, Papelera, Todas) y gira la rueda encima para cambiar. Útil cuando el nombre de la vista no está siempre a la vista.", "Eine Tag-Schaltfläche in der Dock-Leiste: Klicke für die Liste der Ansichten (Aktiv, jeder Tag, Archiviert, Papierkorb, Alle) und drehe das Rad darüber, um zu wechseln. Nützlich, wenn der Ansichtsname nicht dauerhaft angezeigt wird.", "Un bouton tag dans la barre du dock : cliquez pour la liste des vues (Actives, chaque tag, Archivées, Corbeille, Toutes) et tournez la molette dessus pour changer. Utile quand le nom de la vue n’est pas affiché en permanence.", "Um botão de tag na barra do dock: clique para ver a lista de vistas (Ativas, cada tag, Arquivadas, Lixeira, Todas) e gire a roda sobre ele para trocar. Útil quando o nome da vista não fica sempre visível.", "Un pulsante con un’etichetta nella barra del dock: fai clic per l’elenco delle viste (Attive, ogni etichetta, Archiviate, Cestino, Tutte) e gira la rotellina sopra per cambiare. Utile quando il nome della vista non resta sempre visibile.", "ドックのバーにタグのボタンを追加します。クリックで表示の一覧（アクティブ、各タグ、アーカイブ、ゴミ箱、すべて）が開き、その上でホイールを回すと切り替わります。表示名を常時出していないときに便利です。", "在停靠栏的按钮条中加入一个标签按钮：点击可查看视图列表（活动、各标签、已归档、回收站、全部），在其上滚动滚轮即可切换。当视图名称没有一直显示时很有用。");

    public static string WheelTagsHint => T("Untick a tag so the wheel passes over it: it stays in the view menu (the gear) and you can still pick it by hand.", "Desmarca una etiqueta para que la rueda pase de largo: sigue en el menú de vistas (el engranaje) y puedes elegirla a mano.", "Deaktiviere einen Tag, damit das Rad ihn überspringt: Er bleibt im Ansichtsmenü (Zahnrad) und lässt sich weiter von Hand wählen.", "Décochez un tag pour que la molette le saute : il reste dans le menu des vues (l’engrenage) et vous pouvez toujours le choisir à la main.", "Desmarque uma tag para a roda passar direto: ela continua no menu de vistas (a engrenagem) e você ainda pode escolhê-la à mão.", "Deseleziona un’etichetta perché la rotellina la salti: resta nel menu delle viste (l’ingranaggio) e puoi sempre sceglierla a mano.", "タグのチェックを外すと、ホイールはそのタグを飛ばします。表示メニュー（歯車）には残り、手動で選ぶこともできます。", "取消勾选某个标签，滚轮就会跳过它：它仍保留在视图菜单（齿轮）中，也可以手动选择。");

    public static string WheelStopsTitle => T("The wheel stops at (views with no notes are skipped):", "La rueda se detiene en (las vistas sin notas se saltan):",
        "Das Rad hält an bei (Ansichten ohne Notizen werden übersprungen):", "La molette s'arrête sur (les vues sans notes sont ignorées) :", "A roda para em (exibições sem notas são ignoradas):",
        "La rotellina si ferma su (le viste senza note vengono saltate):", "ホイールで切り替える表示（ノートのない表示は飛ばされます）：", "滚轮会停在（没有笔记的视图将被跳过）：");
    public static string WheelChangesViewHint => T(
        "Scroll over the gear to switch between all notes, each tag, archived and trash. Over the tabs it only switches when every note fits; with Ctrl it always does.",
        "Gira la rueda sobre el engranaje para pasar entre notas, cada etiqueta, archivadas y papelera. Sobre las pestañas solo cambia si caben todas las notas; con Ctrl siempre.",
        "Mausrad über dem Zahnrad wechselt zwischen allen Notizen, jedem Tag, Archiv und Papierkorb. Über den Reitern nur, wenn alle Notizen passen; mit Strg immer.",
        "La molette sur l'engrenage passe entre toutes les notes, chaque étiquette, archivées et corbeille. Sur les onglets, seulement si toutes les notes tiennent ; avec Ctrl, toujours.",
        "A roda sobre a engrenagem alterna entre todas as notas, cada etiqueta, arquivadas e lixeira. Sobre as abas só troca se todas as notas couberem; com Ctrl sempre.", "Scorri sull'ingranaggio per passare tra tutte le note, ogni etichetta, archiviate e cestino. Sulle schede cambia solo se entrano tutte le note; con Ctrl lo fa sempre.", "歯車の上でスクロールすると、すべてのノート、各タグ、アーカイブ、ごみ箱を切り替えられます。タブの上では、すべてのノートが収まっているときだけ切り替わります。Ctrl を押すと常に切り替わります。", "在齿轮上滚动，可在所有笔记、各个标签、已归档和回收站之间切换。在标签页上，只有当所有笔记都能放下时才会切换；按住 Ctrl 则始终切换。");
    public static string DockViewAll => T("All notes", "Todas las notas",
        "Alle Notizen", "Toutes les notes", "Todas as notas", "Tutte le note", "すべてのノート", "所有笔记");
    public static string DockViewArchived => T("Archived notes", "Notas archivadas",
        "Archivierte Notizen", "Notes archivées", "Notas arquivadas", "Note archiviate", "アーカイブしたノート", "已归档的笔记");
    public static string DockViewTrash => T("Trash", "Papelera",
        "Papierkorb", "Corbeille", "Lixeira", "Cestino", "ごみ箱", "回收站");
    public static string DockViewTags => T("By tag", "Por etiqueta",
        "Nach Tag", "Par étiquette", "Por etiqueta", "Per etichetta", "タグ別", "按标签");
    public static string DockViewAllTags => T("Choose a tag", "Elegir una etiqueta",
        "Tag auswählen", "Choisir une étiquette", "Escolher uma etiqueta", "Scegli un'etichetta", "タグを選択", "选择标签");
    public static string DockViewNoTags => T("No tags yet", "Aún no hay etiquetas",
        "Noch keine Tags", "Aucune étiquette pour l'instant", "Nenhuma etiqueta ainda", "Ancora nessuna etichetta", "タグはまだありません", "还没有标签");
    public static string NoteTags => T("Tags…", "Etiquetas…",
        "Tags…", "Étiquettes…", "Etiquetas…", "Etichette…", "タグ…", "标签…");
    public static string AddTags => T("+ Tags", "+ Etiquetas",
        "+ Tags", "+ Étiquettes", "+ Etiquetas", "+ Etichette", "+ タグ", "+ 标签");
    public static string EditTagsTooltip => T("Edit tags", "Editar etiquetas",
        "Tags bearbeiten", "Modifier les étiquettes", "Editar etiquetas", "Modifica etichette", "タグを編集", "编辑标签");
    public static string SortTooltip => T("Sort", "Ordenar",
        "Sortieren", "Trier", "Ordenar", "Ordina", "並べ替え", "排序");
    public static string SortDock => T("Dock order", "Orden del dock",
        "Dock-Reihenfolge", "Ordre du dock", "Ordem do dock", "Ordine del dock", "ドックの順序", "停靠栏顺序");
    public static string SortNewest => T("Recent first", "Más recientes",
        "Neueste zuerst", "Les plus récents d'abord", "Mais recentes primeiro", "Prima le più recenti", "新しい順", "最新的在前");
    public static string SortOldest => T("Oldest first", "Más antiguas",
        "Älteste zuerst", "Les plus anciens d'abord", "Mais antigas primeiro", "Prima le più vecchie", "古い順", "最早的在前");
    public static string SortTitle => T("Title (A–Z)", "Título (A-Z)",
        "Titel (A–Z)", "Titre (A–Z)", "Título (A–Z)", "Titolo (A–Z)", "タイトル順 (A–Z)", "标题 (A–Z)");
    public static string SyncInsecureContinue => T("Continue anyway?", "¿Continuar de todos modos?", "Trotzdem fortfahren?", "Continuer quand même ?", "Continuar mesmo assim?", "Continuare comunque?", "このまま続けますか？", "仍要继续吗？");
    public static string SyncInsecureUrlWarning => T(
        "This address uses http:// outside your local network: your notes stay encrypted, but the access token or password travels unprotected. Use https://.",
        "Esta dirección usa http:// fuera de tu red local: las notas siguen cifradas, pero el token o la contraseña viajan sin protección. Usa https://.",
        "Diese Adresse verwendet http:// außerhalb deines lokalen Netzwerks: Die Notizen bleiben verschlüsselt, aber das Zugriffstoken oder Passwort wird ungeschützt übertragen. Verwende https://.",
        "Cette adresse utilise http:// en dehors de ton réseau local : vos notes restent chiffrées, mais le jeton d'accès ou le mot de passe circule sans protection. Utilisez https://.",
        "Este endereço usa http:// fora da sua rede local: suas notas permanecem criptografadas, mas o token de acesso ou a senha trafegam sem proteção. Use https://.", "Questo indirizzo usa http:// fuori dalla tua rete locale: le note restano cifrate, ma il token di accesso o la password viaggia senza protezione. Usa https://.", "このアドレスはローカルネットワーク外で http:// を使っています。ノートは暗号化されたままですが、アクセストークンやパスワードは保護されずに送信されます。https:// を使ってください。", "此地址在本地网络之外使用 http://：您的笔记仍会加密，但访问令牌或密码会不受保护地传输。请使用 https://。");
    public static string HowToUseButton => T("How it works", "Cómo se usa", "So funktioniert's", "Comment ça marche", "Como usar", "Come funziona", "使い方", "使用方法");
    public static string HowToUseBody => T(
        "• The dock: move the mouse to the edge of the screen and click + to create a note.\n" +
        "• Tasks: start a line with ☐ and press Ctrl+Enter to check it off.\n" +
        "• Files: drag a .md or .txt file onto the dock to edit it as a linked note, or import it as a normal note from the + menu.\n" +
        "• Find and undo: Ctrl+Alt+F finds any note; a note trashed or rewritten by mistake comes back from Manage notes or from «Version history» in its ⋯ menu.\n" +
        "• Several devices: in Settings you can sync your notes, always end-to-end encrypted.",
        "• El dock: lleva el ratón al borde de la pantalla y pulsa + para crear una nota.\n" +
        "• Tareas: empieza una línea con ☐ y pulsa Ctrl+Enter para marcarla.\n" +
        "• Archivos: arrastra un .md o .txt sobre el dock para editarlo como nota vinculada, o impórtalo como nota normal desde el menú del +.\n" +
        "• Buscar y deshacer: Ctrl+Alt+F encuentra cualquier nota; una nota tirada o reescrita por error vuelve desde Gestionar notas o desde «Historial de versiones» en su menú ⋯.\n" +
        "• Varios dispositivos: en Ajustes puedes sincronizar tus notas, siempre cifradas de extremo a extremo.",
        "• Der Dock: Bewege die Maus an den Bildschirmrand und klicke auf +, um eine Notiz zu erstellen.\n" +
        "• Aufgaben: Beginne eine Zeile mit ☐ und drücke Strg+Eingabe, um sie abzuhaken.\n" +
        "• Dateien: Ziehe eine .md- oder .txt-Datei auf den Dock, um sie als verknüpfte Notiz zu bearbeiten, oder importiere sie über das +-Menü als normale Notiz.\n" +
        "• Suchen und rückgängig machen: Strg+Alt+F findet jede Notiz; eine versehentlich gelöschte oder überschriebene Notiz holst du über „Notizen verwalten“ oder über „Versionsverlauf“ in ihrem ⋯-Menü zurück.\n" +
        "• Mehrere Geräte: In den Einstellungen kannst du deine Notizen synchronisieren, stets Ende-zu-Ende-verschlüsselt.",
        "• Le dock : déplacez la souris au bord de l'écran et cliquez sur + pour créer une note.\n" +
        "• Tâches : commencez une ligne par ☐ et appuyez sur Ctrl+Entrée pour la cocher.\n" +
        "• Fichiers : glissez un fichier .md ou .txt sur le dock pour le modifier comme note liée, ou importez-le comme note normale depuis le menu +.\n" +
        "• Rechercher et annuler : Ctrl+Alt+F trouve n'importe quelle note ; une note jetée ou réécrite par erreur revient depuis Gérer les notes ou depuis « Historique des versions » dans son menu ⋯.\n" +
        "• Plusieurs appareils : dans les paramètres, vous pouvez synchroniser vos notes, toujours chiffrées de bout en bout.",
        "• O dock: mova o mouse até a borda da tela e clique em + para criar uma nota.\n" +
        "• Tarefas: comece uma linha com ☐ e pressione Ctrl+Enter para marcá-la.\n" +
        "• Arquivos: arraste um arquivo .md ou .txt para o dock para editá-lo como nota vinculada, ou importe-o como nota normal pelo menu +.\n" +
        "• Procurar e desfazer: Ctrl+Alt+F encontra qualquer nota; uma nota descartada ou reescrita por engano volta por Gerenciar notas ou pelo «Histórico de versões» no menu ⋯ dela.\n" +
        "• Vários dispositivos: em Configurações você pode sincronizar suas notas, sempre com criptografia de ponta a ponta.", "• Il dock: porta il mouse sul bordo dello schermo e fai clic su + per creare una nota.\n• Attività: inizia una riga con ☐ e premi Ctrl+Invio per spuntarla.\n• File: trascina un file .md o .txt sul dock per modificarlo come nota collegata, oppure importalo come nota normale dal menu +.\n• Cerca e annulla: Ctrl+Alt+F trova qualsiasi nota; una nota cestinata o riscritta per errore torna da Gestisci le note o da «Cronologia delle versioni» nel suo menu ⋯.\n• Più dispositivi: nelle Impostazioni puoi sincronizzare le note, sempre con cifratura end-to-end.", "• ドック: マウスを画面の端に動かして + をクリックすると、ノートを作成できます。\n• タスク: 行頭に ☐ を入力し、Ctrl+Enter でチェックします。\n• ファイル: .md や .txt ファイルをドックにドラッグすると、リンクされたノートとして編集できます。+ メニューから通常のノートとしてインポートすることもできます。\n• 検索と元に戻す: Ctrl+Alt+F でどのノートも見つかります。誤って削除したり書き換えたりしたノートは、「ノートを管理」またはノートの ⋯ メニューの「バージョン履歴」から戻せます。\n• 複数のデバイス: 設定でノートを同期できます。常にエンドツーエンドで暗号化されます。", "• 程序坞：把鼠标移到屏幕边缘，点击 + 即可创建笔记。\n• 任务：在一行开头输入 ☐，然后按 Ctrl+Enter 勾选。\n• 文件：把 .md 或 .txt 文件拖到程序坞，即可作为链接笔记进行编辑；也可以通过 + 菜单将其作为普通笔记导入。\n• 查找和撤销：按 Ctrl+Alt+F 可找到任何笔记；误删或误改的笔记可以从“管理笔记”或笔记 ⋯ 菜单中的“版本历史”找回。\n• 多台设备：在设置中可以同步您的笔记，始终采用端到端加密。");
    public static string WelcomeTitle => T("Aldune is ready", "Aldune está lista",
        "Aldune ist bereit", "Aldune est prêt", "Aldune está pronto", "Aldune è pronto", "Aldune の準備ができました", "Aldune 已准备就绪");
    public static string WelcomeMessage(Aldune.Core.EdgePosition edge, string? hotkey)
    {
        var (en, es, de, fr, pt, it, ja, zh) = edge switch
        {
            Aldune.Core.EdgePosition.Left => ("left", "izquierdo", "linken", "gauche", "esquerda", "sinistro", "左", "左"),
            Aldune.Core.EdgePosition.Top => ("top", "superior", "oberen", "supérieur", "superior", "superiore", "上", "上"),
            Aldune.Core.EdgePosition.Bottom => ("bottom", "inferior", "unteren", "inférieur", "inferior", "inferiore", "下", "下"),
            _ => ("right", "derecho", "rechten", "droit", "direita", "destro", "右", "右"),
        };
        return hotkey is null
            ? T($"Your notes live on the {en} edge of the screen: move the mouse there and click + to create one.",
                $"Tus notas viven en el borde {es} de la pantalla: lleva el ratón ahí y pulsa + para crear una.",
                $"Deine Notizen leben am {de} Bildschirmrand: Bewege die Maus dorthin und klicke auf +, um eine zu erstellen.",
                $"Vos notes se trouvent sur le bord {fr} de l'écran : déplacez la souris là et cliquez sur + pour en créer une.",
                $"Suas notas ficam na borda {pt} da tela: mova o mouse até lá e clique em + para criar uma.", $"Le tue note vivono sul bordo {it} dello schermo: porta il mouse lì e fai clic su + per crearne una.", $"ノートは画面の{ja}端にあります。マウスをそこに動かして + をクリックすると、ノートを作成できます。", $"您的笔记位于屏幕的{zh}边缘：把鼠标移到那里并点击 + 即可创建笔记。")
            : T($"Your notes live on the {en} edge of the screen: move the mouse there, or press {hotkey} to create one.",
                $"Tus notas viven en el borde {es} de la pantalla: lleva el ratón ahí, o pulsa {hotkey} para crear una.",
                $"Deine Notizen leben am {de} Bildschirmrand: Bewege die Maus dorthin oder drücke {hotkey}, um eine zu erstellen.",
                $"Vos notes se trouvent sur le bord {fr} de l'écran : déplacez la souris là ou appuyez sur {hotkey} pour en créer une.",
                $"Suas notas ficam na borda {pt} da tela: mova o mouse até lá ou pressione {hotkey} para criar uma.", $"Le tue note vivono sul bordo {it} dello schermo: porta il mouse lì, oppure premi {hotkey} per crearne una.", $"ノートは画面の{ja}端にあります。マウスをそこに動かすか、{hotkey} を押すと、ノートを作成できます。", $"您的笔记位于屏幕的{zh}边缘：把鼠标移到那里，或按 {hotkey} 即可创建笔记。");
    }
    public static string TagPanelTitle => T("Tags", "Etiquetas",
        "Tags", "Tags", "Tags", "Etichette", "タグ", "标签");
    public static string TagPanelHint => T("Changes are saved as you tick them.", "Se guardan al marcarlas.",
        "Die Änderungen werden beim Abhaken gespeichert.",
        "Les modifications sont enregistrées au fur et à mesure.",
        "As alterações são salvas ao marcá-las.", "Le modifiche vengono salvate mentre le spunti.", "チェックすると変更はすぐに保存されます。", "勾选后更改会立即保存。");
    public static string TagPanelEmpty => T("No tags yet. Create the first one below.", "Aún no hay etiquetas. Crea la primera aquí debajo.",
        "Noch keine Tags. Erstelle unten den ersten.",
        "Aucun tag pour l'instant. Créez le premier ci-dessous.",
        "Nenhuma tag ainda. Crie a primeira abaixo.", "Ancora nessuna etichetta. Crea la prima qui sotto.", "タグはまだありません。下で最初のタグを作成してください。", "还没有标签。请在下方创建第一个。");
    public static string NewTagPlaceholder => T("New tag", "Nueva etiqueta",
        "Neuer Tag", "Nouveau tag", "Nova tag", "Nuova etichetta", "新しいタグ", "新标签");
    public static string ManageTags => T("Manage tags", "Gestionar etiquetas",
        "Tags verwalten", "Gérer les tags", "Gerenciar tags", "Gestisci le etichette", "タグを管理", "管理标签");
    public static string NewTag => T("New tag", "Nueva etiqueta",
        "Neuer Tag", "Nouveau tag", "Nova tag", "Nuova etichetta", "新しいタグ", "新标签");
    public static string CreateTag => T("Create", "Crear",
        "Erstellen", "Créer", "Criar", "Crea", "作成", "创建");
    public static string DeleteTag => T("Delete", "Eliminar",
        "Löschen", "Supprimer", "Excluir", "Elimina", "削除", "删除");
    public static string DeleteTagTooltip => T("Delete tag (the notes stay)", "Eliminar etiqueta (las notas se quedan)",
        "Tag löschen (die Notizen bleiben)", "Supprimer le tag (les notes restent)", "Excluir tag (as notas ficam)", "Elimina etichetta (le note restano)", "タグを削除（ノートは残ります）", "删除标签（便笺保留）");
    /// <summary>Name of a key in a shortcut, as printed on a keyboard of this language (see <c>HotkeyBinding.Localize</c>).</summary>
    public static string KeyName(string token) => token switch
    {
        "Ctrl" => T("Ctrl", "Ctrl", "Strg", "Ctrl", "Ctrl", "Ctrl", "Ctrl", "Ctrl"),
        "Shift" => T("Shift", "Mayús", "Umschalt", "Maj", "Shift", "Maiusc", "Shift", "Shift"),
        "Space" => T("Space", "Espacio", "Leertaste", "Espace", "Espaço", "Spazio", "スペース", "空格"),
        "Insert" => T("Insert", "Insert", "Einfg", "Inser", "Insert", "Ins", "Insert", "Insert"),
        "Delete" => T("Delete", "Supr", "Entf", "Suppr", "Delete", "Canc", "Delete", "Delete"),
        "Unassigned" => T("not set", "sin asignar", "nicht belegt", "non défini", "não definido", "non assegnato", "未設定", "未设置"),
        _ => token,
    };

    public static string SettingsSearchHint => T("Search settings (Ctrl+F)", "Buscar en Ajustes (Ctrl+F)",
        "Einstellungen durchsuchen (Strg+F)", "Rechercher dans les réglages (Ctrl+F)", "Pesquisar nas configurações (Ctrl+F)", "Cerca nelle impostazioni (Ctrl+F)", "設定を検索 (Ctrl+F)", "搜索设置 (Ctrl+F)");
    public static string SettingsSearchNone => T("Nothing found", "No se encontró nada",
        "Nichts gefunden", "Aucun résultat", "Nada encontrado", "Nessun risultato", "見つかりません", "未找到");
    public static string DeleteTagWithNotesTooltip => T("Delete tag and its notes (they go to the trash)", "Eliminar etiqueta y sus notas (van a la papelera)",
        "Tag und seine Notizen löschen (sie kommen in den Papierkorb)", "Supprimer le tag et ses notes (elles vont à la corbeille)", "Excluir tag e suas notas (vão para a lixeira)", "Elimina etichetta e le sue note (vanno nel cestino)", "タグとそのノートを削除（ゴミ箱へ移動します）", "删除标签及其便笺（移入回收站）");
    public static string DeleteTagWithNotesTitle => T("Delete tag and its notes", "Borrar etiqueta y sus notas",
        "Tag und seine Notizen löschen", "Supprimer le tag et ses notes", "Excluir tag e suas notas", "Elimina etichetta e le sue note", "タグとそのノートを削除", "删除标签及其便笺");
    public static string DeleteTagWithNotesConfirm(string tag, int count) => T(
        $"The notes with the tag \"{tag}\" ({count}) will go to the trash. You can restore them from there.",
        $"Las notas con la etiqueta \"{tag}\" ({count}) irán a la papelera. Puedes restaurarlas desde allí.",
        $"Die Notizen mit dem Tag \"{tag}\" ({count}) kommen in den Papierkorb. Dort kannst du sie wiederherstellen.",
        $"Les notes avec le tag \"{tag}\" ({count}) iront à la corbeille. Vous pourrez les y restaurer.",
        $"As notas com a tag \"{tag}\" ({count}) irão para a lixeira. Você pode restaurá-las de lá.",
        $"Le note con l'etichetta \"{tag}\" ({count}) andranno nel cestino. Potrai ripristinarle da lì.",
        $"タグ「{tag}」が付いたノート（{count}件）はゴミ箱に移動します。ゴミ箱から元に戻せます。",
        $"带有标签“{tag}”的便笺（{count} 条）将移入回收站，可在那里恢复。");
    public static string MoveTagUpTooltip(string tag) => T($"Move {tag} up", $"Subir {tag}", $"{tag} nach oben", $"Monter {tag}", $"Subir {tag}", $"Sposta {tag} su", $"{tag} を上へ移動", $"将 {tag} 上移");
    public static string MoveTagDownTooltip(string tag) => T($"Move {tag} down", $"Bajar {tag}", $"{tag} nach unten", $"Descendre {tag}", $"Descer {tag}", $"Sposta {tag} giù", $"{tag} を下へ移動", $"将 {tag} 下移");
    public static string ViewLabelSectionTitle => T("View name above the notes", "Nombre de la vista sobre las notas", "Name der Ansicht über den Notizen",
        "Nom de la vue au-dessus des notes", "Nome da vista acima das notas", "Nome della vista sopra le note", "ノートの上にビュー名を表示", "在便笺上方显示视图名称");
    public static string ViewLabelHint => T("Click it to change the view. You can also choose this by right-clicking the views button of the dock.", "Púlsalo para cambiar de vista. También puedes elegir esto con clic derecho en el botón de vistas del dock.", "Anklicken, um die Ansicht zu wechseln. Du kannst das auch per Rechtsklick auf die Ansichtstaste des Docks wählen.", "Cliquez dessus pour changer de vue. Vous pouvez aussi le choisir par un clic droit sur le bouton des vues du dock.", "Clique nele para mudar de vista. Você também pode escolher isto com o botão direito no botão de vistas do dock.", "Fai clic per cambiare vista. Puoi sceglierlo anche con il clic destro sul pulsante delle viste del dock.", "クリックするとビューを切り替えられます。ドックのビュー ボタンを右クリックしても選べます。", "点击它即可切换视图。也可以右键点击停靠栏的视图按钮来选择。");
    public static string ViewLabelHidden => T("Never show the view name", "No mostrar nunca el nombre de la vista", "Den Namen der Ansicht nie anzeigen", "Ne jamais afficher le nom de la vue", "Nunca mostrar o nome da vista", "Non mostrare mai il nome della vista", "ビュー名を表示しない", "从不显示视图名称");
    public static string ViewLabelWhenChanging => T("Only when I change the view", "Solo al cambiar de vista", "Nur beim Wechseln der Ansicht",
        "Seulement au changement de vue", "Somente ao mudar de vista", "Solo quando cambio vista", "ビューを切り替えたときだけ", "仅在切换视图时");
    public static string ViewLabelWhenFiltered => T("Fixed while a tag, archive or trash is shown", "Fijo mientras se ve una etiqueta, el archivo o la papelera",
        "Fest, solange ein Tag, das Archiv oder der Papierkorb gezeigt wird", "Fixe tant qu'un tag, les archives ou la corbeille sont affichés",
        "Fixo enquanto uma tag, o arquivo ou a lixeira estão à vista", "Fisso mentre si vede un'etichetta, l'archivio o il cestino", "タグ・アーカイブ・ゴミ箱の表示中は固定", "查看标签、归档或回收站时固定显示");
    public static string ViewLabelAlways => T("Always fixed (also in Active)", "Siempre fijo (también en Activas)", "Immer fest (auch bei Aktiv)",
        "Toujours fixe (aussi dans Actives)", "Sempre fixo (também em Ativas)", "Sempre fisso (anche in Attive)", "常に固定（アクティブも含む）", "始终固定（包括活动笔记）");
    public static string WhatsNewButton => T("What's new", "Novedades", "Neuerungen", "Nouveautés", "Novidades", "Novità", "新機能", "新内容");
    public static string WhatsNewMore => T("All changes:", "Todos los cambios:", "Alle Änderungen:", "Tous les changements :", "Todas as mudanças:", "Tutte le modifiche:", "すべての変更:", "全部更改:");
    public static string WhatsNew240Links => T("Ctrl+click opens web addresses (http and https) written in a note.", "Ctrl+clic abre las direcciones web (http y https) escritas en una nota.", "Strg+Klick öffnet Webadressen (http und https) in einer Notiz.", "Ctrl+clic ouvre les adresses web (http et https) écrites dans une note.", "Ctrl+clique abre endereços web (http e https) escritos em uma nota.", "Ctrl+clic apre gli indirizzi web (http e https) scritti in una nota.", "ノートに書かれた Web アドレス（http / https）を Ctrl+クリックで開けます。", "按住 Ctrl 单击便笺中的网址（http 和 https）即可打开。");
    public static string WhatsNew240Close => T("Closing a note, the notes manager or Settings now fades the whole window.", "Al cerrar una nota, el gestor o Ajustes, la ventana entera se desvanece.", "Beim Schließen einer Notiz, der Notizenverwaltung oder der Einstellungen blendet das ganze Fenster aus.", "En fermant une note, le gestionnaire ou les Paramètres, toute la fenêtre s'estompe.", "Ao fechar uma nota, o gerenciador ou as Configurações, a janela inteira se desvanece.", "Chiudendo una nota, la gestione o le Impostazioni, l'intera finestra sfuma.", "ノート・ノート管理・設定を閉じるとき、ウィンドウ全体がフェードアウトします。", "关闭便笺、便笺管理器或设置时，整个窗口会渐隐。");
    public static string WhatsNew250Tags => T("Your tags in your own order: use the arrows in Manage tags (this PC only).", "Tus etiquetas en el orden que quieras: usa las flechas en Gestionar etiquetas (solo en este equipo).", "Deine Tags in eigener Reihenfolge: Pfeile unter „Tags verwalten“ (nur auf diesem PC).", "Vos tags dans l'ordre de votre choix : flèches dans « Gérer les tags » (sur ce PC uniquement).", "Suas tags na ordem que quiser: use as setas em Gerenciar tags (somente neste PC).", "Le tue etichette nell'ordine che vuoi: frecce in Gestisci etichette (solo su questo PC).", "タグを好きな順に並べられます。「タグの管理」の矢印を使います（このPCのみ）。", "标签可按自己的顺序排列：在“管理标签”中使用箭头（仅限此电脑）。");
    public static string WhatsNew260Label => T("The dock can keep the name of the current view above the notes (Settings → Dock). Click it to change view.", "El dock puede mantener sobre las notas el nombre de la vista actual (Ajustes → Dock). Púlsalo para cambiar de vista.", "Das Dock kann den Namen der aktuellen Ansicht über den Notizen anzeigen (Einstellungen → Dock). Anklicken wechselt die Ansicht.", "Le dock peut garder le nom de la vue actuelle au-dessus des notes (Paramètres → Dock). Cliquez dessus pour changer de vue.", "O dock pode manter acima das notas o nome da vista atual (Configurações → Dock). Clique nele para mudar de vista.", "Il dock può mostrare sopra le note il nome della vista attuale (Impostazioni → Dock). Fai clic per cambiare vista.", "ドックは現在のビュー名をノートの上に表示できます（設定 → ドック）。クリックでビューを切り替えます。", "停靠栏可在便笺上方显示当前视图名称（设置 → 停靠栏），点击即可切换视图。");
    public static string WhatsNew270Window => T("After every update this window lists what is new. You can open it again from Settings → About.", "Después de cada actualización esta ventana te cuenta las novedades. Puedes abrirla de nuevo en Ajustes → Acerca de.", "Nach jedem Update zeigt dieses Fenster die Neuerungen. Du kannst es unter Einstellungen → Info erneut öffnen.", "Après chaque mise à jour, cette fenêtre liste les nouveautés. Rouvrez-la dans Paramètres → À propos.", "Após cada atualização, esta janela lista as novidades. Reabra em Configurações → Sobre.", "Dopo ogni aggiornamento questa finestra elenca le novità. Riaprila da Impostazioni → Informazioni.", "更新のたびに、この画面で新機能をお知らせします。設定 → 情報 からいつでも開けます。", "每次更新后，此窗口都会列出新内容。可在 设置 → 关于 中再次打开。");
    public static string WhatsNew271Fixes => T("Switching views with the mouse wheel is much smoother with many notes, the view name no longer lingers in the old spot, and the pin shows on dark rows of the notes manager.", "Cambiar de vista con la rueda va mucho más fluido con muchas notas, el nombre de la vista ya no se queda en el sitio viejo y la chincheta se ve en las filas oscuras del gestor.", "Das Wechseln der Ansicht mit dem Mausrad ist bei vielen Notizen deutlich flüssiger, der Ansichtsname bleibt nicht mehr am alten Platz hängen, und die Stecknadel ist auf dunklen Zeilen des Notizen-Managers sichtbar.", "Changer de vue à la molette est bien plus fluide avec beaucoup de notes, le nom de la vue ne reste plus à l'ancien emplacement et l'épingle est visible sur les lignes sombres du gestionnaire.", "Trocar de vista com a roda do mouse ficou bem mais fluido com muitas notas, o nome da vista não fica mais no lugar antigo e o alfinete aparece nas linhas escuras do gerenciador.", "Cambiare vista con la rotellina è molto più fluido con tante note, il nome della vista non resta più nel posto vecchio e la puntina si vede sulle righe scure del gestore.", "ノートが多いときのマウスホイールでのビュー切り替えが大幅にスムーズになりました。ビュー名が元の位置に残らなくなり、ノート管理の暗い行でもピンが見えるようになりました。", "笔记很多时，用鼠标滚轮切换视图更流畅；视图名称不再停留在旧位置；笔记管理器的深色行也能看到图钉。");
    public static string WhatsNew300Invites => T("Invitations: join a shared server with a one-use code, or invite someone, from Settings → Sync. Each person gets a private space and a key made on their own device.", "Invitaciones: únete a un servidor compartido con un código de un solo uso, o invita a alguien, desde Ajustes → Sync. Cada persona tiene su espacio privado y una clave creada en su dispositivo.", "Einladungen: Tritt einem geteilten Server mit einem Einmalcode bei oder lade jemanden ein, unter Einstellungen → Sync. Jeder bekommt einen privaten Bereich und einen auf dem eigenen Gerät erzeugten Schlüssel.", "Invitations : rejoignez un serveur partagé avec un code à usage unique, ou invitez quelqu’un, dans Réglages → Sync. Chacun a son espace privé et une clé créée sur son appareil.", "Convites: entre em um servidor compartilhado com um código de uso único, ou convide alguém, em Configurações → Sync. Cada pessoa tem um espaço privado e uma chave criada no próprio dispositivo.", "Inviti: unisciti a un server condiviso con un codice monouso, o invita qualcuno, da Impostazioni → Sync. Ognuno ha uno spazio privato e una chiave creata sul proprio dispositivo.", "招待：設定 → 同期から、1回限りのコードで共有サーバーに参加したり、他の人を招待したりできます。各自が専用スペースと、自分の端末で作った鍵を持ちます。", "邀请：在 设置 → 同步 中用一次性代码加入共享服务器，或邀请他人。每个人都有私人空间和在自己设备上生成的密钥。");
    public static string WhatsNew300People => T("People on this server: see everyone who joined with an invitation and revoke their access, from Settings → Sync.", "Personas de este servidor: ve quién se unió con una invitación y revoca su acceso, desde Ajustes → Sync.", "Personen auf diesem Server: sieh, wer per Einladung beigetreten ist, und widerrufe den Zugang, unter Einstellungen → Sync.", "Personnes sur ce serveur : voyez qui a rejoint avec une invitation et révoquez son accès, dans Réglages → Sync.", "Pessoas neste servidor: veja quem entrou com um convite e revogue o acesso, em Configurações → Sync.", "Persone su questo server: vedi chi si è unito con un invito e revoca l’accesso, da Impostazioni → Sync.", "このサーバーの利用者：招待で参加した人を確認し、設定 → 同期からアクセスを取り消せます。", "此服务器上的人员：在 设置 → 同步 中查看通过邀请加入的人并撤销其访问权限。");
    public static string WhatsNew300Shadow => T("Dock: the shadow on the cards can be turned off in Settings.", "Dock: la sombra de las tarjetas se puede apagar en Ajustes.", "Dock: Der Schatten auf den Karten lässt sich in den Einstellungen ausschalten.", "Dock : l’ombre des cartes peut être désactivée dans les Réglages.", "Dock: a sombra dos cartões pode ser desativada em Configurações.", "Dock: l’ombra delle schede si può disattivare nelle Impostazioni.", "ドック：カードの影を設定でオフにできます。", "停靠栏：可在设置中关闭卡片阴影。");
    public static string WhatsNew300Sync => T("Sync settings: a link to the server guide, and the profile name now follows the profile you pick.", "Ajustes de sync: un enlace a la guía del servidor, y el nombre del perfil ahora sigue al perfil que eliges.", "Sync-Einstellungen: ein Link zur Server-Anleitung, und der Profilname folgt jetzt dem gewählten Profil.", "Réglages de sync : un lien vers le guide du serveur, et le nom du profil suit désormais le profil choisi.", "Configurações de sync: um link para o guia do servidor, e o nome do perfil agora acompanha o perfil escolhido.", "Impostazioni sync: un link alla guida del server e il nome del profilo ora segue il profilo scelto.", "同期設定：サーバーガイドへのリンクを追加し、プロファイル名が選んだプロファイルに追従するようになりました。", "同步设置：新增服务器指南链接，配置文件名称现在会跟随所选配置文件。");
    public static string WhatsNew300Look => T("Sync the look: turn it on per profile in Settings → Sync and your appearance and colors follow you across devices.", "Sincronizar el aspecto: actívalo por perfil en Ajustes → Sync y tu aspecto y tus colores te siguen entre dispositivos.", "Aussehen synchronisieren: pro Profil unter Einstellungen → Sync aktivieren, und Aussehen und Farben folgen dir auf allen Geräten.", "Synchroniser l’apparence : activez-le par profil dans Réglages → Sync et votre apparence et vos couleurs vous suivent d’un appareil à l’autre.", "Sincronizar a aparência: ative por perfil em Configurações → Sync e sua aparência e cores acompanham você entre dispositivos.", "Sincronizza l’aspetto: attivalo per profilo in Impostazioni → Sync e aspetto e colori ti seguono tra i dispositivi.", "外観の同期：設定 → 同期でプロファイルごとにオンにすると、外観と色がデバイス間で引き継がれます。", "同步外观：在 设置 → 同步 中按配置文件开启，外观和颜色会在设备间同步。");
    public static string WhatsNew300Tidy => T("Manage notes: «Reset layout» puts every note back at its standard size and place (also in Settings → Notes), and tags can now have a color (Manage tags).", "Gestionar notas: «Restaurar posiciones» devuelve todas las notas a su tamaño y sitio de siempre (también en Ajustes → Notas), y las etiquetas pueden tener ahora un color (Gestionar etiquetas).",
        "Notizen verwalten: «Layout zurücksetzen» bringt alle Notizen auf Standardgröße und -platz zurück (auch unter Einstellungen → Notizen), und Tags können jetzt eine Farbe haben (Tags verwalten).", "Gérer les notes : « Rétablir les positions » remet chaque note à sa taille et à sa place standard (aussi dans Réglages → Notes), et les tags peuvent maintenant avoir une couleur (Gérer les tags).",
        "Gerenciar notas: «Restaurar posições» devolve cada nota ao tamanho e lugar padrão (também em Ajustes → Notas), e as tags agora podem ter uma cor (Gerenciar tags).", "Gestisci note: «Ripristina posizioni» riporta ogni nota alla dimensione e al posto standard (anche in Impostazioni → Note), e le etichette possono ora avere un colore (Gestisci etichette).",
        "ノートの管理:「配置を元に戻す」ですべてのノートが標準のサイズと位置に戻ります（設定 → ノートにもあります）。タグに色を付けられるようになりました（タグの管理）。", "管理便笺：“恢复位置”可让所有便笺回到标准大小和位置（设置 → 便笺中也有），标签现在可以设置颜色（管理标签）。");
    public static string WhatsNew300Search => T("Settings: a search box (Ctrl+F) that forgives typos and accents. Two new note color sets (Aldune and Jewel) and one coherent red for destructive actions.", "Ajustes: un buscador (Ctrl+F) que perdona erratas y acentos. Dos juegos nuevos de colores de nota (Aldune y Joya) y un rojo coherente para las acciones destructivas.", "Einstellungen: eine Suche (Strg+F), die Tippfehler und Akzente verzeiht. Zwei neue Notenfarbsets (Aldune und Juwel) und ein einheitliches Rot für zerstörerische Aktionen.", "Réglages : une recherche (Ctrl+F) qui pardonne les fautes de frappe et les accents. Deux nouveaux jeux de couleurs de notes (Aldune et Joyau) et un rouge cohérent pour les actions destructrices.", "Configurações: uma busca (Ctrl+F) que perdoa erros de digitação e acentos. Dois novos conjuntos de cores de nota (Aldune e Joia) e um vermelho coerente para as ações destrutivas.", "Impostazioni: una ricerca (Ctrl+F) che perdona errori di battitura e accenti. Due nuovi set di colori delle note (Aldune e Gioiello) e un rosso coerente per le azioni distruttive.", "設定：誤字やアクセントを大目に見る検索（Ctrl+F）。新しいノートの色セット（Alduneとジュエル）と、破壊的な操作用の統一された赤。", "设置：新增容错的搜索（Ctrl+F，可忽略错别字和重音）。两套新的便签配色（Aldune 和宝石）以及用于破坏性操作的统一红色。");
    public static string WhatsNew300TagNotes => T("Manage tags: a second button deletes a tag together with its notes (they go to the trash, after a confirmation).", "Gestionar etiquetas: un segundo botón elimina una etiqueta junto con sus notas (van a la papelera, tras confirmar).", "Tags verwalten: Eine zweite Schaltfläche löscht einen Tag zusammen mit seinen Notizen (sie kommen nach einer Bestätigung in den Papierkorb).", "Gérer les tags : un second bouton supprime un tag avec ses notes (elles vont à la corbeille, après confirmation).", "Gerenciar tags: um segundo botão exclui uma tag junto com suas notas (vão para a lixeira, após confirmação).", "Gestisci etichette: un secondo pulsante elimina un’etichetta insieme alle sue note (vanno nel cestino, dopo conferma).", "タグの管理：2つ目のボタンでタグとそのノートをまとめて削除できます（確認後、ゴミ箱へ移動します）。", "管理标签：新增第二个按钮，可同时删除标签及其便签（确认后移入回收站）。");
    public static string WhatsNew300Polish => T("Smoother details: one scroll bar everywhere (centred under the close button), changing the dock's view fades the old tabs into the new ones without a blink, and color notices are links to the setting they talk about.", "Detalles más finos: una sola barra de scroll en todas partes (centrada bajo el botón de cerrar), cambiar la vista del dock funde las pestañas viejas con las nuevas sin parpadeo, y los avisos de color son enlaces al ajuste del que hablan.", "Feinere Details: eine einheitliche Bildlaufleiste überall (zentriert unter der Schließen-Schaltfläche), der Wechsel der Dock-Ansicht blendet die alten Tabs ohne Flackern in die neuen über, und Farbhinweise sind Links zur jeweiligen Einstellung.", "Détails plus soignés : une seule barre de défilement partout (centrée sous le bouton de fermeture), changer la vue du dock fond les anciens onglets dans les nouveaux sans clignotement, et les avis de couleur renvoient au réglage concerné.", "Detalhes mais refinados: uma única barra de rolagem em todo lugar (centralizada sob o botão de fechar), trocar a vista do dock funde as abas antigas nas novas sem piscar, e os avisos de cor são links para a configuração de que falam.", "Dettagli più curati: un’unica barra di scorrimento ovunque (centrata sotto il pulsante di chiusura), cambiando la vista del dock le schede vecchie sfumano in quelle nuove senza sfarfallio, e gli avvisi sul colore sono link all’impostazione di cui parlano.", "細部の改善：スクロールバーをどこでも統一（閉じるボタンの真下に中央揃え）、ドックの表示を切り替えるとちらつきなく古いタブから新しいタブへ切り替わり、色に関する通知は該当の設定へのリンクになりました。", "细节更精致：所有位置统一使用同一种滚动条（位于关闭按钮正下方），切换停靠栏视图时旧标签平滑过渡到新标签而不闪烁，颜色提示现在是指向相应设置的链接。");

    public static string WhatsNew300DockViews => T("Dock: changing view now gathers the cards into a pile next to the button bar and spreads the new ones out, on every edge; the wheel can skip the tags you choose (Settings -> Dock) and there is an optional views button; after opening Manage notes or Settings from the dock, it folds sooner once the cursor leaves.", "Dock: al cambiar de vista las tarjetas se recogen en una pila junto a la barra de botones y se reparten las nuevas, en todos los bordes; la rueda puede saltarse las etiquetas que elijas (Ajustes -> Dock) y hay un botón de vistas opcional; tras abrir Gestionar notas o Ajustes desde el dock, se pliega antes cuando el cursor sale.", "Dock: Beim Ansichtswechsel werden die Karten neben der Schaltflächenleiste zu einem Stapel gesammelt und die neuen aufgefächert, an jedem Rand; das Rad kann Tags überspringen, die du wählst (Einstellungen -> Dock), und es gibt eine optionale Ansichten-Schaltfläche; nach dem Öffnen von Notizen verwalten oder Einstellungen schließt sich das Dock früher, sobald der Zeiger es verlässt.", "Dock : en changeant de vue, les cartes se rassemblent en pile près de la barre de boutons puis les nouvelles se déploient, sur chaque bord ; la molette peut sauter les tags de votre choix (Réglages -> Dock) et un bouton des vues est disponible en option ; après avoir ouvert Gérer les notes ou les Réglages depuis le dock, il se replie plus tôt dès que le curseur le quitte.", "Dock: ao trocar de vista, os cartões se juntam numa pilha junto à barra de botões e os novos se espalham, em todas as bordas; a roda pode pular as tags que você escolher (Configurações -> Dock) e há um botão de vistas opcional; depois de abrir Gerenciar notas ou as Configurações pelo dock, ele se recolhe mais cedo quando o cursor sai.", "Dock: cambiando vista, le schede si raccolgono in una pila accanto alla barra dei pulsanti e quelle nuove si aprono a ventaglio, su ogni bordo; la rotellina può saltare le etichette che scegli (Impostazioni -> Dock) ed è disponibile un pulsante delle viste opzionale; dopo aver aperto Gestisci note o le Impostazioni dal dock, si richiude prima quando il cursore esce.", "ドック：表示を切り替えると、カードがボタンバーの横で山のようにまとまり、新しいカードが広がります（すべての端で）。ホイールで飛ばすタグを選べ（設定 -> ドック）、表示切り替えボタンも任意で追加できます。ドックからノートの管理や設定を開いたあと、カーソルが離れると以前より早く閉じます。", "停靠栏：切换视图时，卡片会在按钮条旁聚成一叠，新的卡片再展开（所有边缘都一样）；滚轮可以跳过您选择的标签（设置 -> 停靠栏），还可以选择显示一个视图按钮；从停靠栏打开“管理笔记”或设置后，光标离开时它会更早收起。");

    public static string WhatsNew300Live => T(
        "Edits now reach your other devices a few seconds after you stop typing, not at the next sync interval. Manage notes and the dock follow each other's view and tag, and the Pastel and XP note colors have dark versions (Settings also offers to repaint existing notes when you change the set or tone).",
        "Las ediciones llegan a tus otros dispositivos unos segundos después de dejar de escribir, no en el siguiente intervalo de sync. Gestionar notas y el dock se siguen en vista y etiqueta, y los colores de nota Pastel y XP tienen versión oscura (Ajustes también ofrece repintar las notas existentes al cambiar de juego o de tono).",
        "Änderungen erreichen deine anderen Geräte wenige Sekunden nach dem Tippen, nicht erst im nächsten Sync-Intervall. Notizenverwaltung und Dock folgen einander in Ansicht und Tag, und die Notenfarben Pastell und XP haben dunkle Varianten (die Einstellungen bieten auch an, vorhandene Notizen beim Wechsel von Satz oder Ton neu einzufärben).",
        "Les modifications arrivent sur vos autres appareils quelques secondes après la fin de la frappe, et non à l’intervalle de sync suivant. La gestion des notes et le dock se suivent pour la vue et le tag, et les couleurs Pastel et XP ont des versions sombres (les Réglages proposent aussi de recolorer les notes existantes quand vous changez de jeu ou de ton).",
        "As edições chegam aos seus outros dispositivos poucos segundos depois de você parar de digitar, e não no próximo intervalo de sync. Gerenciar notas e o dock se acompanham na vista e na tag, e as cores de nota Pastel e XP têm versões escuras (as Configurações também oferecem recolorir as notas existentes ao trocar de conjunto ou de tom).",
        "Le modifiche raggiungono gli altri dispositivi pochi secondi dopo che smetti di scrivere, non al prossimo intervallo di sync. Gestisci note e dock si seguono per vista ed etichetta, e i colori delle note Pastello e XP hanno versioni scure (le Impostazioni offrono anche di ricolorare le note esistenti quando cambi set o tono).",
        "編集は入力をやめて数秒後に他のデバイスへ届きます（次の同期間隔を待ちません）。ノート管理とドックはビューとタグが連動し、パステルとXPのノート色にダーク版が加わりました（セットやトーンを変えると、既存のノートの色を付け直すか設定が尋ねます）。",
        "编辑在您停止输入几秒后即可到达其他设备，而不必等到下一个同步间隔。笔记管理器与停靠栏的视图和标签会互相跟随，粉彩和 XP 便签配色新增深色版本（更改配色或色调时，设置还会询问是否为现有笔记重新上色）。");
    public static string WhatsNew330Drag => T(
        "Reorder tasks by dragging: point at the left margin of a task and drag its grip (a long task moves whole). Alt+Up and Alt+Down still work.",
        "Reordena las tareas arrastrando: coloca el ratón en el margen izquierdo de una tarea y arrastra su asa (una tarea larga se mueve entera). Alt+Arriba y Alt+Abajo siguen funcionando.",
        "Aufgaben per Ziehen neu ordnen: Zeiger an den linken Rand einer Aufgabe halten und den Griff ziehen (eine lange Aufgabe wandert komplett). Alt+Oben und Alt+Unten funktionieren weiter.",
        "Réorganisez les tâches en les faisant glisser : placez le pointeur dans la marge gauche d'une tâche et tirez sa poignée (une tâche longue se déplace en entier). Alt+Haut et Alt+Bas fonctionnent toujours.",
        "Reordene as tarefas arrastando: aponte para a margem esquerda de uma tarefa e arraste a alça (uma tarefa longa se move inteira). Alt+Cima e Alt+Baixo continuam funcionando.",
        "Riordina le attività trascinando: punta il margine sinistro di un'attività e trascina la maniglia (un'attività lunga si sposta per intero). Alt+Su e Alt+Giù continuano a funzionare.",
        "タスクをドラッグで並べ替え：タスクの左余白にポインターを置き、ハンドルをドラッグします（長いタスクも丸ごと移動）。Alt+上 と Alt+下 も引き続き使えます。",
        "拖动重新排序任务：将指针移到任务左侧空白处并拖动手柄（较长的任务会整条移动）。Alt+上 和 Alt+下 仍然可用。");
    public static string WhatsNew330Settings => T(
        "Settings now says which notes ignore the done-task switches (they have their own choice) and warns that, with sync on, deleting done tasks also happens on your other devices.",
        "Ajustes ahora dice qué notas ignoran los interruptores de tareas hechas (tienen su propia opción) y avisa de que, con la sincronización activa, borrar tareas hechas también ocurre en tus otros dispositivos.",
        "Die Einstellungen zeigen jetzt, welche Notizen die Schalter für erledigte Aufgaben ignorieren (eigene Einstellung), und warnen, dass bei aktiver Synchronisierung das Löschen erledigter Aufgaben auch auf deinen anderen Geräten geschieht.",
        "Les Réglages indiquent maintenant quelles notes ignorent les interrupteurs des tâches faites (elles ont leur propre choix) et avertissent qu'avec la synchronisation, supprimer des tâches faites se produit aussi sur vos autres appareils.",
        "As Configurações agora dizem quais notas ignoram os interruptores das tarefas concluídas (têm escolha própria) e avisam que, com a sincronização ativa, apagar tarefas concluídas também acontece nos seus outros dispositivos.",
        "Le Impostazioni ora indicano quali note ignorano gli interruttori delle attività completate (hanno una scelta propria) e avvisano che, con la sincronizzazione attiva, eliminare le attività completate avviene anche sugli altri dispositivi.",
        "設定で、完了タスクのスイッチに従わないノート（独自の設定を持つノート）が分かるようになり、同期がオンのときは完了タスクの削除が他のデバイスでも行われることを知らせます。",
        "设置现在会说明哪些笔记不受已完成任务开关影响（有自己的设置），并提醒：开启同步后，删除已完成任务也会在您的其他设备上发生。");
    public static string WhatsNew330Polish => T(
        "Smoother details: the settings page fades at the edges where it keeps scrolling, colored rows in Manage notes have cleaner corners, and the installer has a new welcome panel.",
        "Detalles más finos: la página de Ajustes se desvanece en los bordes donde sigue el scroll, las filas de color de Gestionar notas tienen esquinas más limpias y el instalador tiene un panel de bienvenida nuevo.",
        "Feinere Details: Die Einstellungsseite blendet an den Rändern aus, an denen sie weiter scrollt, farbige Zeilen in der Notizenverwaltung haben sauberere Ecken, und das Installationsprogramm hat ein neues Willkommenspanel.",
        "Détails plus soignés : la page des Réglages s'estompe aux bords où elle continue de défiler, les lignes colorées de la gestion des notes ont des coins plus nets et l'installateur a un nouveau panneau d'accueil.",
        "Detalhes mais refinados: a página de Configurações esmaece nas bordas onde continua a rolar, as linhas coloridas do Gerenciar notas têm cantos mais limpos e o instalador tem um novo painel de boas-vindas.",
        "Dettagli più curati: la pagina delle Impostazioni sfuma ai bordi dove continua a scorrere, le righe colorate di Gestisci note hanno angoli più puliti e il programma di installazione ha un nuovo pannello di benvenuto.",
        "細部の改善：スクロールが続く端で設定ページがフェードし、ノート管理の色付きの行は角がきれいになり、インストーラーには新しいウェルカムパネルが付きました。",
        "细节更精致：设置页在可继续滚动的边缘会渐隐，笔记管理器中带颜色的行边角更干净，安装程序也有了新的欢迎面板。");
    public static string WhatsNew400Backup => T(
        "Back up all your notes to one file and restore it from Settings > About. The daily copy Aldune already makes can be restored from there too.",
        "Haz una copia de todas tus notas en un solo archivo y restáurala desde Ajustes > Acerca de. La copia diaria que Aldune ya hace también se puede restaurar desde ahí.",
        "Sichere alle Notizen in einer Datei und stelle sie unter Einstellungen > Info wieder her. Auch die tägliche Kopie, die Aldune schon anlegt, lässt sich dort wiederherstellen.",
        "Sauvegardez toutes vos notes dans un seul fichier et restaurez-le depuis Réglages > À propos. La copie quotidienne que fait déjà Aldune peut aussi y être restaurée.",
        "Faça um backup de todas as suas notas em um único arquivo e restaure-o em Configurações > Sobre. A cópia diária que o Aldune já faz também pode ser restaurada ali.",
        "Salva tutte le tue note in un unico file e ripristinale da Impostazioni > Informazioni. Anche la copia giornaliera che Aldune già crea si può ripristinare da lì.",
        "すべてのノートを1つのファイルにバックアップし、設定 > バージョン情報から復元できます。Aldune がすでに作成している毎日のコピーも、そこから復元できます。",
        "可将所有笔记备份到一个文件，并在“设置 > 关于”中还原。Aldune 已有的每日副本也可以从那里还原。");
    public static string WhatsNew400Import => T(
        "Bring in your notes from Sticky Notes, Google Keep, Evernote or text files: Manage notes > Import.",
        "Trae tus notas de Sticky Notes, Google Keep, Evernote o de archivos de texto: Gestionar notas > Importar.",
        "Hole deine Notizen aus Sticky Notes, Google Keep, Evernote oder Textdateien: Notizen verwalten > Importieren.",
        "Importez vos notes depuis Sticky Notes, Google Keep, Evernote ou des fichiers texte : Gérer les notes > Importer.",
        "Traga suas notas do Sticky Notes, Google Keep, Evernote ou de arquivos de texto: Gerenciar notas > Importar.",
        "Porta le tue note da Sticky Notes, Google Keep, Evernote o da file di testo: Gestisci note > Importa.",
        "付箋、Google Keep、Evernote、テキストファイルからノートを取り込めます：ノート管理 > インポート。",
        "可从 Sticky Notes、Google Keep、Evernote 或文本文件导入笔记：笔记管理器 > 导入。");
    public static string WhatsNew400Sync => T(
        "The first sync of a big library is much faster, and Settings > Sync has a button to copy a report of the last attempts to share when something fails.",
        "La primera sincronización de una biblioteca grande es mucho más rápida, y Ajustes > Sincronización tiene un botón para copiar un informe de los últimos intentos y compartirlo cuando algo falle.",
        "Die erste Synchronisierung einer großen Bibliothek ist deutlich schneller, und unter Einstellungen > Synchronisierung kopiert eine Schaltfläche einen Bericht der letzten Versuche, den du bei Problemen weitergeben kannst.",
        "La première synchronisation d'une grande bibliothèque est bien plus rapide, et Réglages > Synchronisation a un bouton pour copier un rapport des dernières tentatives à partager en cas de problème.",
        "A primeira sincronização de uma biblioteca grande está muito mais rápida, e Configurações > Sincronização tem um botão para copiar um relatório das últimas tentativas e compartilhar quando algo falhar.",
        "La prima sincronizzazione di una grande libreria è molto più veloce, e in Impostazioni > Sincronizzazione c'è un pulsante per copiare un resoconto degli ultimi tentativi da condividere quando qualcosa non va.",
        "大量のノートの初回同期がかなり速くなり、設定 > 同期 には、問題が起きたときに共有できる直近の試行のレポートをコピーするボタンがあります。",
        "大型笔记库的首次同步快了很多，“设置 > 同步”中新增按钮，可复制最近几次尝试的报告，出问题时用来分享。");
    public static string WhatsNew400Look => T(
        "Settings > Appearance shows each look as a small preview, and Manage notes has calmer rows and the keys P and T (pin, tags).",
        "Ajustes > Apariencia muestra cada aspecto con una vista previa pequeña, y Gestionar notas tiene filas más tranquilas y las teclas P y T (fijar, etiquetas).",
        "Einstellungen > Darstellung zeigt jedes Aussehen als kleine Vorschau, und die Notizenverwaltung hat ruhigere Zeilen und die Tasten P und T (anheften, Tags).",
        "Réglages > Apparence montre chaque style en petit aperçu, et Gérer les notes a des lignes plus calmes et les touches P et T (épingler, tags).",
        "Configurações > Aparência mostra cada visual em uma pequena prévia, e Gerenciar notas tem linhas mais calmas e as teclas P e T (fixar, tags).",
        "Impostazioni > Aspetto mostra ogni aspetto con una piccola anteprima, e Gestisci note ha righe più sobrie e i tasti P e T (fissa, tag).",
        "設定 > 外観 では各テーマが小さなプレビューで表示され、ノート管理は行が落ち着いた見た目になり、P と T のキー（固定、タグ）が使えます。",
        "“设置 > 外观”以小预览显示每种外观；笔记管理器的行更柔和，并支持 P 和 T 键（置顶、标签）。");
    public static string WhatsNew376Corners => T(
        "«Dock corners» now looks right with every dock design and every look: Soft and Round no longer distort the button bar or draw square frames around rounded pieces.",
        "«Esquinas del dock» se ve bien con todos los diseños y aspectos: «Suaves» y «Redondas» ya no deforman la barra de botones ni dejan marcos cuadrados sobre piezas redondeadas.",
        "„Dock-Ecken“ sieht jetzt mit jedem Dock-Design und jedem Aussehen richtig aus: „Weich“ und „Rund“ verzerren die Tastenleiste nicht mehr und zeichnen keine eckigen Rahmen um runde Teile.",
        "« Coins du dock » s'affiche bien avec tous les designs et tous les aspects : « Doux » et « Arrondis » ne déforment plus la barre de boutons et ne laissent plus de cadres carrés autour des pièces arrondies.",
        "«Cantos do dock» agora fica bem com todos os designs e visuais: «Suaves» e «Arredondados» não deformam mais a barra de botões nem deixam molduras quadradas em peças arredondadas.",
        "«Angoli del dock» ora si vede bene con tutti i design e gli aspetti: «Morbidi» e «Arrotondati» non deformano più la barra dei pulsanti e non lasciano cornici quadrate attorno ai pezzi arrotondati.",
        "「ドックの角」が、すべてのドックのデザインと外観で正しく表示されます。「やわらかく」と「丸く」でボタンバーがゆがんだり、丸い部品に四角い枠が付いたりしなくなりました。",
        "“停靠栏圆角”现在适用于所有停靠栏样式和外观：“柔和”和“圆润”不再使按钮栏变形，也不会在圆角部件上出现方形边框。");
    public static string WhatsNew376Settings => T(
        "Settings > Dock and screens shows each dock design as a small picture and is easier to follow. What changes how notes look is now together in Appearance.",
        "Ajustes > Dock y pantallas muestra cada diseño del dock con una miniatura y está mejor ordenado. Lo que cambia cómo se ven las notas está ahora junto en Aspecto.",
        "Einstellungen > Dock und Bildschirme zeigt jedes Dock-Design als kleines Bild und ist übersichtlicher. Was das Aussehen der Notizen ändert, steht jetzt gemeinsam unter Aussehen.",
        "Réglages > Dock et écrans montre chaque design du dock en miniature et est mieux organisé. Ce qui change l'aspect des notes est maintenant réuni dans Apparence.",
        "Configurações > Dock e telas mostra cada design do dock em miniatura e está mais bem organizado. O que muda a aparência das notas agora fica junto em Aparência.",
        "Impostazioni > Dock e schermi mostra ogni design del dock in miniatura ed è più ordinata. Ciò che cambia l'aspetto delle note ora è riunito in Aspetto.",
        "設定 > ドックと画面 で、ドックの各デザインが小さな画像で表示され、項目も整理されました。ノートの見た目を変える設定は「外観」にまとまりました。",
        "“设置 > 程序坞和屏幕”现在以缩略图显示每种停靠栏样式，排列也更清晰。改变笔记外观的选项现已集中到“外观”。");
    public static string WhatsNew377Use => T(
        "Easier to use: the calendar is readable in dark looks, a note's ⋯ menu fits on screen, dropping a tab far from the dock cancels the move, and a folded dock shows how many more notes there are.",
        "Más cómodo: el calendario se lee en los aspectos oscuros, el menú ⋯ de una nota cabe en pantalla, soltar una pestaña lejos del dock cancela el cambio y el dock plegado dice cuántas notas más hay.",
        "Bequemer: Der Kalender ist in dunklen Designs lesbar, das ⋯-Menü einer Notiz passt auf den Bildschirm, ein weit vom Dock abgelegter Tab bricht das Verschieben ab, und das eingeklappte Dock zeigt, wie viele Notizen noch folgen.",
        "Plus simple : le calendrier est lisible avec les aspects sombres, le menu ⋯ d’une note tient à l’écran, lâcher un onglet loin du dock annule le déplacement et le dock replié indique combien de notes restent.",
        "Mais prático: o calendário é legível nos visuais escuros, o menu ⋯ de uma nota cabe na tela, soltar uma aba longe do dock cancela a mudança e o dock recolhido mostra quantas notas há além.",
        "Più comodo: il calendario si legge negli aspetti scuri, il menu ⋯ di una nota sta nello schermo, rilasciare una scheda lontano dal dock annulla lo spostamento e il dock chiuso indica quante altre note ci sono.",
        "使いやすくなりました：暗い外観でもカレンダーが読め、ノートの ⋯ メニューが画面に収まり、タブをドックから離れた場所で離すと移動が取り消され、たたんだドックには残りのノート数が表示されます。",
        "更好用：深色外观下日历清晰可读，便笺的 ⋯ 菜单能完整显示，把标签拖到远离停靠栏处松开即取消移动，收起的停靠栏会显示还有多少便笺。");
    public static string WhatsNew377Text => T(
        "Writing and reading: «- » turns into «→ » when you press Enter, long notes open at the top, previews no longer show Markdown marks, and text files saved in the old Windows encoding can be imported.",
        "Escribir y leer: «- » pasa a «→ » al pulsar Intro, las notas largas se abren por el principio, las vistas previas ya no enseñan marcas de Markdown y se pueden importar textos guardados en la codificación antigua de Windows.",
        "Schreiben und Lesen: Aus „- “ wird beim Drücken der Eingabetaste „→ “, lange Notizen öffnen sich am Anfang, Vorschauen zeigen keine Markdown-Zeichen mehr, und Textdateien in der alten Windows-Kodierung lassen sich importieren.",
        "Écrire et lire : « - » devient « → » avec Entrée, les notes longues s’ouvrent au début, les aperçus n’affichent plus les marques Markdown et les textes enregistrés dans l’ancien encodage Windows peuvent être importés.",
        "Escrever e ler: «- » vira «→ » ao pressionar Enter, notas longas abrem no início, as prévias não mostram mais marcas de Markdown e textos salvos na codificação antiga do Windows podem ser importados.",
        "Scrivere e leggere: «- » diventa «→ » premendo Invio, le note lunghe si aprono dall’inizio, le anteprime non mostrano più i segni Markdown e si possono importare testi salvati nella vecchia codifica di Windows.",
        "書く・読む：Enter を押すと「- 」が「→ 」になり、長いノートは先頭から開き、プレビューに Markdown の記号が出なくなり、Windows の古い文字コードで保存したテキストもインポートできます。",
        "书写与阅读：按回车时“- ”变为“→ ”，长便笺从开头打开，预览不再显示 Markdown 标记，旧版 Windows 编码保存的文本文件也能导入。");
    public static string WhatsNew377Settings => T(
        "Settings: text size and corners come first, sync only shows the fields of the method you picked, shortcuts use your language's key names, and search results are named after their option.",
        "Ajustes: el tamaño del texto y las esquinas van primero, la sincronización solo enseña los campos del método elegido, los atajos usan los nombres de teclas de tu idioma y los resultados del buscador llevan el nombre de su opción.",
        "Einstellungen: Textgröße und Ecken stehen oben, die Synchronisierung zeigt nur die Felder der gewählten Methode, Tastenkürzel nutzen die Tastennamen deiner Sprache, und Suchergebnisse heißen wie ihre Option.",
        "Réglages : la taille du texte et les coins viennent en premier, la synchronisation n’affiche que les champs de la méthode choisie, les raccourcis utilisent les noms de touches de votre langue et les résultats de recherche portent le nom de leur option.",
        "Configurações: o tamanho do texto e os cantos vêm primeiro, a sincronização mostra só os campos do método escolhido, os atalhos usam os nomes de teclas do seu idioma e os resultados da busca levam o nome da opção.",
        "Impostazioni: dimensione del testo e angoli vengono per primi, la sincronizzazione mostra solo i campi del metodo scelto, le scorciatoie usano i nomi dei tasti della tua lingua e i risultati della ricerca portano il nome dell’opzione.",
        "設定：文字サイズと角の形が先頭になり、同期は選んだ方式の項目だけを表示し、ショートカットは各言語のキー名で示され、検索結果は項目名で表示されます。",
        "设置：文字大小和圆角排在最前，同步只显示所选方式的字段，快捷键使用你所用语言的按键名称，搜索结果以选项名称显示。");
    public static string WhatsNew400DockDesigns => T(
        "Settings > Dock > Dock design has more shapes to choose from: besides Classic, smaller and rounder tabs, a color rail, chips, bookmarks, a handle with the count, a card grid, masonry and index tabs. On the top and bottom edges, the newest ones become a row of pills.",
        "Ajustes > Dock > Diseño del dock ofrece más formas entre las que elegir: además del clásico, pestañas más pequeñas o más redondas, un carril de color, fichas, marcadores, un asa con contador, una rejilla de tarjetas, un mosaico y pestañas de índice. Arriba y abajo, las más nuevas pasan a ser una fila de píldoras.",
        "Einstellungen > Dock > Dock-Design bietet mehr Formen zur Auswahl: neben Klassisch kleinere und rundere Tabs, eine Farbleiste, Chips, Lesezeichen, einen Griff mit Zähler, ein Kartenraster, ein Mosaik und Registerreiter. Oben und unten werden die neuesten zu einer Reihe von Pillen.",
        "Réglages > Dock > Design du dock propose plus de formes au choix : en plus du classique, des onglets plus petits ou plus ronds, un rail de couleur, des pastilles, des marque-pages, une poignée avec compteur, une grille de cartes, une mosaïque et des onglets d'index. En haut et en bas, les plus récents deviennent une rangée de pastilles.",
        "Configurações > Dock > Design do dock oferece mais formatos para escolher: além do clássico, abas menores ou mais redondas, um trilho de cor, fichas, marcadores, uma alça com contador, uma grade de cartões, um mosaico e abas de índice. Em cima e embaixo, os mais novos viram uma fileira de pílulas.",
        "Impostazioni > Dock > Design del dock offre più forme tra cui scegliere: oltre al classico, schede più piccole o più tonde, un binario di colore, gettoni, segnalibri, una maniglia con contatore, una griglia di schede, un mosaico e linguette di rubrica. In alto e in basso, le più nuove diventano una fila di pillole.",
        "設定 > ドック > ドックのデザイン で選べる形が増えました。クラシックに加えて、小さめや丸いタブ、カラーレール、チップ、しおり、件数つきハンドル、カードグリッド、メーソンリー、インデックスタブがあります。上下の端では、新しいデザインは横一列の丸いタブになります。",
        "“设置 > 停靠栏 > 停靠栏样式”有更多形状可选：除经典外，还有更小或更圆的标签、色条、圆片、书签、带计数的把手、卡片网格、瀑布流和索引标签。在顶部和底部，较新的样式会变成一排胶囊标签。");
    public static string WhatsNew372Sync => T(
        "Shared notes synced through multiple profiles now show fewer false conflicts after consecutive edits on one device.",
        "Las notas compartidas que se sincronizan con varios perfiles muestran menos conflictos falsos tras varias ediciones seguidas en un mismo dispositivo.",
        "Bei geteilten Notizen, die über mehrere Profile synchronisiert werden, treten nach aufeinanderfolgenden Änderungen auf einem Gerät weniger Fehlalarme auf.",
        "Les notes partagées synchronisées via plusieurs profils affichent moins de faux conflits après plusieurs modifications sur un même appareil.",
        "Notas compartilhadas sincronizadas por vários perfis mostram menos conflitos falsos após edições seguidas no mesmo dispositivo.",
        "Le note condivise sincronizzate con più profili mostrano meno falsi conflitti dopo modifiche consecutive sullo stesso dispositivo.",
        "複数のプロファイルで同期する共有ノートを同じ端末で続けて編集したときに、誤って競合と判定されることが少なくなりました。",
        "通过多个配置文件同步共享笔记时，在同一设备上连续编辑后误报冲突的情况减少了。");
    public static string WhatsNew371Startup => T(
        "Start with Windows: the «Open Aldune at sign-in» option now respects the switch in Task Manager's Startup apps, so turning it off there really turns it off.",
        "Inicio con Windows: la opción «Abrir Aldune al iniciar sesión» ahora respeta el interruptor de Aplicaciones de inicio del Administrador de tareas; si lo desactivas allí, queda desactivada de verdad.",
        "Start mit Windows: Die Option „Aldune bei der Anmeldung öffnen“ beachtet jetzt den Schalter unter „Autostart-Apps“ im Task-Manager; wenn du ihn dort ausschaltest, ist sie wirklich aus.",
        "Démarrage avec Windows : l'option « Ouvrir Aldune à l'ouverture de session » respecte désormais l'interrupteur des applications de démarrage du Gestionnaire des tâches ; le désactiver là le désactive vraiment.",
        "Iniciar com o Windows: a opção «Abrir o Aldune ao entrar» agora respeita o interruptor dos Aplicativos de inicialização do Gerenciador de Tarefas; desativar lá desativa de verdade.",
        "Avvio con Windows: l'opzione «Apri Aldune all'accesso» ora rispetta l'interruttore delle app di avvio di Gestione attività; disattivarla lì la disattiva davvero.",
        "Windows 起動時：「サインイン時に Aldune を開く」が、タスクマネージャーのスタートアップ アプリのスイッチに従うようになりました。そこでオフにすれば、本当にオフになります。",
        "随 Windows 启动：“登录时打开 Aldune”现在会遵循任务管理器“启动应用”中的开关，在那里关闭就会真正关闭。");
    public static string WhatsNew400Undo => T(
        "Undo: after archiving a note or sending it to the trash, one click brings it back. A new note you leave empty is discarded on its own.",
        "Deshacer: tras archivar una nota o mandarla a la papelera, un clic la devuelve. Una nota nueva que dejas vacía se descarta sola.",
        "Rückgängig: Nach dem Archivieren oder Löschen einer Notiz bringt ein Klick sie zurück. Eine neue Notiz, die du leer lässt, wird von selbst verworfen.",
        "Annuler : après avoir archivé une note ou l'avoir mise à la corbeille, un clic la ramène. Une nouvelle note laissée vide est supprimée toute seule.",
        "Desfazer: depois de arquivar uma nota ou enviá-la para a lixeira, um clique a traz de volta. Uma nota nova deixada vazia é descartada sozinha.",
        "Annulla: dopo aver archiviato una nota o averla spostata nel cestino, un clic la riporta. Una nuova nota lasciata vuota viene scartata da sola.",
        "元に戻す：ノートをアーカイブしたりゴミ箱に移したりしても、ワンクリックで戻せます。空のまま閉じた新しいノートは自動的に破棄されます。",
        "撤销：归档笔记或移入回收站后，点一下即可恢复。留空的新笔记会自动丢弃。");
    public static string WhatsNew400Reminders => T(
        "Easier reminders: ready-made times (in 15 minutes, in an hour, tonight, tomorrow, this weekend) and quick hours, and times already past are refused.",
        "Recordatorios más fáciles: horas ya preparadas (en 15 minutos, en una hora, esta noche, mañana, este fin de semana) y horas rápidas; una hora ya pasada se rechaza.",
        "Einfachere Erinnerungen: vorbereitete Zeiten (in 15 Minuten, in einer Stunde, heute Abend, morgen, dieses Wochenende) und Schnellzeiten; vergangene Zeiten werden abgelehnt.",
        "Rappels plus simples : des heures toutes prêtes (dans 15 minutes, dans une heure, ce soir, demain, ce week-end) et des heures rapides ; une heure déjà passée est refusée.",
        "Lembretes mais fáceis: horários prontos (em 15 minutos, em uma hora, esta noite, amanhã, neste fim de semana) e horas rápidas; um horário já passado é recusado.",
        "Promemoria più semplici: orari già pronti (tra 15 minuti, tra un'ora, stasera, domani, questo fine settimana) e ore rapide; un orario già passato viene rifiutato.",
        "リマインダーが簡単に：あらかじめ用意された時刻（15分後、1時間後、今夜、明日、今週末）とクイック時刻。過ぎた時刻は受け付けません。",
        "提醒更简单：现成的时间（15 分钟后、1 小时后、今晚、明天、本周末）和快捷小时；已过去的时间不会被接受。");
    public static string WhatsNew400Groups => T(
        "Settings is organised into named groups, and Sync keeps its advanced actions (device code, share, QR, import) under «More».",
        "Ajustes se organiza en grupos con nombre, y Sincronización guarda sus acciones avanzadas (código del dispositivo, compartir, QR, importar) bajo «Más».",
        "Die Einstellungen sind in benannte Gruppen gegliedert, und die Synchronisierung hält ihre erweiterten Aktionen (Gerätecode, Teilen, QR, Import) unter «Mehr» bereit.",
        "Les réglages sont organisés en groupes nommés, et la synchronisation range ses actions avancées (code d'appareil, partage, QR, import) sous « Plus ».",
        "As Configurações estão organizadas em grupos com nome, e a Sincronização guarda suas ações avançadas (código do dispositivo, compartilhar, QR, importar) em «Mais».",
        "Le Impostazioni sono organizzate in gruppi con nome, e la Sincronizzazione tiene le azioni avanzate (codice del dispositivo, condivisione, QR, importazione) sotto «Altro».",
        "設定は名前付きのグループに整理され、同期の詳細操作（デバイスコード、共有、QR、インポート）は「その他」にまとめられました。",
        "设置按命名分组整理，同步的高级操作（设备代码、共享、二维码、导入）收在“更多”里。");
    public static string WhatsNew400QuickFind => T(
        "Quick find: switch on the shortcut in Settings (Ctrl+Alt+F) to search your notes from any program. Enter opens a note, Ctrl+Enter copies it, and screen readers announce the results.",
        "Búsqueda rápida: activa el atajo en Ajustes (Ctrl+Alt+F) para buscar tus notas desde cualquier programa. Intro abre una nota, Ctrl+Intro la copia y los lectores de pantalla anuncian los resultados.",
        "Schnellsuche: Aktiviere das Tastenkürzel in den Einstellungen (Strg+Alt+F), um deine Notizen aus jedem Programm zu durchsuchen. Enter öffnet eine Notiz, Strg+Enter kopiert sie, und Screenreader kündigen die Ergebnisse an.",
        "Recherche rapide : activez le raccourci dans Réglages (Ctrl+Alt+F) pour chercher vos notes depuis n'importe quel programme. Entrée ouvre une note, Ctrl+Entrée la copie, et les lecteurs d'écran annoncent les résultats.",
        "Busca rápida: ative o atalho em Configurações (Ctrl+Alt+F) para pesquisar suas notas de qualquer programa. Enter abre uma nota, Ctrl+Enter a copia e os leitores de tela anunciam os resultados.",
        "Ricerca rapida: attiva la scorciatoia in Impostazioni (Ctrl+Alt+F) per cercare le note da qualsiasi programma. Invio apre una nota, Ctrl+Invio la copia e gli screen reader annunciano i risultati.",
        "クイック検索: 設定でショートカット（Ctrl+Alt+F）を有効にすると、どのプログラムからでもノートを検索できます。Enter で開き、Ctrl+Enter でコピーでき、スクリーンリーダーが結果を読み上げます。",
        "快速查找：在设置中启用快捷键（Ctrl+Alt+F），即可在任何程序中搜索笔记。Enter 打开笔记，Ctrl+Enter 复制，屏幕阅读器会播报结果。");
    public static string WhatsNew400NoteFont => T(
        "Note font: choose System, Serif, Easy to read or Monospace, one of the fonts installed on your PC, or import a .ttf/.otf file (Settings > Notes). Only the note text changes, and the choice stays on this PC.",
        "Fuente de las notas: elige Sistema, Con serifa, Fácil de leer o Monoespaciada, una de las fuentes instaladas en tu PC, o importa un archivo .ttf/.otf (Ajustes > Notas). Solo cambia el texto de las notas y la elección se queda en este PC.",
        "Notizschrift: Wähle System, Serif, Leicht lesbar oder Monospace, eine auf dem PC installierte Schrift oder importiere eine .ttf/.otf-Datei (Einstellungen > Notizen). Nur der Text der Notizen ändert sich, und die Wahl bleibt auf diesem PC.",
        "Police des notes : choisissez Système, Avec empattement, Facile à lire ou Chasse fixe, une police installée sur votre PC, ou importez un fichier .ttf/.otf (Réglages > Notes). Seul le texte des notes change, et le choix reste sur ce PC.",
        "Fonte das notas: escolha Sistema, Com serifa, Fácil de ler ou Monoespaçada, uma fonte instalada no PC, ou importe um arquivo .ttf/.otf (Configurações > Notas). Só muda o texto das notas e a escolha fica neste PC.",
        "Carattere delle note: scegli Sistema, Con grazie, Facile da leggere o Spaziatura fissa, un carattere installato sul PC, oppure importa un file .ttf/.otf (Impostazioni > Note). Cambia solo il testo delle note e la scelta resta su questo PC.",
        "ノートのフォント:システム、セリフ体、読みやすい書体、等幅、PC にインストール済みのフォント、または .ttf/.otf ファイルの読み込みから選べます(設定 > ノート)。変わるのはノートの文字だけで、この設定はこの PC だけのものです。",
        "便笺字体:可选择系统、衬线体、易读字体、等宽字体,或本机已安装的字体,也可导入 .ttf/.otf 文件(设置 > 便笺)。只改变便笺文字,该设置仅保存在此电脑上。");
    public static string WhatsNew400Robust => T(
        "Sync is sturdier: one damaged, too large or unreadable note in the store no longer stops the other notes from syncing.",
        "La sincronización es más resistente: una nota dañada, demasiado grande o ilegible en el almacén ya no impide que se sincronicen las demás.",
        "Die Synchronisierung ist robuster: Eine beschädigte, zu große oder unlesbare Notiz im Speicher verhindert nicht mehr, dass die übrigen Notizen synchronisiert werden.",
        "La synchronisation est plus robuste : une note abîmée, trop grosse ou illisible dans le stockage n'empêche plus les autres notes de se synchroniser.",
        "A sincronização está mais resistente: uma nota danificada, grande demais ou ilegível no armazenamento não impede mais a sincronização das outras notas.",
        "La sincronizzazione è più robusta: una nota danneggiata, troppo grande o illeggibile nell'archivio non impedisce più la sincronizzazione delle altre.",
        "同期がより安定しました。保存先に破損した、大きすぎる、または読み取れないメモがあっても、ほかのメモの同期は止まりません。",
        "同步更稳定：存储中某条笔记损坏、过大或无法读取时，不再影响其他笔记的同步。");
    public static string WhatsNew400Merge => T(
        "Shared notes merge on their own: when two devices edit the same note (a family shopping list, for instance) on different lines, both changes are kept instead of raising a conflict.",
        "Las notas compartidas se fusionan solas: si dos dispositivos editan la misma nota (por ejemplo, la lista de la compra de la familia) en líneas distintas, se conservan los dos cambios en vez de crear un conflicto.",
        "Geteilte Notizen werden von selbst zusammengeführt: Bearbeiten zwei Geräte dieselbe Notiz (etwa die Einkaufsliste der Familie) in verschiedenen Zeilen, bleiben beide Änderungen erhalten, statt einen Konflikt zu erzeugen.",
        "Les notes partagées se fusionnent toutes seules : quand deux appareils modifient la même note (la liste de courses de la famille, par exemple) sur des lignes différentes, les deux changements sont conservés au lieu de créer un conflit.",
        "As notas compartilhadas se mesclam sozinhas: quando dois dispositivos editam a mesma nota (a lista de compras da família, por exemplo) em linhas diferentes, as duas alterações são mantidas em vez de gerar um conflito.",
        "Le note condivise si uniscono da sole: quando due dispositivi modificano la stessa nota (ad esempio la lista della spesa di famiglia) su righe diverse, entrambe le modifiche vengono mantenute invece di creare un conflitto.",
        "共有ノートが自動でマージされます。2台のデバイスが同じノート(たとえば家族の買い物リスト)の別の行を編集した場合、競合にならず両方の変更が残ります。",
        "共享笔记会自动合并：两台设备编辑同一条笔记（例如家人共用的购物清单）的不同行时，两处修改都会保留，而不会产生冲突。");
    public static string WhatsNew342Layout => T(
        "Notes: the \"Syncing\" label no longer covers the last line, the text now runs up to the scroll bar, and the grip that moves a task is centred on its checkbox.",
        "Notas: el aviso «Sincronizando» ya no tapa la última línea, el texto llega ahora hasta la barra de desplazamiento y el asa para mover una tarea queda centrada con su casilla.",
        "Notizen: Die Anzeige „Synchronisiere“ verdeckt die letzte Zeile nicht mehr, der Text reicht jetzt bis zur Bildlaufleiste, und der Griff zum Verschieben einer Aufgabe sitzt mittig an ihrem Kästchen.",
        "Notes : l'indication « Synchronisation » ne masque plus la dernière ligne, le texte va maintenant jusqu'à la barre de défilement et la poignée pour déplacer une tâche est centrée sur sa case.",
        "Notas: o aviso \"Sincronizando\" não cobre mais a última linha, o texto agora vai até a barra de rolagem e a alça para mover uma tarefa fica centralizada na caixa.",
        "Note: l'avviso \"Sincronizzazione\" non copre più l'ultima riga, il testo ora arriva fino alla barra di scorrimento e la maniglia per spostare un'attività è centrata sulla sua casella.",
        "ノート: 「同期中」の表示が最後の行に重ならなくなり、文字がスクロールバーの近くまで使われるようになり、タスクを移動するハンドルがチェックボックスの中央に揃いました。",
        "便笺：“正在同步”提示不再遮住最后一行，文字现在延伸到滚动条旁，移动任务的手柄也与复选框居中对齐。");
    public static string WhatsNew343Footer => T(
        "Notes: the \"Syncing\" label and the sync signal now sit clear of the text and of the scroll bar, and the dashed line under the title is centred, the restore icon is drawn crisp at every display scale, and the scroll bar in Sync conflicts no longer touches the cards.",
        "Notas: el aviso «Sincronizando» y la señal de sync quedan ahora separados del texto y de la barra de desplazamiento, y la línea discontinua bajo el título está centrada, el icono de restaurar se dibuja nítido a cualquier escala de pantalla y la barra de desplazamiento de Conflictos de sincronización ya no toca las tarjetas.",
        "Notizen: Die Anzeige „Synchronisiere“ und das Synchronisationssignal haben jetzt Abstand zu Text und Bildlaufleiste, und die gestrichelte Linie unter dem Titel ist zentriert, das Symbol „Wiederherstellen“ wird bei jeder Skalierung scharf gezeichnet, und die Bildlaufleiste unter „Synchronisationskonflikte“ berührt die Karten nicht mehr.",
        "Notes : l'indication « Synchronisation » et le signal de synchro sont maintenant à distance du texte et de la barre de défilement, et la ligne pointillée sous le titre est centrée, l'icône de restauration est nette à toutes les échelles d'affichage et la barre de défilement de « Conflits de synchronisation » ne touche plus les cartes.",
        "Notas: o aviso \"Sincronizando\" e o sinal de sincronização agora ficam afastados do texto e da barra de rolagem, e a linha tracejada sob o título está centralizada, o ícone de restaurar é desenhado com nitidez em qualquer escala de tela e a barra de rolagem de Conflitos de sincronização não encosta mais nos cartões.",
        "Note: l'avviso \"Sincronizzazione\" e il segnale di sincronizzazione ora sono distanziati dal testo e dalla barra di scorrimento, e la linea tratteggiata sotto il titolo è centrata, l'icona di ripristino è nitida a qualsiasi scala dello schermo e la barra di scorrimento di Conflitti di sincronizzazione non tocca più le schede.",
        "ノート: 「同期中」の表示と同期シグナルが、文字やスクロールバーから離れて表示されるようになり、タイトル下の破線も中央に揃い、元に戻すアイコンはどの表示倍率でも鮮明に描かれ、「同期の競合」のスクロールバーがカードに接しなくなりました。",
        "便笺：“正在同步”提示和同步信号现在与文字及滚动条保持距离，标题下方的虚线也已居中，还原图标在任何显示缩放下都清晰绘制，“同步冲突”窗口的滚动条也不再紧贴卡片。");
    public static string WhatsNew344Conflict => T(
        "Sync conflicts: a note with a saved conflict now says so itself (click the notice to review it), and the Settings search no longer offers notices that are hidden. Manage notes, Sync conflicts and Sync notes fade their edges while there is more to scroll.",
        "Conflictos de sincronización: una nota con un conflicto guardado lo dice ella misma (pulsa el aviso para revisarlo) y la búsqueda de Ajustes ya no ofrece avisos que están ocultos. Gestionar notas, Conflictos de sincronización y Notas a sincronizar difuminan sus bordes mientras hay más que desplazar.",
        "Synchronisierungskonflikte: Eine Notiz mit gespeichertem Konflikt meldet das jetzt selbst (Hinweis anklicken, um ihn zu prüfen), und die Suche in den Einstellungen bietet keine verborgenen Hinweise mehr an. „Notizen verwalten“, „Synchronisierungskonflikte“ und „Notizen zum Synchronisieren“ blenden ihre Ränder aus, solange es mehr zu scrollen gibt.",
        "Conflits de synchronisation : une note avec un conflit enregistré l'indique elle-même (cliquez sur l'avis pour le vérifier) et la recherche des Réglages ne propose plus d'avis masqués. Gérer les notes, Conflits de synchronisation et Notes à synchroniser estompent leurs bords tant qu'il reste du contenu à faire défiler.",
        "Conflitos de sincronização: uma nota com um conflito salvo avisa por si mesma (clique no aviso para revisar) e a busca das Configurações não oferece mais avisos ocultos. Gerenciar notas, Conflitos de sincronização e Notas para sincronizar esmaecem suas bordas enquanto há mais a rolar.",
        "Conflitti di sincronizzazione: una nota con un conflitto salvato lo segnala da sola (fai clic sull'avviso per rivederlo) e la ricerca nelle Impostazioni non propone più avvisi nascosti. Gestisci le note, Conflitti di sincronizzazione e Note da sincronizzare sfumano i bordi finché c'è altro da scorrere.",
        "同期の競合: 競合が保存されたノートは自分でそれを表示します(通知をクリックして確認)。設定の検索では、非表示の通知が候補に出なくなりました。「ノートを管理」「同期の競合」「同期するノート」は、まだスクロールできる間、端が薄くなります。",
        "同步冲突：存在已保存冲突的便笺会自行提示（点击提示即可查看）；设置搜索不再列出已隐藏的提示。“管理笔记”“同步冲突”和“要同步的笔记”在还可滚动时，边缘会渐隐。");
    public static string WhatsNew345Sync => T(
        "Sync: a note you keep open now picks up what your other devices wrote every minute, so two devices with the same note open no longer end up in conflict. Sync is also automatic by default.",
        "Sync: una nota que dejas abierta recoge ahora cada minuto lo que escribieron tus otros dispositivos, así que dos dispositivos con la misma nota abierta ya no acaban en conflicto. La sincronización también es automática por defecto.",
        "Sync: Eine geöffnete Notiz übernimmt jetzt jede Minute, was deine anderen Geräte geschrieben haben; zwei Geräte mit derselben offenen Notiz geraten so nicht mehr in Konflikt. Die Synchronisierung ist außerdem standardmäßig automatisch.",
        "Synchro : une note laissée ouverte récupère maintenant chaque minute ce que vos autres appareils ont écrit, donc deux appareils avec la même note ouverte ne se retrouvent plus en conflit. La synchronisation est aussi automatique par défaut.",
        "Sync: uma nota que você deixa aberta agora recebe a cada minuto o que seus outros dispositivos escreveram, então dois dispositivos com a mesma nota aberta não entram mais em conflito. A sincronização também é automática por padrão.",
        "Sync: una nota lasciata aperta ora riceve ogni minuto ciò che hanno scritto i tuoi altri dispositivi, così due dispositivi con la stessa nota aperta non finiscono più in conflitto. La sincronizzazione è anche automatica per impostazione predefinita.",
        "同期: 開いたままのノートは、他のデバイスが書いた内容を1分ごとに取り込むようになり、同じノートを2台で開いていても競合しにくくなりました。同期は初期設定で自動になりました。",
        "同步：保持打开的便笺现在每分钟会拉取其他设备写入的内容，因此两台设备同时打开同一便笺不再产生冲突。同步现在默认自动进行。");
    public static string WhatsNew345Look => T(
        "Look: a new Windows 98 dark with a deeper blue title bar, rounder corners in the rounded shape, and a spell check you can turn on in Settings > Notes (it only underlines; it never changes your text).",
        "Aspecto: un nuevo Windows 98 oscuro con la barra de título en un azul más profundo, esquinas más redondeadas en la forma redondeada, y un corrector ortográfico que puedes activar en Ajustes > Notas (solo subraya; nunca cambia tu texto).",
        "Aussehen: ein neues dunkles Windows 98 mit tieferblauer Titelleiste, rundere Ecken in der runden Form und eine Rechtschreibprüfung, die du unter Einstellungen > Notizen einschalten kannst (sie unterstreicht nur und ändert nie deinen Text).",
        "Apparence : un nouveau Windows 98 sombre avec une barre de titre d'un bleu plus profond, des angles plus arrondis dans la forme arrondie, et un correcteur orthographique à activer dans Réglages > Notes (il souligne seulement, il ne modifie jamais votre texte).",
        "Aparência: um novo Windows 98 escuro com a barra de título em um azul mais profundo, cantos mais arredondados na forma arredondada e um corretor ortográfico que você pode ativar em Configurações > Notas (ele só sublinha; nunca altera seu texto).",
        "Aspetto: un nuovo Windows 98 scuro con la barra del titolo di un blu più profondo, angoli più arrotondati nella forma arrotondata e un controllo ortografico attivabile in Impostazioni > Note (sottolinea soltanto, non cambia mai il testo).",
        "外観: タイトルバーがより深い青になった新しい Windows 98 ダーク、丸みのある形でさらに丸くなった角、設定 > ノートでオンにできるスペルチェック(下線を引くだけで、文字は一切変更しません)。",
        "外观：全新的 Windows 98 深色，标题栏蓝色更深；圆角形状的圆角更圆；还可在 设置 > 便笺 中开启拼写检查（只加下划线，绝不修改你的文字）。");
    public static string WhatsNew345Windows => T(
        "Windows: the minimize and maximize buttons of a note show only while the pointer is over the title strip, an open note's tab no longer flashes in the dock after a sync, the dock's views button fades in and out instead of popping, and closing Settings also closes Manage notes when Settings was opened from there.",
        "Ventanas: los botones de minimizar y maximizar de una nota solo se ven con el puntero sobre la franja del título, la pestaña de una nota abierta ya no parpadea en el dock tras una sync, el botón de vistas del dock aparece y desaparece con un desvanecido en vez de saltar, y cerrar Ajustes cierra también Gestionar notas cuando Ajustes se abrió desde allí.",
        "Fenster: Die Schaltflächen Minimieren und Maximieren einer Notiz erscheinen nur, solange der Zeiger über der Titelleiste ist, der Tab einer geöffneten Notiz blitzt nach einer Synchronisierung nicht mehr im Dock auf, die Ansichten-Schaltfläche des Docks blendet ein und aus statt zu springen, und das Schließen der Einstellungen schließt auch „Notizen verwalten“, wenn die Einstellungen von dort geöffnet wurden.",
        "Fenêtres : les boutons réduire et agrandir d'une note n'apparaissent que lorsque le pointeur est sur la bande du titre, l'onglet d'une note ouverte ne clignote plus dans le dock après une synchro, le bouton des vues du dock apparaît et disparaît en fondu au lieu de surgir, et fermer les Réglages ferme aussi Gérer les notes lorsque les Réglages ont été ouverts depuis là.",
        "Janelas: os botões de minimizar e maximizar de uma nota só aparecem com o ponteiro sobre a faixa do título, a aba de uma nota aberta não pisca mais no dock após uma sincronização, o botão de vistas do dock aparece e some com um esmaecimento em vez de saltar, e fechar as Configurações também fecha Gerenciar notas quando as Configurações foram abertas de lá.",
        "Finestre: i pulsanti di riduzione e ingrandimento di una nota compaiono solo con il puntatore sulla barra del titolo, la scheda di una nota aperta non lampeggia più nel dock dopo una sincronizzazione, il pulsante delle viste del dock appare e scompare con una dissolvenza invece di comparire di colpo, e chiudere le Impostazioni chiude anche Gestisci note quando le Impostazioni sono state aperte da lì.",
        "ウィンドウ: ノートの最小化・最大化ボタンは、ポインターがタイトル部分にあるときだけ表示されます。同期後にドックで開いているノートのタブが一瞬見えることがなくなり、ドックのビューボタンは突然現れる代わりにフェードで表示/非表示になり、ノートの管理から開いた設定を閉じると、ノートの管理も閉じます。",
        "窗口：便笺的最小化和最大化按钮只在指针位于标题栏上时显示；同步后已打开便笺的标签不再在停靠栏中闪现；停靠栏的视图按钮以淡入淡出显示而不是突然出现；从“管理便笺”打开设置后，关闭设置也会关闭“管理便笺”。");
    public static string WhatsNew350Dock => T(
        "Dock: Settings > Dock and screens has two new options: Dock animations (Normal, Calm, Quick or Off) and Dock corners (like the rest of the look, square, soft or round).",
        "Dock: Ajustes > Dock y pantallas tiene dos opciones nuevas: Animaciones del dock (Normal, Calmada, Rápida o Desactivada) y Esquinas del dock (como el resto del aspecto, cuadradas, suaves o redondas).",
        "Dock: Unter Einstellungen > Dock und Bildschirme gibt es zwei neue Optionen: Dock-Animationen (Normal, Ruhig, Schnell oder Aus) und Dock-Ecken (wie das übrige Aussehen, eckig, weich oder rund).",
        "Dock : Réglages > Dock et écrans propose deux nouvelles options : Animations du dock (Normales, Calmes, Rapides ou Désactivées) et Angles du dock (comme le reste de l'apparence, carrés, doux ou ronds).",
        "Dock: Configurações > Dock e telas tem duas novas opções: Animações do dock (Normal, Calma, Rápida ou Desativada) e Cantos do dock (como o resto da aparência, quadrados, suaves ou redondos).",
        "Dock: Impostazioni > Dock e schermi ha due nuove opzioni: Animazioni del dock (Normali, Calme, Rapide o Disattivate) e Angoli del dock (come il resto dell'aspetto, squadrati, morbidi o arrotondati).",
        "ドック: 設定 > ドックと画面に新しい項目が2つ加わりました。ドックのアニメーション(標準、ゆったり、速い、オフ)と、ドックの角(外観に合わせる、四角、やわらか、丸)です。",
        "停靠栏：设置 > 停靠栏与屏幕新增两个选项：停靠栏动画（正常、舒缓、快速或关闭）和停靠栏圆角（随整体外观、方形、柔和或圆形）。");
    public static string WhatsNew350Fixes => T(
        "Fixes: the dock's mouse wheel no longer races through the views with a trackpad, a note keeps its size and place after a monitor is turned off and on, and the monitor check is more robust.",
        "Arreglos: la rueda del dock ya no recorre las vistas a toda velocidad con un trackpad, una nota conserva su tamaño y su sitio tras apagar y encender un monitor, y la detección de monitores es más robusta.",
        "Korrekturen: Das Mausrad des Docks rast mit einem Trackpad nicht mehr durch die Ansichten, eine Notiz behält Größe und Platz, wenn ein Monitor aus- und wieder eingeschaltet wird, und die Monitorerkennung ist robuster.",
        "Corrections : la molette du dock ne fait plus défiler les vues à toute vitesse avec un trackpad, une note garde sa taille et sa place après l'extinction et le rallumage d'un écran, et la détection des écrans est plus robuste.",
        "Correções: a roda do dock não percorre mais as vistas em alta velocidade com um trackpad, uma nota mantém seu tamanho e seu lugar depois que um monitor é desligado e ligado, e a detecção de monitores ficou mais robusta.",
        "Correzioni: la rotellina del dock non scorre più le viste a tutta velocità con un trackpad, una nota mantiene dimensione e posizione dopo lo spegnimento e l'accensione di un monitor, e il rilevamento dei monitor è più robusto.",
        "修正: トラックパッドでドックのホイール操作がビューを一気に飛ばさなくなり、モニターをオフ/オンしてもノートのサイズと位置が保たれ、モニターの検出がより堅牢になりました。",
        "修复：使用触控板时，停靠栏滚轮不再一下划过多个视图；关闭再开启显示器后，便笺会保持原有大小和位置；显示器检测也更加稳健。");
    public static string WhatsNew361History => T(
        "Protected notes now keep a version history, encrypted with their password, and the history window is laid out correctly.",
        "Las notas protegidas ya guardan un historial de versiones, cifrado con su contraseña, y la ventana del historial se ve bien.",
        "Geschützte Notizen führen jetzt einen mit ihrem Passwort verschlüsselten Versionsverlauf, und das Verlaufsfenster ist korrekt aufgebaut.",
        "Les notes protégées conservent maintenant un historique de versions chiffré avec leur mot de passe, et la fenêtre de l’historique s’affiche correctement.",
        "As notas protegidas agora guardam um histórico de versões, cifrado com a senha, e a janela do histórico é exibida corretamente.",
        "Le note protette ora conservano una cronologia delle versioni, cifrata con la loro password, e la finestra della cronologia è disposta correttamente.",
        "保護されたノートにも、パスワードで暗号化されたバージョン履歴が残るようになり、履歴ウィンドウの表示も修正されました。",
        "受保护的便笺现在会保留用其密码加密的版本历史，历史窗口的布局也已修复。");
    public static string WhatsNew361Live => T(
        "Settings and the conflicts window update live when a sync ends or a conflict is dismissed, and the Manage notes tabs no longer change size.",
        "Ajustes y la ventana de conflictos se actualizan en vivo al terminar una sincronización o descartar un conflicto, y las pestañas de Gestionar notas ya no cambian de tamaño.",
        "Einstellungen und das Konfliktfenster aktualisieren sich live, wenn eine Synchronisierung endet oder ein Konflikt verworfen wird, und die Reiter von „Notizen verwalten“ ändern ihre Größe nicht mehr.",
        "Les réglages et la fenêtre des conflits se mettent à jour en direct à la fin d’une synchronisation ou quand un conflit est écarté, et les onglets de « Gérer les notes » ne changent plus de taille.",
        "As configurações e a janela de conflitos são atualizadas ao vivo quando uma sincronização termina ou um conflito é descartado, e as abas de Gerenciar notas não mudam mais de tamanho.",
        "Le impostazioni e la finestra dei conflitti si aggiornano in tempo reale quando finisce una sincronizzazione o si scarta un conflitto, e le schede di Gestisci note non cambiano più dimensione.",
        "同期が終わったときや競合を破棄したときに、設定画面と競合ウィンドウがその場で更新され、「ノートの管理」のタブのサイズも変わらなくなりました。",
        "同步结束或放弃冲突时，设置和冲突窗口会即时更新；“管理便笺”的标签页也不再改变大小。");
    public static string WhatsNew362Align => T(
        "In Manage notes, the last tag of each row now lines up with the date above it.",
        "En Gestionar notas, la última etiqueta de cada fila queda ahora alineada con la fecha de encima.",
        "In „Notizen verwalten“ schließt das letzte Schlagwort jeder Zeile jetzt bündig mit dem Datum darüber ab.",
        "Dans « Gérer les notes », la dernière étiquette de chaque ligne s’aligne désormais avec la date au-dessus.",
        "Em Gerenciar notas, a última etiqueta de cada linha agora fica alinhada com a data acima.",
        "In Gestisci note, l’ultima etichetta di ogni riga ora è allineata con la data sopra.",
        "「ノートの管理」で、各行の最後のタグが上の日付と右端でそろうようになりました。",
        "在“管理便笺”中，每行的最后一个标签现在与上方日期右对齐。");
    public static string WhatsNew363Views => T(
        "Manage notes and the dock now stay on the same view: opening the window no longer switches the dock to Active, and coming back to Active from Archived or Trash returns to the view you use in the dock (Active or All).",
        "Gestionar notas y el dock se mantienen en la misma vista: abrir la ventana ya no cambia el dock a Activas, y al volver a Activas desde Archivadas o Papelera se regresa a la vista que usas en el dock (Activas o Todas).",
        "„Notizen verwalten“ und das Dock bleiben jetzt in derselben Ansicht: Das Öffnen des Fensters schaltet das Dock nicht mehr auf Aktiv, und die Rückkehr zu Aktiv aus Archiv oder Papierkorb führt zu der Ansicht, die du im Dock nutzt (Aktiv oder Alle).",
        "« Gérer les notes » et le dock restent maintenant sur la même vue : ouvrir la fenêtre ne bascule plus le dock sur Actives, et revenir à Actives depuis Archivées ou la Corbeille ramène à la vue que vous utilisez dans le dock (Actives ou Toutes).",
        "Gerenciar notas e o dock agora ficam na mesma vista: abrir a janela não muda mais o dock para Ativas, e voltar a Ativas a partir de Arquivadas ou Lixeira retorna à vista que você usa no dock (Ativas ou Todas).",
        "« Gestisci note » e il dock restano ora sulla stessa vista: aprire la finestra non porta più il dock su Attive, e tornare ad Attive da Archiviate o Cestino riporta alla vista che usi nel dock (Attive o Tutte).",
        "「ノートの管理」とドックが同じビューを保つようになりました。ウィンドウを開いてもドックが「アクティブ」に切り替わらず、アーカイブやゴミ箱から「アクティブ」に戻ると、ドックで使っているビュー（アクティブまたはすべて）に戻ります。",
        "“管理便笺”与停靠栏现在保持同一视图：打开窗口不再把停靠栏切换到“活动”，从“已归档”或“回收站”回到“活动”时会回到你在停靠栏中使用的视图（活动或全部）。");
    public static string WhatsNew363Restart => T(
        "Updating shows a notice that Aldune is restarting, and confirms the new version when it is back.",
        "Al actualizar se avisa de que Aldune se reinicia y, al volver, se confirma la nueva versión.",
        "Beim Aktualisieren erscheint ein Hinweis, dass Aldune neu startet, und nach dem Neustart wird die neue Version bestätigt.",
        "Pendant la mise à jour, un message indique qu’Aldune redémarre, puis confirme la nouvelle version au retour.",
        "Ao atualizar, aparece um aviso de que o Aldune está reiniciando e, na volta, a nova versão é confirmada.",
        "Durante l’aggiornamento compare un avviso che Aldune si sta riavviando e, al ritorno, viene confermata la nuova versione.",
        "更新時に Aldune が再起動することを知らせ、戻ったら新しいバージョンを確認します。",
        "更新时会提示 Aldune 正在重新启动，重启后确认新版本。");
    public static string WhatsNew360Spaces => T(
        "Shared spaces: invite people with a link or QR code.",
        "Espacios compartidos: invita a otras personas con un enlace o un QR.",
        "Gemeinsame Bereiche: Lade andere per Link oder QR-Code ein.",
        "Espaces partagés : invitez d’autres personnes par lien ou code QR.",
        "Espaços compartilhados: convide pessoas por link ou código QR.",
        "Spazi condivisi: invita altre persone tramite link o codice QR.",
        "共有スペース：リンクやQRコードでほかの人を招待できます。",
        "共享空间：通过链接或二维码邀请他人。");

    public static string WhatsNew360Tasks => T(
        "See which device settings a note uses for done tasks.",
        "Consulta qué ajustes aplica el dispositivo a las tareas hechas de cada nota.",
        "Sieh nach, welche Geräteeinstellungen eine Notiz für erledigte Aufgaben verwendet.",
        "Voyez les réglages de l’appareil qui s’appliquent aux tâches terminées d’une note.",
        "Veja quais configurações do dispositivo se aplicam às tarefas concluídas de cada nota.",
        "Vedi quali impostazioni del dispositivo si applicano alle attività completate di ogni nota.",
        "ノートの完了済みタスクに適用される端末設定を確認できます。",
        "查看便笺的已完成任务所用的设备设置。");

    public static string WhatsNew360Links => T(
        "Web links in a note open with a button that names the site (Ctrl+click still works), and a long web address in a task now wraps instead of jumping to the next line.",
        "Los enlaces web de una nota se abren con un botón que nombra el sitio (Ctrl+clic sigue funcionando), y una dirección web larga en una tarea ya se parte en vez de saltar a la línea siguiente.",
        "Weblinks in einer Notiz öffnen sich mit einer Schaltfläche, die die Seite nennt (Strg+Klick funktioniert weiter), und eine lange Webadresse in einer Aufgabe wird jetzt umgebrochen, statt in die nächste Zeile zu springen.",
        "Les liens web d’une note s’ouvrent avec un bouton qui nomme le site (Ctrl+clic fonctionne toujours), et une longue adresse web dans une tâche passe maintenant à la ligne au lieu de sauter à la suivante.",
        "Os links da web numa nota abrem com um botão que indica o site (Ctrl+clique continua a funcionar), e um endereço web longo numa tarefa agora quebra em vez de saltar para a linha seguinte.",
        "I link web in una nota si aprono con un pulsante che indica il sito (Ctrl+clic continua a funzionare), e un indirizzo web lungo in un’attività ora va a capo invece di saltare alla riga successiva.",
        "メモ内のWebリンクは、サイト名が表示されるボタンで開けるようになりました（Ctrl+クリックも引き続き使えます）。タスク内の長いWebアドレスは、次の行に飛ばずに折り返されます。",
        "便笺中的网页链接现在可以用显示站点名称的按钮打开（仍可使用 Ctrl+单击），任务中的长网址也会自动换行，而不是整体跳到下一行。");
    public static string WhatsNew360Update => T(
        "Update Aldune from the notice itself: one button downloads, checks and installs the new version.",
        "Actualiza Aldune desde el propio aviso: un botón descarga, comprueba e instala la versión nueva.",
        "Aktualisiere Aldune direkt im Hinweis: Eine Schaltfläche lädt die neue Version herunter, prüft und installiert sie.",
        "Mettez Aldune à jour depuis l’avis lui-même : un bouton télécharge, vérifie et installe la nouvelle version.",
        "Atualize o Aldune pelo próprio aviso: um botão baixa, verifica e instala a nova versão.",
        "Aggiorna Aldune dall’avviso stesso: un pulsante scarica, verifica e installa la nuova versione.",
        "通知から直接 Aldune を更新できます。ボタン 1 つで新しいバージョンをダウンロード、検証、インストールします。",
        "直接在提示中更新 Aldune：一个按钮即可下载、校验并安装新版本。");

    public static string WhatsNew351Fix => T(
        "Fix: Aldune no longer closes by itself now and then, most often after a monitor change or a remote session.",
        "Arreglo: Aldune ya no se cierra solo de vez en cuando, sobre todo tras un cambio de monitores o una sesión remota.",
        "Korrektur: Aldune beendet sich nicht mehr gelegentlich von selbst, meist nach einem Monitorwechsel oder einer Remote-Sitzung.",
        "Correction : Aldune ne se ferme plus tout seul de temps en temps, le plus souvent après un changement d'écran ou une session à distance.",
        "Correção: o Aldune não se fecha mais sozinho de vez em quando, na maioria das vezes depois de uma troca de monitor ou de uma sessão remota.",
        "Correzione: Aldune non si chiude più da solo di tanto in tanto, soprattutto dopo un cambio di monitor o una sessione remota.",
        "修正: Aldune がときどき勝手に終了することがなくなりました(特にモニターの切り替えやリモート接続のあと)。",
        "修复：Aldune 不再偶尔自行关闭（多发生在更换显示器或远程会话之后）。");
    public static string WhatsNew351Rule => T(
        "Done tasks: a note can now delete its own done tasks after a delay of its own (1 hour to 1 year), on every device that has it: ideal for a shared list. Choose it in the note's menu, under «Done tasks». Everyone who shares the note has to update.",
        "Tareas hechas: una nota puede borrar ahora sus propias tareas hechas pasado un plazo suyo (de 1 hora a 1 año), en todos los dispositivos que la tengan: ideal para una lista compartida. Se elige en el menú de la nota, en «Tareas hechas». Quien comparta la nota tiene que actualizar.",
        "Erledigte Aufgaben: Eine Notiz kann ihre erledigten Aufgaben jetzt nach einer eigenen Frist (1 Stunde bis 1 Jahr) selbst löschen, auf allen Geräten, die sie haben: ideal für eine geteilte Liste. Du wählst es im Menü der Notiz unter „Erledigte Aufgaben“. Alle, die die Notiz teilen, müssen aktualisieren.",
        "Tâches faites : une note peut désormais supprimer elle-même ses tâches faites après un délai qui lui est propre (de 1 heure à 1 an), sur tous les appareils qui l'ont : idéal pour une liste partagée. Le choix se fait dans le menu de la note, sous « Tâches faites ». Tous ceux qui partagent la note doivent mettre à jour.",
        "Tarefas feitas: uma nota agora pode apagar sozinha as suas tarefas feitas após um prazo próprio (de 1 hora a 1 ano), em todos os dispositivos que a têm: ideal para uma lista compartilhada. Escolha no menu da nota, em «Tarefas feitas». Todos que compartilham a nota precisam atualizar.",
        "Attività completate: una nota può ora eliminare da sola le proprie attività completate dopo un tempo suo (da 1 ora a 1 anno), su tutti i dispositivi che la hanno: ideale per una lista condivisa. Si sceglie nel menu della nota, sotto «Attività completate». Chi condivide la nota deve aggiornare.",
        "完了したタスク: ノートごとに、独自の時間(1時間〜1年)が過ぎると完了したタスクを自動で削除できるようになりました。ノートを持つすべての端末に適用されるため、共有リストに便利です。ノートのメニューの「完了したタスク」で選びます。ノートを共有する全員のアップデートが必要です。",
        "已完成任务：便笺现在可以在各自设定的时间（1 小时到 1 年）后自动删除已完成的任务，并对所有拥有该便笺的设备生效，非常适合共享清单。在便笺菜单的“已完成任务”中选择。共享该便笺的所有人都需要更新。");
    public static string WhatsNew400Markdown => T(
        "Markdown as you type: bold, italic, headings, code and links are drawn in the note (switch it off in Settings). Hold Ctrl over a link to see the site it opens; Ctrl+click opens it.",
        "Markdown al escribir: la negrita, la cursiva, los títulos, el código y los enlaces se dibujan en la nota (se desactiva en Ajustes). Con Ctrl sobre un enlace ves el sitio al que va; Ctrl+clic lo abre.",
        "Markdown beim Tippen: Fett, Kursiv, Überschriften, Code und Links werden in der Notiz dargestellt (in den Einstellungen abschaltbar). Mit gedrückter Strg über einem Link siehst du die Zielseite; Strg+Klick öffnet ihn.",
        "Markdown pendant la saisie : le gras, l'italique, les titres, le code et les liens s'affichent dans la note (désactivable dans Réglages). Avec Ctrl sur un lien, vous voyez le site visé ; Ctrl+clic l'ouvre.",
        "Markdown ao escrever: negrito, itálico, títulos, código e links aparecem desenhados na nota (dá para desligar em Configurações). Com Ctrl sobre um link você vê o site de destino; Ctrl+clique o abre.",
        "Markdown mentre scrivi: grassetto, corsivo, titoli, codice e link vengono disegnati nella nota (si disattiva in Impostazioni). Tenendo Ctrl su un link vedi il sito di destinazione; Ctrl+clic lo apre.",
        "入力中の Markdown 表示: 太字、斜体、見出し、コード、リンクがノート上に表示されます（設定でオフにできます）。リンク上で Ctrl を押すと移動先のサイトが表示され、Ctrl+クリックで開きます。",
        "输入时显示 Markdown：粗体、斜体、标题、代码和链接会在便笺中绘制（可在设置中关闭）。按住 Ctrl 悬停在链接上可看到目标网站，Ctrl+单击打开。");
    public static string WhatsNew400Fix => T(
        "Fix: Aldune no longer closes by itself now and then, most often after a monitor change or a remote session.",
        "Arreglo: Aldune ya no se cierra solo de vez en cuando, sobre todo tras un cambio de monitores o una sesión remota.",
        "Korrektur: Aldune beendet sich nicht mehr gelegentlich von selbst, meist nach einem Monitorwechsel oder einer Remote-Sitzung.",
        "Correction : Aldune ne se ferme plus tout seul de temps en temps, le plus souvent après un changement d'écran ou une session à distance.",
        "Correção: o Aldune não se fecha mais sozinho de vez em quando, na maioria das vezes depois de uma troca de monitor ou de uma sessão remota.",
        "Correzione: Aldune non si chiude più da solo di tanto in tanto, soprattutto dopo un cambio di monitor o una sessione remota.",
        "修正: Aldune がときどき勝手に終了することがなくなりました(特にモニターの切り替えやリモート接続のあと)。",
        "修复：Aldune 不再偶尔自行关闭（多发生在更换显示器或远程会话之后）。");
    public static string WhatsNew300Plain => T(
        "New option: open notes can use the look's plain background while the dock tab and Manage notes keep the note's color. The dock now folds at once when you click elsewhere.",
        "Opción nueva: las notas abiertas pueden usar el fondo neutro del aspecto mientras la pestaña del dock y Gestionar notas conservan el color de la nota. El dock se pliega al momento si pulsas fuera.",
        "Neue Option: Geöffnete Notizen können den neutralen Hintergrund des Designs nutzen, während Dock-Reiter und Notizverwaltung die Notizfarbe behalten. Das Dock klappt sofort ein, wenn du woanders klickst.",
        "Nouvelle option : les notes ouvertes peuvent utiliser le fond neutre de l'aspect, tandis que l'onglet du dock et la gestion des notes gardent la couleur de la note. Le dock se replie aussitôt quand vous cliquez ailleurs.",
        "Nova opção: as notas abertas podem usar o fundo neutro do visual, enquanto a aba do dock e Gerir notas mantêm a cor da nota. O dock se recolhe na hora quando você clica fora.",
        "Nuova opzione: le note aperte possono usare lo sfondo neutro dell'aspetto, mentre la scheda del dock e Gestisci note mantengono il colore della nota. Il dock si richiude subito se fai clic altrove.",
        "新オプション：開いたノートはデザインの無地の背景を使い、ドックのタブと「ノートの管理」ではノートの色のままにできます。ほかの場所をクリックするとドックはすぐに閉じます。",
        "新选项：打开的笔记可使用外观的中性背景，而停靠栏标签和笔记管理保留笔记颜色。在其他位置点击时停靠栏会立即收起。");

    public static string WhatsNew300Linked => T("Notes linked to a file: when you archive, trash or delete one, Aldune now says that the file on disk is untouched.", "Notas vinculadas a un archivo: al archivar, eliminar o borrar una, Aldune avisa ahora de que el archivo del disco no se toca.",
        "Mit einer Datei verknüpfte Notizen: Beim Archivieren, Löschen oder endgültigen Entfernen sagt Aldune jetzt, dass die Datei auf dem Datenträger unberührt bleibt.", "Notes liées à un fichier : quand vous en archivez, supprimez ou effacez une, Aldune indique maintenant que le fichier sur le disque n'est pas touché.",
        "Notas vinculadas a um arquivo: ao arquivar, excluir ou apagar uma, o Aldune agora avisa que o arquivo no disco não é alterado.", "Note collegate a un file: quando ne archivi, cestini o elimini una, Aldune ora segnala che il file sul disco non viene toccato.",
        "ファイルにリンクされたノート: アーカイブ・ゴミ箱への移動・完全削除のとき、ディスク上のファイルには手を触れないことをお知らせします。", "关联文件的便笺：归档、移到回收站或彻底删除时，Aldune 现在会提示磁盘上的文件不受影响。");
    public static string WhatsNew300Dock => T("Dock: right-click the views button to choose when the view name shows (also never), and scrolling Manage notes no longer changes the dock view.", "Dock: clic derecho en el botón de vistas para elegir cuándo se ve el nombre de la vista (también nunca), y al hacer scroll en Gestionar notas ya no cambia la vista del dock.", "Dock: Rechtsklick auf die Ansichtstaste, um zu wählen, wann der Ansichtsname erscheint (auch nie); Scrollen in Notizen verwalten ändert die Dock-Ansicht nicht mehr.", "Dock : clic droit sur le bouton des vues pour choisir quand le nom de la vue s’affiche (aussi jamais) ; faire défiler Gérer les notes ne change plus la vue du dock.", "Dock: clique direito no botão de vistas para escolher quando o nome da vista aparece (também nunca); rolar Gerenciar notas não muda mais a vista do dock.", "Dock: clic destro sul pulsante delle viste per scegliere quando mostrare il nome della vista (anche mai); scorrere Gestisci note non cambia più la vista del dock.", "ドック：ビュー ボタンを右クリックしてビュー名の表示タイミングを選べます（表示しないも可）。ノート管理でスクロールしてもドックのビューは変わらなくなりました。", "停靠栏：右键点击视图按钮可选择何时显示视图名称（也可从不显示）；在“管理便笺”中滚动不再改变停靠栏的视图。");
    public static string WhatsNew273Maximize => T(
        "Double-clicking a title bar now fills the whole screen in Settings and Manage notes (a strip was left at the bottom), and in a note it works anywhere past the end of the title; over the letters it still selects the word. The maximize icon is redrawn so it is centred.",
        "Con doble clic en la barra de título, Ajustes y Gestionar notas ocupan ya toda la pantalla (quedaba una franja abajo), y en una nota funciona en cualquier punto más allá del final del título; sobre las letras sigue seleccionando la palabra. El icono de maximizar se ha redibujado para que quede centrado.",
        "Ein Doppelklick auf die Titelleiste füllt jetzt in Einstellungen und Notizen verwalten den ganzen Bildschirm (unten blieb ein Streifen), und in einer Notiz funktioniert er überall hinter dem Ende des Titels; über den Buchstaben markiert er weiter das Wort. Das Maximieren-Symbol ist neu gezeichnet und zentriert.",
        "Un double-clic sur la barre de titre remplit maintenant tout l'écran dans Paramètres et Gérer les notes (une bande restait en bas), et dans une note il fonctionne partout après la fin du titre ; sur les lettres il sélectionne toujours le mot. L'icône d'agrandissement est redessinée et centrée.",
        "O clique duplo na barra de título agora ocupa a tela inteira em Configurações e Gerenciar notas (sobrava uma faixa embaixo) e, numa nota, funciona em qualquer ponto depois do fim do título; sobre as letras continua selecionando a palavra. O ícone de maximizar foi redesenhado e ficou centralizado.",
        "Il doppio clic sulla barra del titolo ora riempie tutto lo schermo in Impostazioni e Gestisci note (restava una fascia in basso) e, in una nota, funziona ovunque dopo la fine del titolo; sulle lettere continua a selezionare la parola. L'icona di ingrandimento è stata ridisegnata ed è centrata.",
        "タイトルバーをダブルクリックすると、設定とノート管理で画面全体に広がるようになりました（下に帯が残っていました）。ノートでは、タイトルの末尾より右ならどこでも使え、文字の上では従来どおり単語を選択します。最大化アイコンは中央に収まるよう描き直しました。",
        "双击标题栏现在会让设置和笔记管理占满整个屏幕（之前底部会留一条空白）；在笔记中，标题末尾之后的任何位置都可以双击，在文字上仍然选中单词。最大化图标已重绘并居中。");
    public static string WhatsNew273Settings => T("Settings: «Dock and screens» now has two balanced columns, option text wraps instead of being cut at the minimum width, and windows are limited to the screen they open on, so small or vertical monitors do not push them off the edge.", "Ajustes: «Dock y pantallas» tiene ahora dos columnas equilibradas, el texto de las opciones pasa a otra línea en vez de cortarse al ancho mínimo, y las ventanas se limitan a la pantalla donde se abren, así que los monitores pequeños o verticales no las sacan por el borde.", "Einstellungen: «Dock und Bildschirme» hat jetzt zwei ausgewogene Spalten, der Text der Optionen bricht um statt bei der Mindestbreite abgeschnitten zu werden, und Fenster sind auf den Bildschirm begrenzt, auf dem sie sich öffnen – kleine oder hochkant stehende Monitore schieben sie nicht mehr über den Rand.", "Paramètres : « Dock et écrans » a maintenant deux colonnes équilibrées, le texte des options passe à la ligne au lieu d'être coupé à la largeur minimale, et les fenêtres sont limitées à l'écran où elles s'ouvrent, de sorte que les petits écrans ou écrans verticaux ne les font plus déborder.", "Configurações: «Dock e telas» agora tem duas colunas equilibradas, o texto das opções quebra em vez de ser cortado na largura mínima, e as janelas ficam limitadas à tela onde abrem, então monitores pequenos ou verticais não as empurram para fora da borda.", "Impostazioni: «Dock e schermi» ha ora due colonne bilanciate, il testo delle opzioni va a capo invece di essere tagliato alla larghezza minima e le finestre sono limitate allo schermo in cui si aprono, così i monitor piccoli o verticali non le spingono oltre il bordo.", "設定：「ドックと画面」は左右バランスの取れた2列になり、最小幅でもオプションの文字が切れずに折り返され、ウィンドウは開いた画面の範囲に収まるため、小さいモニターや縦向きモニターでもはみ出しません。", "设置：“程序坞和屏幕”现在是两列均衡布局，选项文字在最小宽度下会换行而不是被截断，窗口也会限制在其打开的屏幕内，小屏幕或竖屏不会再让窗口超出边缘。");
    public static string WhatsNew272Wheel => T(
        "The mouse wheel now skips empty tags, Archived and Trash, and you choose which of Archived, Trash and All it stops at (Settings → Dock and screens). A view you click on purpose still opens, and the wheel moves on from there.",
        "La rueda ahora salta las etiquetas, Archivadas y Papelera vacías, y eliges en cuáles se detiene entre Archivadas, Papelera y Todas (Ajustes → Dock y pantallas). Una vista que eliges con un clic se abre igual y la rueda sigue desde ahí.",
        "Das Mausrad überspringt jetzt leere Tags, Archiv und Papierkorb, und du wählst, bei welchen von Archiv, Papierkorb und Alle es anhält (Einstellungen → Dock und Bildschirme). Eine absichtlich angeklickte Ansicht öffnet sich trotzdem, das Rad macht von dort weiter.",
        "La molette saute désormais les étiquettes, Archivées et Corbeille vides, et vous choisissez sur lesquelles parmi Archivées, Corbeille et Toutes elle s'arrête (Paramètres → Dock et écrans). Une vue choisie d'un clic s'ouvre quand même et la molette continue à partir de là.",
        "A roda do mouse agora pula etiquetas, Arquivadas e Lixeira vazias, e você escolhe em quais entre Arquivadas, Lixeira e Todas ela para (Configurações → Dock e telas). Uma exibição escolhida com um clique abre normalmente e a roda continua a partir dela.",
        "La rotellina ora salta le etichette, Archiviate e Cestino vuoti, e scegli su quali tra Archiviate, Cestino e Tutte si ferma (Impostazioni → Dock e schermi). Una vista scelta con un clic si apre comunque e la rotellina prosegue da lì.",
        "マウスホイールは空のタグ・アーカイブ・ごみ箱を飛ばすようになり、アーカイブ・ごみ箱・すべてのうちどこで止まるかを選べます（設定 → ドックと画面）。クリックで選んだ表示はそのまま開き、ホイールはそこから続きます。",
        "鼠标滚轮现在会跳过空的标签、已归档和废纸篓，并可选择在已归档、废纸篓、全部中的哪些停下（设置 → 程序坞和屏幕）。点击选中的视图照常打开，滚轮从那里继续。");
    public static string WhatsNew272Label => T("When a view is empty, its name now sits centred over the button bar instead of hanging off its left side.", "Cuando una vista está vacía, su nombre queda centrado sobre la barra de botones en vez de salirse por la izquierda.", "Ist eine Ansicht leer, steht ihr Name jetzt mittig über der Schaltflächenleiste statt links herauszuragen.", "Quand une vue est vide, son nom est désormais centré au-dessus de la barre de boutons au lieu de dépasser à gauche.", "Quando uma exibição está vazia, o nome dela agora fica centralizado sobre a barra de botões em vez de sair pela esquerda.", "Quando una vista è vuota, il suo nome ora è centrato sopra la barra dei pulsanti invece di sporgere a sinistra.", "表示が空のとき、その名前はボタンバーの左にはみ出さず、中央に表示されます。", "视图为空时，其名称现在居中显示在按钮栏上方，而不再从左侧伸出。");
    public static string WhatsNew271Wheel => T("The mouse wheel on the dock now also reaches Archived, Trash and All.", "La rueda sobre el dock ahora también llega a Archivadas, Papelera y Todas.", "Das Mausrad am Dock erreicht jetzt auch Archiv, Papierkorb und Alle.", "La molette sur le dock atteint maintenant aussi Archivées, Corbeille et Toutes.", "A roda do mouse no dock agora também chega a Arquivadas, Lixeira e Todas.", "La rotellina sul dock ora raggiunge anche Archiviate, Cestino e Tutte.", "ドック上のマウスホイールで、アーカイブ・ごみ箱・すべてにも切り替えられるようになりました。", "在停靠栏上滚动鼠标滚轮现在也能切换到已归档、废纸篓和全部。");
    public static string WhatsNew271Look => T("New look «Aldune»: plum ink with the pink, cyan and yellow of the logo.", "Aspecto nuevo «Aldune»: tinta ciruela con el rosa, cian y amarillo del logo.", "Neues Aussehen „Aldune“: Pflaumenfarbe mit Rosa, Cyan und Gelb des Logos.", "Nouvel aspect « Aldune » : encre prune avec le rose, le cyan et le jaune du logo.", "Novo visual «Aldune»: tinta ameixa com o rosa, ciano e amarelo do logo.", "Nuovo aspetto «Aldune»: inchiostro prugna con il rosa, il ciano e il giallo del logo.", "新しい外観「Aldune」：ロゴのピンク・シアン・イエローを使ったプラム色。", "新外观「Aldune」：李紫底色，搭配标志中的粉、青、黄。");
    public static string WhatsNewTitle(string version) => T($"What's new in Aldune {version}", $"Novedades de Aldune {version}", $"Neu in Aldune {version}", $"Nouveautés d'Aldune {version}", $"Novidades do Aldune {version}", $"Novità di Aldune {version}", $"Aldune {version} の新機能", $"Aldune {version} 新内容");
    public static string AllTags => T("All tags", "Todas las etiquetas",
        "Alle Tags", "Tous les tags", "Todas as tags", "Tutte le etichette", "すべてのタグ", "所有标签");
    public static string TagFilterTooltip => T("Filter by tag", "Filtrar por etiqueta",
        "Nach Tag filtern", "Filtrer par tag", "Filtrar por tag", "Filtra per etichetta", "タグで絞り込む", "按标签筛选");
    public static string NoTagResults(string tag) =>
        T($"No notes have the tag “{tag}”.", $"Ninguna nota tiene la etiqueta «{tag}».",
            $"Keine Notiz hat den Tag „{tag}“.",
            $"Aucune note n'a le tag « {tag} ».",
            $"Nenhuma nota tem a tag “{tag}”.", $"Nessuna nota ha l'etichetta “{tag}”.", $"タグ「{tag}」のノートはありません。", $"没有笔记带有标签“{tag}”。");

    // --- Gestor de notas ---------------------------------------------------------------------------

    public static string ManageNotesTitle => T("Manage notes", "Gestionar notas",
        "Notizen verwalten", "Gérer les notes", "Gerenciar notas", "Gestisci le note", "ノートを管理", "管理笔记");
    public static string SettingsTooltip => T("Settings", "Ajustes",
        "Einstellungen", "Paramètres", "Configurações", "Impostazioni", "設定", "设置");
    public static string FilterActive => T("Active", "Activas",
        "Aktiv", "Actives", "Ativas", "Attive", "アクティブ", "活动");
    public static string FilterArchived => T("Archived", "Archivadas",
        "Archiviert", "Archivées", "Arquivadas", "Archiviate", "アーカイブ済み", "已归档");
    public static string FilterTrashed => T("Trash", "Papelera",
        "Papierkorb", "Corbeille", "Lixeira", "Cestino", "ごみ箱", "回收站");
    public static string SearchPlaceholder => T("Search your notes…", "Buscar en tus notas…",
        "Notizen durchsuchen…", "Rechercher dans vos notes…", "Pesquisar nas suas notas…", "Cerca nelle tue note…", "ノートを検索…", "搜索您的笔记…");
    // --- Buscar dentro de una nota (Ctrl+F) ---------------------------------------------------------

    public static string FindInNotePlaceholder => T("Find in note…", "Buscar en la nota…",
        "In der Notiz suchen…", "Rechercher dans la note…", "Buscar na nota…", "Trova nella nota…", "ノート内を検索…", "在笔记中查找…");
    public static string FindPreviousTooltip => T("Previous (Shift+Enter)", "Anterior (Mayús+Intro)",
        "Vorheriger (Umschalt+Eingabe)", "Précédent (Maj+Entrée)", "Anterior (Shift+Enter)", "Precedente (Maiusc+Invio)", "前へ (Shift+Enter)", "上一个 (Shift+Enter)");
    public static string FindNextTooltip => T("Next (Enter)", "Siguiente (Intro)",
        "Nächster (Eingabe)", "Suivant (Entrée)", "Próximo (Enter)", "Successivo (Invio)", "次へ (Enter)", "下一个 (Enter)");
    public static string FindCloseTooltip => T("Close (Esc)", "Cerrar (Esc)",
        "Schließen (Esc)", "Fermer (Échap)", "Fechar (Esc)", "Chiudi (Esc)", "閉じる (Esc)", "关闭 (Esc)");
    public static string FindNoResults => T("No results", "Sin resultados",
        "Keine Treffer", "Aucun résultat", "Sem resultados", "Nessun risultato", "結果なし", "无结果");

    public static string ClearSearchTooltip => T("Clear search", "Borrar búsqueda",
        "Suche löschen", "Effacer la recherche", "Limpar pesquisa", "Cancella ricerca", "検索をクリア", "清除搜索");
    public static string SelectAll => T("Select all", "Seleccionar todo",
        "Alle auswählen", "Tout sélectionner", "Selecionar tudo", "Seleziona tutto", "すべて選択", "全选");
    public static string Delete => T("Delete", "Eliminar",
        "Löschen", "Supprimer", "Excluir", "Elimina", "削除", "删除");
    public static string DeletePermanentlyTitle => T("Delete permanently", "Eliminar definitivamente",
        "Endgültig löschen", "Supprimer définitivement", "Excluir permanentemente", "Elimina definitivamente", "完全に削除", "永久删除");
    public static string Export => T("Export", "Exportar",
        "Exportieren", "Exporter", "Exportar", "Esporta", "エクスポート", "导出");
    public static string ExportFolderDialogTitle => T("Choose a folder to export to", "Elige una carpeta donde exportar",
        "Ordner zum Exportieren wählen",
        "Choisir un dossier d'exportation",
        "Escolha uma pasta para exportar", "Scegli una cartella in cui esportare", "エクスポート先のフォルダーを選択", "选择导出位置的文件夹");
    public static string ExportFormatTitle => T("Export notes", "Exportar notas",
        "Notizen exportieren", "Exporter les notes", "Exportar notas", "Esporta note", "ノートをエクスポート", "导出笔记");
    public static string ExportAsZipPrompt => T(
        "Export as a single .zip file?\n\nChoose “No” to get loose .md files in a folder instead.",
        "¿Exportar como un único archivo .zip?\n\nElige «No» para tener los archivos .md sueltos en una carpeta.",
        "Als einzelne .zip-Datei exportieren?\n\nWähle „Nein“, um stattdessen lose .md-Dateien in einem Ordner zu erhalten.",
        "Exporter en un seul fichier .zip ?\n\nChoisissez « Non » pour obtenir des fichiers .md séparés dans un dossier.",
        "Exportar como um único arquivo .zip?\n\nEscolha “Não” para obter arquivos .md soltos em uma pasta.", "Esportare come un unico file .zip?\n\nScegli “No” per ottenere invece file .md separati in una cartella.", "1 つの .zip ファイルとしてエクスポートしますか？\n\n「いいえ」を選ぶと、フォルダーに個別の .md ファイルを書き出します。", "导出为单个 .zip 文件吗？\n\n选择“否”则改为在文件夹中生成单独的 .md 文件。");
    public static string ZipFileFilter => T("Zip file (*.zip)|*.zip", "Archivo zip (*.zip)|*.zip",
        "Zip-Datei (*.zip)|*.zip", "Fichier zip (*.zip)|*.zip", "Arquivo zip (*.zip)|*.zip", "File zip (*.zip)|*.zip", "Zip ファイル (*.zip)|*.zip", "Zip 文件 (*.zip)|*.zip");

    public static string OneNote => T("1 note", "1 nota",
        "1 Notiz", "1 note", "1 nota", "1 nota", "1 件のノート", "1 条笔记");
    public static string NotesCount(int count) => T($"{count} notes", $"{count} notas",
        $"{count} Notizen", $"{count} notes", $"{count} notas", $"{count} note", $"{count} 件のノート", $"{count} 条笔记");
    public static string OneSelected => T("1 selected", "1 seleccionada",
        "1 ausgewählt", "1 sélectionnée", "1 selecionada", "1 selezionata", "1 件を選択中", "已选择 1 条");
    public static string SelectedCount(int count) => T($"{count} selected", $"{count} seleccionadas",
        $"{count} ausgewählt", $"{count} sélectionnées", $"{count} selecionadas", $"{count} selezionate", $"{count} 件を選択中", $"已选择 {count} 条");

    public static string NoSearchResults(string query) =>
        T($"No note contains “{query}”.", $"Ninguna nota contiene «{query}».",
            $"Keine Notiz enthält „{query}“.",
            $"Aucune note ne contient « {query} ».",
            $"Nenhuma nota contém “{query}”.", $"Nessuna nota contiene “{query}”.", $"「{query}」を含むノートはありません。", $"没有笔记包含“{query}”。");
    public static string EmptyActive => T("No active notes. Create one with New note above or the + button on the screen edge.", "No hay notas activas. Crea una con Nueva nota (arriba) o con el botón + del borde de la pantalla.",
        "Keine aktiven Notizen. Erstelle eine mit dem +-Knopf am Bildschirmrand.",
        "Aucune note active. Créez-en une avec le bouton + sur le bord de l'écran.",
        "Nenhuma nota ativa. Crie uma com o botão + na borda da tela.", "Nessuna nota attiva. Creane una con il pulsante + sul bordo dello schermo.", "アクティブなノートはありません。画面の端にある + ボタンで作成してください。", "没有活动笔记。请用屏幕边缘的 + 按钮创建一条。");
    public static string EmptyArchived => T("You haven't archived any notes yet. Archive one from its row menu (right-click) or select it and press Archive.", "No has archivado ninguna nota todavía. Archiva una desde el menú de su fila (clic derecho) o márcala y pulsa Archivar.",
        "Du hast noch keine Notizen archiviert.",
        "Vous n'avez pas encore archivé de notes.",
        "Você ainda não arquivou nenhuma nota.", "Non hai ancora archiviato nessuna nota.", "アーカイブしたノートはまだありません。", "您还没有归档任何笔记。");
    public static string EmptyTrashed => T("Trash is empty. Anything you send here is deleted after 30 days.", "La papelera está vacía. Lo que envíes aquí se borra solo a los 30 días.",
        "Der Papierkorb ist leer. Alles, was du hierher sendest, wird nach 30 Tagen gelöscht.",
        "La corbeille est vide. Tout ce que vous y envoyez est supprimé après 30 jours.",
        "A lixeira está vazia. Tudo que você enviar aqui será excluído após 30 dias.", "Il cestino è vuoto. Tutto ciò che invii qui viene eliminato dopo 30 giorni.", "ごみ箱は空です。ここに入れたものは 30 日後に削除されます。", "回收站是空的。放到这里的内容会在 30 天后删除。");
    public static string EmptyNone => T("There are no notes yet. Create one with the + button on the screen edge.", "Todavía no hay notas. Crea una con el botón + del borde de la pantalla.",
        "Es gibt noch keine Notizen. Erstelle eine mit dem +-Knopf am Bildschirmrand.",
        "Aucune note pour l'instant. Créez-en une avec le bouton + sur le bord de l'écran.",
        "Ainda não há notas. Crie uma com o botão + na borda da tela.", "Non ci sono ancora note. Creane una con il pulsante + sul bordo dello schermo.", "ノートはまだありません。画面の端にある + ボタンで作成してください。", "还没有笔记。请用屏幕边缘的 + 按钮创建一条。");

    public static string ConfirmDeleteOne => T("1 note will be permanently deleted. This action cannot be undone.", "Se eliminará 1 nota definitivamente. Esta acción no se puede deshacer.",
        "1 Notiz wird endgültig gelöscht. Diese Aktion kann nicht rückgängig gemacht werden.",
        "1 note sera supprimée définitivement. Cette action est irréversible.",
        "1 nota será excluída permanentemente. Esta ação não pode ser desfeita.", "1 nota verrà eliminata definitivamente. Questa azione non può essere annullata.", "1 件のノートが完全に削除されます。この操作は元に戻せません。", "1 条笔记将被永久删除。此操作无法撤销。");
    public static string ConfirmDeleteMany(int count) =>
        T($"{count} notes will be permanently deleted. This action cannot be undone.",
          $"Se eliminarán {count} notas definitivamente. Esta acción no se puede deshacer.",
            $"{count} Notizen werden endgültig gelöscht. Diese Aktion kann nicht rückgängig gemacht werden.",
            $"{count} notes seront supprimées définitivement. Cette action est irréversible.",
            $"{count} notas serão excluídas permanentemente. Esta ação não pode ser desfeita.", $"{count} note verranno eliminate definitivamente. Questa azione non può essere annullata.", $"{count} 件のノートが完全に削除されます。この操作は元に戻せません。", $"{count} 条笔记将被永久删除。此操作无法撤销。");

    // --- Bandeja del sistema ------------------------------------------------------------------------

    public static string TrayNewNote => T("New note", "Nueva nota",
        "Neue Notiz", "Nouvelle note", "Nova nota", "Nuova nota", "新しいノート", "新笔记");
    public static string TrayFindNote => T("Find a note…", "Buscar una nota…", "Notiz suchen…", "Rechercher une note…", "Procurar uma nota…", "Cerca una nota…", "ノートを検索…", "查找笔记…");
    public static string TrayManageNotes => T("Manage notes…", "Gestionar notas…",
        "Notizen verwalten…", "Gérer les notes…", "Gerenciar notas…", "Gestisci le note…", "ノートを管理…", "管理笔记…");
    public static string TraySettings => T("Settings…", "Ajustes…",
        "Einstellungen…", "Paramètres…", "Configurações…", "Impostazioni…", "設定…", "设置…");
    public static string TrayExit => T("Exit", "Salir",
        "Beenden", "Quitter", "Sair", "Esci", "終了", "退出");

    // --- Ventana de Ajustes -------------------------------------------------------------------------

    public static string SettingsWindowTitle => T("Aldune settings", "Ajustes de Aldune",
        "Aldune-Einstellungen", "Paramètres d'Aldune", "Configurações do Aldune", "Impostazioni di Aldune", "Aldune の設定", "Aldune 设置");
    public static string SettingsHeader => T("Settings", "Ajustes",
        "Einstellungen", "Paramètres", "Configurações", "Impostazioni", "設定", "设置");
    public static string InterfaceModeSectionTitle => T("Interface mode", "Modo de interfaz",
        "Oberflächenmodus", "Mode d'interface", "Modo de interface", "Modalità dell'interfaccia", "インターフェースのモード", "界面模式");
    public static string InterfaceModeHint => T(
        "The simplified mode keeps the essentials and hides advanced options. You can switch back at any time.",
        "El modo simplificado conserva lo esencial y oculta las opciones avanzadas. Puedes volver al modo completo cuando quieras.",
        "Der vereinfachte Modus behält das Wesentliche und blendet erweiterte Optionen aus. Du kannst jederzeit zurückkehren.",
        "Le mode simplifié conserve l'essentiel et masque les options avancées. Vous pouvez revenir au mode complet à tout moment.",
        "O modo simplificado mantém o essencial e oculta as opções avançadas. Você pode voltar ao modo completo a qualquer momento.", "La modalità semplificata mantiene l'essenziale e nasconde le opzioni avanzate. Puoi tornare indietro in qualsiasi momento.", "シンプルモードでは必要な機能だけを残し、詳細なオプションを隠します。いつでも元に戻せます。", "简洁模式保留基本功能并隐藏高级选项。您可以随时切换回来。");
    public static string SwitchToSimplifiedMode => T("Use simplified mode", "Usar modo simplificado",
        "Vereinfachten Modus verwenden", "Utiliser le mode simplifié", "Usar modo simplificado", "Usa la modalità semplificata", "シンプルモードを使う", "使用简洁模式");
    public static string SwitchToCompleteMode => T("Use complete mode", "Usar modo completo",
        "Vollständigen Modus verwenden", "Utiliser le mode complet", "Usar modo completo", "Usa la modalità completa", "フルモードを使う", "使用完整模式");
    public static string ApplicationSectionTitle => T("Application", "Aplicación",
        "Anwendung", "Application", "Aplicativo", "Applicazione", "アプリケーション", "应用程序");
    public static string RestartApplicationButton => T("Restart Aldune", "Reiniciar Aldune",
        "Aldune neu starten", "Redémarrer Aldune", "Reiniciar Aldune", "Riavvia Aldune", "Aldune を再起動", "重新启动 Aldune");
    public static string RestartAppTooltip => T("Restart Aldune", "Reiniciar Aldune",
        "Aldune neu starten", "Redémarrer Aldune", "Reiniciar Aldune", "Riavvia Aldune", "Aldune を再起動", "重新启动 Aldune");
    public static string ExitApplicationButton => T("Exit Aldune", "Salir de Aldune",
        "Aldune beenden", "Quitter Aldune", "Fechar Aldune", "Esci da Aldune", "Aldune を終了", "退出 Aldune");

    public static string StartupCheckbox => T("Open Aldune at sign-in", "Abrir Aldune al iniciar sesión",
        "Aldune bei der Anmeldung öffnen", "Ouvrir Aldune à la connexion", "Abrir Aldune ao fazer login", "Apri Aldune all'accesso", "サインイン時に Aldune を起動する", "登录时打开 Aldune");
    public static string StartupHint => T("You can also remove it from Task Manager, in the Startup tab.", "También puedes quitarlo desde Administrador de tareas, en la pestaña Inicio.",
        "Du kannst es auch über den Task-Manager entfernen, auf der Registerkarte Autostart.",
        "Vous pouvez aussi le supprimer depuis le Gestionnaire des tâches, dans l'onglet Démarrage.",
        "Você também pode removê-lo pelo Gerenciador de Tarefas, na guia Inicializar.", "Puoi anche rimuoverlo da Gestione attività, nella scheda App di avvio.", "タスク マネージャーの [スタートアップ アプリ] タブから無効にすることもできます。", "您也可以在任务管理器的“启动应用”选项卡中将其移除。");

    public static string TextScaleTitle => T("Text size", "Tamaño del texto", "Textgröße", "Taille du texte", "Tamanho do texto", "Dimensione del testo", "文字サイズ", "文字大小");
    public static string TextScaleHint => T(
        "Makes the text of the app and of your notes larger. In a note, Ctrl + mouse wheel (or Ctrl + plus / minus, Ctrl + 0 to reset) zooms just that note.",
        "Agranda el texto de la aplicación y de tus notas. En una nota, Ctrl + rueda del ratón (o Ctrl + más / menos, Ctrl + 0 para volver) amplía solo esa nota.",
        "Vergrößert den Text der App und deiner Notizen. In einer Notiz zoomt Strg + Mausrad (oder Strg + Plus / Minus, Strg + 0 zum Zurücksetzen) nur diese Notiz.",
        "Agrandit le texte de l'application et de vos notes. Dans une note, Ctrl + molette (ou Ctrl + plus / moins, Ctrl + 0 pour revenir) n'agrandit que cette note.",
        "Aumenta o texto do aplicativo e das suas notas. Em uma nota, Ctrl + roda do mouse (ou Ctrl + mais / menos, Ctrl + 0 para voltar) amplia só essa nota.", "Ingrandisce il testo dell'app e delle tue note. In una nota, Ctrl + rotellina del mouse (oppure Ctrl + più / meno, Ctrl + 0 per reimpostare) ingrandisce solo quella nota.", "アプリとノートの文字を大きくします。ノートの中では、Ctrl + マウスホイール（または Ctrl + プラス / マイナス、Ctrl + 0 でリセット）でそのノートだけを拡大縮小できます。", "放大应用和笔记中的文字。在笔记中，按住 Ctrl 滚动鼠标滚轮（或 Ctrl + 加号 / 减号，Ctrl + 0 重置）只缩放该条笔记。");
    public static string RecentNoteHotkeyCheckbox => T("Open the last edited note with a keyboard shortcut",
        "Abrir la última nota editada con un atajo de teclado",
        "Zuletzt bearbeitete Notiz mit Tastenkombination öffnen",
        "Ouvrir la dernière note modifiée avec un raccourci clavier",
        "Abrir a última nota editada com um atalho de teclado", "Apri l'ultima nota modificata con una scorciatoia da tastiera", "キーボードショートカットで最後に編集したノートを開く", "用键盘快捷键打开最近编辑的笔记");

    public static string ManagerHotkeyCheckbox => T("Open the notes list with a keyboard shortcut",
        "Abrir la lista de notas con un atajo de teclado",
        "Notizenliste mit Tastenkombination öffnen",
        "Ouvrir la liste des notes avec un raccourci clavier",
        "Abrir a lista de notas com um atalho de teclado", "Apri l'elenco delle note con una scorciatoia da tastiera", "キーボードショートカットでノート一覧を開く", "用键盘快捷键打开笔记列表");

    public static string QuickFindHotkeyCheckbox => T("Find a note from any program with a keyboard shortcut",
        "Buscar una nota desde cualquier programa con un atajo de teclado",
        "Notiz aus jedem Programm per Tastenkombination suchen",
        "Rechercher une note depuis n'importe quel programme avec un raccourci clavier",
        "Procurar uma nota de qualquer programa com um atalho de teclado", "Cerca una nota da qualsiasi programma con una scorciatoia da tastiera", "キーボードショートカットでどのプログラムからでもノートを検索する", "用键盘快捷键在任何程序中查找笔记");

    // --- Quick find (the palette the shortcut opens) ---
    public static string QuickFindWindowName => T("Quick find", "Búsqueda rápida", "Schnellsuche", "Recherche rapide", "Busca rápida", "Ricerca rapida", "クイック検索", "快速查找");
    public static string QuickFindPlaceholder => T("Find a note…", "Buscar una nota…", "Notiz suchen…", "Rechercher une note…", "Procurar uma nota…", "Cerca una nota…", "ノートを検索…", "查找笔记…");
    public static string QuickFindListName => T("Matching notes", "Notas encontradas", "Gefundene Notizen", "Notes trouvées", "Notas encontradas", "Note trovate", "見つかったノート", "找到的笔记");
    public static string QuickFindNone => T("No notes match.", "Ninguna nota coincide.", "Keine passende Notiz.", "Aucune note ne correspond.", "Nenhuma nota corresponde.", "Nessuna nota corrisponde.", "一致するノートはありません。", "没有匹配的笔记。");
    public static string QuickFindFooter => T("Enter opens · Ctrl+Enter copies · Esc closes", "Intro abre · Ctrl+Intro copia · Esc cierra",
        "Eingabe öffnet · Strg+Eingabe kopiert · Esc schließt", "Entrée ouvre · Ctrl+Entrée copie · Échap ferme", "Enter abre · Ctrl+Enter copia · Esc fecha",
        "Invio apre · Ctrl+Invio copia · Esc chiude", "Enter で開く · Ctrl+Enter でコピー · Esc で閉じる", "Enter 打开 · Ctrl+Enter 复制 · Esc 关闭");
    // Spoken by a screen reader as the selection moves (focus stays in the search box, so nothing else would say which note is highlighted).
    public static string QuickFindSelected(string name, int index, int count) => T($"{name}, {index} of {count}", $"{name}, {index} de {count}", $"{name}, {index} von {count}",
        $"{name}, {index} sur {count}", $"{name}, {index} de {count}", $"{name}, {index} di {count}", $"{name}、{index} / {count}", $"{name}，第 {index} 条，共 {count} 条");
    public static string QuickFindCountAnnouncement(int count) => T($"Notes found: {count}", $"Notas encontradas: {count}", $"Gefundene Notizen: {count}",
        $"Notes trouvées : {count}", $"Notas encontradas: {count}", $"Note trovate: {count}", $"見つかったメモ: {count}", $"找到的便笺：{count}");
    // Shown as a tooltip while Ctrl is held over a link in a note, so the person sees where Ctrl+click goes before it opens (as the Open link chip does on Android).
    public static string OpenLinkHostHint(string host) => T($"Ctrl+click to open {host}", $"Ctrl+clic para abrir {host}", $"Strg+Klick öffnet {host}", $"Ctrl+clic pour ouvrir {host}",
        $"Ctrl+clique para abrir {host}", $"Ctrl+clic per aprire {host}", $"Ctrl+クリックで {host} を開く", $"Ctrl+单击打开 {host}");
    // The button that appears while the caret is inside a web link in a note (as the Open link chip does on Android): the host is part of the label so
    // the person sees where it goes. Ctrl+click still works too.
    public static string OpenLinkHost(string host) => T($"Open {host}", $"Abrir {host}", $"{host} öffnen", $"Ouvrir {host}",
        $"Abrir {host}", $"Apri {host}", $"{host} を開く", $"打开 {host}");
    public static string QuickFindCopyFailed => T("Could not copy: another program is using the clipboard.", "No se pudo copiar: otro programa está usando el portapapeles.",
        "Kopieren nicht möglich: Ein anderes Programm verwendet die Zwischenablage.",
        "Copie impossible : un autre programme utilise le presse-papiers.",
        "Não foi possível copiar: outro programa está usando a área de transferência.", "Impossibile copiare: un altro programma sta usando gli appunti.", "コピーできませんでした。他のプログラムがクリップボードを使用しています。", "无法复制：另一个程序正在使用剪贴板。");
    public static string QuickFindLockedCopy => T("This note is protected, so it cannot be copied. Open it with Enter.",
        "Esta nota está protegida, así que no se puede copiar. Ábrela con Intro.",
        "Diese Notiz ist geschützt und kann nicht kopiert werden. Öffne sie mit der Eingabetaste.",
        "Cette note est protégée, elle ne peut donc pas être copiée. Ouvrez-la avec Entrée.",
        "Esta nota está protegida e não pode ser copiada. Abra-a com Enter.", "Questa nota è protetta e non può essere copiata. Aprila con Invio.", "このノートは保護されているため、コピーできません。Enter で開いてください。", "此笔记已受保护，无法复制。请按 Enter 打开。");
    public static string QuickFindCopiedToast(string title) => T($"Copied “{title}” to the clipboard.", $"Copiada «{title}» al portapapeles.",
        $"„{title}“ in die Zwischenablage kopiert.", $"« {title} » copiée dans le presse-papiers.", $"«{title}» copiada para a área de transferência.",
        $"“{title}” copiata negli appunti.", $"「{title}」をクリップボードにコピーしました。", $"已将“{title}”复制到剪贴板。");
    public static string QuickHelpKeyboardQuickFindOn(string combo) =>
        T($"• {combo} opens a search over any program: type, Up and Down choose a note, Enter opens it, Ctrl+Enter copies its text, Esc closes.",
          $"• {combo} abre una búsqueda sobre cualquier programa: escribe, Arriba y Abajo eligen una nota, Intro la abre, Ctrl+Intro copia su texto y Esc cierra.",
          $"• {combo} öffnet eine Suche über jedem Programm: tippen, mit Pfeil nach oben und unten eine Notiz wählen, Eingabe öffnet sie, Strg+Eingabe kopiert ihren Text, Esc schließt.",
          $"• {combo} ouvre une recherche par-dessus n'importe quel programme : tapez, Haut et Bas choisissent une note, Entrée l'ouvre, Ctrl+Entrée copie son texte, Échap ferme.",
          $"• {combo} abre uma busca sobre qualquer programa: digite, Cima e Baixo escolhem uma nota, Enter a abre, Ctrl+Enter copia o texto e Esc fecha.",
          $"• {combo} apre una ricerca sopra qualsiasi programma: scrivi, Su e Giù scelgono una nota, Invio la apre, Ctrl+Invio ne copia il testo, Esc chiude.",
          $"• {combo} で、どのプログラムの上にも検索を開きます。入力して、上下キーでノートを選び、Enter で開き、Ctrl+Enter でテキストをコピーし、Esc で閉じます。",
          $"• {combo} 在任何程序上方打开查找框：输入后，用上下键选择笔记，Enter 打开，Ctrl+Enter 复制其文本，Esc 关闭。");
    public static string QuickHelpKeyboardQuickFindOff => T(
        "• To find a note from any program, turn on “Find a note from any program with a keyboard shortcut” above.",
        "• Para buscar una nota desde cualquier programa, activa arriba «Buscar una nota desde cualquier programa con un atajo de teclado».",
        "• Um eine Notiz aus jedem Programm zu suchen, aktiviere oben „Notiz aus jedem Programm per Tastenkombination suchen“.",
        "• Pour rechercher une note depuis n'importe quel programme, activez plus haut « Rechercher une note depuis n'importe quel programme avec un raccourci clavier ».",
        "• Para procurar uma nota de qualquer programa, ative acima «Procurar uma nota de qualquer programa com um atalho de teclado».", "• Per cercare una nota da qualsiasi programma, attiva sopra “Cerca una nota da qualsiasi programma con una scorciatoia da tastiera”.", "• どのプログラムからでもノートを検索するには、上の「キーボードショートカットでどのプログラムからでもノートを検索する」をオンにしてください。", "• 若要在任何程序中查找笔记，请开启上面的“用键盘快捷键在任何程序中查找笔记”。");

    public static string HotkeyCheckbox => T("Create a note with a keyboard shortcut", "Crear una nota con un atajo de teclado",
        "Notiz mit Tastenkombination erstellen",
        "Créer une note avec un raccourci clavier",
        "Criar uma nota com atalho de teclado", "Crea una nota con una scorciatoia da tastiera", "キーボードショートカットでノートを作成する", "用键盘快捷键创建笔记");
    public static string HotkeyResetButton => T("Reset", "Restablecer",
        "Zurücksetzen", "Réinitialiser", "Redefinir", "Reimposta", "リセット", "重置");
    public static string HotkeyRecording => T("Press a key combination… (Esc to cancel)", "Pulsa una combinación… (Esc para cancelar)",
        "Tastenkombination drücken… (Esc zum Abbrechen)",
        "Appuyez sur une combinaison… (Esc pour annuler)",
        "Pressione uma combinação… (Esc para cancelar)", "Premi una combinazione di tasti… (Esc per annullare)", "キーの組み合わせを押してください… (Esc でキャンセル)", "请按下组合键…（按 Esc 取消）");
    public static string HotkeyNeedsModifier => T("Add at least Ctrl, Alt, Shift or Win to the combination.", "Añade al menos Ctrl, Alt, Shift o Win a la combinación.",
        "Füge mindestens Ctrl, Alt, Shift oder Win zur Kombination hinzu.",
        "Ajoutez au moins Ctrl, Alt, Shift ou Win à la combinaison.",
        "Adicione pelo menos Ctrl, Alt, Shift ou Win à combinação.", "Aggiungi almeno Ctrl, Alt, Maiusc o Win alla combinazione.", "組み合わせに Ctrl、Alt、Shift、Win のいずれかを少なくとも 1 つ加えてください。", "请在组合键中至少加入 Ctrl、Alt、Shift 或 Win 之一。");
    public static string HotkeyDisabled => T("Disabled.", "Desactivado.",
        "Deaktiviert.", "Désactivé.", "Desativado.", "Disattivata.", "無効です。", "已禁用。");
    public static string HotkeyWorks => T("Works from any application, without going to the screen edge.", "Funciona desde cualquier aplicación, sin tener que ir al borde de la pantalla.",
        "Funktioniert aus jeder Anwendung heraus, ohne zum Bildschirmrand gehen zu müssen.",
        "Fonctionne depuis n'importe quelle application, sans aller au bord de l'écran.",
        "Funciona de qualquer aplicativo, sem precisar ir até a borda da tela.", "Funziona da qualsiasi applicazione, senza andare al bordo dello schermo.", "画面の端に行かなくても、どのアプリケーションからでも動作します。", "在任何应用程序中都可使用，无需移到屏幕边缘。");
    public static string HotkeyConflict(string combo) =>
        T($"Couldn't activate it: another application already uses {combo}. Choose a different combination.",
          $"No se ha podido activar: otra aplicación ya usa {combo}. Elige otra combinación.",
            $"Konnte nicht aktiviert werden: Eine andere Anwendung verwendet bereits {combo}. Wähle eine andere Kombination.",
            $"Impossible d'activer : une autre application utilise déjà {combo}. Choisissez une autre combinaison.",
            $"Não foi possível ativar: outro aplicativo já usa {combo}. Escolha uma combinação diferente.", $"Impossibile attivarla: un'altra applicazione usa già {combo}. Scegli una combinazione diversa.", $"有効にできませんでした。別のアプリケーションがすでに {combo} を使っています。別の組み合わせを選んでください。", $"无法启用：另一个应用程序已在使用 {combo}。请选择其他组合键。");

    public static string MonitorSectionTitle => T("Screens where Aldune shows", "Pantallas donde mostrar Aldune",
        "Bildschirme, auf denen Aldune angezeigt wird",
        "Écrans où Aldune s'affiche",
        "Telas onde o Aldune é exibido", "Schermi in cui appare Aldune", "Aldune を表示する画面", "Aldune 显示的屏幕");
    public static string MonitorSectionHint => T("Choose whether to show Aldune's dock on every screen or restrict it to one.", "Elige si deseas ver el dock de Aldune en todas las pantallas o restringirlo a una específica.",
        "Wähle, ob das Aldune-Dock auf jedem Bildschirm angezeigt oder auf einen bestimmten beschränkt werden soll.",
        "Choisissez si vous souhaitez afficher le dock Aldune sur chaque écran ou le limiter à un seul.",
        "Escolha se deseja mostrar o dock do Aldune em todas as telas ou restringi-lo a uma específica.", "Scegli se mostrare il dock di Aldune su ogni schermo o limitarlo a uno.", "Aldune のドックをすべての画面に表示するか、1 つの画面だけに限定するかを選びます。", "选择是在每块屏幕上显示 Aldune 的程序坞，还是仅限于其中一块。");
    public static string AllScreens => T("On every connected screen", "En todas las pantallas conectadas",
        "Auf jedem angeschlossenen Bildschirm", "Sur chaque écran connecté", "Em todas as telas conectadas", "Su ogni schermo collegato", "接続されているすべての画面", "在所有已连接的屏幕上");
    public static string MouseScreen => T("On the screen with the mouse", "En la pantalla donde esté el ratón",
        "Auf dem Bildschirm mit der Maus",
        "Sur l'écran où se trouve la souris",
        "Na tela onde estiver o mouse", "Sullo schermo con il mouse", "マウスがある画面", "在鼠标所在的屏幕上");
    public static string ScreenLabel(int number, bool isPrimary, int width, int height)
    {
        var primary = isPrimary ? T(" · Primary", " · Principal",
            " · Primär", " · Principal", " · Principal", " · Principale", " · プライマリ", " · 主屏幕") : "";
        return T($"Screen {number}{primary} ({width}×{height})", $"Pantalla {number}{primary} ({width}×{height})",
            $"Bildschirm {number}{primary} ({width}×{height})",
            $"Écran {number}{primary} ({width}×{height})",
            $"Tela {number}{primary} ({width}×{height})", $"Schermo {number}{primary} ({width}×{height})", $"画面 {number}{primary} ({width}×{height})", $"屏幕 {number}{primary} ({width}×{height})");
    }

    public static string HideOnFullscreenCheckbox => T("Hide dock in fullscreen", "Ocultar dock a pantalla completa",
        "Dock im Vollbildmodus ausblenden", "Masquer le dock en plein écran", "Ocultar dock em tela cheia", "Nascondi il dock a schermo intero", "全画面表示中はドックを隠す", "全屏时隐藏程序坞");
    public static string HideOnFullscreenHint => T("Hides the dock automatically over any real fullscreen window — games, videos, presentations. Doesn't affect regular maximized windows (like a browser with tabs).", "Oculta el dock automáticamente ante cualquier ventana a pantalla completa de verdad — juegos, vídeos, presentaciones. No afecta a ventanas normales maximizadas (como el navegador con pestañas).",
        "Blendet das Dock automatisch über jedes echte Vollbildfenster aus — Spiele, Videos, Präsentationen. Beeinflusst keine normalen maximierten Fenster (wie ein Browser mit Tabs).",
        "Masque le dock automatiquement devant toute fenêtre en plein écran réel — jeux, vidéos, présentations. N'affecte pas les fenêtres normales agrandies (comme un navigateur avec des onglets).",
        "Oculta o dock automaticamente sobre qualquer janela em tela cheia real — jogos, vídeos, apresentações. Não afeta janelas normais maximizadas (como um navegador com abas).", "Nasconde automaticamente il dock sopra qualsiasi finestra a schermo intero vero — giochi, video, presentazioni. Non riguarda le normali finestre ingrandite (come un browser con schede).", "ゲーム、動画、プレゼンテーションなど、本物の全画面ウィンドウの上ではドックを自動的に隠します。通常の最大化したウィンドウ（タブ付きブラウザーなど）には影響しません。", "在任何真正的全屏窗口（游戏、视频、演示文稿）上自动隐藏程序坞。不影响普通的最大化窗口（例如带标签页的浏览器）。");
    public static string ShowNotePreviewCheckbox => T("Show a preview of the text", "Mostrar una vista previa del texto",
        "Textvorschau anzeigen", "Afficher un aperçu du texte", "Mostrar uma prévia do texto", "Mostra un'anteprima del testo", "テキストのプレビューを表示", "显示文字预览");
    public static string SharedSpaces => T("Shared spaces", "Espacios compartidos", "Gemeinsame Bereiche", "Espaces partagés", "Espaços compartilhados", "Spazi condivisi", "共有スペース", "共享空间");
    public static string SharedSpaceCreate => T("Create a space…", "Crear un espacio…", "Bereich erstellen …", "Créer un espace…", "Criar um espaço…", "Crea uno spazio…", "スペースを作成…", "创建空间…");
    public static string SharedSpaceInvite => T("Invite to this space…", "Invitar a este espacio…", "In diesen Bereich einladen …", "Inviter dans cet espace…", "Convidar para este espaço…", "Invita in questo spazio…", "このスペースに招待…", "邀请加入此空间…");
    public static string SharedSpaceName => T("Space name", "Nombre del espacio", "Name des Bereichs", "Nom de l’espace", "Nome do espaço", "Nome dello spazio", "スペース名", "空间名称");
    public static string SharedSpaceCreateHint => T("Enter the server’s admin token and a name for the space.", "Introduce el token de administrador del servidor y un nombre para el espacio.", "Gib den Admin-Token des Servers und einen Namen für den Bereich ein.", "Saisissez le jeton d’administration du serveur et un nom pour l’espace.", "Digite o token de administrador do servidor e um nome para o espaço.", "Inserisci il token di amministratore del server e un nome per lo spazio.", "サーバーの管理トークンとスペース名を入力してください。", "输入服务器管理员令牌和空间名称。");
    public static string SharedSpaceJoinHint => T("Paste the invitation link and the key code you received. You need both, and they should have reached you by different channels.", "Pega el enlace de invitación y el código de clave que recibiste. Hacen falta los dos, y deberían haberte llegado por canales distintos.", "Füge den Einladungslink und den Schlüsselcode ein, die du erhalten hast. Du brauchst beides, und beides sollte auf verschiedenen Wegen bei dir angekommen sein.", "Collez le lien d’invitation et le code de clé que vous avez reçus. Il faut les deux, et ils auraient dû vous parvenir par des canaux différents.", "Cole o link de convite e o código de chave que você recebeu. São necessários os dois, e eles devem ter chegado por canais diferentes.", "Incolla il link di invito e il codice chiave che hai ricevuto. Servono entrambi, e dovrebbero esserti arrivati da canali diversi.", "受け取った招待リンクとキーコードを貼り付けてください。両方が必要で、別々の経路で届いているはずです。", "请粘贴您收到的邀请链接和密钥码。两者缺一不可，并且应通过不同渠道收到。");
    public static string SharedSpaceLinkHint => T("Two pieces, to send by different channels (or scan the key code in person). The link only opens a one-use invitation that lasts 24 hours. The key code lets whoever has both read the notes of the space: never send them together.", "Dos piezas, para enviar por canales distintos (o escanear el código de clave en persona). El enlace solo abre una invitación de un solo uso que dura 24 horas. El código de clave permite leer las notas del espacio a quien tenga los dos: no los envíes juntos.", "Zwei Teile, die auf verschiedenen Wegen verschickt werden sollten (oder den Schlüsselcode vor Ort scannen). Der Link öffnet nur eine Einmaleinladung, die 24 Stunden gilt. Der Schlüsselcode erlaubt jedem, der beides hat, die Notizen des Bereichs zu lesen: niemals zusammen senden.", "Deux éléments, à envoyer par des canaux différents (ou à scanner en personne pour le code de clé). Le lien n’ouvre qu’une invitation à usage unique valable 24 heures. Le code de clé permet de lire les notes de l’espace à qui a les deux : ne les envoyez jamais ensemble.", "Duas peças, para enviar por canais diferentes (ou escanear o código de chave pessoalmente). O link só abre um convite de uso único que dura 24 horas. O código de chave permite ler as notas do espaço a quem tiver os dois: nunca os envie juntos.", "Due elementi, da inviare con canali diversi (o da scansionare di persona per il codice chiave). Il link apre solo un invito monouso valido 24 ore. Il codice chiave permette di leggere le note dello spazio a chi ha entrambi: non inviarli mai insieme.", "2つの要素を別々の経路で送ってください(キーコードは直接会ってスキャンしても構いません)。リンクは24時間有効の1回限りの招待を開くだけです。キーコードは、両方を持つ人がスペースのノートを読めるようにします。一緒に送らないでください。", "分两部分通过不同渠道发送(密钥码也可当面扫描)。链接只会打开一个24小时内有效的一次性邀请。密钥码能让同时拥有两者的人读取该空间的笔记：切勿一起发送。");
    public static string SharedSpaceSelect => T("Select a server profile that uses a tag and has a token.", "Selecciona un perfil de servidor que use una etiqueta y tenga un token.", "Wähle ein Serverprofil mit Tag und Token aus.", "Sélectionnez un profil de serveur avec une étiquette et un jeton.", "Selecione um perfil de servidor que use uma etiqueta e tenha um token.", "Seleziona un profilo del server con un’etichetta e un token.", "タグとトークンのあるサーバープロファイルを選択してください。", "选择设置了标签和令牌的服务器配置。");
    public static string SharedSpaceServer => T("Enter the server’s base HTTP or HTTPS address first.", "Introduce primero la dirección HTTP o HTTPS base del servidor.", "Gib zuerst die HTTP- oder HTTPS-Basisadresse des Servers ein.", "Saisissez d’abord l’adresse HTTP ou HTTPS de base du serveur.", "Primeiro, informe o endereço HTTP ou HTTPS base do servidor.", "Inserisci prima l’indirizzo HTTP o HTTPS di base del server.", "先にサーバーの HTTP または HTTPS のアドレスを入力してください。", "请先输入服务器的 HTTP 或 HTTPS 基础地址。");
    public static string SharedSpaceJoinConfirm(string name, string tag, string server) => string.Format(T("Join “{0}” on {2}? Notes tagged “{1}” will sync with the space.", "¿Unirte a «{0}» en {2}? Las notas con la etiqueta «{1}» se sincronizarán con el espacio.", "„{0}“ auf {2} beitreten? Notizen mit dem Tag „{1}“ werden mit dem Bereich synchronisiert.", "Rejoindre « {0} » sur {2} ? Les notes portant l’étiquette « {1} » seront synchronisées avec l’espace.", "Entrar em “{0}” em {2}? As notas com a etiqueta “{1}” serão sincronizadas com o espaço.", "Unirti a «{0}» su {2}? Le note con l’etichetta «{1}» verranno sincronizzate con lo spazio.", "{2} の「{0}」に参加しますか？ タグ「{1}」のノートがスペースと同期されます。", "加入 {2} 上的“{0}”？带有标签“{1}”的笔记将与空间同步。"), name, tag, server);
    public static string SharedSpaceCannotRead => T("This link could not read notes for this space. Ask for a new invitation.", "Este enlace no pudo leer las notas del espacio. Pide otra invitación.", "Mit diesem Link konnten keine Notizen des Bereichs gelesen werden. Bitte um eine neue Einladung.", "Ce lien n’a pas permis de lire les notes de l’espace. Demandez une nouvelle invitation.", "Este link não conseguiu ler as notas do espaço. Peça outro convite.", "Questo link non è riuscito a leggere le note dello spazio. Chiedi un nuovo invito.", "このリンクではスペースのノートを読み取れませんでした。新しい招待を頼んでください。", "此链接无法读取空间笔记。请索取新的邀请。");
    public static string SharedSpaceInviteLinkLabel => T("Invitation link", "Enlace de invitación", "Einladungslink", "Lien d’invitation", "Link de convite", "Link di invito", "招待リンク", "邀请链接");
    public static string SharedSpaceKeyCodeLabel => T("Key code (send it by another channel)", "Código de clave (envíalo por otro canal)", "Schlüsselcode (auf einem anderen Weg senden)", "Code de clé (à envoyer par un autre canal)", "Código de chave (envie por outro canal)", "Codice chiave (invialo con un altro canale)", "キーコード(別の経路で送ってください)", "密钥码(请通过另一渠道发送)");
    public static string SharedSpaceCopyKey => T("Copy key code", "Copiar código de clave", "Schlüsselcode kopieren", "Copier le code de clé", "Copiar código de chave", "Copia codice chiave", "キーコードをコピー", "复制密钥码");
    public static string SharedSpaceKeyQr => T("Key code QR", "QR del código de clave", "QR des Schlüsselcodes", "QR du code de clé", "QR do código de chave", "QR del codice chiave", "キーコードのQR", "密钥码二维码");
    public static string SharedSpaceNeedKeyCode => T("Invitation read. Now paste the key code you were given by another channel.", "Invitación leída. Ahora pega el código de clave que te dieron por otro canal.", "Einladung gelesen. Füge nun den Schlüsselcode ein, den du auf einem anderen Weg bekommen hast.", "Invitation lue. Collez maintenant le code de clé reçu par un autre canal.", "Convite lido. Agora cole o código de chave que você recebeu por outro canal.", "Invito letto. Ora incolla il codice chiave che hai ricevuto da un altro canale.", "招待を読み取りました。別の経路で受け取ったキーコードを貼り付けてください。", "已读取邀请。现在请粘贴您通过另一渠道收到的密钥码。");
    public static string SharedSpaceNeedLink => T("Key code read. Now paste the invitation link.", "Código de clave leído. Ahora pega el enlace de invitación.", "Schlüsselcode gelesen. Füge nun den Einladungslink ein.", "Code de clé lu. Collez maintenant le lien d’invitation.", "Código de chave lido. Agora cole o link de convite.", "Codice chiave letto. Ora incolla il link di invito.", "キーコードを読み取りました。招待リンクを貼り付けてください。", "已读取密钥码。现在请粘贴邀请链接。");
    public static string SharedSpaceKeyMismatch => T("That key code does not belong to this invitation. Ask the person for both again.", "Ese código de clave no es el de esta invitación. Pide a la persona los dos de nuevo.", "Dieser Schlüsselcode gehört nicht zu dieser Einladung. Bitte die Person erneut um beides.", "Ce code de clé n’est pas celui de cette invitation. Redemandez les deux à la personne.", "Esse código de chave não pertence a este convite. Peça os dois de novo à pessoa.", "Quel codice chiave non appartiene a questo invito. Chiedi di nuovo entrambi alla persona.", "このキーコードはこの招待のものではありません。相手に両方をもう一度頼んでください。", "该密钥码不属于此邀请。请让对方重新发送两者。");
    public static string SharedSpaceOtherServer => T("You already have this space on another server. Remove that profile first if you really want to move it.", "Ya tienes este espacio en otro servidor. Quita antes ese perfil si de verdad quieres moverlo.", "Du hast diesen Bereich schon auf einem anderen Server. Entferne zuerst dieses Profil, wenn du ihn wirklich verschieben willst.", "Vous avez déjà cet espace sur un autre serveur. Supprimez d’abord ce profil si vous voulez vraiment le déplacer.", "Você já tem este espaço em outro servidor. Remova antes esse perfil se realmente quiser movê-lo.", "Hai già questo spazio su un altro server. Rimuovi prima quel profilo se vuoi davvero spostarlo.", "このスペースはすでに別のサーバーにあります。本当に移すなら、先にそのプロファイルを削除してください。", "您已在另一台服务器上使用此空间。若确实要迁移，请先删除该配置。");
    public static string SharedSpaceUploadConfirm(int count, string server) => string.Format(T("This device has {0} notes of this space. Joining will upload them to {1}, a server that has no notes yet to confirm it is the right one. Continue only if you trust it.", "Este dispositivo tiene {0} notas de este espacio. Unirse las subirá a {1}, un servidor que aún no tiene notas con las que comprobar que es el correcto. Continúa solo si confías en él.", "Dieses Gerät hat {0} Notizen dieses Bereichs. Beim Beitritt werden sie auf {1} hochgeladen, einen Server, der noch keine Notizen hat, an denen sich prüfen ließe, ob es der richtige ist. Fahre nur fort, wenn du ihm vertraust.", "Cet appareil a {0} notes de cet espace. Rejoindre les enverra sur {1}, un serveur qui n’a pas encore de notes permettant de vérifier que c’est le bon. Continuez seulement si vous lui faites confiance.", "Este dispositivo tem {0} notas deste espaço. Entrar vai enviá-las para {1}, um servidor que ainda não tem notas para confirmar que é o certo. Continue só se confiar nele.", "Questo dispositivo ha {0} note di questo spazio. Unirsi le caricherà su {1}, un server che non ha ancora note con cui verificare che sia quello giusto. Continua solo se ti fidi.", "この端末にはこのスペースのノートが{0}件あります。参加すると、正しいサーバーか確かめるノートがまだない{1}にアップロードされます。信頼できる場合のみ続けてください。", "此设备上有 {0} 条属于该空间的笔记。加入后它们将上传到 {1}，该服务器还没有可用来确认其正确性的笔记。仅在您信任它时才继续。"), count, server);
    public static string InviteJoinButton => T("I have an invitation…", "Tengo una invitación…", "Ich habe eine Einladung …", "J’ai une invitation…", "Tenho um convite…", "Ho un invito…", "招待があります…", "我有邀请…");
    public static string InviteCreateButton => T("Invite someone…", "Invitar a alguien…", "Jemanden einladen …", "Inviter quelqu’un…", "Convidar alguém…", "Invita qualcuno…", "招待する…", "邀请他人…");
    public static string InviteJoinTitle => T("Join with an invitation", "Unirse con una invitación", "Mit einer Einladung beitreten", "Rejoindre avec une invitation", "Entrar com um convite", "Unisciti con un invito", "招待で参加", "使用邀请加入");
    public static string InviteJoinHint => T("Paste the invitation the server owner sent you. You get your own private space: only you can read your notes, with a key created on this computer.", "Pega la invitación que te envió quien aloja el servidor. Tendrás tu propio espacio privado: solo tú puedes leer tus notas, con una clave creada en este equipo.", "Füge die Einladung ein, die dir der Serverbetreiber geschickt hat. Du bekommst deinen eigenen privaten Bereich: nur du kannst deine Notizen lesen, mit einem auf diesem Computer erzeugten Schlüssel.", "Collez l’invitation envoyée par le propriétaire du serveur. Vous aurez votre propre espace privé : vous seul pouvez lire vos notes, avec une clé créée sur cet ordinateur.", "Cole o convite que o dono do servidor enviou. Você terá seu próprio espaço privado: só você lê suas notas, com uma chave criada neste computador.", "Incolla l’invito inviato dal proprietario del server. Avrai uno spazio privato: solo tu puoi leggere le tue note, con una chiave creata su questo computer.", "サーバーの管理者から届いた招待を貼り付けてください。あなた専用の非公開スペースができ、このパソコンで作成した鍵で、あなただけがノートを読めます。", "粘贴服务器所有者发给你的邀请。你将获得自己的私人空间：笔记使用在这台电脑上创建的密钥，只有你能读取。");
    public static string InviteJoinLabel => T("Invitation", "Invitación", "Einladung", "Invitation", "Convite", "Invito", "招待", "邀请");
    public static string InviteJoinAction => T("Join", "Unirme", "Beitreten", "Rejoindre", "Entrar", "Unisciti", "参加", "加入");
    public static string InviteCreateTitle => T("Invite someone", "Invitar a alguien", "Jemanden einladen", "Inviter quelqu’un", "Convidar alguém", "Invita qualcuno", "招待する", "邀请他人");
    public static string InviteCreateHint => T("Enter the server’s admin token to create a one-use invitation, valid for 7 days. Give it to the person: they paste it in Settings → Sync.", "Escribe el token de administrador del servidor para crear una invitación de un solo uso, válida 7 días. Dásela a la persona: la pega en Ajustes → Sync.", "Gib den Admin-Token des Servers ein, um eine Einladung für die einmalige Nutzung zu erstellen, 7 Tage gültig. Gib sie der Person: Sie fügt sie unter Einstellungen → Sync ein.", "Saisissez le jeton d’administration du serveur pour créer une invitation à usage unique, valable 7 jours. Donnez-la à la personne : elle la colle dans Réglages → Sync.", "Digite o token de administrador do servidor para criar um convite de uso único, válido por 7 dias. Entregue à pessoa: ela cola em Configurações → Sync.", "Inserisci il token di amministratore del server per creare un invito monouso, valido 7 giorni. Consegnalo alla persona: lo incolla in Impostazioni → Sync.", "サーバーの管理トークンを入力すると、7日間有効な1回限りの招待を作成できます。相手に渡してください。設定 → 同期に貼り付けます。", "输入服务器的管理员令牌，创建一次性邀请，有效期 7 天。交给对方，对方在 设置 → 同步 中粘贴即可。");
    public static string InviteCreatedHint => T("Invitation created. Send it to the person (it works once and expires in 7 days). It carries no key and no token.", "Invitación creada. Envíasela a la persona (funciona una sola vez y caduca en 7 días). No lleva ni clave ni token.", "Einladung erstellt. Schick sie der Person (einmal nutzbar, läuft in 7 Tagen ab). Sie enthält weder Schlüssel noch Token.", "Invitation créée. Envoyez-la à la personne (usage unique, expire dans 7 jours). Elle ne contient ni clé ni jeton.", "Convite criado. Envie à pessoa (funciona uma vez e expira em 7 dias). Não contém chave nem token.", "Invito creato. Invialo alla persona (vale una volta e scade in 7 giorni). Non contiene chiavi né token.", "招待を作成しました。相手に送ってください（1回のみ有効、7日で期限切れ）。鍵もトークンも含まれません。", "邀请已创建。发给对方（仅可使用一次，7 天后过期）。其中不含密钥和令牌。");
    public static string InviteAdminTokenLabel => T("Admin token", "Token de administrador", "Admin-Token", "Jeton d’administration", "Token de administrador", "Token di amministratore", "管理トークン", "管理员令牌");
    public static string InviteLabelLabel => T("Who is it for? (optional)", "¿Para quién es? (opcional)", "Für wen? (optional)", "Pour qui ? (facultatif)", "Para quem? (opcional)", "Per chi? (facoltativo)", "誰向け？（任意）", "给谁？（可选）");
    public static string InviteCreateAction => T("Create", "Crear", "Erstellen", "Créer", "Criar", "Crea", "作成", "创建");
    public static string InviteCopied => T("Copied.", "Copiada.", "Kopiert.", "Copiée.", "Copiado.", "Copiato.", "コピーしました。", "已复制。");
    public static string InviteProfileName => T("Shared server", "Servidor compartido", "Geteilter Server", "Serveur partagé", "Servidor compartilhado", "Server condiviso", "共有サーバー", "共享服务器");
    public static string InviteErrPaste => T("That does not look like an invitation.", "Eso no parece una invitación.", "Das sieht nicht nach einer Einladung aus.", "Cela ne ressemble pas à une invitation.", "Isso não parece um convite.", "Non sembra un invito.", "招待のようには見えません。", "这看起来不是邀请。");
    public static string InviteErrInvalid => T("That invitation is not valid: it was already used, it expired or it is wrong.", "Esa invitación no vale: ya se usó, caducó o es incorrecta.", "Diese Einladung ist ungültig: bereits benutzt, abgelaufen oder falsch.", "Cette invitation n’est pas valide : déjà utilisée, expirée ou incorrecte.", "Esse convite não é válido: já foi usado, expirou ou está errado.", "Questo invito non è valido: già usato, scaduto o errato.", "この招待は無効です。使用済み、期限切れ、または誤りです。", "该邀请无效：已使用、已过期或有误。");
    public static string InviteErrOffline => T("The server did not answer.", "El servidor no ha contestado.", "Der Server hat nicht geantwortet.", "Le serveur n’a pas répondu.", "O servidor não respondeu.", "Il server non ha risposto.", "サーバーが応答しませんでした。", "服务器没有响应。");
    public static string InviteErrNotAllowed => T("That admin token is not valid.", "Ese token de administrador no es válido.", "Dieser Admin-Token ist ungültig.", "Ce jeton d’administration n’est pas valide.", "Esse token de administrador não é válido.", "Questo token di amministratore non è valido.", "その管理トークンは無効です。", "该管理员令牌无效。");
    public static string InviteErrNotSupported => T("This server has no invitations: its owner has to set an admin token first.", "Este servidor no tiene invitaciones: quien lo aloja debe definir antes un token de administrador.", "Dieser Server hat keine Einladungen: Der Betreiber muss zuerst einen Admin-Token festlegen.", "Ce serveur n’a pas d’invitations : son propriétaire doit d’abord définir un jeton d’administration.", "Este servidor não tem convites: o dono precisa definir antes um token de administrador.", "Questo server non ha inviti: il proprietario deve prima impostare un token di amministratore.", "このサーバーには招待機能がありません。管理者が先に管理トークンを設定する必要があります。", "此服务器没有邀请功能：所有者需先设置管理员令牌。");
    public static string InviteErrFull => T("The server cannot create more spaces.", "El servidor no puede crear más espacios.", "Der Server kann keine weiteren Bereiche erstellen.", "Le serveur ne peut plus créer d’espaces.", "O servidor não pode criar mais espaços.", "Il server non può creare altri spazi.", "サーバーはこれ以上スペースを作成できません。", "服务器无法再创建空间。");
    public static string InviteErrBusy => T("Too many attempts. Try again in a minute.", "Demasiados intentos. Prueba de nuevo en un minuto.", "Zu viele Versuche. Versuche es in einer Minute erneut.", "Trop de tentatives. Réessayez dans une minute.", "Muitas tentativas. Tente de novo em um minuto.", "Troppi tentativi. Riprova tra un minuto.", "試行回数が多すぎます。1分後にもう一度お試しください。", "尝试次数过多，请一分钟后再试。");
    public static string InviteErrServer => T("The server returned an error.", "El servidor ha devuelto un error.", "Der Server hat einen Fehler zurückgegeben.", "Le serveur a renvoyé une erreur.", "O servidor retornou um erro.", "Il server ha restituito un errore.", "サーバーがエラーを返しました。", "服务器返回了错误。");
    public static string InviteErrNeedAdmin => T("Enter the admin token. The server address is the one of this profile.", "Escribe el token de administrador. La dirección del servidor es la de este perfil.", "Gib den Admin-Token ein. Die Serveradresse ist die dieses Profils.", "Saisissez le jeton d’administration. L’adresse du serveur est celle de ce profil.", "Digite o token de administrador. O endereço do servidor é o deste perfil.", "Inserisci il token di amministratore. L’indirizzo del server è quello di questo profilo.", "管理トークンを入力してください。サーバーのアドレスはこのプロファイルのものです。", "请输入管理员令牌。服务器地址为此配置文件的地址。");
    public static string PeopleButton => T("People on this server…", "Personas de este servidor…", "Personen auf diesem Server …", "Personnes sur ce serveur…", "Pessoas neste servidor…", "Persone su questo server…", "このサーバーの利用者…", "此服务器上的人员…");
    public static string PeopleTitle => T("People on this server", "Personas de este servidor", "Personen auf diesem Server", "Personnes sur ce serveur", "Pessoas neste servidor", "Persone su questo server", "このサーバーの利用者", "此服务器上的人员");
    public static string PeopleHint => T("Each person who joined with an invitation has a private space. Revoking cuts their access at once; their encrypted files stay on the server until you delete them there.", "Cada persona que se unió con una invitación tiene un espacio privado. Revocar le corta el acceso al instante; sus archivos cifrados se quedan en el servidor hasta que los borres allí.", "Jede Person, die per Einladung beigetreten ist, hat einen privaten Bereich. Widerrufen sperrt den Zugang sofort; die verschlüsselten Dateien bleiben auf dem Server, bis du sie dort löschst.", "Chaque personne ayant rejoint avec une invitation a un espace privé. Révoquer coupe son accès immédiatement ; ses fichiers chiffrés restent sur le serveur jusqu’à ce que vous les supprimiez.", "Cada pessoa que entrou com um convite tem um espaço privado. Revogar corta o acesso na hora; os arquivos criptografados ficam no servidor até você apagá-los lá.", "Ogni persona che si è unita con un invito ha uno spazio privato. Revocare taglia subito l’accesso; i suoi file cifrati restano sul server finché non li elimini.", "招待で参加した人には、それぞれ専用スペースがあります。取り消すとすぐにアクセスできなくなります。暗号化されたファイルは、サーバー上で削除するまで残ります。", "通过邀请加入的每个人都有私人空间。撤销会立即切断其访问权限；其加密文件会保留在服务器上，直到你在那里删除。");
    public static string PeopleShow => T("Show people", "Mostrar personas", "Personen anzeigen", "Afficher les personnes", "Mostrar pessoas", "Mostra persone", "利用者を表示", "显示人员");
    public static string PeopleEmpty => T("Nobody has joined with an invitation yet.", "Todavía no se ha unido nadie con una invitación.", "Noch niemand ist per Einladung beigetreten.", "Personne n’a encore rejoint avec une invitation.", "Ninguém entrou com um convite ainda.", "Nessuno si è ancora unito con un invito.", "招待で参加した人はまだいません。", "还没有人通过邀请加入。");
    public static string PeopleUnnamed => T("No name", "Sin nombre", "Ohne Namen", "Sans nom", "Sem nome", "Senza nome", "名前なし", "无名称");
    public static string PeopleJoined => T("Joined {0}", "Se unió el {0}", "Beigetreten am {0}", "A rejoint le {0}", "Entrou em {0}", "Si è unito il {0}", "{0} に参加", "{0} 加入");
    public static string PeopleRevoke => T("Revoke", "Revocar", "Widerrufen", "Révoquer", "Revogar", "Revoca", "取り消す", "撤销");
    public static string PeopleRevokeTitle => T("Revoke access?", "¿Revocar el acceso?", "Zugang widerrufen?", "Révoquer l’accès ?", "Revogar o acesso?", "Revocare l’accesso?", "アクセスを取り消しますか？", "撤销访问权限？");
    public static string PeopleRevokeBody => T("{0} will no longer be able to sync with this server. Their encrypted files stay on the server.", "{0} ya no podrá sincronizar con este servidor. Sus archivos cifrados se quedan en el servidor.", "{0} kann sich nicht mehr mit diesem Server synchronisieren. Die verschlüsselten Dateien bleiben auf dem Server.", "{0} ne pourra plus se synchroniser avec ce serveur. Ses fichiers chiffrés restent sur le serveur.", "{0} não poderá mais sincronizar com este servidor. Os arquivos criptografados ficam no servidor.", "{0} non potrà più sincronizzarsi con questo server. I suoi file cifrati restano sul server.", "{0} はこのサーバーと同期できなくなります。暗号化されたファイルはサーバーに残ります。", "{0} 将无法再与此服务器同步。其加密文件会保留在服务器上。");
    public static string PeopleRevoked => T("Access revoked.", "Acceso revocado.", "Zugang widerrufen.", "Accès révoqué.", "Acesso revogado.", "Accesso revocato.", "アクセスを取り消しました。", "已撤销访问权限。");
    public static string SyncLookCheckbox => T("Sync the look with this profile", "Sincronizar el aspecto con este perfil", "Aussehen mit diesem Profil synchronisieren", "Synchroniser l’apparence avec ce profil", "Sincronizar a aparência com este perfil", "Sincronizza l’aspetto con questo profilo", "このプロファイルで外観を同期する", "通过此配置文件同步外观");
    public static string SyncLookHint => T("Look and colors follow you across devices that use this profile. Language, text size, shortcuts and the dock stay per device.", "El aspecto y los colores te siguen entre los dispositivos que usan este perfil. El idioma, el tamaño del texto, los atajos y el dock siguen siendo de cada dispositivo.", "Aussehen und Farben folgen dir auf allen Geräten mit diesem Profil. Sprache, Textgröße, Tastenkürzel und Dock bleiben pro Gerät.", "L’apparence et les couleurs vous suivent sur les appareils qui utilisent ce profil. La langue, la taille du texte, les raccourcis et le dock restent propres à chaque appareil.", "A aparência e as cores acompanham você nos dispositivos que usam este perfil. Idioma, tamanho do texto, atalhos e dock continuam por dispositivo.", "L’aspetto e i colori ti seguono sui dispositivi che usano questo profilo. Lingua, dimensione del testo, scorciatoie e dock restano per dispositivo.", "外観と色は、このプロファイルを使うデバイス間で引き継がれます。言語、文字サイズ、ショートカット、ドックはデバイスごとのままです。", "外观和颜色会在使用此配置文件的设备间同步。语言、文字大小、快捷键和停靠栏仍按设备分别设置。");
    public static string SyncGuideLink => T("How do I set up my own server?", "¿Cómo monto mi propio servidor?", "Wie richte ich meinen eigenen Server ein?", "Comment installer mon propre serveur ?", "Como configuro meu próprio servidor?", "Come configuro il mio server?", "自分のサーバーの設定方法", "如何搭建自己的服务器？");
    public static string DockCardShadowCheckbox => T("Shadow on the dock cards", "Sombra en las tarjetas del dock", "Schatten auf den Dock-Karten", "Ombre sur les cartes du dock", "Sombra nos cartões do dock", "Ombra sulle schede del dock", "ドックのカードに影をつける", "停靠栏卡片显示阴影");
    public static string DockCardShadowHint => T("Each card casts a soft shadow on the one beside it. Turned off, the cards are flat.", "Cada tarjeta proyecta una sombra suave sobre la de al lado. Si la desactivas, las tarjetas quedan planas.", "Jede Karte wirft einen weichen Schatten auf die Nachbarkarte. Deaktiviert sind die Karten flach.", "Chaque carte projette une ombre douce sur sa voisine. Désactivée, les cartes sont plates.", "Cada cartão projeta uma sombra suave no vizinho. Desativado, os cartões ficam planos.", "Ogni scheda proietta un'ombra morbida su quella accanto. Disattivata, le schede sono piatte.", "各カードが隣のカードに柔らかい影を落とします。オフにするとカードは平らになります。", "每张卡片会在相邻卡片上投下柔和的阴影。关闭后卡片为平面。");

    public static string DockAnimationTitle => T("Dock animations", "Animaciones del dock", "Dock-Animationen", "Animations du dock", "Animações do dock", "Animazioni del dock", "ドックのアニメーション", "停靠栏动画");
    public static string DockAnimationHint => T(
        "How fast the dock's fades and slides run. Windows' own «animation effects» setting still applies: with it off, the dock does not animate whatever you choose here.",
        "Qué tan rápidos son los fundidos y deslizamientos del dock. El ajuste «efectos de animación» de Windows sigue mandando: si está apagado, el dock no se anima elijas lo que elijas aquí.",
        "Wie schnell die Überblendungen und Bewegungen des Docks laufen. Die Windows-Einstellung „Animationseffekte“ gilt weiterhin: Ist sie aus, animiert das Dock unabhängig von dieser Wahl nicht.",
        "La vitesse des fondus et des glissements du dock. Le réglage Windows « effets d'animation » reste prioritaire : désactivé, le dock ne s'anime pas, quel que soit votre choix ici.",
        "A rapidez dos desvanecimentos e deslizamentos do dock. A opção «efeitos de animação» do Windows continua a mandar: se estiver desligada, o dock não anima, escolha o que escolher aqui.",
        "La velocità delle dissolvenze e degli scorrimenti del dock. L'impostazione «effetti di animazione» di Windows ha comunque la precedenza: se è disattivata, il dock non si anima, qualunque cosa scelga qui.",
        "ドックのフェードやスライドの速さです。Windowsの「アニメーション効果」の設定が優先され、オフの場合はここでの選択に関係なくドックは動きません。",
        "停靠栏淡入淡出和滑动的速度。Windows 的“动画效果”设置仍然优先：关闭时，无论此处如何选择，停靠栏都不会播放动画。");
    public static string DockDesignTitle => T("Dock design", "Diseño del dock", "Dock-Design", "Design du dock", "Design do dock", "Design del dock", "ドックのデザイン", "停靠栏样式");
    public static string DockDesignHint => T(
        "The size and shape of the dock's tabs. The ones after Minimal are made for the side edges: on top and bottom they become a row of pills.",
        "El tamaño y la forma de las pestañas del dock. Los que van después de Mínimo son para los bordes laterales: arriba y abajo pasan a ser una fila de píldoras.",
        "Größe und Form der Dock-Tabs. Die Designs nach Minimal sind für die Seitenränder: oben und unten werden sie zu einer Reihe von Pillen.",
        "La taille et la forme des onglets du dock. Ceux qui suivent Minimal sont faits pour les bords latéraux : en haut et en bas, ils deviennent une rangée de pastilles.",
        "O tamanho e o formato das abas do dock. Os que vêm depois de Mínimo são para as bordas laterais: em cima e embaixo viram uma fileira de pílulas.",
        "La dimensione e la forma delle schede del dock. Quelli dopo Minimale sono per i bordi laterali: in alto e in basso diventano una fila di pillole.",
        "ドックのタブの大きさと形です。ミニマルより後のデザインは左右の端向けで、上下の端では横一列の丸いタブになります。",
        "停靠栏标签的大小和形状。极简之后的样式用于左右两侧：在顶部和底部会变成一排胶囊标签。");
    public static string DockDesignClassic => T("Classic", "Clásico", "Klassisch", "Classique", "Clássico", "Classico", "クラシック", "经典");
    public static string DockDesignCompact => T("Compact", "Compacto", "Kompakt", "Compact", "Compacto", "Compatto", "コンパクト", "紧凑");
    public static string DockDesignRound => T("Round", "Redondo", "Rund", "Arrondi", "Arredondado", "Arrotondato", "ラウンド", "圆形");
    public static string DockDesignMinimal => T("Minimal", "Mínimo", "Minimal", "Minimal", "Mínimo", "Minimale", "ミニマル", "极简");
    public static string DockDesignRail => T("Color rail", "Carril de color", "Farbleiste", "Rail de couleur", "Trilho de cor", "Binario di colore", "カラーレール", "色条");
    public static string DockDesignChips => T("Chips", "Fichas", "Chips", "Pastilles", "Fichas", "Gettoni", "チップ", "圆片");
    public static string DockDesignGrid => T("Card grid", "Rejilla de tarjetas", "Kartenraster", "Grille de cartes", "Grade de cartões", "Griglia di schede", "カードグリッド", "卡片网格");
    public static string DockDesignMasonry => T("Masonry", "Mosaico", "Mosaik", "Mosaïque", "Mosaico", "Mosaico", "メーソンリー", "瀑布流");
    public static string DockDesignIndexTabs => T("Index tabs", "Pestañas de índice", "Registerreiter", "Onglets d’index", "Abas de índice", "Linguette di rubrica", "インデックスタブ", "索引标签");
    public static string DockDesignHandle => T("Handle with count", "Asa con contador", "Griff mit Zähler", "Poignée avec compteur", "Alça com contador", "Maniglia con contatore", "件数つきハンドル", "带计数的把手");
    public static string DockPanelTitle => T("Notes", "Notas", "Notizen", "Notes", "Notas", "Note", "メモ", "便签");
    public static string DockDesignBookmarks => T("Bookmarks", "Marcadores", "Lesezeichen", "Marque-pages", "Marcadores", "Segnalibri", "しおり", "书签");
    public static string DockCornersTitle => T("Dock corners", "Esquinas del dock", "Dock-Ecken", "Coins du dock", "Cantos do dock", "Angoli del dock", "ドックの角", "停靠栏圆角");
    public static string DockCornersHint => T(
        "The shape of the dock's cards and button bar, apart from the «square corners» of the whole app.",
        "La forma de las tarjetas y de la barra de botones del dock, aparte de las «esquinas rectas» de toda la app.",
        "Die Form der Dock-Karten und der Tastenleiste, unabhängig von den „eckigen Ecken“ der ganzen App.",
        "La forme des cartes et de la barre de boutons du dock, indépendamment des « coins carrés » de toute l'application.",
        "O formato dos cartões e da barra de botões do dock, à parte dos «cantos retos» de todo o app.",
        "La forma delle schede e della barra dei pulsanti del dock, a prescindere dagli «angoli retti» di tutta l'app.",
        "ドックのカードとボタンバーの形です。アプリ全体の「角を四角にする」設定とは別に選べます。",
        "停靠栏卡片和按钮栏的形状，独立于整个应用的“直角”设置。");
    public static string DockCornersFollowLook => T("Like the rest of the look", "Como el resto del aspecto", "Wie der Rest des Aussehens", "Comme le reste de l'aspect", "Como o resto do visual", "Come il resto dell'aspetto", "全体の外観に合わせる", "与整体外观一致");
    public static string DockCornersSquare => T("Square", "Rectas", "Eckig", "Carrés", "Retos", "Retti", "四角", "直角");
    public static string DockCornersSoft => T("Soft", "Suaves", "Weich", "Doux", "Suaves", "Morbidi", "やわらかく", "柔和");
    public static string DockCornersRound => T("Round", "Redondas", "Rund", "Arrondis", "Arredondados", "Arrotondati", "丸く", "圆润");
    public static string DockAnimationNormal => T("Normal", "Normal", "Normal", "Normal", "Normal", "Normale", "標準", "标准");
    public static string DockAnimationOff => T("Off", "Desactivadas", "Aus", "Désactivées", "Desligadas", "Disattivate", "オフ", "关闭");
    public static string DockAnimationCalm => T("Calm (slower)", "Suaves (más lentas)", "Ruhig (langsamer)", "Douces (plus lentes)", "Calmas (mais lentas)", "Calme (più lente)", "ゆっくり", "舒缓（更慢）");
    public static string DockAnimationQuick => T("Quick", "Rápidas", "Zügig", "Rapides", "Rápidas", "Veloci", "素早く", "快速");
    public static string ShowNotePreviewHint => T("A second line with the start of each note, in the dock tabs and in Manage notes. Turned off, only titles are shown.", "Una segunda línea con el principio de cada nota, en las pestañas del dock y en Gestionar notas. Si la desactivas, solo se ven los títulos.",
        "Eine zweite Zeile mit dem Anfang jeder Notiz, in den Dock-Tabs und in Notizen verwalten. Deaktiviert werden nur Titel angezeigt.",
        "Une deuxième ligne avec le début de chaque note, dans les onglets du dock et dans Gérer les notes. Désactivé, seuls les titres sont affichés.",
        "Uma segunda linha com o início de cada nota, nas abas do dock e em Gerenciar notas. Desativado, apenas os títulos são exibidos.", "Una seconda riga con l'inizio di ogni nota, nelle schede del dock e in Gestisci le note. Se è disattivata, vengono mostrati solo i titoli.", "ドックのタブと「ノートを管理」で、各ノートの冒頭を 2 行目に表示します。オフの場合はタイトルだけが表示されます。", "在程序坞标签页和“管理笔记”中，为每条笔记显示开头文字的第二行。关闭后只显示标题。");
    public static string KeepDockOpenCheckbox => T("Keep dock open", "Mantener el dock abierto",
        "Dock offen halten", "Garder le dock ouvert", "Manter o dock aberto", "Mantieni il dock aperto", "ドックを開いたままにする", "保持程序坞展开");
    public static string KeepDockOpenHint => T("Keeps the dock expanded until you turn this off.", "Mantiene el dock desplegado hasta que desactives esta opción.",
        "Hält das Dock ausgeklappt, bis du diese Option deaktivierst.",
        "Garde le dock déployé jusqu'à ce que vous désactiviez cette option.",
        "Mantém o dock expandido até que você desative esta opção.", "Mantiene il dock espanso finché non lo disattivi.", "オフにするまで、ドックを展開したままにします。", "在您关闭此选项之前，程序坞保持展开。");

    public static string EdgeSectionTitle => T("Screen edge", "Lado de la pantalla",
        "Bildschirmseite", "Bord de l'écran", "Lado da tela", "Bordo dello schermo", "画面の端", "屏幕边缘");
    public static string EdgeSectionHint => T("Which edge the Aldune dock lives on.", "En qué borde vive el dock de Aldune.",
        "An welchem Rand das Aldune-Dock positioniert ist.",
        "Sur quel bord se trouve le dock Aldune.",
        "Em qual borda o dock do Aldune fica posicionado.", "Su quale bordo vive il dock di Aldune.", "Aldune のドックを置く画面の端。", "Aldune 程序坞所在的屏幕边缘。");
    public static string AlignSectionTitle => T("Position along the edge", "Posición a lo largo del borde",
        "Position entlang des Rands", "Position le long du bord", "Posição ao longo da borda", "Posizione lungo il bordo", "端に沿った位置", "沿边缘的位置");
    public static string AlignCenter => T("Centered", "Centrado",
        "Zentriert", "Centré", "Centralizado", "Al centro", "中央", "居中");
    public static string EdgeRight => T("Right", "Derecha",
        "Rechts", "Droite", "Direita", "Destra", "右", "右");
    public static string EdgeLeft => T("Left", "Izquierda",
        "Links", "Gauche", "Esquerda", "Sinistra", "左", "左");
    public static string EdgeTop => T("Top", "Arriba",
        "Oben", "Haut", "Cima", "In alto", "上", "上");
    public static string EdgeBottom => T("Bottom", "Abajo",
        "Unten", "Bas", "Baixo", "In basso", "下", "下");

    public static string RememberPositionsCheckbox => T("Remember note positions", "Recordar la posición de las notas",
        "Notizpositionen merken", "Mémoriser les positions des notes", "Lembrar a posição das notas", "Ricorda le posizioni delle note", "ノートの位置を記憶する", "记住笔记位置");
    public static string RememberPositionsHint => T("A note reopens where you left it on the desktop, like a real sticky note. Off, it opens next to the dock.", "Una nota se abre donde la dejaste en el escritorio, como un post-it de verdad. Apagado, se abre junto al dock.",
        "Eine Notiz öffnet sich dort, wo du sie auf dem Desktop gelassen hast, wie ein echter Haftzettel. Ausgeschaltet öffnet sie sich neben dem Dock.",
        "Une note se rouvre là où vous l'avez laissée sur le bureau, comme un vrai Post-it. Désactivé, elle s'ouvre près du dock.",
        "A nota reabre onde você a deixou na área de trabalho, como um post-it de verdade. Desligado, ela abre junto ao dock.", "Una nota si riapre dove l'hai lasciata sul desktop, come un vero foglietto adesivo. Se è disattivato, si apre accanto al dock.", "本物の付箋のように、ノートはデスクトップで最後に置いた場所に再び開きます。オフの場合は、ドックの横に開きます。", "笔记会像真正的便利贴一样，在桌面上您放置的位置重新打开。关闭后，则在程序坞旁边打开。");
    public static string RememberSizesCheckbox => T("Remember note sizes", "Recordar el tamaño de las notas",
        "Notizgrößen merken", "Mémoriser la taille des notes", "Lembrar o tamanho das notas", "Ricorda le dimensioni delle note", "ノートのサイズを記憶する", "记住笔记大小");
    public static string RestoreAllPlacementsButton => T("Restore size and position of all notes", "Restaurar tamaño y posición de todas las notas", "Größe und Position aller Notizen zurücksetzen", "Rétablir la taille et la position de toutes les notes", "Restaurar tamanho e posição de todas as notas", "Ripristina dimensione e posizione di tutte le note", "すべてのノートのサイズと位置を元に戻す", "恢复所有便笺的大小和位置");
    public static string RestoreAllPlacementsShort => T("Reposition notes", "Recolocar notas", "Notizen neu anordnen", "Replacer les notes", "Reposicionar notas", "Riposiziona note", "ノートを再配置", "重置便笺位置");
    public static string RestoreAllPlacementsHint => T("Every note goes back to the standard size and the default place, including the ones open now. The text of your notes is not touched.", "Todas las notas vuelven al tamaño estándar y al sitio por defecto, también las que están abiertas ahora. El texto de tus notas no se toca.", "Alle Notizen kehren zur Standardgröße und zum Standardplatz zurück, auch die gerade geöffneten. Der Text deiner Notizen bleibt unverändert.", "Toutes les notes reprennent la taille standard et l'emplacement par défaut, y compris celles qui sont ouvertes. Le texte de vos notes n'est pas modifié.", "Todas as notas voltam ao tamanho padrão e ao lugar padrão, inclusive as que estão abertas agora. O texto das suas notas não é alterado.", "Tutte le note tornano alla dimensione standard e al posto predefinito, comprese quelle aperte ora. Il testo delle note non viene toccato.", "すべてのノートが標準のサイズと既定の位置に戻ります（いま開いているものも含む）。ノートの文章は変更されません。", "所有便笺将恢复为标准大小和默认位置，包括当前已打开的便笺。便笺的文字不会改变。");
    public static string RestoreAllPlacementsConfirm => T("Restore the size and position of all notes? Open notes are moved too.", "¿Restaurar el tamaño y la posición de todas las notas? Las abiertas también se mueven.", "Größe und Position aller Notizen zurücksetzen? Geöffnete Notizen werden ebenfalls verschoben.", "Rétablir la taille et la position de toutes les notes ? Les notes ouvertes sont déplacées aussi.", "Restaurar o tamanho e a posição de todas as notas? As abertas também são movidas.", "Ripristinare dimensione e posizione di tutte le note? Anche quelle aperte vengono spostate.", "すべてのノートのサイズと位置を元に戻しますか？開いているノートも移動します。", "要恢复所有便笺的大小和位置吗？已打开的便笺也会被移动。");
    public static string RememberSizesHint => T("A note reopens with the size you gave it. Off, it opens at the standard size and grows with its text.", "Una nota se abre con el tamaño que le diste. Apagado, se abre con el tamaño estándar y crece con su texto.",
        "Eine Notiz öffnet sich in der Größe, die du ihr gegeben hast. Ausgeschaltet öffnet sie sich in der Standardgröße und wächst mit ihrem Text.",
        "Une note se rouvre à la taille que vous lui avez donnée. Désactivé, elle s'ouvre à la taille standard et grandit avec son texte.",
        "A nota reabre com o tamanho que você deu. Desligado, ela abre no tamanho padrão e cresce com o texto.", "Una nota si riapre con la dimensione che le hai dato. Se è disattivato, si apre con la dimensione standard e cresce con il testo.", "ノートは指定したサイズで再び開きます。オフの場合は標準サイズで開き、テキストに合わせて大きくなります。", "笔记会以您设定的大小重新打开。关闭后，以标准大小打开，并随文字增长。");
    public static string LargeCheckboxesCheckbox => T("Larger task checkboxes", "Casillas de tarea más grandes",
        "Größere Aufgabenkästchen",
        "Cases de tâche plus grandes",
        "Caixas de tarefa maiores", "Caselle delle attività più grandi", "タスクのチェックボックスを大きくする", "更大的任务复选框");
    public static string LargeCheckboxesHint => T("Makes the boxes and their click area bigger, so they are easier to hit.", "Agranda las casillas y su zona de clic para acertarlas con más facilidad.",
        "Vergrößert die Kästchen und ihren Klickbereich, damit sie leichter zu treffen sind.",
        "Agrandit les cases et leur zone de clic pour les atteindre plus facilement.",
        "Aumenta as caixas e a área de clique, para acertá-las com mais facilidade.", "Ingrandisce le caselle e la loro area di clic, così sono più facili da colpire.", "ボックスとクリック範囲を大きくして、押しやすくします。", "放大复选框及其点击区域，更容易点中。");
    public static string NoteFontLabel => T("Note font", "Fuente de las notas", "Notizschrift", "Police des notes", "Fonte das notas", "Carattere delle note", "ノートのフォント", "便笺字体");
    public static string NoteFontSystem => T("System (default)", "Sistema (por defecto)", "System (Standard)", "Système (par défaut)", "Sistema (padrão)", "Sistema (predefinito)", "システム(既定)", "系统(默认)");
    public static string NoteFontSerif => T("Serif", "Con serifa", "Serif", "Avec empattement", "Com serifa", "Con grazie", "セリフ体", "衬线体");
    public static string NoteFontEasy => T("Easy to read", "Fácil de leer", "Leicht lesbar", "Facile à lire", "Fácil de ler", "Facile da leggere", "読みやすい書体", "易读字体");
    public static string NoteFontMono => T("Monospace", "Monoespaciada", "Monospace", "Chasse fixe", "Monoespaçada", "Spaziatura fissa", "等幅", "等宽字体");
    public static string NoteFontInstalledButton => T("Installed fonts…", "Fuentes instaladas…", "Installierte Schriften…", "Polices installées…", "Fontes instaladas…", "Caratteri installati…", "インストール済みのフォント…", "已安装的字体…");
    public static string NoteFontImportButton => T("Import a font…", "Importar una fuente…", "Schrift importieren…", "Importer une police…", "Importar uma fonte…", "Importa un carattere…", "フォントを読み込む…", "导入字体…");
    public static string NoteFontRemoveButton => T("Remove the imported font", "Quitar la fuente importada", "Importierte Schrift entfernen", "Retirer la police importée", "Remover a fonte importada", "Rimuovi il carattere importato", "読み込んだフォントを削除", "移除导入的字体");
    public static string NoteFontHint => T("Only the text of the notes changes, not the app's menus. The looks with their own font (terminal, XP, notebooks) keep it. The choice stays on this device and is not synced. Free fonts: download a .ttf or .otf (for example from Google Fonts) and import it.", "Solo cambia el texto de las notas, no los menús de la app. Los aspectos con fuente propia (terminal, XP, cuadernos) la conservan. La elección se queda en este equipo y no se sincroniza. Fuentes gratis: descarga un .ttf o .otf (por ejemplo de Google Fonts) e impórtalo.", "Nur der Text der Notizen ändert sich, nicht die Menüs der App. Designs mit eigener Schrift (Terminal, XP, Notizbücher) behalten sie. Die Wahl bleibt auf diesem Gerät und wird nicht synchronisiert. Kostenlose Schriften: eine .ttf- oder .otf-Datei laden (zum Beispiel von Google Fonts) und importieren.", "Seul le texte des notes change, pas les menus de l'application. Les styles avec leur propre police (terminal, XP, carnets) la gardent. Le choix reste sur cet appareil et n'est pas synchronisé. Polices gratuites : téléchargez un .ttf ou .otf (par exemple sur Google Fonts) et importez-le.", "Só muda o texto das notas, não os menus do app. Os aspectos com fonte própria (terminal, XP, cadernos) a mantêm. A escolha fica neste dispositivo e não é sincronizada. Fontes grátis: baixe um .ttf ou .otf (por exemplo do Google Fonts) e importe.", "Cambia solo il testo delle note, non i menu dell'app. Gli aspetti con un carattere proprio (terminale, XP, quaderni) lo mantengono. La scelta resta su questo dispositivo e non viene sincronizzata. Caratteri gratuiti: scarica un .ttf o .otf (per esempio da Google Fonts) e importalo.", "変わるのはノートの文字だけで、アプリのメニューは変わりません。独自のフォントを持つスタイル(ターミナル、XP、ノート)はそれを保ちます。この設定はこの端末だけのもので、同期されません。無料フォント:.ttf または .otf をダウンロード(Google Fonts など)して読み込んでください。", "只改变便笺的文字,不改变应用的菜单。自带字体的外观(终端、XP、笔记本)会保留其字体。该设置仅保存在此设备上,不会同步。免费字体:下载 .ttf 或 .otf 文件(例如来自 Google Fonts)后导入。");
    public static string NoteFontRejectedExtension => T("Choose a .ttf or .otf file.", "Elige un archivo .ttf o .otf.", "Wähle eine .ttf- oder .otf-Datei.", "Choisissez un fichier .ttf ou .otf.", "Escolha um arquivo .ttf ou .otf.", "Scegli un file .ttf o .otf.", ".ttf または .otf ファイルを選んでください。", "请选择 .ttf 或 .otf 文件。");
    public static string NoteFontRejectedTooLarge => T("That font file is larger than 10 MB.", "Ese archivo de fuente pesa más de 10 MB.", "Diese Schriftdatei ist größer als 10 MB.", "Ce fichier de police dépasse 10 Mo.", "Esse arquivo de fonte tem mais de 10 MB.", "Quel file di carattere supera i 10 MB.", "このフォントファイルは 10 MB を超えています。", "该字体文件超过 10 MB。");
    public static string NoteFontRejectedInvalid => T("That file is not a font Aldune can use.", "Ese archivo no es una fuente que Aldune pueda usar.", "Diese Datei ist keine Schrift, die Aldune verwenden kann.", "Ce fichier n'est pas une police utilisable par Aldune.", "Esse arquivo não é uma fonte que o Aldune possa usar.", "Quel file non è un carattere utilizzabile da Aldune.", "このファイルは Aldune で使えるフォントではありません。", "该文件不是 Aldune 可以使用的字体。");
    public static string NoteFontLookNotice => T("The look in use has its own font, so this choice is not shown now. It applies with the other looks.", "El aspecto actual tiene su propia fuente, así que esta elección no se ve ahora. Se aplica con los demás aspectos.",
        "Das aktuelle Design hat eine eigene Schrift, daher ist diese Auswahl jetzt nicht zu sehen. Sie gilt bei den anderen Designs.",
        "L'apparence actuelle a sa propre police, ce choix n'est donc pas visible pour l'instant. Il s'applique avec les autres apparences.",
        "O visual atual tem a sua própria fonte, então esta escolha não aparece agora. Ela vale para os outros visuais.", "L'aspetto in uso ha un carattere proprio, quindi questa scelta ora non si vede. Vale per gli altri aspetti.", "現在のデザインは独自のフォントを使うため、この選択は今は反映されません。ほかのデザインでは適用されます。", "当前外观使用自带字体，所以现在看不到这项选择。使用其他外观时会生效。");
    public static string NoteFontPickerTitle => T("Installed fonts", "Fuentes instaladas", "Installierte Schriften", "Polices installées", "Fontes instaladas", "Caratteri installati", "インストール済みのフォント", "已安装的字体");
    public static string NoteFontPickerSearch => T("Search fonts", "Buscar fuentes", "Schriften suchen", "Rechercher une police", "Buscar fontes", "Cerca caratteri", "フォントを検索", "搜索字体");
    public static string NoteFontInstalledItem(string name) => string.Format(T("Installed: {0}", "Instalada: {0}", "Installiert: {0}", "Installée : {0}", "Instalada: {0}", "Installato: {0}", "インストール済み:{0}", "已安装:{0}"), name);
    public static string NoteFontImportedItem(string name) => string.Format(T("Imported: {0}", "Importada: {0}", "Importiert: {0}", "Importée : {0}", "Importada: {0}", "Importato: {0}", "読み込み済み:{0}", "已导入:{0}"), name);
    public static string SpellCheckCheckbox => T("Check spelling", "Revisar la ortografía", "Rechtschreibung prüfen", "Vérifier l'orthographe", "Verificar a ortografia", "Controlla l'ortografia", "スペルチェック", "检查拼写");
    public static string SpellCheckHint => T("Underlines misspelled words in red with Windows' own dictionaries, in the language of the app. It only marks them: it never changes your text.",
        "Subraya en rojo las palabras mal escritas con los diccionarios de Windows, en el idioma de la app. Solo las marca: nunca cambia tu texto.",
        "Unterstreicht falsch geschriebene Wörter rot mit den Wörterbüchern von Windows, in der Sprache der App. Es markiert sie nur: Dein Text wird nie verändert.",
        "Souligne en rouge les mots mal orthographiés avec les dictionnaires de Windows, dans la langue de l'application. Il se contente de les signaler : votre texte n'est jamais modifié.",
        "Sublinha em vermelho as palavras com erro usando os dicionários do Windows, no idioma do app. Só as marca: nunca altera o seu texto.",
        "Sottolinea in rosso le parole errate con i dizionari di Windows, nella lingua dell'app. Le segnala soltanto: non modifica mai il testo.",
        "Windows の辞書を使い、アプリの言語で、綴りの誤りを赤い下線で示します。示すだけで、テキストは変更されません。",
        "使用 Windows 自带词典，按应用语言用红色波浪线标出拼写错误的词。只做标记，不会改动你的文本。");
    public static string LiveMarkdownCheckbox => T("Show Markdown formatting as you type", "Mostrar el formato Markdown al escribir",
        "Markdown-Formatierung beim Tippen anzeigen",
        "Afficher la mise en forme Markdown pendant la saisie",
        "Mostrar a formatação Markdown ao escrever", "Mostra la formattazione Markdown mentre scrivi", "入力中に Markdown の書式を表示する", "输入时显示 Markdown 格式");
    public static string LiveMarkdownHint => T("Bold, italic, headings, code and links are drawn in the note while you write. The characters stay in the text, only dimmed, and the note itself is not changed.", "La negrita, la cursiva, los títulos, el código y los enlaces se dibujan en la nota mientras escribes. Los signos siguen en el texto, solo atenuados, y la nota no se modifica.",
        "Fett, kursiv, Überschriften, Code und Links werden beim Schreiben in der Notiz dargestellt. Die Zeichen bleiben im Text, nur abgeblendet, und die Notiz selbst wird nicht verändert.",
        "Le gras, l'italique, les titres, le code et les liens s'affichent dans la note pendant que vous écrivez. Les caractères restent dans le texte, simplement atténués, et la note elle-même n'est pas modifiée.",
        "Negrito, itálico, títulos, código e links aparecem desenhados na nota enquanto você escreve. Os caracteres continuam no texto, apenas atenuados, e a nota em si não é alterada.", "Grassetto, corsivo, titoli, codice e link vengono disegnati nella nota mentre scrivi. I caratteri restano nel testo, solo attenuati, e la nota in sé non viene modificata.", "太字、斜体、見出し、コード、リンクを入力中にメモ上で表示します。記号はテキストに残り、薄く表示されるだけで、メモ自体は変更されません。", "书写时在便笺中绘制粗体、斜体、标题、代码和链接。符号仍保留在文本中，只是变淡，便笺内容本身不会被修改。");
    public static string MoveCompletedTasksCheckbox => T("Move checked tasks to the end of the list", "Mover las tareas hechas al final de la lista",
        "Erledigte Aufgaben ans Ende der Liste verschieben",
        "Déplacer les tâches cochées en bas de la liste",
        "Mover tarefas concluídas para o final da lista", "Sposta le attività completate in fondo all'elenco", "チェックしたタスクをリストの末尾に移動", "将已勾选的任务移到列表末尾");
    public static string MoveCompletedTasksHint => T("What's left stays together at the top, like a shopping list. Unchecking one moves it back up.", "Lo pendiente queda junto arriba, como en una lista de la compra. Al desmarcar una, vuelve a subir.",
        "Das Ausstehende bleibt zusammen oben, wie bei einer Einkaufsliste. Wenn du eine Aufgabe abbrichst, kommt sie wieder nach oben.",
        "Ce qui reste à faire reste groupé en haut, comme une liste de courses. Décocher une tâche la fait remonter.",
        "O que falta fica agrupado no topo, como uma lista de compras. Desmarcar uma tarefa a move de volta para cima.", "Quello che resta rimane unito in alto, come una lista della spesa. Se ne deselezioni una, torna su.", "残りのタスクが買い物リストのように上にまとまります。チェックを外すと上に戻ります。", "剩下的任务会像购物清单一样集中在顶部。取消勾选后会移回上面。");
    public static string AutoHideCompletedTasksCheckbox => T("Delete completed tasks automatically", "Borrar automáticamente las tareas completadas",
        "Erledigte Aufgaben automatisch löschen",
        "Supprimer automatiquement les tâches terminées",
        "Excluir tarefas concluídas automaticamente", "Elimina automaticamente le attività completate", "完了したタスクを自動的に削除", "自动删除已完成的任务");
    public static string TaskPolicyOverrides(int count) => count == 1
        ? T("1 of your notes has its own choice for done tasks (in the note's ⋯ menu) and ignores the two switches above.",
        "1 de tus notas tiene su propia opción para las tareas hechas (en el menú ⋯ de la nota) y no sigue los dos interruptores de arriba.",
        "1 deiner Notizen hat eine eigene Einstellung für erledigte Aufgaben (im ⋯-Menü der Notiz) und ignoriert die beiden Schalter oben.",
        "1 de vos notes a son propre choix pour les tâches faites (dans le menu ⋯ de la note) et ignore les deux interrupteurs ci-dessus.",
        "1 das suas notas tem uma escolha própria para as tarefas concluídas (no menu ⋯ da nota) e ignora os dois interruptores acima.",
        "1 delle tue note ha una scelta propria per le attività completate (nel menu ⋯ della nota) e ignora i due interruttori qui sopra.",
        "1 件のノートは完了したタスクについて独自の設定（ノートの ⋯ メニュー）を持ち、上の2つのスイッチに従いません。",
        "有 1 条笔记对已完成任务有自己的设置（笔记的 ⋯ 菜单），不受上面两个开关影响。")
        : T($"{count} of your notes have their own choice for done tasks (in the note's ⋯ menu) and ignore the two switches above.",
        $"{count} de tus notas tienen su propia opción para las tareas hechas (en el menú ⋯ de la nota) y no siguen los dos interruptores de arriba.",
        $"{count} deiner Notizen haben eine eigene Einstellung für erledigte Aufgaben (im ⋯-Menü der Notiz) und ignorieren die beiden Schalter oben.",
        $"{count} de vos notes ont leur propre choix pour les tâches faites (dans le menu ⋯ de la note) et ignorent les deux interrupteurs ci-dessus.",
        $"{count} das suas notas têm uma escolha própria para as tarefas concluídas (no menu ⋯ da nota) e ignoram os dois interruptores acima.",
        $"{count} delle tue note hanno una scelta propria per le attività completate (nel menu ⋯ della nota) e ignorano i due interruttori qui sopra.",
        $"{count} 件のノートは完了したタスクについて独自の設定（ノートの ⋯ メニュー）を持ち、上の2つのスイッチに従いません。",
        $"有 {count} 条笔记对已完成任务有自己的设置（笔记的 ⋯ 菜单），不受上面两个开关影响。");
    public static string TaskDeleteSyncs => T("Sync is on: removing done tasks also removes them from your other devices, because the edit syncs like any other. A note can opt out in its ⋯ menu.",
        "La sincronización está activa: quitar las tareas hechas también las quita de tus otros dispositivos, porque el cambio se sincroniza como cualquier edición. Una nota puede excluirse en su menú ⋯.",
        "Die Synchronisierung ist aktiv: Das Entfernen erledigter Aufgaben entfernt sie auch auf deinen anderen Geräten, da die Änderung wie jede Bearbeitung synchronisiert wird. Eine Notiz kann das im ⋯-Menü ausschließen.",
        "La synchronisation est activée : supprimer les tâches faites les supprime aussi de vos autres appareils, car la modification se synchronise comme toute autre. Une note peut s'exclure dans son menu ⋯.",
        "A sincronização está ativa: remover as tarefas concluídas também as remove dos seus outros dispositivos, porque a alteração é sincronizada como qualquer edição. Uma nota pode ficar de fora no menu ⋯.",
        "La sincronizzazione è attiva: rimuovere le attività completate le rimuove anche dagli altri dispositivi, perché la modifica si sincronizza come qualsiasi altra. Una nota può escludersi dal menu ⋯.",
        "同期がオンです：完了したタスクを削除すると、他のデバイスからも削除されます（他の編集と同じく同期されます）。ノートは ⋯ メニューで対象外にできます。",
        "同步已开启：删除已完成任务也会从您的其他设备中删除，因为该更改会像其他编辑一样同步。笔记可在其 ⋯ 菜单中选择不参与。");
    /// <summary>Asked when «delete done tasks automatically» is turned on while sync is on: says who else loses the tasks and what protects a shared list.</summary>
    public static string TaskAutoDeleteConfirm => T(
        "Turn on automatic deletion of done tasks?\n\nSync is on, so the tasks removed here are also removed on your other devices and for anyone you share a note with. For a shared list (shopping, a team), open the note's ⋯ menu and choose «Done tasks: stay in place»: that choice is saved in the note and applies the same way to everyone who has it, whatever their own settings say.\n\nThe removed text stays in this note's version history.",
        "¿Activar el borrado automático de tareas hechas?\n\nLa sincronización está activa, así que las tareas que se quiten aquí también se quitan en tus otros dispositivos y para quien comparta la nota contigo. En una lista compartida (la compra, un equipo) abre el menú ⋯ de la nota y elige «Tareas hechas: se quedan»: esa elección se guarda en la nota y vale igual para todas las personas que la tienen, digan lo que digan sus ajustes.\n\nEl texto borrado queda en el historial de versiones de esta nota.",
        "Automatisches Löschen erledigter Aufgaben aktivieren?\n\nDie Synchronisierung ist aktiv: Hier entfernte Aufgaben werden auch auf deinen anderen Geräten und für alle entfernt, mit denen du die Notiz teilst. Öffne bei einer geteilten Liste (Einkauf, Team) das ⋯-Menü der Notiz und wähle «Erledigte Aufgaben: bleiben an Ort und Stelle»: Diese Wahl wird in der Notiz gespeichert und gilt für alle gleich, die sie haben, egal was ihre eigenen Einstellungen sagen.\n\nDer entfernte Text bleibt im Versionsverlauf dieser Notiz.",
        "Activer la suppression automatique des tâches faites ?\n\nLa synchronisation est activée : les tâches supprimées ici le sont aussi sur vos autres appareils et pour toute personne avec qui vous partagez la note. Pour une liste partagée (courses, équipe), ouvrez le menu ⋯ de la note et choisissez « Tâches faites : elles restent en place » : ce choix est enregistré dans la note et s'applique de la même façon à toutes les personnes qui l'ont, quels que soient leurs réglages.\n\nLe texte supprimé reste dans l'historique des versions de cette note.",
        "Ativar a remoção automática das tarefas concluídas?\n\nA sincronização está ativa, então as tarefas removidas aqui também são removidas nos seus outros dispositivos e para quem compartilha a nota com você. Em uma lista compartilhada (compras, equipe), abra o menu ⋯ da nota e escolha «Tarefas concluídas: ficam no lugar»: essa escolha é salva na nota e vale igualmente para todas as pessoas que a têm, independentemente das configurações de cada uma.\n\nO texto removido continua no histórico de versões desta nota.",
        "Attivare l'eliminazione automatica delle attività completate?\n\nLa sincronizzazione è attiva: le attività rimosse qui vengono rimosse anche sugli altri dispositivi e per chiunque condivida la nota con te. In una lista condivisa (spesa, team) apri il menu ⋯ della nota e scegli «Attività completate: restano al loro posto»: questa scelta viene salvata nella nota e vale allo stesso modo per tutte le persone che la hanno, qualunque siano le loro impostazioni.\n\nIl testo rimosso resta nella cronologia delle versioni di questa nota.",
        "完了したタスクの自動削除をオンにしますか？\n\n同期がオンのため、ここで削除したタスクは、他のデバイスや、ノートを共有している人にも反映されます。共有リスト（買い物、チームなど）では、ノートの ⋯ メニューで「完了したタスク：そのまま残す」を選んでください。この選択はノートに保存され、各自の設定に関係なく、そのノートを持つ全員に同じように適用されます。\n\n削除されたテキストは、このノートのバージョン履歴に残ります。",
        "要开启已完成任务的自动删除吗？\n\n同步已开启，因此在此处删除的任务也会在您的其他设备上以及与您共享该笔记的人那里被删除。对于共享列表（购物、团队），请打开笔记的 ⋯ 菜单并选择“已完成任务：保持原位”：该选择会保存在笔记中，并对所有拥有该笔记的人同样生效，无论他们自己的设置如何。\n\n被删除的文本会保留在这条笔记的版本历史中。");
    public static string AutoHideCompletedTasksHint => T("A checked task stays for a while so you can still see it, then its line is removed from the note for good.", "Una tarea marcada se queda un tiempo por si quieres verla, y después su línea se borra de la nota para siempre.",
        "Eine erledigte Aufgabe bleibt eine Weile sichtbar, dann wird ihre Zeile endgültig aus der Notiz entfernt.",
        "Une tâche cochée reste visible un moment pour que vous puissiez encore la voir, puis sa ligne est supprimée définitivement de la note.",
        "Uma tarefa marcada fica visível por um tempo para que você ainda possa vê-la, e depois sua linha é removida permanentemente da nota.", "Un'attività completata resta per un po' così puoi ancora vederla, poi la sua riga viene rimossa definitivamente dalla nota.", "チェックしたタスクはしばらく表示されたままになり、その後その行がノートから完全に削除されます。", "已勾选的任务会保留一段时间，方便您查看，之后其所在行会从笔记中永久删除。");
    public static string AutoHideCompletedTasksDelayLabel => T("After:", "Después de:",
        "Danach:", "Après :", "Depois de:", "Dopo:", "経過時間:", "经过：");
    public static string TaskDelayMinutesUnit => T("minutes", "minutos",
        "Minuten", "minutes", "minutos", "minuti", "分", "分钟");
    public static string TaskDelayHoursUnit => T("hours", "horas",
        "Stunden", "heures", "horas", "ore", "時間", "小时");
    public static string TaskDelayDaysUnit => T("days", "días",
        "Tage", "jours", "dias", "giorni", "日", "天");
    public static string TaskDelayWeeksUnit => T("weeks", "semanas",
        "Wochen", "semaines", "semanas", "settimane", "週間", "周");

    public static string TrashRetentionTitle => T("Trash", "Papelera",
        "Papierkorb", "Corbeille", "Lixeira", "Cestino", "ごみ箱", "回收站");
    public static string TrashRetentionHint => T("A trashed note is deleted for good after this many days.", "Una nota en la papelera se borra para siempre pasados estos días.",
        "Eine Notiz im Papierkorb wird nach dieser Anzahl von Tagen endgültig gelöscht.",
        "Une note dans la corbeille est supprimée définitivement après ce nombre de jours.",
        "Uma nota na lixeira é excluída permanentemente após esses dias.", "Una nota nel cestino viene eliminata definitivamente dopo questo numero di giorni.", "ごみ箱に入れたノートは、この日数が過ぎると完全に削除されます。", "放入回收站的笔记会在这么多天后被永久删除。");
    public static string TrashRetentionDaysUnit => T("days", "días",
        "Tage", "jours", "dias", "giorni", "日", "天");

    public static string SyncSectionTitle => T("Sync between devices", "Sincronización entre dispositivos",
        "Geräteübergreifende Synchronisierung",
        "Synchronisation entre appareils",
        "Sincronização entre dispositivos", "Sincronizzazione tra dispositivi", "デバイス間の同期", "设备间同步");
    public static string SyncSectionHint => T(
        "Notes stay encrypted. Use a shared folder, your own Aldune server, or WebDAV.",
        "Las notas permanecen cifradas. Usa una carpeta compartida o tu propio servidor de sincronización de Aldune.",
        "Notizen bleiben verschlüsselt. Verwende einen freigegebenen Ordner, deinen eigenen Aldune-Server oder WebDAV.",
        "Les notes restent chiffrées. Utilisez un dossier partagé, votre propre serveur Aldune ou WebDAV.",
        "As notas permanecem criptografadas. Use uma pasta compartilhada, seu próprio servidor Aldune ou WebDAV.", "Le note restano cifrate. Usa una cartella condivisa, un tuo server Aldune o WebDAV.", "ノートは暗号化されたままです。共有フォルダー、自前の Aldune サーバー、または WebDAV を使えます。", "笔记始终保持加密。可使用共享文件夹、您自己的 Aldune 服务器或 WebDAV。");
    public static string SyncEnabledCheckbox => T("Sync this profile (turn this on in every profile you want synced; they all sync together)", "Sincronizar este perfil (actívalo en cada perfil que quieras sincronizar; se sincronizan todos a la vez)", "Dieses Profil synchronisieren (in jedem gewünschten Profil aktivieren; alle laufen gemeinsam)", "Synchroniser ce profil (à activer dans chaque profil voulu ; ils se synchronisent tous ensemble)", "Sincronizar este perfil (ative em cada perfil que quiser sincronizar; todos sincronizam juntos)", "Sincronizza questo profilo (attivalo in ogni profilo che vuoi sincronizzare; si sincronizzano tutti insieme)", "このプロファイルを同期する（同期したい各プロファイルでオンにしてください。オンのものはすべて一緒に同期されます）", "同步此配置文件（请在每个要同步的配置文件中开启；开启的将一起同步）");
    public static string SyncSecurityNote => T("Your notes are encrypted on this device before they leave it. The server or folder only keeps encrypted files and cannot read them.",
        "Tus notas se cifran en este dispositivo antes de salir de él. El servidor o la carpeta solo guarda archivos cifrados y no puede leerlos.",
        "Deine Notizen werden auf diesem Gerät verschlüsselt, bevor sie es verlassen. Server oder Ordner speichern nur verschlüsselte Dateien und können sie nicht lesen.",
        "Vos notes sont chiffrées sur cet appareil avant d’en sortir. Le serveur ou le dossier ne garde que des fichiers chiffrés et ne peut pas les lire.",
        "Suas notas são criptografadas neste dispositivo antes de sair dele. O servidor ou a pasta guarda apenas arquivos criptografados e não consegue lê-los.",
        "Le tue note vengono cifrate su questo dispositivo prima di lasciarlo. Il server o la cartella conserva solo file cifrati e non può leggerli.",
        "ノートはこのデバイスを出る前に暗号化されます。サーバーやフォルダーには暗号化されたファイルだけが保存され、中身は読めません。",
        "笔记在离开此设备之前就已加密。服务器或文件夹只保存加密文件，无法读取其内容。");
    public static string SyncFolderOption => T("Shared folder / NAS", "Carpeta compartida / NAS",
        "Freigegebener Ordner / NAS", "Dossier partagé / NAS", "Pasta compartilhada / NAS", "Cartella condivisa / NAS", "共有フォルダー / NAS", "共享文件夹 / NAS");
    public static string SyncServerOption => T("Self-hosted server", "Servidor propio",
        "Eigener Server", "Serveur auto-hébergé", "Servidor próprio", "Server autogestito", "セルフホストのサーバー", "自托管服务器");
    public static string SyncWebDavOption => T("WebDAV / Nextcloud", "WebDAV / Nextcloud",
        "WebDAV / Nextcloud", "WebDAV / Nextcloud", "WebDAV / Nextcloud", "WebDAV / Nextcloud", "WebDAV / Nextcloud", "WebDAV / Nextcloud");
    public static string SyncFolderLabel => T("Folder:", "Carpeta:",
        "Ordner:", "Dossier :", "Pasta:", "Cartella:", "フォルダー:", "文件夹：");
    public static string SyncServerUrlLabel => T("Server URL:", "URL del servidor:",
        "Server-URL:", "URL du serveur :", "URL do servidor:", "URL del server:", "サーバーの URL:", "服务器 URL：");
    public static string SyncServerTokenLabel => T("Access token:", "Token de acceso:",
        "Zugriffstoken:", "Jeton d'accès :", "Token de acesso:", "Token di accesso:", "アクセストークン:", "访问令牌：");
    public static string SyncWebDavUsernameLabel => T("Username:", "Usuario:",
        "Benutzername:", "Nom d'utilisateur :", "Usuário:", "Nome utente:", "ユーザー名:", "用户名：");
    public static string SyncWebDavPasswordLabel => T("Password:", "Contraseña:",
        "Passwort:", "Mot de passe :", "Senha:", "Password:", "パスワード:", "密码：");
    public static string SyncWebDavHint => T(
        "Use an app password when your provider supports it. Aldune stores it protected on this device.",
        "Usa una contraseña de aplicación si tu proveedor la admite. Aldune la protege en este dispositivo.",
        "Verwende ein App-Passwort, wenn dein Anbieter es unterstützt. Aldune speichert es geschützt auf diesem Gerät.",
        "Utilisez un mot de passe d'application si votre fournisseur le permet. Aldune le stocke de façon sécurisée sur cet appareil.",
        "Use uma senha de aplicativo se seu provedor suportar. Aldune a armazena protegida neste dispositivo.", "Usa una password per le app quando il tuo provider la supporta. Aldune la memorizza protetta su questo dispositivo.", "プロバイダーが対応している場合は、アプリ パスワードを使ってください。Aldune はこのデバイス上で保護して保存します。", "如果您的服务商支持，请使用应用专用密码。Aldune 会在此设备上以受保护的方式存储它。");
    public static string SyncBrowseButton => T("Browse…", "Examinar…",
        "Durchsuchen…", "Parcourir…", "Procurar…", "Sfoglia…", "参照…", "浏览…");
    public static string SyncCodeLabel => T("Device sync code:", "Código de sincronización:",
        "Geräte-Sync-Code:", "Code de synchronisation :", "Código de sincronização:", "Codice di sincronizzazione del dispositivo:", "デバイスの同期コード:", "设备同步码：");
    public static string SyncGenerateCodeButton => T("Generate / copy", "Generar / copiar",
        "Generieren / kopieren", "Générer / copier", "Gerar / copiar", "Genera / copia", "生成 / コピー", "生成 / 复制");
    public static string SyncShareProfileButton => T("Share profile", "Compartir perfil",
        "Profil teilen", "Partager le profil", "Compartilhar perfil", "Condividi profilo", "プロファイルを共有", "分享配置");
    public static string SyncShowQrButton => T("Show QR", "Mostrar QR", "QR anzeigen", "Afficher le QR", "Mostrar QR", "Mostra QR", "QR を表示", "显示二维码");
    public static string QrWindowTitle => T("Profile QR", "QR del perfil", "Profil-QR", "QR du profil", "QR do perfil", "QR del profilo", "プロファイルの QR", "配置二维码");
    public static string QrWindowHint => T("On your phone: Aldune → Settings → Sync → Add profile → Scan QR.",
        "En el móvil: Aldune → Ajustes → Sincronización → Añadir perfil → Escanear QR.",
        "Auf dem Handy: Aldune → Einstellungen → Synchronisierung → Profil hinzufügen → QR scannen.",
        "Sur le téléphone : Aldune → Réglages → Synchronisation → Ajouter un profil → Scanner le QR.",
        "No celular: Aldune → Configurações → Sincronização → Adicionar perfil → Escanear QR.", "Sul telefono: Aldune → Impostazioni → Sincronizzazione → Aggiungi profilo → Scansiona QR.", "スマートフォンで: Aldune → 設定 → 同期 → プロファイルを追加 → QR をスキャン。", "在手机上：Aldune → 设置 → 同步 → 添加配置 → 扫描二维码。");
    public static string QrWindowWarning => T("This QR contains the key to your notes. Show it only to your own devices.",
        "Este QR lleva la clave de tus notas. Enséñalo solo a tus propios dispositivos.",
        "Dieser QR enthält den Schlüssel zu deinen Notizen. Zeige ihn nur deinen eigenen Geräten.",
        "Ce QR contient la clé de tes notes. Ne le montre qu'à tes propres appareils.",
        "Este QR contém a chave das suas notas. Mostre-o apenas aos seus próprios dispositivos.", "Questo QR contiene la chiave delle tue note. Mostralo solo ai tuoi dispositivi.", "この QR にはノートのキーが含まれています。自分のデバイスにだけ見せてください。", "此二维码包含您笔记的密钥。只能展示给您自己的设备。");
    public static string QrWindowCountdown(int seconds) => T($"Closes in {seconds} s", $"Se cierra en {seconds} s",
        $"Schließt in {seconds} s", $"Se ferme dans {seconds} s", $"Fecha em {seconds} s", $"Si chiude tra {seconds} s", $"{seconds} 秒後に閉じます", $"{seconds} 秒后关闭");
    public static string QrWindowClose => T("Close", "Cerrar", "Schließen", "Fermer", "Fechar", "Chiudi", "閉じる", "关闭");
    public static string QrTooLargeStatus => T("This profile is too large for a QR. Copy the code instead.",
        "Este perfil es demasiado grande para un QR. Copia el código.",
        "Dieses Profil ist zu groß für einen QR. Kopiere stattdessen den Code.",
        "Ce profil est trop grand pour un QR. Copie plutôt le code.",
        "Este perfil é grande demais para um QR. Copie o código.", "Questo profilo è troppo grande per un QR. Copia invece il codice.", "このプロファイルは QR にするには大きすぎます。代わりにコードをコピーしてください。", "此配置太大，无法生成二维码。请改为复制同步码。");
    public static string SyncRevokeAccessButton => T("Revoke old codes", "Revocar códigos anteriores",
        "Alte Codes widerrufen", "Révoquer les anciens codes", "Revogar códigos antigos", "Revoca i vecchi codici", "古いコードを無効にする", "作废旧同步码");
    public static string SyncRevokeAccessHint => T(
        "Replaces this link's key. Devices using an old code will need a new invitation.",
        "Cambia la clave de este vínculo. Los dispositivos con un código antiguo necesitarán una invitación nueva.",
        "Ersetzt den Schlüssel dieses Links. Geräte mit einem alten Code benötigen eine neue Einladung.",
        "Remplace la clé de ce lien. Les appareils utilisant un ancien code auront besoin d'une nouvelle invitation.",
        "Substitui a chave deste link. Dispositivos com um código antigo precisarão de um novo convite.", "Sostituisce la chiave di questo collegamento. I dispositivi che usano un vecchio codice avranno bisogno di un nuovo invito.", "このリンクのキーを置き換えます。古いコードを使っているデバイスは、新しい招待が必要になります。", "替换此链接的密钥。使用旧同步码的设备需要新的邀请。");
    public static string SyncRevokeAccessConfirm => T(
        "Replace this profile's sync key? Every device using an older code will stop syncing until it imports a new invitation.",
        "¿Cambiar la clave de este perfil? Los dispositivos que usen un código antiguo dejarán de sincronizarse hasta importar una invitación nueva.",
        "Den Sync-Schlüssel dieses Profils ersetzen? Alle Geräte mit einem alten Code werden nicht mehr synchronisiert, bis sie eine neue Einladung importieren.",
        "Remplacer la clé de synchronisation de ce profil ? Tout appareil utilisant un ancien code arrêterait de se synchroniser jusqu'à importer une nouvelle invitation.",
        "Substituir a chave de sincronização deste perfil? Todos os dispositivos com um código antigo pararão de sincronizar até importar um novo convite.", "Sostituire la chiave di sincronizzazione di questo profilo? Ogni dispositivo che usa un codice precedente smetterà di sincronizzarsi finché non importa un nuovo invito.", "このプロファイルの同期キーを置き換えますか？ 古いコードを使っているすべてのデバイスは、新しい招待をインポートするまで同期が止まります。", "要替换此配置的同步密钥吗？所有使用旧同步码的设备在导入新邀请之前都将停止同步。");
    public static string SyncRevokeAccessCompletedStatus => T(
        "Old profile codes were revoked. Generate and share a new invitation with the devices that should keep syncing.",
        "Los códigos antiguos del perfil han sido revocados. Genera y comparte una invitación nueva con los dispositivos autorizados.",
        "Alte Profilcodes wurden widerrufen. Generiere und teile eine neue Einladung mit den Geräten, die weiterhin synchronisieren sollen.",
        "Les anciens codes du profil ont été révoqués. Générez et partagez une nouvelle invitation avec les appareils autorisés.",
        "Os códigos antigos do perfil foram revogados. Gere e compartilhe um novo convite com os dispositivos que devem continuar sincronizando.", "I vecchi codici del profilo sono stati revocati. Genera e condividi un nuovo invito con i dispositivi che devono continuare a sincronizzarsi.", "古いプロファイルのコードを無効にしました。同期を続けるデバイスに、新しい招待を生成して共有してください。", "旧的配置同步码已作废。请为需要继续同步的设备生成并分享新的邀请。");
    public static string SyncShareCodeHint => T(
        "This invitation also carries the profile name and self-hosted server URL. It never contains the access token.",
        "Esta invitación también lleva el nombre del perfil y la URL del servidor propio. Nunca contiene el token de acceso.",
        "Diese Einladung enthält auch den Profilnamen und die URL des eigenen Servers. Sie enthält niemals das Zugriffstoken.",
        "Cette invitation contient aussi le nom du profil et l'URL du serveur auto-hébergé. Elle ne contient jamais le jeton d'accès.",
        "Este convite também contém o nome do perfil e a URL do servidor próprio. Nunca contém o token de acesso.", "Questo invito contiene anche il nome del profilo e l'URL del server autogestito. Non contiene mai il token di accesso.", "この招待には、プロファイル名とセルフホストのサーバー URL も含まれます。アクセストークンは含まれません。", "此邀请还包含配置名称和自托管服务器的 URL，但绝不包含访问令牌。");
    public static string SyncShareCodeCopiedStatus => T("Profile code copied to the clipboard.", "Código de perfil copiado al portapapeles.",
        "Profilcode in die Zwischenablage kopiert.",
        "Code du profil copié dans le presse-papiers.",
        "Código do perfil copiado para a área de transferência.", "Codice del profilo copiato negli appunti.", "プロファイルのコードをクリップボードにコピーしました。", "配置同步码已复制到剪贴板。");
    public static string SyncImportCodeButton => T("Import code", "Importar código",
        "Code importieren", "Importer le code", "Importar código", "Importa codice", "コードをインポート", "导入同步码");
    public static string SyncNowButton => T("Sync now", "Sincronizar ahora",
        "Jetzt synchronisieren", "Synchroniser maintenant", "Sincronizar agora", "Sincronizza ora", "今すぐ同期", "立即同步");
    public static string SyncConfigureButton => T("Set up sync", "Configurar sincronización",
        "Synchronisierung einrichten", "Configurer la synchronisation", "Configurar sincronização", "Configura la sincronizzazione", "同期を設定", "设置同步");
    public static string SyncInProgressStatus => T("Syncing…", "Sincronizando…",
        "Synchronisiere…", "Synchronisation en cours…", "Sincronizando…", "Sincronizzazione in corso…", "同期中…", "正在同步…");
    public static string SyncProfileLabel => T("Sync profile", "Perfil de sincronización",
        "Synchronisierungsprofil", "Profil de synchronisation", "Perfil de sincronização", "Profilo di sincronizzazione", "同期プロファイル", "同步配置");
    /// <summary>The first profile is stored with a Spanish name ("Mis dispositivos"); other languages show it translated, the stored name is untouched.</summary>
    public static string SyncProfileDisplayName(string name) => name == "Mis dispositivos" ? T("My devices", "Mis dispositivos",
        "Meine Geräte", "Mes appareils", "Meus dispositivos", "I miei dispositivi", "マイデバイス", "我的设备") : name;
    public static string SyncProfileNameLabel => T("Name:", "Nombre:",
        "Name:", "Nom :", "Nome:", "Nome:", "名前:", "名称：");
    public static string SyncMore => T("More", "Más", "Mehr", "Plus", "Mais", "Altro", "その他", "更多");
    public static string SyncCopyReportButton => T("Copy sync report", "Copiar informe de sincronización",
        "Synchronisierungsbericht kopieren", "Copier le rapport de synchronisation", "Copiar relatório de sincronização", "Copia rapporto di sincronizzazione", "同期レポートをコピー", "复制同步报告");
    public static string SyncCopyReportTooltip => T("Copies the last sync attempts (times, counts, errors) to paste into a message. It has no notes, keys or full addresses.",
        "Copia los últimos intentos de sincronización (horas, cifras, errores) para pegarlos en un mensaje. No lleva notas, claves ni direcciones completas.",
        "Kopiert die letzten Synchronisierungsversuche (Zeiten, Zahlen, Fehler) zum Einfügen in eine Nachricht. Enthält keine Notizen, Schlüssel oder vollständigen Adressen.",
        "Copie les dernières tentatives de synchronisation (heures, chiffres, erreurs) à coller dans un message. Sans notes, clés ni adresses complètes.",
        "Copia as últimas tentativas de sincronização (horários, números, erros) para colar numa mensagem. Sem notas, chaves nem endereços completos.",
        "Copia gli ultimi tentativi di sincronizzazione (orari, numeri, errori) da incollare in un messaggio. Non contiene note, chiavi o indirizzi completi.",
        "直近の同期の試行(時刻、件数、エラー)をコピーします。メモ、鍵、完全なアドレスは含まれません。",
        "复制最近的同步尝试(时间、数量、错误),可粘贴到消息中。不含笔记、密钥或完整地址。");
    public static string SyncReportCopiedStatus => T("Sync report copied.", "Informe de sincronización copiado.",
        "Synchronisierungsbericht kopiert.", "Rapport de synchronisation copié.", "Relatório de sincronização copiado.", "Rapporto di sincronizzazione copiato.", "同期レポートをコピーしました。", "已复制同步报告。");
    public static string SyncCopyReportFailed => T("Could not copy the report: another program is using the clipboard. Try again.",
        "No se pudo copiar el informe: otro programa está usando el portapapeles. Inténtalo de nuevo.",
        "Der Bericht konnte nicht kopiert werden: ein anderes Programm verwendet die Zwischenablage. Versuche es erneut.",
        "Impossible de copier le rapport : un autre programme utilise le presse-papiers. Réessayez.",
        "Não foi possível copiar o relatório: outro programa está usando a área de transferência. Tente de novo.",
        "Impossibile copiare il rapporto: un altro programma sta usando gli appunti. Riprova.",
        "レポートをコピーできませんでした。別のプログラムがクリップボードを使用しています。もう一度お試しください。",
        "无法复制报告：另一个程序正在使用剪贴板。请重试。");
    public static string ManagerRowKeysHint => T("Up and Down move between notes, Space selects, Enter opens, P pins to the top, T edits the tags.",
        "Arriba y Abajo cambian de nota, Espacio selecciona, Intro abre, P fija arriba, T edita las etiquetas.",
        "Pfeil nach oben und unten wechseln die Notiz, Leertaste wählt aus, Eingabe öffnet, P pinnt oben an, T bearbeitet die Tags.",
        "Haut et Bas changent de note, Espace sélectionne, Entrée ouvre, P épingle en haut, T modifie les étiquettes.",
        "Seta para cima e para baixo mudam de nota, Espaço seleciona, Enter abre, P fixa no topo, T edita as etiquetas.",
        "Su e Giù cambiano nota, Spazio seleziona, Invio apre, P fissa in alto, T modifica le etichette.",
        "上下キーでノートを移動、スペースで選択、Enterで開く、Pで先頭に固定、Tでタグを編集します。",
        "上下键切换笔记，空格键选择，回车键打开，P 固定到顶部，T 编辑标签。");
    public static string SyncNewProfile => T("New", "Nuevo",
        "Neu", "Nouveau", "Novo", "Nuovo", "新規", "新建");
    public static string SyncDeleteProfile => T("Delete", "Eliminar",
        "Löschen", "Supprimer", "Excluir", "Elimina", "削除", "删除");
    public static string SyncProfileNewName(int number) => T($"Sync link {number}", $"Vínculo {number}",
        $"Sync-Link {number}", $"Lien de synchronisation {number}", $"Link de sincronização {number}", $"Collegamento di sincronizzazione {number}", $"同期リンク {number}", $"同步链接 {number}");
    public static string SyncProfileDeleteConfirm => T(
        "Delete this sync profile? Its local connection settings will be removed.",
        "¿Eliminar este perfil de sincronización? Se borrarán sus ajustes de conexión locales.",
        "Dieses Synchronisierungsprofil löschen? Die lokalen Verbindungseinstellungen werden entfernt.",
        "Supprimer ce profil de synchronisation ? Les paramètres de connexion locaux seront supprimés.",
        "Excluir este perfil de sincronização? As configurações de conexão locais serão removidas.", "Eliminare questo profilo di sincronizzazione? Le sue impostazioni di connessione locali verranno rimosse.", "この同期プロファイルを削除しますか？ ローカルの接続設定が削除されます。", "要删除此同步配置吗？它在本地的连接设置将被移除。");
    public static string SyncProfileLastRemaining => T(
        "Keep at least one sync profile.",
        "Debe quedar al menos un perfil de sincronización.",
        "Mindestens ein Synchronisierungsprofil muss vorhanden bleiben.",
        "Conservez au moins un profil de synchronisation.",
        "Mantenha pelo menos um perfil de sincronização.", "Mantieni almeno un profilo di sincronizzazione.", "同期プロファイルは少なくとも 1 つ残してください。", "请至少保留一个同步配置。");
    public static string SyncScopeAll => T("All notes", "Todas las notas",
        "Alle Notizen", "Toutes les notes", "Todas as notas", "Tutte le note", "すべてのノート", "所有笔记");
    public static string SyncScopeSelected => T("Selected notes", "Notas seleccionadas",
        "Ausgewählte Notizen", "Notes sélectionnées", "Notas selecionadas", "Note selezionate", "選択したノート", "选定的笔记");
    public static string SyncScopeTag => T("Notes with a tag", "Notas con una etiqueta",
        "Notizen mit einem Tag", "Notes avec une étiquette", "Notas com uma etiqueta", "Note con un'etichetta", "タグ付きのノート", "带标签的笔记");
    public static string SyncScopeHint => T(
        "Choose which notes this sync link can exchange. The selection stays local to this device.",
        "Elige qué notas puede intercambiar este vínculo. La selección se guarda solo en este dispositivo.",
        "Wähle aus, welche Notizen dieser Synchronisierungslink austauschen darf. Die Auswahl bleibt lokal auf diesem Gerät.",
        "Choisissez les notes que ce lien de synchronisation peut échanger. La sélection reste locale sur cet appareil.",
        "Escolha quais notas este link de sincronização pode trocar. A seleção fica salva apenas neste dispositivo.", "Scegli quali note può scambiare questo collegamento di sincronizzazione. La selezione resta locale su questo dispositivo.", "この同期リンクで交換するノートを選びます。選択内容はこのデバイスにのみ保存されます。", "选择此同步链接可以交换哪些笔记。选择仅保存在此设备本地。");
    public static string SyncChooseNotes => T("Choose notes…", "Elegir notas…",
        "Notizen auswählen…", "Choisir des notes…", "Escolher notas…", "Scegli le note…", "ノートを選択…", "选择笔记…");
    public static string SyncChooseTag => T("Choose tag…", "Elegir etiqueta…",
        "Tag auswählen…", "Choisir une étiquette…", "Escolher etiqueta…", "Scegli l'etichetta…", "タグを選択…", "选择标签…");
    public static string SyncSelectedCount(int count) => T(
        $"{count} selected for sync", $"{count} seleccionadas para sincronizar",
        $"{count} für die Synchronisierung ausgewählt",
        $"{count} sélectionnée(s) pour la synchronisation",
        $"{count} selecionada(s) para sincronizar", $"{count} selezionate per la sincronizzazione", $"同期対象に {count} 件を選択中", $"已选择 {count} 条用于同步");
    public static string SyncNotesWindowTitle => T("Choose notes to sync", "Elegir notas para sincronizar",
        "Notizen zum Synchronisieren auswählen",
        "Choisir les notes à synchroniser",
        "Escolher notas para sincronizar", "Scegli le note da sincronizzare", "同期するノートを選択", "选择要同步的笔记");
    public static string SyncNotesWindowHint => T(
        "Only the checked notes and their changes will use this sync link.",
        "Solo las notas marcadas y sus cambios usarán este vínculo de sincronización.",
        "Nur die markierten Notizen und ihre Änderungen verwenden diesen Synchronisierungslink.",
        "Seules les notes cochées et leurs modifications utiliseront ce lien de synchronisation.",
        "Somente as notas marcadas e suas alterações usarão este link de sincronização.", "Solo le note spuntate e le loro modifiche useranno questo collegamento di sincronizzazione.", "チェックしたノートとその変更だけが、この同期リンクを使います。", "只有勾选的笔记及其更改才会使用此同步链接。");
    public static string SyncNotesSave => T("Save selection", "Guardar selección",
        "Auswahl speichern", "Enregistrer la sélection", "Salvar seleção", "Salva la selezione", "選択を保存", "保存选择");
    public static string SyncNotesCancel => T("Cancel", "Cancelar",
        "Abbrechen", "Annuler", "Cancelar", "Annulla", "キャンセル", "取消");
    public static string SyncNotesEmpty => T("There are no notes to choose yet.", "Todavía no hay notas para elegir.",
        "Es gibt noch keine Notizen zur Auswahl.",
        "Il n'y a pas encore de notes à choisir.",
        "Ainda não há notas para escolher.", "Non ci sono ancora note tra cui scegliere.", "選択できるノートはまだありません。", "还没有可供选择的笔记。");
    public static string SyncAutomaticCheckbox => T("Sync periodically", "Sincronizar periódicamente",
        "Regelmäßig synchronisieren", "Synchroniser périodiquement", "Sincronizar periodicamente", "Sincronizza periodicamente", "定期的に同期する", "定期同步");
    public static string SyncAutomaticHint => T("Aldune checks for changes in the background while it is running.", "Aldune comprueba cambios en segundo plano mientras está abierta.",
        "Aldune prüft im Hintergrund auf Änderungen, während es läuft.",
        "Aldune vérifie les modifications en arrière-plan pendant son exécution.",
        "Aldune verifica alterações em segundo plano enquanto está aberto.", "Aldune controlla le modifiche in background mentre è in esecuzione.", "Aldune の実行中、バックグラウンドで変更を確認します。", "Aldune 运行期间会在后台检查更改。");
    public static string SyncIntervalLabel => T("Every minutes:", "Cada minutos:",
        "Alle Minuten:", "Toutes les minutes :", "A cada minutos:", "Ogni minuti:", "間隔（分）:", "间隔（分钟）：");
    public static string SyncCodeHint => T(
        "Use the same code on each device. Keep it private: it unlocks your notes.",
        "Usa el mismo código en cada dispositivo. Guárdalo en privado: permite descifrar tus notas.",
        "Verwende auf jedem Gerät denselben Code. Halte ihn privat: Er entsperrt deine Notizen.",
        "Utilisez le même code sur chaque appareil. Gardez-le privé : il déverrouille vos notes.",
        "Use o mesmo código em cada dispositivo. Mantenha-o privado: ele desbloqueia suas notas.", "Usa lo stesso codice su ogni dispositivo. Tienilo privato: sblocca le tue note.", "すべてのデバイスで同じコードを使います。コードはノートのロックを解除するので、他人に知られないようにしてください。", "请在每台设备上使用相同的同步码，并妥善保密：它能解锁您的笔记。");
    public static string SyncDisabledStatus => T("Sync is disabled.", "La sincronización está desactivada.",
        "Die Synchronisierung ist deaktiviert.",
        "La synchronisation est désactivée.",
        "A sincronização está desativada.", "La sincronizzazione è disattivata.", "同期は無効です。", "同步已禁用。");
    public static string SyncReadyStatus => T("Ready to sync.", "Lista para sincronizar.",
        "Bereit zur Synchronisierung.", "Prêt à synchroniser.", "Pronto para sincronizar.", "Pronto per la sincronizzazione.", "同期の準備ができました。", "已准备好同步。");
    public static string SyncCompletedStatus(int uploaded, int downloaded) =>
        T($"Sync complete: {uploaded} uploaded, {downloaded} downloaded.",
          $"Sincronización completada: {uploaded} subidas, {downloaded} descargadas.",
            $"Synchronisierung abgeschlossen: {uploaded} hochgeladen, {downloaded} heruntergeladen.",
            $"Synchronisation terminée : {uploaded} envoyée(s), {downloaded} reçue(s).",
            $"Sincronização concluída: {uploaded} enviada(s), {downloaded} baixada(s).", $"Sincronizzazione completata: {uploaded} caricate, {downloaded} scaricate.", $"同期が完了しました: アップロード {uploaded} 件、ダウンロード {downloaded} 件。", $"同步完成：上传 {uploaded} 项，下载 {downloaded} 项。");
    /// <summary>The usual completed line, plus how many notes were merged automatically (edits on two devices that did not collide).</summary>
    public static string SyncCompletedStatus(int uploaded, int downloaded, int merged) =>
        merged <= 0 ? SyncCompletedStatus(uploaded, downloaded) : SyncCompletedStatus(uploaded, downloaded) + " " +
            T($"Merged automatically: {merged}.", $"Fusionadas automáticamente: {merged}.", $"Automatisch zusammengeführt: {merged}.",
              $"Fusionnées automatiquement : {merged}.", $"Mescladas automaticamente: {merged}.", $"Unite automaticamente: {merged}.",
              $"自動的にマージ: {merged} 件。", $"自动合并：{merged} 项。");
    public static string SyncErrorStatus(string details) => SyncError(details != Aldune.Core.SyncService.NoSyncCodeError ? details : T(
        "first generate a code (below) or import the one from your other device.", "primero genera un código (abajo) o importa el de tu otro dispositivo.",
        "erzeuge zuerst einen Code (unten) oder importiere den deines anderen Geräts.", "générez d’abord un code (ci-dessous) ou importez celui de votre autre appareil.",
        "primeiro gere um código (abaixo) ou importe o do seu outro dispositivo.", "prima genera un codice (sotto) o importa quello dell’altro dispositivo.",
        "先に下でコードを生成するか、別の端末のコードをインポートしてください。", "请先在下方生成同步码，或导入另一台设备的同步码。"));
    private static string SyncError(string details) => T($"Sync error: {details}", $"Error de sincronización: {details}",
        $"Synchronisierungsfehler: {details}",
        $"Erreur de synchronisation : {details}",
        $"Erro de sincronização: {details}", $"Errore di sincronizzazione: {details}", $"同期エラー: {details}", $"同步错误：{details}");
    public static string SyncCodeCopiedStatus => T("Code copied to the clipboard.", "Código copiado al portapapeles.",
        "Code in die Zwischenablage kopiert.",
        "Code copié dans le presse-papiers.",
        "Código copiado para a área de transferência.", "Codice copiato negli appunti.", "コードをクリップボードにコピーしました。", "同步码已复制到剪贴板。");
    /// <summary>The status after importing a code: which profile you joined, then what is left to do.</summary>
    public static string SyncCodeImportedStatus(string profileName) => T(
        $"Joined “{profileName}”.", $"Te has unido a «{profileName}».", $"Beigetreten: „{profileName}“.", $"Vous avez rejoint « {profileName} ».",
        $"Você entrou em “{profileName}”.", $"Ti sei unito a «{profileName}».", $"「{profileName}」に参加しました。", $"已加入“{profileName}”。") + " " + SyncCodeImportedNextStep;
    private static string SyncCodeImportedNextStep => T(
        "Code imported. Check the connection and add the access token if this is a self-hosted server.",
        "Código importado. Comprueba la conexión y añade el token de acceso si es un servidor propio.",
        "Code importiert. Prüfe die Verbindung und füge das Zugriffstoken hinzu, falls es ein eigener Server ist.",
        "Code importé. Vérifiez la connexion et ajoutez le jeton d'accès si c'est un serveur auto-hébergé.",
        "Código importado. Verifique a conexão e adicione o token de acesso se for um servidor próprio.", "Codice importato. Controlla la connessione e aggiungi il token di accesso se è un server autogestito.", "コードをインポートしました。接続を確認し、セルフホストのサーバーの場合はアクセストークンを追加してください。", "同步码已导入。请检查连接；如果是自托管服务器，请添加访问令牌。");
    public static string SyncInvalidCode => T("That sync code is not valid.", "Ese código de sincronización no es válido.",
        "Dieser Synchronisierungscode ist nicht gültig.",
        "Ce code de synchronisation n'est pas valide.",
        "Esse código de sincronização não é válido.", "Quel codice di sincronizzazione non è valido.", "その同期コードは無効です。", "该同步码无效。");
    public static string SyncLastSyncNever => T("Last sync: never", "Última sincronización: nunca",
        "Letzte Synchronisierung: nie", "Dernière synchronisation : jamais", "Última sincronização: nunca", "Ultima sincronizzazione: mai", "最後の同期: なし", "上次同步：从未");
    public static string SyncLastSyncAt(DateTimeOffset at) =>
        T($"Last sync: {at.ToLocalTime():g}", $"Última sincronización: {at.ToLocalTime():g}",
            $"Letzte Synchronisierung: {at.ToLocalTime():g}",
            $"Dernière synchronisation : {at.ToLocalTime():g}",
            $"Última sincronização: {at.ToLocalTime():g}", $"Ultima sincronizzazione: {at.ToLocalTime():g}", $"最後の同期: {at.ToLocalTime():g}", $"上次同步：{at.ToLocalTime():g}");
    public static string SyncConflictNoteTooltip => T(
        "This note had a sync conflict: the other version was kept aside. Click to review it.",
        "Esta nota tuvo un conflicto de sincronización: la otra versión se guardó aparte. Pulsa para revisarla.",
        "Diese Notiz hatte einen Synchronisierungskonflikt: Die andere Version wurde separat gesichert. Zum Prüfen klicken.",
        "Cette note a eu un conflit de synchronisation : l'autre version a été mise de côté. Cliquez pour la vérifier.",
        "Esta nota teve um conflito de sincronização: a outra versão foi guardada à parte. Clique para revisar.",
        "Questa nota ha avuto un conflitto di sincronizzazione: l'altra versione è stata messa da parte. Fai clic per rivederla.",
        "このノートで同期の競合が起きました。もう一方のバージョンは別に保存されています。クリックして確認できます。",
        "此便笺发生了同步冲突：另一个版本已另行保存。点击查看。");
    public static string SyncConflictsButton => T("Review conflicts", "Revisar conflictos",
        "Konflikte prüfen", "Vérifier les conflits", "Revisar conflitos", "Rivedi i conflitti", "競合を確認", "查看冲突");
    public static string SyncConflictsCount(int count) =>
        T($"{count} conflict(s) saved for review", $"{count} conflicto(s) guardado(s) para revisar",
            $"{count} Konflikt(e) zur Überprüfung gespeichert",
            $"{count} conflit(s) enregistré(s) à vérifier",
            $"{count} conflito(s) salvo(s) para revisar", $"{count} conflitto/i salvato/i da rivedere", $"確認待ちの競合が {count} 件あります", $"已保存 {count} 个待查看的冲突");
    public static string SyncNoConflicts => T("No saved conflicts.", "No hay conflictos guardados.",
        "Keine gespeicherten Konflikte.", "Aucun conflit enregistré.", "Nenhum conflito salvo.", "Nessun conflitto salvato.", "保存された競合はありません。", "没有已保存的冲突。");
    public static string SyncConflictTitle => T("Sync conflicts", "Conflictos de sincronización",
        "Synchronisierungskonflikte", "Conflits de synchronisation", "Conflitos de sincronização", "Conflitti di sincronizzazione", "同期の競合", "同步冲突");
    public static string SyncConflictHint => T(
        "Aldune kept the winning version active. You can restore the other version or dismiss this record.",
        "Aldune mantiene activa la versión ganadora. Puedes restaurar la otra versión o descartar este registro.",
        "Aldune hat die gewinnende Version aktiv gehalten. Du kannst die andere Version wiederherstellen oder diesen Eintrag verwerfen.",
        "Aldune a conservé la version gagnante active. Vous pouvez restaurer l'autre version ou ignorer cet enregistrement.",
        "Aldune manteve a versão vencedora ativa. Você pode restaurar a outra versão ou descartar este registro.", "Aldune ha mantenuto attiva la versione vincente. Puoi ripristinare l'altra versione o scartare questo record.", "Aldune は優先されたバージョンを有効のままにしました。もう一方のバージョンを復元するか、この記録を破棄できます。", "Aldune 已保留获胜的版本为当前版本。您可以恢复另一个版本，或忽略此记录。");
    public static string SyncConflictRestore => T("Restore this version", "Restaurar esta versión",
        "Diese Version wiederherstellen", "Restaurer cette version", "Restaurar esta versão", "Ripristina questa versione", "このバージョンを復元", "恢复此版本");
    public static string SyncConflictMerge => T("Merge both", "Combinar las dos",
        "Beide zusammenführen", "Fusionner les deux", "Combinar as duas", "Unisci entrambe", "両方を統合", "合并两者");
    public static string SyncConflictMergeTooltip => T(
        "Keeps the active version and adds the lines only the other one has. Nothing is lost; you remove what is left over.",
        "Mantiene la versión activa y añade las líneas que solo tiene la otra. No se pierde nada; tú quitas lo que sobre.",
        "Behält die aktive Version und fügt die Zeilen hinzu, die nur die andere hat. Nichts geht verloren; Überflüssiges entfernst du selbst.",
        "Conserve la version active et ajoute les lignes que seule l'autre possède. Rien n'est perdu ; vous supprimez ce qui est en trop.",
        "Mantém a versão ativa e adiciona as linhas que só a outra tem. Nada se perde; você remove o que sobrar.", "Mantiene la versione attiva e aggiunge le righe che ha solo l'altra. Non si perde nulla; rimuovi tu quello che avanza.", "有効なバージョンを残し、もう一方にだけある行を追加します。何も失われません。余分な行は自分で削除してください。", "保留当前版本，并加入只有另一个版本才有的行。不会丢失任何内容；多余的部分由您自己删除。");
    public static string SyncConflictDismiss => T("Dismiss", "Descartar",
        "Verwerfen", "Ignorer", "Descartar", "Scarta", "破棄", "忽略");
    public static string SyncConflictDismissAll => T("Dismiss all", "Descartar todo",
        "Alle verwerfen", "Tout ignorer", "Descartar tudo", "Scarta tutti", "すべて破棄", "全部忽略");
    public static string SyncConflictDismissAllConfirm(int count) => T(
        $"Dismiss all {count} conflicts? The losing versions will be discarded permanently.",
        $"¿Descartar los {count} conflictos? Las versiones perdedoras se descartarán definitivamente.",
        $"Alle {count} Konflikte verwerfen? Die unterlegenen Versionen werden dauerhaft gelöscht.",
        $"Ignorer les {count} conflits ? Les versions perdantes seront définitivement supprimées.",
        $"Descartar os {count} conflitos? As versões perdedoras serão descartadas definitivamente.", $"Scartare tutti i {count} conflitti? Le versioni perdenti verranno eliminate definitivamente.", $"{count} 件の競合をすべて破棄しますか？ 採用されなかったバージョンは完全に破棄されます。", $"要忽略全部 {count} 个冲突吗？落选的版本将被永久丢弃。");
    public static string SyncConflictDismissConfirm(string title) => T(
        $"Dismiss the conflict of \"{title}\"? The other version will be discarded permanently.",
        $"¿Descartar el conflicto de «{title}»? La otra versión se descartará definitivamente.",
        $"Den Konflikt von „{title}“ verwerfen? Die andere Version wird dauerhaft gelöscht.",
        $"Ignorer le conflit de « {title} » ? L'autre version sera définitivement supprimée.",
        $"Descartar o conflito de \"{title}\"? A outra versão será descartada definitivamente.", $"Scartare il conflitto di \"{title}\"? L'altra versione verrà eliminata definitivamente.", $"「{title}」の競合を破棄しますか？ もう一方のバージョンは完全に破棄されます。", $"要忽略“{title}”的冲突吗？另一个版本将被永久丢弃。");
    public static string SyncConflictDiffAt(int line, string losing, string winner, int others) => T(
        $"Line {line}: this version \"{losing}\" · active \"{winner}\"{OthersEn(others)}",
        $"Línea {line}: esta versión «{losing}» · activa «{winner}»{OthersEs(others)}",
        $"Zeile {line}: diese Version „{losing}“ · aktiv „{winner}“{OthersDe(others)}",
        $"Ligne {line} : cette version « {losing} » · active « {winner} »{OthersFr(others)}",
        $"Linha {line}: esta versão \"{losing}\" · ativa \"{winner}\"{OthersPt(others)}", $"Riga {line}: questa versione \"{losing}\" · attiva \"{winner}\"{OthersIt(others)}", $"{line} 行目: このバージョン「{losing}」· 有効「{winner}」{OthersJa(others)}", $"第 {line} 行：此版本“{losing}”· 当前“{winner}”{OthersZh(others)}");
    private static string OthersEn(int n) => n > 1 ? $" (+{n - 1} more differing lines)" : "";
    private static string OthersEs(int n) => n > 1 ? $" (+{n - 1} líneas más distintas)" : "";
    private static string OthersDe(int n) => n > 1 ? $" (+{n - 1} weitere abweichende Zeilen)" : "";
    private static string OthersFr(int n) => n > 1 ? $" (+{n - 1} autres lignes différentes)" : "";
    private static string OthersPt(int n) => n > 1 ? $" (+{n - 1} linhas diferentes a mais)" : "";
    private static string OthersIt(int n) => n > 1 ? $" (+{n - 1} righe diverse in più)" : "";
    private static string OthersZh(int n) => n > 1 ? $"（另有 {n - 1} 行不同）" : "";
    private static string OthersJa(int n) => n > 1 ? $"（ほか {n - 1} 行に違いがあります）" : "";
    public static string SyncConflictWinnerDeleted => T("The active version is a deletion.", "La versión activa es un borrado.",
        "Die aktive Version ist eine Löschung.", "La version active est une suppression.", "A versão ativa é uma exclusão.", "La versione attiva è un'eliminazione.", "有効なバージョンは削除です。", "当前版本是一次删除。");
    public static string SyncConflictDeleted => T("Deleted version", "Versión eliminada",
        "Gelöschte Version", "Version supprimée", "Versão excluída", "Versione eliminata", "削除されたバージョン", "已删除的版本");
    public static string SyncErrorTitle => T("Aldune sync", "Sincronización de Aldune",
        "Aldune-Synchronisierung", "Synchronisation Aldune", "Sincronização do Aldune", "Sincronizzazione di Aldune", "Aldune の同期", "Aldune 同步");
    public static string SyncUnauthorizedStatus => T(
        "The server rejected the token. Paste only the value after ALDUNE_SYNC_TOKEN=.",
        "El servidor ha rechazado el token. Pega solo el valor que aparece después de ALDUNE_SYNC_TOKEN=.",
        "Der Server hat das Token abgelehnt. Füge nur den Wert nach ALDUNE_SYNC_TOKEN= ein.",
        "Le serveur a rejeté le jeton. Collez uniquement la valeur après ALDUNE_SYNC_TOKEN=.",
        "O servidor rejeitou o token. Cole apenas o valor após ALDUNE_SYNC_TOKEN=.", "Il server ha rifiutato il token. Incolla solo il valore dopo ALDUNE_SYNC_TOKEN=.", "サーバーがトークンを拒否しました。ALDUNE_SYNC_TOKEN= の後の値だけを貼り付けてください。", "服务器拒绝了令牌。请只粘贴 ALDUNE_SYNC_TOKEN= 之后的值。");

    public static string LanguageSectionTitle => T("Language", "Idioma",
        "Sprache", "Langue", "Idioma", "Lingua", "言語", "语言");
    public static string AppearanceSectionTitle => T("Look of the app", "Aspecto de la aplicación",
        "Aussehen der App", "Apparence de l'application", "Visual do app", "Aspetto dell'app", "アプリの外観", "应用外观");
    public static string AppearanceSectionHint => T("Windows, the dock and messages. Notes keep their own colors.", "Ventanas, dock y avisos. Las notas conservan sus colores.",
        "Fenster, Dock und Meldungen. Notizen behalten ihre eigenen Farben.",
        "Fenêtres, dock et messages. Les notes conservent leurs propres couleurs.",
        "Janelas, dock e avisos. As notas mantêm suas próprias cores.", "Windows, il dock e i messaggi. Le note mantengono i propri colori.", "Windows、ドック、メッセージ。ノートは独自の色を保ちます。", "Windows、程序坞和消息。笔记保留各自的颜色。");
    public static string AppearanceDark => T("Dark", "Oscuro",
        "Dunkel", "Sombre", "Escuro", "Scuro", "ダーク", "深色");
    public static string AppearanceLight => T("Light", "Claro",
        "Hell", "Clair", "Claro", "Chiaro", "ライト", "浅色");
    public static string AppearancePastel => T("Pastel", "Pastel", "Pastell", "Pastel", "Pastel", "Pastello", "パステル", "粉彩");
    public static string AppearanceMidnight => T("Midnight", "Medianoche", "Mitternacht", "Minuit", "Meia-noite", "Mezzanotte", "ミッドナイト", "午夜");
    public static string AppearanceAldune => T("Aldune (plum)", "Aldune (ciruela)", "Aldune (Pflaume)", "Aldune (prune)", "Aldune (ameixa)", "Aldune (prugna)", "Aldune（プラム）", "Aldune（李紫）");
    public static string AppearanceXpLight => T("Windows XP, light", "Windows XP, claro", "Windows XP, hell", "Windows XP, clair", "Windows XP, claro", "Windows XP, chiaro", "Windows XP（ライト）", "Windows XP（浅色）");
    public static string AppearanceXpDark => T("Windows 98, dark", "Windows 98, oscuro", "Windows 98, dunkel", "Windows 98, sombre", "Windows 98, escuro", "Windows 98, scuro", "Windows 98（ダーク）", "Windows 98（深色）");
    public static string AppearanceTelecomLight => T("Telecom Light (lab)", "Telecom claro (laboratorio)",
        "Telekom hell (Labor)", "Télécom clair (labo)", "Telecom claro (laboratório)", "Telecom chiaro (laboratorio)", "テレコム ライト (ラボ)", "Telecom 浅色（实验室）");
    public static string AppearanceTelecomDark => T("Telecom Dark (oscilloscope)", "Telecom oscuro (osciloscopio)",
        "Telekom dunkel (Oszilloskop)", "Télécom sombre (oscilloscope)", "Telecom escuro (osciloscópio)", "Telecom scuro (oscilloscopio)", "テレコム ダーク (オシロスコープ)", "Telecom 深色（示波器）");
    public static string AppearanceBash => T("Bash", "Bash", "Bash", "Bash", "Bash", "Bash", "Bash", "Bash");
    public static string AppearanceTravelNotebookLight => T("Travel notebook, light", "Libreta de viaje, clara",
        "Reisenotizbuch, hell", "Carnet de voyage, clair", "Caderneta de viagem, clara", "Taccuino di viaggio, chiaro", "旅行ノート、ライト", "旅行笔记本，浅色");
    public static string AppearanceTravelNotebookDark => T("Travel notebook, dark", "Libreta de viaje, oscura",
        "Reisenotizbuch, dunkel", "Carnet de voyage, sombre", "Caderneta de viagem, escura", "Taccuino di viaggio, scuro", "旅行ノート、ダーク", "旅行笔记本，深色");
    public static string AppearanceFieldNotebookLight => T("Field notebook, light", "Cuaderno de campo, claro",
        "Feldbuch, hell", "Carnet de terrain, clair", "Caderno de campo, claro", "Quaderno da campo, chiaro", "フィールドノート、ライト", "野外笔记本，浅色");
    public static string AppearanceGridNotebookLight => T("Grid notebook, light", "Cuaderno cuadriculado, claro",
        "Karoheft, hell", "Cahier à carreaux, clair", "Caderno quadriculado, claro", "Quaderno a quadretti, chiaro", "方眼ノート、ライト", "方格笔记本，浅色");
    public static string AppearanceGridNotebookDark => T("Grid notebook, dark", "Cuaderno cuadriculado, oscuro",
        "Karoheft, dunkel", "Cahier à carreaux, sombre", "Caderno quadriculado, escuro", "Quaderno a quadretti, scuro", "方眼ノート、ダーク", "方格笔记本，深色");
    public static string AppearanceFieldNotebookDark => T("Field notebook, dark", "Cuaderno de campo, oscuro",
        "Feldbuch, dunkel", "Carnet de terrain, sombre", "Caderno de campo, escuro", "Quaderno da campo, scuro", "フィールドノート、ダーク", "野外笔记本，深色");
    public static string AppearancePhosphor => T("Phosphor (old monitor)", "Fósforo (monitor antiguo)",
        "Phosphor (alter Monitor)", "Phosphore (vieux moniteur)", "Fósforo (monitor antigo)", "Fosforo (vecchio monitor)", "フォスファー (古いモニター)", "荧光屏（旧显示器）");

    /// <summary>Nombre visible de cada hueco de color de un aspecto (el id viene de AspectCatalog).</summary>
    public static string AspectSlotName(string slot) => slot switch
    {
        "titleBar" => T("Title bar", "Barra de título", "Titelleiste", "Barre de titre", "Barra de título", "Barra del titolo", "タイトルバー", "标题栏"),
        "accent" => T("Accent", "Acento", "Akzent", "Accent", "Destaque", "Accento", "アクセント", "强调色"),
        "ink" => T("Ink", "Tinta", "Tinte", "Encre", "Tinta", "Inchiostro", "インク", "墨水"),
        "panel" => T("Panel", "Panel", "Bedienfeld", "Panneau", "Painel", "Pannello", "パネル", "面板"),
        "trace" => T("Trace (CH1)", "Traza (CH1)", "Spur (CH1)", "Trace (CH1)", "Traço (CH1)", "Traccia (CH1)", "トレース (CH1)", "轨迹 (CH1)"),
        "background" => T("Terminal", "Terminal", "Terminal", "Terminal", "Terminal", "Terminale", "ターミナル", "终端"),
        "user" => T("User", "Usuario", "Benutzer", "Utilisateur", "Usuário", "Utente", "ユーザー", "用户"),
        "path" => T("Path", "Ruta", "Pfad", "Chemin", "Caminho", "Percorso", "パス", "路径"),
        "phosphor" => T("Phosphor", "Fósforo", "Phosphor", "Phosphore", "Fósforo", "Fosforo", "フォスファー", "荧光"),
        "details" => T("Details", "Detalles", "Details", "Détails", "Detalhes", "Dettagli", "詳細", "详细信息"),
        "paper" => T("Paper", "Papel", "Papier", "Papier", "Papel", "Carta", "紙", "纸张"),
        _ => slot,
    };

    public static string AspectPalettePresets => T("Palette", "Paleta", "Palette", "Palette", "Paleta", "Tavolozza", "パレット", "调色板");
    public static string AspectResetColors => T("Reset colors", "Restablecer colores", "Farben zurücksetzen",
        "Réinitialiser les couleurs", "Redefinir cores", "Ripristina i colori", "色をリセット", "重置颜色");
    public static string AspectSuggestTheme(string theme) => T(
        $"Also use the “{theme}” note theme?",
        $"¿Usar también el tema de notas «{theme}»?",
        $"Auch das Notizthema „{theme}“ verwenden?",
        $"Utiliser aussi le thème de notes « {theme} » ?",
        $"Usar também o tema de notas “{theme}”?", $"Usare anche il tema di note “{theme}”?", $"ノートのテーマ「{theme}」も使いますか？", $"是否也使用“{theme}”笔记主题？");
    public static string AppearanceSystem => T("Same as Windows", "Como Windows",
        "Wie Windows", "Comme Windows", "Como Windows", "Come Windows", "Windows と同じ", "与 Windows 相同");
    public static string TagColorTooltip => T("Tag color: notes with this tag take it", "Color de la etiqueta: las notas con ella lo toman", "Farbe des Tags: Notizen mit diesem Tag übernehmen sie", "Couleur du tag : les notes qui l'ont la prennent", "Cor da tag: as notas com ela a adotam", "Colore dell'etichetta: le note che la hanno lo assumono", "タグの色：このタグのノートがその色になります", "标签颜色：带此标签的便笺会采用它");
    public static string TagColorNone => T("No color", "Sin color", "Keine Farbe", "Sans couleur", "Sem cor", "Nessun colore", "色なし", "无颜色");
    public static string PickScreenTooltip => T("Pick a color from the screen", "Tomar un color de la pantalla", "Farbe vom Bildschirm aufnehmen", "Prélever une couleur à l'écran", "Capturar uma cor da tela", "Preleva un colore dallo schermo", "画面から色を取得", "从屏幕取色");
    public static string PickScreenHint => T("Click to take the color · Esc to cancel", "Clic para tomar el color · Esc para cancelar", "Klicken, um die Farbe zu übernehmen · Esc zum Abbrechen", "Cliquez pour prélever la couleur · Échap pour annuler", "Clique para capturar a cor · Esc para cancelar", "Clic per prelevare il colore · Esc per annullare", "クリックで色を取得 · Esc でキャンセル", "点击取色 · Esc 取消");
    public static string NoticeOpenSetting => T("Click to open the setting", "Haz clic para abrir el ajuste", "Klicken, um die Einstellung zu öffnen", "Cliquez pour ouvrir le réglage", "Clique para abrir a configuração", "Fai clic per aprire l’impostazione", "クリックして設定を開く", "点击打开该设置");

    public static string UniformColorNotice => T("“Same color on all notes” is on: you can pick a color, but it won't show until you turn that off.", "«Mismo color en todas las notas» está activado: puedes elegir un color, pero no se verá hasta que lo desactives.", "„Gleiche Farbe für alle Notizen“ ist aktiv: Du kannst eine Farbe wählen, sie wird aber erst sichtbar, wenn du das ausschaltest.", "« Même couleur pour toutes les notes » est activé : vous pouvez choisir une couleur, mais elle ne s’affichera qu’une fois l’option désactivée.", "“Mesma cor em todas as notas” está ativado: você pode escolher uma cor, mas ela só aparece depois de desativá-lo.", "“Stesso colore su tutte le note” è attivo: puoi scegliere un colore, ma non si vedrà finché non lo disattivi.", "「すべてのノートを同じ色にする」がオンです。色は選べますが、オフにするまで表示されません。", "“所有笔记使用同一颜色”已开启：您可以选择颜色，但在关闭该选项之前不会显示。");
    public static string TagRenameTooltip => T("Rename tag (Enter to confirm, Esc to cancel)", "Renombrar etiqueta (Intro para confirmar, Esc para cancelar)", "Tag umbenennen (Enter bestätigt, Esc bricht ab)", "Renommer le tag (Entrée pour valider, Échap pour annuler)", "Renomear tag (Enter confirma, Esc cancela)", "Rinomina etichetta (Invio conferma, Esc annulla)", "タグの名前を変更（Enterで確定、Escでキャンセル）", "重命名标签（回车确认，Esc 取消）");
    public static string NotesWindowsSectionTitle => T("Windows", "Ventanas", "Fenster", "Fenêtres", "Janelas", "Finestre", "ウィンドウ", "窗口");
    public static string NotesTasksSectionTitle => T("Tasks", "Tareas", "Aufgaben", "Tâches", "Tarefas", "Attività", "タスク", "任务");
    public static string AppearanceUniformColor => T("Same color for every note", "Mismo color en todas las notas",
        "Gleiche Farbe für alle Notizen", "Même couleur pour toutes les notes", "Mesma cor em todas as notas", "Stesso colore per tutte le note", "すべてのノートを同じ色にする", "所有笔记使用同一颜色");
    public static string AppearanceUniformColorHint => T("Only changes how they look: each note keeps its own color.",
        "Solo cambia cómo se ven: cada nota conserva su color.",
        "Ändert nur das Aussehen: Jede Notiz behält ihre eigene Farbe.",
        "Ne change que l'apparence : chaque note garde sa couleur.",
        "Só muda a aparência: cada nota mantém a sua cor.", "Cambia solo come appaiono: ogni nota mantiene il proprio colore.", "見た目だけを変えます。各ノートは自分の色を保ちます。", "只改变外观：每条笔记保留自己的颜色。");
    public static string AppearanceSyncSignal => T("Show sync status on each note", "Señal de sincronización en cada nota",
        "Synchronisierungsstatus auf jeder Notiz", "Indicateur de synchronisation sur chaque note", "Sinal de sincronização em cada nota", "Mostra lo stato di sincronizzazione su ogni nota", "各ノートに同期の状態を表示する", "在每条笔记上显示同步状态");
    public static string AppearanceNoteColorStripe => T(
        "Note color as a side strip (not the whole note)",
        "Color de la nota solo como franja lateral (no la nota entera)",
        "Notizfarbe nur als Seitenstreifen (nicht die ganze Notiz)",
        "Couleur de la note en bande latérale (pas toute la note)",
        "Cor da nota só como faixa lateral (não a nota inteira)", "Colore della nota come striscia laterale (non su tutta la nota)", "ノートの色をサイドの帯で表示（ノート全体ではなく）", "笔记颜色显示为侧边条带（而非整条笔记）");
    public static string AppearancePlainNoteWindow => T(
        "Plain background in open notes",
        "Fondo neutro en las notas abiertas",
        "Neutraler Hintergrund in geöffneten Notizen",
        "Fond neutre dans les notes ouvertes",
        "Fundo neutro nas notas abertas",
        "Sfondo neutro nelle note aperte",
        "開いたノートは無地の背景",
        "打开的笔记使用中性背景");
    public static string AppearancePlainNoteWindowHint => T(
        "Only applies when the note color is shown on the whole note: the dock and Manage notes keep the full color, the open note is written on the plain page.",
        "Solo cuenta cuando el color se ve en toda la nota: el dock y Gestionar notas mantienen el color entero, la nota abierta se escribe sobre la hoja neutra.",
        "Gilt nur, wenn die Farbe die ganze Notiz färbt: Dock und Notizverwaltung behalten die volle Farbe, die geöffnete Notiz wird auf neutralem Grund geschrieben.",
        "Ne compte que lorsque la couleur est sur toute la note : le dock et la gestion des notes gardent la couleur entière, la note ouverte s'écrit sur la page neutre.",
        "Só vale quando a cor aparece em toda a nota: o dock e Gerir notas mantêm a cor inteira, a nota aberta é escrita na folha neutra.",
        "Vale solo quando il colore è su tutta la nota: il dock e Gestisci note mantengono il colore intero, la nota aperta si scrive sulla pagina neutra.",
        "ノート全体に色が付く場合のみ有効：ドックと「ノートの管理」は色のまま、開いたノートは無地のページに書きます。",
        "仅在笔记整体着色时有效：停靠栏和笔记管理保留完整颜色，打开的笔记写在中性页面上。");
    public static string AppearanceNoteColorStripeLocked => T(
        "This look already decides how the note color is shown.",
        "Este aspecto ya decide cómo se muestra el color de la nota.",
        "Dieses Design bestimmt bereits, wie die Notizfarbe angezeigt wird.",
        "Cet aspect décide déjà comment la couleur de la note s'affiche.",
        "Este visual já decide como a cor da nota é exibida.", "Questo aspetto decide già come viene mostrato il colore della nota.", "このデザインでは、ノートの色の表示方法がすでに決まっています。", "此外观已决定笔记颜色的显示方式。");
    public static string AppearanceSquareCornersHint => T("The dock can have its own corners: Dock and screens → Dock corners.",
        "El dock puede tener las suyas: Dock y pantallas → Esquinas del dock.",
        "Das Dock kann eigene Ecken haben: Dock und Bildschirme → Dock-Ecken.",
        "Le dock peut avoir les siens : Dock et écrans → Coins du dock.",
        "O dock pode ter os seus: Dock e telas → Cantos do dock.",
        "Il dock può avere i suoi: Dock e schermi → Angoli del dock.",
        "ドックの角は別に選べます：ドックと画面 → ドックの角。",
        "程序坞可以单独设置：程序坞和屏幕 → 停靠栏圆角。");
    public static string AppearanceSquareCorners => T("Square corners on notes, dock and windows", "Esquinas rectas en notas, dock y ventanas",
        "Eckige Ecken bei Notizen, Dock und Fenstern", "Coins carrés pour les notes, le dock et les fenêtres", "Cantos retos nas notas, no dock e nas janelas", "Angoli squadrati su note, dock e finestre", "ノート、ドック、ウィンドウの角を四角にする", "笔记、程序坞和窗口使用方形边角");
    public static string SyncSignalLabel(Aldune.Core.SyncSignalState state) => state switch
    {
        Aldune.Core.SyncSignalState.Synced => T("synced", "sincronizada", "synchronisiert", "synchronisée", "sincronizada", "sincronizzata", "同期済み", "已同步"),
        Aldune.Core.SyncSignalState.Pending => T("pending", "pendiente", "ausstehend", "en attente", "pendente", "in attesa", "保留中", "待同步"),
        Aldune.Core.SyncSignalState.Conflict => T("conflict", "conflicto", "Konflikt", "conflit", "conflito", "conflitto", "競合", "冲突"),
        Aldune.Core.SyncSignalState.Excluded => T("not synced", "no se sincroniza", "wird nicht synchronisiert", "non synchronisée", "não sincronizada", "non sincronizzata", "未同期", "未同步"),
        _ => "",
    };
    public static string AppearanceUniformColorPick => T("Choose color…", "Elegir color…",
        "Farbe wählen…", "Choisir la couleur…", "Escolher cor…", "Scegli colore…", "色を選択…", "选择颜色…");
    public static string LanguageNameIn(string code) => code switch
    {
        "de" => T("German", "Alemán", "Deutsch", "Allemand", "Alemão", "Tedesco", "ドイツ語", "德语"),
        "en" => T("English", "Inglés", "Englisch", "Anglais", "Inglês", "Inglese", "英語", "英语"),
        "es" => T("Spanish", "Español", "Spanisch", "Espagnol", "Espanhol", "Spagnolo", "スペイン語", "西班牙语"),
        "fr" => T("French", "Francés", "Französisch", "Français", "Francês", "Francese", "フランス語", "法语"),
        "it" => T("Italian", "Italiano", "Italienisch", "Italien", "Italiano", "Italiano", "イタリア語", "意大利语"),
        "ja" => T("Japanese", "Japonés", "Japanisch", "Japonais", "Japonês", "Giapponese", "日本語", "日语"),
        "zh" => T("Chinese (Simplified)", "Chino (simplificado)", "Chinesisch (vereinfacht)", "Chinois (simplifié)", "Chinês (simplificado)", "Cinese (semplificato)", "中国語（簡体字）", "简体中文"),
        "pt" => T("Portuguese (Brazil)", "Portugués (Brasil)", "Portugiesisch (Brasilien)", "Portugais (Brésil)", "Português (Brasil)", "Portoghese (Brasile)", "ポルトガル語 (ブラジル)", "葡萄牙语（巴西）"),
        _ => code
    };
    public static string LanguageSectionHint => T("Restarting Aldune applies the change to every window.", "Reiniciar Aldune aplica el cambio en todas las ventanas.",
        "Aldune neu starten, um die Änderung in allen Fenstern zu übernehmen.",
        "Redémarrer Aldune applique la modification à toutes les fenêtres.",
        "Reiniciar o Aldune aplica a mudança em todas as janelas.", "Riavviando Aldune la modifica si applica a ogni finestra.", "Aldune を再起動すると、変更がすべてのウィンドウに反映されます。", "重新启动 Aldune 后，更改会应用到所有窗口。");

    /// <summary>Shown under the language list once a language is picked: the change is saved but only applies after a restart.</summary>
    public static string LanguageRestartNotice => T("Language saved. Restart Aldune to see it in every window.", "Idioma guardado. Reinicia Aldune para verlo en todas las ventanas.",
        "Sprache gespeichert. Starte Aldune neu, um sie in allen Fenstern zu sehen.",
        "Langue enregistrée. Redémarrez Aldune pour la voir dans toutes les fenêtres.",
        "Idioma salvo. Reinicie o Aldune para vê-lo em todas as janelas.", "Lingua salvata. Riavvia Aldune per vederla in tutte le finestre.",
        "言語を保存しました。すべてのウィンドウに反映するには Aldune を再起動してください。", "语言已保存。重新启动 Aldune 后，所有窗口都会生效。");
    public static string RestartNowQuestion => T("Restart Aldune now?", "¿Reiniciar Aldune ahora?", "Aldune jetzt neu starten?", "Redémarrer Aldune maintenant ?", "Reiniciar o Aldune agora?", "Riavviare Aldune adesso?", "今すぐ Aldune を再起動しますか？", "现在重新启动 Aldune 吗？");

    public static string RestartNowButton => T("Restart now", "Reiniciar ahora", "Jetzt neu starten", "Redémarrer maintenant", "Reiniciar agora", "Riavvia ora", "今すぐ再起動", "立即重新启动");

    // --- Temas -----------------------------------------------------------------------------------

    public static string ThemesSectionTitle => T("Color theme", "Tema de color",
        "Farbthema", "Thème de couleurs", "Tema de cores", "Tema di colori", "カラーテーマ", "颜色主题");
    public static string ThemesSectionHint => T(
        "The theme sets the colors for new notes and the quick colors in each note's menu.",
        "El tema decide el color de las notas nuevas y los colores rápidos del menú de cada nota.",
        "Das Thema legt die Farben für neue Notizen und die Schnellfarben im Menü jeder Notiz fest.",
        "Le thème définit les couleurs des nouvelles notes et les couleurs rapides dans le menu de chaque note.",
        "O tema define as cores para novas notas e as cores rápidas no menu de cada nota.", "Il tema stabilisce i colori delle nuove note e i colori rapidi nel menu di ogni nota.", "テーマが、新しいノートの色と、各ノートのメニューにあるクイックカラーを決めます。", "主题决定新笔记的颜色，以及每条笔记菜单中的快捷颜色。");
    public static string ThemeNew => T("New", "Nuevo",
        "Neu", "Nouveau", "Novo", "Nuovo", "新規", "新建");
    public static string ThemeDuplicate => T("Duplicate", "Duplicar",
        "Duplizieren", "Dupliquer", "Duplicar", "Duplica", "複製", "复制");
    public static string ThemeEdit => T("Edit", "Editar",
        "Bearbeiten", "Modifier", "Editar", "Modifica", "編集", "编辑");
    public static string ThemeDeleteButton => T("Delete", "Eliminar",
        "Löschen", "Supprimer", "Excluir", "Elimina", "削除", "删除");
    public static string ThemeDeleteConfirm(string name) => T(
        $"Delete the theme \"{name}\"? Your notes keep their colors.",
        $"¿Eliminar el tema «{name}»? Tus notas conservan sus colores.",
        $"Das Thema \"{name}\" löschen? Deine Notizen behalten ihre Farben.",
        $"Supprimer le thème \"{name}\" ? Vos notes conservent leurs couleurs.",
        $"Excluir o tema \"{name}\"? Suas notas mantêm suas cores.", $"Eliminare il tema \"{name}\"? Le tue note mantengono i loro colori.", $"テーマ「{name}」を削除しますか？ ノートの色は変わりません。", $"要删除主题“{name}”吗？您的笔记会保留各自的颜色。");
    public static string ThemeCopyName(string name) => T($"{name} (copy)", $"{name} (copia)",
        $"{name} (Kopie)", $"{name} (copie)", $"{name} (cópia)", $"{name} (copia)", $"{name} (コピー)", $"{name}（副本）");
    public static string ThemeNewName => T("My theme", "Mi tema",
        "Mein Thema", "Mon thème", "Meu tema", "Il mio tema", "マイテーマ", "我的主题");
    public static string NewNoteToneLabel => T("New notes are", "Las notas nuevas son",
        "Neue Notizen sind", "Les nouvelles notes sont", "As novas notas são", "Le nuove note sono", "新しいノートの配色", "新笔记为");
    public static string ToneLight => T("Light", "Claras",
        "Hell", "Claires", "Claras", "Chiare", "ライト", "浅色");
    public static string ToneDark => T("Dark", "Oscuras",
        "Dunkel", "Sombres", "Escuras", "Scure", "ダーク", "深色");
    public static string ToneBoth => T("Both, alternating", "De los dos tipos, alternando",
        "Beide, abwechselnd", "Les deux, en alternance", "As duas, alternando", "Entrambe, alternate", "両方を交互に", "两者交替");
    public static string ColorAssignmentLabel => T("Color of new notes", "Color de las notas nuevas",
        "Farbe neuer Notizen", "Couleur des nouvelles notes", "Cor das novas notas", "Colore delle nuove note", "新しいノートの色", "新笔记的颜色");
    public static string AssignAvoidNeighbors => T(
        "Rotate, never the same as the one next to it (recommended)",
        "Rotar, sin repetir el de al lado (recomendado)",
        "Rotieren, nie dieselbe wie die daneben (empfohlen)",
        "En rotation, jamais la même que la voisine (recommandé)",
        "Rodar, nunca a mesma que a do lado (recomendado)", "A rotazione, mai uguale a quello accanto (consigliato)", "順番に切り替え、隣と同じ色にしない（おすすめ）", "轮换，且不与相邻的相同（推荐）");
    public static string AssignRotate => T("Rotate through the theme", "Rotar por el tema",
        "Durch das Thema rotieren", "Parcourir le thème en rotation", "Rodar pelo tema", "A rotazione nel tema", "テーマ内で順番に切り替える", "在主题中轮换");
    public static string AssignMostDistinct => T("The most different from the rest", "El más distinto del resto",
        "Die am meisten von den anderen abweichende",
        "La plus différente des autres",
        "A mais diferente das demais", "Il più diverso dagli altri", "他と最も違う色", "与其余颜色差别最大的");
    public static string AssignFixed => T("Always the same color", "Siempre el mismo color",
        "Immer dieselbe Farbe", "Toujours la même couleur", "Sempre a mesma cor", "Sempre lo stesso colore", "常に同じ色", "始终使用同一颜色");
    public static string ApplyThemeButton => T("Apply to existing notes…", "Aplicar a las notas existentes…",
        "Auf vorhandene Notizen anwenden…",
        "Appliquer aux notes existantes…",
        "Aplicar às notas existentes…", "Applica alle note esistenti…", "既存のノートに適用…", "应用到现有笔记…");
    public static string ApplyThemeConfirmTitle => T("Apply theme", "Aplicar tema",
        "Thema anwenden", "Appliquer le thème", "Aplicar tema", "Applica tema", "テーマを適用", "应用主题");
    public static string ApplyThemeConfirm(int count) => count == 1
        ? T("The color of your active note will change, even if you picked it by hand. It will sync to your other devices.",
            "Se cambiará el color de tu nota activa, aunque lo eligieras a mano. Se sincronizará a tus otros dispositivos.",
            "Die Farbe deiner aktiven Notiz wird geändert, auch wenn du sie selbst ausgewählt hast. Sie wird auf deine anderen Geräte synchronisiert.",
            "La couleur de votre note active sera modifiée, même si vous l'avez choisie manuellement. Elle sera synchronisée sur vos autres appareils.",
            "A cor da sua nota ativa será alterada, mesmo que você a tenha escolhido manualmente. Ela será sincronizada com seus outros dispositivos.", "Il colore della tua nota attiva cambierà, anche se l'hai scelto a mano. Si sincronizzerà con i tuoi altri dispositivi.", "アクティブなノートの色が変わります。手動で選んだ色も同様です。他のデバイスにも同期されます。", "您当前活动笔记的颜色将会改变，即使是您手动选择的颜色。该更改将同步到您的其他设备。")
        : T($"The color of your {count} active notes will change, including colors you picked by hand. It will sync to your other devices.",
            $"Se cambiará el color de tus {count} notas activas, incluidos los que elegiste a mano. Se sincronizará a tus otros dispositivos.",
            $"Die Farbe deiner {count} aktiven Notizen wird geändert, einschließlich der von dir selbst ausgewählten. Sie werden auf deine anderen Geräte synchronisiert.",
            $"La couleur de vos {count} notes actives sera modifiée, y compris celles que vous avez choisies manuellement. Elles seront synchronisées sur vos autres appareils.",
            $"A cor das suas {count} notas ativas será alterada, incluindo as que você escolheu manualmente. Elas serão sincronizadas com seus outros dispositivos.", $"Il colore delle tue {count} note attive cambierà, compresi i colori scelti a mano. Si sincronizzerà con i tuoi altri dispositivi.", $"{count} 件のアクティブなノートの色が変わります。手動で選んだ色も含まれます。他のデバイスにも同期されます。", $"您的 {count} 条活动笔记的颜色将会改变，包括您手动选择的颜色。该更改将同步到您的其他设备。");

    public static string ThemeEditorTitle => T("Edit theme", "Editar tema",
        "Thema bearbeiten", "Modifier le thème", "Editar tema", "Modifica tema", "テーマを編集", "编辑主题");
    public static string ThemeEditorNewTitle => T("New theme", "Nuevo tema",
        "Neues Thema", "Nouveau thème", "Novo tema", "Nuovo tema", "新しいテーマ", "新主题");
    public static string ThemeEditorNameLabel => T("Name", "Nombre",
        "Name", "Nom", "Nome", "Nome", "名前", "名称");
    public static string ThemeDarkColors => T("Dark (light text)", "Oscuros (texto claro)",
        "Dunkel (heller Text)", "Sombres (texte clair)", "Escuras (texto claro)", "Scuro (testo chiaro)", "ダーク (明るい文字)", "深色（浅色文字）");
    public static string ThemeLightColors => T("Light (dark text)", "Claros (texto oscuro)",
        "Hell (dunkler Text)", "Claires (texte foncé)", "Claras (texto escuro)", "Chiaro (testo scuro)", "ライト (暗い文字)", "浅色（深色文字）");
    public static string ThemeAddColor => T("Add color", "Añadir color",
        "Farbe hinzufügen", "Ajouter une couleur", "Adicionar cor", "Aggiungi colore", "色を追加", "添加颜色");
    public static string ThemeMoveLeft => T("Move left", "Mover a la izquierda",
        "Nach links verschieben", "Déplacer à gauche", "Mover para a esquerda", "Sposta a sinistra", "左へ移動", "左移");
    public static string ThemeMoveRight => T("Move right", "Mover a la derecha",
        "Nach rechts verschieben", "Déplacer à droite", "Mover para a direita", "Sposta a destra", "右へ移動", "右移");
    public static string ThemeRemoveColor => T("Remove", "Quitar",
        "Entfernen", "Supprimer", "Remover", "Rimuovi", "削除", "移除");
    public static string ThemeEditorEmpty => T("Add at least one color.", "Añade al menos un color.",
        "Füge mindestens eine Farbe hinzu.", "Ajoutez au moins une couleur.", "Adicione pelo menos uma cor.", "Aggiungi almeno un colore.", "色を少なくとも 1 つ追加してください。", "请至少添加一种颜色。");

    /// <summary>Los de serie se traducen; los propios se enseñan con el nombre que les dio el usuario.</summary>
    internal static string ThemeDisplayName(Aldune.Core.NoteTheme theme) => theme.Id switch
    {
        Aldune.Core.NoteThemes.ClassicId => T("Classic", "Clásico",
            "Klassisch", "Classique", "Clássico", "Classico", "クラシック", "经典"),
        Aldune.Core.NoteThemes.SereneId => T("Serene", "Sereno",
            "Ruhig", "Serein", "Sereno", "Sereno", "セレーン", "宁静"),
        Aldune.Core.NoteThemes.GrayId => T("Graphite", "Grafito",
            "Graphit", "Graphite", "Grafite", "Grafite", "グラファイト", "石墨"),
        Aldune.Core.NoteThemes.PastelId => T("Pastel", "Pastel",
            "Pastell", "Pastel", "Pastel", "Pastello", "パステル", "粉彩"),
        Aldune.Core.NoteThemes.AutumnId => T("Autumn", "Otoño",
            "Herbst", "Automne", "Outono", "Autunno", "オータム", "秋日"),
        Aldune.Core.NoteThemes.OceanId => T("Ocean", "Océano",
            "Ozean", "Océan", "Oceano", "Oceano", "オーシャン", "海洋"),
        Aldune.Core.NoteThemes.AldunePaletteId => T("Aldune", "Aldune", "Aldune", "Aldune", "Aldune", "Aldune", "Aldune", "Aldune"),
        Aldune.Core.NoteThemes.JewelId => T("Jewel", "Joya",
            "Juwel", "Joyau", "Joia", "Gioiello", "ジュエル", "宝石"),
        Aldune.Core.NoteThemes.XpId => T("XP", "XP", "XP", "XP", "XP", "XP", "XP", "XP"),
        _ => theme.Name,
    };

    public static string QuickHelpTitle => T("Quick help", "Ayuda rápida",
        "Schnellhilfe", "Aide rapide", "Ajuda rápida", "Guida rapida", "クイックヘルプ", "快速帮助");
    public static string QuickHelpHover => T("• Hover over the screen edge to fan out the notes.", "• Pasa el ratón por el borde de la pantalla para desplegar las notas.",
        "• Bewege die Maus zum Bildschirmrand, um die Notizen aufzufächern.",
        "• Survolez le bord de l'écran pour déployer les notes.",
        "• Passe o mouse pela borda da tela para expandir as notas.", "• Passa il mouse sul bordo dello schermo per aprire a ventaglio le note.", "• 画面の端にマウスを重ねると、ノートが扇状に広がります。", "• 把鼠标悬停在屏幕边缘，笔记就会像扇子一样展开。");
    public static string QuickHelpDrag => T("• Click a tab to open that note; drag the note window to move it — it will remember the spot.", "• Haz clic en una pestaña para abrir esa nota; arrastra la ventana de la nota para moverla — recordará el sitio.",
        "• Klicke auf eine Registerkarte, um die Notiz zu öffnen; ziehe das Notizfenster, um es zu verschieben — der Platz wird gespeichert.",
        "• Cliquez sur un onglet pour ouvrir la note ; faites glisser la fenêtre de la note pour la déplacer — elle mémorisera la position.",
        "• Clique em uma aba para abrir a nota; arraste a janela da nota para movê-la — ela vai lembrar o lugar.", "• Fai clic su una scheda per aprire quella nota; trascina la finestra della nota per spostarla — ricorderà il punto.", "• タブをクリックするとそのノートが開きます。ノートのウィンドウをドラッグして動かすと、その位置を覚えます。", "• 点击标签页即可打开对应的笔记；拖动笔记窗口即可移动，它会记住位置。");
    public static string QuickHelpRightClick => T("• Right-click a tab: change color, archive, or send to trash without opening it.", "• Clic derecho en una pestaña: cambiar color, archivar o tirar a la papelera sin abrirla.",
        "• Rechtsklick auf eine Registerkarte: Farbe ändern, archivieren oder in den Papierkorb verschieben, ohne sie zu öffnen.",
        "• Clic droit sur un onglet : changer la couleur, archiver ou mettre à la corbeille sans l'ouvrir.",
        "• Clique com o botão direito em uma aba: mudar cor, arquivar ou enviar para a lixeira sem abri-la.", "• Clic destro su una scheda: cambia colore, archivia o manda nel cestino senza aprirla.", "• タブを右クリック: ノートを開かずに、色の変更、アーカイブ、ごみ箱への移動ができます。", "• 右键点击标签页：无需打开笔记，即可更改颜色、归档或移到回收站。");
    public static string SettingsPageGeneral => T("General", "General",
        "Allgemein", "Général", "Geral", "Generale", "全般", "常规");
    public static string SettingsPageAppearance => T("Appearance", "Aspecto",
        "Aussehen", "Apparence", "Aparência", "Aspetto", "外観", "外观");
    // Mismo nombre que la pestaña de Android (SETTINGS_PARITY.md).
    public static string SettingsPageNotes => T("Notes", "Notas",
        "Notizen", "Notes", "Notas", "Note", "ノート", "笔记");
    public static string SettingsPageSounds => T("Sounds", "Sonidos", "Töne", "Sons", "Sons", "Suoni", "サウンド", "声音");
    public static string SettingsPageDock => T("Dock and screens", "Dock y pantallas",
        "Dock und Bildschirme", "Dock et écrans", "Dock e telas", "Dock e schermi", "ドックと画面", "程序坞和屏幕");
    public static string SettingsPageColors => T("Note colors", "Colores de notas",
        "Notizfarben", "Couleurs des notes", "Cores das notas", "Colori delle note", "ノートの色", "笔记颜色");
    public static string SettingsPageSync => T("Sync", "Sincronización",
        "Synchronisierung", "Synchronisation", "Sincronização", "Sincronizzazione", "同期", "同步");
    public static string SettingsPageHelp => T("Help", "Ayuda",
        "Hilfe", "Aide", "Ajuda", "Aiuto", "ヘルプ", "帮助");
    public static string SettingsPageAbout => T("About", "Acerca de",
        "Info", "À propos", "Sobre", "Informazioni", "情報", "关于");
    // Group headings inside a Settings page: a long page reads as a few named blocks instead of one flat run of switches.
    public static string SettingsGroupShortcuts => T("Keyboard shortcuts", "Atajos de teclado",
        "Tastenkürzel", "Raccourcis clavier", "Atalhos de teclado", "Scorciatoie da tastiera", "キーボードショートカット", "键盘快捷键");
    public static string SettingsGroupUpdates => T("Updates", "Actualizaciones",
        "Updates", "Mises à jour", "Atualizações", "Aggiornamenti", "アップデート", "更新");
    public static string SettingsGroupDockPlace => T("Where the dock goes", "Dónde va el dock",
        "Wo das Dock sitzt", "Où se place le dock", "Onde fica o dock", "Dove sta il dock", "ドックの位置", "程序坞的位置");
    public static string SettingsGroupWriting => T("Writing", "Escritura",
        "Schreiben", "Écriture", "Escrita", "Scrittura", "入力", "书写");
    public static string SettingsGroupDockViews => T("Views", "Vistas",
        "Ansichten", "Vues", "Exibições", "Viste", "ビュー", "视图");
    public static string SettingsGroupDockBehavior => T("Behavior", "Comportamiento",
        "Verhalten", "Comportement", "Comportamento", "Comportamento", "動作", "行为");
    public static string QuickHelpKeyboardGroup => T("Without the mouse", "Sin ratón", "Ohne Maus", "Sans souris", "Sem mouse", "Senza il mouse", "マウスなしで操作", "不使用鼠标");
    public static string QuickHelpKeyboardManagerOn(string combo) =>
        T($"• {combo} opens the list of notes: Tab or the arrow keys move between notes, Enter opens one, Space selects it.",
          $"• {combo} abre la lista de notas: Tab o las flechas se mueven entre notas, Intro abre una y Espacio la marca.",
          $"• {combo} öffnet die Notizenliste: Tab oder die Pfeiltasten wechseln zwischen Notizen, Eingabe öffnet eine, Leertaste markiert sie.",
          $"• {combo} ouvre la liste des notes : Tab ou les flèches passent d'une note à l'autre, Entrée en ouvre une, Espace la sélectionne.",
          $"• {combo} abre a lista de notas: Tab ou as setas se movem entre notas, Enter abre uma e Espaço a seleciona.", $"• {combo} apre l'elenco delle note: Tab o i tasti freccia si spostano tra le note, Invio ne apre una, Spazio la seleziona.", $"• {combo} でノート一覧を開きます。Tab または矢印キーでノート間を移動し、Enter で開き、Space で選択します。", $"• {combo} 打开笔记列表：Tab 或方向键在笔记之间移动，Enter 打开一条，空格键选中它。");
    public static string QuickHelpKeyboardManagerOff => T(
        "• To open the list of notes from the keyboard, turn on “Open the notes list with a keyboard shortcut” above, or use the tray icon.",
        "• Para abrir la lista de notas con el teclado, activa arriba «Abrir la lista de notas con un atajo de teclado» o usa el icono de la bandeja.",
        "• Um die Notizenliste per Tastatur zu öffnen, aktiviere oben „Notizenliste mit Tastenkombination öffnen“ oder nutze das Taskleistensymbol.",
        "• Pour ouvrir la liste des notes au clavier, activez plus haut « Ouvrir la liste des notes avec un raccourci clavier » ou utilisez l'icône de la barre d'état.",
        "• Para abrir a lista de notas pelo teclado, ative acima «Abrir a lista de notas com um atalho de teclado» ou use o ícone da bandeja.", "• Per aprire l'elenco delle note da tastiera, attiva sopra “Apri l'elenco delle note con una scorciatoia da tastiera”, oppure usa l'icona nell'area di notifica.", "• キーボードからノート一覧を開くには、上の「キーボードショートカットでノート一覧を開く」をオンにするか、トレイのアイコンを使ってください。", "• 若要用键盘打开笔记列表，请开启上面的“用键盘快捷键打开笔记列表”，或使用托盘图标。");
    public static string QuickHelpKeyboardDock => T(
        "• Ctrl+Alt+D puts the keyboard on the dock: Up and Down move between tabs, Enter opens the note, Tab reaches the buttons below and Esc gives the keyboard back.",
        "• Ctrl+Alt+D pone el teclado en el dock: Arriba y Abajo pasan de una pestaña a otra, Intro abre la nota, Tab llega a los botones de abajo y Esc devuelve el teclado.",
        "• Strg+Alt+D legt die Tastatur auf das Dock: Pfeil nach oben und unten wechseln zwischen den Reitern, Eingabe öffnet die Notiz, Tab erreicht die Schaltflächen darunter und Esc gibt die Tastatur zurück.",
        "• Ctrl+Alt+D donne le clavier au dock : Haut et Bas passent d'un onglet à l'autre, Entrée ouvre la note, Tab atteint les boutons du bas et Échap rend le clavier.",
        "• Ctrl+Alt+D leva o teclado ao dock: Cima e Baixo passam de uma aba a outra, Enter abre a nota, Tab chega aos botões de baixo e Esc devolve o teclado.", "• Ctrl+Alt+D porta la tastiera sul dock: Su e Giù si spostano tra le schede, Invio apre la nota, Tab raggiunge i pulsanti in basso ed Esc restituisce la tastiera.", "• Ctrl+Alt+D でキーボード操作をドックに移します。上下キーでタブを移動し、Enter でノートを開き、Tab で下のボタンに移動し、Esc でキーボード操作を戻します。", "• Ctrl+Alt+D 把键盘焦点移到程序坞：上、下键在标签页之间移动，Enter 打开笔记，Tab 到达下方的按钮，Esc 归还键盘焦点。");
    public static string QuickHelpKeyboardZoom => T(
        "• In a note, Ctrl + mouse wheel (or Ctrl + plus / minus, Ctrl + 0 to reset) zooms its text. In Settings, “Text size” enlarges the whole app.",
        "• En una nota, Ctrl + rueda del ratón (o Ctrl + más / menos, Ctrl + 0 para volver) amplía su texto. En Ajustes, «Tamaño del texto» agranda toda la aplicación.",
        "• In einer Notiz zoomt Strg + Mausrad (oder Strg + Plus / Minus, Strg + 0 zum Zurücksetzen) den Text. In den Einstellungen vergrößert „Textgröße“ die ganze App.",
        "• Dans une note, Ctrl + molette (ou Ctrl + plus / moins, Ctrl + 0 pour revenir) agrandit son texte. Dans les paramètres, « Taille du texte » agrandit toute l'application.",
        "• Em uma nota, Ctrl + roda do mouse (ou Ctrl + mais / menos, Ctrl + 0 para voltar) amplia o texto. Em Ajustes, «Tamanho do texto» aumenta todo o aplicativo.", "• In una nota, Ctrl + rotellina del mouse (oppure Ctrl + più / meno, Ctrl + 0 per reimpostare) ingrandisce il suo testo. Nelle Impostazioni, “Dimensione del testo” ingrandisce tutta l'app.", "• ノートの中では、Ctrl + マウスホイール（または Ctrl + プラス / マイナス、Ctrl + 0 でリセット）でテキストを拡大縮小できます。設定の「文字サイズ」では、アプリ全体が大きくなります。", "• 在笔记中，按住 Ctrl 滚动鼠标滚轮（或 Ctrl + 加号 / 减号，Ctrl + 0 重置）可缩放其文字。在设置中，“文字大小”会放大整个应用。");
    public static string QuickHelpKeyboardFocus => T(
        "• Tab moves between buttons and a ring shows where you are; Space or Enter presses. Colors are chosen with the arrow keys and Space. With a Windows high-contrast theme, Aldune uses its colors.",
        "• Tab pasa de un botón a otro y un anillo marca dónde estás; Espacio o Intro pulsa. Los colores se eligen con las flechas y Espacio. Con un tema de alto contraste de Windows, Aldune usa sus colores.",
        "• Tab wechselt zwischen Schaltflächen, ein Ring zeigt, wo du bist; Leertaste oder Eingabe drückt. Farben wählst du mit den Pfeiltasten und der Leertaste. Mit einem Windows-Kontrastdesign nutzt Aldune dessen Farben.",
        "• Tab passe d'un bouton à l'autre et un anneau montre où vous êtes ; Espace ou Entrée appuie. Les couleurs se choisissent avec les flèches et Espace. Avec un thème à contraste élevé de Windows, Aldune utilise ses couleurs.",
        "• Tab passa de um botão a outro e um anel mostra onde você está; Espaço ou Enter aciona. As cores se escolhem com as setas e Espaço. Com um tema de alto contraste do Windows, o Aldune usa as cores dele.", "• Tab si sposta tra i pulsanti e un anello mostra dove sei; Spazio o Invio premono. I colori si scelgono con i tasti freccia e Spazio. Con un tema Windows ad alto contrasto, Aldune usa i suoi colori.", "• Tab でボタン間を移動すると、リングで現在位置が分かります。Space または Enter で押します。色は矢印キーと Space で選びます。Windows のハイコントラスト テーマでは、Aldune はそのテーマの色を使います。", "• Tab 在按钮之间移动，并用一个圆环显示您所在的位置；空格键或 Enter 按下。颜色用方向键和空格键选择。使用 Windows 高对比度主题时，Aldune 会采用该主题的颜色。");
    public static string QuickHelpDockGroup => T("The dock", "El dock",
        "Das Dock", "Le dock", "O dock", "Il dock", "ドック", "程序坞");
    public static string QuickHelpNotesGroup => T("Notes", "Notas",
        "Notizen", "Notes", "Notas", "Note", "ノート", "笔记");
    public static string QuickHelpTasksGroup => T("Tasks and lists", "Tareas y listas",
        "Aufgaben und Listen", "Tâches et listes", "Tarefas e listas", "Attività ed elenchi", "タスクとリスト", "任务和列表");
    public static string QuickHelpSyncGroup => T("Sync", "Sincronización",
        "Synchronisierung", "Synchronisation", "Sincronização", "Sincronizzazione", "同期", "同步");
    public static string QuickHelpTask => T("• Ctrl+L turns a line into a task. Click the checkbox (or press Ctrl+Enter) to check it off, and Enter keeps the list going on its own.", "• Ctrl+L convierte una línea en tarea. Haz clic en la casilla (o pulsa Ctrl+Enter) para marcarla, y Enter sigue la lista sola.",
        "• Ctrl+L verwandelt eine Zeile in eine Aufgabe. Klicke auf das Kästchen (oder drücke Ctrl+Enter), um sie abzuhaken, und Enter setzt die Liste selbst fort.",
        "• Ctrl+L transforme une ligne en tâche. Cliquez sur la case (ou appuyez sur Ctrl+Enter) pour la cocher, et Enter continue la liste tout seul.",
        "• Ctrl+L converte uma linha em tarefa. Clique na caixa (ou pressione Ctrl+Enter) para marcá-la, e Enter continua a lista sozinha.", "• Ctrl+L trasforma una riga in un'attività. Fai clic sulla casella (o premi Ctrl+Invio) per spuntarla, e Invio continua l'elenco da solo.", "• Ctrl+L で行をタスクに変えます。チェックボックスをクリック（または Ctrl+Enter）で完了にでき、Enter でリストが自動的に続きます。", "• Ctrl+L 把一行变成任务。点击复选框（或按 Ctrl+Enter）即可勾选，按 Enter 会自动延续列表。");
    public static string QuickHelpBullets => T("• Ctrl+Shift+L makes a bulleted list. Tab and Shift+Tab indent a line, for subtasks.", "• Ctrl+Shift+L hace una lista con viñetas. Tab y Mayús+Tab sangran la línea, para subtareas.",
        "• Ctrl+Shift+L erstellt eine Liste mit Aufzählungszeichen. Tab und Shift+Tab rücken eine Zeile ein, für Unteraufgaben.",
        "• Ctrl+Shift+L crée une liste à puces. Tab et Shift+Tab indentent une ligne, pour les sous-tâches.",
        "• Ctrl+Shift+L faz uma lista com marcadores. Tab e Shift+Tab recuam a linha, para subtarefas.", "• Ctrl+Maiusc+L crea un elenco puntato. Tab e Maiusc+Tab rientrano una riga, per le sottoattività.", "• Ctrl+Shift+L で箇条書きにします。Tab と Shift+Tab で行のインデントを変えると、サブタスクになります。", "• Ctrl+Shift+L 创建项目符号列表。Tab 和 Shift+Tab 缩进一行，用于子任务。");
    public static string QuickHelpLists => T("• For a list you reuse, like the shopping list: ⋯ > Uncheck all, or Remove checked tasks. In Settings, checked tasks can move to the end. Pasting a Markdown list (- [ ]) brings its checkboxes.", "• Para una lista que se repite, como la de la compra: ⋯ > Desmarcar todas, o Borrar las tareas hechas. En Ajustes, las hechas pueden bajar al final. Pegar una lista de Markdown (- [ ]) trae sus casillas.",
        "• Für eine Liste, die du immer wieder verwendest, wie die Einkaufsliste: ⋯ > Alle abhaken rückgängig machen oder Abgehakte Aufgaben entfernen. In den Einstellungen können abgehakte Aufgaben ans Ende verschoben werden. Das Einfügen einer Markdown-Liste (- [ ]) bringt ihre Kontrollkästchen mit.",
        "• Pour une liste réutilisable, comme la liste de courses : ⋯ > Décocher tout ou Supprimer les tâches cochées. Dans les paramètres, les tâches cochées peuvent passer en bas. Coller une liste Markdown (- [ ]) importe ses cases.",
        "• Para uma lista que você reutiliza, como a lista de compras: ⋯ > Desmarcar todas ou Remover tarefas concluídas. Em Configurações, as concluídas podem ir para o final. Colar uma lista Markdown (- [ ]) traz suas caixinhas.", "• Per un elenco che riutilizzi, come la lista della spesa: ⋯ > Deseleziona tutto, oppure Rimuovi le attività completate. Nelle Impostazioni, le attività completate possono andare in fondo. Incollando un elenco Markdown (- [ ]) arrivano anche le sue caselle.", "• 買い物リストのように繰り返し使うリストには、⋯ > すべてのチェックを外す、または 完了したタスクを削除 を使います。設定で、チェックしたタスクを末尾に移動させることもできます。Markdown のリスト (- [ ]) を貼り付けると、チェックボックスも反映されます。", "• 对于会重复使用的列表，比如购物清单：⋯ > 取消全部勾选，或删除已勾选的任务。在设置中，已勾选的任务可以移到末尾。粘贴 Markdown 列表 (- [ ]) 时，复选框也会一并带入。");
    public static string QuickHelpReminder => T("• ⋯ > Reminder notifies you at a set time, and the notice lists what's still to do.", "• ⋯ > Recordatorio te avisa a una hora, y el aviso dice qué tareas faltan.",
        "• ⋯ > Erinnerung benachrichtigt dich zu einer festgelegten Zeit, und die Benachrichtigung listet auf, was noch zu erledigen ist.",
        "• ⋯ > Rappel vous avertit à une heure définie, et la notification liste ce qu'il reste à faire.",
        "• ⋯ > Lembrete avisa você em um horário definido, e o aviso lista o que ainda falta fazer.", "• ⋯ > Promemoria ti avvisa a un'ora stabilita, e l'avviso elenca ciò che resta da fare.", "• ⋯ > リマインダーで、指定した時刻に通知されます。通知には残りの項目が一覧表示されます。", "• ⋯ > 提醒会在设定的时间通知您，通知中会列出尚未完成的内容。");
    public static string QuickHelpMoveLine => T("• Alt+Up/Down moves the current line up or down — handy for reordering a checklist.", "• Alt+Arriba/Abajo sube o baja la línea del cursor — útil para reordenar una lista de tareas.",
        "• Alt+Auf/Ab verschiebt die aktuelle Zeile nach oben oder unten — praktisch zum Umsortieren einer Checkliste.",
        "• Alt+Haut/Bas déplace la ligne actuelle vers le haut ou le bas — pratique pour réordonner une liste.",
        "• Alt+Cima/Baixo move a linha atual para cima ou para baixo — útil para reordenar uma lista de tarefas.", "• Alt+Su/Giù sposta la riga corrente in su o in giù — utile per riordinare una lista di controllo.", "• Alt+上/下で現在の行を上下に移動できます。チェックリストの並べ替えに便利です。", "• Alt+上/下 可上下移动当前行——整理清单时很方便。");
    public static string QuickHelpMenu => T("• The ⋯ button on a note: tasks, reminder, color, “always on top,” password, tags, export, archive and trash.", "• El botón ⋯ de una nota: tareas, recordatorio, color, «siempre encima», contraseña, etiquetas, exportar, archivar y papelera.",
        "• Die Schaltfläche ⋯ einer Notiz: Aufgaben, Erinnerung, Farbe, „Immer im Vordergrund“, Passwort, Tags, Exportieren, Archivieren und Papierkorb.",
        "• Le bouton ⋯ d'une note : tâches, rappel, couleur, « toujours au premier plan », mot de passe, étiquettes, exporter, archiver et corbeille.",
        "• O botão ⋯ de uma nota: tarefas, lembrete, cor, “sempre visível”, senha, etiquetas, exportar, arquivar e lixeira.", "• Il pulsante ⋯ di una nota: attività, promemoria, colore, “sempre in primo piano”, password, etichette, esportazione, archivio e cestino.", "• ノートの ⋯ ボタン: タスク、リマインダー、色、「常に手前に表示」、パスワード、タグ、エクスポート、アーカイブ、ごみ箱。", "• 笔记上的 ⋯ 按钮：任务、提醒、颜色、“始终置顶”、密码、标签、导出、归档和回收站。");
    public static string QuickHelpEscape => T("• Esc closes the open note without losing what you wrote (it autosaves).", "• Esc cierra la nota abierta sin perder lo escrito (se guarda solo).",
        "• Esc schließt die geöffnete Notiz, ohne das Geschriebene zu verlieren (wird automatisch gespeichert).",
        "• Esc ferme la note ouverte sans perdre ce que vous avez écrit (sauvegarde automatique).",
        "• Esc fecha a nota aberta sem perder o que foi escrito (salva automaticamente).", "• Esc chiude la nota aperta senza perdere ciò che hai scritto (salva da sola).", "• Esc で、書いた内容を失わずに開いているノートを閉じます（自動保存されます）。", "• Esc 关闭已打开的笔记，不会丢失您写的内容（会自动保存）。");
    public static string QuickHelpHotkeyOn(string combo) =>
        T($"• {combo} creates a new note from anywhere.", $"• {combo} crea una nota nueva desde cualquier sitio.",
            $"• {combo} erstellt eine neue Notiz von überall.",
            $"• {combo} crée une nouvelle note depuis n'importe où.",
            $"• {combo} cria uma nova nota de qualquer lugar.", $"• {combo} crea una nuova nota da qualsiasi punto.", $"• {combo} で、どこからでも新しいノートを作成できます。", $"• {combo} 可在任何地方创建新笔记。");
    public static string QuickHelpHotkeyOff => T("• The keyboard shortcut is off; turn it on above to create notes without going to the edge.", "• El atajo de teclado está desactivado; actívalo arriba para crear notas sin ir al borde.",
        "• Das Tastaturkürzel ist deaktiviert; aktiviere es oben, um Notizen zu erstellen, ohne zum Rand zu gehen.",
        "• Le raccourci clavier est désactivé ; activez-le ci-dessus pour créer des notes sans aller au bord.",
        "• O atalho de teclado está desativado; ative-o acima para criar notas sem ir até a borda.", "• La scorciatoia da tastiera è disattivata; attivala sopra per creare note senza andare al bordo.", "• キーボードショートカットはオフです。画面の端に行かずにノートを作成するには、上でオンにしてください。", "• 键盘快捷键已关闭；在上面开启它，即可无需移到屏幕边缘就创建笔记。");
    public static string QuickHelpTray => T("• The tray icon opens the notes manager and these settings.", "• El icono de la bandeja abre el gestor de notas y estos ajustes.",
        "• Das Taskleistensymbol öffnet den Notizenmanager und diese Einstellungen.",
        "• L'icône de la barre des tâches ouvre le gestionnaire de notes et ces paramètres.",
        "• O ícone da bandeja abre o gerenciador de notas e estas configurações.", "• L'icona nell'area di notifica apre il gestore delle note e queste impostazioni.", "• トレイのアイコンから、ノート管理とこの設定を開けます。", "• 托盘图标可打开笔记管理器和这些设置。");
    public static string QuickHelpHideDock => T(
        "• Ctrl+Alt+H hides the dock and brings it back — handy for fullscreen videos Windows doesn't report as such. The tray menu has the same switch.",
        "• Ctrl+Alt+H oculta el dock y lo devuelve — útil para vídeos a pantalla completa que Windows no reporta como tales. El menú de la bandeja tiene el mismo interruptor.",
        "• Ctrl+Alt+H blendet das Dock aus und wieder ein — praktisch für Vollbildvideos, die Windows nicht als solche erkennt. Das Taskleistenmenü hat denselben Schalter.",
        "• Ctrl+Alt+H masque le dock et le restaure — pratique pour les vidéos en plein écran que Windows ne signale pas comme telles. Le menu de la barre des tâches possède le même commutateur.",
        "• Ctrl+Alt+H oculta o dock e o exibe novamente — útil para vídeos em tela cheia que Windows não detecta como tal. O menu da bandeja tem o mesmo interruptor.", "• Ctrl+Alt+H nasconde il dock e lo riporta — utile per i video a schermo intero che Windows non segnala come tali. Il menu dell'icona ha lo stesso interruttore.", "• Ctrl+Alt+H でドックを隠したり、再び表示したりできます。Windows が全画面と認識しない動画に便利です。トレイのメニューにも同じスイッチがあります。", "• Ctrl+Alt+H 隐藏程序坞并可将其恢复——适合 Windows 未识别为全屏的视频。托盘菜单里有相同的开关。");
    public static string QuickHelpDockMenus => T(
        "• Right-click the dock buttons for views, tags, notes from the clipboard, settings and Keep dock open.",
        "• Clic derecho en los botones del dock para ver vistas, etiquetas, notas desde el portapapeles, Ajustes y Mantener el dock abierto.",
        "• Rechtsklick auf die Dock-Schaltflächen für Ansichten, Tags, Notizen aus der Zwischenablage, Einstellungen und Dock offen halten.",
        "• Clic droit sur les boutons du dock pour les vues, les étiquettes, les notes depuis le presse-papiers, les paramètres et Garder le dock ouvert.",
        "• Clique com o botão direito nos botões do dock para ver vistas, etiquetas, notas da área de transferência, Configurações e Manter o dock aberto.", "• Clic destro sui pulsanti del dock per viste, etichette, note dagli appunti, impostazioni e Mantieni il dock aperto.", "• ドックのボタンを右クリックすると、表示、タグ、クリップボードからのノート、設定、ドックを開いたままにする、が使えます。", "• 右键点击程序坞按钮可使用视图、标签、来自剪贴板的笔记、设置和保持程序坞展开。");
    public static string QuickHelpAutoHideTasks => T(
        "• Completed tasks can disappear automatically after the delay configured in Settings.",
        "• Las tareas completadas pueden desaparecer automáticamente tras el plazo configurado en Ajustes.",
        "• Abgehakte Aufgaben können nach der in den Einstellungen konfigurierten Verzögerung automatisch verschwinden.",
        "• Les tâches cochées peuvent disparaître automatiquement après le délai configuré dans les paramètres.",
        "• As tarefas concluídas podem desaparecer automaticamente após o prazo configurado em Configurações.", "• Le attività completate possono sparire automaticamente dopo il ritardo configurato nelle Impostazioni.", "• 完了したタスクは、設定で指定した時間が過ぎると自動的に消えるようにできます。", "• 已完成的任务可在设置中指定的延迟后自动消失。");
    public static string QuickHelpConflicts => T(
        "• Sync conflicts can be reviewed in Settings; restore the losing version or dismiss the record.",
        "• Los conflictos de sincronización se revisan en Ajustes; puedes restaurar la versión perdedora o descartar el registro.",
        "• Synchronisierungskonflikte können in den Einstellungen überprüft werden; stelle die unterlegene Version wieder her oder verwerfe den Eintrag.",
        "• Les conflits de synchronisation peuvent être examinés dans les paramètres ; restaurez la version perdante ou ignorez l'enregistrement.",
        "• Os conflitos de sincronização podem ser revisados em Configurações; restaure a versão perdedora ou descarte o registro.", "• I conflitti di sincronizzazione si possono rivedere nelle Impostazioni; ripristina la versione perdente oppure scarta il record.", "• 同期の競合は設定で確認できます。採用されなかったバージョンを復元するか、記録を破棄してください。", "• 同步冲突可在设置中查看；恢复落选的版本或忽略该记录。");
    public static string QuickHelpSync => T("• Sync now is available in the dock; automatic sync can be enabled in Settings.", "• Puedes sincronizar desde el dock y activar la sincronización automática en Ajustes.",
        "• Jetzt synchronisieren ist im Dock verfügbar; die automatische Synchronisierung kann in den Einstellungen aktiviert werden.",
        "• Synchroniser maintenant est disponible dans le dock ; la synchronisation automatique peut être activée dans les paramètres.",
        "• Sincronizar agora está disponível no dock; a sincronização automática pode ser ativada em Configurações.", "• Sincronizza ora è disponibile nel dock; la sincronizzazione automatica si può attivare nelle Impostazioni.", "• 「今すぐ同期」はドックにあります。自動同期は設定でオンにできます。", "• 程序坞中提供“立即同步”；自动同步可在设置中开启。");
    public static string QuickHelpSearch => T("• In Manage notes, Ctrl+F focuses the search box and selects the current search.", "• En Gestionar notas, Ctrl+F enfoca la búsqueda y selecciona el texto actual.",
        "• In Notizen verwalten setzt Ctrl+F den Fokus auf das Suchfeld und markiert die aktuelle Suche.",
        "• Dans Gérer les notes, Ctrl+F met le focus sur la zone de recherche et sélectionne la recherche actuelle.",
        "• Em Gerenciar notas, Ctrl+F foca a caixa de pesquisa e seleciona a busca atual.", "• In Gestisci le note, Ctrl+F porta il cursore sulla casella di ricerca e seleziona la ricerca corrente.", "• 「ノートを管理」では、Ctrl+F で検索ボックスにフォーカスし、現在の検索を選択します。", "• 在“管理笔记”中，Ctrl+F 会聚焦搜索框并选中当前搜索内容。");
    public static string QuickHelpAutoScroll => T(
        "• Middle-click on a long list or note turns on autoscroll: the view follows the cursor on its own; another click stops it.",
        "• El clic central sobre una lista larga o una nota activa el autodesplazamiento: la vista sigue al cursor sola; otro clic lo apaga.",
        "• Ein mittlerer Mausklick auf eine lange Liste oder Notiz aktiviert das automatische Scrollen: Die Ansicht folgt dem Cursor automatisch; ein weiterer Klick hält es an.",
        "• Un clic du milieu sur une longue liste ou une note active le défilement automatique : la vue suit le curseur toute seule ; un autre clic l'arrête.",
        "• O clique do meio em uma lista longa ou nota ativa a rolagem automática: a visualização segue o cursor sozinha; outro clique a desliga.", "• Il clic con il tasto centrale su un elenco o una nota lunga attiva lo scorrimento automatico: la vista segue il cursore da sola; un altro clic lo ferma.", "• 長いリストやノートでホイールをクリックすると、オートスクロールがオンになります。カーソルに合わせて表示が自動で動き、もう一度クリックすると止まります。", "• 在较长的列表或笔记上按下鼠标中键会开启自动滚动：视图会自行跟随光标移动；再次点击即可停止。");

    public static string MinimizeWindowTooltip => T("Minimize", "Minimizar",
        "Minimieren", "Réduire", "Minimizar", "Riduci a icona", "最小化", "最小化");
    public static string MaximizeWindowTooltip => T("Maximize", "Maximizar",
        "Maximieren", "Agrandir", "Maximizar", "Ingrandisci", "最大化", "最大化");
    public static string RestoreWindowTooltip => T("Restore", "Restaurar",
        "Wiederherstellen", "Restaurer", "Restaurar", "Ripristina", "元に戻す", "还原");

    // --- Arranque / errores de arranque --------------------------------------------------------------

    public static string UnexpectedErrorTitle => T("Aldune — error", "Aldune — error",
        "Aldune — Fehler", "Aldune — erreur", "Aldune — erro", "Aldune — errore", "Aldune — エラー", "Aldune — 错误");
    public static string UnexpectedErrorMessage(string details) =>
        T($"An unexpected error occurred: {details}\n\nThe application will continue, but this particular action may not have completed.",
          $"Ha ocurrido un error inesperado: {details}\n\nLa aplicación continuará, pero esta acción concreta puede no haberse completado.",
            $"Ein unerwarteter Fehler ist aufgetreten: {details}\\n\\nDie Anwendung wird fortgesetzt, aber diese bestimmte Aktion wurde möglicherweise nicht abgeschlossen.",
            $"Une erreur inattendue s'est produite : {details}\\n\\nL'application continuera, mais cette action en particulier peut ne pas s'être terminée.",
            $"Ocorreu um erro inesperado: {details}\\n\\nO aplicativo continuará, mas esta ação específica pode não ter sido concluída.", $"Si è verificato un errore imprevisto: {details}\n\nL'applicazione continuerà, ma questa azione potrebbe non essere stata completata.", $"予期しないエラーが発生しました: {details}\n\nアプリケーションは動作を続けますが、この操作は完了していない可能性があります。", $"发生了意外错误：{details}\n\n应用程序将继续运行，但这次操作可能没有完成。");

    public static string CannotStartTitle => T("Aldune — can't start", "Aldune — no se puede iniciar",
        "Aldune — Start nicht möglich", "Aldune — impossible de démarrer", "Aldune — não é possível iniciar", "Aldune — impossibile avviare", "Aldune — 起動できません", "Aldune — 无法启动");
    public static string DatabaseRecoveredTitle => T("Aldune — database recovered", "Aldune — base de datos recuperada",
        "Aldune — Datenbank wiederhergestellt",
        "Aldune — base de données restaurée",
        "Aldune — banco de dados recuperado", "Aldune — database recuperato", "Aldune — データベースを回復しました", "Aldune — 数据库已恢复");

    public static string KeyUnwrapFailedMessage => T(
        "The notes database can't be decrypted with the stored key.\n\n" +
        "The most likely cause is that this Windows user's password was reset, which permanently " +
        "destroys the protected key. The automatic backups are protected the same way, so they " +
        "can't recover it either.",
        "No se puede descifrar la base de datos de notas con la clave almacenada.\n\n" +
        "La causa más probable es que se haya restablecido la contraseña de Windows de este " +
        "usuario, lo que destruye de forma permanente la clave protegida. Las copias automáticas " +
        "están protegidas igual, así que tampoco pueden recuperarla.",
        "Die Notizdatenbank kann mit dem gespeicherten Schlüssel nicht entschlüsselt werden.\n\n" + "Die wahrscheinlichste Ursache ist, dass das Passwort dieses Windows-Benutzers zurückgesetzt wurde, was den geschützten Schlüssel dauerhaft zerstört. Die automatischen Sicherungen sind auf dieselbe Weise geschützt, sodass auch sie ihn nicht wiederherstellen können.",
        "La base de données de notes ne peut pas être déchiffrée avec la clé enregistrée.\n\n" + "La cause la plus probable est que le mot de passe de cet utilisateur Windows a été réinitialisé, ce qui détruit définitivement la clé protégée. Les sauvegardes automatiques sont protégées de la même façon, elles ne peuvent donc pas non plus la récupérer.",
        "O banco de dados de notas não pode ser descriptografado com a chave armazenada.\n\n" + "A causa mais provável é que a senha deste usuário do Windows foi redefinida, o que destrói permanentemente a chave protegida. Os backups automáticos são protegidos da mesma forma, portanto também não conseguem recuperá-la.", "Il database delle note non può essere decifrato con la chiave memorizzata.\n\nLa causa più probabile è che la password di questo utente di Windows sia stata reimpostata, cosa che distrugge in modo permanente la chiave protetta. Anche le copie di sicurezza automatiche sono protette allo stesso modo, quindi non possono recuperarla.", "保存されているキーではノートのデータベースを復号できません。\n\n最も考えられる原因は、この Windows ユーザーのパスワードがリセットされ、保護されたキーが完全に失われたことです。自動バックアップも同じ方法で保護されているため、そこからも回復できません。", "无法用已存储的密钥解密笔记数据库。\n\n最可能的原因是此 Windows 用户的密码被重置，从而永久销毁了受保护的密钥。自动备份也以同样的方式受到保护，因此同样无法恢复。");

    public static string MissingKeyMessage(string folder) => T(
        "The settings file that holds your notes' key is missing, and no backup has it.\n\n" +
        "Aldune won't create a new key, because your existing notes would become unreadable. If you " +
        $"have a copy of settings.json, put it in {folder} and open Aldune again.\n\n" +
        $"To start from scratch instead, move notes.db out of {folder}: Aldune will create a new, empty one.",
        "Falta el archivo de ajustes que guarda la clave de tus notas y ninguna copia la tiene.\n\n" +
        "Aldune no creará una clave nueva, porque tus notas dejarían de poder leerse. Si tienes una " +
        $"copia de settings.json, colócala en {folder} y vuelve a abrir Aldune.\n\n" +
        $"Si prefieres empezar de cero, saca notes.db de {folder}: Aldune creará uno nuevo y vacío.",
        "Die Einstellungsdatei, die den Schlüssel deiner Notizen enthält, fehlt, und keine Sicherung hat ihn.\\n\\n" + "Aldune erstellt keinen neuen Schlüssel, da deine vorhandenen Notizen sonst unlesbar würden. Wenn du eine " + $"Kopie von settings.json hast, lege sie in {folder} und öffne Aldune erneut.\\n\\n" + $"Um stattdessen neu zu beginnen, verschiebe notes.db aus {folder}: Aldune erstellt eine neue, leere Datei.",
        "Le fichier de paramètres contenant la clé de vos notes est manquant, et aucune sauvegarde ne le contient.\\n\\n" + "Aldune ne créera pas de nouvelle clé, car vos notes existantes deviendraient illisibles. Si vous " + $"avez une copie de settings.json, placez-la dans {folder} et rouvrez Aldune.\\n\\n" + $"Pour repartir de zéro, déplacez notes.db hors de {folder} : Aldune en créera un nouveau, vide.",
        "O arquivo de configurações que guarda a chave das suas notas está ausente e nenhum backup o possui.\\n\\n" + "Aldune não criará uma nova chave, pois suas notas existentes ficariam ilegíveis. Se você " + $"tiver uma cópia de settings.json, coloque-a em {folder} e abra o Aldune novamente.\\n\\n" + $"Para começar do zero, mova notes.db de {folder}: Aldune criará um novo, vazio.", "Il file di impostazioni che contiene la chiave delle tue note manca e nessuna copia di sicurezza lo ha.\n\nAldune non creerà una nuova chiave, perché le tue note esistenti diventerebbero illeggibili. Se hai una copia di settings.json, mettila in {folder} e riapri Aldune.\n\nPer ripartire da zero, sposta notes.db fuori da {folder}: Aldune ne creerà uno nuovo e vuoto.", "ノートのキーを保存している設定ファイルが見つからず、どのバックアップにもありません。\n\n既存のノートが読めなくなってしまうため、Aldune は新しいキーを作成しません。settings.json のコピーがある場合は、{folder} に置いて Aldune をもう一度開いてください。\n\n最初からやり直す場合は、notes.db を {folder} の外へ移動してください。Aldune が新しい空のデータベースを作成します。", "保存您笔记密钥的设置文件已丢失，而且没有任何备份包含它。\n\nAldune 不会创建新密钥，因为这会使您现有的笔记无法读取。如果您有 settings.json 的副本，请把它放到 {folder} 中，然后再次打开 Aldune。\n\n如果想从头开始，请把 notes.db 移出 {folder}：Aldune 会创建一个全新的空数据库。");

    public static string KeyRestoredFromBackupMessage(string day) => T(
        $"Your notes' key was missing from the settings and has been restored from the backup of {day}.",
        $"La clave de tus notas faltaba en los ajustes y se ha recuperado de la copia del {day}.",
        $"Der Schlüssel deiner Notizen fehlte in den Einstellungen und wurde aus der Sicherung vom {day} wiederhergestellt.",
        $"La clé de vos notes était absente des paramètres et a été restaurée à partir de la sauvegarde du {day}.",
        $"A chave das suas notas estava ausente nas configurações e foi recuperada do backup de {day}.", $"La chiave delle tue note mancava dalle impostazioni ed è stata ripristinata dalla copia di sicurezza del {day}.", $"ノートのキーが設定から失われていたため、{day} のバックアップから復元しました。", $"您笔记的密钥已从设置中丢失，现已从 {day} 的备份中恢复。");

    public static string SettingsRestoredFromBackupMessage(string day) => T(
        $"The settings file was damaged and the backup of {day} has been restored. Check any setting you changed after that day; if sync fails, import your sync code again.",
        $"El archivo de ajustes estaba dañado y se ha restaurado la copia del {day}. Revisa los ajustes que cambiaras después de ese día; si la sincronización falla, vuelve a importar tu código.",
        $"Die Einstellungsdatei war beschädigt und die Sicherung vom {day} wurde wiederhergestellt. Überprüfe alle Einstellungen, die du nach diesem Tag geändert hast; falls die Synchronisierung fehlschlägt, importiere deinen Code erneut.",
        $"Le fichier de paramètres était endommagé et la sauvegarde du {day} a été restaurée. Vérifiez les paramètres modifiés après ce jour ; si la synchronisation échoue, réimportez votre code.",
        $"O arquivo de configurações estava danificado e o backup de {day} foi restaurado. Verifique qualquer configuração que você tenha alterado após esse dia; se a sincronização falhar, importe seu código novamente.", $"Il file di impostazioni era danneggiato ed è stata ripristinata la copia di sicurezza del {day}. Controlla le impostazioni modificate dopo quel giorno; se la sincronizzazione non funziona, importa di nuovo il codice di sincronizzazione.", $"設定ファイルが破損していたため、{day} のバックアップを復元しました。その日以降に変更した設定を確認してください。同期に失敗する場合は、同期コードをもう一度インポートしてください。", $"设置文件已损坏，已恢复 {day} 的备份。请检查那天之后您更改过的设置；如果同步失败，请重新导入同步码。");

    public static string DataRecoveredTitle => T("Aldune — data recovered", "Aldune — datos recuperados",
        "Aldune — Daten wiederhergestellt", "Aldune — données restaurées", "Aldune — dados recuperados", "Aldune — dati recuperati", "Aldune — データを回復しました", "Aldune — 数据已恢复");

    public static string DatabaseUnrecoverableMessage => T(
        "The notes database couldn't be opened or recreated after an automatic recovery attempt. " +
        "The disk may be full, or the file may still be damaged.",
        "No se ha podido abrir ni recrear la base de datos de notas tras un intento de " +
        "recuperación automática. Es posible que el disco esté lleno o que el archivo siga " +
        "dañado.",
        "Die Notizdatenbank konnte nach einem automatischen Wiederherstellungsversuch nicht geöffnet oder neu erstellt werden. " + "Eventuell ist die Festplatte voll oder die Datei ist noch beschädigt.",
        "La base de données de notes n'a pas pu être ouverte ni recréée après une tentative de restauration automatique. " + "Le disque est peut-être plein ou le fichier est encore endommagé.",
        "O banco de dados de notas não pôde ser aberto nem recriado após uma tentativa de recuperação automática. " + "O disco pode estar cheio ou o arquivo ainda pode estar danificado.", "Non è stato possibile aprire né ricreare il database delle note dopo un tentativo di recupero automatico. Il disco potrebbe essere pieno, oppure il file potrebbe essere ancora danneggiato.", "自動回復を試みた後も、ノートのデータベースを開けず、再作成もできませんでした。ディスクがいっぱいか、ファイルがまだ破損している可能性があります。", "在尝试自动恢复之后，仍无法打开或重新创建笔记数据库。可能是磁盘已满，或文件仍然损坏。");

    public static string UnexpectedStartupFailureMessage(string details) =>
        T($"Aldune couldn't start due to an unexpected error: {details}",
          $"No se ha podido iniciar Aldune debido a un error inesperado: {details}",
            $"Aldune konnte aufgrund eines unerwarteten Fehlers nicht gestartet werden: {details}",
            $"Aldune n'a pas pu démarrer en raison d'une erreur inattendue : {details}",
            $"Não foi possível iniciar o Aldune devido a um erro inesperado: {details}", $"Aldune non è riuscito ad avviarsi a causa di un errore imprevisto: {details}", $"予期しないエラーのため、Aldune を起動できませんでした: {details}", $"Aldune 因意外错误无法启动：{details}");

    public static string NoMonitorsMessage => T("No connected monitor could be detected.", "No se ha podido detectar ningún monitor conectado.",
        "Es konnte kein angeschlossener Monitor erkannt werden.",
        "Aucun moniteur connecté n'a pu être détecté.",
        "Nenhum monitor conectado pôde ser detectado.", "Non è stato rilevato alcun monitor collegato.", "接続されているモニターを検出できませんでした。", "未检测到已连接的显示器。");

    public static string KeyMismatchMessage => T(
        "The notes database couldn't be decrypted with the current key.\n\n" +
        "The most likely cause is that the configuration file holding the key was lost, replaced, " +
        "or comes from another install. Your notes have NOT been deleted and remain stored " +
        "securely, but can't be read right now.",
        "La base de datos de notas no se ha podido descifrar con la clave actual.\n\n" +
        "La causa más probable es que el archivo de configuración que contenía la clave se " +
        "haya perdido, sustituido o proceda de otra instalación. Las notas NO se han eliminado " +
        "y siguen almacenadas de forma segura, pero no se pueden leer en este momento.",
        "Die Notizdatenbank konnte mit dem aktuellen Schlüssel nicht entschlüsselt werden.\n\n" + "Die wahrscheinlichste Ursache ist, dass die Konfigurationsdatei mit dem Schlüssel verloren gegangen, ersetzt wurde oder von einer anderen Installation stammt. Deine Notizen wurden NICHT gelöscht und werden weiterhin sicher gespeichert, können aber gerade nicht gelesen werden.",
        "La base de données de notes n'a pas pu être déchiffrée avec la clé actuelle.\n\n" + "La cause la plus probable est que le fichier de configuration contenant la clé a été perdu, remplacé ou provient d'une autre installation. Vos notes N'ONT PAS été supprimées et restent stockées en sécurité, mais ne peuvent pas être lues pour le moment.",
        "O banco de dados de notas não pôde ser descriptografado com a chave atual.\n\n" + "A causa mais provável é que o arquivo de configuração que continha a chave foi perdido, substituído ou vem de outra instalação. Suas notas NÃO foram excluídas e permanecem armazenadas com segurança, mas não podem ser lidas agora.", "Il database delle note non può essere decifrato con la chiave attuale.\n\nLa causa più probabile è che il file di configurazione che contiene la chiave sia stato perso, sostituito o provenga da un'altra installazione. Le tue note NON sono state eliminate e restano archiviate in modo sicuro, ma al momento non si possono leggere.", "現在のキーではノートのデータベースを復号できません。\n\n最も考えられる原因は、キーを保存している構成ファイルが失われた、置き換えられた、または別のインストールのものであることです。ノートは削除されておらず、安全に保存されたままですが、現時点では読み取れません。", "无法用当前密钥解密笔记数据库。\n\n最可能的原因是保存密钥的配置文件已丢失、被替换，或来自另一次安装。您的笔记没有被删除，仍被安全存放，但目前无法读取。");

    public static string DatabaseRecoveredMessage => T(
        "The existing notes file was damaged. A copy was kept in a \".corrupt-<date>\" file next " +
        "to the original, and a fresh, empty database was created.",
        "El archivo de notas existente estaba dañado. Se ha conservado una copia en un archivo " +
        "\".corrupt-<fecha>\" junto al original, y se ha creado una base de datos nueva y vacía.",
        "Die vorhandene Notizdatei war beschädigt. Eine Kopie wurde in einer Datei \".corrupt-<Datum>\" neben dem Original aufbewahrt, und eine neue, leere Datenbank wurde erstellt.",
        "Le fichier de notes existant était endommagé. Une copie a été conservée dans un fichier \".corrupt-<date>\" à côté de l'original, et une nouvelle base de données vide a été créée.",
        "O arquivo de notas existente estava danificado. Uma cópia foi mantida em um arquivo \".corrupt-<data>\" ao lado do original, e um novo banco de dados vazio foi criado.", "Il file delle note esistente era danneggiato. Una copia è stata conservata in un file \".corrupt-<data>\" accanto all'originale ed è stato creato un database nuovo e vuoto.", "既存のノートのファイルが破損していました。コピーは元のファイルの横に「.corrupt-<日付>」ファイルとして残し、新しい空のデータベースを作成しました。", "现有的笔记文件已损坏。副本已保存在原文件旁的“.corrupt-<日期>”文件中，并已创建一个全新的空数据库。");

    // --- Notas vinculadas a archivos ---
    public static string LinkedOpenFile => T("Open file…", "Abrir archivo…", "Datei öffnen…", "Ouvrir un fichier…", "Abrir arquivo…", "Apri file…", "ファイルを開く…", "打开文件…");
    public static string LinkedFileFilter => T("Text and Markdown files", "Archivos de texto y Markdown",
        "Text- und Markdown-Dateien", "Fichiers texte et Markdown", "Arquivos de texto e Markdown", "File di testo e Markdown", "テキストおよび Markdown ファイル", "文本和 Markdown 文件")
        + " (*.md;*.markdown;*.txt)|*.md;*.markdown;*.txt";
    public static string LinkedUnsupported(string name) => T(
        $"{name} isn't a .md, .markdown or .txt file.", $"{name} no es un archivo .md, .markdown ni .txt.",
        $"{name} ist keine .md-, .markdown- oder .txt-Datei.", $"{name} n'est pas un fichier .md, .markdown ou .txt.",
        $"{name} não é um arquivo .md, .markdown nem .txt.", $"{name} non è un file .md, .markdown o .txt.", $"{name} は .md、.markdown、.txt のいずれのファイルでもありません。", $"{name} 不是 .md、.markdown 或 .txt 文件。");
    public static string LinkedTooLarge(string name) => T(
        $"{name} is larger than 2 MB and can't be opened as a note.", $"{name} ocupa más de 2 MB y no se puede abrir como nota.",
        $"{name} ist größer als 2 MB und kann nicht als Notiz geöffnet werden.", $"{name} dépasse 2 Mo et ne peut pas être ouvert comme note.",
        $"{name} tem mais de 2 MB e não pode ser aberto como nota.", $"{name} supera i 2 MB e non può essere aperto come nota.", $"{name} は 2 MB を超えているため、ノートとして開けません。", $"{name} 超过 2 MB，无法作为笔记打开。");
    public static string LinkedBadEncoding(string name) => T(
        $"{name} isn't UTF-8 or UTF-16 text. Aldune won't open it so as not to damage its accents.",
        $"{name} no está en UTF-8 ni en UTF-16. Aldune no lo abre para no estropear sus tildes.",
        $"{name} ist kein UTF-8- oder UTF-16-Text. Aldune öffnet die Datei nicht, um Sonderzeichen nicht zu beschädigen.",
        $"{name} n'est pas en UTF-8 ni en UTF-16. Aldune ne l'ouvre pas pour ne pas abîmer ses accents.",
        $"{name} não está em UTF-8 nem em UTF-16. O Aldune não o abre para não estragar os acentos.", $"{name} non è testo UTF-8 o UTF-16. Aldune non lo aprirà per non rovinarne gli accenti.", $"{name} は UTF-8 または UTF-16 のテキストではありません。文字が壊れないよう、Aldune は開きません。", $"{name} 不是 UTF-8 或 UTF-16 文本。为避免损坏其中的字符，Aldune 不会打开它。");
    public static string LinkedUnreadable(string name) => T(
        $"{name} couldn't be read.", $"No se pudo leer {name}.", $"{name} konnte nicht gelesen werden.",
        $"Impossible de lire {name}.", $"Não foi possível ler {name}.", $"Impossibile leggere {name}.", $"{name} を読み込めませんでした。", $"无法读取 {name}。");
    public static string LinkedAlreadyLinkedElsewhere(string name) => T(
        $"{name} is already open in another note.", $"{name} ya está abierto en otra nota.",
        $"{name} ist bereits in einer anderen Notiz geöffnet.", $"{name} est déjà ouvert dans une autre note.",
        $"{name} já está aberto em outra nota.", $"{name} è già aperto in un'altra nota.", $"{name} はすでに別のノートで開かれています。", $"{name} 已在另一条笔记中打开。");
    public static string LinkedUnavailable(string path) => T(
        $"File not available: {path}", $"Archivo no disponible: {path}", $"Datei nicht verfügbar: {path}",
        $"Fichier indisponible : {path}", $"Arquivo indisponível: {path}", $"File non disponibile: {path}", $"ファイルを利用できません: {path}", $"文件不可用：{path}");
    public static string LinkedRetry => T("Retry", "Reintentar", "Erneut versuchen", "Réessayer", "Tentar de novo", "Riprova", "再試行", "重试");
    public static string LinkedLocate => T("Find…", "Buscar…", "Suchen…", "Rechercher…", "Procurar…", "Trova…", "検索…", "查找…");
    public static string LinkedConvert => T("Convert to normal note", "Convertir en nota normal",
        "In normale Notiz umwandeln", "Convertir en note normale", "Converter em nota normal", "Converti in nota normale", "通常のノートに変換", "转换为普通笔记");
    public static string LinkedConvertWarning(string path) => T(
        $"The note keeps its text and stops following the file. The file stays on disk, as plain text:\n{path}",
        $"La nota conserva su texto y deja de seguir al archivo. El archivo sigue en el disco, en claro:\n{path}",
        $"Die Notiz behält ihren Text und folgt der Datei nicht mehr. Die Datei bleibt unverschlüsselt auf dem Datenträger:\n{path}",
        $"La note garde son texte et ne suit plus le fichier. Le fichier reste sur le disque, en clair :\n{path}",
        $"A nota mantém o texto e deixa de acompanhar o arquivo. O arquivo continua no disco, sem criptografia:\n{path}", $"La nota mantiene il suo testo e smette di seguire il file. Il file resta sul disco, come testo semplice:\n{path}", $"ノートはテキストを保ったまま、ファイルとの連動を終了します。ファイルはプレーンテキストとしてディスクに残ります:\n{path}", $"笔记会保留其文本，并不再跟随该文件。文件仍以纯文本形式保留在磁盘上：\n{path}");
    public static string DeleteForever => T("Delete forever", "Eliminar para siempre", "Endgültig löschen", "Supprimer définitivement", "Excluir permanentemente", "Elimina definitivamente", "完全に削除", "永久删除");
    public static string ShortcutConvertToTask => T("Ctrl+L", "Ctrl+L", "Strg+L", "Ctrl+L", "Ctrl+L", "Ctrl+L", "Ctrl+L", "Ctrl+L");
    public static string ShortcutConvertToBullet => T("Ctrl+Shift+L", "Ctrl+Mayús+L", "Strg+Umschalt+L", "Ctrl+Maj+L", "Ctrl+Shift+L", "Ctrl+Maiusc+L", "Ctrl+Shift+L", "Ctrl+Shift+L");
    public static string CopyNoteText => T("Copy text", "Copiar texto", "Text kopieren", "Copier le texte", "Copiar texto", "Copia testo", "テキストをコピー", "复制文本");
    public static string Undo => T("Undo", "Deshacer", "Rückgängig", "Annuler", "Desfazer", "Annulla", "元に戻す", "撤销");
    public static string SyncOpenSettingsPrompt => T("Open the sync settings to check it?", "¿Abrir los ajustes de sincronización para revisarlo?",
        "Synchronisierungseinstellungen öffnen, um es zu prüfen?", "Ouvrir les réglages de synchronisation pour vérifier ?", "Abrir as configurações de sincronização para verificar?",
        "Aprire le impostazioni di sincronizzazione per controllare?", "同期の設定を開いて確認しますか？", "要打开同步设置检查一下吗？");
    public static string NoteFontRemoveConfirm => T("Remove the imported font? Its file is deleted from this PC (you can import it again later).",
        "¿Quitar la fuente importada? Su archivo se borra de este equipo (puedes importarla otra vez más tarde).",
        "Die importierte Schrift entfernen? Ihre Datei wird von diesem PC gelöscht (du kannst sie später erneut importieren).",
        "Retirer la police importée ? Son fichier est supprimé de ce PC (vous pourrez la réimporter plus tard).",
        "Remover a fonte importada? O arquivo dela é excluído deste computador (você pode importá-la de novo depois).",
        "Rimuovere il carattere importato? Il suo file viene eliminato da questo PC (potrai importarlo di nuovo in seguito).",
        "インポートしたフォントを削除しますか？ファイルはこの PC から削除されます（後でもう一度インポートできます）。",
        "要移除导入的字体吗？它的文件会从此电脑删除（以后可以再次导入）。");
    public static string EmptyTrash => T("Empty trash", "Vaciar la papelera", "Papierkorb leeren", "Vider la corbeille", "Esvaziar a lixeira", "Svuota il cestino", "ごみ箱を空にする", "清空回收站");
    public static string NotesRestoredToast(int count) => count == 1
        ? T("Note restored", "Nota restaurada", "Notiz wiederhergestellt", "Note restaurée", "Nota restaurada", "Nota ripristinata", "ノートを復元しました", "笔记已恢复")
        : string.Format(T("{0} notes restored", "{0} notas restauradas", "{0} Notizen wiederhergestellt", "{0} notes restaurées", "{0} notas restauradas",
            "{0} note ripristinate", "{0} 件のノートを復元しました", "已恢复 {0} 条笔记"), count);
    public static string ExportDoneToast(int count) => count == 1
        ? T("Note exported", "Nota exportada", "Notiz exportiert", "Note exportée", "Nota exportada", "Nota esportata", "ノートをエクスポートしました", "笔记已导出")
        : string.Format(T("{0} notes exported", "{0} notas exportadas", "{0} Notizen exportiert", "{0} notes exportées", "{0} notas exportadas",
            "{0} note esportate", "{0} 件のノートをエクスポートしました", "已导出 {0} 条笔记"), count);
    public static string NotesArchivedToast(int count) => count == 1
        ? T("Note archived", "Nota archivada", "Notiz archiviert", "Note archivée", "Nota arquivada", "Nota archiviata", "ノートをアーカイブしました", "笔记已归档")
        : string.Format(T("{0} notes archived", "{0} notas archivadas", "{0} Notizen archiviert", "{0} notes archivées", "{0} notas arquivadas",
            "{0} note archiviate", "{0} 件のノートをアーカイブしました", "已归档 {0} 条笔记"), count);
    public static string NotesTrashedToast(int count) => count == 1
        ? T("Note moved to trash", "Nota enviada a la papelera", "Notiz in den Papierkorb verschoben", "Note déplacée dans la corbeille",
            "Nota movida para a lixeira", "Nota spostata nel cestino", "ノートをごみ箱に移動しました", "笔记已移到回收站")
        : string.Format(T("{0} notes moved to trash", "{0} notas enviadas a la papelera", "{0} Notizen in den Papierkorb verschoben",
            "{0} notes déplacées dans la corbeille", "{0} notas movidas para a lixeira", "{0} note spostate nel cestino",
            "{0} 件のノートをごみ箱に移動しました", "已将 {0} 条笔记移到回收站"), count);

    public static string LinkedKeptTrashed(int count, string path) => count == 1
        ? T($"Moved to the trash. The file on disk is not deleted:\n{path}", $"Movida a la papelera. El archivo del disco no se borra:\n{path}",
            $"In den Papierkorb verschoben. Die Datei auf dem Datenträger wird nicht gelöscht:\n{path}", $"Déplacée dans la corbeille. Le fichier sur le disque n'est pas supprimé :\n{path}",
            $"Movida para a lixeira. O arquivo no disco não é apagado:\n{path}", $"Spostata nel cestino. Il file sul disco non viene eliminato:\n{path}",
            $"ゴミ箱に移動しました。ディスク上のファイルは削除されません:\n{path}", $"已移到回收站。磁盘上的文件不会被删除：\n{path}")
        : T($"{count} notes linked to files moved to the trash. The files on disk are not deleted.", $"{count} notas vinculadas a archivos movidas a la papelera. Los archivos del disco no se borran.",
            $"{count} mit Dateien verknüpfte Notizen in den Papierkorb verschoben. Die Dateien auf dem Datenträger werden nicht gelöscht.", $"{count} notes liées à des fichiers déplacées dans la corbeille. Les fichiers sur le disque ne sont pas supprimés.",
            $"{count} notas vinculadas a arquivos movidas para a lixeira. Os arquivos no disco não são apagados.", $"{count} note collegate a file spostate nel cestino. I file sul disco non vengono eliminati.",
            $"ファイルにリンクされた{count}件のノートをゴミ箱に移動しました。ディスク上のファイルは削除されません。", $"{count} 个关联文件的便笺已移到回收站。磁盘上的文件不会被删除。");
    public static string LinkedKeptArchived(int count, string path) => count == 1
        ? T($"Archived. The file on disk is untouched:\n{path}", $"Archivada. El archivo del disco no se toca:\n{path}",
            $"Archiviert. Die Datei auf dem Datenträger bleibt unberührt:\n{path}", $"Archivée. Le fichier sur le disque n'est pas touché :\n{path}",
            $"Arquivada. O arquivo no disco não é alterado:\n{path}", $"Archiviata. Il file sul disco non viene toccato:\n{path}",
            $"アーカイブしました。ディスク上のファイルはそのままです:\n{path}", $"已归档。磁盘上的文件保持不变：\n{path}")
        : T($"{count} notes linked to files archived. The files on disk are untouched.", $"{count} notas vinculadas a archivos archivadas. Los archivos del disco no se tocan.",
            $"{count} mit Dateien verknüpfte Notizen archiviert. Die Dateien auf dem Datenträger bleiben unberührt.", $"{count} notes liées à des fichiers archivées. Les fichiers sur le disque ne sont pas touchés.",
            $"{count} notas vinculadas a arquivos arquivadas. Os arquivos no disco não são alterados.", $"{count} note collegate a file archiviate. I file sul disco non vengono toccati.",
            $"ファイルにリンクされた{count}件のノートをアーカイブしました。ディスク上のファイルはそのままです。", $"{count} 个关联文件的便笺已归档。磁盘上的文件保持不变。");
    public static string LinkedKeptDeleted(int count, string path) => count == 1
        ? T($"The note is gone from Aldune. The file is still on your disk:\n{path}", $"La nota ya no está en Aldune. El archivo sigue en tu disco:\n{path}",
            $"Die Notiz ist aus Aldune verschwunden. Die Datei liegt weiterhin auf dem Datenträger:\n{path}", $"La note a disparu d'Aldune. Le fichier est toujours sur votre disque :\n{path}",
            $"A nota saiu do Aldune. O arquivo continua no seu disco:\n{path}", $"La nota non è più in Aldune. Il file è ancora sul disco:\n{path}",
            $"ノートはAldune から削除されました。ファイルはディスクに残っています:\n{path}", $"该便笺已从 Aldune 中删除。文件仍保留在磁盘上：\n{path}")
        : T($"{count} linked notes are gone from Aldune. Their files are still on your disk.", $"{count} notas vinculadas ya no están en Aldune. Sus archivos siguen en tu disco.",
            $"{count} verknüpfte Notizen sind aus Aldune verschwunden. Ihre Dateien liegen weiterhin auf dem Datenträger.", $"{count} notes liées ont disparu d'Aldune. Leurs fichiers sont toujours sur votre disque.",
            $"{count} notas vinculadas saíram do Aldune. Os arquivos continuam no seu disco.", $"{count} note collegate non sono più in Aldune. I loro file sono ancora sul disco.",
            $"リンクされた{count}件のノートはAldune から削除されました。ファイルはディスクに残っています。", $"{count} 个关联便笺已从 Aldune 中删除。它们的文件仍保留在磁盘上。");
    public static string LinkedConflictPrefix => T("⚠ Conflict: ", "⚠ Conflicto: ", "⚠ Konflikt: ", "⚠ Conflit : ", "⚠ Conflito: ", "⚠ Conflitto:", "⚠ 競合:", "⚠ 冲突：");
    public static string LinkedConflictToast(string title) => T(
        $"{title} changed in another program while you were editing it here. Your version is in a new note.",
        $"{title} cambió en otro programa mientras lo editabas aquí. Tu versión está en una nota nueva.",
        $"{title} wurde in einem anderen Programm geändert, während du es hier bearbeitet hast. Deine Version steht in einer neuen Notiz.",
        $"{title} a été modifié dans un autre programme pendant que vous l'éditiez ici. Votre version est dans une nouvelle note.",
        $"{title} mudou em outro programa enquanto você o editava aqui. Sua versão está em uma nota nova.", $"{title} è cambiato in un altro programma mentre lo modificavi qui. La tua versione è in una nuova nota.", $"{title} が、ここで編集している間に別のプログラムで変更されました。あなたのバージョンは新しいノートに保存されています。", $"在您于此处编辑期间，{title} 在另一个程序中被修改。您的版本保存在一条新笔记中。");
    public static string LinkedSyncThisNote => T("Sync this note", "Sincronizar esta nota",
        "Diese Notiz synchronisieren", "Synchroniser cette note", "Sincronizar esta nota", "Sincronizza questa nota", "このノートを同期", "同步此笔记");
    public static string LinkedOpenInEditor => T("Open in its editor", "Abrir en su editor",
        "Im zugehörigen Editor öffnen", "Ouvrir dans son éditeur", "Abrir no editor padrão", "Apri nel suo editor", "エディターで開く", "在其编辑器中打开");
    public static string LinkedShowInExplorer => T("Show in File Explorer", "Mostrar en el Explorador",
        "Im Explorer anzeigen", "Afficher dans l'Explorateur", "Mostrar no Explorador", "Mostra in Esplora file", "エクスプローラーで表示", "在文件资源管理器中显示");
    public static string LinkedCopyPath => T("Copy file path", "Copiar la ruta del archivo",
        "Dateipfad kopieren", "Copier le chemin du fichier", "Copiar o caminho do arquivo", "Copia il percorso del file", "ファイルのパスをコピー", "复制文件路径");
    public static string ImportMarkdown => T("Import Markdown as a note…", "Importar Markdown como nota…",
        "Markdown als Notiz importieren…", "Importer du Markdown comme note…", "Importar Markdown como nota…", "Importa Markdown come nota…", "Markdown をノートとしてインポート…", "将 Markdown 导入为笔记…");
    public static string LinkedSaveAs => T("Save as linked file…", "Guardar como archivo vinculado…",
        "Als verknüpfte Datei speichern…", "Enregistrer comme fichier lié…", "Salvar como arquivo vinculado…", "Salva come file collegato…", "リンクされたファイルとして保存…", "另存为链接文件…");
    public static string LinkedSaveAsExists(string name) => T(
        $"{name} already exists. Aldune doesn't replace files: choose another name.",
        $"{name} ya existe. Aldune no reemplaza archivos: elige otro nombre.",
        $"{name} existiert bereits. Aldune ersetzt keine Dateien: Wähle einen anderen Namen.",
        $"{name} existe déjà. Aldune ne remplace pas de fichiers : choisissez un autre nom.",
        $"{name} já existe. O Aldune não substitui arquivos: escolha outro nome.", $"{name} esiste già. Aldune non sostituisce i file: scegli un altro nome.", $"{name} はすでに存在します。Aldune はファイルを置き換えません。別の名前を選んでください。", $"{name} 已存在。Aldune 不会替换文件：请选择另一个名称。");
    public static string LinkedProtectDisabled => T(
        "A linked note is the file itself, and the file is plain text. Convert it to a normal note to protect it.",
        "Una nota vinculada es el propio archivo, y el archivo está en claro. Conviértela en nota normal para protegerla.",
        "Eine verknüpfte Notiz ist die Datei selbst, und die Datei ist unverschlüsselt. Wandle sie in eine normale Notiz um, um sie zu schützen.",
        "Une note liée est le fichier lui-même, et le fichier est en clair. Convertissez-la en note normale pour la protéger.",
        "Uma nota vinculada é o próprio arquivo, e o arquivo está sem criptografia. Converta-a em nota normal para protegê-la.", "Una nota collegata è il file stesso, e il file è testo semplice. Convertila in una nota normale per proteggerla.", "リンクされたノートはファイルそのものであり、ファイルはプレーンテキストです。保護するには、通常のノートに変換してください。", "链接笔记就是文件本身，而文件是纯文本。要保护它，请先将其转换为普通笔记。");

    // --- Import notes from other apps (Sticky Notes, Google Keep, Evernote, Markdown folders) -----------------------------------

    public static string ImportNotesButton => T("Import", "Importar",
        "Importieren", "Importer", "Importar", "Importa", "インポート", "导入");
    public static string ImportNotesTooltip => T("Import notes from another app…", "Importar notas de otra aplicación…",
        "Notizen aus einer anderen App importieren…", "Importer des notes depuis une autre application…", "Importar notas de outro aplicativo…", "Importa note da un'altra app…", "他のアプリからノートをインポート…", "从其他应用导入笔记…");
    public static string ImportNotesTitle => T("Import notes", "Importar notas",
        "Notizen importieren", "Importer des notes", "Importar notas", "Importa note", "ノートをインポート", "导入笔记");
    public static string ImportNotesHint => T(
        "Bring in your notes from another app. Nothing you already have in Aldune is changed: imported notes are added as new ones.",
        "Trae tus notas de otra aplicación. Nada de lo que ya tienes en Aldune se modifica: las notas importadas se añaden como nuevas.",
        "Hole deine Notizen aus einer anderen App. Nichts, was du schon in Aldune hast, wird verändert: Importierte Notizen werden als neue hinzugefügt.",
        "Importez vos notes depuis une autre application. Rien de ce que vous avez déjà dans Aldune n'est modifié : les notes importées sont ajoutées comme nouvelles.",
        "Traga suas notas de outro aplicativo. Nada do que você já tem no Aldune é alterado: as notas importadas são adicionadas como novas.",
        "Porta le tue note da un'altra app. Nulla di ciò che hai già in Aldune viene modificato: le note importate vengono aggiunte come nuove.",
        "他のアプリからノートを取り込みます。Aldune に既にあるものは変更されません。インポートしたノートは新しいノートとして追加されます。",
        "从其他应用带入你的笔记。Aldune 中已有的内容不会被修改：导入的笔记会作为新笔记添加。");
    public static string ImportFromLabel => T("Import from", "Importar desde",
        "Importieren aus", "Importer depuis", "Importar de", "Importa da", "インポート元", "导入来源");
    public static string ImportSourceSticky => T("Microsoft Sticky Notes", "Microsoft Sticky Notes (Notas rápidas)",
        "Microsoft Sticky Notes (Haftnotizen)", "Microsoft Sticky Notes (Pense-bêtes)", "Microsoft Sticky Notes (Notas Autoadesivas)", "Microsoft Sticky Notes", "Microsoft Sticky Notes（付箋）", "Microsoft Sticky Notes（便笺）");
    public static string ImportSourceKeep => T("Google Keep (Takeout)", "Google Keep (Takeout)",
        "Google Keep (Takeout)", "Google Keep (Takeout)", "Google Keep (Takeout)", "Google Keep (Takeout)", "Google Keep（Takeout）", "Google Keep（Takeout）");
    public static string ImportSourceEvernote => T("Evernote (.enex)", "Evernote (.enex)",
        "Evernote (.enex)", "Evernote (.enex)", "Evernote (.enex)", "Evernote (.enex)", "Evernote（.enex）", "Evernote（.enex）");
    public static string ImportSourceFolder => T("Folder of .md / .txt files", "Carpeta de archivos .md / .txt",
        "Ordner mit .md-/.txt-Dateien", "Dossier de fichiers .md / .txt", "Pasta de arquivos .md / .txt", "Cartella di file .md / .txt", ".md / .txt ファイルのフォルダー", ".md / .txt 文件所在的文件夹");
    public static string ImportHelpSticky => T(
        "Reads the database of the Sticky Notes app (plum.sqlite). Use the one from Windows, or choose a copy. Pictures and ink are not imported.",
        "Lee la base de datos de la aplicación Notas rápidas (plum.sqlite). Usa la de Windows o elige una copia. Las imágenes y la tinta no se importan.",
        "Liest die Datenbank der Haftnotizen-App (plum.sqlite). Nimm die von Windows oder wähle eine Kopie. Bilder und Handschrift werden nicht importiert.",
        "Lit la base de données de l'application Pense-bêtes (plum.sqlite). Utilisez celle de Windows ou choisissez une copie. Les images et l'encre ne sont pas importées.",
        "Lê o banco de dados do aplicativo Notas Autoadesivas (plum.sqlite). Use o do Windows ou escolha uma cópia. Imagens e tinta não são importadas.",
        "Legge il database dell'app Sticky Notes (plum.sqlite). Usa quello di Windows o scegli una copia. Immagini e inchiostro non vengono importati.",
        "付箋アプリのデータベース（plum.sqlite）を読み込みます。Windows のものを使うか、コピーを選んでください。画像と手書きはインポートされません。",
        "读取便笺应用的数据库（plum.sqlite）。使用 Windows 自带的，或选择一份副本。图片和墨迹不会导入。");
    public static string ImportHelpKeep => T(
        "Choose the Google Takeout .zip, or the Keep folder inside it (one .json per note). Lists become tasks, labels become tags, and trash, archive and pins are kept. Images and audio are not imported.",
        "Elige el .zip de Google Takeout o la carpeta Keep que contiene (un .json por nota). Las listas pasan a tareas, las etiquetas a etiquetas, y se conservan la papelera, el archivo y las fijadas. Las imágenes y el audio no se importan.",
        "Wähle die .zip-Datei von Google Takeout oder den darin enthaltenen Ordner Keep (eine .json pro Notiz). Listen werden zu Aufgaben, Labels zu Tags; Papierkorb, Archiv und angeheftete Notizen bleiben erhalten. Bilder und Audio werden nicht importiert.",
        "Choisissez le .zip de Google Takeout ou le dossier Keep qu'il contient (un .json par note). Les listes deviennent des tâches, les libellés des étiquettes ; corbeille, archive et notes épinglées sont conservées. Les images et l'audio ne sont pas importés.",
        "Escolha o .zip do Google Takeout ou a pasta Keep dentro dele (um .json por nota). As listas viram tarefas, os marcadores viram etiquetas; lixeira, arquivo e fixadas são mantidos. Imagens e áudio não são importados.",
        "Scegli lo .zip di Google Takeout o la cartella Keep al suo interno (un .json per nota). Le liste diventano attività, le etichette diventano tag; cestino, archivio e note fissate vengono mantenuti. Immagini e audio non vengono importati.",
        "Google Takeout の .zip、またはその中の Keep フォルダー（ノートごとに 1 つの .json）を選んでください。リストはタスクに、ラベルはタグになり、ごみ箱・アーカイブ・固定は引き継がれます。画像と音声はインポートされません。",
        "选择 Google Takeout 的 .zip，或其中的 Keep 文件夹（每条笔记一个 .json）。清单会变成任务，标签会变成标签，回收站、归档和置顶都会保留。图片和音频不会导入。");
    public static string ImportHelpEvernote => T(
        "Choose an .enex file exported from Evernote. Check boxes become tasks and tags are kept. Attachments are not imported.",
        "Elige un archivo .enex exportado desde Evernote. Las casillas pasan a tareas y se conservan las etiquetas. Los adjuntos no se importan.",
        "Wähle eine aus Evernote exportierte .enex-Datei. Kontrollkästchen werden zu Aufgaben, Tags bleiben erhalten. Anhänge werden nicht importiert.",
        "Choisissez un fichier .enex exporté depuis Evernote. Les cases à cocher deviennent des tâches et les étiquettes sont conservées. Les pièces jointes ne sont pas importées.",
        "Escolha um arquivo .enex exportado do Evernote. As caixas de seleção viram tarefas e as etiquetas são mantidas. Os anexos não são importados.",
        "Scegli un file .enex esportato da Evernote. Le caselle diventano attività e i tag vengono mantenuti. Gli allegati non vengono importati.",
        "Evernote からエクスポートした .enex ファイルを選んでください。チェックボックスはタスクに、タグは引き継がれます。添付ファイルはインポートされません。",
        "选择从 Evernote 导出的 .enex 文件。复选框会变成任务，标签会保留。附件不会导入。");
    public static string ImportHelpFolder => T(
        "Each .md, .markdown or .txt file in the folder (and its subfolders) becomes a note. The title is the first heading, or the file name.",
        "Cada archivo .md, .markdown o .txt de la carpeta (y sus subcarpetas) pasa a ser una nota. El título es el primer encabezado o, si no hay, el nombre del archivo.",
        "Jede .md-, .markdown- oder .txt-Datei im Ordner (und seinen Unterordnern) wird zu einer Notiz. Der Titel ist die erste Überschrift oder der Dateiname.",
        "Chaque fichier .md, .markdown ou .txt du dossier (et de ses sous-dossiers) devient une note. Le titre est le premier titre, ou à défaut le nom du fichier.",
        "Cada arquivo .md, .markdown ou .txt da pasta (e de suas subpastas) vira uma nota. O título é o primeiro cabeçalho ou, se não houver, o nome do arquivo.",
        "Ogni file .md, .markdown o .txt nella cartella (e nelle sue sottocartelle) diventa una nota. Il titolo è la prima intestazione oppure il nome del file.",
        "フォルダー（とそのサブフォルダー）内の .md、.markdown、.txt ファイルが、それぞれ 1 つのノートになります。タイトルは最初の見出し、なければファイル名です。",
        "文件夹（及其子文件夹）中的每个 .md、.markdown 或 .txt 文件都会成为一条笔记。标题取第一个标题，没有则用文件名。");
    public static string ImportChooseFile => T("Choose file…", "Elegir archivo…",
        "Datei wählen…", "Choisir un fichier…", "Escolher arquivo…", "Scegli file…", "ファイルを選択…", "选择文件…");
    public static string ImportChooseFolder => T("Choose folder…", "Elegir carpeta…",
        "Ordner wählen…", "Choisir un dossier…", "Escolher pasta…", "Scegli cartella…", "フォルダーを選択…", "选择文件夹…");
    public static string ImportChooseZip => T("Choose .zip…", "Elegir .zip…",
        ".zip wählen…", "Choisir un .zip…", "Escolher .zip…", "Scegli .zip…", ".zip を選択…", "选择 .zip…");
    public static string ImportUseWindows => T("Use the one from Windows", "Usar la de Windows",
        "Die von Windows verwenden", "Utiliser celle de Windows", "Usar a do Windows", "Usa quello di Windows", "Windows のものを使う", "使用 Windows 自带的");
    public static string ImportNothingChosen => T("Nothing chosen yet.", "Aún no has elegido nada.",
        "Noch nichts ausgewählt.", "Rien n'a encore été choisi.", "Nada escolhido ainda.", "Non hai ancora scelto nulla.", "まだ何も選択されていません。", "尚未选择。");
    public static string ImportReading => T("Reading…", "Leyendo…",
        "Wird gelesen …", "Lecture…", "Lendo…", "Lettura…", "読み込み中…", "正在读取…");
    public static string ImportImporting => T("Importing…", "Importando…",
        "Wird importiert …", "Importation…", "Importando…", "Importazione…", "インポート中…", "正在导入…");
    public static string ImportRunButton => T("Import", "Importar",
        "Importieren", "Importer", "Importar", "Importa", "インポート", "导入");
    public static string ImportClose => T("Close", "Cerrar",
        "Schließen", "Fermer", "Fechar", "Chiudi", "閉じる", "关闭");
    public static string ImportFolderDialogTitle => T("Choose the folder to import from", "Elige la carpeta de la que importar",
        "Ordner zum Importieren wählen", "Choisir le dossier à importer", "Escolha a pasta da qual importar", "Scegli la cartella da cui importare", "インポート元のフォルダーを選択", "选择要导入的文件夹");
    public static string ImportFilterSticky => T("Sticky Notes database (*.sqlite)|*.sqlite|All files (*.*)|*.*", "Base de datos de Notas rápidas (*.sqlite)|*.sqlite|Todos los archivos (*.*)|*.*",
        "Haftnotizen-Datenbank (*.sqlite)|*.sqlite|Alle Dateien (*.*)|*.*", "Base de données Pense-bêtes (*.sqlite)|*.sqlite|Tous les fichiers (*.*)|*.*", "Banco de dados das Notas Autoadesivas (*.sqlite)|*.sqlite|Todos os arquivos (*.*)|*.*", "Database di Sticky Notes (*.sqlite)|*.sqlite|Tutti i file (*.*)|*.*", "付箋のデータベース (*.sqlite)|*.sqlite|すべてのファイル (*.*)|*.*", "便笺数据库 (*.sqlite)|*.sqlite|所有文件 (*.*)|*.*");
    public static string ImportFilterEvernote => T("Evernote export (*.enex)|*.enex|All files (*.*)|*.*", "Exportación de Evernote (*.enex)|*.enex|Todos los archivos (*.*)|*.*",
        "Evernote-Export (*.enex)|*.enex|Alle Dateien (*.*)|*.*", "Export Evernote (*.enex)|*.enex|Tous les fichiers (*.*)|*.*", "Exportação do Evernote (*.enex)|*.enex|Todos os arquivos (*.*)|*.*", "Esportazione di Evernote (*.enex)|*.enex|Tutti i file (*.*)|*.*", "Evernote のエクスポート (*.enex)|*.enex|すべてのファイル (*.*)|*.*", "Evernote 导出文件 (*.enex)|*.enex|所有文件 (*.*)|*.*");

    public static string ImportWillAdd(int count) => count == 1
        ? T("1 note will be added.", "Se añadirá 1 nota.", "1 Notiz wird hinzugefügt.", "1 note sera ajoutée.", "1 nota será adicionada.", "Verrà aggiunta 1 nota.", "1 件のノートが追加されます。", "将添加 1 条笔记。")
        : T($"{count} notes will be added.", $"Se añadirán {count} notas.", $"{count} Notizen werden hinzugefügt.", $"{count} notes seront ajoutées.", $"{count} notas serão adicionadas.", $"Verranno aggiunte {count} note.", $"{count} 件のノートが追加されます。", $"将添加 {count} 条笔记。");
    public static string ImportNothingToAdd => T("There is nothing new to add.", "No hay nada nuevo que añadir.",
        "Es gibt nichts Neues hinzuzufügen.", "Il n'y a rien de nouveau à ajouter.", "Não há nada de novo para adicionar.", "Non c'è nulla di nuovo da aggiungere.", "追加する新しいものはありません。", "没有可添加的新内容。");
    public static string ImportAlreadyThere(int count) => T(
        $"Already in Aldune (same text and date), not added again: {count}",
        $"Ya están en Aldune (mismo texto y fecha), no se añaden otra vez: {count}",
        $"Bereits in Aldune (gleicher Text und gleiches Datum), nicht erneut hinzugefügt: {count}",
        $"Déjà dans Aldune (même texte et même date), non ajoutées de nouveau : {count}",
        $"Já estão no Aldune (mesmo texto e data), não serão adicionadas de novo: {count}",
        $"Già in Aldune (stesso testo e stessa data), non vengono aggiunte di nuovo: {count}",
        $"すでに Aldune にある（同じテキストと日付）ため追加しません：{count} 件",
        $"已在 Aldune 中（文本和日期相同），不会重复添加：{count} 条");
    public static string ImportSkippedEmpty(int count) => T(
        $"Left out, empty: {count}",
        $"Omitidas, vacías: {count}",
        $"Ausgelassen, leer: {count}",
        $"Ignorées, vides : {count}",
        $"Omitidas, vazias: {count}",
        $"Escluse, vuote: {count}",
        $"除外（空）：{count} 件",
        $"已跳过（为空）：{count} 条");
    public static string ImportSkippedTooLarge(int count) => T(
        $"Left out, too large: {count}",
        $"Omitidas, demasiado grandes: {count}",
        $"Ausgelassen, zu groß: {count}",
        $"Ignorées, trop volumineuses : {count}",
        $"Omitidas, grandes demais: {count}",
        $"Escluse, troppo grandi: {count}",
        $"除外（大きすぎる）：{count} 件",
        $"已跳过（过大）：{count} 条");
    public static string ImportSkippedNotText(int count) => T(
        $"Left out, not plain text (binary or unsupported encoding): {count}",
        $"Omitidos, no son texto (binarios o con una codificación no admitida): {count}",
        $"Ausgelassen, kein reiner Text (binär oder nicht unterstützte Kodierung): {count}",
        $"Ignorés, pas du texte brut (binaires ou encodage non pris en charge) : {count}",
        $"Omitidos, não são texto simples (binários ou codificação não suportada): {count}",
        $"Esclusi, non sono testo semplice (binari o con codifica non supportata): {count}",
        $"除外（プレーンテキストではない：バイナリまたは未対応の文字コード）：{count} 件",
        $"已跳过（不是纯文本：二进制或不支持的编码）：{count} 个");
    public static string ImportSkippedUnreadable(int count) => T(
        $"Left out, could not be read: {count}",
        $"Omitidas, no se pudieron leer: {count}",
        $"Ausgelassen, nicht lesbar: {count}",
        $"Ignorées, illisibles : {count}",
        $"Omitidas, não puderam ser lidas: {count}",
        $"Escluse, non leggibili: {count}",
        $"除外（読み取れない）：{count} 件",
        $"已跳过（无法读取）：{count} 条");
    public static string ImportSkippedLimit(int count) => T(
        $"Left out, beyond the limit of {Aldune.Core.Importing.ImportLimits.MaxNotes} notes per import (import again for the rest): {count}",
        $"Omitidas, por encima del límite de {Aldune.Core.Importing.ImportLimits.MaxNotes} notas por importación (importa de nuevo para el resto): {count}",
        $"Ausgelassen, über dem Limit von {Aldune.Core.Importing.ImportLimits.MaxNotes} Notizen pro Import (importiere erneut für den Rest): {count}",
        $"Ignorées, au-delà de la limite de {Aldune.Core.Importing.ImportLimits.MaxNotes} notes par importation (importez de nouveau pour le reste) : {count}",
        $"Omitidas, acima do limite de {Aldune.Core.Importing.ImportLimits.MaxNotes} notas por importação (importe de novo para o restante): {count}",
        $"Escluse, oltre il limite di {Aldune.Core.Importing.ImportLimits.MaxNotes} note per importazione (importa di nuovo per il resto): {count}",
        $"除外（1 回の上限 {Aldune.Core.Importing.ImportLimits.MaxNotes} 件を超過。残りはもう一度インポート）：{count} 件",
        $"已跳过（超出每次导入 {Aldune.Core.Importing.ImportLimits.MaxNotes} 条的上限，再次导入可带入其余的）：{count} 条");
    public static string ImportAttachmentsIgnored(int attachments, int notes) => T(
        $"{attachments} image, audio, file or drawing attachment(s) in {notes} note(s) are not imported: Aldune only holds text. The text of those notes is imported.",
        $"{attachments} adjunto(s) (imágenes, audio, archivos o dibujos) de {notes} nota(s) no se importan: Aldune solo guarda texto. El texto de esas notas sí se importa.",
        $"{attachments} Anhang/Anhänge (Bilder, Audio, Dateien oder Zeichnungen) in {notes} Notiz(en) werden nicht importiert: Aldune speichert nur Text. Der Text dieser Notizen wird importiert.",
        $"{attachments} pièce(s) jointe(s) (images, audio, fichiers ou dessins) dans {notes} note(s) ne sont pas importées : Aldune ne conserve que du texte. Le texte de ces notes est importé.",
        $"{attachments} anexo(s) (imagens, áudio, arquivos ou desenhos) em {notes} nota(s) não são importados: o Aldune guarda apenas texto. O texto dessas notas é importado.",
        $"{attachments} allegato/i (immagini, audio, file o disegni) in {notes} nota/e non vengono importati: Aldune conserva solo testo. Il testo di quelle note viene importato.",
        $"{notes} 件のノートにある添付 {attachments} 件（画像・音声・ファイル・手書き）はインポートされません。Aldune はテキストのみを保存します。これらのノートのテキストはインポートされます。",
        $"{notes} 条笔记中的 {attachments} 个附件（图片、音频、文件或绘图）不会导入：Aldune 只保存文本。这些笔记的文本会导入。");
    public static string ImportColoursNote => T("Colors are matched to the nearest color of your current note theme. Original dates are kept.",
        "Los colores se ajustan al más cercano del tema de notas actual. Se conservan las fechas originales.",
        "Farben werden der ähnlichsten Farbe deines aktuellen Notizdesigns zugeordnet. Die ursprünglichen Daten bleiben erhalten.",
        "Les couleurs sont associées à la plus proche de votre thème de notes actuel. Les dates d'origine sont conservées.",
        "As cores são associadas à mais próxima do tema de notas atual. As datas originais são mantidas.",
        "I colori vengono abbinati al più vicino del tema note attuale. Le date originali vengono mantenute.",
        "色は現在のノートテーマで最も近い色に置き換えられます。元の日付は保持されます。",
        "颜色会匹配到当前笔记主题中最接近的颜色。原始日期会保留。");
    public static string ImportFailureText(Aldune.Core.Importing.ImportFailure failure, bool sticky) => failure switch
    {
        Aldune.Core.Importing.ImportFailure.NotFound when sticky => T(
            "Sticky Notes data was not found on this account. If you have a copy of plum.sqlite, choose it.",
            "No se han encontrado datos de Notas rápidas en esta cuenta. Si tienes una copia de plum.sqlite, elígela.",
            "Auf diesem Konto wurden keine Haftnotizen-Daten gefunden. Wenn du eine Kopie von plum.sqlite hast, wähle sie.",
            "Aucune donnée Pense-bêtes n'a été trouvée sur ce compte. Si vous avez une copie de plum.sqlite, choisissez-la.",
            "Não foram encontrados dados das Notas Autoadesivas nesta conta. Se você tem uma cópia de plum.sqlite, escolha-a.",
            "Non sono stati trovati dati di Sticky Notes su questo account. Se hai una copia di plum.sqlite, sceglila.",
            "このアカウントで付箋のデータが見つかりませんでした。plum.sqlite のコピーがあれば、それを選んでください。",
            "在此账户上未找到便笺数据。如果你有 plum.sqlite 的副本，请选择它。"),
        Aldune.Core.Importing.ImportFailure.NotFound => T("That file or folder no longer exists.", "Ese archivo o carpeta ya no existe.",
            "Diese Datei oder dieser Ordner existiert nicht mehr.", "Ce fichier ou dossier n'existe plus.", "Esse arquivo ou pasta não existe mais.", "Quel file o cartella non esiste più.", "そのファイルまたはフォルダーはもう存在しません。", "该文件或文件夹已不存在。"),
        Aldune.Core.Importing.ImportFailure.TooLarge => T("That file is too large to import safely.", "Ese archivo es demasiado grande para importarlo con seguridad.",
            "Diese Datei ist zu groß, um sie sicher zu importieren.", "Ce fichier est trop volumineux pour être importé en toute sécurité.", "Esse arquivo é grande demais para ser importado com segurança.", "Quel file è troppo grande per essere importato in sicurezza.", "このファイルは大きすぎて安全にインポートできません。", "该文件太大，无法安全导入。"),
        Aldune.Core.Importing.ImportFailure.WrongFormat => T("That does not look like the right kind of file for this source.", "Eso no parece el tipo de archivo adecuado para este origen.",
            "Das scheint nicht die richtige Dateiart für diese Quelle zu sein.", "Ce n'est pas le bon type de fichier pour cette source.", "Isso não parece ser o tipo de arquivo certo para esta origem.", "Non sembra il tipo di file giusto per questa origine.", "この取り込み元に適したファイルではないようです。", "这看起来不是此来源对应的文件类型。"),
        Aldune.Core.Importing.ImportFailure.NothingFound => T("No notes were found there.", "No se ha encontrado ninguna nota ahí.",
            "Dort wurden keine Notizen gefunden.", "Aucune note n'a été trouvée à cet endroit.", "Nenhuma nota foi encontrada ali.", "Non è stata trovata nessuna nota.", "そこにはノートが見つかりませんでした。", "在那里没有找到笔记。"),
        _ => T("That could not be read.", "No se ha podido leer.",
            "Das konnte nicht gelesen werden.", "Impossible de lire cela.", "Não foi possível ler isso.", "Non è stato possibile leggerlo.", "読み取れませんでした。", "无法读取。"),
    };
    public static string ImportDone(int created, int failed) => failed == 0
        ? T($"Done: {created} note(s) imported.", $"Hecho: {created} nota(s) importada(s).", $"Fertig: {created} Notiz(en) importiert.", $"Terminé : {created} note(s) importée(s).", $"Pronto: {created} nota(s) importada(s).", $"Fatto: {created} nota/e importata/e.", $"完了：{created} 件のノートをインポートしました。", $"完成：已导入 {created} 条笔记。")
        : T($"Done: {created} note(s) imported, {failed} could not be saved.", $"Hecho: {created} nota(s) importada(s); {failed} no se pudieron guardar.", $"Fertig: {created} Notiz(en) importiert, {failed} konnten nicht gespeichert werden.", $"Terminé : {created} note(s) importée(s), {failed} n'ont pas pu être enregistrées.", $"Pronto: {created} nota(s) importada(s); {failed} não puderam ser salvas.", $"Fatto: {created} nota/e importata/e, {failed} non è stato possibile salvarle.", $"完了：{created} 件をインポートし、{failed} 件は保存できませんでした。", $"完成：已导入 {created} 条笔记，{failed} 条无法保存。");

    // --- Backup and restore (Settings > About) ---
    public static string BackupSectionTitle => T("Backup", "Copia de seguridad", "Sicherung", "Sauvegarde", "Backup", "Backup", "バックアップ", "备份");
    public static string BackupAboutHint => T(
        "Saves all your notes and settings in one file. It only restores on this Windows account, because the notes are encrypted with a key tied to it. Aldune also keeps a daily copy for the last 7 days.",
        "Guarda todas tus notas y ajustes en un solo archivo. Solo se puede restaurar en esta cuenta de Windows, porque las notas van cifradas con una clave ligada a ella. Aldune además guarda una copia diaria de los últimos 7 días.",
        "Speichert alle deine Notizen und Einstellungen in einer Datei. Sie lässt sich nur unter diesem Windows-Konto wiederherstellen, weil die Notizen mit einem daran gebundenen Schlüssel verschlüsselt sind. Aldune legt außerdem täglich eine Kopie der letzten 7 Tage an.",
        "Enregistre toutes vos notes et réglages dans un seul fichier. Il ne peut être restauré que sur ce compte Windows, car les notes sont chiffrées avec une clé qui lui est liée. Aldune garde aussi une copie quotidienne des 7 derniers jours.",
        "Salva todas as suas notas e configurações em um único arquivo. Só pode ser restaurado nesta conta do Windows, porque as notas são criptografadas com uma chave ligada a ela. O Aldune também guarda uma cópia diária dos últimos 7 dias.",
        "Salva tutte le note e le impostazioni in un unico file. Si può ripristinare solo su questo account Windows, perché le note sono cifrate con una chiave legata ad esso. Aldune conserva anche una copia giornaliera degli ultimi 7 giorni.",
        "すべてのノートと設定を 1 つのファイルに保存します。ノートはこの Windows アカウントに結び付いた鍵で暗号化されているため、このアカウントでのみ復元できます。Aldune は直近 7 日分の毎日のコピーも保管しています。",
        "将所有笔记和设置保存到一个文件中。由于笔记使用与此 Windows 账户绑定的密钥加密，只能在此账户上恢复。Aldune 还会保留最近 7 天的每日副本。");
    public static string BackupNowButton => T("Back up now…", "Hacer copia ahora…", "Jetzt sichern…", "Sauvegarder maintenant…", "Fazer backup agora…", "Esegui backup ora…", "今すぐバックアップ…", "立即备份…");
    public static string BackupRestoreFileButton => T("Restore from a file…", "Restaurar desde un archivo…", "Aus Datei wiederherstellen…", "Restaurer depuis un fichier…", "Restaurar de um arquivo…", "Ripristina da un file…", "ファイルから復元…", "从文件恢复…");
    public static string BackupRestoreDailyButton => T("Restore a daily copy…", "Restaurar una copia diaria…", "Tageskopie wiederherstellen…", "Restaurer une copie quotidienne…", "Restaurar uma cópia diária…", "Ripristina una copia giornaliera…", "毎日のコピーから復元…", "恢复每日副本…");
    public static string BackupFileFilter => T("Aldune backup (*.zip)|*.zip", "Copia de Aldune (*.zip)|*.zip", "Aldune-Sicherung (*.zip)|*.zip", "Sauvegarde Aldune (*.zip)|*.zip", "Cópia do Aldune (*.zip)|*.zip", "Backup di Aldune (*.zip)|*.zip", "Aldune バックアップ (*.zip)|*.zip", "Aldune 备份 (*.zip)|*.zip");
    public static string BackupNoDailyCopies => T("There are no daily copies yet.", "Todavía no hay copias diarias.", "Es gibt noch keine Tageskopien.", "Il n'y a pas encore de copie quotidienne.", "Ainda não há cópias diárias.", "Non ci sono ancora copie giornaliere.", "毎日のコピーはまだありません。", "还没有每日副本。");
    public static string BackupDailyItem(string day, int notes) => T($"{day} · {notes} notes", $"{day} · {notes} notas", $"{day} · {notes} Notizen", $"{day} · {notes} notes", $"{day} · {notes} notas", $"{day} · {notes} note", $"{day} · ノート {notes} 件", $"{day} · {notes} 条笔记");
    public static string BackupDone(string path, int notes) => T(
        $"Backup saved ({notes} notes):\n{path}",
        $"Copia guardada ({notes} notas):\n{path}",
        $"Sicherung gespeichert ({notes} Notizen):\n{path}",
        $"Sauvegarde enregistrée ({notes} notes) :\n{path}",
        $"Cópia salva ({notes} notas):\n{path}",
        $"Backup salvato ({notes} note):\n{path}",
        $"バックアップを保存しました（ノート {notes} 件）：\n{path}",
        $"备份已保存（{notes} 条笔记）：\n{path}");
    public static string BackupFailed => T("The backup could not be written. Check that the folder is writable and there is free space.", "No se ha podido escribir la copia. Comprueba que la carpeta admite escritura y que hay espacio libre.", "Die Sicherung konnte nicht geschrieben werden. Prüfe, ob der Ordner beschreibbar ist und Speicherplatz frei ist.", "La sauvegarde n'a pas pu être écrite. Vérifiez que le dossier est accessible en écriture et qu'il reste de l'espace.", "Não foi possível gravar a cópia. Verifique se a pasta permite gravação e se há espaço livre.", "Impossibile scrivere il backup. Controlla che la cartella sia scrivibile e che ci sia spazio libero.", "バックアップを書き込めませんでした。フォルダーが書き込み可能で、空き容量があることを確認してください。", "无法写入备份。请检查文件夹是否可写以及是否有可用空间。");
    public static string BackupRestoreConfirm(string whenText, int notes) => T(
        $"Restore the backup from {whenText} ({notes} notes)?\n\nThis REPLACES all your current notes and settings with the ones in the backup, including any note made since then. Your current data is not deleted: it is kept next to the originals as notes.db.before-restore and settings.json.before-restore.\n\nThe restore is applied the next time Aldune starts.",
        $"¿Restaurar la copia del {whenText} ({notes} notas)?\n\nEsto SUSTITUYE todas tus notas y ajustes actuales por los de la copia, incluidas las notas hechas desde entonces. Tus datos actuales no se borran: se guardan junto a los originales como notes.db.before-restore y settings.json.before-restore.\n\nLa restauración se aplica la próxima vez que arranque Aldune.",
        $"Die Sicherung vom {whenText} ({notes} Notizen) wiederherstellen?\n\nDadurch werden alle aktuellen Notizen und Einstellungen durch die der Sicherung ERSETZT, auch Notizen, die seitdem entstanden sind. Deine aktuellen Daten werden nicht gelöscht: Sie bleiben neben den Originalen als notes.db.before-restore und settings.json.before-restore erhalten.\n\nDie Wiederherstellung wird beim nächsten Start von Aldune angewendet.",
        $"Restaurer la sauvegarde du {whenText} ({notes} notes) ?\n\nCela REMPLACE toutes vos notes et réglages actuels par ceux de la sauvegarde, y compris les notes créées depuis. Vos données actuelles ne sont pas supprimées : elles sont conservées à côté des originaux sous les noms notes.db.before-restore et settings.json.before-restore.\n\nLa restauration est appliquée au prochain démarrage d'Aldune.",
        $"Restaurar a cópia de {whenText} ({notes} notas)?\n\nIsso SUBSTITUI todas as suas notas e configurações atuais pelas da cópia, inclusive as notas feitas desde então. Seus dados atuais não são apagados: ficam ao lado dos originais como notes.db.before-restore e settings.json.before-restore.\n\nA restauração é aplicada na próxima vez que o Aldune iniciar.",
        $"Ripristinare il backup del {whenText} ({notes} note)?\n\nQuesto SOSTITUISCE tutte le note e le impostazioni attuali con quelle del backup, comprese le note create da allora. I dati attuali non vengono eliminati: restano accanto agli originali come notes.db.before-restore e settings.json.before-restore.\n\nIl ripristino viene applicato al prossimo avvio di Aldune.",
        $"{whenText} のバックアップ（ノート {notes} 件）を復元しますか？\n\n現在のノートと設定は、その後に作成したノートも含めて、バックアップの内容に置き換えられます。現在のデータは削除されず、元のファイルの隣に notes.db.before-restore と settings.json.before-restore として残ります。\n\n復元は次回 Aldune の起動時に適用されます。",
        $"要恢复 {whenText} 的备份（{notes} 条笔记）吗？\n\n这会用备份中的内容替换你当前所有的笔记和设置，包括此后创建的笔记。当前数据不会被删除：它们会以 notes.db.before-restore 和 settings.json.before-restore 的名称保存在原文件旁边。\n\n恢复将在下次启动 Aldune 时应用。");
    public static string BackupRestoreStaged => T(
        "The restore is ready and will be applied when Aldune starts again.",
        "La restauración está lista y se aplicará cuando Aldune vuelva a arrancar.",
        "Die Wiederherstellung ist vorbereitet und wird beim nächsten Start von Aldune angewendet.",
        "La restauration est prête et sera appliquée au prochain démarrage d'Aldune.",
        "A restauração está pronta e será aplicada quando o Aldune iniciar novamente.",
        "Il ripristino è pronto e verrà applicato al prossimo avvio di Aldune.",
        "復元の準備ができました。次回 Aldune を起動したときに適用されます。",
        "恢复已准备就绪，将在 Aldune 再次启动时应用。");
    public static string BackupRestoreApplied => T(
        "Your backup was restored. The data that was there before is kept as notes.db.before-restore and settings.json.before-restore in the Aldune data folder.",
        "Se ha restaurado tu copia. Los datos que había antes se conservan como notes.db.before-restore y settings.json.before-restore en la carpeta de datos de Aldune.",
        "Deine Sicherung wurde wiederhergestellt. Die bisherigen Daten bleiben als notes.db.before-restore und settings.json.before-restore im Aldune-Datenordner erhalten.",
        "Votre sauvegarde a été restaurée. Les données précédentes sont conservées sous les noms notes.db.before-restore et settings.json.before-restore dans le dossier de données d'Aldune.",
        "Sua cópia foi restaurada. Os dados que existiam antes foram mantidos como notes.db.before-restore e settings.json.before-restore na pasta de dados do Aldune.",
        "Il backup è stato ripristinato. I dati precedenti sono conservati come notes.db.before-restore e settings.json.before-restore nella cartella dati di Aldune.",
        "バックアップを復元しました。それまでのデータは Aldune のデータフォルダーに notes.db.before-restore と settings.json.before-restore として残してあります。",
        "已恢复你的备份。之前的数据在 Aldune 数据文件夹中保留为 notes.db.before-restore 和 settings.json.before-restore。");
    public static string BackupRestoreApplyFailed => T(
        "The pending restore could not be applied (a file is in use or the disk refused). Your current data was not changed; it will be tried again next start.",
        "No se ha podido aplicar la restauración pendiente (un archivo está en uso o el disco la ha rechazado). Tus datos actuales no han cambiado; se reintentará en el próximo arranque.",
        "Die ausstehende Wiederherstellung konnte nicht angewendet werden (eine Datei ist in Benutzung oder der Datenträger hat sie abgelehnt). Deine aktuellen Daten wurden nicht verändert; beim nächsten Start wird es erneut versucht.",
        "La restauration en attente n'a pas pu être appliquée (un fichier est utilisé ou le disque l'a refusée). Vos données actuelles n'ont pas changé ; une nouvelle tentative aura lieu au prochain démarrage.",
        "Não foi possível aplicar a restauração pendente (um arquivo está em uso ou o disco a recusou). Seus dados atuais não foram alterados; será tentado de novo na próxima inicialização.",
        "Impossibile applicare il ripristino in sospeso (un file è in uso o il disco lo ha rifiutato). I dati attuali non sono cambiati; si riproverà al prossimo avvio.",
        "保留中の復元を適用できませんでした（ファイルが使用中か、ディスクが拒否しました）。現在のデータは変更されていません。次回の起動時に再試行します。",
        "无法应用待处理的恢复（文件正在使用或磁盘拒绝了操作）。当前数据未被更改；下次启动时会重试。");
    public static string BackupProblemText(Aldune.Core.BackupProblem problem) => problem switch
    {
        Aldune.Core.BackupProblem.TooNew => T(
            "That backup was made by a newer version of Aldune. Update Aldune to restore it.",
            "Esa copia la hizo una versión más reciente de Aldune. Actualiza Aldune para restaurarla.",
            "Diese Sicherung stammt von einer neueren Aldune-Version. Aktualisiere Aldune, um sie wiederherzustellen.",
            "Cette sauvegarde a été créée par une version plus récente d'Aldune. Mettez Aldune à jour pour la restaurer.",
            "Essa cópia foi feita por uma versão mais recente do Aldune. Atualize o Aldune para restaurá-la.",
            "Quel backup è stato creato da una versione più recente di Aldune. Aggiorna Aldune per ripristinarlo.",
            "このバックアップは、より新しいバージョンの Aldune で作成されました。復元するには Aldune を更新してください。",
            "该备份由更新版本的 Aldune 创建。请更新 Aldune 后再恢复。"),
        Aldune.Core.BackupProblem.KeyNotUsable => T(
            "That backup was made with another Windows account or on another computer, and its notes can only be unlocked there. Nothing was changed. To move notes between computers, use sync.",
            "Esa copia se hizo con otra cuenta de Windows o en otro equipo, y sus notas solo se pueden abrir allí. No se ha cambiado nada. Para llevar notas a otro equipo, usa la sincronización.",
            "Diese Sicherung wurde mit einem anderen Windows-Konto oder auf einem anderen Computer erstellt, und ihre Notizen lassen sich nur dort entsperren. Es wurde nichts geändert. Um Notizen auf einen anderen Computer zu bringen, nutze die Synchronisierung.",
            "Cette sauvegarde a été faite avec un autre compte Windows ou sur un autre ordinateur, et ses notes ne peuvent être déverrouillées que là. Rien n'a été modifié. Pour déplacer des notes vers un autre ordinateur, utilisez la synchronisation.",
            "Essa cópia foi feita com outra conta do Windows ou em outro computador, e suas notas só podem ser abertas lá. Nada foi alterado. Para levar notas a outro computador, use a sincronização.",
            "Quel backup è stato creato con un altro account Windows o su un altro computer, e le sue note si possono sbloccare solo lì. Non è stato cambiato nulla. Per spostare le note su un altro computer, usa la sincronizzazione.",
            "このバックアップは別の Windows アカウントまたは別のコンピューターで作成されたため、ノートはそこでしか開けません。何も変更していません。ノートを別のコンピューターに移すには同期を使ってください。",
            "该备份是用另一个 Windows 账户或在另一台电脑上创建的，其中的笔记只能在那里解锁。未做任何更改。要在电脑之间转移笔记，请使用同步。"),
        Aldune.Core.BackupProblem.DatabaseDamaged => T(
            "The notes inside that backup are damaged, so it cannot be restored. Nothing was changed.",
            "Las notas de esa copia están dañadas y no se puede restaurar. No se ha cambiado nada.",
            "Die Notizen in dieser Sicherung sind beschädigt, sie kann nicht wiederhergestellt werden. Es wurde nichts geändert.",
            "Les notes de cette sauvegarde sont endommagées, elle ne peut pas être restaurée. Rien n'a été modifié.",
            "As notas dessa cópia estão danificadas, então ela não pode ser restaurada. Nada foi alterado.",
            "Le note in quel backup sono danneggiate e non può essere ripristinato. Non è stato cambiato nulla.",
            "このバックアップ内のノートは破損しているため復元できません。何も変更していません。",
            "该备份中的笔记已损坏，无法恢复。未做任何更改。"),
        _ => T(
            "That is not a complete Aldune backup (it needs the notes, the settings and the manifest). Nothing was changed.",
            "Eso no es una copia completa de Aldune (necesita las notas, los ajustes y el manifiesto). No se ha cambiado nada.",
            "Das ist keine vollständige Aldune-Sicherung (sie braucht Notizen, Einstellungen und das Manifest). Es wurde nichts geändert.",
            "Ce n'est pas une sauvegarde Aldune complète (il faut les notes, les réglages et le manifeste). Rien n'a été modifié.",
            "Isso não é uma cópia completa do Aldune (precisa das notas, das configurações e do manifesto). Nada foi alterado.",
            "Non è un backup completo di Aldune (servono le note, le impostazioni e il manifesto). Non è stato cambiato nulla.",
            "これは完全な Aldune バックアップではありません（ノート、設定、マニフェストが必要です）。何も変更していません。",
            "这不是完整的 Aldune 备份（需要笔记、设置和清单）。未做任何更改。"),
    };
}
