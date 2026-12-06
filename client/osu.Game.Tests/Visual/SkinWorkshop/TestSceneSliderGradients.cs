// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Testing;
using osu.Game.Rulesets.Osu.Skinning;
using osu.Game.Rulesets.Osu.Skinning.Default;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>
    /// Ritsu: gradients on the Legacy slider track and border (Skin Workshop colours, part 3).
    /// </summary>
    public partial class TestSceneSliderGradients : WorkshopStillViewTestScene
    {
        private static readonly RitsuColour along = RitsuColour.Gradient(RitsuGradientType.AlongObject, 0, new[] { Color4.Red, Color4.Blue });
        private static readonly RitsuColour radial = RitsuColour.Gradient(RitsuGradientType.Radial, 0, new[] { Color4.White, Color4.Black });
        private static readonly RitsuColour linear = RitsuColour.Gradient(RitsuGradientType.Linear, 45, new[] { Color4.Lime, Color4.Magenta });

        [Test]
        public void TrackRetouchDrawsAlongTheObject()
        {
            OpenStillView(DefaultLegacySkin.CreateInfo(), d => d.SliderTrack = along);
            AddUntilStep("path draws the track gradient", () => effect() is RitsuPathGradientEffect e && along.Equals(e.Track) && e.Border == null);
            AddAssert("path writes gradient coordinates", () => path()!.WritesGradientCoordinates);
            AddAssert("track drawn white at the style's alpha", () => body()!.AccentColour, () => Is.EqualTo(Color4.White.Opacity(0.7f)));
        }

        [Test]
        public void BorderRetouchDrawsRadial()
        {
            OpenStillView(DefaultLegacySkin.CreateInfo(), d => d.SliderBorder = radial);
            AddUntilStep("path draws the border gradient", () => effect() is RitsuPathGradientEffect e && radial.Equals(e.Border) && e.Track == null);
            AddAssert("border drawn white", () => body()!.BorderColour, () => Is.EqualTo(Color4.White));
        }

        [Test]
        public void TrackFollowsComboGradient()
        {
            OpenStillView(DefaultLegacySkin.CreateInfo(), d => d.ComboColours = new List<RitsuColour> { linear });
            AddUntilStep("track draws the combo gradient", () => effect() is RitsuPathGradientEffect e && linear.Equals(e.Track));
        }

        [Test]
        public void ConicComboGradientLeavesTheTrackInItsFirstColour()
        {
            OpenStillView(DefaultLegacySkin.CreateInfo(), d => d.ComboColours = new List<RitsuColour> { SpinningConic });
            AddUntilStep("slider loaded", () => path() != null);
            AddAssert("no gradient on the path", () => effect(), () => Is.Null);
            AddAssert("track in the slider's combo colour", () => body()!.AccentColour, () => Is.EqualTo(FirstSlider()!.AccentColour.Value.Opacity(0.7f)));
        }

        [Test]
        public void FixedColoursKeepTheFrameworkPath()
        {
            OpenStillView(DefaultLegacySkin.CreateInfo(), d =>
            {
                d.SliderTrack = RitsuColour.Fixed(Color4.Lime);
                d.SliderBorder = RitsuColour.Fixed(Color4.Red);
            });
            AddUntilStep("slider loaded", () => path() != null);
            AddAssert("no gradient on the path", () => effect(), () => Is.Null);
            AddAssert("no gradient coordinates", () => path()!.WritesGradientCoordinates, () => Is.False);
        }

        [Test]
        public void ProgressFollowsSnaking()
        {
            OpenStillView(DefaultLegacySkin.CreateInfo(), d => d.SliderTrack = along);
            AddUntilStep("path draws the track gradient", () => effect() != null);
            // The still view updates the slider every frame: snake it and check in the same frame.
            AddAssert("snaked out in its last span, the path's progress is the drawn part of the object", () =>
            {
                var snaking = (SnakingSliderBody)body()!;
                // Three quarters through: in the last span whether the slider repeats or not, so snaking out shows.
                snaking.UpdateProgress(0.75);
                return (snaking.SnakedStart > 0 || snaking.SnakedEnd < 1)
                       && path()!.ProgressRange == new Vector2((float)snaking.SnakedStart!.Value, (float)snaking.SnakedEnd!.Value);
            });
        }

        [Test]
        public void PooledSliderSwitchesGradient()
        {
            OpenStillView(DefaultLegacySkin.CreateInfo(), d => d.ComboColours = new List<RitsuColour> { linear });
            AddUntilStep("track draws the combo gradient", () => effect() != null);

            PlaySliderBody? first = null;
            AddStep("remember the body", () => first = body());
            AddStep("same slider switches to fixed lime", () =>
            {
                var slider = FirstSlider()!;
                slider.ComboGradient.Value = null!;
                slider.AccentColour.Value = Color4.Lime;
            });
            AddAssert("same body", () => body(), () => Is.SameAs(first));
            AddAssert("no gradient on the path", () => effect(), () => Is.Null);
            AddAssert("no gradient coordinates", () => path()!.WritesGradientCoordinates, () => Is.False);
            AddStep("and back to the gradient", () => FirstSlider()!.ComboGradient.Value = linear);
            AddAssert("gradient again", () => effect() is RitsuPathGradientEffect e && linear.Equals(e.Track));
            AddAssert("gradient coordinates again", () => path()!.WritesGradientCoordinates);
        }

        private PlaySliderBody? body() => FirstSlider()?.SliderBody;

        private DrawableSliderPath? path() => body()?.ChildrenOfType<DrawableSliderPath>().FirstOrDefault();

        private RitsuPathGradientEffect? effect() => path()?.ShaderEffect as RitsuPathGradientEffect;
    }
}
