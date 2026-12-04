# Installation

## Download and play

Download the Windows x64 package from [GitHub Releases](https://github.com/Azuuryy/ritsu/releases), extract it into a new folder and open **Launch Ritsu.cmd**. Do not put the package inside an existing Torii or osu!lazer installation.

Each release also has Linux x64 and macOS (Intel and Apple Silicon) archives. They are cross-published preview builds that are not tested on those systems, and the macOS app is unsigned, so Gatekeeper warns before opening it. On Linux, run **Launch Ritsu.sh**. Feedback on these builds is welcome in [GitHub issues](https://github.com/Azuuryy/ritsu/issues).

On first launch, choose the detected osu!lazer folder, select one manually, or keep the default local storage in `%APPDATA%\Ritsu`. Linking uses the shared data directly: maps, scores, skins and collections may be visible in both clients, and Ritsu never migrates or deletes that data automatically. Avoid running both clients against the same data at the same time.

No account, service or network access is required to play. The beatmap catalogue (Torii, or the hinai mirror) works without signing in when a connection is available; accounts, online leaderboards and the other online services remain disabled. See [GUIDE.md](GUIDE.md#online-and-offline-behaviour) for the details.

## Import content

Drag `.osz` maps, `.osk` skins and `.osr` replays into the window, or use **Settings → Maintenance → Import files**. A replay needs its beatmap to be available locally. Original archives are kept after import.

## Build from source

Requirements: Windows x64, Git and the .NET 11 SDK (11.0.100 or newer in the 11.0 series). Downloading source and dependencies requires Internet access on the first run; the resulting client works offline.

### Managed Windows update packages

`Package-WindowsUpdate.ps1` builds the Windows x64 installer and the matching full Velopack package. It requires PowerShell 7, Velopack `vpk`, the release RSA key pair and a Velopack signing command. Keep the private key outside the source tree. Use the Windows signing certificate through your signing tool and pass a template containing `{{file}}`. The script writes artifacts to a new directory under `.cache` and performs no upload. An approved release attaches the feed, full package, installer and detached signature to the same `v<version>` GitHub Release.

No managed installer has been published yet: releases so far only contain the archives, which are updated by hand (see [Update and remove](#update-and-remove)). The upgrade path has been tested from a local feed with test signatures; production signing and an upgrade from the public feed still need to be validated.

The managed install shares Ritsu's usual settings and library location. Install updates through the in-game restart prompt. For recovery, close the game, stop automatic checks, and run the previous signed installer after uninstalling the managed application if required. Keep Ritsu's data and any linked folder when reinstalling. Test version changes and recovery on a disposable profile before releasing a managed installer.

Run the full pipeline without opening the game:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Pipeline.ps1
```

To prepare and build separately:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Bootstrap.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

Dependency revisions are pinned in `dependencies.json`. The repository contains Ritsu's fork of the Torii client, based on the revision recorded there. `Bootstrap.ps1` checks the client source, restores the framework and resources from their pinned revisions, and does not overwrite local changes. `Build.ps1` creates a self-contained Windows distribution with native libraries and a SHA-256 checksum in `artifacts/`. Caches and logs stay in `.cache/`.

Developer checks can be run on their own:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Verify.ps1
```

This builds and runs offline checks without opening the game. Optional graphical scenarios run only with `-IncludeGameScenarios`; they require Python 3, open a window and use a separate test profile. `Build.ps1` and `Pipeline.ps1` never launch the game.

## Package every platform

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Package.ps1
```

This publishes Windows, Linux and macOS builds and writes the archives and their `.sha256` sidecars to `artifacts/`. Only the Windows package is launched and validated on Windows; the Linux and macOS packages are cross-published previews, and the macOS package is unsigned. See [artifacts/README.md](artifacts/README.md) for the outputs, options and release publishing steps.

## Update and remove

Close the game and extract a new package into a different folder. Archive installations do not update themselves; in-game updates only apply to the managed Windows installation described above, once it is published. No system file associations are installed. Removing the client folder does not delete your data. Local storage is in `%APPDATA%\Ritsu`; a linked osu!lazer folder is left untouched.
