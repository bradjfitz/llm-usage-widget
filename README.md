# LLM Usage Widget

See ChatGPT and Claude usage on your Windows taskbar. Click the widget to see limits, reset times, and daily activity.

![LLM Usage on the Windows taskbar showing Claude at 0% for the session and 20% for the week, and ChatGPT at 52%](Artwork/Screenshots/llm-usage-taskbar.png)

[View the full dashboard](#usage-dashboard)

## Install on Windows

### [⬇ Download LLM Usage for Windows (x64)](https://github.com/bradjfitz/llm-usage-widget/releases/download/v1.1.12/LLMUsage-Setup-1.1.12.exe)

**Version 1.1.12 · 50 MiB · .exe** · [Latest release](https://github.com/bradjfitz/llm-usage-widget/releases/latest) · [SHA-256 checksum](https://github.com/bradjfitz/llm-usage-widget/releases/download/v1.1.12/LLMUsage-Setup-1.1.12.exe.sha256)

The installer includes the .NET runtime. You can skip the source code ZIP and build instructions.

1. Open **LLMUsage-Setup-1.1.12.exe** from Downloads. Windows may show an unknown publisher warning because the installer is unsigned. [How to verify your download](UNSIGNED-INSTALL.txt)
2. Follow the setup wizard. Select **Codex CLI** for ChatGPT, **Claude Code CLI** for Claude, or both. Setup only offers missing tools and downloads the latest Claude Code release directly from Anthropic.
3. Leave **Launch LLM Usage** checked and click **Finish**. Look for the widget on your taskbar. You can reopen the app from **Start → LLM Usage**.

### First-time sign-in

Sign in once for each service you want to track. If your percentages already appear, you're connected. Both sign-in buttons open your default browser.

#### ChatGPT with Codex CLI

1. Click the taskbar widget and select the **gear** in the upper-right corner.
2. Under **ChatGPT / Codex**, select **Sign in with ChatGPT**. If the button is missing and your limits are blank, open **Windows PowerShell** from the Start menu, type `codex login`, and press **Enter**.
3. In your browser, sign in to the ChatGPT account you want to track. If asked, select the workspace whose limits you want to see and approve access for Codex.
4. Once the browser confirms sign-in, return to LLM Usage. Close Settings, click the taskbar widget again, and select **refresh** at the bottom of the dashboard. Check **ChatGPT usage limits** for your percentage used.

#### Claude with Claude Code

1. Click the taskbar widget and open **Settings** using the gear in the upper-right corner.
2. Under **Claude**, select **Sign in with Claude**. The button appears when Claude needs you to sign in. If your limits already appear, you're connected.
3. In the browser window that opens, sign in with your Claude subscription and authorize Claude Code. If prompted, choose the organization whose usage you want to track.
4. Return to LLM Usage. The widget refreshes automatically and hides the sign-in button once it can read your usage. Reopen the dashboard to see **Claude usage limits**.

<details>
<summary>Still seeing blank percentages or a sign-in error?</summary>

- **Missing Claude Code or Codex?** Run the [Windows installer](#install-on-windows) again and select the missing tool. Reopen LLM Usage and sign in from Settings.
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

Claude’s **Session (5h)** row counts down to the reset time reported by Claude. The clock updates every second while the dashboard is open. **No active session** means Claude reports zero usage with no active reset clock. If usage is above zero and Claude omits the reset time, the widget shows **Reset time unavailable**.

After Windows wakes, LLM Usage checks both accounts. An exclamation mark (`!`) beside a percentage means the reading is stale. The widget retries automatically as your connection recovers. Click **refresh** at the bottom of the dashboard to check both providers immediately.

Click the taskbar widget to expand it. In this example, Claude has used **0% of the five-hour limit** and **20% of the weekly limit**. ChatGPT has used **52% of the account allowance**.

![Expanded LLM Usage dashboard with Claude limits, estimated streak and daily allowance chart, followed by ChatGPT limits, token history and activity](Artwork/Screenshots/llm-usage-dashboard.png)

## Features

- Taskbar overlay with aligned ChatGPT and Claude logos and percentage **used**.
- Separate provider sections showing the limits and reset times actually reported by each account. Missing monthly or other windows are not invented.
- ChatGPT Business individual allowance support and account-reported daily token analytics. The account feed does not specify product coverage; local Codex metrics are labeled separately.
- Claude daily allowance consumed chart, measuring changes in weekly allowance percentage points, not token totals. History begins when the app runs. Gaps and resets are excluded and incomplete days marked.
- Live settings: taskbar font 8–18 points, logos 12–32 display pixels, Claude refresh 5–30 minutes, optional Claude chart, startup, time format, accent and ChatGPT/Codex connection options.

## Local data

The widget reads existing local credentials and sends them only to the relevant provider. Never commit credentials or personal usage caches. Provider endpoints can change.

For existing customized installations, settings and usage history continue using the legacy `Software\asetho\ChatGPT Usage` registry key and `%LOCALAPPDATA%\asetho\ChatGPT Usage` data folder. These names are retained for compatibility, not as an update relationship.

## Build from source on Windows (developers)

Install the .NET SDK specified in global.json, then run:

```powershell
dotnet run --project Windows.Tests/UpdateTests.csproj -c Release
dotnet publish Windows/ChatGPTUsage.Windows.csproj -c Release -r win-x64 --self-contained true --source https://api.nuget.org/v3/index.json -o dist
```

Run `dist/LLM Usage.exe`. Releases must use a stable vMAJOR.MINOR.PATCH tag and include LLMUsage-Setup-MAJOR.MINOR.PATCH.exe plus its .sha256 file.

## Attribution

LLM Usage is an independent Windows fork of [asetho/ChatGPT-Usage](https://github.com/asetho/ChatGPT-Usage). The original MIT license, Git history, and macOS sources are preserved. Claude glyph sourced from Simple Icons. Product names/logos belong to their respective owners; this project is not affiliated with OpenAI or Anthropic. See TRADEMARKS.md.
