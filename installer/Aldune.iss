#define MyAppName "Aldune"
#define MyAppPublisher "Aldune"
#define MyAppExeName "aldune.exe"
#define SourceDir "..\publish\portable"
#define MyAppVersion GetVersionNumbersString(SourceDir + "\" + MyAppExeName)

[Setup]
ChangesAssociations=yes
AppId={{B7E4E3D1-4A6B-4F30-9A5E-7A9E2B2D0A51}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
; Metadatos explícitos del Setup.exe: la política de SignPath exige nombre de producto y versión en
; todo lo que se firma.
VersionInfoVersion={#MyAppVersion}
VersionInfoProductName={#MyAppName}
VersionInfoCompany={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\Aldune
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Aldune se cierra sola al empezar (ver [Code]): no hace falta cerrarla a mano y el asistente no queda
; debajo de las notas y el dock, que están siempre encima. Sin AppMutex, que paraba el instalador hasta
; cerrarla a mano. El Restart Manager queda de respaldo para versiones que no conocen el aviso de
; cierre (1.0.3 y anteriores): en "Preparando la instalación" ofrece cerrarla.
CloseApplications=force
RestartApplications=no
SetupIconFile=..\src\Aldune\Assets\aldune.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
OutputDir=..\dist
OutputBaseFilename=Aldune-Setup-{#MyAppVersion}
Compression=lzma2/max
SolidCompression=yes
; "dynamic": claro u oscuro según el tema de Windows, como el resto del sistema (Inno Setup 6.6+).
WizardStyle=modern dynamic
; Inno Setup hides the welcome page by default; it is where the large panel with the symbol and the line about keeping notes are shown.
DisableWelcomePage=no
; Panel de bienvenida y ficha de la cabecera con el símbolo de la marca (generados por scripts/branding/generar-iconos.py,
; uno por escala de pantalla: 100, 125, 150 y 200 %). El fondo es el marrón del logo, que se ve bien en el tema claro y en el oscuro.
WizardImageFile=assets\wizard-164x314.png,assets\wizard-192x366.png,assets\wizard-246x459.png,assets\wizard-328x628.png
WizardSmallImageFile=assets\wizard-small-55.png,assets\wizard-small-64.png,assets\wizard-small-80.png,assets\wizard-small-110.png
; WizardStyle "dynamic" takes the images below when Windows is in dark mode (without them the wizard showed no panel there). The artwork is the same: it
; already sits on the dark brown of the logo.
WizardImageFileDynamicDark=assets\wizard-164x314.png,assets\wizard-192x366.png,assets\wizard-246x459.png,assets\wizard-328x628.png
WizardSmallImageFileDynamicDark=assets\wizard-small-55.png,assets\wizard-small-64.png,assets\wizard-small-80.png,assets\wizard-small-110.png
; Enlaces que Windows enseña en «Aplicaciones instaladas».
AppPublisherURL=https://github.com/NachoPola16/aldune
AppSupportURL=https://github.com/NachoPola16/aldune/issues
AppUpdatesURL=https://github.com/NachoPola16/aldune/releases
; Sin preguntar el idioma si el de Windows es uno de los dos del instalador: ese diálogo sale antes de
; InitializeSetup, con Aldune todavía abierta, y quedaba tapado por sus ventanas. Con otro idioma de
; Windows se sigue preguntando.
ShowLanguageDialog=auto

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion restartreplace

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent
; En una instalación silenciosa no hay casilla: se vuelve a abrir solo si estaba abierta.
Filename: "{app}\{#MyAppExeName}"; Flags: nowait skipifnotsilent; Check: WasRunning

[Registry]
Root: HKCU; Subkey: "Software\Classes\aldune"; ValueType: string; ValueName: ""; ValueData: "URL:Aldune"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\aldune"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\aldune\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""
; El arranque con Windows lo escribe la propia app (StartupRegistration), no el instalador. Sin esto
; la entrada se quedaba al desinstalar, apuntando a un ejecutable que ya no existe. Las notas en
; %LOCALAPPDATA%\Aldune no se tocan: desinstalar no debe borrar datos del usuario.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "Aldune"; ValueType: none; Flags: uninsdeletevalue dontcreatekey
; "Abrir con → Aldune" para .md, .markdown y .txt, sin hacerse el programa predeterminado (spec de notas
; vinculadas, decisión 6). Solo se añade a OpenWithProgids: lo que el usuario tenga elegido no cambia.
Root: HKCU; Subkey: "Software\Classes\Aldune.LinkedNote"; ValueType: string; ValueName: ""; ValueData: "Aldune"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Aldune.LinkedNote\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"
Root: HKCU; Subkey: "Software\Classes\Aldune.LinkedNote\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""
Root: HKCU; Subkey: "Software\Classes\.md\OpenWithProgids"; ValueType: string; ValueName: "Aldune.LinkedNote"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.markdown\OpenWithProgids"; ValueType: string; ValueName: "Aldune.LinkedNote"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.txt\OpenWithProgids"; ValueType: string; ValueName: "Aldune.LinkedNote"; ValueData: ""; Flags: uninsdeletevalue

[Messages]
; Bienvenida con una frase que tranquiliza a quien actualiza: sus notas y ajustes no se tocan.
english.WelcomeLabel2=This will install [name/ver] on your computer.%n%nYour notes and settings are kept when you update.
spanish.WelcomeLabel2=Esto instalará [name/ver] en tu equipo.%n%nAl actualizar se conservan tus notas y ajustes.
german.WelcomeLabel2=Dies installiert [name/ver] auf deinem Computer.%n%nBeim Aktualisieren bleiben deine Notizen und Einstellungen erhalten.
french.WelcomeLabel2=Ceci va installer [name/ver] sur votre ordinateur.%n%nVos notes et vos réglages sont conservés lors d'une mise à jour.
brazilianportuguese.WelcomeLabel2=Isto instalará o [name/ver] no seu computador.%n%nSuas notas e configurações são mantidas ao atualizar.
italian.WelcomeLabel2=Verrà installato [name/ver] sul computer.%n%nLe note e le impostazioni vengono conservate durante l'aggiornamento.
japanese.WelcomeLabel2=[name/ver] をコンピューターにインストールします。%n%nアップデートしても、ノートと設定はそのまま残ります。

[CustomMessages]
english.CloseAldune=Aldune is still running. Close it (tray icon > Exit) and press Retry.
spanish.CloseAldune=Aldune sigue abierta. Ciérrala (icono de la bandeja > Salir) y pulsa Reintentar.
german.CloseAldune=Aldune läuft noch. Schließe es (Symbol im Infobereich > Beenden) und versuche es erneut.
french.CloseAldune=Aldune est toujours ouvert. Fermez-le (icône de la zone de notification > Quitter) et réessayez.
brazilianportuguese.CloseAldune=O Aldune ainda está aberto. Feche-o (ícone na área de notificação > Sair) e tente novamente.
italian.CloseAldune=Aldune è ancora in esecuzione. Chiudilo (icona nell'area di notifica > Esci) e riprova.
japanese.CloseAldune=Aldune はまだ実行中です。通知領域のアイコン > 終了 で閉じてから、[再試行] を押してください。

[Code]
// Mismos nombres que BrandIdentity.SingleInstanceMutexName y SingleInstanceQuitEventName.
const
  AppMutexName = 'AlduneSingleInstance';
  QuitEventName = 'AlduneQuit';
  EVENT_MODIFY_STATE = $0002;

var
  ClosedRunningApp: Boolean;
  Installed: Boolean;
  ExeToRelaunch: String;

function OpenEvent(DesiredAccess: Cardinal; InheritHandle: BOOL; Name: String): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Handle: THandle): BOOL;
  external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

// Pide a Aldune que se cierre (guarda las notas abiertas y sale) y espera hasta 10 s. Devuelve si
// ya no está abierta. Una versión que no conoce el aviso no crea el evento: se deja al Restart
// Manager (instalar) o a la pregunta de CloseOrAsk (desinstalar).
function CloseRunningAldune(): Boolean;
var
  Handle: THandle;
  Waited: Integer;
begin
  Result := not CheckForMutexes(AppMutexName);
  if Result then Exit;
  Handle := OpenEvent(EVENT_MODIFY_STATE, False, QuitEventName);
  if Handle = 0 then Exit;
  SetEvent(Handle);
  CloseHandle(Handle);
  Waited := 0;
  while CheckForMutexes(AppMutexName) and (Waited < 10000) do
  begin
    Sleep(200);
    Waited := Waited + 200;
  end;
  Result := not CheckForMutexes(AppMutexName);
  ClosedRunningApp := Result;
end;

function WasRunning(): Boolean;
begin
  Result := ClosedRunningApp;
end;

// Antes de enseñar el asistente: así ninguna ventana de Aldune (siempre encima) lo tapa.
function InitializeSetup(): Boolean;
begin
  CloseRunningAldune();
  Result := True;
end;

procedure InitializeWizard();
begin
  ExeToRelaunch := AddBackslash(WizardDirValue) + '{#MyAppExeName}';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then Installed := True;
end;

// Si se cerró Aldune para instalar y al final no se instaló (cancelar), se vuelve a abrir la de antes.
procedure DeinitializeSetup();
var
  ResultCode: Integer;
begin
  if ClosedRunningApp and not Installed and (ExeToRelaunch <> '') and FileExists(ExeToRelaunch) then
    Exec(ExeToRelaunch, '', '', SW_SHOWNORMAL, ewNoWait, ResultCode);
end;

// Desinstalar: se cierra sola si puede; si es una versión antigua, se pide cerrarla a mano.
function InitializeUninstall(): Boolean;
begin
  Result := True;
  while not CloseRunningAldune() do
  begin
    // A silent uninstall cannot ask: one attempt, and stop (the default answer of the box would be Retry, forever).
    if UninstallSilent or (MsgBox(CustomMessage('CloseAldune'), mbError, MB_RETRYCANCEL) = IDCANCEL) then
    begin
      Result := False;
      Exit;
    end;
  end;
end;
