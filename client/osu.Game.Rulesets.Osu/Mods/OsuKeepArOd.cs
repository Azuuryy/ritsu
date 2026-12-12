// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Scoring;

namespace osu.Game.Rulesets.Osu.Mods
{
    /// <summary>
    /// Adjusts approach rate and overall difficulty so that, played at the given rate, the reaction time and the great window
    /// are those of the original values at normal speed. Values may leave the usual 0 to 10 range.
    /// Only the great window is kept: the other windows follow from the new overall difficulty.
    /// </summary>
    internal static class OsuKeepArOd
    {
        public const string SETTING_LABEL = "Keep AR and OD";
        public const string SETTING_DESCRIPTION = "Keep the reaction time and the 300 window of normal speed.";

        public static void Apply(BeatmapDifficulty difficulty, double rate)
        {
            difficulty.ApproachRate = approachRate(difficulty.ApproachRate, rate);
            difficulty.OverallDifficulty = overallDifficulty(difficulty.OverallDifficulty, rate);
        }

        private static float approachRate(float original, double rate)
        {
            double target = Math.Max(1, IBeatmapDifficultyInfo.DifficultyRangeInt(original, OsuHitObject.PREEMPT_RANGE)) * rate;
            float adjusted = (float)IBeatmapDifficultyInfo.InverseDifficultyRange(target, OsuHitObject.PREEMPT_RANGE);

            // Hit objects use whole milliseconds, so a value rounded just past a boundary would lose one.
            if (IBeatmapDifficultyInfo.DifficultyRangeInt(adjusted, OsuHitObject.PREEMPT_RANGE) < Math.Floor(target))
                adjusted = MathF.BitDecrement(adjusted);

            return adjusted;
        }

        private static float overallDifficulty(float original, double rate)
        {
            // The great window is floor(range) - 0.5 (see OsuHitWindows), so aim for the middle of the closest step.
            double window = Math.Max(0.5, Math.Floor(IBeatmapDifficultyInfo.DifficultyRange(original, OsuHitWindows.GREAT_WINDOW_RANGE)) - 0.5);
            double step = Math.Max(1, Math.Round(window * rate + 0.5));
            return (float)IBeatmapDifficultyInfo.InverseDifficultyRange(step + 0.5, OsuHitWindows.GREAT_WINDOW_RANGE);
        }
    }
}
