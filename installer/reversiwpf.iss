#ifndef AppVersion
  #error AppVersion must be supplied with /DAppVersion
#endif

#ifndef AppDir
  #define AppDir "..\artifacts\app"
#endif
#ifndef CloseApps
  #define CloseApps "yes"
#endif

[Setup]
CloseApplications={#CloseApps}
; Keep this ID and the names: updates find the existing installation by them.
AppId={{A0F5E99B-E37E-40BE-9D77-1D897347D430}
AppName=ReversiWpf
AppVersion={#AppVersion}
AppVerName=ReversiWpf {#AppVersion}
UninstallDisplayName=ReversiWpf
AppPublisher=Y.Y Magic
AppPublisherURL=https://github.com/yuta-yoshinaga/reversiwpf
AppSupportURL=https://github.com/yuta-yoshinaga/reversiwpf
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\ReversiWpf
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
SetupIconFile=..\ReversiWpf\favicon.ico
UninstallDisplayIcon={app}\ReversiWpf.exe
OutputDir=..\artifacts\installer
OutputBaseFilename=ReversiWpf-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; The app is self-contained and runs on supported 64-bit Windows 10 and later.
ArchitecturesAllowed=x64compatible
; Windows 10 version 1607 is the minimum supported release.
MinVersion=10.0.14393

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"

[Files]
Source: "{#AppDir}\ReversiWpf.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

; Remove the configuration file shipped by 1.x during upgrades.
[InstallDelete]
Type: files; Name: "{app}\ReversiWpf.exe.config"

[Icons]
Name: "{autoprograms}\ReversiWpf"; Filename: "{app}\ReversiWpf.exe"
Name: "{autodesktop}\ReversiWpf"; Filename: "{app}\ReversiWpf.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ReversiWpf.exe"; Description: "{cm:LaunchProgram,ReversiWpf}"; Flags: nowait postinstall skipifsilent; Check: not IsUpdate
Filename: "{app}\ReversiWpf.exe"; Flags: nowait; Check: IsUpdate

[Code]
// The app starts the installer of a new version with /UPDATE=1 (MainWindow and ReversiUpdater).
function IsUpdate(): Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

// Windows may keep the executable locked for a moment after the app exits.
function IsAppLocked(AppPath: string): Boolean;
var
  LockFile: TFileStream;
  Retry: Integer;
begin
  Result := True;
  for Retry := 0 to 12 do
  begin
    try
      LockFile := TFileStream.Create(AppPath, fmOpenReadWrite or fmShareExclusive);
      LockFile.Free;
      Result := False;
      Exit;
    except
      if Retry < 12 then
        Sleep(250);
    end;
  end;
end;

// Wait for the app to release its executable before replacing it during an update.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  AppPath: string;
  Attempt: Integer;
begin
  Result := '';
  if not IsUpdate() then
    Exit;
  AppPath := ExpandConstant('{app}\ReversiWpf.exe');
  if not FileExists(AppPath) then
    Exit;
  for Attempt := 1 to 10 do
    if not IsAppLocked(AppPath) then
      Exit;
  Result := 'ReversiWpf is still running, so it was not updated. Close it and try again.';
end;

// Removing the files of a running app would leave half of it behind.
function InitializeUninstall(): Boolean;
var
  AppPath: string;
begin
  Result := True;
  AppPath := ExpandConstant('{app}\ReversiWpf.exe');
  if not FileExists(AppPath) then
    Exit;
  while IsAppLocked(AppPath) do
    if SuppressibleMsgBox(FmtMessage(SetupMessage(msgUninstallAppRunningError), ['ReversiWpf']), mbError, MB_OKCANCEL, IDCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
end;
