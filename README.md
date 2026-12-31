# Parallox

A lightweight Windows desktop launcher for running and managing multiple Roblox accounts side by side.

![Parallox UI Preview](preview.png)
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
2. Download `Parallox.exe` from [**GitHub Releases**](https://github.com/tryywey/Parallox/releases) (self-contained `.NET 8` build—no separate runtime needed).
3. *(Required for multiple windows)* Download [**Handle** from Microsoft Sysinternals](https://learn.microsoft.com/en-us/sysinternals/downloads/handle), extract the archive, and place `handle64.exe` in the same folder as `Parallox.exe`.
   - You can still launch a single window without Handle. If it is missing, clicking the warning banner in the app (or **Options → Tools**) opens Microsoft's download page directly.
   - Please review Microsoft's Sysinternals license before use; Parallox invokes Handle with `-accepteula`.
4. Run `Parallox.exe` under your Windows user account. Administrator permission is requested so Handle can unlock multi-instance handles.

## Quick Start

1. **Save your accounts:** Log into Roblox normally, then click **Save** in Parallox and give the profile a name. To add another account, click **New** (this clears the active local login so you can sign in to the next one), then **Save** again.
2. **Launch or Join:** Check the accounts you want in the left list. Leave the server box empty to open the home screen, or paste a Place ID / VIP link / `PlaceID:JobID` to join directly.
3. **Customize per profile:** Right-click any account (or select multiple accounts at once) to set a **Main** profile, mute audio, edit notes, or configure **FPS** and **Graphics**. When a profile is running, **Focus**, **Relaunch**, and **Close** appear in the menu.
4. **Global tweaks:** Open **Options** in the bottom-right corner for default FPS/Graphics, launch delay, window layouts, tray mode, CPU priority, auto-relaunch, and **Tools** (log cleanup, desktop shortcut, handle unlock).

> **Tip:** Parallox waits for each new window to stabilize before launching the next one. If your PC is slower and windows overlap, increase **Launch delay** in **Options**.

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
- **Shared settings:** Parallox adjusts `SavedQualityLevel` (leaving `GraphicsMode` untouched) and FPS cap values before each launch, then restores defaults once the launch queue finishes. If a crash interrupts a batch, your Main profile and default settings are restored on the next clean run. Auto-relaunch stops after 3 attempts per profile within 5 minutes.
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