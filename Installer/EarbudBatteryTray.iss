#define MyAppName "EarbudBatteryTray"
#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif

[Setup]
AppId={{B1E4D9A2-1B32-4F4E-8D5A-EARBUDTRAY01}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=EarbudBatteryTray
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
OutputDir=..\artifacts
OutputBaseFilename={#MyAppName}-v{#MyAppVersion}-win-x64-setup
Compression=lzma
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
WizardStyle=modern
LicenseFile=..\LICENSE

[Tasks]
Name: "startup"; Description: "开机时自动启动"; GroupDescription: "附加选项:"; Flags: unchecked

[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\EarbudBatteryTray.exe"
Name: "{userstartup}\{#MyAppName}"; Filename: "{app}\EarbudBatteryTray.exe"; Tasks: startup

[Run]
Filename: "{app}\EarbudBatteryTray.exe"; Description: "启动 {#MyAppName}"; Flags: nowait postinstall skipifsilent
