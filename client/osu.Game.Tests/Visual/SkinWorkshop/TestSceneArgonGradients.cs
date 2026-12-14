// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Skinning.Argon;
using osu.Game.Rulesets.Osu.Skinning.Default;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>
    /// Ritsu: Argon's code-drawn pieces draw a gradient combo colour as one gradient over their shapes (Skin Workshop colours, part 2b).
    /// </summary>
    public partial class TestSceneArgonGradients : WorkshopStillViewTestScene
    {
        [Test]
        public void ArgonCircleDrawsTheComboGradient()
        {
            OpenStillView(ArgonSkin.CreateInfo(), d => d.ComboColours = new List<RitsuColour> { SpinningConic });
            assertPieceDrawsGradient(() => FirstCircle());
        }

        [Test]
        public void ArgonSliderHeadDrawsTheComboGradient()
        {
            OpenStillView(ArgonSkin.CreateInfo(), d => d.ComboColours = new List<RitsuColour> { SpinningConic });
            assertPieceDrawsGradient(() => FirstSlider()?.HeadCircle);
        }

        [Test]
        public void ArgonReverseArrowDrawsTheComboGradient()
        {
            OpenStillView(ArgonSkin.CreateInfo(), d => d.ComboColours = new List<RitsuColour> { SpinningConic });
            AddUntilStep("arrow icon drawn with the gradient, framed by the arrow", () => EffectOf(arrowIcon()) is RitsuGradientEffect effect
                                                                                         && SpinningConic.Equals(effect.Gradient) && effect.Frame == arrow());
            AddAssert("icon keeps the style's shading", () => (Color4)arrowIcon()!.Colour, () => Is.EqualTo(Color4.White.Darken(4)));
            AddAssert("the arrow's other parts keep their colours", () => arrow()!.ChildrenOfType<Sprite>().All(s => EffectOf(s) == null));
        }

        [Test]
        public void ArgonCircleDropsGradient()
        {
            OpenStillView(ArgonSkin.CreateInfo(), d => d.ComboColours = new List<RitsuColour> { SpinningConic });
            AddUntilStep("circle drawn with the gradient", () => EffectOf(fill(piece(FirstCircle()), 1)) != null);
            AddStep("combo colour fixed lime", () => SetDraft(d => d.ComboColours = new List<RitsuColour> { RitsuColour.Fixed(Color4.Lime) }));
            AddUntilStep("no shape draws a gradient", () => RitsuGradientShapes.In(piece(FirstCircle())!).All(s => EffectOf(s) == null));
            AddUntilStep("outer gradient in the combo colour again", () => fill(piece(FirstCircle()), 1)!.Parent!.Colour, () =>
            {
                var accent = FirstCircle()!.AccentColour.Value;
                return Is.EqualTo(ColourInfo.GradientVertical(accent, accent.Darken(0.1f)));
            });
            AddAssert("lime", () => FirstCircle()!.AccentColour.Value.G > 0.9f && FirstCircle()!.AccentColour.Value.R < 0.1f);
        }

        [Test]
        public void GradientOnApproachCircleInArgon()
        {
            OpenStillView(ArgonSkin.CreateInfo(), d => d.ApproachCircleColour = SpinningConic);
            AddUntilStep("approach circle drawn with the gradient", () => GradientOf(FirstCircle()?.ApproachCircle.Drawable), () => Is.EqualTo(SpinningConic));
        }

        private void assertPieceDrawsGradient(System.Func<DrawableHitObject?> hitObject)
        {
            AddUntilStep("every coloured shape drawn with the gradient, framed by the piece", () =>
            {
                var p = piece(hitObject());
                return p != null && colouredShapes(p).All(s => EffectOf(s) is RitsuGradientEffect effect && SpinningConic.Equals(effect.Gradient) && effect.Frame == p);
            });
            AddAssert("outer gradient keeps the style's shading", () => fill(piece(hitObject()), 1)!.Parent!.Colour,
                () => Is.EqualTo(ColourInfo.GradientVertical(Color4.White, Color4.White.Darken(0.1f))));
            AddAssert("the hit flash glows in the first colour", () => hitFlash(piece(hitObject())!).Colour,
                () => Is.EqualTo((ColourInfo)hitObject()!.AccentColour.Value));
            AddAssert("the hit flash has no gradient", () => hitFlash(piece(hitObject())!).ChildrenOfType<Box>().All(b => EffectOf(b) == null));
            AddAssert("the ring is not tinted", () => piece(hitObject())!.ChildrenOfType<RingPiece>().Single().ChildrenOfType<Box>().All(b => EffectOf(b) == null));
        }

        // The four circles (fills and gradients) and the kiai flash. The hit flash is a glow, which keeps the gradient's first colour.
        private static IEnumerable<Drawable> colouredShapes(ArgonMainCirclePiece piece)
            => plainCircles(piece).Select(c => c.ChildrenOfType<Box>().Single())
                    .Concat(piece.ChildrenOfType<KiaiFlash>().SelectMany(k => k.ChildrenOfType<Box>()));

        private static ArgonMainCirclePiece? piece(DrawableHitObject? hitObject) => hitObject?.ChildrenOfType<ArgonMainCirclePiece>().FirstOrDefault();

        private static Box? fill(ArgonMainCirclePiece? piece, int circle) => piece == null ? null : plainCircles(piece).ElementAtOrDefault(circle)?.ChildrenOfType<Box>().Single();

        // The outer fill, outer gradient, inner gradient and inner fill; Argon's hit flash is a circle of its own type.
        private static IEnumerable<Circle> plainCircles(ArgonMainCirclePiece piece) => piece.ChildrenOfType<Circle>().Where(c => c.GetType() == typeof(Circle));

        private static Circle hitFlash(ArgonMainCirclePiece piece) => piece.ChildrenOfType<Circle>().Single(c => c.GetType() != typeof(Circle));

        private ArgonReverseArrow? arrow() => FirstSlider()?.ChildrenOfType<ArgonReverseArrow>().FirstOrDefault();

        private SpriteIcon? arrowIcon() => arrow()?.ChildrenOfType<SpriteIcon>().SingleOrDefault();
    }
}
