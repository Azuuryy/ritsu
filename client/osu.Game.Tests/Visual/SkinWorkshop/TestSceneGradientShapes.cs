// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.Sprites;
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

        [Test]
        public void ShapesOfAPiece()
        {
            Container piece = null!;
            Circle circle = null!;
            Sprite sprite = null!;
            SpriteIcon pieceIcon = null!;

            AddStep("load a piece", () => Child = piece = new Container
            {
                Size = new Vector2(100),
                Children = new Drawable[]
                {
                    circle = new Circle { Size = new Vector2(50) },
                    new Container { RelativeSizeAxes = Axes.Both, Child = sprite = new Sprite { Size = new Vector2(10) } },
                    pieceIcon = new SpriteIcon { Icon = FontAwesome.Solid.ChevronRight, Size = new Vector2(20) },
                    new OsuSpriteText { Text = "1" },
                },
            });
            AddUntilStep("loaded", () => piece.IsLoaded);
            AddAssert("its shapes are the circle's fill, the sprite and the icon", () => RitsuGradientShapes.In(piece).ToArray(),
                () => Is.EquivalentTo(new Drawable[] { circle.ChildrenOfType<Box>().Single(), sprite, pieceIcon }));
            AddStep("gradient on the piece", () => RitsuGradientShapes.Show(new[] { piece }, piece, conic, shaders, null));
            AddAssert("every shape framed by the piece", () => RitsuGradientShapes.In(piece).All(s => (RitsuGradientEffect.EffectOf(s) as RitsuGradientEffect)?.Frame == piece));
            AddStep("no gradient", () => RitsuGradientShapes.Show(new[] { piece }, piece, null, shaders, null));
            AddAssert("no shape has an effect", () => RitsuGradientShapes.In(piece).All(s => RitsuGradientEffect.EffectOf(s) == null));
        }

        [Test]
        public void TrianglesWithoutGradientKeepTheirShader()
        {
            Triangles triangles = null!;

            AddStep("load triangles", () => Child = triangles = new Triangles { Size = new Vector2(100) });
            AddUntilStep("triangles loaded", () => triangles.IsLoaded);
            AddAssert("use the usual shader", () => !triangles.DrawsGradient);
        }

        [Test]
        public void TrianglesDrawTheirGradient()
        {
            Triangles triangles = null!;

            AddStep("load triangles", () => Child = triangles = new Triangles { Size = new Vector2(100) });
            AddUntilStep("triangles loaded", () => triangles.IsLoaded);
            AddStep("set a gradient", () => triangles.Gradient = conic);
            AddAssert("use the gradient shader", () => triangles.DrawsGradient);
            AddStep("clear the gradient", () => triangles.Gradient = null);
            AddAssert("use the usual shader again", () => !triangles.DrawsGradient);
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
