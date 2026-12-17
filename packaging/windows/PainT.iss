; Inno Setup script. Defines expected from the command line: AppVersion, PublishDir, OutputDir.
[Setup]
AppName=PainT
AppVersion={#AppVersion}
AppPublisher=PainT
DefaultDirName={autopf}\PainT
DefaultGroupName=PainT
OutputDir={#OutputDir}
OutputBaseFilename=PainT-{#AppVersion}-win-x64-setup
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UninstallDisplayIcon={app}\PainT.exe

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\PainT"; Filename: "{app}\PainT.exe"
Name: "{autodesktop}\PainT"; Filename: "{app}\PainT.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Registry]
Root: HKA; Subkey: "Software\Classes\.s2d"; ValueType: string; ValueData: "PainT.Project"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\PainT.Project"; ValueType: string; ValueData: "PainT project"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\PainT.Project\shell\open\command"; ValueType: string; ValueData: """{app}\PainT.exe"" ""%1"""

[Run]
Filename: "{app}\PainT.exe"; Description: "Launch PainT"; Flags: nowait postinstall skipifsilent
