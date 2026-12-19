#define MyAppName "LLM Usage"
#define MyAppId "{ADC32C90-99CF-4EEB-B13C-74DF1F61A604}"
#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif
#define MyAppExeName "LLM Usage.exe"
#define SettingsPath "Software\asetho\ChatGPT Usage"

[Setup]
AppId={{#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
DefaultDirName={localappdata}\Programs\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
AppMutex=Local\ChatGPTUsage.Windows
; The official Codex CLI installer creates managed per-user junctions.
RedirectionGuard=no
OutputDir=dist
OutputBaseFilename=LLMUsage-Setup-{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
InfoBeforeFile=..\UNSIGNED-INSTALL.txt

[Files]
Source: "InstallerPayload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\UNSIGNED-INSTALL.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\Assets\ChatGPTUsage.ico"; IconIndex: 0
Name: "{group}\Installation and security notice"; Filename: "{app}\UNSIGNED-INSTALL.txt"
Name: "{group}\MIT License"; Filename: "{app}\LICENSE"

[InstallDelete]
Type: files; Name: "{userprograms}\ChatGPT Usage.lnk"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "LLM Usage"; ValueData: """{app}\{#MyAppExeName}"""; Flags: uninsdeletevalue; Check: ShouldEnableStartup
; Preserve legacy settings shared with existing customized installations.
Root: HKCU; Subkey: "{#SettingsPath}"; ValueType: dword; ValueName: "ShowChatGPT"; ValueData: "{code:ProviderSetting|ShowChatGPT}"; Check: SaveProviders
Root: HKCU; Subkey: "{#SettingsPath}"; ValueType: dword; ValueName: "ShowClaude"; ValueData: "{code:ProviderSetting|ShowClaude}"; Check: SaveProviders

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[Code]
var
  ProvidersPage, ToolsPage: TInputOptionWizardPage;
  ChatGPTProvider, ClaudeProvider: Integer;
  CodexOption, ClaudeOption: Integer;
  IsUpgrade: Boolean;

const
  CodexInstallScript =
    '$ErrorActionPreference = ''Stop''' + #13#10 +
    '$env:CODEX_NON_INTERACTIVE = ''1''' + #13#10 +
    '$transcriptPath = Join-Path $env:LOCALAPPDATA ''Temp\ChatGPTUsage-CodexInstall.log''' + #13#10 +
    'Start-Transcript -Path $transcriptPath -Force' + #13#10 +
    'try {' + #13#10 +
    '  Invoke-RestMethod ''https://chatgpt.com/codex/install.ps1'' | Invoke-Expression' + #13#10 +
    '} finally {' + #13#10 +
    '  Stop-Transcript' + #13#10 +
    '}' + #13#10;

  ClaudeInstallScript =
    '$ErrorActionPreference = ''Stop''' + #13#10 +
    '$ProgressPreference = ''SilentlyContinue''' + #13#10 +
    '$installer = Join-Path $PSScriptRoot ''anthropic-install.ps1''' + #13#10 +
    'Invoke-WebRequest -UseBasicParsing -Uri ''https://claude.ai/install.ps1'' -OutFile $installer' + #13#10 +
    '& $installer latest' + #13#10;

{ Match RegisteredCodex.Find without enumerating the protected WindowsApps folder
  or invoking a shell on machines where the tools are already installed. }
function GetPackagesByPackageFamily(Family: String; var Count: Cardinal;
  Names: String; var BufferLength: Cardinal; Buffer: String): Integer;
  external 'GetPackagesByPackageFamily@kernel32.dll stdcall delayload';
function GetPackagePathByFullName(FullName: String; var PathLength: Cardinal;
  Path: String): Integer;
  external 'GetPackagePathByFullName@kernel32.dll stdcall delayload';

const
  Family = 'OpenAI.Codex_2p2nqsd0c76g0';
  InsufficientBuffer = 122;

function HasRegisteredCodex: Boolean;
var
  Count, BufferLength, PathLength: Cardinal;
  Names, Buffer, PackageName, Path: String;
  First, I: Integer;
begin
  Result := False;
  if GetWindowsVersion < $06020000 then Exit;
  Count := 0;
  BufferLength := 0;
  if GetPackagesByPackageFamily(Family, Count, '', BufferLength, '') <> InsufficientBuffer then Exit;
  { Windows returns a pointer array plus a buffer of null-terminated package names. }
  Names := StringOfChar(#0, Count * 4);
  Buffer := StringOfChar(#0, BufferLength);
  if GetPackagesByPackageFamily(Family, Count, Names, BufferLength, Buffer) <> 0 then Exit;
  First := 1;
  for I := 1 to Length(Buffer) do
    if Buffer[I] = #0 then
    begin
      PackageName := Copy(Buffer, First, I - First);
      First := I + 1;
      PathLength := 0;
      if GetPackagePathByFullName(PackageName, PathLength, '') = InsufficientBuffer then
      begin
        Path := StringOfChar(#0, PathLength);
        if GetPackagePathByFullName(PackageName, PathLength, Path) = 0 then
          if FileExists(AddBackslash(Copy(Path, 1, PathLength - 1)) + 'app\resources\codex.exe') then
          begin
            Result := True;
            Exit;
          end;
      end;
    end;
end;

function IsLauncher(const Path: String): Boolean;
var
  Extension: String;
  I: Integer;
begin
  Result := False;
  if (Copy(Path, 2, 2) <> ':\') and (Copy(Path, 1, 2) <> '\\') then Exit;
  Extension := Lowercase(ExtractFileExt(Path));
  if Extension = '.cmd' then
  begin
    for I := 1 to Length(Path) do
      if (Path[I] < ' ') or (Pos(Path[I], '%!"') > 0) then Exit;
  end
  else if Extension <> '.exe' then Exit;
  Result := FileExists(Path);
end;

function OnSearchPath(const Tool: String): Boolean;
var
  SearchPath, Directory: String;
  Stop: Integer;
begin
  Result := False;
  SearchPath := GetEnv('PATH') + ';';
  while SearchPath <> '' do
  begin
    Stop := Pos(';', SearchPath);
    Directory := RemoveQuotes(Trim(Copy(SearchPath, 1, Stop - 1)));
    Delete(SearchPath, 1, Stop);
    if (Directory <> '') and (IsLauncher(AddBackslash(Directory) + Tool + '.exe') or
      IsLauncher(AddBackslash(Directory) + Tool + '.cmd')) then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function IsClaudeCodeInstalled: Boolean;
begin
  Result :=
    FileExists(ExpandConstant('{%USERPROFILE}\.local\bin\claude.exe')) or
    FileExists(ExpandConstant('{localappdata}\Microsoft\WinGet\Links\claude.exe')) or
    IsLauncher(ExpandConstant('{userappdata}\npm\claude.cmd')) or
    OnSearchPath('claude');
end;

function IsCodexCliInstalled: Boolean;
var
  SelectedExecutable: String;
begin
  Result :=
    (RegQueryStringValue(HKCU, '{#SettingsPath}', 'CodexExecutablePath', SelectedExecutable) and
      IsLauncher(SelectedExecutable)) or
    IsLauncher(GetEnv('CODEX_EXECUTABLE')) or
    FileExists(ExpandConstant('{localappdata}\Programs\OpenAI\Codex\bin\codex.exe')) or
    FileExists(ExpandConstant('{localappdata}\Microsoft\WinGet\Links\codex.exe')) or
    IsLauncher(ExpandConstant('{userappdata}\npm\codex.cmd')) or
    OnSearchPath('codex') or
    HasRegisteredCodex;
end;

function IsCompanionUpdate: Boolean;
begin
  Result := ExpandConstant('{param:COMPANIONUPDATE|0}') = '1';
end;

function ShouldEnableStartup: Boolean;
begin
  Result := (not IsUpgrade) or RegValueExists(HKCU,
    'Software\Microsoft\Windows\CurrentVersion\Run', '{#MyAppName}');
end;

function InitializeSetup: Boolean;
begin
  { Check before Setup records this installation in the registry. }
  IsUpgrade := IsCompanionUpdate or RegKeyExists(HKCU,
    'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#MyAppId}_is1');
  Result := True;
end;

function SaveProviders: Boolean;
begin
  Result := ProvidersPage <> nil;
end;

function ProviderSetting(Name: String): String;
begin
  Result := '0';
  if not SaveProviders then Exit;
  if ((Name = 'ShowChatGPT') and ProvidersPage.Values[ChatGPTProvider]) or
     ((Name = 'ShowClaude') and ProvidersPage.Values[ClaudeProvider]) then Result := '1';
end;

function ProviderEnabled(const Name: String): Boolean;
var
  Value: Cardinal;
begin
  Result := (not RegQueryDWordValue(HKCU, '{#SettingsPath}', Name, Value)) or (Value <> 0);
end;

function ProviderLabel(const Provider, Tool: String; Installed: Boolean): String;
begin
  if Installed then Result := Provider + ' (' + Tool + ' found)'
  else Result := Provider + ' (requires ' + Tool + ')';
end;

procedure InitializeWizard;
begin
  CodexOption := -1;
  ClaudeOption := -1;
  { Managed installs and updates never change provider settings or download tools. }
  if WizardSilent or IsCompanionUpdate then Exit;

  ProvidersPage := CreateInputOptionPage(wpSelectDir, 'Choose providers',
    'Which usage limits should the widget show?',
    'Choose one or both providers. You can change this later in Settings. ' +
    'Setup reuses tools it finds and offers missing tools on the next page.', False, False);
  ChatGPTProvider := ProvidersPage.Add(ProviderLabel('ChatGPT', 'Codex CLI', IsCodexCliInstalled));
  ClaudeProvider := ProvidersPage.Add(ProviderLabel('Claude', 'Claude Code', IsClaudeCodeInstalled));
  ProvidersPage.Values[ChatGPTProvider] := ProviderEnabled('ShowChatGPT');
  ProvidersPage.Values[ClaudeProvider] := ProviderEnabled('ShowClaude');

  ToolsPage := CreateInputOptionPage(ProvidersPage.ID, 'Optional downloads',
    'Choose which missing tools to install.',
    'These tools are required to display usage. Select a tool to download it from its publisher, ' +
    'or leave it unchecked to install it later. After installation, sign in from the widget''s Settings.',
    False, False);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (ProvidersPage = nil) or (CurPageID <> ProvidersPage.ID) then Exit;
  if not (ProvidersPage.Values[ChatGPTProvider] or ProvidersPage.Values[ClaudeProvider]) then
  begin
    MsgBox('Select at least one provider to continue.', mbInformation, MB_OK);
    Result := False;
    Exit;
  end;

  { Rebuild on every visit, including when the user goes back and changes providers. }
  ToolsPage.CheckListBox.Items.Clear;
  CodexOption := -1;
  ClaudeOption := -1;
  if ProvidersPage.Values[ChatGPTProvider] and (not IsCodexCliInstalled) then
    CodexOption := ToolsPage.Add('Install Codex CLI from OpenAI for ChatGPT');
  if ProvidersPage.Values[ClaudeProvider] and (not IsClaudeCodeInstalled) then
    ClaudeOption := ToolsPage.Add('Install Claude Code from Anthropic for Claude');
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (ToolsPage <> nil) and (PageID = ToolsPage.ID) and
    (CodexOption < 0) and (ClaudeOption < 0);
end;

function RunToolInstaller(const ToolName, ScriptName, Script: String): String;
var
  InstallScriptPath: String;
  PowerShellPath: String;
  PowerShellParams: String;
  ResultCode: Integer;
begin
  Result := '';
  InstallScriptPath := ExpandConstant('{tmp}\') + ScriptName;
  if not SaveStringToFile(InstallScriptPath, Script, False) then
  begin
    Result := 'Setup could not prepare the ' + ToolName + ' installer. Go back and retry or deselect it.';
    Exit;
  end;

  PowerShellPath := ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe');
  PowerShellParams :=
    '-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + InstallScriptPath + '"';

  if (not Exec(PowerShellPath, PowerShellParams, '', SW_HIDE,
      ewWaitUntilTerminated, ResultCode)) or (ResultCode <> 0) then
  begin
    Log(Format('%s installer failed with exit code %d.', [ToolName, ResultCode]));
    Result := ToolName + ' could not be installed. Check your connection and retry, ' +
      'or go back and deselect it to install it later.';
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if ToolsPage = nil then Exit;

  if ProvidersPage.Values[ChatGPTProvider] and (CodexOption >= 0) and ToolsPage.Values[CodexOption] and (not IsCodexCliInstalled) then
  begin
    Result := RunToolInstaller('Codex CLI', 'install-codex-cli.ps1', CodexInstallScript);
    if Result <> '' then
    begin
      Result := Result + ' See ' + ExpandConstant('{localappdata}\Temp\ChatGPTUsage-CodexInstall.log') + ' for details.';
      Exit;
    end;
    if not IsCodexCliInstalled then
    begin
      Result := 'Setup could not find Codex CLI after installation. Go back and retry or deselect it.';
      Exit;
    end;
    DeleteFile(ExpandConstant('{localappdata}\Temp\ChatGPTUsage-CodexInstall.log'));
  end;

  if ProvidersPage.Values[ClaudeProvider] and (ClaudeOption >= 0) and ToolsPage.Values[ClaudeOption] and (not IsClaudeCodeInstalled) then
  begin
    Result := RunToolInstaller('Claude Code', 'install-claude-code.ps1', ClaudeInstallScript);
    if (Result = '') and (not IsClaudeCodeInstalled) then
      Result := 'Setup could not find Claude Code after installation. Go back and retry or deselect it.';
  end;
end;
