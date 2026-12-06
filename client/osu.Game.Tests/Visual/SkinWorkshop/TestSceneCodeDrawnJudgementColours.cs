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
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Database;
using osu.Game.Graphics.Sprites;
using osu.Game.IO;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.Osu.Skinning.Argon;
using osu.Game.Rulesets.Osu.Skinning.Default;
using osu.Game.Rulesets.Scoring;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneCodeDrawnJudgementColours : OsuTestScene, IStorageResourceProvider
    {
        private static readonly Color4 blue = Color4Extensions.FromHex("#66CCFF");
        private static readonly RitsuColour great = RitsuColour.Fixed(blue);
        private static readonly RitsuColour linear = RitsuColour.Gradient(RitsuGradientType.Linear, 45, new[] { Color4.Yellow, Color4.Magenta });
        private static readonly MethodInfo apply_result = typeof(DrawableHitObject).GetMethod("ApplyResult", BindingFlags.NonPublic | BindingFlags.Instance, new[] { typeof(HitResult) })!;

        [Resolved]
        private GameHost host { get; set; } = null!;

        private OsuRulesetConfigManager rulesetConfig = null!;
        private TemporaryNativeStorage retouchStorage = null!;
        private readonly List<Skin> createdSkins = new List<Skin>();
        private DrawableHitCircle circle = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            retouchStorage = new TemporaryNativeStorage("ritsu-code-drawn-judgement-colours");
            rulesetConfig = (OsuRulesetConfigManager)RulesetConfigs.GetConfigFor(new OsuRuleset())!;
        }

        [TestCase(true, TestName = "NumberTakesTheJudgementColour(Argon)")]
        [TestCase(false, TestName = "NumberTakesTheJudgementColour(Triangles)")]
        public void NumberTakesTheJudgementColour(bool argon)
        {
            loadCircle(argon, great);
            judgeGreat();

            AddAssert("number in the 300 colour", () => number(argon).Colour, () => Is.EqualTo((ColourInfo)blue));
        }

        [TestCase(true, TestName = "NumberTakesAGradientsFirstStop(Argon)")]
        [TestCase(false, TestName = "NumberTakesAGradientsFirstStop(Triangles)")]
        public void NumberTakesAGradientsFirstStop(bool argon)
        {
            loadCircle(argon, linear);
            judgeGreat();

            AddAssert("combo gradient is the 300 gradient", () => linear.Equals(circle.ComboGradient.Value));
            AddAssert("number in the gradient's first stop", () => number(argon).Colour, () => Is.EqualTo((ColourInfo)Color4.Yellow));
        }

        [TestCase(true, TestName = "RevertedNumberIsWhite(Argon)")]
        [TestCase(false, TestName = "RevertedNumberIsWhite(Triangles)")]
        public void RevertedNumberIsWhite(bool argon)
        {
            loadCircle(argon, great);
            judgeGreat();
            AddAssert("number in the 300 colour before revert", () => number(argon).Colour, () => Is.EqualTo((ColourInfo)blue));

            AddStep("revert the result", () =>
            {
                circle.Entry!.OnRevertResult();
                circle.Entry.Result!.Reset();
            });

            AddAssert("number white again", () => number(argon).Colour, () => Is.EqualTo((ColourInfo)Color4.White));
        }

        private Drawable number(bool argon) => argon
            ? circle.ChildrenOfType<ArgonMainCirclePiece>().Single().ChildrenOfType<OsuSpriteText>().Single()
            : circle.ChildrenOfType<MainCirclePiece>().Single().ChildrenOfType<NumberPiece>().Single();

        private void judgeGreat() => AddStep("judge Great", () => apply_result.Invoke(circle, new object[] { HitResult.Great }));

        private void loadCircle(bool argon, RitsuColour judgementColour)
        {
            AddStep("load circle", () =>
            {
                Skin skin = argon ? new ArgonSkin(this) : new TrianglesSkin(this);
                skin.Retouches = new SkinRetouchResolver(new SkinRetouches { Judgement300Colour = judgementColour }, retouchStorage, host.Renderer, Audio);
                createdSkins.Add(skin);

                var ruleset = new OsuRuleset();
                var beatmap = CreateWorkingBeatmap(ruleset.RulesetInfo).GetPlayableBeatmap(ruleset.RulesetInfo);
                ISkin provider = ruleset.CreateSkinTransformer(skin, beatmap) ?? skin;

                var hitCircle = new HitCircle { StartTime = Time.Current + 10000, Position = new Vector2(256, 192), ComboIndex = 1, ComboIndexWithOffsets = 1 };
                hitCircle.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { CircleSize = 4 });

                Child = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (System.Type, object)[] { (typeof(OsuRulesetConfigManager), rulesetConfig) },
                    Child = new SkinProvidingContainer(provider)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = circle = new DrawableHitCircle(hitCircle),
                    },
                };
            });

            AddUntilStep("circle loaded", () => circle.IsLoaded);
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
