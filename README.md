# LLM Usage Widget

An independent Windows taskbar widget for ChatGPT and Claude usage, maintained at https://github.com/bradjfitz/llm-usage-widget.

Derived from [asetho/ChatGPT-Usage](https://github.com/asetho/ChatGPT-Usage), with the original MIT license and Git history retained. This fork has its own release direction and only checks and installs releases from bradjfitz/llm-usage-widget. Original macOS sources remain for provenance; these custom features are Windows-only.

## Features

- Taskbar overlay with aligned ChatGPT and Claude logos and percentage **used**.
- Separate provider sections showing the limits and reset times actually reported by each account. Missing monthly or other windows are not invented.
- ChatGPT Business individual allowance support and account-reported daily token analytics. The account feed does not specify product coverage; local Codex metrics are labeled separately.
- Claude daily allowance consumed chart, measuring changes in weekly allowance percentage points, not token totals. History begins when the app runs. Gaps and resets are excluded and incomplete days marked.
- Live settings: taskbar font 8–18 points, logos 12–32 display pixels, Claude refresh 5–30 minutes, optional Claude chart, startup, time format, accent and ChatGPT/Codex connection options.

## Sign-in and data

Install/sign in to Codex for ChatGPT usage. Sign in to Claude Code with `claude auth login` for Claude usage. The widget reads existing local credentials and sends them only to the relevant provider. Never commit credentials or personal usage caches. Provider endpoints can change.

For existing customized installations, settings and usage history continue using the legacy `Software\asetho\ChatGPT Usage` registry key and `%LOCALAPPDATA%\asetho\ChatGPT Usage` data folder. These names are retained for compatibility, not as an update relationship.

## Build on Windows

Install the .NET SDK specified in global.json, then run:

```powershell
dotnet run --project Windows.Tests/UpdateTests.csproj -c Release
dotnet publish Windows/ChatGPTUsage.Windows.csproj -c Release -r win-x64 --self-contained true --source https://api.nuget.org/v3/index.json -o dist
```

Run `dist/LLM Usage.exe`. The executable is named LLM Usage.exe; internal namespaces and data locations remain compatible. The app checks this repository for updates at startup and every 12 hours. Use Settings > Check for updates > Update now to download a verified installer and restart. Settings, history and the startup preference are preserved. Releases must use a stable vMAJOR.MINOR.PATCH tag and include LLMUsage-Setup-MAJOR.MINOR.PATCH.exe plus its .sha256 file. Codex CLI updates are separate and remain optional.

## Attribution

Original software copyright remains in LICENSE. Claude glyph sourced from Simple Icons. Product names/logos belong to their respective owners; this project is not affiliated with OpenAI or Anthropic. See TRADEMARKS.md.
