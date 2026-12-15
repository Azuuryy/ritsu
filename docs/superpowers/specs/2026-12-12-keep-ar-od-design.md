# DT, HT, NC, DC can keep AR and OD (Task 9)

Nathan (2026-12-11): a new calculation, very specific, so **off by default**: an opt-in setting on the rate mods.

## Facts (inventory 2026-12-12, read, not run)
- Rate mods change only the clock. Preempt and hit windows stay in track time, so real reaction time and window shrink or grow with the rate (`ModRateAdjust` is only `IApplicableToRate`).
- PP and star code divide preempt and the great window by the rate (`OsuDifficultyCalculator.cs`, `OsuPerformanceCalculator.cs`).
- `/bpm --keep-ar` already compensates AR by adding Difficulty Adjust (`RitsuTargetBpmDialog.TryCompensateAr`).
- The PP key drops every setting but the speed for NC, DC and pitch-adjusted DT/HT (`BeatmapDifficultyCache.cs` `createEquivalent`). A new setting would be lost there.
- The warmup grid uses default settings only, so variants with the option on are computed on demand.

## Design
- A setting "Keep AR and OD" (default off) on DT, HT, NC, DC. When on, the mod also adjusts the beatmap difficulty: AR so that preempt / rate equals the 1x preempt, OD so that the great window / rate equals the 1x window. Values may go outside 0-10 (as Difficulty Adjust's extended limits).
- It applies after Difficulty Adjust, so it compensates whatever AR and OD DA set.
- Stars and PP follow automatically because the calculators read the adjusted difficulty. `createEquivalent` must copy the setting so the PP key differs.
- Off: bit-identical to today (existing reference tests must pass unchanged).
- Scores and replays record the setting in the mod JSON. The legacy `.osr` bit flags carry no settings, so another client would judge such a replay with the normal AR/OD: compatibility is unverified until Nathan checks.
- `/bpm --keep-ar` keeps its current behaviour.

## Decisions for Nathan
1. Rulesets: osu! only first (recommended), or osu! and catch. Taiko has no AR and mania changes windows differently: not included.
2. One setting for both AR and OD (recommended, as asked), or two separate toggles.

## Tests
`OffIsBitIdentical` (reference tests), `ArAndOdReadTheSameAtOnePointFive`, `HalfTimeCompensatesUpward`, `KeySeparatesTheSetting` (NC and DT with pitch included), `ScoreRecordsTheSetting`.
