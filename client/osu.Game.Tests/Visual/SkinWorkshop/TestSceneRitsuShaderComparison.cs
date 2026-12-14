// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Rulesets.Osu.Skinning;
using osu.Game.Rulesets.Osu.Skinning.Default;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneRitsuShaderComparison : WorkshopStillViewTestScene
    {
        private static readonly RitsuColour combo = RitsuColour.Gradient(RitsuGradientType.Conic, 35, new[] { Color4.Red, Color4.Lime, Color4.Blue });
        private static readonly RitsuColour track = RitsuColour.Gradient(RitsuGradientType.AlongObject, 0, new[] { Color4.Blue, Color4.Yellow });
        private static readonly RitsuColour border = RitsuColour.Gradient(RitsuGradientType.Radial, 0, new[] { Color4.White, Color4.Magenta });

        [Test]
        public void LegacyTexturesAndSliderPath()
        {
            OpenStillView(DefaultLegacySkin.CreateInfo(), draft =>
            {
                draft.ComboColours = new List<RitsuColour> { combo };
                draft.SliderTrack = track;
                draft.SliderBorder = border;
                draft.CursorTrailColour = RitsuColour.Fixed(Color4.Cyan);
            });

            AddUntilStep("circle gradient is applied", () => FirstCircle()?.ComboGradient.Value == combo);
            AddUntilStep("both slider gradients are applied", () =>
                FirstSlider()?.SliderBody.ChildrenOfType<DrawableSliderPath>().FirstOrDefault()?.ShaderEffect is RitsuPathGradientEffect effect
                && effect.Track == track && effect.Border == border);
        }

        [Test]
        public void TrianglesGradient()
        {
            OpenStillView(TrianglesSkin.CreateInfo(), draft => draft.ComboColours = new List<RitsuColour> { combo });
            AddUntilStep("triangle gradient is applied", () => FirstCircle()!.ChildrenOfType<TrianglesPiece>().Any(piece => piece.Gradient == combo));
        }
    }
}
