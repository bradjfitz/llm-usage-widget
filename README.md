# LLM Usage Widget

See ChatGPT usage, Claude usage, or both on your Windows taskbar. Click the widget to see limits, reset times, and daily activity.

![LLM Usage on the Windows taskbar showing Claude at 0% for the session and 20% for the week, and ChatGPT at 52%](Artwork/Screenshots/llm-usage-taskbar.png)

[View the full dashboard](#usage-dashboard)

## Install on Windows

### [⬇ Download LLM Usage for Windows (x64)](https://github.com/bradjfitz/llm-usage-widget/releases/download/v1.1.14/LLMUsage-Setup-1.1.14.exe)

**Version 1.1.14 · 50.3 MiB · .exe** · [Latest release](https://github.com/bradjfitz/llm-usage-widget/releases/latest) · [SHA-256 checksum](https://github.com/bradjfitz/llm-usage-widget/releases/download/v1.1.14/LLMUsage-Setup-1.1.14.exe.sha256)

**Already installed?** Click the widget, open the gear, then select **Check for updates → Update now**. Your provider choices, history, and startup preference carry over.

The Windows x64 installer includes the .NET runtime. You can skip the source code ZIP. Setup installs for the current Windows user without requesting administrator privileges. Your organization may restrict unsigned apps, scripts, or downloads.

1. Open **LLMUsage-Setup-1.1.14.exe** from Downloads. The installer is unsigned, so Windows may show an unknown publisher warning. [How to verify your download](UNSIGNED-INSTALL.txt)
2. On **Choose providers**, select **ChatGPT**, **Claude**, or both. Setup looks for Codex CLI and Claude Code, including the copy of Codex bundled with the Codex desktop app.
3. If **Optional downloads** appears, check each missing tool you want to install. **ChatGPT** needs **Codex CLI** from OpenAI. **Claude** needs **Claude Code** from Anthropic. Setup skips tools it finds and only downloads tools you check. If you skip a required tool, that provider’s usage will be unavailable until you install it.
4. Leave **Launch LLM Usage** checked and click **Finish**. Click the taskbar widget, open the gear, and [sign in](#first-time-sign-in) if prompted. You can reopen the app from **Start → LLM Usage**.

### Change which providers appear

Open **Settings → Providers** and use **Show ChatGPT** and **Show Claude**. Changes apply immediately to the taskbar, dashboard, and system tray and persist after restart.

- To switch from one provider to the other, turn the new one on first. At least one must stay enabled.
- Hiding a provider pauses its usage checks while keeping your sign-in and saved history. Claude’s allowance chart will have gaps while checks are paused.
- To add a missing tool, run the [installer](#install-on-windows) again, select the provider, then check its tool under **Optional downloads**. Changing a setting never downloads a tool.

For managed deployments, run setup in the intended user’s context. Silent installs and in-app updates skip tool downloads and preserve existing provider choices.

### First-time sign-in

Sign in once for each service you want to track. If your percentages already appear, you're connected. Both sign-in buttons open your default browser.

#### ChatGPT with Codex CLI

1. Click the taskbar widget and select the **gear** in the upper-right corner.
2. Under **ChatGPT / Codex**, select **Sign in with ChatGPT**. If the button is missing and your limits are blank, check that **Show ChatGPT** is on and that Settings lists a Codex installation.
3. In your browser, sign in to the ChatGPT account you want to track. If asked, select the workspace whose limits you want to see and approve access for Codex.
4. Once the browser confirms sign-in, return to LLM Usage. Close Settings, click the taskbar widget again, and select **refresh** at the bottom of the dashboard. Check **ChatGPT usage limits** for your percentage used.

#### Claude with Claude Code

1. Click the taskbar widget and open **Settings** using the gear in the upper-right corner.
2. Under **Claude**, select **Sign in with Claude**. The button appears when Claude needs you to sign in. If your limits already appear, you're connected.
3. In the browser window that opens, sign in with your Claude subscription and authorize Claude Code. If prompted, choose the organization whose usage you want to track.
4. Return to LLM Usage. The widget refreshes automatically and hides the sign-in button once it can read your usage. Reopen the dashboard to see **Claude usage limits**.

<details>
<summary>Still seeing blank percentages or a sign-in error?</summary>

- **Missing Claude Code or Codex?** Run the [Windows installer](#install-on-windows) again. Select the provider, then check the missing tool under **Optional downloads**. Reopen LLM Usage and sign in from Settings.
- **Claude sign-in timed out?** Check that your default browser can open Claude, then select **Sign in with Claude** again. If you already authorized Claude Code, select **Refresh Claude** first.
- **Codex installed but the widget cannot find it?** Open **Settings → ChatGPT / Codex → CLI details → Choose executable…** and select `codex.exe`.
- **Optional command-line troubleshooting** — In a new PowerShell window, check your connection with `codex login status` or `claude auth status --text`. You can also start Claude sign-in manually with `claude auth login`, then select **Refresh Claude** in Settings.

See [Codex authentication](https://developers.openai.com/codex/auth/) and [Claude Code sign-in commands](https://code.claude.com/docs/en/cli-reference) for more help.

</details>

### Switch accounts or sign out

Open **Settings** from the taskbar widget. Under **Claude** and **ChatGPT / Codex**, look for the signed-in email and, when available, the organization or workspace.

- **Switch account** signs you out of the selected service, then opens your browser. Choose the other account and authorize it. Return to Settings to check the email and workspace. If you cancel in the browser, select the sign-in button to reconnect.
- **Sign out** disconnects that service and clears its account usage from the widget. The sign-in button appears again.

Both actions ask for confirmation because they affect the shared Claude Code or Codex session on this PC. Local Codex activity reflects the machine's session files and can span multiple accounts.

### Update an existing installation

Open **Settings → Check for updates → Update now**. The app checks this repository at startup and every 12 hours. Updates preserve your settings, usage history, and startup preference. In-app updates skip CLI installation. To add a missing CLI, run the interactive installer again.

## Usage dashboard

Under **ChatGPT usage limits**, the percentage bar shows how much of your allowance you’ve used. **Total period credits** is the credit limit ChatGPT reports for your billing period. **Credits used this cycle** is your spending since the last reset. **Credits remaining** is your current balance. The widget shows only the amounts your account reports and clears expired period figures until it receives a new reading.

Claude’s **Session (5h)** row counts down to the reset time reported by Claude. The clock updates every second while the dashboard is open. **No active session** means Claude reports zero usage with no active reset clock. If usage is above zero and Claude omits the reset time, the widget shows **Reset time unavailable**.

After Windows wakes, LLM Usage checks enabled accounts. An exclamation mark (`!`) beside a percentage means the reading is stale. The widget retries automatically as your connection recovers. Click **refresh** at the bottom of the dashboard to check enabled providers immediately.

Click the taskbar widget to expand it. In this example, Claude has used **0% of the five-hour limit** and **20% of the weekly limit**. ChatGPT has used **52% of the account allowance**.

![Expanded LLM Usage dashboard with Claude limits, estimated streak and daily allowance chart, followed by ChatGPT limits, token history and activity](Artwork/Screenshots/llm-usage-dashboard.png)

## Features

- Taskbar overlay with aligned ChatGPT and Claude logos and percentage **used**.
- Separate provider sections showing the limits and reset times actually reported by each account. Missing monthly or other windows are not invented.
- ChatGPT Business individual allowance support and account-reported daily token analytics. The account feed does not specify product coverage; local Codex metrics are labeled separately.
- Claude daily allowance consumed chart, measuring changes in weekly allowance percentage points, not token totals. History begins when the app runs. Gaps and resets are excluded and incomplete days marked.
- Adjust the taskbar font size (8–18 points), logo size (12–32 pixels), Claude refresh interval (5–30 minutes), chart visibility, startup, time format, and accent color in Settings.

## Local data

Codex handles ChatGPT authentication. For Claude, the widget reads the local Claude Code access token and sends it to Anthropic to request usage limits. Never commit credentials or personal usage caches. Provider endpoints can change.

For existing customized installations, settings and usage history continue using the legacy `Software\asetho\ChatGPT Usage` registry key and `%LOCALAPPDATA%\asetho\ChatGPT Usage` data folder. These names are retained for compatibility, not as an update relationship.

## Build from source on Windows (developers)

Install the .NET SDK specified in `global.json`, then run these commands.

```powershell
dotnet run --project Windows.Tests/UpdateTests.csproj -c Release
dotnet publish Windows/ChatGPTUsage.Windows.csproj -c Release -r win-x64 --self-contained true --source https://api.nuget.org/v3/index.json -o dist
```

Run `dist/LLM Usage.exe`. Releases must use a stable vMAJOR.MINOR.PATCH tag and include LLMUsage-Setup-MAJOR.MINOR.PATCH.exe plus its .sha256 file.

## Attribution

LLM Usage is an independent Windows fork of [asetho/ChatGPT-Usage](https://github.com/asetho/ChatGPT-Usage). The original MIT license, Git history, and macOS sources are preserved. Claude glyph sourced from Simple Icons. Product names/logos belong to their respective owners; this project is not affiliated with OpenAI or Anthropic. See TRADEMARKS.md.
