# LLM Usage Widget

See ChatGPT and Claude usage on your Windows taskbar. Click the widget to see limits, reset times, and daily activity.

![LLM Usage on the Windows taskbar showing Claude at 0% for the session and 20% for the week, and ChatGPT at 52%](Artwork/Screenshots/llm-usage-taskbar.png)

[View the full dashboard](#usage-dashboard)

## Install on Windows

### [⬇ Download LLM Usage for Windows (x64)](https://github.com/bradjfitz/llm-usage-widget/releases/download/v1.1.8/LLMUsage-Setup-1.1.8.exe)

**Version 1.1.8 · 50 MiB · .exe** · [Latest release](https://github.com/bradjfitz/llm-usage-widget/releases/latest) · [SHA-256 checksum](https://github.com/bradjfitz/llm-usage-widget/releases/download/v1.1.8/LLMUsage-Setup-1.1.8.exe.sha256)

The installer includes the .NET runtime. You can skip the source code ZIP and build instructions.

1. Open **LLMUsage-Setup-1.1.8.exe** from Downloads. Windows may show an unknown publisher warning because the installer is unsigned. [How to verify your download](UNSIGNED-INSTALL.txt)
2. Follow the setup wizard. Select **Codex CLI** for ChatGPT, **Claude Code CLI** for Claude, or both. Setup only offers missing tools and downloads the latest Claude Code release directly from Anthropic.
3. Leave **Launch LLM Usage** checked and click **Finish**. Look for the widget on your taskbar. You can reopen the app from **Start → LLM Usage**.

### First-time sign-in

Sign in once for each service you want to track. If your percentages already appear, you're connected. You can close PowerShell after signing in.

#### ChatGPT with Codex CLI

1. Click the taskbar widget and select the **gear** in the upper-right corner.
2. Under **ChatGPT / Codex**, select **Sign in with ChatGPT**. If the button is missing and your limits are blank, open **Windows PowerShell** from the Start menu, type `codex login`, and press **Enter**.
3. In your browser, sign in to the ChatGPT account you want to track. If asked, select the workspace whose limits you want to see and approve access for Codex.
4. Once the browser confirms sign-in, return to LLM Usage. Close Settings, click the taskbar widget again, and select **refresh** at the bottom of the dashboard. Check **ChatGPT usage limits** for your percentage used.

#### Claude with Claude Code

1. Open **Start**, search for **Windows PowerShell**, and open a new window. Type the following command and press **Enter**.

   ```powershell
   claude auth login
   ```

2. Follow the browser prompts to sign in with your Claude subscription. If you belong to multiple organizations, select the one you want to track when prompted. Authorize Claude Code and follow any instructions to return to PowerShell.
3. After PowerShell confirms sign-in, click the taskbar widget and open **⚙ Settings → Claude → Refresh Claude**. Close Settings, reopen the dashboard, and check **Claude usage limits** for your session and weekly percentages.

<details>
<summary>Still seeing blank percentages or a sign-in error?</summary>

- **Command not recognized?** Close any terminal windows opened before setup and open a new PowerShell window. If you skipped a tool, rerun the [Windows installer](#install-on-windows) and select it.
- **Claude installed but the command still fails?** For the default Windows installation, run `& "$env:USERPROFILE\.local\bin\claude.exe" auth login` in PowerShell.
- **Check your sign-in.** Run `codex login status` for ChatGPT or `claude auth status --text` for Claude. Choose the subscription sign-in when prompted. API keys use separate billing and do not provide the subscription limits shown here.
- **Codex installed but the widget cannot find it?** Open **Settings → ChatGPT / Codex → CLI details → Choose executable…** and select `codex.exe`.

See [Codex authentication](https://developers.openai.com/codex/auth/) and [Claude Code sign-in commands](https://code.claude.com/docs/en/cli-reference) for more help.

</details>

### Update an existing installation

Open **Settings → Check for updates → Update now**. The app checks this repository at startup and every 12 hours. Updates preserve your settings, usage history, and startup preference. In-app updates skip CLI installation. To add a missing CLI, run the interactive installer again.

## Usage dashboard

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
