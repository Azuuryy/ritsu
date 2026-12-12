// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System.Collections.Generic;
using NUnit.Framework;
using osu.Game.LocalPriority;
using osu.Game.Rulesets.Scoring;

namespace osu.Game.Tests.NonVisual
{
    public class LocalPlayAttemptTest
    {
        [Test]
        public void TestEmptyIsNotAnAttempt()
        {
            Assert.That(LocalPriorityPolicy.CountsAsAttempt(new Dictionary<HitResult, int>()), Is.False);
        }

        [Test]
        public void TestOnlyNonBasicResultsIsNotAnAttempt()
        {
            var hits = new Dictionary<HitResult, int>
            {
                [HitResult.LargeTickHit] = 5,
                [HitResult.SmallTickHit] = 3,
                [HitResult.IgnoreHit] = 2,
                [HitResult.ComboBreak] = 1,
            };

            Assert.That(LocalPriorityPolicy.CountsAsAttempt(hits), Is.False);
        }

        [Test]
        public void TestOneGreatCountsAsAttempt()
        {
            Assert.That(LocalPriorityPolicy.CountsAsAttempt(new Dictionary<HitResult, int> { [HitResult.Great] = 1 }), Is.True);
        }

        [Test]
        public void TestOneMissCountsAsAttempt()
        {
            Assert.That(LocalPriorityPolicy.CountsAsAttempt(new Dictionary<HitResult, int> { [HitResult.Miss] = 1 }), Is.True);
        }

        [Test]
        public void TestZeroCountEntriesAreNotAnAttempt()
        {
            var hits = new Dictionary<HitResult, int>
            {
                [HitResult.Great] = 0,
                [HitResult.Miss] = 0,
                [HitResult.LargeTickHit] = 4,
            };

            Assert.That(LocalPriorityPolicy.CountsAsAttempt(hits), Is.False);
        }
    }
}
