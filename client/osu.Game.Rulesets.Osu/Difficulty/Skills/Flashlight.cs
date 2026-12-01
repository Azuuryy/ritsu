// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty.Evaluators;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Rulesets.Osu.Difficulty.Skills
{
    /// <summary>
    /// Represents the skill required to memorise and hit every object in a map with the Flashlight mod enabled.
    /// </summary>
    public class Flashlight : StrainSkill
    {
        public Flashlight(Mod[] mods)
            : base(mods)
        {
        }

        // ritsu: mods are fixed for a calculation, so they are checked once rather than for every object.
        private bool? hasAutopilotCache;
        private bool hasAutopilot => hasAutopilotCache ??= Mods.Any(m => m is OsuModAutopilot);

        private bool? hasDeflateCache;
        private bool hasDeflate => hasDeflateCache ??= Mods.Any(m => m is OsuModDeflate);

        private bool? hasFlashlightCache;
        private bool hasFlashlight => hasFlashlightCache ??= Mods.Any(m => m is OsuModFlashlight);

        private bool? hasMagnetisedCache;
        private bool hasMagnetised => hasMagnetisedCache ??= Mods.Any(m => m is OsuModMagnetised);

        private bool? hasRelaxCache;
        private bool hasRelax => hasRelaxCache ??= Mods.Any(m => m is OsuModRelax);

        private bool? hasTouchDeviceCache;
        private bool hasTouchDevice => hasTouchDeviceCache ??= Mods.Any(m => m is OsuModTouchDevice);

        private float? deflateStartScaleCache;
        private float deflateStartScale => deflateStartScaleCache ??= Mods.OfType<OsuModDeflate>().First().StartScale.Value;

        private float? magnetisedAttractionStrengthCache;
        private float magnetisedAttractionStrength => magnetisedAttractionStrengthCache ??= Mods.OfType<OsuModMagnetised>().First().AttractionStrength.Value;


        private double skillMultiplier => 0.058;
        private double strainDecayBase => 0.15;

        private double currentStrain;

        private double strainDecay(double ms) => Math.Pow(strainDecayBase, ms / 1000);

        protected override double CalculateInitialStrain(double time, DifficultyHitObject current) => currentStrain * strainDecay(time - current.Previous(0).StartTime);

        protected override double StrainValueAt(DifficultyHitObject current)
        {
            if (!hasFlashlight)
                return 0;

            currentStrain *= strainDecay(current.DeltaTime);
            currentStrain += calculateModAdjustedDifficulty(current) * skillMultiplier;

            return currentStrain;
        }

        // ritsu: whether Hidden fades the objects, and whether it is selected; the mods do not change during a calculation.
        private (bool fadesObjects, bool hidden)? hiddenFlags;

        private double calculateModAdjustedDifficulty(DifficultyHitObject current)
        {
            hiddenFlags ??= (Mods.OfType<OsuModHidden>().Any(m => !m.OnlyFadeApproachCircles.Value), Mods.OfType<OsuModHidden>().Any());
            double difficulty = FlashlightEvaluator.EvaluateDifficultyOf(current, hiddenFlags.Value.fadesObjects, hiddenFlags.Value.hidden);

            if (hasTouchDevice)
                difficulty = Math.Pow(difficulty, 0.9);

            if (hasMagnetised)
            {
                float magnetisedStrength = magnetisedAttractionStrength;
                difficulty *= 1.0 - magnetisedStrength;
            }

            if (hasDeflate)
            {
                float deflateInitialScale = deflateStartScale;
                difficulty *= Math.Clamp(DiffUtils.ReverseLerp(deflateInitialScale, 11, 1), 0.1, 1);
            }

            if (hasRelax)
                difficulty *= 0.7;

            if (hasAutopilot)
                difficulty *= 0.4;

            return difficulty;
        }

        public override double DifficultyValue() => GetCurrentStrainPeaks().Sum();

        public static double DifficultyToPerformance(double difficulty) => 25 * Math.Pow(difficulty, 2);
    }
}
