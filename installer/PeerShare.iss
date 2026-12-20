[Setup]
AppId={{A48E75C1-55F7-459D-B9C0-2FEF54B87A91}
AppName=PeerShare
AppVersion=0.1.0
AppPublisher=PeerShare
DefaultDirName={autopf}\PeerShare
DefaultGroupName=PeerShare
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=PeerShare-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
UninstallDisplayIcon={app}\PeerShare.exe
[Files]
Source: "..\publish\PeerShare.exe"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\PeerShare"; Filename: "{app}\PeerShare.exe"
Name: "{autodesktop}\PeerShare"; Filename: "{app}\PeerShare.exe"; Tasks: desktopicon
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
[Run]
Filename: "{app}\PeerShare.exe"; Description: "Launch PeerShare"; Flags: nowait postinstall skipifsilent runasoriginaluser
