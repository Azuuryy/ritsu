// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuGradientMotionTest
    {
        private static readonly Color4[] red_blue = { Color4.Red, Color4.Blue };

        private static ControlPointInfo timing(params (double time, double beatLength)[] points)
        {
            var info = new ControlPointInfo();

            foreach (var (time, beatLength) in points)
                info.Add(time, new TimingControlPoint { BeatLength = beatLength });

            return info;
        }

        [Test]
        public void BeatFollowsTimingPoints()
        {
            var cp = timing((0, 500), (1000, 250));
            Assert.That(RitsuGradientMotion.Beats(1000, cp), Is.EqualTo(2).Within(1e-9));
            Assert.That(RitsuGradientMotion.Beats(1500, cp), Is.EqualTo(4).Within(1e-9));
        }

        [Test]
        public void NoTimingPointsUseDefaultBeat()
        {
            Assert.That(RitsuGradientMotion.Beats(TimingControlPoint.DEFAULT.BeatLength * 3, new ControlPointInfo()), Is.EqualTo(3).Within(1e-9));
            Assert.That(RitsuGradientMotion.Beats(TimingControlPoint.DEFAULT.BeatLength * 3, null), Is.EqualTo(3).Within(1e-9));
        }

        [Test]
        public void BeforeFirstTimingPointTurnsBack() => Assert.That(RitsuGradientMotion.Beats(0, timing((1000, 500))), Is.EqualTo(-2).Within(1e-9));

        [Test]
        public void SpeedIsPerSecond()
            => Assert.That(RitsuGradientMotion.Turns(new RitsuGradientRotation(RitsuRotationDrive.Speed, 0.5), new Sources { Time = 3000 }), Is.EqualTo(1.5).Within(1e-9));

        [Test]
        public void BeatTurns()
            => Assert.That(RitsuGradientMotion.Turns(new RitsuGradientRotation(RitsuRotationDrive.Beat, 0.25), new Sources { Time = 2000, ControlPoints = timing((0, 500)) }),
                Is.EqualTo(1).Within(1e-9));

        [Test]
        public void RotationIsAFunctionOfTime()
        {
            var rotation = new RitsuGradientRotation(RitsuRotationDrive.Beat, 0.25);
            var cp = timing((0, 500));
            double first = RitsuGradientMotion.Turns(rotation, new Sources { Time = 2000, ControlPoints = cp });
            double back = RitsuGradientMotion.Turns(rotation, new Sources { Time = 500, ControlPoints = cp });
            double again = RitsuGradientMotion.Turns(rotation, new Sources { Time = 2000, ControlPoints = cp });
            Assert.That(back, Is.LessThan(first));
            Assert.That(again, Is.EqualTo(first));
        }

        [Test]
        public void NoRotationWithoutSources()
        {
            Assert.That(RitsuGradientMotion.Turns(new RitsuGradientRotation(RitsuRotationDrive.Speed, 1), null), Is.EqualTo(0));
            Assert.That(RitsuGradientMotion.Turns(null, new Sources { Time = 5000 }), Is.EqualTo(0));
        }

        [Test]
        public void BlendSameStopCountLerps()
        {
            var from = RitsuColour.Gradient(RitsuGradientType.Linear, 0, red_blue);
            var to = RitsuColour.Gradient(RitsuGradientType.Conic, 90, new[] { Color4.Blue, Color4.Red });
            var half = RitsuGradientMotion.Blend(from, to, 0.5f);

            Assert.That(half.Kind, Is.EqualTo(RitsuColourKind.Gradient));
            Assert.That(half.Type, Is.EqualTo(RitsuGradientType.Conic));
            Assert.That(half.Angle, Is.EqualTo(90));

            foreach (var stop in half.Stops)
            {
                Assert.That(stop.R, Is.EqualTo(0.5f).Within(1e-4));
                Assert.That(stop.B, Is.EqualTo(0.5f).Within(1e-4));
            }
        }

        [Test]
        public void BlendFixedToGradientLerps()
        {
            var half = RitsuGradientMotion.Blend(RitsuColour.Fixed(Color4.White), RitsuColour.Gradient(RitsuGradientType.Radial, 0, red_blue), 0.5f);
            Assert.That(half.Stops[0], Is.EqualTo(new Color4(1, 0.5f, 0.5f, 1)));
            Assert.That(half.Stops[1], Is.EqualTo(new Color4(0.5f, 0.5f, 1, 1)));
        }

        [Test]
        public void BlendDifferentCountsSwitchesAtHalf()
        {
            var from = RitsuColour.Gradient(RitsuGradientType.Linear, 0, red_blue);
            var to = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { Color4.Red, Color4.Lime, Color4.Blue });
            Assert.That(RitsuGradientMotion.Blend(from, to, 0.49f), Is.SameAs(from));
            Assert.That(RitsuGradientMotion.Blend(from, to, 0.5f), Is.SameAs(to));
            Assert.That(RitsuGradientMotion.Blend(from, to, 0), Is.SameAs(from));
            Assert.That(RitsuGradientMotion.Blend(from, to, 2), Is.SameAs(to));
        }

        private class Sources : IRitsuColourSources
        {
            public double Progression => 0;
            public double Accuracy => 1;
            public int Misses => 0;
            public double? Simulated => null;
            public double Time { get; init; }
            public ControlPointInfo? ControlPoints { get; init; }
        }
    }
}
