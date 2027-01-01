# Parallox

[![Platform](https://img.shields.io/badge/Windows-10%2F11%20x64-9ED4BE?style=flat-square)](https://github.com/tryywey/Parallox/releases)
[![Runtime](https://img.shields.io/badge/.NET-8%20Desktop-9ED4BE?style=flat-square)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
[![License](https://img.shields.io/badge/License-Personal%20Use%20Only-1C1C1C?style=flat-square)](LICENSE)
[![Release](https://img.shields.io/github/v/release/tryywey/Parallox?style=flat-square&color=9ED4BE)](https://github.com/tryywey/Parallox/releases)

A lightweight Windows desktop launcher for running and managing multiple Roblox accounts side by side.

![Parallox UI Preview](docs/preview.png)

*Rendered from the WPF layout using sample profiles.*

## Features

- **Multi-instance launching:** Run multiple desktop Roblox windows in order without closing active sessions.
- **Per-account settings:** Set individual FPS caps (5–240), graphics quality (`Auto` or levels 1–10), audio mute, and custom notes.
- **Direct server joining:** Launch straight into a Place ID, game URL, private/VIP server link, or `PlaceID:JobID`—and bookmark frequent destinations.
- **Bootstrapper friendly:** Automatically uses Fishstrap or Bloxstrap for the first window when installed, with fallback support for Voidstrap and standard desktop Roblox.
- **Window & background controls:** Built-in window layouts, always-on-top, system tray mode, lower CPU priority for extra tabs, and auto-relaunch for closed windows.
- **Local-only privacy:** No DLL injection, no memory patching, no cookie parsing, and no telemetry.

## Setup

1. Make sure you are on **Windows 10 or 11 (x64)** with the desktop Roblox player installed (launch it once so installation completes; the Microsoft Store version is not supported).
2. Download `Parallox.exe` (~1–2 MB) from [**GitHub Releases**](https://github.com/tryywey/Parallox/releases). It requires the [**.NET 8 Desktop Runtime (x64)**](https://dotnet.microsoft.com/en-us/download/dotnet/8.0); Windows will also prompt you to download it on first run if it is missing.
3. Install the [**.NET 8 Desktop Runtime (x64)**](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) if you do not already have it (Windows will also prompt you to download it on first launch).
4. *(Required for multiple windows)* Download [**Handle** from Microsoft Sysinternals](https://learn.microsoft.com/en-us/sysinternals/downloads/handle), extract the archive, and place `handle64.exe` in the same folder as `Parallox.exe`.
   - You can still launch a single window without Handle. If it is missing, clicking the warning banner in the app (or **Options → Tools**) opens Microsoft's download page directly.
   - Please review Microsoft's Sysinternals license before use; Parallox invokes Handle with `-accepteula`.
5. Run `Parallox.exe` under your Windows user account. Administrator permission is requested so Handle can unlock multi-instance handles.

## Quick Start

1. **Save your accounts:** Log into Roblox normally, then click **Save** in Parallox and give the profile a name. To add another account, click **New** (this clears the active local login so you can sign in to the next one), then **Save** again.
2. **Launch or Join:** Check the accounts you want in the left list. Leave the server box empty to open the home screen, or paste a Place ID / VIP link / `PlaceID:JobID` to join directly.
3. **Customize per profile:** Right-click any account (or select multiple accounts at once) to set a **Main** profile, mute audio, toggle **Small Window** (a compact alt kept in a right-edge stack that normal layouts skip), edit notes, or configure **FPS** and **Graphics**. When a profile is running, **Focus**, **Relaunch**, and **Close** appear in the menu.
4. **Global tweaks:** Open **Options** in the bottom-right corner for default FPS/Graphics, launch delay, window layouts, tray mode, CPU priority, auto-relaunch, and **Tools** (log cleanup, desktop shortcut, handle unlock).

> **Tip:** Parallox waits for each new window to stabilize before launching the next one. If your PC is slower and windows overlap, increase **Launch delay** in **Options**.

## FAQ

### Why does Windows SmartScreen or my antivirus flag `Parallox.exe`?

This is a common **false positive** for independent Windows apps. It happens for two reasons:

1. **No paid code-signing certificate:** `Parallox.exe` is not digitally signed with an EV certificate (which costs hundreds of dollars per year), so Windows SmartScreen automatically shows *"Windows protected your PC"* for new releases with low download history.
2. **Multi-instance behavior:** Parallox requests Administrator privileges and invokes Microsoft Sysinternals `handle64.exe` to unlock Roblox's singleton handles, which some antivirus heuristics treat as suspicious.

**You do not need to blindly trust the binary:**
- All source code in this repository is publicly readable.
- Official releases are built automatically by **GitHub Actions** (you can inspect the build log in the **Actions** tab and verify the `.sha256` checksum).
- If you prefer, you can inspect the code and compile it yourself using the **.NET 8 SDK**.

If you downloaded `Parallox.exe` directly from [**github.com/tryywey/Parallox/releases**](https://github.com/tryywey/Parallox/releases) and verified the checksum, click **More info → Run anyway** on the SmartScreen prompt. Never bypass security warnings for copies downloaded from YouTube, Discord, or third-party mirrors.

<details>
<summary><strong>Verify Release Checksum (Optional)</strong></summary>

Download both `Parallox.exe` and `Parallox.exe.sha256` from the same release, then run this in PowerShell inside that folder:

```powershell
$expected = ((Get-Content -LiteralPath .\Parallox.exe.sha256 -Raw).Trim() -split '\s+')[0]$actual = (Get-FileHash -LiteralPath .\Parallox.exe -Algorithm SHA256).Hash
if ($expected -notmatch '^[a-fA-F0-9]{64}$' -or $expected -ne$actual) {
    throw 'Checksum mismatch. Do not run this file.'
}
'Checksum matches.'
```

</details>

<details>
<summary><strong>Privacy, Security & Technical Details</strong></summary>

- **How accounts are stored:** All data is saved locally under `%LOCALAPPDATA%\Parallox`. Saving a profile takes a local snapshot of Roblox's current session files protected by Windows DPAPI (scoped to your Windows user). Parallox never parses login cookies, reads browser cookies, or sends anything online.
- **Keep local files private:** DPAPI does not protect against other programs running under your own Windows account. Never share your `Profiles` folder, saved server links, settings, or logs. The rolling debug log keeps at most 200 lines and omits account names, raw command lines, and server URLs.
- **Shared settings:** Parallox adjusts `SavedQualityLevel` (leaving `GraphicsMode` untouched) and FPS cap values before each launch, then restores defaults once the launch queue finishes. For Home-screen launches (empty Place ID), the profile's settings stay applied while those Roblox windows remain open so the game picked from Home keeps them. If a crash interrupts a batch, your Main profile and default settings are restored on the next clean run. Auto-relaunch stops after 3 attempts per profile within 5 minutes.
- **Hyperion & Compatibility:** Parallox uses Windows named synchronization objects and Microsoft's external Handle utility. It does not inject DLLs, patch Roblox, or bypass Hyperion. Because closing system handles can occasionally cause instability and Roblox updates can change client behavior, compatibility is not guaranteed. Follow Roblox's Terms of Use and only use accounts you own.
- **Disclaimer:** Parallox is an independent project and is not affiliated with Roblox, Microsoft, Fishstrap, Bloxstrap, or Voidstrap.

</details>

<details>
<summary><strong>Build & Test from Source</strong></summary>

Requires the **.NET 8 SDK** on Windows x64:

```powershell
dotnet build Parallox.sln -c Release
dotnet run --project tests/Parallox.Checks -c Release
```

The automated checks use temporary sample data and do not launch Roblox, call Handle, or touch saved profiles.

</details>

## License

Copyright (c) 2026 **tryywey**. All rights reserved.

This repository is **source-available** for inspection. Official releases are free for **personal, non-commercial use only**. Copying, modifying, redistributing, re-uploading, reselling, or using Parallox in paid services without prior written permission is prohibited. See [LICENSE](LICENSE) for full terms.