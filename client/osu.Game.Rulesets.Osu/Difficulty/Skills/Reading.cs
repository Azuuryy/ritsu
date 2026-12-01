// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Utils;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty.Evaluators;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Rulesets.Osu.Difficulty.Skills
{
    public class Reading : HarmonicSkill
    {
        private readonly List<DifficultyHitObject> objectList = new List<DifficultyHitObject>();

        private readonly bool hasHiddenMod;
        private readonly ReadingEvaluator.Visibility[]? sharedVisibility;

        public Reading(Mod[] mods)
            : this(mods, null)
        {
        }

        // ritsu: mods are fixed for a calculation, so they are checked once rather than for every object.
        private bool? hasAutopilotCache;
        private bool hasAutopilot => hasAutopilotCache ??= Mods.Any(m => m is OsuModAutopilot);

        private bool? hasMagnetisedCache;
        private bool hasMagnetised => hasMagnetisedCache ??= Mods.Any(m => m is OsuModMagnetised);

        private bool? hasRelaxCache;
        private bool hasRelax => hasRelaxCache ??= Mods.Any(m => m is OsuModRelax);

        private bool? hasTouchDeviceCache;
        private bool hasTouchDevice => hasTouchDeviceCache ??= Mods.Any(m => m is OsuModTouchDevice);

        private float? magnetisedAttractionStrengthCache;
        private float magnetisedAttractionStrength => magnetisedAttractionStrengthCache ??= Mods.OfType<OsuModMagnetised>().First().AttractionStrength.Value;


        internal Reading(Mod[] mods, ReadingEvaluator.Visibility[]? sharedVisibility)
            : base(mods)
        {
            this.sharedVisibility = sharedVisibility;
            hasHiddenMod = mods.OfType<OsuModHidden>().Any(m => !m.OnlyFadeApproachCircles.Value);
        }

        private double currentStrain;

        private double skillMultiplier => 2.5;
        private double strainDecayBase => 0.8;

        private double strainDecay(double ms) => Math.Pow(strainDecayBase, ms / 1000);

        protected override double ObjectDifficultyOf(DifficultyHitObject current)
        {
            objectList.Add(current);

            double decay = strainDecay(current.DeltaTime);

            currentStrain *= decay;
            currentStrain += calculateModAdjustedDifficulty(current) * (1 - decay) * skillMultiplier;

            return currentStrain;
        }

        private double calculateModAdjustedDifficulty(DifficultyHitObject current)
        {
            double difficulty = ReadingEvaluator.EvaluateDifficultyOf(current, hasHiddenMod, sharedVisibility);

            if (hasTouchDevice)
                difficulty = Math.Pow(difficulty, 0.89);

            if (hasMagnetised)
            {
                float magnetisedStrength = magnetisedAttractionStrength;
                difficulty *= 1.0 - magnetisedStrength;
            }

            if (hasRelax)
                difficulty *= 0.4;

            if (hasAutopilot)
                difficulty *= 0.1;

            return difficulty;
        }

        protected override void ApplyDifficultyTransformation(double[] difficulties)
        {
            const double reduced_difficulty_base_line = 0.0; // Assume the first seconds are completely memorised

            int reducedNoteCount = calculateReducedNoteCount();

            for (int i = 0; i < Math.Min(difficulties.Length, reducedNoteCount); i++)
            {
                double scale = Math.Log10(Interpolation.Lerp(1, 10, Math.Clamp((double)i / reducedNoteCount, 0, 1)));
                difficulties[i] *= Interpolation.Lerp(reduced_difficulty_base_line, 1.0, scale);
            }
        }

        private int calculateReducedNoteCount()
        {
            const double reduced_difficulty_duration = 60 * 1000;

            if (objectList.Count == 0)
                return 0;

            double reducedDuration = objectList.First().StartTime + reduced_difficulty_duration;

            int reducedNoteCount = 0;

            foreach (var hitObject in objectList)
            {
                if (hitObject.StartTime > reducedDuration)
                    break;

                reducedNoteCount++;
            }

            return reducedNoteCount;
        }

        public override double CountTopWeightedObjectDifficulties(double difficultyValue)
        {
            if (ObjectDifficulties.Count == 0)
                return 0.0;

            if (NoteWeightSum == 0)
                return 0.0;

            double consistentTopNote = difficultyValue / NoteWeightSum; // What would the top difficulty be if all object difficulties were identical

            if (consistentTopNote == 0)
                return 0;

            return ObjectDifficulties.Sum(d => DiffUtils.Logistic(d / consistentTopNote, 1.15, 5, 1.1));
        }
    }
}
