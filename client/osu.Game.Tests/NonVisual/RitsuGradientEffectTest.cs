// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using NUnit.Framework;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Sprites;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuGradientEffectTest
    {
        private static readonly Vector2 size = new Vector2(100, 50);

        private static float radians(float degrees) => degrees * MathF.PI / 180;

        [Test]
        public void UniformsCarryStops()
        {
            var gradient = RitsuColour.Gradient(RitsuGradientType.Radial, 0, new[] { Color4.Red, new Color4(1, 1, 1, 0.5f), Color4.Blue });
            var uniforms = RitsuGradientEffect.Uniforms(gradient, size, 0, 0);

            Assert.That((int)uniforms.StopCount, Is.EqualTo(3));
            Assert.That((int)uniforms.Type, Is.EqualTo(1));
            Assert.That((Vector4)uniforms.Stop1, Is.EqualTo(new Vector4(0.5f, 0.5f, 0.5f, 0.5f)), "premultiplied");
            Assert.That((Vector4)uniforms.Stop3, Is.EqualTo((Vector4)uniforms.Stop2), "unused slots repeat the last stop");
            Assert.That((Vector4)uniforms.Stop7, Is.EqualTo(new Vector4(0, 0, 1, 1)));
            Assert.That((Vector2)uniforms.Size, Is.EqualTo(size));
        }

        [TestCase(false, 0)]
        [TestCase(true, 1)]
        public void UniformsCarryRecolourFlag(bool recolour, int expected)
        {
            var colour = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { Color4.Red, Color4.Blue }).WithRecolour(recolour);
            Assert.That((float)RitsuGradientEffect.Uniforms(colour, size, 0, 0).Padding, Is.EqualTo(expected));
        }

        [Test]
        public void UniformsDoNotAllocate()
        {
            var gradient = RitsuColour.Gradient(RitsuGradientType.Conic, 0, new[] { Color4.Red, Color4.Blue, Color4.Lime });
            RitsuGradientEffect.Uniforms(gradient, size, 0, 0.5);

            // Turning gradients recompute their uniforms every frame for every shape (final review, part 2b).
            long before = GC.GetAllocatedBytesForCurrentThread();
            RitsuGradientEffect.Uniforms(gradient, size, 0, 0.5);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void LinearFollowsTheScreen()
        {
            var gradient = RitsuColour.Gradient(RitsuGradientType.Linear, 90, new[] { Color4.Red, Color4.Blue });
            var uniforms = RitsuGradientEffect.Uniforms(gradient, size, 30, 0.25);

            Assert.That((int)uniforms.Type, Is.EqualTo(0));
            Assert.That((float)uniforms.Angle, Is.EqualTo(radians(150)).Within(1e-5));
        }

        [Test]
        public void ConicTurnsWithRotation()
        {
            var gradient = RitsuColour.Gradient(RitsuGradientType.Conic, 0, new[] { Color4.Red, Color4.Blue });
            var uniforms = RitsuGradientEffect.Uniforms(gradient, size, 30, 0.5);

            Assert.That((int)uniforms.Type, Is.EqualTo(2));
            Assert.That((float)uniforms.Angle, Is.EqualTo(radians(180)).Within(1e-5));
        }

        [Test]
        public void AnimatedOnlyWhenRotatingWithSources()
        {
            var spinning = RitsuColour.Gradient(RitsuGradientType.Conic, 0, new[] { Color4.Red, Color4.Blue }, new RitsuGradientRotation(RitsuRotationDrive.Speed, 1));
            var still = RitsuColour.Gradient(RitsuGradientType.Conic, 0, new[] { Color4.Red, Color4.Blue });

            Assert.That(new RitsuGradientEffect(null!, spinning, new Sources()).Animated, Is.True);
            Assert.That(new RitsuGradientEffect(null!, spinning, null).Animated, Is.False);
            Assert.That(new RitsuGradientEffect(null!, still, new Sources()).Animated, Is.False);
        }

        [Test]
        public void ApplyReplacesTheEffect()
        {
            var gradient = RitsuColour.Gradient(RitsuGradientType.Radial, 0, new[] { Color4.Red, Color4.Blue });
            var sprite = new Sprite();
            var first = new RitsuGradientEffect(null!, gradient, null);
            var second = new RitsuGradientEffect(null!, gradient, null);

            RitsuGradientEffect.Apply(sprite, first);
            Assert.That(sprite.ShaderEffect, Is.SameAs(first));
            RitsuGradientEffect.Apply(sprite, second);
            Assert.That(sprite.ShaderEffect, Is.SameAs(second));
            RitsuGradientEffect.Apply(sprite, null);
            Assert.That(sprite.ShaderEffect, Is.Null);
        }

        private static readonly RitsuColour linear = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { Color4.Red, Color4.Blue });

        [Test]
        public void FrameMapsTheShapeIntoThePiece()
        {
            // A shape on the right half of a 100x50 piece.
            var (offset, scale) = RitsuGradientEffect.FrameOf(new Quad(50, 0, 50, 50), new Vector2(100, 50));
            Assert.That(offset, Is.EqualTo(new Vector2(0.5f, 0)));
            Assert.That(scale, Is.EqualTo(new Vector2(0.5f, 1)));

            var uniforms = RitsuGradientEffect.Uniforms(linear, new Vector2(100, 50), 0, 0, offset, scale, false);
            Assert.That((Vector2)uniforms.Size, Is.EqualTo(new Vector2(100, 50)));
            Assert.That((Vector2)uniforms.FrameOffset, Is.EqualTo(new Vector2(0.5f, 0)));
            Assert.That((Vector2)uniforms.FrameScale, Is.EqualTo(new Vector2(0.5f, 1)));
            Assert.That((int)uniforms.TintBorder, Is.Zero);
            Assert.That((int)RitsuGradientEffect.Uniforms(linear, size, 0, 0, offset, scale, true).TintBorder, Is.EqualTo(1));
        }

        [Test]
        public void WithoutAFrameTheShapeIsItsOwnFrame()
        {
            var uniforms = RitsuGradientEffect.Uniforms(linear, new Vector2(64), 0, 0);
            Assert.That((Vector2)uniforms.FrameOffset, Is.EqualTo(Vector2.Zero));
            Assert.That((Vector2)uniforms.FrameScale, Is.EqualTo(Vector2.One));
        }

        private class Sources : IRitsuColourSources
        {
            public double Time => 0;
            public osu.Game.Beatmaps.ControlPoints.ControlPointInfo? ControlPoints => null;
        }
    }
}
