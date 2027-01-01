# Parallox

[![Platform](https://img.shields.io/badge/Windows-10%2F11%20x64-9ED4BE?style=flat-square)](https://github.com/tryywey/Parallox/releases)
[![Runtime](https://img.shields.io/badge/.NET-8%20Desktop-9ED4BE?style=flat-square)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
[![License](https://img.shields.io/badge/License-Personal%20Use%20Only-1C1C1C?style=flat-square)](LICENSE)
[![Release](https://img.shields.io/github/v/release/tryywey/Parallox?style=flat-square&color=9ED4BE)](https://github.com/tryywey/Parallox/releases)

A small Windows app for running and switching between multiple Roblox accounts on one PC.

![Parallox UI Preview](docs/preview.png)

## What it does

- **Run multiple accounts at once:** Open several desktop Roblox windows side by side without logging out of your other accounts.
- **Separate settings per account:** Give each account its own FPS limit (5-240), graphics level (`Auto` or 1-10), mute toggle, and note.
- **Join servers directly:** Paste a Place ID, game link, VIP server link, or `PlaceID:JobID` to hop straight in. Bookmark servers you visit often, or move running accounts to a new server with one click.
- **Keep extra windows out of the way:** Arrange windows into a grid or 70/30 main-and-alts split, minimize just your alts, save your own custom window positions, or pin alts into a small stack on the side (`Compact` or `Tiny`).
- **Lighter background tabs:** Lower CPU priority (with Windows 11 Efficiency Mode) for extra windows, hide account names on screen when streaming or taking screenshots, and optionally relaunch closed windows (all accounts or alts only).
- **Works with bootstrappers:** Uses Fishstrap or Bloxstrap for the first window if you have them installed, with fallback to Voidstrap or standard Roblox.
- **Works completely offline:** Parallox does not connect to the internet, read browser cookies, call Roblox APIs, or modify game memory.

## Setup

1. Use **Windows 10 or 11 (x64)** with the standard desktop Roblox player installed (the Microsoft Store app is not supported).
2. Install the [**.NET 8 Desktop Runtime (x64)**](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) if you don't have it yet. Windows will prompt you on first launch if it's missing.
3. Download `Parallox.exe` from [**GitHub Releases**](https://github.com/tryywey/Parallox/releases) and put it in its own folder.
4. *(Needed for 2+ windows)* Download [**Handle** from Microsoft Sysinternals](https://learn.microsoft.com/en-us/sysinternals/downloads/handle), unzip it, and drop `handle64.exe` into the same folder as `Parallox.exe`.
   - You can still open a single window without it. Clicking the warning at the bottom of the app opens Microsoft's download page.
   - Review Microsoft's Sysinternals license before using Handle (Parallox runs it with `-accepteula`).
5. Run `Parallox.exe`. Windows will ask for Administrator access so Handle can unlock Roblox's multi-window lock.

## How to use

1. **Add your accounts:** Log into Roblox like normal, then click **Save** in Parallox. To add another account, click **New** (this signs out the local Roblox app without deleting your saved profiles), log into the next account, and click **Save** again. If an old login ever expires, sign back in and click **Save** with the same name to update it.
2. **Launch or join a game:** Tick the accounts you want on the left. Leave **Server / Game** blank to open the Roblox home screen, or paste a link / Place ID to join a game directly. You can resize the window vertically and reorder accounts with `Move up` / `Move down` (`Ctrl+Up` / `Ctrl+Down`).
3. **Right-click an account:** Pick your **Main** account, mute audio, turn on **Small Window**, set **FPS** or **Graphics**, or edit notes. While an account is open, right-click it to **Focus**, **Relaunch**, **Rejoin current server**, or **Close**.
4. **Extra options:** Click **Options** in the bottom-right corner for window layouts (including **Save / Restore layout** and **Minimize alts**), **Hide usernames**, small-window size, launch delay, default FPS/Graphics, tray mode, auto-relaunch, and cleanup tools.

> **Tip:** Parallox waits for each window to finish loading before starting the next one. If your PC is under heavy load and logins overlap, bump up **Launch delay** in **Options**.

## FAQ

### Why does Windows SmartScreen or my antivirus warn about `Parallox.exe`?

This is a common false positive for small independent Windows tools, mainly for two reasons:

1. **No paid code-signing certificate:** EV certificates cost hundreds of dollars a year, so Windows SmartScreen shows *"Windows protected your PC"* on new unsigned downloads until enough people run them.
2. **How multi-instance works:** Asking for Administrator rights and running Microsoft's `handle64.exe` to close single-instance locks looks unusual to some antivirus scanners.

**How to stay safe:**
- Only download `Parallox.exe` from the official [**GitHub Releases**](https://github.com/tryywey/Parallox/releases) page (avoid YouTube, Discord, or re-upload links).
- Every release is built directly from this public code via **GitHub Actions** — you can check the build logs in the **Actions** tab or build it yourself with the **.NET 8 SDK**.
- Once you verify the download, click **More info -> Run anyway** on SmartScreen.

<details>
<summary><strong>Verify Release Checksum (Optional)</strong></summary>

Download both `Parallox.exe` and `Parallox.exe.sha256` from the release page, then run this in PowerShell inside that folder:

```powershell
$expected = ((Get-Content -LiteralPath .\Parallox.exe.sha256 -Raw).Trim() -split '\s+')[0]
$actual = (Get-FileHash -LiteralPath .\Parallox.exe -Algorithm SHA256).Hash
if ($expected -notmatch '^[a-fA-F0-9]{64}$' -or $expected -ne $actual) {
    throw 'Checksum mismatch. Do not run this file.'
}
'Checksum matches.'
```

</details>

<details>
<summary><strong>Privacy & Technical Notes</strong></summary>

- **Where data lives:** Profiles and settings stay in `%LOCALAPPDATA%\Parallox`. Saving an account encrypts a local copy of Roblox's sign-in files using Windows DPAPI (locked to your Windows user account).
- **Keep your local folder private:** Any program running on your own Windows user account can ask Windows to decrypt DPAPI files, so don't share your `%LOCALAPPDATA%\Parallox` folder. The debug log caps at 200 lines and leaves out account names, launch arguments, and server links.
- **How per-account settings apply:** Parallox sets `SavedQualityLevel` and the FPS cap right before launching each window, then puts your defaults back when the queue finishes. For blank Home launches, the account's settings stay active until that window closes so the game you pick keeps them.
- **Compatibility:** Parallox does not inject DLLs, patch files, or touch Hyperion. Closing single-instance handles can occasionally break after a Roblox update; please follow Roblox's Terms of Use and only use accounts you own.
- **Disclaimer:** Independent project, not affiliated with Roblox, Microsoft, Fishstrap, Bloxstrap, or Voidstrap.

</details>

<details>
<summary><strong>Build from Source</strong></summary>

Requires the **.NET 8 SDK** on Windows x64:

```powershell
dotnet build Parallox.sln -c Release
dotnet run --project tests/Parallox.Checks -c Release
```

The test suite runs against temporary sample data and won't touch your saved accounts or launch Roblox.

</details>

## License

Copyright (c) 2026 **tryywey**. All rights reserved.

Source code is public for inspection. Official releases are free for **personal, non-commercial use only**. Copying, modifying, redistributing, re-uploading, reselling, or using Parallox in paid services without written permission is prohibited. See [LICENSE](LICENSE) for full terms.
