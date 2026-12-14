<div align="center">

<img src="design/logo-ritsu/ritsu-round-dark.png" alt="Ritsu logo" width="160">

# Ritsu

**A standalone osu!lazer client for local play, training mods and personal progress — no account needed.**

[![Discord](https://img.shields.io/discord/1224780036385673316?label=Join%20the%20Discord&logo=discord&logoColor=white&style=for-the-badge&color=5865F2)](https://discord.gg/QESZQbgzBv)
[![Latest release](https://img.shields.io/github/v/release/Azuuryy/ritsu?style=for-the-badge&label=Download&color=e0359b)](https://github.com/Azuuryy/ritsu/releases/latest)

</div>

Ritsu keeps osu!'s gameplay and interface, adds local profiles with their own PP, and brings the Modosu/MOsu training mods into the regular mod list. Everything runs on your machine: scores, replays and profiles stay local, and the game works offline.

> [!NOTE]
> **Ritsu is in transition from Torii.** It started as a fork of the [Torii](https://github.com/ShikkesoraSIM/torii-osu) client and is growing into its own client. Torii is still the upstream base for now: its beatmap catalogue is used without signing in, and its changes are reviewed and brought over selectively. Some screens, names and assets still come from Torii while this happens.

## Join the community

Questions, bug reports, feature ideas, previews of what's coming next and release announcements all happen on the **[Ritsu Discord server](https://discord.gg/QESZQbgzBv)**. It is the best place to follow development and to help shape the client.

On GitHub, you can [open an issue](https://github.com/Azuuryy/ritsu/issues) to report a reproducible bug or suggest a feature, and pull requests are welcome: [CONTRIBUTING.md](CONTRIBUTING.md) explains how to set up the project and propose changes.

<!-- MEDIA: a short trailer or gameplay video (YouTube thumbnail link) goes here. -->

## Features

### Local profiles and PP

Several local profiles, each with its own scores, PP and statistics, switchable from the top bar. Sudden Death, Perfect Death and Speedrun profiles always play with their rule. Scores can be excluded from a profile's PP without deleting them, and every result shows its rank among your best plays and the PP gained.

<!-- MEDIA: profile overlay + results screen with PP gained (480x270). -->

### Training mods in the regular mod list

The Modosu/MOsu training mods are part of the shared osu! mod list, with presets you can share as JSON:

- **RandomV2**: turn any map into aim or stream practice by widening the spacing, with optional patterns and progressive spacing.
- **Circle Generation**: build a long stream practice map from any map.
- **Spacing Adjust** and **Fun Spacing**: scale the spacing, or let it grow from the first object to the last.
- **No Sliding**, **Metronome** and **Miss Challenge** (fail past a miss limit, optionally taken from your best score).

<!-- MEDIA: RandomV2 and Circle Generation in action (480x270 each). -->

### Make it yours

The Skin Workshop retouches any skin without changing its files and arranges the gameplay screen. The Interface Workshop arranges Song Select and the results screen, mixing lazer, stable and g0v0 parts.

### Find the right map

Sort and group beatmaps by perfect-play PP or farmability, filter by PP range, and precalculate Max PP in the background. Local leaderboards sort by PP, and a play queue lets you chain maps, shuffle them and play through them.

<!-- MEDIA: song select sorted by PP + play queue (480x270). -->

### Your existing osu! library, untouched

Link an existing osu!lazer folder and play its maps, scores, skins and collections in place, without copying anything; or keep a separate library in `%APPDATA%\Ritsu`. osu!stable installations are detected and can be imported. `.osz`, `.osk` and `.osr` files can be dropped onto the window.

### Beatmap catalogue without an account

Search and download maps from the Torii catalogue, or from the hinai mirror when Torii is unavailable, without signing in. Collections can be organised in folders.

## Get Ritsu

Download the latest build from the [releases page](https://github.com/Azuuryy/ritsu/releases/latest) (Windows, macOS and Linux). Installation, building from source and packaging are covered in [INSTALLATION.md](INSTALLATION.md), and the first steps in the client in [GUIDE.md](GUIDE.md).

## Status

The current version is in [`VERSION`](VERSION) and the release history in [`CHANGELOG.md`](CHANGELOG.md). Authentication, online leaderboards, chat, presence and telemetry are disabled. What has been verified, and what still needs in-game checks, is listed in [VALIDATION.md](VALIDATION.md). Compatibility of the new mods, scores and replays with other clients has not been verified yet. Planned work is in [ROADMAP.md](ROADMAP.md).

## Documentation

- [INSTALLATION.md](INSTALLATION.md): install, build, verify and package.
- [GUIDE.md](GUIDE.md): quick start, profiles, training and offline behaviour.
- [ROADMAP.md](ROADMAP.md): milestones and planned work.
- [VALIDATION.md](VALIDATION.md): what has been validated, and known limitations.
- [CONTRIBUTING.md](CONTRIBUTING.md): setup, client and framework changes, commits and pull requests.
- [CHANGELOG.md](CHANGELOG.md): release notes.
- [artifacts/README.md](artifacts/README.md): release assets, publishing steps and Discord announcements.

## Origin and credits

Ritsu is based on Torii `v2026.1026.0-torii`. The November 2026 review used Torii `v2026.1129.1-torii` and osu!lazer `2026.1117.0-lazer` as references. The [upstream review](ROADMAP.md#upstream-revisions-and-backports) lists the changes integrated into Ritsu, and [`dependencies.json`](dependencies.json) records the build revisions.

- [**Torii**](https://github.com/ShikkesoraSIM/torii-osu), by ShikkesoraSIM and its contributors: the foundation for this client, its flow, and its interfaces.
- [**osu!**](https://github.com/ppy/osu) / [**osu!framework**](https://github.com/ppy/osu-framework), by ppy and their contributors: the engine, gameplay, and original tools.
- [**Modosu**](https://github.com/Azuuryy/Modosu), maintained by Azury.
- [**MOsu**](https://github.com/p-720/mosu), by p-720 and its contributors: the origin of the Modosu work. MOsu has since been discontinued and points its players to Ritsu.
- [**Patchsu v1.5**](https://github.com/UrQty1/Patchsu/releases/tag/v1.5), by PorkingMane and Patchsu contributors: a reference for editable score simulation, RandomV2, Streamline's stream detection, and the Hit Sounder correction.

Contributions from these projects remain credited to their original authors. Client, framework, and resource notices are preserved. The Metronome, Spacing Adjust, Fun Spacing, Circle Generation, No Sliding, RandomV2, and Miss Challenge mods are adapted from Modosu/MOsu; their GPL-3.0 license is kept in [`LICENCE-Modosu.txt`](LICENCE-Modosu.txt) and in the package.
