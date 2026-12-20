#ifndef Target
#define Target "x64"
#endif
[Setup]
MinVersion=10.0.14393
SetupLogging=no
AppId={{A48E75C1-55F7-459D-B9C0-2FEF54B87A91}
AppName=PeerShare
AppVersion=0.3.0
AppPublisher=PeerShare
DefaultDirName={autopf}\PeerShare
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
UninstallDisplayIcon={app}\PeerShare.exe
[Files]
Source: "..\publish\{#Target}\PeerShare.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\{#Target}\cloudflared.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\{#Target}\cloudflared-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\PeerShare"; Filename: "{app}\PeerShare.exe"
Name: "{autodesktop}\PeerShare"; Filename: "{app}\PeerShare.exe"; Tasks: desktopicon
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
[Run]
Filename: "{app}\PeerShare.exe"; Description: "Launch PeerShare"; Flags: nowait postinstall skipifsilent runasoriginaluser


[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Result := '';
  ExtractTemporaryFile('PeerShare.exe');
  if not Exec(ExpandConstant('{tmp}\PeerShare.exe'), '--check-runtime',
              ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, Code) then
    Result := 'Setup could not launch the bundled runtime. ' + SysErrorMessage(Code)
  else if Code <> 0 then
    Result := 'The bundled .NET Desktop and ASP.NET Core runtime check failed (code ' +
              IntToStr(Code) + '). Check Windows updates and available temporary disk space before retrying.';
end;

