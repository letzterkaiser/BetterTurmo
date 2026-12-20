; Built by installer\build.ps1 (needs Inno Setup 6). Per-user install, no administrator prompt; the app asks for elevation itself when CPU sensors are on.
#define AppVersion GetEnv("BT_VERSION")
[Setup]
AppId={{B7D1C0A4-5E2F-4C58-9A77-0B3F6E1D2A94}
AppName=BetterTurmo
AppVersion={#AppVersion}
AppPublisher=letzterkaiser
DefaultDirName={autopf}\BetterTurmo
DefaultGroupName=BetterTurmo
PrivilegesRequired=lowest
; the in-app updater passes /ALLUSERS or /CURRENTUSER to keep the install mode
PrivilegesRequiredOverridesAllowed=commandline dialog
OutputDir=Output
OutputBaseFilename=BetterTurmo-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\BetterTurmo.exe
WizardStyle=modern
#ifndef NoMutex
AppMutex=Local\BetterTurmoApp
#endif
SetupIconFile=..\app\logo.ico

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\BetterTurmo"; Filename: "{app}\BetterTurmo.exe"
Name: "{autodesktop}\BetterTurmo"; Filename: "{app}\BetterTurmo.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Registry]
; the app's "Start with Windows" entry (non-elevated form); the elevated form is a scheduled task, removed below
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "BetterTurmo"; Flags: uninsdeletevalue

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/Delete /TN BetterTurmo /F"; Flags: runhidden; RunOnceId: "DelTask"

[Run]
Filename: "{app}\BetterTurmo.exe"; Description: "Start BetterTurmo"; Flags: nowait postinstall skipifsilent
; after an update started by the app itself (it passes /relaunch=1), start the new version again
Filename: "{app}\BetterTurmo.exe"; Parameters: "--tray"; Flags: nowait; Check: Relaunch

[Code]
function Relaunch: Boolean;
begin
  Result := ExpandConstant('{param:relaunch|0}') = '1';
end;
