; DailyToDo 安装脚本 (Inno Setup 7)
#define MyAppName "DailyToDo"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "DailyToDo"
#define MyAppExeName "DailyToDo.exe"

[Setup]
AppId={{8F3E0C4A-3D6B-4F2E-9C1A-2B7E5D4A9F31}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\DailyToDo
DefaultGroupName=DailyToDo
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=Output
OutputBaseFilename=DailyToDo-Setup
SetupIconFile=..\src\DailyToDo\Assets\app.ico
UninstallDisplayIcon={app}\DailyToDo.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "chinesesimp"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务:"; Flags: unchecked

[Files]
Source: "..\publish\DailyToDo.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\DailyToDo"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\DailyToDo"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "启动 DailyToDo"; Flags: nowait postinstall skipifsilent
