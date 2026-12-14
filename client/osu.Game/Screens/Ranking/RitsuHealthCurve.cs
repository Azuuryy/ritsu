// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Threading;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.Screens.Ranking
{
    /// <summary>
    /// Ritsu: a play's health over time, for lazer's stable health graph. lazer records it during the play and keeps it in the replay;
    /// Ritsu keeps the replay format as it is and plays the hit events back through the ruleset's health processor instead.
    /// </summary>
    public static class RitsuHealthCurve
    {
        private const int samples_count = 90;

        /// <summary>Empty when the play has no hit events or its beatmap cannot be read. Run it off the update thread.</summary>
        public static IReadOnlyList<HealthValue> Compute(ScoreInfo score, IBeatmap? playable, BeatmapManager beatmaps, CancellationToken token)
        {
            try
            {
                if (score.HitEvents.Count == 0)
                    return Array.Empty<HealthValue>();

                playable ??= beatmaps.GetWorkingBeatmap(score.BeatmapInfo).GetPlayableBeatmap(score.Ruleset, score.Mods, token);

                if (playable.HitObjects.Count == 0)
                    return Array.Empty<HealthValue>();

                double start = playable.HitObjects[0].StartTime;
                double end = playable.HitObjects[^1].GetEndTime();

                if (end <= start)
                    return Array.Empty<HealthValue>();

                double[] samples = LegacyHealthGraph.SampleHealth(score, playable, start, end, samples_count, token);
                var curve = new HealthValue[samples.Length];

                for (int i = 0; i < samples.Length; i++)
                    curve[i] = new HealthValue(start + (end - start) * i / Math.Max(1, samples.Length - 1), samples[i]);

                return curve;
            }
            catch (OperationCanceledException)
            {
                return Array.Empty<HealthValue>();
            }
            catch
            {
                return Array.Empty<HealthValue>();
            }
        }
    }
}
