#define MyAppName "УтильКот"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "UtilCat"
#define MyAppExeName "UtilCat.exe"

[Setup]
AppId={{8D6E4A9F-51B7-4E2A-9B0E-42A1B9A2C001}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\UtilCat
DefaultGroupName={#MyAppName}
OutputDir=..\Output
OutputBaseFilename=UtilCat_Setup_Win64
Compression=lzma
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\..\Builds\Windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "UtilCat_BackUpThisFolder_ButDontShipItWithYourGame\*,UtilCat_BurstDebugInformation_DoNotShip\*"

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
