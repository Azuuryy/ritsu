// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.Linq;
using Moq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Testing;
using osu.Game.Audio;
using osu.Game.Database;
using osu.Game.IO;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Beatmaps;
using osu.Game.Tests.Resources;
using osu.Game.Tests.Visual;
using osuTK.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.Skins
{
    [HeadlessTest]
    public partial class TestSceneSkinRetouchLookups : OsuTestScene
    {
        private static readonly SkinComboColourLookup combo_lookup = new SkinComboColourLookup(0, Mock.Of<IHasComboInformation>());

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private IRenderer renderer { get; set; } = null!;

        private TemporaryNativeStorage? storage;
        private Skin? skin;
        private LegacyBeatmapSkin? beatmapSkin;
        private Action? onSourceChanged;

        [SetUpSteps]
        public void SetUpSteps() => AddStep("create temporary retouch storage", () =>
        {
            storage = new TemporaryNativeStorage($"skin-retouch-lookups-{Guid.NewGuid()}");
        });

        [TearDownSteps]
        public void TearDownSteps() => AddStep("clean up", () =>
        {
            if (onSourceChanged != null)
                skins.SourceChanged -= onSourceChanged;

            onSourceChanged = null;
            skin?.Dispose();
            skin = null;
            beatmapSkin?.Dispose();
            beatmapSkin = null;
            storage?.Dispose();
            storage = null;
        });

        [Test]
        public void LegacySkinAnswersRetouchedComboColour()
        {
            AddStep("create retouched legacy skin", () =>
            {
                skin = new TestSceneSkinConfigurationLookup.UserSkinSource
                {
                    Configuration = { CustomComboColours = new List<Color4> { Color4.Blue } },
                    Retouches = createResolver(redRetouches()),
                };
            });

            AddAssert("retouched colour is returned", () => comboColour(skin!), () => Is.EqualTo(Color4.Red));

            AddStep("detach retouches", () =>
            {
                skin!.Retouches!.Dispose();
                skin.Retouches = null;
            });

            AddAssert("skin colour is returned", () => comboColour(skin!), () => Is.EqualTo(Color4.Blue));
        }

        [Test]
        public void ArgonAnswersRetouchedSample()
        {
            const string path = "samples/imported-hitnormal.wav";

            AddStep("create Argon with an imported hitsound", () =>
            {
                using var source = TestResources.OpenResource("Samples/hitsound-no-delay.wav");
                using (var target = storage!.CreateFileSafely(path))
                    source.CopyTo(target);

                skin = new ArgonSkin(skins)
                {
                    Retouches = createResolver(new SkinRetouches { Samples = { ["normal-hitnormal"] = path } }),
                };
            });

            AddAssert("Argon returns the imported hitsound", () =>
                skin!.GetSample(new HitSampleInfo(HitSampleInfo.HIT_NORMAL, HitSampleInfo.BANK_NORMAL))?.Name, () => Is.EqualTo(path));
        }

        [Test]
        public void LegacyImportedTextureKeepsScale()
        {
            const string path = "images/hitcircle@2x.png";

            AddStep("create legacy skin with an imported high resolution hit circle", () =>
            {
                using var image = new Image<Rgba32>(128, 128);
                using (var stream = storage!.CreateFileSafely(path))
                    image.SaveAsPng(stream);

                skin = new TestSceneSkinConfigurationLookup.UserSkinSource
                {
                    Retouches = createResolver(new SkinRetouches { Images = { ["hitcircle"] = path } }),
                };
            });

            AddAssert("imported texture retains its scale", () => skin!.GetTexture("hitcircle")?.ScaleAdjust, () => Is.EqualTo(2f));
        }

        [Test]
        public void BeatmapColoursKeepPriority()
        {
            BeatmapSkinProvidingContainer provider = null!;

            AddStep("create user and beatmap skin providers", () =>
            {
                skin = new TestSceneSkinConfigurationLookup.UserSkinSource { Retouches = createResolver(redRetouches()) };
                beatmapSkin = new LegacyBeatmapSkin(new TestBeatmap(new OsuRuleset().RulesetInfo).BeatmapInfo, null)
                {
                    Configuration = { CustomComboColours = new List<Color4> { Color4.Blue } },
                };

                Add(new SkinProvidingContainer(skin).WithChild(provider = new BeatmapSkinProvidingContainer(beatmapSkin)));
                provider.BeatmapColours.Value = true;
            });

            AddAssert("beatmap colour wins", () => comboColour(provider), () => Is.EqualTo(Color4.Blue));
            AddStep("disable beatmap colours", () => provider.BeatmapColours.Value = false);
            AddAssert("retouched user colour wins", () => comboColour(provider), () => Is.EqualTo(Color4.Red));
        }

        [Test]
        public void SaveRebuildsCurrentSkin()
        {
            var info = ArgonSkin.CreateInfo().ToLiveUnmanaged();
            Skin original = null!;
            Skin rebuilt = null!;
            int sourceChanges = 0;

            AddStep("select Argon and save retouches", () =>
            {
                skins.CurrentSkinInfo.Value = info;
                original = skins.CurrentSkin.Value;
                skins.SourceChanged += onSourceChanged = () => sourceChanges++;
                skins.RetouchStore.Save(info.ID, redRetouches());
            });

            AddUntilStep("current skin is rebuilt", () => skins.CurrentSkin.Value != original);
            AddAssert("rebuilt skin has the saved retouches", () => skins.CurrentSkin.Value.Retouches?.Retouches.ComboColours?.Select(colour => colour.Rest.ToHex()),
                () => Is.EqualTo(new[] { "#FF0000" }));
            AddAssert("source change fired", () => sourceChanges, () => Is.EqualTo(1));

            AddStep("save retouches for another skin", () =>
            {
                rebuilt = skins.CurrentSkin.Value;
                skins.RetouchStore.Save(Guid.NewGuid(), redRetouches());
            });

            AddAssert("current skin did not change", () => skins.CurrentSkin.Value, () => Is.SameAs(rebuilt));
            AddAssert("no additional source change fired", () => sourceChanges, () => Is.EqualTo(1));
        }

        [Test]
        public void FallbackInstancesStayUnretouched()
        {
            var triangles = TrianglesSkin.CreateInfo().ToLiveUnmanaged();
            Skin fallback = null!;

            AddStep("save Triangles retouches while Argon is selected", () =>
            {
                skins.CurrentSkinInfo.Value = ArgonSkin.CreateInfo().ToLiveUnmanaged();
                fallback = skins.AllSources.OfType<TrianglesSkin>().Single();
                skins.RetouchStore.Save(triangles.ID, redRetouches());
            });

            AddStep("select the retouched Triangles skin", () => skins.CurrentSkinInfo.Value = triangles);
            AddAssert("current Triangles is a retouched instance", () => skins.CurrentSkin.Value.Retouches, () => Is.Not.Null);
            AddAssert("fallback Triangles is still shared", () => skins.AllSources.OfType<TrianglesSkin>().Last(), () => Is.SameAs(fallback));
            AddAssert("shared fallback has no retouches", () => fallback.Retouches, () => Is.Null);
        }

        [Test]
        public void SkinFilesUntouched()
        {
            Live<SkinInfo> imported = null!;
            (string Filename, string Hash)[] files = null!;

            AddStep("import a user skin and record its files", () =>
            {
                const string archive = "ogg-skin.osk";
                imported = skins.Import(new ImportTask(TestResources.OpenResource($"Archives/{archive}"), archive)).GetResultSafely();
                files = snapshotFiles(imported);
                Assert.That(files, Is.Not.Empty);
            });

            AddStep("save retouches for the imported skin", () => skins.RetouchStore.Save(imported.ID, redRetouches()));
            AddAssert("realm filenames and hashes are unchanged", () => snapshotFiles(imported), () => Is.EqualTo(files));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HealthBarFillTakesTheRetouchColour(bool newStyle)
        {
            LegacyHealthDisplay display = null!;

            AddStep("load a legacy health bar", () => display = loadHud(new SkinRetouches
            {
                Images = healthBarImages(newStyle),
                HealthBarColour = "#FF0000",
            }, new LegacyHealthDisplay()));

            AddUntilStep("health bar is loaded", () => display.IsLoaded);
            AddAssert("fill is red", () => fillSprite(display).Colour, () => Is.EqualTo((ColourInfo)Color4.Red));

            AddStep("load it without the retouch", () => display = loadHud(new SkinRetouches { Images = healthBarImages(newStyle) }, new LegacyHealthDisplay()));
            AddUntilStep("health bar is loaded", () => display.IsLoaded);
            AddAssert("fill keeps its colour", () => fillSprite(display).Colour, () => Is.EqualTo((ColourInfo)Color4.White));
        }

        [Test]
        public void ScoreAndComboFontsTakeTheirRetouchColours()
        {
            Container hud = null!;

            AddStep("load legacy score and combo counters", () => hud = loadHud(new SkinRetouches
            {
                ScoreFontColour = "#FF0000",
                ComboFontColour = "#0000FF",
            }, new Container { Children = new Drawable[] { new LegacyScoreCounter(), new LegacyDefaultComboCounter() } }));

            AddUntilStep("counters are loaded", () => hud.IsLoaded);
            AddAssert("score text is red", () => hud.ChildrenOfType<LegacyScoreCounter>().Single().ChildrenOfType<LegacySpriteText>().Select(t => t.Colour),
                () => Is.All.EqualTo((ColourInfo)Color4.Red));
            AddAssert("combo text is blue", () => hud.ChildrenOfType<LegacyDefaultComboCounter>().Single().ChildrenOfType<LegacySpriteText>().Select(t => t.Colour),
                () => Is.All.EqualTo((ColourInfo)Color4.Blue));

            AddStep("load them without the retouch", () => hud = loadHud(new SkinRetouches(),
                new Container { Children = new Drawable[] { new LegacyScoreCounter(), new LegacyDefaultComboCounter() } }));
            AddUntilStep("counters are loaded", () => hud.IsLoaded);
            AddAssert("texts keep their colour", () => hud.ChildrenOfType<LegacySpriteText>().Select(t => t.Colour), () => Is.All.EqualTo((ColourInfo)Color4.White));
        }

        private T loadHud<T>(SkinRetouches retouches, T content)
            where T : Drawable
        {
            Clear();
            skin?.Dispose();
            skin = new TestSceneSkinConfigurationLookup.UserSkinSource { Retouches = createResolver(retouches) };

            var ruleset = new OsuRuleset();
            var scoreProcessor = new ScoreProcessor(ruleset);
            scoreProcessor.ApplyBeatmap(new TestBeatmap(ruleset.RulesetInfo));

            Child = new DependencyProvidingContainer
            {
                RelativeSizeAxes = Axes.Both,
                CachedDependencies = new (Type, object)[]
                {
                    (typeof(ScoreProcessor), scoreProcessor),
                    (typeof(HealthProcessor), new DrainingHealthProcessor(0)),
                },
                Child = new SkinProvidingContainer(skin) { RelativeSizeAxes = Axes.Both, Child = content },
            };

            return content;
        }

        private Dictionary<string, string> healthBarImages(bool newStyle)
        {
            var images = new Dictionary<string, string>
            {
                ["scorebar-bg"] = writeImage("images/scorebar-bg.png", 64, 16),
                ["scorebar-colour"] = writeImage("images/scorebar-colour.png", 60, 8),
            };

            if (newStyle)
                images["scorebar-marker"] = writeImage("images/scorebar-marker.png", 8, 8);

            return images;
        }

        private string writeImage(string path, int width, int height)
        {
            using var image = new Image<Rgba32>(width, height);
            using (var stream = storage!.CreateFileSafely(path))
                image.SaveAsPng(stream);
            return path;
        }

        private static Sprite fillSprite(LegacyHealthDisplay display) =>
            display.ChildrenOfType<LegacyHealthDisplay.LegacyFill>().Single().ChildrenOfType<Sprite>().Single();

        private SkinRetouchResolver createResolver(SkinRetouches retouches) => new SkinRetouchResolver(retouches, storage!, renderer, Audio);

        private static SkinRetouches redRetouches() => new SkinRetouches { ComboColours = new() { "#FF0000" } };

        private static Color4? comboColour(ISkin source) => source.GetConfig<SkinComboColourLookup, Color4>(combo_lookup)?.Value;

        private static (string Filename, string Hash)[] snapshotFiles(Live<SkinInfo> info) =>
            info.PerformRead(s => s.Files.Select(f => (f.Filename, f.File.Hash)).OrderBy(f => f.Filename, StringComparer.Ordinal).ToArray());
    }
}
