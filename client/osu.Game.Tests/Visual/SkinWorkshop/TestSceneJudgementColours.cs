// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Database;
using osu.Game.IO;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Rulesets.Scoring;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>Ritsu: a judged circle or slider takes the colour of its judgement (Skin Workshop colours, part 4).</summary>
    public partial class TestSceneJudgementColours : OsuTestScene, IStorageResourceProvider
    {
        private static readonly Color4 blue = Color4Extensions.FromHex("#66CCFF");
        private static readonly RitsuColour great = RitsuColour.Fixed(blue);
        private static readonly RitsuColour ok = RitsuColour.Fixed(Color4.Lime);
        private static readonly RitsuColour miss = RitsuColour.Fixed(Color4.Red);
        private static readonly RitsuColour linear = RitsuColour.Gradient(RitsuGradientType.Linear, 45, new[] { Color4.Yellow, Color4.Magenta });

        [Resolved]
        private GameHost host { get; set; } = null!;

        private OsuRulesetConfigManager rulesetConfig = null!;
        private TemporaryNativeStorage retouchStorage = null!;
        private readonly List<Skin> createdSkins = new List<Skin>();
        private Container content = null!;

        private DrawableHitCircle circle = null!;
        private DrawableSlider slider = null!;
        private Color4 comboColour;

        [BackgroundDependencyLoader]
        private void load()
        {
            retouchStorage = new TemporaryNativeStorage("ritsu-judgement-colours");
            rulesetConfig = (OsuRulesetConfigManager)RulesetConfigs.GetConfigFor(new OsuRuleset())!;
        }

        [Test]
        public void HitCircleTakesItsJudgementColour()
        {
            loadCircle(new SkinRetouches { Judgement300Colour = great });
            judge(() => circle, HitResult.Great);

            AddAssert("accent is the 300 colour", () => circle.AccentColour.Value, () => Is.EqualTo(blue));
            AddAssert("judgement colour is the 300 colour", () => great.Equals(circle.JudgementColour.Value));
            AddAssert("no gradient", () => circle.ComboGradient.Value, () => Is.Null);
        }

        [Test]
        public void GradientJudgementColour()
        {
            loadCircle(new SkinRetouches { Judgement300Colour = linear });
            judge(() => circle, HitResult.Great);

            AddAssert("gradient is the 300 gradient", () => linear.Equals(circle.ComboGradient.Value));
            AddAssert("accent is its first stop", () => circle.AccentColour.Value, () => Is.EqualTo(linear.Rest));
        }

        [Test]
        public void MissedCircleTakesMissColour()
        {
            loadCircle(new SkinRetouches { JudgementMissColour = miss });
            judge(() => circle, HitResult.Miss);

            AddAssert("accent is the miss colour", () => circle.AccentColour.Value, () => Is.EqualTo(Color4.Red));
        }

        [Test]
        public void UnsetJudgementLeavesComboColour()
        {
            loadCircle(new SkinRetouches { JudgementMissColour = miss });
            judge(() => circle, HitResult.Ok);

            AddAssert("accent is still the combo colour", () => circle.AccentColour.Value, () => Is.EqualTo(comboColour));
            AddAssert("no judgement colour", () => circle.JudgementColour.Value, () => Is.Null);
        }

        [Test]
        public void RevertRestoresComboColour()
        {
            loadCircle(new SkinRetouches { Judgement300Colour = linear });
            judge(() => circle, HitResult.Great);
            AddAssert("judgement colour shown", () => circle.AccentColour.Value, () => Is.EqualTo(linear.Rest));

            AddStep("revert the result", () =>
            {
                // As the playfield does when seeking back past a judgement.
                circle.Entry!.OnRevertResult();
                circle.Entry.Result!.Reset();
            });
            AddAssert("combo colour again", () => circle.AccentColour.Value, () => Is.EqualTo(comboColour));
            AddAssert("no judgement colour", () => circle.JudgementColour.Value, () => Is.Null);
            AddAssert("no judgement gradient", () => circle.ComboGradient.Value, () => Is.Null);
        }

        [Test]
        public void PooledCircleStartsInComboColour()
        {
            loadCircle(new SkinRetouches { Judgement300Colour = great });
            judge(() => circle, HitResult.Great);
            AddAssert("judgement colour shown", () => circle.AccentColour.Value, () => Is.EqualTo(blue));

            AddStep("reuse the circle for another object", () => circle.Apply(createCircle()));
            AddAssert("no judgement colour", () => circle.JudgementColour.Value, () => Is.Null);
            AddAssert("combo colour", () => circle.AccentColour.Value, () => Is.EqualTo(comboColour));
        }

        [Test]
        public void SliderTakesItsFinalJudgementColour()
        {
            loadSlider(new SkinRetouches { Judgement300Colour = great, JudgementMissColour = miss });
            judge(() => slider, HitResult.IgnoreHit);

            AddAssert("slider accent is the 300 colour", () => slider.AccentColour.Value, () => Is.EqualTo(blue));
            AddAssert("tail keeps the combo colour", () => slider.TailCircle.AccentColour.Value, () => Is.EqualTo(comboColour));
        }

        [Test]
        public void SliderColourStaysOffAnUncolouredHead()
        {
            loadSlider(new SkinRetouches { Judgement300Colour = great });
            judge(() => slider.HeadCircle, HitResult.Ok);
            judge(() => slider, HitResult.IgnoreHit);

            AddAssert("slider takes the 300 colour", () => slider.AccentColour.Value, () => Is.EqualTo(blue));
            AddAssert("head keeps the combo colour", () => slider.HeadCircle.AccentColour.Value, () => Is.EqualTo(comboColour));
        }

        [Test]
        public void RevertedSliderGivesNestedObjectsTheComboColour()
        {
            loadSlider(new SkinRetouches { Judgement300Colour = great });
            judge(() => slider, HitResult.IgnoreHit);
            AddStep("revert the slider", () =>
            {
                slider.Entry!.OnRevertResult();
                slider.Entry.Result!.Reset();
            });

            AddAssert("slider in the combo colour", () => slider.AccentColour.Value, () => Is.EqualTo(comboColour));
            AddAssert("tail in the combo colour", () => slider.TailCircle.AccentColour.Value, () => Is.EqualTo(comboColour));
        }

        [Test]
        public void ClassicHeadTakesItsJudgementColour()
        {
            loadSlider(new SkinRetouches { Judgement300Colour = great, JudgementMissColour = miss }, classic: true);
            judge(() => slider.HeadCircle, HitResult.LargeTickMiss);
            AddAssert("missed classic head takes the miss colour", () => slider.HeadCircle.AccentColour.Value, () => Is.EqualTo(Color4.Red));
        }

        [Test]
        public void HitClassicHeadTakesThe300Colour()
        {
            loadSlider(new SkinRetouches { Judgement300Colour = great }, classic: true);
            judge(() => slider.HeadCircle, HitResult.LargeTickHit);
            AddAssert("hit classic head takes the 300 colour", () => slider.HeadCircle.AccentColour.Value, () => Is.EqualTo(blue));
        }

        [Test]
        public void NoJudgementColourLeavesAModAccentAlone()
        {
            loadCircle(new SkinRetouches());
            // As Synesthesia does every frame.
            AddStep("a mod recolours the circle", () => circle.AccentColour.Value = Color4.Orange);
            judge(() => circle, HitResult.Great);
            AddAssert("accent still the mod's colour", () => circle.AccentColour.Value, () => Is.EqualTo(Color4.Orange));
        }

        [Test]
        public void MissedSliderTakesMissColour()
        {
            loadSlider(new SkinRetouches { Judgement300Colour = great, JudgementMissColour = miss });
            judge(() => slider, HitResult.IgnoreMiss);

            AddAssert("slider accent is the miss colour", () => slider.AccentColour.Value, () => Is.EqualTo(Color4.Red));
        }

        [Test]
        public void SliderHeadKeepsItsOwnJudgementColour()
        {
            loadSlider(new SkinRetouches { Judgement300Colour = great, Judgement100Colour = ok });
            judge(() => slider.HeadCircle, HitResult.Ok);
            AddAssert("head takes the 100 colour", () => slider.HeadCircle.AccentColour.Value, () => Is.EqualTo(Color4.Lime));

            judge(() => slider, HitResult.IgnoreHit);
            AddAssert("slider takes the 300 colour", () => slider.AccentColour.Value, () => Is.EqualTo(blue));
            AddAssert("head keeps the 100 colour", () => slider.HeadCircle.AccentColour.Value, () => Is.EqualTo(Color4.Lime));
        }

        [Test]
        public void SpinnerResultsTakeNoColour()
        {
            loadCircle(new SkinRetouches { Judgement300Colour = great });
            AddAssert("a spinner never takes a judgement colour", () => new TestSpinner().Colour(HitResult.Great), () => Is.Null);
        }

        [Test]
        public void LegacyOverlayAndNumberTakeTheJudgementColour()
        {
            loadCircle(new SkinRetouches { Judgement300Colour = great });
            judge(() => circle, HitResult.Great);

            AddAssert("overlay in the 300 colour", () => overlay().Colour, () => Is.EqualTo((ColourInfo)blue));
            AddAssert("overlay draws no gradient", () => RitsuGradientEffect.EffectOf(overlay()), () => Is.Null);
            AddAssert("number in the 300 colour", () => number().Colour, () => Is.EqualTo((ColourInfo)blue));
        }

        [Test]
        public void LegacyOverlayAndNumberTakeAGradientJudgementColour()
        {
            loadCircle(new SkinRetouches { Judgement300Colour = linear });
            judge(() => circle, HitResult.Great);

            AddAssert("overlay shown white", () => overlay().Colour, () => Is.EqualTo((ColourInfo)Color4.White));
            AddAssert("overlay draws the 300 gradient", () => RitsuGradientEffect.EffectOf(overlay()) is RitsuGradientEffect e && linear.Equals(e.Gradient));
            AddAssert("number in the gradient's first stop", () => number().Colour, () => Is.EqualTo((ColourInfo)linear.Rest));
        }

        [Test]
        public void RevertClearsLegacyOverlay()
        {
            loadCircle(new SkinRetouches { Judgement300Colour = linear });
            judge(() => circle, HitResult.Great);
            AddAssert("overlay draws the gradient", () => RitsuGradientEffect.EffectOf(overlay()) != null);

            AddStep("revert the result", () =>
            {
                circle.Entry!.OnRevertResult();
                circle.Entry.Result!.Reset();
            });
            AddAssert("overlay white again", () => overlay().Colour, () => Is.EqualTo((ColourInfo)Color4.White));
            AddAssert("overlay draws no gradient", () => RitsuGradientEffect.EffectOf(overlay()), () => Is.Null);
            AddAssert("number white again", () => number().Colour, () => Is.EqualTo((ColourInfo)Color4.White));
        }

        [Test]
        public void JudgementColourKeepsTheVariantTexture()
        {
            Texture? before = null;
            loadCircle(new SkinRetouches { Judgement300Colour = great });
            AddStep("remember the circle's texture", () => before = circleTexture());
            judge(() => circle, HitResult.Great);
            AddAssert("same texture", () => circleTexture(), () => Is.SameAs(before));
        }

        [Test]
        public void PooledCircleTakesTheVariantOfItsNewCombo()
        {
            // The 300 colour is the skin's second combo colour, so a stale judged accent would pick the second variant.
            loadCircle(new SkinRetouches { Judgement300Colour = RitsuColour.Fixed(new Color4(0, 202, 0, 255)) }, comboIndex: 0, variants: true);
            AddAssert("first variant", () => circleTexture()!.Width, () => Is.EqualTo(10));
            judge(() => circle, HitResult.Great);
            AddAssert("still the first variant once judged", () => circleTexture()!.Width, () => Is.EqualTo(10));

            AddStep("reuse the circle for the third combo", () => circle.Apply(createCircle(2)));
            AddAssert("third variant", () => circleTexture()!.Width, () => Is.EqualTo(30));
        }

        private LegacyMainCirclePiece piece() => circle.ChildrenOfType<LegacyMainCirclePiece>().Single();

        private Sprite overlay() => (Sprite)typeof(LegacyMainCirclePiece).GetField("OverlaySprite", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(piece())!;

        private Drawable number() => piece().ChildrenOfType<SkinnableSpriteText>().Single();

        private Texture? circleTexture() => piece().ChildrenOfType<Sprite>().First().Texture;

        private static readonly MethodInfo apply_result = typeof(DrawableHitObject).GetMethod("ApplyResult", BindingFlags.NonPublic | BindingFlags.Instance, new[] { typeof(HitResult) })!;

        private void judge(System.Func<DrawableHitObject> target, HitResult result)
            => AddStep($"judge {result}", () => apply_result.Invoke(target(), new object[] { result }));

        private HitCircle createCircle(int comboIndex = 1)
        {
            var hitCircle = new HitCircle { StartTime = Time.Current + 10000, Position = new Vector2(256, 192), ComboIndex = comboIndex, ComboIndexWithOffsets = comboIndex };
            hitCircle.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { CircleSize = 4 });
            return hitCircle;
        }

        private void loadCircle(SkinRetouches retouches, int comboIndex = 1, bool variants = false)
        {
            load(retouches, () => circle = new DrawableHitCircle(createCircle(comboIndex)), variants);
            AddUntilStep("circle loaded", () => circle.IsLoaded);
            AddStep("remember the combo colour", () => comboColour = circle.AccentColour.Value);
        }

        private void loadSlider(SkinRetouches retouches, bool classic = false)
        {
            load(retouches, () =>
            {
                var s = new Slider
                {
                    StartTime = Time.Current + 10000,
                    Position = new Vector2(150, 192),
                    Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(200, 0) }),
                    ComboIndex = 1,
                    ComboIndexWithOffsets = 1,
                    ClassicSliderBehaviour = classic,
                };
                s.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { CircleSize = 4 });
                return slider = new DrawableSlider(s);
            });
            AddUntilStep("slider loaded", () => slider.IsLoaded);
            AddStep("remember the combo colour", () => comboColour = slider.AccentColour.Value);
        }

        private void load(SkinRetouches retouches, System.Func<DrawableHitObject> create, bool variants = false) => AddStep("load", () =>
        {
            Skin skin = variants ? new VariantSkin(this) : new DefaultLegacySkin(this);
            skin.Retouches = new SkinRetouchResolver(retouches, retouchStorage, host.Renderer, Audio);
            createdSkins.Add(skin);

            var ruleset = new OsuRuleset();
            var beatmap = CreateWorkingBeatmap(ruleset.RulesetInfo).GetPlayableBeatmap(ruleset.RulesetInfo);
            ISkin provider = ruleset.CreateSkinTransformer(skin, beatmap) ?? skin;

            Child = new DependencyProvidingContainer
            {
                RelativeSizeAxes = Axes.Both,
                CachedDependencies = new (System.Type, object)[] { (typeof(OsuRulesetConfigManager), rulesetConfig) },
                Child = new SkinProvidingContainer(provider)
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = content = new Container { RelativeSizeAxes = Axes.Both, Child = create() },
                },
            };
        });

        /// <summary>The default legacy skin with <c>hitcircle1</c> to <c>hitcircle3</c>, told apart by their widths (10, 20, 30).</summary>
        private class VariantSkin : DefaultLegacySkin
        {
            private readonly Texture[] variants;

            public VariantSkin(IStorageResourceProvider resources)
                : base(resources)
            {
                variants = Enumerable.Range(1, 3).Select(i => resources.Renderer.CreateTexture(i * 10, i * 10)).ToArray();
            }

            public override Texture? GetTexture(string componentName, WrapMode wrapModeS, WrapMode wrapModeT)
            {
                for (int i = 0; i < variants.Length; i++)
                {
                    if (componentName == $"hitcircle{i + 1}")
                        return variants[i];
                }

                return base.GetTexture(componentName, wrapModeS, wrapModeT);
            }
        }

        private partial class TestSpinner : DrawableSpinner
        {
            public RitsuColour? Colour(HitResult result) => GetJudgementColour(result);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            foreach (var skin in createdSkins)
                skin.Dispose();

            retouchStorage?.Dispose();
        }

        public IRenderer Renderer => host.Renderer;
        public AudioManager AudioManager => Audio;
        public IResourceStore<byte[]> Files => null!;
        public new IResourceStore<byte[]> Resources => base.Resources;
        public IResourceStore<TextureUpload> CreateTextureLoaderStore(IResourceStore<byte[]> underlyingStore) => host.CreateTextureLoaderStore(underlyingStore);
        RealmAccess IStorageResourceProvider.RealmAccess => null!;
    }
}
