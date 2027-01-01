# Parallox

[![Platform](https://img.shields.io/badge/Windows-10%2F11%20x64-9ED4BE?style=flat-square)](https://github.com/tryywey/Parallox/releases)
[![Runtime](https://img.shields.io/badge/.NET-8%20Desktop-9ED4BE?style=flat-square)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
[![License](https://img.shields.io/badge/License-Personal%20Use%20Only-1C1C1C?style=flat-square)](LICENSE)
[![Release](https://img.shields.io/github/v/release/tryywey/Parallox?style=flat-square&color=9ED4BE)](https://github.com/tryywey/Parallox/releases)

A lightweight Windows app for running and switching between multiple Roblox accounts on one PC.

[**Download Latest Release**](https://github.com/tryywey/Parallox/releases/latest) · [Setup](#setup) · [How to use](#how-to-use) · [Troubleshooting & FAQ](#troubleshooting--faq)

![Parallox UI Preview](docs/preview.png)

## What it does

- **Run multiple accounts at once:** Open several desktop Roblox windows side by side without signing out of your other accounts.
- **Per-account settings:** Set an individual FPS cap (5–240), graphics level (`Auto` or 1–10), audio mute toggle, and note for each account.
- **Direct server joining:** Paste a Place ID, game URL, VIP server link, or `PlaceID:JobID` to join straight in. Bookmark servers you visit often, or move running accounts to a new server from the right-click menu.
- **Window layouts:** Snap windows into a grid or 70/30 main-and-alts split, minimize just your alts, save and restore custom window positions, or dock alts into a compact side stack (`Compact` or `Tiny`).
- **Lighter background tabs:** Lower CPU priority (with Windows 11 Efficiency Mode) for extra windows, hide account names on screen for streaming or screenshots, and optionally relaunch closed windows (all accounts or alts only).
- **Bootstrapper support:** Launches the first window through Fishstrap or Bloxstrap when installed, with fallback to Voidstrap or standard Roblox.
- **Offline by design:** Parallox makes no network requests, does not read browser cookies or call Roblox APIs, and does not touch game memory.

## Setup

1. Make sure you have **Windows 10 or 11 (x64)** and the standard desktop Roblox player installed (the Microsoft Store version is not supported).
2. Install the [**.NET 8 Desktop Runtime (x64)**](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) if needed. Windows also prompts for it on first launch if missing.
3. Download `Parallox.exe` (~1–2 MB) from [**GitHub Releases**](https://github.com/tryywey/Parallox/releases/latest) and place it in its own folder.
4. Download [**Handle** from Microsoft Sysinternals](https://learn.microsoft.com/en-us/sysinternals/downloads/handle), extract the zip, and copy `handle64.exe` into the same folder as `Parallox.exe`.
5. Run `Parallox.exe` and accept the Administrator prompt.

> [!IMPORTANT]
> `handle64.exe` is required to run **2 or more** Roblox windows at the same time. Without it, Parallox can still open a single window, and clicking the warning bar at the bottom of the app opens Microsoft's download page directly. Please review Microsoft's Sysinternals license before use (Parallox runs Handle with `-accepteula`).

## How to use

1. **Save your accounts:** Sign into Roblox normally, then click **Save** in Parallox. To add another account, click **New** (this clears the active local Roblox login without touching your saved profiles), sign into the next account, and click **Save** again. If a saved login expires later, sign back in and click **Save** using the same profile name to update it.
2. **Launch or join:** Tick the accounts you want on the left. Leave **Server / Game** empty to open the Roblox home screen, or paste a server link / Place ID to join directly. You can resize Parallox vertically and reorder accounts with `Move up` / `Move down` (`Ctrl+Up` / `Ctrl+Down`).
3. **Right-click an account:** Set your **Main** profile, mute audio, toggle **Small Window**, pick **FPS** or **Graphics**, or edit notes. When an account is running, right-click it to **Focus**, **Relaunch**, **Rejoin current server**, or **Close**.
4. **Global options:** Open **Options** in the bottom-right corner for window layouts (**Save / Restore layout**, **Minimize alts**), **Hide usernames**, small-window size, launch delay, default FPS/Graphics, system tray mode, auto-relaunch, and cleanup tools.

> [!TIP]
> Parallox waits for each window to finish loading before starting the next one. If your PC is under heavy load and logins overlap, increase **Launch delay** in **Options**.

## Troubleshooting & FAQ

| Issue | Fix |
| :--- | :--- |
| Opening a second account closes the first window | Put `handle64.exe` in the exact same folder as `Parallox.exe` and run Parallox as Administrator. |
| `"Roblox desktop player not found"` | Install Roblox from `roblox.com` and launch it once. The Microsoft Store app is not supported. |
| Accounts load into the wrong profile during batch launch | Increase **Launch delay** in **Options** (for example, `6s`–`10s` on slower PCs). |
| `"Saved login cannot be decrypted"` or account asks to sign in | Sign into that account in Roblox again, then click **Save** in Parallox with the same profile name. |

### Why does Windows SmartScreen or my antivirus warn about `Parallox.exe`?

This is a common false positive for independent Windows apps:

1. **No paid code-signing certificate:** EV certificates cost hundreds of dollars per year, so Windows SmartScreen shows *"Windows protected your PC"* on new unsigned binaries until they build download reputation.
2. **Multi-instance behavior:** Requesting Administrator privileges and calling Microsoft's `handle64.exe` to close single-instance handles triggers heuristic warnings in some antivirus engines.

**How to verify your copy:**
- Download `Parallox.exe` directly from [**GitHub Releases**](https://github.com/tryywey/Parallox/releases) rather than third-party mirrors, Discord, or YouTube links.
- Official builds are compiled automatically from this repository via **GitHub Actions**. You can inspect the workflow logs in the **Actions** tab or build the source yourself with the **.NET 8 SDK**.
- After verifying the source, click **More info → Run anyway** on SmartScreen.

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
<summary><strong>Privacy & Technical Notes</strong></summary>

- **Local storage:** Profiles and settings live in `%LOCALAPPDATA%\Parallox`. Saving an account encrypts a local snapshot of Roblox's session files with Windows DPAPI (scoped to your Windows user account).
- **Keep your data folder private:** Any process running under your own Windows user account can request DPAPI decryption, so do not share `%LOCALAPPDATA%\Parallox`. The rolling `debug.log` is capped at 200 lines and omits account names, command-line arguments, and server URLs.
- **Shared settings guard:** Parallox writes `SavedQualityLevel` and the FPS cap before launching each window, then restores defaults once the queue finishes. For blank Home launches, the profile's settings remain applied until that window closes. Auto-relaunch pauses after 3 retries per account within 5 minutes to prevent crash loops.
- **Compatibility:** Parallox does not inject DLLs, patch executables, or bypass Hyperion. Because Roblox updates can change client behavior at any time, multi-instance compatibility may vary across updates. Follow Roblox's Terms of Use and only use accounts you own.
- **Disclaimer:** Independent project, not affiliated with Roblox, Microsoft, Fishstrap, Bloxstrap, or Voidstrap.

</details>

<details>
<summary><strong>Build from Source</strong></summary>

Requires the **.NET 8 SDK** on Windows x64:

```powershell
dotnet build Parallox.sln -c Release
dotnet run --project tests/Parallox.Checks -c Release
```

The automated checks use temporary sample data and do not touch your saved profiles or launch Roblox.

</details>

## License

Copyright (c) 2026–2027 **tryywey**. All rights reserved.

Source code is publicly readable for inspection. Official releases are free for **personal, non-commercial use only**. Copying, modifying, redistributing, re-uploading, reselling, or using Parallox in paid services without prior written permission is prohibited. See [LICENSE](LICENSE) for full terms.