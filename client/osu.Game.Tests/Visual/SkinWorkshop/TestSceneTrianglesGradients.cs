// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Skinning.Default;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneTrianglesGradients : WorkshopStillViewTestScene
    {
        [Test]
        public void TrianglesCircleDrawsTheComboGradient()
        {
            openWithGradient();
            assertPieceDrawsGradient(() => FirstCircle());
        }

        [Test]
        public void TrianglesSliderHeadDrawsTheComboGradient()
        {
            openWithGradient();
            assertPieceDrawsGradient(() => FirstSlider()?.HeadCircle);
        }

        [Test]
        public void TrianglesCircleDropsGradient()
        {
            MainCirclePiece piece = null!;
            openWithGradient();
            AddUntilStep("combo gradient applied to the hit object", () => FirstCircle()?.ComboGradient.Value == SpinningConic);
            AddStep("capture the circle piece", () => piece = FirstCircle().ChildrenOfType<MainCirclePiece>().Single());
            AddAssert("the circle uses the gradient before reuse", () => colouredShapes(piece).All(shape => GradientOf(shape) == SpinningConic)
                                                                       && piece.ChildrenOfType<TrianglesPiece>().Count(t => t.Gradient == SpinningConic) == 2);
            AddStep("switch the same piece to fixed lime", () =>
            {
                var circle = FirstCircle()!;
                circle.ComboGradient.Value = null!;
                circle.AccentColour.Value = Color4.Lime;
            });
            AddAssert("the same piece is still loaded", () => FirstCircle().ChildrenOfType<MainCirclePiece>().Single(), () => Is.SameAs(piece));
            AddAssert("no shape uses the gradient", () => colouredShapes(piece).All(shape => RitsuGradientEffect.EffectOf(shape) == null));
            AddAssert("no triangles use the gradient", () => piece.ChildrenOfType<TrianglesPiece>().All(triangles => triangles.Gradient == null));
            AddAssert("all coloured layers are lime again", () => layerColours(piece).All(colour => colour == Color4.Lime));
        }

        private void openWithGradient() => OpenStillView(TrianglesSkin.CreateInfo(), draft => draft.ComboColours = new List<RitsuColour> { SpinningConic });

        private void assertPieceDrawsGradient(Func<DrawableHitObject?> hitObject)
        {
            MainCirclePiece piece = null!;
            AddUntilStep("combo gradient applied to the hit object", () => hitObject()?.ComboGradient.Value == SpinningConic);
            AddStep("find the loaded piece", () => piece = hitObject().ChildrenOfType<MainCirclePiece>().Single());
            AddAssert("disc, kiai flash and glow share the gradient and its frame", () => colouredShapes(piece).All(shape =>
                EffectOf(shape) is RitsuGradientEffect effect && effect.Gradient == SpinningConic && effect.Frame == piece));
            AddAssert("circle and explosion triangles both use the gradient", () => piece.ChildrenOfType<TrianglesPiece>().Count(t => t.Gradient == SpinningConic),
                () => Is.EqualTo(2));
            AddAssert("coloured layers use white as their base colour", () => layerColours(piece).All(colour => colour == Color4.White));
            AddAssert("ring and number stay white without a gradient", () =>
            {
                var ring = piece.ChildrenOfType<RingPiece>().Single();
                var number = piece.ChildrenOfType<NumberPiece>().Single();
                return (Color4)ring.Colour == Color4.White && (Color4)number.Colour == Color4.White
                       && ring.ChildrenOfType<Box>().Concat<Drawable>(number.ChildrenOfType<Sprite>())
                              .All(shape => RitsuGradientEffect.EffectOf(shape) == null);
            });
        }

        private static IEnumerable<Drawable> colouredShapes(MainCirclePiece piece)
        {
            var circle = piece.ChildrenOfType<CirclePiece>().Single();
            yield return circle.ChildrenOfType<Sprite>().Single(sprite => sprite is not Box);
            yield return circle.ChildrenOfType<KiaiFlash>().Single().ChildrenOfType<Box>().Single();
            yield return piece.ChildrenOfType<GlowPiece>().Single().ChildrenOfType<Sprite>().Single();
        }

        private static IEnumerable<Color4> layerColours(MainCirclePiece piece)
        {
            yield return (Color4)piece.ChildrenOfType<CirclePiece>().Single().Colour;
            yield return (Color4)piece.ChildrenOfType<GlowPiece>().Single().Colour;
            yield return (Color4)piece.ChildrenOfType<ExplodePiece>().Single().Colour;
        }
    }
}
