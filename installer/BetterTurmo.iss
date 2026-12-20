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
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=Output
OutputBaseFilename=BetterTurmo-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\BetterTurmo.exe
WizardStyle=modern
AppMutex=Local\BetterTurmoApp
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
