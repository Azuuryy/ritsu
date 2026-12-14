# Porting Torii's performance fixes (point 12)

## Intent
Make Ritsu smoother, first in Song Select, without changing gameplay results, PP or stored data.

## Approaches
- A. Port Torii's performance fixes, sorted piece by piece. **Chosen by Nathan (2026-12-12)**, who asked what can be taken, what could destabilise, and what can be improved further.
- B. Exact modded star ratings through a background sweeper. Sorting already uses cached or approximated modded stars, so the gain is limited to rare mod combinations. Not now.
- C. Slow in-game calculation threads on heavy frames, with a progress pill. Not now.

## Sources
Torii (MIT), `nova` branch: [`10f4075e`](https://github.com/ShikkesoraSIM/torii-osu/commit/10f4075e) (12 files) and [`073ecdcc`](https://github.com/ShikkesoraSIM/torii-osu/commit/073ecdcc) (40 files); framework [`b2808e53`](https://github.com/ShikkesoraSIM/torii-framework/commit/b2808e53) (16 lines). Both diffs were read in full and dry-run file by file against `client/`. "Applies" below means textually only: nothing has been built or measured.

## Order
Nathan (2026-12-12): apply the changes together, after he records a baseline with a Release build of the current code; then compare with a continuous recording. One commit per lot, so a regression can still be isolated. The data-risk and value-changing items below stay out.

## Baseline (Nathan, 2026-12-12, before any change)
Release net11.0, Direct3D11, 1920x1080 fullscreen, 240 Hz, draw limit 960. Recording `%APPDATA%/Ritsu/ritsu/profiles/frame/continuous-20261212-104000-c73b221586e4433e8813a32b81179b1e`.
SoloSongSelect, Update: 1% low 77 FPS, p99 6.93 ms, max 134 ms, 29.4 KB per frame. Draw: 1% low 64 FPS, p99 9.76 ms, max 101 ms. Gameplay (replay) Update and Draw p99: 1.26 and 1.55 ms.

## Status (2026-12-12)
The three lots are ported and committed (c959481c8c, 2abdddffc8, and the lot 3 commit). Left out in addition: the filter collection cache (folder subgroups would make it stale). Measured (recording continuous-20261212-114846: Song Select frames over 33 ms on the Update thread 11 to 4, 1% low unchanged) and checked in game by Nathan.

## Lot 1: Song Select stutters
| Change | State in Ritsu | Risk and adaptation |
| --- | --- | --- |
| Track direction on song change: one pass over the library instead of two with a wrapper per set | Ritsu has the old code; applies | Low. |
| Do not block the update thread while the preview track opens | Applies, but needs `Track.SetRestartPointWhenLoaded` | Low. Add the framework method to `patches/framework-offline.patch`. |
| Column dimensions set only when they change (today every frame) | Ritsu sets them every frame; conflicts | Low. Rewrite for Ritsu's single layout. |
| Panel background: skip the same image, cancel superseded loads, ignore sub-half-pixel redraws | Applies | Low. Fixes leftover sprites on fast switching. |
| Leaderboard: cancel the previous fetch before clearing | Applies | Low. |
| Metadata wedge: no update while hidden | Applies | Medium. Check the Interface Workshop preview and legacy/lazer switching. |
| Legacy beatmap info: no work while inactive | Conflicts | **Would break as is**: Torii keys it on the global legacy setting, while Ritsu's interface sets can show the panel without it. Key it on the component being shown. |
| Small ones: tags equality, padding, width, duplicate selected-state update | Mostly apply | Low. |

## Lot 2: gameplay, small and safe
Fail conditions without reflection; rank and playfield mods cached; sorted alive hit objects cached (checked: the container updates its alive set before notifying, so the cache cannot go stale that way; add a test for start time changes); legacy hit policy without a list per click; slider path search; slider and Argon circle redundant updates; Argon health bar, hit error meters and PP counter (PP then shows one frame later).

## Lot 3: the rest, rewritten on our code
- Cursor trail drawing only live parts. Likely the most useful for Ritsu, whose Skin Workshop allows up to 2048 parts; conflicts and must be rewritten on our trail.
- Legacy sample lookup without allocations, legacy slider body colours: conflict with our changes.
- Opting the game process out of Windows power throttling (Ritsu only does it for the PP worker).
- Mod select column and collection filter caching.

## Not ported
- **Cached database configuration**: it keeps the old full path after the data folder is moved. Data risk.
- **Difficulty evaluator changes**: already in Ritsu (compared 2026-12-12: the rhythm island struct with a reused list, the reading loop without an iterator, the flashlight mod flags), beside its shared calculation. Only the one-pass object and skill lookups in `OsuDifficultyCalculator` are new; they may be taken, value-neutral, checked by the PP reference tests.
- Ribbon trail "rebuild only when moved" (a settings change could stay invisible), custom cosmetic image cache (never emptied), project file framework paths.
- Cosmetics, Discord, NVAPI and BPM rewrites: little gain for Ritsu.
- Torii's later audio engine replacement, LiquidGlass and redesigns: out of scope.

## Further than Torii
Measure first. Candidates: the long cursor trail, and Ritsu's own work on each song selection (local leaderboard, attempt count, smart collections). Nothing is claimed until a recording shows it.

## Checks
- Before and after with the frame profiler, same sequence: change song about 30 times in Song Select, then one map with a long trail. Report measured figures only.
- Tests: track direction, restart point set after load, legacy info panel updates when shown by an interface set, alive object order after a start time change; existing PP reference tests unchanged.
- One commit per lot, citing the Torii commits; on Nathan's review, add a row to ROADMAP's "Upstream revisions and backports". No comment or PR to Torii without Nathan's yes.
