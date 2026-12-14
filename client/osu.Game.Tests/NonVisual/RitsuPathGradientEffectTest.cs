// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using NUnit.Framework;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>Ritsu: the uniforms of gradients on slider paths (Skin Workshop colours, part 3).</summary>
    [TestFixture]
    public class RitsuPathGradientEffectTest
    {
        private static readonly Vector2 size = new Vector2(300, 120);

        private static readonly RitsuColour along = RitsuColour.Gradient(RitsuGradientType.AlongObject, 0, new[] { Color4.Red, Color4.Blue });
        private static readonly RitsuColour radial = RitsuColour.Gradient(RitsuGradientType.Radial, 0, new[] { Color4.White, Color4.Black });

        [Test]
        public void StateCarriesBothGradients()
        {
            var state = RitsuPathGradientEffect.State(along, radial, 0.1f, 0.3f, size, 0);

            Assert.That((int)state.Track.Type, Is.EqualTo(3));
            Assert.That((int)state.Border.Type, Is.EqualTo(1));
            Assert.That((int)state.Bands.HasTrack, Is.EqualTo(1));
            Assert.That((int)state.Bands.HasBorder, Is.EqualTo(1));
            Assert.That((float)state.Bands.ShadowEnd, Is.EqualTo(0.1f));
            Assert.That((float)state.Bands.BorderEnd, Is.EqualTo(0.3f));
            Assert.That((Vector2)state.Track.Size, Is.EqualTo(size));
        }

        [Test]
        public void MissingBorderIsFlagged()
        {
            var state = RitsuPathGradientEffect.State(along, null, 0.1f, 0.3f, size, 0);

            Assert.That((int)state.Bands.HasTrack, Is.EqualTo(1));
            Assert.That((int)state.Bands.HasBorder, Is.EqualTo(0));
        }

        [Test]
        public void UniformsTypeAlongObject()
            => Assert.That((int)RitsuGradientEffect.Uniforms(along, size, 0, 0).Type, Is.EqualTo(3));

        [Test]
        public void LinearTrackFollowsTheScreen()
        {
            var linear = RitsuColour.Gradient(RitsuGradientType.Linear, 90, new[] { Color4.Red, Color4.Blue });
            var state = RitsuPathGradientEffect.State(linear, null, 0.1f, 0.3f, size, 30);

            Assert.That((float)state.Track.Angle, Is.EqualTo(60 * MathF.PI / 180).Within(1e-5f));
        }
    }
}
