; Installer per MonitorExtender.Server, compilato con Inno Setup 6 (ISCC.exe).
; Non si compila a mano: usa tools\build-installer.ps1, che passa MyAppVersion e SourceDir.
;
;   powershell -File tools\build-installer.ps1 -Version 1.0.0
;
; Produce dist\MonitorExtenderSetup-<versione>.exe

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0-dev"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\MonitorExtender-" + MyAppVersion + "-win-x64"
#endif

[Setup]
; Fissato una volta per sempre: non generarne uno nuovo, altrimenti Windows non riconosce
; piu' gli aggiornamenti come lo stesso programma.
AppId={{42F6590E-F2EA-42AD-B434-B2E3CC06E09A}
AppName=MonitorExtender
AppVersion={#MyAppVersion}
AppPublisher=Gioele Mantello
AppPublisherURL=https://github.com/Gioixxx/MonitorExtender
DefaultDirName={localappdata}\MonitorExtender
DefaultGroupName=MonitorExtender
DisableProgramGroupPage=yes
; Nessun privilegio di amministratore per l'installer stesso: autostart.ps1 gira gia' senza
; admin per scelta (i servizi Windows non possono catturare lo schermo), e setup-network.ps1
; si autoeleva da solo con un proprio prompt UAC quando serve. Chiedere admin qui in piu'
; darebbe due UAC scollegati per la stessa installazione.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=MonitorExtenderSetup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
LicenseFile=..\LICENSE
SetupIconFile=..\src\MonitorExtender.Server\icon.ico
; Stesso disegno dell'app Android: si rigenerano con tools\make-installer-art.py.
WizardImageFile=art\wizard-164.bmp,art\wizard-246.bmp,art\wizard-328.bmp
WizardSmallImageFile=art\small-55.bmp,art\small-83.bmp,art\small-110.bmp,art\small-138.bmp
; Inno 6 la salta per default, ed e' la pagina in cui l'immagine grande si vede per prima.
DisableWelcomePage=no
; Gestisce da solo l'eseguibile bloccato da un'istanza gia' in esecuzione, sia
; nell'installazione/aggiornamento sia nella disinstallazione.
CloseApplications=yes
CloseApplicationsFilter=MonitorExtender.Server.exe
RestartApplications=no
UninstallDisplayIcon={app}\MonitorExtender.Server.exe

[Languages]
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "network"; Description: "Configura la rete per il Wi-Fi (apre una finestra separata da autorizzare)"
Name: "network\trust"; Description: "Considera questa rete come attendibile, anche se Windows la segna come pubblica"; Flags: unchecked
Name: "autostart"; Description: "Avvia MonitorExtender automaticamente all'accesso"
Name: "desktopicon"; Description: "Crea un'icona sul desktop"; Flags: unchecked
Name: "vdd"; Description: "Includi Virtual Driver Control per un secondo schermo esteso vero (componente di terze parti, richiede un'autorizzazione separata)"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Virtual Driver Control (VirtualDrivers, MIT) — driver Indirect Display di terze parti,
; scaricato e verificato da tools\fetch-vdd.ps1, mai committato nel repository.
Source: "..\third_party\vdd\*"; DestDir: "{app}\thirdparty\vdd"; Flags: ignoreversion recursesubdirs createallsubdirs; Tasks: vdd

[Icons]
Name: "{group}\MonitorExtender"; Filename: "{app}\MonitorExtender.Server.exe"
Name: "{autodesktop}\MonitorExtender"; Filename: "{app}\MonitorExtender.Server.exe"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; Parameters: "-ExecutionPolicy Bypass -NoProfile -File ""{app}\tools\setup-network.ps1"" -Port 8080 -DiscoveryPort 8079{code:TrustNetworkArg}"; Tasks: network; StatusMsg: "Configurazione della rete..."; Flags: waituntilterminated runhidden
Filename: "powershell.exe"; Parameters: "-ExecutionPolicy Bypass -NoProfile -File ""{app}\tools\autostart.ps1"" -Exe ""{app}\MonitorExtender.Server.exe"""; Tasks: autostart; StatusMsg: "Registrazione avvio automatico..."; Flags: waituntilterminated runhidden
Filename: "{app}\MonitorExtender.Server.exe"; Description: "Avvia MonitorExtender adesso"; Flags: nowait postinstall skipifsilent
; VDD Control e' asInvoker: non serve autoelevarlo, gestisce da se' l'UAC quando si clicca
; "Installa" nella sua finestra. WorkingDir e' necessario perche' l'app legge Dependencies\
; e SignedDrivers\ come percorsi relativi alla propria cartella.
Filename: "{app}\thirdparty\vdd\VDD Control.exe"; WorkingDir: "{app}\thirdparty\vdd"; Description: "Apri Virtual Driver Control per installare il secondo schermo (clicca ""Installa"" nella sua finestra)"; Tasks: vdd; Flags: postinstall nowait skipifsilent
; Deselezionata: aprire il browser senza che sia stato chiesto sarebbe invadente.
Filename: "https://gioixxx.github.io/Cv_PortFolio/"; Description: "Visita il portfolio di Gioele Mantello, che ha sviluppato MonitorExtender"; Flags: shellexec postinstall nowait skipifsilent unchecked

[UninstallRun]
; Idempotenti entrambi: si possono richiamare sempre, a prescindere da quali caselle
; erano state scelte in installazione.
Filename: "powershell.exe"; Parameters: "-ExecutionPolicy Bypass -NoProfile -File ""{app}\tools\autostart.ps1"" -Remove"; RunOnceId: "RemoveAutostart"; Flags: waituntilterminated runhidden
Filename: "powershell.exe"; Parameters: "-ExecutionPolicy Bypass -NoProfile -File ""{app}\tools\setup-network.ps1"" -Remove"; RunOnceId: "RemoveNetwork"; Flags: waituntilterminated runhidden
; Nessuna voce per "vdd", di proposito: il monitor virtuale deve restare disponibile anche
; dopo aver disinstallato MonitorExtender (decisione presa con l'utente, vedi decisions.md
; "Secondo schermo: il monitor virtuale resta sempre presente"). Disinstallarlo e' una scelta
; dell'utente da Impostazioni > App, non un effetto collaterale automatico di questo installer.

[Code]
function TrustNetworkArg(Param: String): String;
begin
  if WizardIsTaskSelected('network\trust') then
    Result := ' -TrustNetwork'
  else
    Result := '';
end;
