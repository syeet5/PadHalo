; Inno Setup installer for PadHalo.
; Build with build-installer.ps1 from the repository root (or ISCC.exe on this file).

#define PadHaloName "PadHalo"
#define PadHaloVersion "1.5.0"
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
; Always ask for the installer language first. Inno Setup shows this chooser
; before the welcome page, so every user answers the language question first.
ShowLanguageDialog=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
LicenseFile=..\LICENSE.txt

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
english.RepositoryButton=GitHub repository: syeet5/PadHalo (click to open)
schinese.RepositoryButton=GitHub 仓库：syeet5/PadHalo（点击打开）
tchinese.RepositoryButton=GitHub 儲存庫：syeet5/PadHalo（點擊開啟）

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopShortcut}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\dist\{#PadHaloExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\PadHalo"; Filename: "{app}\{#PadHaloExe}"; WorkingDir: "{app}"; Comment: "PadHalo controller HUD"
Name: "{autodesktop}\PadHalo"; Filename: "{app}\{#PadHaloExe}"; WorkingDir: "{app}"; Comment: "PadHalo controller HUD"; Tasks: desktopicon

[Run]
Filename: "{app}\{#PadHaloExe}"; Description: "{cm:LaunchAfterInstall}"; Flags: nowait postinstall skipifsilent

[Code]
procedure OpenRepository(Sender: TObject);
var
  ErrorCode: Integer;
begin
  ShellExec('open', 'https://github.com/syeet5/PadHalo', '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;

procedure InitializeWizard;
var
  RepositoryButton: TNewButton;
begin
  RepositoryButton := TNewButton.Create(WizardForm.WelcomePage);
  RepositoryButton.Parent := WizardForm.WelcomePage;
  RepositoryButton.Left := 0;
  RepositoryButton.Top := WizardForm.WelcomePage.Height - ScaleY(42);
  RepositoryButton.Width := ScaleX(310);
  RepositoryButton.Height := ScaleY(30);
  RepositoryButton.Caption := ExpandConstant('{cm:RepositoryButton}');
  RepositoryButton.OnClick := @OpenRepository;
end;
