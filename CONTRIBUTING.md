# Contributing to Ritsu

Ritsu is an osu!lazer client built on Torii for local play. Authentication, score submission, telemetry and other server integrations stay disabled, and every change must preserve offline play. The only network features allowed are listed under [Ground rules](#ground-rules).

Read [ROADMAP.md](ROADMAP.md) before starting and [VALIDATION.md](VALIDATION.md) for what has actually been verified. Features planned for later milestones must not be described as implemented.

## Ground rules

- Keep authentication, score submission, telemetry and unrelated server integrations disabled. The only allowed network features are:
  - unauthenticated beatmap catalogue searches, media and beatmap downloads from Torii and the hinai mirror of hinamizawa.ai (automatic fallback or the player's choice);
  - BoBERT recommendations, opened in the system browser when the player asks;
  - signed Ritsu updates from the official Ritsu GitHub Releases feed, on supported installations.

  Do not add other network requests. Local play must keep working without a connection.
- Keep user data safe. Linking an osu!lazer folder uses the shared data directly; never migrate, overwrite or delete that data automatically.
- New Ritsu profiles start from scratch. Do not import or associate existing Modosu scores automatically.
- Preserve credits and licences from Torii, osu!, Modosu and MOsu in files you touch.
- Document only behaviour that has been verified, and distinguish historical validation from new work.

## Requirements

Windows x64, Git, the .NET 11 SDK, and Python 3 for packaging and the optional graphical scenarios. The managed Windows update package additionally needs PowerShell 7 and Velopack `vpk` (see [INSTALLATION.md](INSTALLATION.md#managed-windows-update-packages)). Downloading dependencies requires Internet access on the first run; the built client runs offline.

## Set up and build

```powershell
git clone git@github.com:Azuuryy/ritsu.git
cd ritsu
powershell -NoProfile -ExecutionPolicy Bypass -File .\Bootstrap.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

`Bootstrap.ps1` checks the client source and restores the framework and resources. `Build.ps1` produces the Windows package in `artifacts/`; `Package.ps1` produces every supported platform. See [artifacts/README.md](artifacts/README.md).

Developer checks:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Verify.ps1
```

Optional graphical scenarios run only with `-IncludeGameScenarios`; they open a window and use a separate test profile.

## Repository layout

- `client/`: Ritsu's fork of the Torii client, edited directly. `dependencies.json` records the Torii revision it is based on. It is not a submodule.
- `patches/`: the framework adaptations (`framework-offline.patch`) applied to the pinned framework revision.
- `toriirefresh-framework/`, `toriirefresh-resources/`: framework and resources restored by `Bootstrap.ps1`.
- `tools/`: validation tooling and the artifact packager.
- `artifacts/`: generated release archives, ignored except for its README.

## Changing the client

Edit `client/` directly; there are no client patches to keep in sync. osu!local profiles (`osu.Game/LocalPriority`) decide who is playing (profile page, switcher, play recording, score transfer, PP exclusions, replay import and export). Ritsu's profile data (`RitsuProfileManager`) is kept underneath for commands, collections, play-history filters, playtime, the profile leaderboard scope and the local ranked status.

Framework changes go in `toriirefresh-framework/` and must be saved to [`patches/framework-offline.patch`](patches/framework-offline.patch), since `Bootstrap.ps1` restores the framework from its pinned revision.

To bring in a newer Torii release, apply the upstream difference between the recorded revision and the new one onto `client/`, resolve conflicts, then update the client revision in `dependencies.json`:

```powershell
git -C <torii-osu checkout> diff <old commit> <new commit> > torii-update.diff
git apply --3way --directory=client torii-update.diff
```

Add tests where practical. Visual tests live in `client/osu.Game.Tests`; the `Ritsu.Validation` project covers offline checks.

## Commits and pull requests

- Use conventional prefixes: `feat:`, `fix:`, `docs:`, `build:`, `ci:`, `refactor:`, `chore:`.
- Work on a branch and open a pull request against `main`, which is protected.
- Describe what was validated and how. State what was not verified instead of implying it was.
- Update [CHANGELOG.md](CHANGELOG.md) for user-visible changes and bump [VERSION](VERSION) only when preparing a release. Release steps are documented in [artifacts/README.md](artifacts/README.md).

## Licensing

- [`LICENCE`](LICENCE): MIT licence of the client, inherited from osu! and Torii.
- [`LICENCE-Modosu.txt`](LICENCE-Modosu.txt): GPL-3.0 licence covering the Modosu/MOsu-derived mods. Code adapted from those projects stays under GPL-3.0, and the licence is shipped in every package.

Keep the upstream copyright headers and notices, and add new credits only when they are accurate.

## Reporting issues

Report bugs and suggest features in [GitHub issues](https://github.com/Azuuryy/ritsu/issues), or on the [Discord server](https://discord.gg/QESZQbgzBv) for questions. Include the Ritsu version, your operating system and its version (Windows, or the Linux and macOS preview builds), whether the data source is local storage or a linked osu!lazer folder, reproduction steps, and `torii-crash.txt` from **Settings → General → Open Torii folder** when the client does not start.
