// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Framework.Timing;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuColourSourcesTest
    {
        [Test]
        public void RotationClockReplacesGameplayTime()
        {
            var gameplay = new ManualClock { CurrentTime = 1234 };
            var workshop = new ManualClock { CurrentTime = 4200 };
            var sources = new GameplayColourSources(() => gameplay.CurrentTime, null, new RitsuColourClock(workshop));

            Assert.That(new GameplayColourSources(() => gameplay.CurrentTime, null).Time, Is.EqualTo(1234));
            Assert.That(sources.Time, Is.EqualTo(4200));

            workshop.CurrentTime = 4300;
            Assert.That(sources.Time, Is.EqualTo(4300));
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
    }
}
