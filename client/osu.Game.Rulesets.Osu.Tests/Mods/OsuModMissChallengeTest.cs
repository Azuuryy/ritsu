// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Osu.Tests.Mods
{
    [TestFixture]
    public class OsuModMissChallengeTest
    {
        [Test]
        public void TestLowestMissCountUsesMatchingMods()
        {
            var scores = new[]
            {
                createScore(0, new OsuModHidden(), new OsuModDoubleTime { SpeedChange = { Value = 1.25 } }),
                createScore(6, new OsuModDoubleTime(), new OsuModHidden(), new OsuModNoFail()),
                createScore(3, new OsuModHidden(), new OsuModDoubleTime(), new OsuModMissChallenge()),
            };

            Assert.That(OsuModMissChallenge.FindBestMissCount(scores, new Mod[] { new OsuModDoubleTime(), new OsuModHidden() }), Is.EqualTo(3));
        }

        [Test]
        public void TestNoMatchingScoreLeavesLimitUnset()
        {
            var scores = new[] { createScore(2, new OsuModHidden()) };
            Assert.That(OsuModMissChallenge.FindBestMissCount(scores, new Mod[] { new OsuModDoubleTime() }), Is.Null);
        }

        private static ScoreInfo createScore(int misses, params Mod[] mods)
        {
            var score = new ScoreInfo { Mods = mods };
            score.Statistics[HitResult.Miss] = misses;
            return score;
        }
    }
}
