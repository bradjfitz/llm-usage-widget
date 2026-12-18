#define MyAppName "LLM Usage"
#define MyAppId "{ADC32C90-99CF-4EEB-B13C-74DF1F61A604}"
#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif
#define MyAppExeName "LLM Usage.exe"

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

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[Code]
var
  ToolsPage: TInputOptionWizardPage;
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

function IsClaudeCodeInstalled: Boolean;
var
  SearchPath: String;
begin
  SearchPath := GetEnv('PATH');
  Result :=
    FileExists(ExpandConstant('{userprofile}\.local\bin\claude.exe')) or
    FileExists(ExpandConstant('{localappdata}\Microsoft\WinGet\Links\claude.exe')) or
    FileExists(ExpandConstant('{userappdata}\npm\claude.cmd')) or
    (FileSearch('claude.exe', SearchPath) <> '') or
    (FileSearch('claude.cmd', SearchPath) <> '');
end;

function IsCodexCliInstalled: Boolean;
var
  ConfiguredExecutable: String;
  SearchPath: String;
begin
  ConfiguredExecutable := GetEnv('CODEX_EXECUTABLE');
  SearchPath := GetEnv('PATH');

  Result :=
    ((ConfiguredExecutable <> '') and FileExists(ConfiguredExecutable)) or
    FileExists(ExpandConstant('{localappdata}\Programs\OpenAI\Codex\bin\codex.exe')) or
    FileExists(ExpandConstant('{userappdata}\npm\codex.cmd')) or
    (FileSearch('codex.exe', SearchPath) <> '') or
    (FileSearch('codex.cmd', SearchPath) <> '');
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

procedure InitializeWizard;
var
  NeedCodex, NeedClaude: Boolean;
  Instructions: String;
begin
  CodexOption := -1;
  ClaudeOption := -1;
  if IsCompanionUpdate then Exit;

  NeedCodex := not IsCodexCliInstalled;
  NeedClaude := (not WizardSilent) and (not IsClaudeCodeInstalled);
  if not (NeedCodex or NeedClaude) then Exit;

  Instructions := 'Select the tools to download from their publishers. You can also install them later. ' +
    'After setup, click the taskbar widget and open Settings to sign in.' + #13#10;
  if NeedCodex then
    Instructions := Instructions + #13#10 + 'ChatGPT: select Sign in with ChatGPT.';
  if NeedClaude then
    Instructions := Instructions + #13#10 + 'Claude: select Sign in with Claude.';

  ToolsPage := CreateInputOptionPage(wpSelectDir, 'Connect your accounts',
    'Choose the tools LLM Usage needs to display your usage limits.', Instructions, False, False);
  if NeedCodex then
  begin
    CodexOption := ToolsPage.Add('Install the official Codex CLI for ChatGPT');
    ToolsPage.Values[CodexOption] := True;
  end;
  if NeedClaude then
  begin
    ClaudeOption := ToolsPage.Add('Install the latest Claude Code CLI from Anthropic');
    ToolsPage.Values[ClaudeOption] := True;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (ToolsPage = nil) or (CurPageID <> ToolsPage.ID) then Exit;
  if (CodexOption >= 0) and (not ToolsPage.Values[CodexOption]) and (not IsCodexCliInstalled) then
    Result := MsgBox(
      'Without Codex CLI, LLM Usage cannot display ChatGPT limits. Continue without installing it?',
      mbConfirmation, MB_YESNO) = IDYES;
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

  if (CodexOption >= 0) and ToolsPage.Values[CodexOption] and (not IsCodexCliInstalled) then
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

  if (ClaudeOption >= 0) and ToolsPage.Values[ClaudeOption] and (not IsClaudeCodeInstalled) then
  begin
    Result := RunToolInstaller('Claude Code', 'install-claude-code.ps1', ClaudeInstallScript);
    if (Result = '') and (not IsClaudeCodeInstalled) then
      Result := 'Setup could not find Claude Code after installation. Go back and retry or deselect it.';
  end;
end;
