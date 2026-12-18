# LLM Usage Widget

See ChatGPT and Claude usage on your Windows taskbar. Click the widget to see limits, reset times, and daily activity.

## Install on Windows

### [⬇ Download LLM Usage for Windows (x64)](https://github.com/bradjfitz/llm-usage-widget/releases/download/v1.1.7/LLMUsage-Setup-1.1.7.exe)

**Version 1.1.7 · 50 MiB · .exe** · [Latest release](https://github.com/bradjfitz/llm-usage-widget/releases/latest) · [SHA-256 checksum](https://github.com/bradjfitz/llm-usage-widget/releases/download/v1.1.7/LLMUsage-Setup-1.1.7.exe.sha256)

The installer includes the .NET runtime. You can skip the source code ZIP and build instructions.

1. Open **LLMUsage-Setup-1.1.7.exe** from Downloads. Windows may show an unknown publisher warning because the installer is unsigned. [How to verify your download](UNSIGNED-INSTALL.txt)
2. Follow the setup wizard. For ChatGPT usage, leave **Install the official Codex CLI now** selected if prompted.
3. Leave **Launch LLM Usage** checked and click **Finish**. Look for the percentages on your taskbar. You can reopen the app from **Start → LLM Usage**.

<details>
<summary>Why does setup mention ChatGPT Usage?</summary>

Version 1.1.7 includes an installation notice from the original project. For this edition, use the LLM Usage installer and matching checksum linked above. The Start menu entry is **LLM Usage**.

</details>

### Connect your accounts

If you're already signed in to the tools below, the widget picks up those sessions automatically.

- **ChatGPT** — Open PowerShell, run [`codex`](https://developers.openai.com/codex/cli/), and choose **Sign in with ChatGPT**.
- **Claude** — Install [Claude Code](https://code.claude.com/docs/en/quickstart) separately, then run `claude auth login` in PowerShell and sign in to Claude.

### Update an existing installation

Open **Settings → Check for updates → Update now**. The app checks this repository at startup and every 12 hours. Updates preserve your settings, usage history, and startup preference. Codex CLI updates are separate and optional.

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
