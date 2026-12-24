; Inno Setup installer for PadHalo.
; Build with build-installer.ps1 from the repository root (or ISCC.exe on this file).

#define PadHaloName "PadHalo"
#define PadHaloVersion "1.6.0"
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
english.UpdatePageTitle=Automatic update checks
schinese.UpdatePageTitle=自动检查更新
tchinese.UpdatePageTitle=自動檢查更新
english.UpdatePageDescription=Should PadHalo check GitHub for new versions automatically?
schinese.UpdatePageDescription=是否让 PadHalo 自动从 GitHub 检查新版本？
tchinese.UpdatePageDescription=是否讓 PadHalo 自動從 GitHub 檢查新版本？
english.UpdatePageSubCaption=You can change this later in PadHalo under Appearance & preferences. "Yes" checks each time PadHalo starts; no controller data is sent.
schinese.UpdatePageSubCaption=之后可在 PadHalo 的“界面与偏好”中更改。选择“是”会在每次打开 PadHalo 时检查；不会上传任何手柄数据。
tchinese.UpdatePageSubCaption=之後可在 PadHalo 的「介面與偏好」中變更。選擇「是」會在每次開啟 PadHalo 時檢查；不會上傳任何手柄資料。
english.UpdateOptionYes=Yes, check automatically when PadHalo starts (recommended)
schinese.UpdateOptionYes=是，每次打开 PadHalo 时自动检查（推荐）
tchinese.UpdateOptionYes=是，每次開啟 PadHalo 時自動檢查（推薦）
english.UpdateOptionNo=No, do not check automatically
schinese.UpdateOptionNo=否，不自动检查更新
tchinese.UpdateOptionNo=否，不自動檢查更新

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopShortcut}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\dist\{#PadHaloExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion

[Dirs]
Name: "{userappdata}\PadHalo"

; A small one-shot marker hands the language-aware installer choice to the
; app. PadHalo consumes it on its next start and updates only its own
; update.interval setting, preserving every other existing user setting.
[INI]
Filename: "{userappdata}\PadHalo\installer-preferences.ini"; Section: "Updates"; Key: "AutoCheck"; String: "{code:GetUpdatePreference}"

[Icons]
Name: "{autoprograms}\PadHalo"; Filename: "{app}\{#PadHaloExe}"; WorkingDir: "{app}"; Comment: "PadHalo controller HUD"
Name: "{autodesktop}\PadHalo"; Filename: "{app}\{#PadHaloExe}"; WorkingDir: "{app}"; Comment: "PadHalo controller HUD"; Tasks: desktopicon

[Run]
Filename: "{app}\{#PadHaloExe}"; Description: "{cm:LaunchAfterInstall}"; Flags: nowait postinstall skipifsilent

[Code]
var
  UpdatePreferencePage: TInputOptionWizardPage;

procedure OpenRepository(Sender: TObject);
var
  ErrorCode: Integer;
begin
  ShellExec('open', 'https://github.com/syeet5/PadHalo', '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;

function GetUpdatePreference(Param: String): String;
begin
  Result := 'Never';
  if UpdatePreferencePage <> nil then
  begin
    if UpdatePreferencePage.Values[0] then
      Result := 'EveryLaunch'
    else
      Result := 'Never';
  end;
end;

procedure InitializeWizard;
var
  RepositoryButton: TNewButton;
begin
  UpdatePreferencePage := CreateInputOptionPage(wpWelcome,
    ExpandConstant('{cm:UpdatePageTitle}'),
    ExpandConstant('{cm:UpdatePageDescription}'),
    ExpandConstant('{cm:UpdatePageSubCaption}'),
    True, False);
  UpdatePreferencePage.Add(ExpandConstant('{cm:UpdateOptionYes}'));
  UpdatePreferencePage.Add(ExpandConstant('{cm:UpdateOptionNo}'));
  UpdatePreferencePage.Values[0] := True;

  RepositoryButton := TNewButton.Create(WizardForm.WelcomePage);
  RepositoryButton.Parent := WizardForm.WelcomePage;
  RepositoryButton.Left := 0;
  RepositoryButton.Top := WizardForm.WelcomePage.Height - ScaleY(42);
  RepositoryButton.Width := ScaleX(310);
  RepositoryButton.Height := ScaleY(30);
  RepositoryButton.Caption := ExpandConstant('{cm:RepositoryButton}');
  RepositoryButton.OnClick := @OpenRepository;
end;
