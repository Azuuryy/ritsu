# Count every attempt (Task 7)

Nathan (2026-12-11): retries, fails and resets all count as plays, in the play count and in Most played.

## Found on 2026-12-12: most of it already exists
The plan assumed a failed unsaved attempt did not count. The code already counts attempts (read, not run in game):

- `Screens/Play/SubmittingPlayer.cs` `recordLocalPlay`: once per player instance, on pass (`PrepareScoreForResultsAsync`), fail (`ConcludeFailedScore`) and quit or restart (`OnExiting`). Replay, spectator and editor players do not record. Unplayable mods and online accounts are skipped.
- `LocalProfileStore.RecordPlay`: raises play count, play time, hits, per-beatmap and per-day plays; failed and quit attempts also go to `unfinished-plays.json` (Recent Plays, one day). Ritsu's own data, never the realm.
- Most played (`LocalProfileStatistics.calculateMostPlayed`): the larger of the attempt counter and the number of saved scores of the map, so a saved score is not counted twice.
- Statistics rebuild (`MergeStatisticsFromScores`): keeps the maximum of each value, so attempts survive it.
- No test covers `recordLocalPlay` or its threshold.

## The one gap
An attempt counts only once it reaches **10 seconds played, or 30 judged objects, or a 30 combo** (the website's rule, as the code comment says). A restart or quit before that is not counted. This contradicts "all resets count" for quick resets.

## Decision needed
- A (recommended): count once the first hit object has been reached (at least one object judged). A quick reset counts; leaving during the intro does not.
- B: keep the website's threshold; nothing to change but the tests.
- C: count every started attempt, even one left during the intro.

Past attempts below the old threshold cannot be recovered.

## Work once decided
1. Move the rule to a small pure function (seconds, judged objects, max combo -> counts or not).
2. Tests: quit, restart, fail and pass each count once; below the rule does not count; a saved score is not counted twice; a rebuild keeps the attempts.
