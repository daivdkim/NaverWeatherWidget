; ============================================================================
; Renameable metadata — edit only these #define values when renaming the app.
; NEVER change AppIdGuid after release (used by Windows to track upgrades).
; ============================================================================
#define AppName "NaverWeatherWidget"
#define AppDisplayName "NaverWeatherWidget"
#define AppFolderName "NaverWeatherWidget"
#define AppExeName "NaverWeatherWidget.exe"
#define AppPublisher "daivdkim"
#define AppURL "https://github.com/daivdkim/NaverWeatherWidget"
#define AppRunValueName "NaverWeatherWidget"
#define AppMutexName "Local\NaverWeatherWidgetSingle"
#define AppIdGuid "{{8E4C7B2A-6F1D-4A93-B5E2-9C3D1F7A8E64}"

; Build-time overrides passed by scripts/package-installer.ps1
#ifndef AppVersion
  #define AppVersion "1.2.1"
#endif
#ifndef StageDir
  #define StageDir "..\dist\stage"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif
#ifndef OutputBaseName
  #define OutputBaseName AppName + "-v" + AppVersion + "-setup"
#endif

[Setup]
AppId={#AppIdGuid}
AppName={#AppDisplayName}
AppVersion={#AppVersion}
AppVerName={#AppDisplayName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
AppUpdatesURL={#AppURL}/releases
DefaultDirName={localappdata}\Programs\{#AppFolderName}
DefaultGroupName={#AppDisplayName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
AppMutex={#AppMutexName}
CloseApplications=yes
RestartApplications=no
SetupIconFile={#StageDir}\assets\app.ico
UninstallDisplayIcon={app}\bin\{#AppExeName}
UninstallDisplayName={#AppDisplayName}
LicenseFile={#StageDir}\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=auto
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppDisplayName}
VersionInfoProductVersion={#AppVersion}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"

[CustomMessages]
english.LaunchAfterInstall=Launch {#AppDisplayName} now
korean.LaunchAfterInstall=지금 {#AppDisplayName} 실행
english.DesktopShortcutTask=Create a &desktop shortcut
korean.DesktopShortcutTask=바탕화면에 바로가기 만들기(&D)
english.WebView2MissingMsg=Microsoft Edge WebView2 Runtime is not installed on this PC.%n{#AppDisplayName} requires WebView2 Runtime to run.%n%nOpen the official Microsoft download page now?
korean.WebView2MissingMsg=이 PC에 Microsoft Edge WebView2 런타임이 설치되어 있지 않습니다.%n{#AppDisplayName} 실행에는 WebView2 런타임이 필요합니다.%n%n지금 Microsoft 공식 다운로드 페이지를 여시겠습니까?
english.KeepOrDeleteSettingsMsg=Do you also want to delete saved settings, cache, logs, and browser data?%n(bin\config.json, bin\weather_cache.json, bin\widget.log, userdata\)%n%nChoose "No" to keep your settings for future reinstalls.
korean.KeepOrDeleteSettingsMsg=저장된 설정, 캐시, 로그 및 브라우저 데이터도 함께 삭제할까요?%n(bin\config.json, bin\weather_cache.json, bin\widget.log, userdata\)%n%n재설치 시 설정을 유지하려면 "아니요"를 선택하세요.
english.UpdateAutoStartMsg=Windows auto-start for {#AppDisplayName} is currently pointing to another location:%n%nCurrent: %1%nNew: %2%n%nDo you want to update it to the newly installed executable?
korean.UpdateAutoStartMsg={#AppDisplayName}의 Windows 시작 시 자동 실행 항목이 다른 폴더를 가리키고 있습니다.%n%n현재 경로: %1%n새 설치 경로: %2%n%n새로 설치한 실행 파일로 변경할까요?

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopShortcutTask}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#StageDir}\bin\*"; DestDir: "{app}\bin"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StageDir}\www\*"; DestDir: "{app}\www"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StageDir}\assets\*"; DestDir: "{app}\assets"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StageDir}\launch.cmd"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#StageDir}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#StageDir}\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#StageDir}\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#StageDir}\README.ko.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppDisplayName}"; Filename: "{app}\bin\{#AppExeName}"; WorkingDir: "{app}\bin"; IconFilename: "{app}\assets\app.ico"
Name: "{autodesktop}\{#AppDisplayName}"; Filename: "{app}\bin\{#AppExeName}"; WorkingDir: "{app}\bin"; IconFilename: "{app}\assets\app.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\bin\{#AppExeName}"; WorkingDir: "{app}\bin"; Description: "{cm:LaunchAfterInstall}"; Flags: nowait postinstall skipifsilent

[Code]
const
  WebView2Guid = '{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  WebView2Url = 'https://developer.microsoft.com/en-us/microsoft-edge/webview2/';
  RunKeyPath = 'Software\Microsoft\Windows\CurrentVersion\Run';

function HasValidWebView2Version(RootKey: Integer; SubKey: string): Boolean;
var
  Ver: string;
begin
  Result := False;
  if RegQueryStringValue(RootKey, SubKey, 'pv', Ver) then
  begin
    Ver := Trim(Ver);
    if (Ver <> '') and (Ver <> '0.0.0.0') then
      Result := True;
  end;
end;

function IsWebView2Installed(): Boolean;
begin
  Result :=
    HasValidWebView2Version(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\' + WebView2Guid) or
    HasValidWebView2Version(HKLM, 'SOFTWARE\Microsoft\EdgeUpdate\Clients\' + WebView2Guid) or
    HasValidWebView2Version(HKCU, 'Software\Microsoft\EdgeUpdate\Clients\' + WebView2Guid);
end;

function InitializeSetup(): Boolean;
var
  ErrCode: Integer;
begin
  Result := True;
  if (not IsWebView2Installed()) and (not WizardSilent()) then
  begin
    if MsgBox(CustomMessage('WebView2MissingMsg'), mbConfirmation, MB_YESNO) = IDYES then
    begin
      ShellExec('open', WebView2Url, '', '', SW_SHOWNORMAL, ewNoWait, ErrCode);
    end;
  end;
end;

function StripQuotes(S: string): string;
var
  T: string;
begin
  T := Trim(S);
  if (Length(T) >= 2) and (T[1] = '"') and (T[Length(T)] = '"') then
    Result := Copy(T, 2, Length(T) - 2)
  else
    Result := T;
end;

procedure PromptUpdateAutoStartIfDifferent();
var
  RunVal: string;
  CurrentExe: string;
  ExpectedExe: string;
begin
  if WizardSilent() then
    Exit;
  if RegQueryStringValue(HKCU, RunKeyPath, '{#AppRunValueName}', RunVal) then
  begin
    CurrentExe := Trim(StripQuotes(RunVal));
    ExpectedExe := ExpandConstant('{app}\bin\{#AppExeName}');
    if (CurrentExe <> '') and (CompareText(CurrentExe, ExpectedExe) <> 0) then
    begin
      if MsgBox(FmtMessage(CustomMessage('UpdateAutoStartMsg'), [CurrentExe, ExpectedExe]), mbConfirmation, MB_YESNO or MB_DEFBUTTON1) = IDYES then
      begin
        RegWriteStringValue(HKCU, RunKeyPath, '{#AppRunValueName}', '"' + ExpectedExe + '"');
      end;
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    PromptUpdateAutoStartIfDifferent();
  end;
end;

procedure RemoveAutoStartIfMatchesInstallDir();
var
  RunVal: string;
  ExpectedExe: string;
begin
  if RegQueryStringValue(HKCU, RunKeyPath, '{#AppRunValueName}', RunVal) then
  begin
    ExpectedExe := ExpandConstant('{app}\bin\{#AppExeName}');
    if CompareText(Trim(StripQuotes(RunVal)), ExpectedExe) = 0 then
    begin
      RegDeleteValue(HKCU, RunKeyPath, '{#AppRunValueName}');
    end;
  end;
end;

function HasUserData(): Boolean;
begin
  Result :=
    FileExists(ExpandConstant('{app}\bin\config.json')) or
    FileExists(ExpandConstant('{app}\bin\weather_cache.json')) or
    FileExists(ExpandConstant('{app}\bin\widget.log')) or
    DirExists(ExpandConstant('{app}\userdata'));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    RemoveAutoStartIfMatchesInstallDir();
    if HasUserData() then
    begin
      if SuppressibleMsgBox(CustomMessage('KeepOrDeleteSettingsMsg'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      begin
        DeleteFile(ExpandConstant('{app}\bin\config.json'));
        DeleteFile(ExpandConstant('{app}\bin\weather_cache.json'));
        DeleteFile(ExpandConstant('{app}\bin\widget.log'));
        DelTree(ExpandConstant('{app}\userdata'), True, True, True);
        RemoveDir(ExpandConstant('{app}\bin'));
        RemoveDir(ExpandConstant('{app}'));
      end;
    end;
  end;
end;
