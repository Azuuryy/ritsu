// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty.Evaluators;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Difficulty.Skills;
using osu.Game.Rulesets.Osu.Difficulty.Utils;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Scoring;
using osu.Game.Rulesets.Scoring;
using osu.Game.Utils;

namespace osu.Game.Rulesets.Osu.Difficulty
{
    public class OsuDifficultyCalculator : DifficultyCalculator
    {
        public override int Version => 20261109;

        public OsuDifficultyCalculator(IRulesetInfo ruleset, IWorkingBeatmap beatmap)
            : base(ruleset, beatmap)
        {
        }

        public static double CalculateRateAdjustedApproachRate(double approachRate, double clockRate)
        {
            double preempt = IBeatmapDifficultyInfo.DifficultyRange(approachRate, OsuHitObject.PREEMPT_MAX, OsuHitObject.PREEMPT_MID, OsuHitObject.PREEMPT_MIN) / clockRate;
            return IBeatmapDifficultyInfo.InverseDifficultyRange(preempt, OsuHitObject.PREEMPT_MAX, OsuHitObject.PREEMPT_MID, OsuHitObject.PREEMPT_MIN);
        }

        public static double CalculateRateAdjustedOverallDifficulty(double overallDifficulty, double clockRate)
        {
            HitWindows hitWindows = new OsuHitWindows();
            hitWindows.SetDifficulty(overallDifficulty);

            double hitWindowGreat = hitWindows.WindowFor(HitResult.Great) / clockRate;

            return (79.5 - hitWindowGreat) / 6;
        }

        protected override DifficultyAttributes CreateDifficultyAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills)
        {
            if (beatmap.HitObjects.Count == 0)
                return new OsuDifficultyAttributes { Mods = mods };

            // one pass over the skills (the reading skill is always present, the flashlight skill only with the flashlight mod).
            Flashlight? flashlight = null;
            Reading? reading = null;

            for (int i = 0; i < skills.Length; i++)
            {
                if (skills[i] is Reading r)
                    reading = r;
                else if (skills[i] is Flashlight f)
                    flashlight = f;
            }

            if (reading == null)
                throw new InvalidOperationException("Required osu! difficulty skills were not present.");

            double clockRate = ModUtils.CalculateRateWithMods(mods);
            var motion = getMotionDifficulty(skills, clockRate);
            double readingDifficultyValue = reading.DifficultyValue();
            double readingDifficultNoteCount = reading.CountTopWeightedObjectDifficulties(readingDifficultyValue);
            double overallDifficulty = CalculateRateAdjustedOverallDifficulty(beatmap.Difficulty.OverallDifficulty, clockRate);

            int hitCircleCount = 0;
            int sliderCount = 0;
            int spinnerCount = 0;
            int decoyCount = 0;
            int weightedDecoyCount = 0;

            // one pass over the objects. Decoys are HitCircles, so they are matched first and kept out of the circle count.
            foreach (var hitObject in beatmap.HitObjects)
            {
                switch (hitObject)
                {
                    case DecoyCircle decoy:
                        decoyCount++;
                        weightedDecoyCount += decoy.Style == DecoyCircleStyle.Grayscale ? 1 : 2;
                        break;

                    case HitCircle:
                        hitCircleCount++;
                        break;

                    case Slider:
                        sliderCount++;
                        break;

                    case Spinner:
                        spinnerCount++;
                        break;
                }
            }

            int totalHits = beatmap.HitObjects.Count - decoyCount;
            double decoyPerformanceBonus = 0.1 * weightedDecoyCount / (20 + decoyCount);

            double sliderFactor = motion.Aim > 0
                ? OsuRatingCalculator.CalculateDifficultyRating(motion.AimWithoutSliders) / OsuRatingCalculator.CalculateDifficultyRating(motion.Aim)
                : 1;

            var osuRatingCalculator = new OsuRatingCalculator(totalHits, overallDifficulty);

            double aimRating = osuRatingCalculator.ComputeAimRating(motion.Aim);
            double speedRating = osuRatingCalculator.ComputeSpeedRating(motion.Speed);
            double readingRating = osuRatingCalculator.ComputeReadingRating(readingDifficultyValue);

            double flashlightRating = 0.0;

            if (flashlight is not null)
                flashlightRating = osuRatingCalculator.ComputeFlashlightRating(flashlight.DifficultyValue());

            var legacyScore = getLegacyScore(beatmap, totalHits);

            double baseAimPerformance = OsuPerformanceCalculator.DifficultyToPerformance(aimRating);
            double baseSpeedPerformance = HarmonicSkill.DifficultyToPerformance(speedRating);
            double baseReadingPerformance = HarmonicSkill.DifficultyToPerformance(readingRating);
            double baseFlashlightPerformance = Flashlight.DifficultyToPerformance(flashlightRating);
            double baseCognitionPerformance = SumCognitionDifficulty(baseReadingPerformance, baseFlashlightPerformance);

            double basePerformance = DiffUtils.Norm(OsuPerformanceCalculator.PERFORMANCE_NORM_EXPONENT, baseAimPerformance, baseSpeedPerformance, baseCognitionPerformance);

            double starRating = calculateStarRating(basePerformance * (1 + decoyPerformanceBonus));

            OsuDifficultyAttributes attributes = new OsuDifficultyAttributes
            {
                StarRating = starRating,
                DecoyPerformanceBonus = decoyPerformanceBonus,
                Mods = mods,
                AimDifficulty = aimRating,
                AimDifficultSliderCount = motion.DifficultSliders,
                SpeedDifficulty = speedRating,
                SpeedNoteCount = motion.SpeedNotes,
                FlashlightDifficulty = flashlightRating,
                ReadingDifficulty = readingRating,
                SliderFactor = sliderFactor,
                AimDifficultStrainCount = motion.AimStrains,
                SpeedDifficultStrainCount = motion.SpeedStrains,
                ReadingDifficultNoteCount = readingDifficultNoteCount,
                AimTopWeightedSliderFactor = motion.AimSliderFactor,
                SpeedTopWeightedSliderFactor = motion.SpeedSliderFactor,
                MaxCombo = beatmap.GetMaxCombo(),
                HitCircleCount = hitCircleCount,
                SliderCount = sliderCount,
                SpinnerCount = spinnerCount,
                NestedScorePerObject = legacyScore.NestedScorePerObject,
                LegacyScoreBaseMultiplier = legacyScore.BaseMultiplier,
                MaximumLegacyComboScore = legacyScore.ComboScore
            };

            return attributes;
        }

        /// <summary>
        /// The legacy score values depend on the playable beatmap and the original beatmap only, not on the clock rate or Hidden,
        /// so the variants which share a playable beatmap (see <see cref="DifficultyCalculator.SharedCalculation"/>) simulate them once.
        /// </summary>
        private LegacyScoreValues getLegacyScore(IBeatmap beatmap, int totalHits)
        {
            LegacyScoreValues calculate() => new LegacyScoreValues(
                LegacyScoreUtils.CalculateNestedScorePerObject(beatmap, totalHits),
                LegacyScoreUtils.CalculateDifficultyPeppyStars(WorkingBeatmap.Beatmap),
                new OsuLegacyScoreSimulator().Simulate(WorkingBeatmap, beatmap).ComboScore);

            return SharedCalculation?.Get(calculate) ?? calculate();
        }

        private sealed record LegacyScoreValues(double NestedScorePerObject, double BaseMultiplier, double ComboScore);

        public static double SumCognitionDifficulty(double reading, double flashlight)
        {
            if (reading <= 0)
                return flashlight;

            if (flashlight <= 0)
                return reading;

            // Nerf flashlight value in cognition sum when reading is greater than flashlight
            return DiffUtils.Norm(OsuPerformanceCalculator.PERFORMANCE_NORM_EXPONENT, reading, flashlight * Math.Clamp(flashlight / reading, 0.25, 1.0));
        }

        private double calculateStarRating(double basePerformance)
        {
            return Math.Cbrt(basePerformance * OsuPerformanceCalculator.PERFORMANCE_BASE_MULTIPLIER);
        }

        protected override IEnumerable<DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods)
        {
            double clockRate = ModUtils.CalculateRateWithMods(mods);

            // ritsu: the objects depend on the playable beatmap and the clock rate only. Hidden variants which share them
            // (see SharedCalculation) reuse the sorted list built by the first variant; Hidden is read live through OpacityAt.
            if (sharedAt(clockRate)?.Objects is { } shared)
                return shared;

            List<DifficultyHitObject> objects = new List<DifficultyHitObject>(beatmap.HitObjects.Count);

            // the variants sharing this playable beatmap also share the slider cursor paths, whatever their clock rate.
            var previousCache = OsuDifficultyHitObject.ActiveSliderCursorCache;
            if (SharedCalculation != null)
                OsuDifficultyHitObject.ActiveSliderCursorCache = SharedCalculation.Get(() => new OsuDifficultyHitObject.SliderCursorCache());

            try
            {
                // The first jump is formed by the first two hitobjects of the map.
                // If the map has less than two OsuHitObjects, the enumerator will not return anything.
                osu.Game.Rulesets.Objects.HitObject? previous = null;
                foreach (var current in beatmap.HitObjects)
                {
                    if (current is DecoyCircle)
                        continue;
                    if (previous != null)
                        objects.Add(new OsuDifficultyHitObject(current, previous, clockRate, objects, objects.Count));
                    previous = current;
                }
            }
            finally
            {
                OsuDifficultyHitObject.ActiveSliderCursorCache = previousCache;
            }

            return objects;
        }

        private readonly record struct MotionDifficulty(double Aim, double AimWithoutSliders, double Speed, double AimStrains,
            double SpeedStrains, double SpeedNotes, double AimSliderFactor, double SpeedSliderFactor, double DifficultSliders);

        protected override IEnumerable<DifficultyHitObject> SortObjects(IEnumerable<DifficultyHitObject> input)
        {
            if (SharedCalculation == null || input is not List<DifficultyHitObject> list || list.Count == 0)
                return base.SortObjects(input);

            var shared = sharedAt(((OsuDifficultyHitObject)list[0]).ClockRate);
            if (shared == null)
                return base.SortObjects(input);

            if (ReferenceEquals(shared.Objects, list))
                return list;

            return shared.Objects = base.SortObjects(list).ToList();
        }

        private SharedDifficulty? sharedAt(double clockRate) => SharedCalculation?.FindForClockRate<SharedDifficulty>(clockRate);

        private sealed class SharedDifficulty
        {
            public readonly ReadingEvaluator.Visibility[] Visibility;
            public MotionDifficulty? Motion;
            public List<DifficultyHitObject>? Objects;

            public SharedDifficulty(int objectCount)
            {
                Visibility = new ReadingEvaluator.Visibility[objectCount];
            }
        }

        private MotionDifficulty getMotionDifficulty(Skill[] skills, double clockRate)
        {
            SharedDifficulty? shared = sharedAt(clockRate);
            if (shared?.Motion is MotionDifficulty cached)
                return cached;

            var aim = skills.OfType<Aim>().Single(a => a.IncludeSliders);
            var aimWithoutSliders = skills.OfType<Aim>().Single(a => !a.IncludeSliders);
            var speed = skills.OfType<Speed>().Single();
            double aimDifficulty = aim.DifficultyValue();
            double aimWithoutSlidersDifficulty = aimWithoutSliders.DifficultyValue();
            double speedDifficulty = speed.DifficultyValue();
            double aimStrains = aim.CountTopWeightedStrains(aimDifficulty);
            double speedStrains = speed.CountTopWeightedObjectDifficulties(speedDifficulty);
            double speedNotes = speed.RelevantNoteCount();
            double aimSliderCount = aimWithoutSliders.CountTopWeightedSliders(aimWithoutSlidersDifficulty);
            double aimWithoutSlidersStrains = aimWithoutSliders.CountTopWeightedStrains(aimWithoutSlidersDifficulty);
            double aimSliderFactor = aimSliderCount / Math.Max(1, aimWithoutSlidersStrains - aimSliderCount);
            double speedSliderCount = speed.CountTopWeightedSliders(speedDifficulty);
            double speedSliderFactor = speedSliderCount / Math.Max(1, speedStrains - speedSliderCount);
            var motion = new MotionDifficulty(aimDifficulty, aimWithoutSlidersDifficulty, speedDifficulty, aimStrains,
                speedStrains, speedNotes, aimSliderFactor, speedSliderFactor, aim.GetDifficultSliders());
            if (shared != null)
                shared.Motion = motion;
            return motion;
        }

        protected override Skill[] CreateSkills(IBeatmap beatmap, Mod[] mods)
        {
            var shared = SharedCalculation?.GetForClockRate(ModUtils.CalculateRateWithMods(mods), () => new SharedDifficulty(beatmap.HitObjects.Count));

            // a variant sharing the motion results of an earlier variant at this rate still needs its own Reading, and Flashlight when selected.
            if (shared?.Motion != null)
            {
                return mods.Any(h => h is OsuModFlashlight)
                    ? new Skill[] { new Reading(mods, shared.Visibility), new Flashlight(mods) }
                    : new Skill[] { new Reading(mods, shared.Visibility) };
            }

            var skills = new List<Skill>
            {
                new Aim(mods, true),
                new Aim(mods, false),
                new Speed(mods),
                new Reading(mods, shared?.Visibility)
            };

            if (mods.Any(h => h is OsuModFlashlight))
                skills.Add(new Flashlight(mods));

            foreach (var skill in skills)
                skill.ReserveObjects(beatmap.HitObjects.Count);

            return skills.ToArray();
        }

        protected override Mod[] DifficultyAdjustmentMods => new Mod[]
        {
            new OsuModTouchDevice(),
            new OsuModDoubleTime(),
            new OsuModHalfTime(),
            new OsuModEasy(),
            new OsuModHardRock(),
            new OsuModFlashlight(),
            new OsuModHidden(),
        };
    }
}
