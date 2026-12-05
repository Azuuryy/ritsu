// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using NUnit.Framework;
using osu.Framework.Timing;
using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Judgements;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Beatmaps;
using osuTK.Graphics;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuColourSourcesTest
    {
        private ScoreProcessor scoreProcessor = null!;
        private IBeatmap beatmap = null!;
        private double time;

        [SetUp]
        public void SetUp()
        {
            time = 0;
            scoreProcessor = new ScoreProcessor(new OsuRuleset());
            beatmap = new TestBeatmap(new RulesetInfo())
            {
                HitObjects = new List<HitObject> { new HitCircle(), new HitCircle(), new HitCircle(), new HitCircle() }
            };
            scoreProcessor.ApplyBeatmap(beatmap);
        }

        private GameplayColourSources sources(double firstStart, double lastEnd, RitsuColourSimulation? simulation = null)
            => new GameplayColourSources(() => time, firstStart, lastEnd, scoreProcessor, simulation);

        [Test]
        public void ProgressionFollowsTheClock()
        {
            var s = sources(1000, 3000);

            time = 0;
            Assert.That(s.Progression, Is.EqualTo(0));
            time = 2000;
            Assert.That(s.Progression, Is.EqualTo(0.5).Within(1e-9));
            time = 5000;
            Assert.That(s.Progression, Is.EqualTo(1));
        }

        [Test]
        public void ProgressionOfASingleObjectMap()
        {
            var s = sources(1000, 1000);

            time = 999;
            Assert.That(s.Progression, Is.EqualTo(0));
            time = 1000;
            Assert.That(s.Progression, Is.EqualTo(1));
        }

        [Test]
        public void MissesCountOnlyMisses()
        {
            apply(0, HitResult.Great);
            apply(1, HitResult.Miss);
            apply(2, HitResult.Miss);
            scoreProcessor.ApplyResult(new JudgementResult(new SliderTick(), new SliderTickJudgement()) { Type = HitResult.LargeTickMiss });

            Assert.That(sources(0, 1).Misses, Is.EqualTo(2));
        }

        [Test]
        public void SimulationIsReadLive()
        {
            var simulation = new RitsuColourSimulation();
            var s = sources(0, 1, simulation);

            // At 0, a gameplay preview follows the real sources.
            Assert.That(s.Simulated, Is.Null);
            simulation.Value.Value = 0.4;
            Assert.That(s.Simulated, Is.EqualTo(0.4).Within(1e-9));
            Assert.That(sources(0, 1).Simulated, Is.Null);

            // A still view has no real sources to follow: 0 is the first shade there.
            var still = new RitsuColourSimulation { AppliesAtZero = true };
            Assert.That(sources(0, 1, still).Simulated, Is.EqualTo(0));
        }

        [Test]
        public void RotationClockReplacesGameplayTime()
        {
            time = 0;
            var still = new RitsuColourSimulation { AppliesAtZero = true, RotationClock = new ManualClock { CurrentTime = 4200 } };
            Assert.That(sources(0, 1, still).Time, Is.EqualTo(4200));

            time = 1234;
            Assert.That(sources(0, 1).Time, Is.EqualTo(1234));
        }

        [Test]
        public void TrackerReportsOnlyChanges()
        {
            var tracker = new RitsuColourTracker(RitsuColour.Dynamic(RitsuColourSource.Progression, 0, new[] { Color4.Red, Color4.Blue }), sources(0, 100000));

            time = 0;
            Assert.That(tracker.TryAdvance(out var first), Is.True);
            Assert.That(first, Is.EqualTo(Color4.Red));
            Assert.That(tracker.TryAdvance(out _), Is.False);

            // 1/100000 of the way: well under one 8-bit step.
            time = 1;
            Assert.That(tracker.TryAdvance(out _), Is.False);

            time = 50000;
            Assert.That(tracker.TryAdvance(out var half), Is.True);
            Assert.That(half.R, Is.EqualTo(0.5f).Within(1 / 255f));
            Assert.That(half.B, Is.EqualTo(0.5f).Within(1 / 255f));
        }

        [Test]
        public void DynamicColourFollowsOnlyWhenItIsShown()
        {
            var dynamic = RitsuColour.Dynamic(RitsuColourSource.Progression, 0, new[] { Color4.Red, Color4.Blue });

            Assert.That(RitsuColourElements.TrackIfShown(dynamic, Color4.Red, null), Is.Not.Null);
            // A beatmap's own colour won the lookup: the retouch must not take over.
            Assert.That(RitsuColourElements.TrackIfShown(dynamic, Color4.Green, null), Is.Null);
            Assert.That(RitsuColourElements.TrackIfShown(dynamic, null, null), Is.Null);
            Assert.That(RitsuColourElements.TrackIfShown(RitsuColour.Fixed(Color4.Red), Color4.Red, null), Is.Null);
            Assert.That(RitsuColourElements.TrackIfShown(null, Color4.Red, null), Is.Null);
        }

        [Test]
        public void BeatmapColoursWinOverGradient()
        {
            var gradient = RitsuColour.Gradient(RitsuGradientType.Conic, 0, new[] { Color4.Red, Color4.Blue });

            Assert.That(RitsuColourElements.GradientIfShown(gradient, Color4.Red), Is.EqualTo(gradient));
            // A beatmap's own colour won the lookup: the gradient must not take over.
            Assert.That(RitsuColourElements.GradientIfShown(gradient, Color4.Green), Is.Null);
            Assert.That(RitsuColourElements.GradientIfShown(RitsuColour.Dynamic(RitsuColourSource.Progression, 0, new[] { Color4.Red, Color4.Blue }), Color4.Red), Is.Null);
        }

        private void apply(int index, HitResult result)
            => scoreProcessor.ApplyResult(new JudgementResult(beatmap.HitObjects[index], new OsuJudgement()) { Type = result });
    }
}
