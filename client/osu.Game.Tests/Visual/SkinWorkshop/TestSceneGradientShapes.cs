// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>
    /// Ritsu: shapes of code-drawn skins (Argon, Triangles) drawing their part of one gradient (Skin Workshop colours, part 2b).
    /// </summary>
    public partial class TestSceneGradientShapes : OsuTestScene
    {
        private static readonly RitsuColour conic = RitsuColour.Gradient(RitsuGradientType.Conic, 0, new[] { Color4.Red, Color4.Blue });

        [Resolved]
        private ShaderManager shaders { get; set; } = null!;

        private Container frame = null!;
        private Box box = null!;
        private SpriteIcon icon = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("load shapes", () => Child = frame = new Container
            {
                Size = new Vector2(100),
                Children = new Drawable[]
                {
                    box = new Box { Size = new Vector2(50) },
                    icon = new SpriteIcon { Icon = FontAwesome.Solid.ChevronRight, Size = new Vector2(20), X = 60 },
                },
            });
            AddUntilStep("loaded", () => box.IsLoaded && icon.IsLoaded);
        }

        [Test]
        public void IconTakesTheEffect()
        {
            AddStep("gradient on the icon", () => RitsuGradientEffect.Show(icon, conic, shaders, null));
            AddAssert("icon drawn with the gradient", () => (RitsuGradientEffect.EffectOf(icon) as RitsuGradientEffect)?.Gradient, () => Is.EqualTo(conic));
            AddStep("no gradient", () => RitsuGradientEffect.Show(icon, null, shaders, null));
            AddAssert("icon drawn as usual", () => RitsuGradientEffect.EffectOf(icon), () => Is.Null);
        }

        [Test]
        public void EffectTurnsOffOpaqueInterior()
        {
            AddAssert("a white box draws an opaque interior", () => probe(box), () => Is.True);
            AddStep("gradient on the box", () => RitsuGradientEffect.Show(box, conic, shaders, null));
            AddAssert("no opaque interior with the gradient", () => probe(box), () => Is.False);
        }

        [Test]
        public void SameFrameKeepsTheEffect()
        {
            RitsuGradientEffect? first = null;

            AddStep("gradient framed by the piece", () => RitsuGradientEffect.Show(box, conic, shaders, null, frame));
            AddStep("keep it", () => first = (RitsuGradientEffect?)RitsuGradientEffect.EffectOf(box));
            AddAssert("its frame is the piece", () => first?.Frame, () => Is.SameAs(frame));
            AddStep("same gradient and frame again", () => RitsuGradientEffect.Show(box, conic, shaders, null, frame));
            AddAssert("same effect kept", () => RitsuGradientEffect.EffectOf(box), () => Is.SameAs(first));
            AddStep("no frame", () => RitsuGradientEffect.Show(box, conic, shaders, null));
            AddAssert("effect replaced", () => RitsuGradientEffect.EffectOf(box), () => Is.Not.SameAs(first));
            AddStep("tint the border", () => RitsuGradientEffect.Show(box, conic, shaders, null, frame, true));
            AddAssert("border tinted", () => (RitsuGradientEffect.EffectOf(box) as RitsuGradientEffect)?.TintBorder, () => Is.True);
        }

        private static bool probe(Sprite sprite)
        {
            var node = new OpaqueProbe(sprite);
            node.ApplyState();
            return node.Opaque;
        }

        private class OpaqueProbe : SpriteDrawNode
        {
            public OpaqueProbe(Sprite source)
                : base(source)
            {
            }

            public bool Opaque => CanDrawOpaqueInterior;
        }
    }
}
