# Run as a non-elevated Windows user. No CLI downloads or user settings changes.
[CmdletBinding()]
param([string]$Compiler = 'ISCC.exe')
$ErrorActionPreference='Stop'
$repo=Resolve-Path (Join-Path $PSScriptRoot '..\..')
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('LLMUsage-InstallerTest-' + [guid]::NewGuid())
New-Item -ItemType Directory -Path $scratch | Out-Null
$src=Get-Content (Join-Path $repo 'Windows/Installer.iss') -Raw
$code=$src.Substring($src.IndexOf('[Code]'))
$code=$code.Replace('  ProvidersPage, ToolsPage:',"  HasCodex, HasClaude, SilentMode, Companion, FailClaude, MissingAfter: Boolean;`n  Calls: String;`n  ProvidersPage, ToolsPage:")
$code=$code.Replace('procedure InitializeWizard;', 'procedure ConfigureTestPage;').Replace('function PrepareToInstall(', 'function SimulateInstall(')
$code=$code.Replace('if WizardSilent or IsCompanionUpdate then Exit;', 'if SilentMode or Companion then Exit;')
$code=$code.Replace('function IsCodexCliInstalled: Boolean;', 'function DetectCodex: Boolean;').Replace('function IsClaudeCodeInstalled: Boolean;', 'function DetectClaude: Boolean;')
$code=$code.Replace('procedure ConfigureTestPage;', @"
function IsClaudeCodeInstalled: Boolean;
begin Result := HasClaude; end;
function IsCodexCliInstalled: Boolean;
begin Result := HasCodex; end;
procedure ConfigureTestPage;
"@)
$code=$code.Replace('function RunToolInstaller(', 'function ActualInstaller(')
$code=$code.Replace('function SimulateInstall(', @"
function RunToolInstaller(const ToolName, ScriptName, Script: String): String;
begin
  Result := '';
  if ToolName = 'Codex CLI' then
  begin
    Calls := Calls + 'C';
    HasCodex := True;
  end else begin
    Calls := Calls + 'A';
    if FailClaude then Result := 'Failed' else HasClaude := not MissingAfter;
  end;
end;
function SimulateInstall(
"@)
$code=$code.Replace("DeleteFile(ExpandConstant('{localappdata}\Temp\ChatGPTUsage-CodexInstall.log'));","Log('Simulated Codex completion');")
$code=$code.Replace("MsgBox('Select at least one provider to continue.', mbInformation, MB_OK);","Log('Correctly blocked empty provider selection');")
$code+=@'
procedure InitializeWizard;
var
  I: Integer;
  NeedsRestart: Boolean;
  Failure: String;
begin
  if IsAdmin then RaiseException('Please run as standard user');
  Log('Non-elevated setup');
  if HasRegisteredCodex then Log('Real registered Codex CLI detected') else Log('No registered Codex CLI detected');
  if DetectCodex then Log('Real Codex installed');
  if DetectClaude then Log('Real Claude installed');
  for I := 1 to 13 do begin
    ProvidersPage := nil;
    ToolsPage := nil;
    HasCodex := (I = 1) or (I = 2) or (I = 6) or (I = 9);
    HasClaude := (I = 1) or (I = 3);
    Companion := I = 7;
    SilentMode := I = 8;
    FailClaude := I = 5;
    MissingAfter := I = 9;
    Calls := '';
    ConfigureTestPage;
    if SilentMode or Companion then begin
      if SaveProviders or (ToolsPage <> nil) then RaiseException('Silent changes provider settings');
    end else begin
      if not SaveProviders then RaiseException('No settings requested');
      if not ProvidersPage.Values[ChatGPTProvider] or not ProvidersPage.Values[ClaudeProvider] then RaiseException('Unexpected defaults');
      if (I=10) or (I=13) then ProvidersPage.Values[ChatGPTProvider] := False;
      if (I=11) or (I=13) then ProvidersPage.Values[ClaudeProvider] := False;
      if I=13 then begin
        if NextButtonClick(ProvidersPage.ID) then RaiseException('Allowed zero providers');
        ProvidersPage.Values[ChatGPTProvider] := True;
        ProvidersPage.Values[ClaudeProvider] := True;
      end;
      if not NextButtonClick(ProvidersPage.ID) then RaiseException('No next');
      if (CodexOption >= 0) <> ((not HasCodex) and (I<>10)) then RaiseException('Codex option');
      if (ClaudeOption >= 0) <> ((not HasClaude) and (I<>11)) then RaiseException('Claude option');
      if ShouldSkipPage(ToolsPage.ID) <> (I=1) then RaiseException('Skip logic');
      if (ProviderSetting('ShowChatGPT')='1') <> (I<>10) then RaiseException('Wrong ChatGPT selection');
      if (ProviderSetting('ShowClaude')='1') <> (I<>11) then RaiseException('Wrong Claude selection');
      if CodexOption>=0 then begin
        if ToolsPage.Values[CodexOption] then RaiseException('Codex downloaded by default');
        ToolsPage.Values[CodexOption] := I<>12;
      end;
      if ClaudeOption>=0 then begin
        if ToolsPage.Values[ClaudeOption] then RaiseException('Claude downloaded by default');
        ToolsPage.Values[ClaudeOption] := (I<>6) and (I<>12);
      end;
      if I=13 then begin
        ProvidersPage.Values[ChatGPTProvider] := False;
        if not NextButtonClick(ProvidersPage.ID) then RaiseException('Cannot go back and change');
        if (CodexOption<>-1) or (ClaudeOption<>0) then RaiseException('Wrong choices after back');
        ToolsPage.Values[ClaudeOption] := True;
      end;
    end;
    Failure := SimulateInstall(NeedsRestart);
    if ((Failure <> '') <> ((I = 5) or (I = 9))) then RaiseException('Wrong failure handling');
    case I of
      1,6,7,8,12: if Calls <> '' then RaiseException('Unexpected install');
      2,9,10,13: if Calls <> 'A' then RaiseException('Expected Claude only');
      3,11: if Calls <> 'C' then RaiseException('Expected Codex only');
      4,5: if Calls <> 'CA' then RaiseException('Expected both');
    end;
    if I = 5 then begin
      FailClaude := False;
      if (SimulateInstall(NeedsRestart) <> '') or (Calls <> 'CAA') then RaiseException('Unexpected retry');
    end;
    Log(Format('PASS case %d', [I]));
  end;
  ToolsPage := nil;
  ProvidersPage := nil;
end;
'@
$header=@"
#define MyAppName "LLM Usage Test"
#define MyAppId "LLMUsageTest"
#define SettingsPath "Software\asetho\LLM Test UNSAVED"
[Setup]
AppName=Tool Choice Test
AppVersion=1
CreateAppDir=no
Uninstallable=no
PrivilegesRequired=lowest
OutputDir=.
OutputBaseFilename=ProviderTest
"@
if (!$code.Contains("function SimulateInstall(") -or !$code.Contains("function ActualInstaller(") -or
    $code.Contains("if WizardSilent or IsCompanionUpdate then Exit;")) { throw 'Installer harness needs updating' }
Set-Content -LiteralPath "$scratch/ProviderTest.iss" -Value ($header+"`n"+$code) -Encoding utf8
& "$Compiler" /Q "$scratch/ProviderTest.iss"
if($LASTEXITCODE){throw 'Compilation failed'}
$run=Start-Process "$scratch/ProviderTest.exe" -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /LOG=`"$scratch/ProviderTest.log`"" -WindowStyle Hidden -PassThru -Wait
Get-Content "$scratch/ProviderTest.log" | Select-String 'PASS case|error|exception|Expected|Unexpected|option|detected|Real |Non-elevated|Empty provider'
if($run.ExitCode -or @(Select-String -Path "$scratch/ProviderTest.log" -Pattern 'PASS case').Count -ne 13){throw 'Test run failed'}
