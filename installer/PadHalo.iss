; Inno Setup installer for PadHalo.
; Build with build-installer.ps1 from the repository root (or ISCC.exe on this file).

#define PadHaloName "PadHalo"
#define PadHaloVersion "1.4.0"
#define PadHaloExe "PadHalo.exe"

[Setup]
AppId={{8F3C1E62-7A4D-4C2E-B8A1-4E6D5C9F2B73}
AppName={#PadHaloName}
AppVersion={#PadHaloVersion}
AppVerName={#PadHaloName} {#PadHaloVersion}
AppPublisher=PadHalo
AppComments=Borderless controller status HUD for Windows
VersionInfoVersion={#PadHaloVersion}.0
VersionInfoProductName={#PadHaloName}
VersionInfoProductVersion={#PadHaloVersion}.0
VersionInfoDescription=PadHalo {#PadHaloVersion} Setup
VersionInfoCompany=PadHalo

; Per-user install: no administrator prompt is needed, and the destination
; remains freely selectable on the destination page of the wizard.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\PadHalo
DefaultGroupName=PadHalo
DisableProgramGroupPage=yes
AllowNoIcons=yes
UsePreviousAppDir=yes
UsePreviousTasks=yes

OutputDir=..\release
OutputBaseFilename=PadHalo-Setup-{#PadHaloVersion}
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\{#PadHaloExe}
UninstallDisplayName={#PadHaloName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=yes
RestartApplications=no
SetupLogging=yes

[Languages]
Name: "schinese"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "tchinese"; MessagesFile: "compiler:Languages\ChineseTraditional.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
english.CreateDesktopShortcut=Create a desktop shortcut
english.LaunchAfterInstall=Launch PadHalo after installation
schinese.CreateDesktopShortcut=创建桌面快捷方式(&D)
schinese.LaunchAfterInstall=安装完成后启动 PadHalo(&L)
tchinese.CreateDesktopShortcut=建立桌面捷徑(&D)
tchinese.LaunchAfterInstall=安裝完成後啟動 PadHalo(&L)

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopShortcut}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\dist\{#PadHaloExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\PadHalo"; Filename: "{app}\{#PadHaloExe}"; WorkingDir: "{app}"; Comment: "PadHalo controller HUD"
Name: "{autodesktop}\PadHalo"; Filename: "{app}\{#PadHaloExe}"; WorkingDir: "{app}"; Comment: "PadHalo controller HUD"; Tasks: desktopicon

[Run]
Filename: "{app}\{#PadHaloExe}"; Description: "{cm:LaunchAfterInstall}"; Flags: nowait postinstall skipifsilent
