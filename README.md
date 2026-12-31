# Parallox

Maintained by [tryywey](https://github.com/tryywey) at [tryywey/Parallox](https://github.com/tryywey/Parallox).

Parallox is a Windows desktop launcher for managing your own Roblox profiles. Select profiles in the left pane, paste a game or server link, then launch them in list order. Each profile can have its own FPS cap, graphics quality and mute setting.

![Parallox WPF layout with four sample profiles and two selected accounts](docs/preview.png)

*Rendered from the WPF layout using sample profiles. No live account data is shown.*

## Install

1. Use Windows 10 or 11 x64 with the desktop Roblox player installed. Start Roblox once to finish installation.
2. Download `Parallox.exe` and `Parallox.exe.sha256` from [GitHub Releases](https://github.com/tryywey/Parallox/releases). Verify the file before launching it.
3. For multiple windows, download **Handle** from [Microsoft Sysinternals](https://learn.microsoft.com/en-us/sysinternals/downloads/handle). Extract the archive and put **handle64.exe** beside **Parallox.exe** in a folder you control. Check the Microsoft signature under **Properties > Digital Signatures**. Do not rename another executable to match.
4. Review the [Sysinternals license](https://learn.microsoft.com/en-us/sysinternals/license-terms) before using Handle. Parallox passes `-accepteula` when invoking it. Handle is distributed separately.
5. Run Parallox under your own Windows account. The app requests elevation for handle management. The published x64 release includes its .NET runtime.

A missing Handle warning opens Microsoft's download page when clicked. **Options > Tools** also contains the download link. One window can launch without the utility.

## Verify Release

Open PowerShell in the folder containing both files from the same release.

```powershell
$expected = ((Get-Content -LiteralPath .\Parallox.exe.sha256 -Raw).Trim() -split '\s+')[0]
$actual = (Get-FileHash -LiteralPath .\Parallox.exe -Algorithm SHA256).Hash
if ($expected -notmatch '^[a-fA-F0-9]{64}$' -or $expected -ne $actual) {
    throw 'Checksum mismatch. Do not run this file.'
}
'Checksum matches.'
```

The checksum verifies that the file matches the published digest. Obtain both files from the repository owner you trust.

## Using Parallox

- **Save** stores a private snapshot of the active Roblox login. Give it a unique local label. **New** clears the current local login after confirmation so you can sign in again. Save any session you need first.
- **Launch** opens the selected profiles in list order. Paste a Place ID, game URL, private server link or `PlaceID:JobID` to use **Join**. **Saved** lets you reuse and remove destinations.
- **Right-click a profile** to set it as Main, edit its name or note, mute it, or change FPS and Graphics. Select several profiles to apply one setting to all. Focus, Relaunch and Close appear for running profiles.
- **Graphics** distinguishes Default (inherit the global choice) from Auto (let Roblox decide). The presets are 1, 3, 5, 8 and 10. **Options > Default Graphics** offers Auto and every level from 1 to 10. Graphics changes use `SavedQualityLevel` and leave `GraphicsMode` alone.
- **Options > Default FPS** supports presets and a custom value from 30 to 240. Individual profiles support 5 to 240 FPS. The launcher resets the shared settings after the queue ends. Clients may ignore unsupported flags.
- **Options** includes launch delay, window layouts, always on top, tray mode, lower CPU priority for secondary windows and auto-relaunch. Automatic retries stop after three attempts per profile in five minutes. Audio synchronization retries while the player initializes.
- **Tools** groups handle management, log cleanup, the desktop shortcut and folder shortcuts. **Close All** affects every desktop Roblox player, including windows started outside Parallox.

For the first window, Parallox prefers Fishstrap or Bloxstrap when present. Later launches use the active player's executable. Discovery also checks Voidstrap, standard Roblox folders and registered desktop player paths. The next launch waits for a new window and a stabilization period. Increase the delay on slow systems.

## Privacy and compatibility

- Parallox stores data under `%LOCALAPPDATA%\Parallox`. It does not import profiles from other launchers. **Save** copies the current player's local session files into a [Windows DPAPI](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.dataprotectionscope) snapshot scoped to the current user. Restoring a profile replaces the active local session. The app does not parse login cookies, read browser cookie stores, upload credentials or send telemetry.
- DPAPI does not protect against other software running as your Windows user. Treat profiles, saved server links, settings and logs as private. Never include them in a release. The rolling debug log keeps at most 200 lines. It omits account names, raw command lines and server URLs.
- Launching updates the player's shared settings and existing bootstrapper modification folders. Keep backups of custom settings. A crash or concurrent launcher can interrupt restoration. A saved Main profile is restored after a batch except during a fresh login.
- Parallox uses named Windows synchronization objects and the external Handle utility. It does not inject DLLs, patch Roblox or disable Hyperion. [Microsoft warns that closing handles can cause instability](https://learn.microsoft.com/en-us/sysinternals/downloads/handle). Roblox or Hyperion updates may change behavior or block launches. Compatibility and account safety are not guaranteed. Follow Roblox rules and use only accounts you own.
- This project is independent of Roblox, Microsoft and the bootstrapper projects.

## Maintainer checks and release

For the copyright holder and authorized maintainers, use the .NET 8 SDK on Windows x64.

```powershell
dotnet build Parallox.sln -c Release
dotnet run --project tests/Parallox.Checks -c Release
```

The checks use temporary settings and sample profiles. They do not start a player, invoke Handle or load saved sessions.

Push a version tag such as `v1.0.0` or run **Actions > Release Parallox > Run workflow** with a new tag. The workflow builds, checks, publishes and attaches the x64 executable and SHA-256 digest to a GitHub release. It needs permission to write repository contents.

## License

Copyright (c) 2026 tryywey. All rights reserved.

Source-available for inspection. Official releases are free for personal, non-commercial use only. Copying, modification, redistribution, re-uploading, resale and use in paid services require prior written permission, subject to the exceptions in [LICENSE](LICENSE).
