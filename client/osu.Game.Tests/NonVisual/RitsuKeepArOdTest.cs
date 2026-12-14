// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Commands;
using osu.Game.Online.API;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Scoring;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuKeepArOdTest
    {
        [TestCase(0, 0)] [TestCase(0, 8)] [TestCase(0, 10)] [TestCase(9, 0)] [TestCase(9, 8)] [TestCase(9, 10)] [TestCase(10, 0)] [TestCase(10, 8)] [TestCase(10, 10)]
        public void TestDoubleTimeKeepsReactionAndGreatWindow(float ar, float od)
        {
            var original = new BeatmapDifficulty { ApproachRate = ar, OverallDifficulty = od };
            var changed = original.Clone();
            apply(new OsuModDoubleTime { KeepArAndOd = { Value = true } }, changed);
            Assert.That(preempt(changed.ApproachRate) / 1.5, Is.EqualTo(preempt(ar)).Within(1));
            Assert.That(great(changed.OverallDifficulty) / 1.5, Is.EqualTo(great(od)).Within(1));
        }

        [TestCase(false)] [TestCase(true)]
        public void TestOffIsBitIdentical(bool nightcore)
        {
            var difficulty = new BeatmapDifficulty { ApproachRate = 9, OverallDifficulty = 8 };
            if (nightcore) apply(new OsuModNightcore(), difficulty); else apply(new OsuModDoubleTime(), difficulty);
            Assert.That(difficulty.ApproachRate, Is.EqualTo(9));
            Assert.That(difficulty.OverallDifficulty, Is.EqualTo(8));
        }

        [TestCase(0, 0)] [TestCase(8, 8)] [TestCase(10, 10)]
        public void TestHalfTimeAndPitchVariants(float ar, float od)
        {
            foreach (ModRateAdjust mod in new ModRateAdjust[] { new OsuModHalfTime(), new OsuModNightcore(), new OsuModDaycore() })
            {
                var difficulty = new BeatmapDifficulty { ApproachRate = ar, OverallDifficulty = od };
                ((IKeepArOdRate)mod).KeepArAndOd.Value = true;
                apply((IApplicableToDifficulty)mod, difficulty);
                double rate = mod.SpeedChange.Value;
                Assert.That(preempt(difficulty.ApproachRate) / rate, Is.EqualTo(preempt(ar)).Within(1));
                Assert.That(great(difficulty.OverallDifficulty) / rate, Is.EqualTo(great(od)).Within(1));
            }
        }

        [Test]
        public void TestRoundingErrorStaysUnderOneMillisecond()
        {
            foreach (double rate in new[] { 1.5, 0.75 })
            {
                for (float od = 0; od <= 10; od += 0.1f)
                {
                    var difficulty = new BeatmapDifficulty { OverallDifficulty = od };
                    ModRateAdjust mod = rate > 1 ? new OsuModDoubleTime { KeepArAndOd = { Value = true } } : new OsuModHalfTime { KeepArAndOd = { Value = true } };
                    apply((IApplicableToDifficulty)mod, difficulty);
                    Assert.That(great(difficulty.OverallDifficulty) / rate, Is.EqualTo(great(od)).Within(1), $"OD {od} at {rate}x");
                }
            }
        }

        [Test]
        public void TestDifficultyAdjustValuesAreTheOnesKept()
        {
            var difficulty = new BeatmapDifficulty { ApproachRate = 5, OverallDifficulty = 5 };
            var mods = new Mod[] { new OsuModDoubleTime { KeepArAndOd = { Value = true } }, new OsuModDifficultyAdjust { ApproachRate = { Value = 9 } } };

            foreach (var applicable in IApplicableToDifficulty.InApplicationOrder(mods))
                applicable.ApplyToDifficulty(difficulty);

            Assert.That(preempt(difficulty.ApproachRate) / 1.5, Is.EqualTo(preempt(9)).Within(1));
        }

        [Test]
        public void TestPerformanceKeySeparatesTheSetting()
        {
            Mod on(ModRateAdjust mod)
            {
                ((IKeepArOdRate)mod).KeepArAndOd.Value = true;
                return mod;
            }

            string key(Mod mod) => BeatmapDifficultyCache.CreatePerfectPerformanceModKey(BeatmapDifficultyCache.NormaliseRateMods(new[] { mod }));

            Assert.That(key(on(new OsuModDoubleTime())), Is.Not.EqualTo(key(new OsuModDoubleTime())));
            Assert.That(key(on(new OsuModNightcore())), Is.EqualTo(key(on(new OsuModDoubleTime()))));
            Assert.That(key(on(new OsuModDoubleTime { AdjustPitch = { Value = true } })), Is.EqualTo(key(on(new OsuModDoubleTime()))));
            Assert.That(key(on(new OsuModDaycore())), Is.Not.EqualTo(key(new OsuModDaycore())));
        }

        [Test]
        public void TestTheSettingSurvivesTheModJson()
        {
            var restored = new APIMod(new OsuModNightcore { KeepArAndOd = { Value = true } }).ToMod(new OsuRuleset());

            Assert.That(((IKeepArOdRate)restored).KeepArAndOd.Value, Is.True);
            Assert.That(restored.Ranked, Is.False);
        }

        [Test]
        public void TestOtherRulesetsAreUnchanged()
        {
            foreach (Ruleset ruleset in new Ruleset[] { new TaikoRuleset(), new CatchRuleset(), new ManiaRuleset() })
                Assert.That(ruleset.CreateModFromAcronym("DT"), Is.Not.InstanceOf<IKeepArOdRate>());
        }

        [Test]
        public void TestBpmKeepArDoesNotCompensateTwice()
        {
            Mod[]? mods = { new OsuModDoubleTime { KeepArAndOd = { Value = true } } };
            string? error = RitsuTargetBpmDialog.TryCompensateAr(new OsuRuleset(), 9, 1.5, ref mods, out _);
            var difficulty = new BeatmapDifficulty { ApproachRate = 9 };

            foreach (var applicable in IApplicableToDifficulty.InApplicationOrder(mods!))
                applicable.ApplyToDifficulty(difficulty);

            Assert.That(error, Is.Null);
            Assert.That(preempt(difficulty.ApproachRate) / 1.5, Is.EqualTo(preempt(9)).Within(1));
        }

        private static void apply(IApplicableToDifficulty mod, BeatmapDifficulty difficulty) => mod.ApplyToDifficulty(difficulty);
        private static double preempt(double ar) => IBeatmapDifficultyInfo.DifficultyRangeInt(ar, OsuHitObject.PREEMPT_RANGE);
        private static double great(double od) => System.Math.Max(0.5, System.Math.Floor(IBeatmapDifficultyInfo.DifficultyRange(od, OsuHitWindows.GREAT_WINDOW_RANGE)) - 0.5);
    }
}
