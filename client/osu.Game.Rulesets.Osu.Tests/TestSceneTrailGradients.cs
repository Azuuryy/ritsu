// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.IO;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Rulesets.Osu.UI.Cursor;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Visual;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public partial class TestSceneTrailGradients : OsuManualInputManagerTestScene, IStorageResourceProvider
    {
        private static readonly RitsuColour gradient = RitsuColour.Gradient(RitsuGradientType.AlongObject, 0, new[] { Color4.Red, Color4.Blue });

        [Resolved]
        private GameHost host { get; set; } = null!;

        private OsuRulesetConfigManager rulesetConfig = null!;
        private TemporaryNativeStorage retouchStorage = null!;
        private readonly List<Skin> createdSkins = new List<Skin>();
        private OsuCursorContainer cursorContainer = null!;

        protected override Ruleset CreateRuleset() => new OsuRuleset();

        [BackgroundDependencyLoader]
        private void load()
        {
            retouchStorage = new TemporaryNativeStorage("ritsu-trail-gradients");
            rulesetConfig = (OsuRulesetConfigManager)RulesetConfigs.GetConfigFor(new OsuRuleset())!;
        }

        [Test]
        public void PartColourRunsHeadToTail() => assertPartColours(11, 10.5f, 10);

        [Test]
        public void TrailGradientSpansItsLength()
        {
            loadCursor(false, new SkinRetouches { CursorTrailColour = gradient, CursorTrailLength = 3 });

            AddAssert("fade duration tripled", () => trail.EffectiveFadeDuration, () => Is.EqualTo(900));
            AddStep("sample colours across the tripled fade duration", () =>
            {
                double duration = trail.EffectiveFadeDuration;
                assertPartColours((float)(9900 / duration), (float)(9450 / duration), (float)(9000 / duration));
            });
        }

        [Test]
        public void SaturatedTrailEndsOnTheLastStop()
        {
            const float fade_clock = 10;

            // Every slot live: the oldest part still shown has half its life left, and it takes the last stop.
            var parts = new CursorTrail.TrailPart[CursorTrail.MAX_SPRITES];
            for (int i = 0; i < parts.Length; i++)
                parts[i] = new CursorTrail.TrailPart { Time = fade_clock + 0.5f + 0.5f * i / (parts.Length - 1) };

            float oldest = CursorTrail.OldestRemaining(parts, fade_clock);
            Assert.That(oldest, Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(CursorTrail.PartColour(gradient, fade_clock + 1, fade_clock, oldest), Is.EqualTo(Color4.Red));
            Assert.That(CursorTrail.PartColour(gradient, fade_clock + 0.5f, fade_clock, oldest), Is.EqualTo(Color4.Blue));
            Assert.That(CursorTrail.PartColour(gradient, fade_clock + 0.75f, fade_clock, oldest), Is.EqualTo(new Color4(0.5f, 0, 0.5f, 1)));

            // A free slot: the trail is not cut, and its parts keep the colour of their age.
            parts[0].InvalidationID = -1;
            Assert.That(CursorTrail.OldestRemaining(parts, fade_clock), Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TrailTakesTheGradient(bool legacy)
        {
            loadCursor(legacy, new SkinRetouches { CursorTrailColour = gradient });

            AddAssert("trail colour is white", () => trail.Colour, () => Is.EqualTo((ColourInfo)Color4.White));
            AddAssert("trail takes the gradient", () => gradient.Equals(trail.Gradient));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FixedTrailColourUnchanged(bool legacy)
        {
            loadCursor(legacy, new SkinRetouches { CursorTrailColour = RitsuColour.Fixed(Color4.Red) });

            AddAssert("trail keeps the fixed colour", () => trail.Colour, () => Is.EqualTo((ColourInfo)Color4.Red));
            AddAssert("trail has no gradient", () => trail.Gradient, () => Is.Null);
        }

        private static void assertPartColours(float headTime, float midpointTime, float fadeClock)
        {
            Assert.That(CursorTrail.PartColour(gradient, headTime, fadeClock), Is.EqualTo(Color4.Red));
            Assert.That(CursorTrail.PartColour(gradient, fadeClock, fadeClock), Is.EqualTo(Color4.Blue));
            Assert.That(CursorTrail.PartColour(gradient, midpointTime, fadeClock), Is.EqualTo(new Color4(0.5f, 0, 0.5f, 1)));
        }

        private CursorTrail trail => (CursorTrail)cursorContainer.ChildrenOfType<SkinnableDrawable>().Single(s => s.Drawable is CursorTrail).Drawable;

        private void loadCursor(bool legacy, SkinRetouches retouches) => AddStep($"load {(legacy ? "legacy" : "argon")} cursor", () =>
        {
            Skin skin = legacy ? new DefaultLegacySkin(this) : new ArgonSkin(this);
            skin.Retouches = new SkinRetouchResolver(retouches, retouchStorage, host.Renderer, Audio);
            createdSkins.Add(skin);

            var ruleset = new OsuRuleset();
            var beatmap = CreateWorkingBeatmap(ruleset.RulesetInfo).GetPlayableBeatmap(ruleset.RulesetInfo);
            ISkin provider = ruleset.CreateSkinTransformer(skin, beatmap) ?? skin;

            Child = new OsuInputManager(ruleset.RulesetInfo)
            {
                RelativeSizeAxes = Axes.Both,
                Child = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (System.Type, object)[] { (typeof(OsuRulesetConfigManager), rulesetConfig) },
                    Child = new SkinProvidingContainer(provider)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = cursorContainer = new OsuCursorContainer(),
                    },
                },
            };
        });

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
