#ifndef Target
#define Target "x64"
#endif
#ifndef App
#define App "HostSide"
#endif
[Setup]
MinVersion=10.0.14393
SetupLogging=no
#if App == "HostSide"
AppId={{A48E75C1-55F7-459D-B9C0-2FEF54B87A91}
#else
AppId={{23833477-544A-4962-A4DB-55086FAFBF71}
#endif
AppName=PeerShare
AppVersion=0.7.0
AppPublisher=PeerShare
DefaultDirName={autopf}\{#App}
DefaultGroupName=PeerShare
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=PeerShare-Setup-{#Target}
Compression=zip
SolidCompression=yes
WizardStyle=modern
#if Target == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
PrivilegesRequired=lowest
UninstallDisplayIcon={app}\{#App}.exe
[Files]
Source: "..\publish\{#App}\{#Target}\{#App}.exe"; DestDir: "{app}"; Flags: ignoreversion
#if App == "HostSide"
Source: "..\publish\{#App}\{#Target}\cloudflared.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\{#App}\{#Target}\cloudflared-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
#endif
#if App == "HostSide"
[InstallDelete]
Type: files; Name: "{app}\PeerShare.exe"
Type: files; Name: "{userprograms}\PeerShare\PeerShare.lnk"
Type: files; Name: "{userdesktop}\PeerShare.lnk"
#endif
[Icons]
Name: "{group}\PeerShare"; Filename: "{app}\{#App}.exe"
Name: "{autodesktop}\PeerShare"; Filename: "{app}\{#App}.exe"; Tasks: desktopicon
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
[Run]
Filename: "{app}\{#App}.exe"; Description: "Launch PeerShare"; Flags: nowait postinstall skipifsilent runasoriginaluser


[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Result := '';
  ExtractTemporaryFile('{#App}.exe');
  if not Exec(ExpandConstant('{tmp}\{#App}.exe'), '--check-runtime',
              ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, Code) then
    Result := 'Setup could not launch the bundled runtime. ' + SysErrorMessage(Code)
  else if Code <> 0 then
    Result := 'The bundled .NET runtime check failed (code ' +
              IntToStr(Code) + '). Check Windows updates and available temporary disk space before retrying.';
end;





