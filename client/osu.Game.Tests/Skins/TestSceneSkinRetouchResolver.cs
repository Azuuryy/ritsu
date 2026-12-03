// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using Moq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio.Sample;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.Testing;
using osu.Game.Audio;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Resources;
using osu.Game.Tests.Visual;
using osuTK.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.Skins
{
    [HeadlessTest]
    public partial class TestSceneSkinRetouchResolver : OsuTestScene
    {
        [Resolved]
        private IRenderer renderer { get; set; } = null!;

        private TemporaryNativeStorage? storage;
        private SkinRetouchResolver? resolver;

        private SkinRetouchResolver current => resolver!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create storage", () =>
            {
                cleanUp();
                storage = new TemporaryNativeStorage($"skin-retouch-resolver-{Guid.NewGuid()}");
            });
        }

        [TearDownSteps]
        public void TearDownSteps()
        {
            AddStep("clean up", cleanUp);
        }

        [Test]
        public void ComboColourByIndexWraps()
        {
            createResolver(() => new SkinRetouches { ComboColours = new List<string> { "#FF0000FF", "#00FF00FF" } });

            AddAssert("index 3 gives second colour", () =>
            {
                Assert.That(current.TryGetConfig<SkinComboColourLookup, Color4>(new SkinComboColourLookup(3, new Mock<IHasComboInformation>().Object), out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo(new Color4(0, 255, 0, 255)));
        }

        [Test]
        public void ComboColoursSkipInvalidEntries()
        {
            createResolver(() => new SkinRetouches { ComboColours = new List<string> { "#FF0000FF", null!, "nope" } });

            AddAssert("one valid colour", () =>
            {
                Assert.That(current.TryGetConfig<GlobalSkinColours, IReadOnlyList<Color4>>(GlobalSkinColours.ComboColours, out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo(new[] { new Color4(255, 0, 0, 255) }));
        }

        [Test]
        public void SliderBorderAnsweredByName()
        {
            createResolver(() => new SkinRetouches { SliderBorder = "#336699" });

            AddAssert("slider border retouched", () =>
            {
                Assert.That(current.TryGetConfig<SkinCustomColourLookup, Color4>(new SkinCustomColourLookup(TestColour.SliderBorder), out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo(new Color4(0x33, 0x66, 0x99, 0xFF)));
        }

        [Test]
        public void CursorScaleSettingAnswered()
        {
            createResolver(() => new SkinRetouches { CursorScale = 1.5f });

            AddAssert("cursor scale answered", () =>
            {
                Assert.That(current.TryGetConfig<RitsuSkinSetting, float>(RitsuSkinSetting.CursorScale, out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo(1.5f));

            AddAssert("wrong value type not answered", () => current.TryGetConfig<RitsuSkinSetting, bool>(RitsuSkinSetting.CursorScale, out _), () => Is.False);
        }

        [Test]
        public void UnsetLookupNotAnswered()
        {
            createResolver(() => new SkinRetouches());

            AddAssert("no config answered", () =>
            {
                bool any = current.TryGetConfig<GlobalSkinColours, IReadOnlyList<Color4>>(GlobalSkinColours.ComboColours, out _)
                           || current.TryGetConfig<SkinComboColourLookup, Color4>(new SkinComboColourLookup(0, new Mock<IHasComboInformation>().Object), out _)
                           || current.TryGetConfig<SkinCustomColourLookup, Color4>(new SkinCustomColourLookup(TestColour.SliderBorder), out _);

                foreach (var setting in Enum.GetValues<RitsuSkinSetting>())
                {
                    any |= current.TryGetConfig<RitsuSkinSetting, Color4>(setting, out _)
                           || current.TryGetConfig<RitsuSkinSetting, float>(setting, out _)
                           || current.TryGetConfig<RitsuSkinSetting, bool>(setting, out _);
                }

                return any;
            }, () => Is.False);

            AddAssert("no texture answered", () =>
                current.TryGetTexture("approachcircle", default, default, out _)
                || current.TryGetTexture("lighting", default, default, out _)
                || current.TryGetTexture("followpoint", default, default, out _)
                || current.TryGetTexture("hitcircle", default, default, out _), () => Is.False);

            AddAssert("no sample answered", () =>
                current.TryGetSample(new HitSampleInfo(HitSampleInfo.HIT_NORMAL, HitSampleInfo.BANK_NORMAL), out _)
                || current.TryGetSample(new SampleInfo("Gameplay/combobreak"), out _), () => Is.False);
        }

        [Test]
        public void HiddenFollowPointsAnswerTransparent()
        {
            createResolver(() => new SkinRetouches { ShowFollowPoints = false });

            AddAssert("followpoint is 1 wide", () => textureWidth("followpoint"), () => Is.EqualTo(1));
            AddAssert("followpoint-3 is 1 wide", () => textureWidth("followpoint-3"), () => Is.EqualTo(1));
            AddAssert("hitcircle not answered", () => current.TryGetTexture("hitcircle", default, default, out _), () => Is.False);
        }

        [Test]
        public void HiddenWinsOverImportedImage()
        {
            createResolver(() =>
            {
                writePng("images/approachcircle.png", 128);
                return new SkinRetouches
                {
                    ShowApproachCircles = false,
                    Images = { ["approachcircle"] = "images/approachcircle.png" },
                };
            });

            AddAssert("approachcircle is 1 wide", () => textureWidth("approachcircle"), () => Is.EqualTo(1));
        }

        [Test]
        public void ImportedImageLoaded()
        {
            createResolver(() =>
            {
                writePng("images/hitcircle.png", 128);
                return new SkinRetouches { Images = { ["hitcircle"] = "images/hitcircle.png" } };
            });

            // Texture.Width is the pixel width; DisplayWidth is Width / ScaleAdjust.
            AddAssert("hitcircle is 128 wide", () => textureWidth("hitcircle"), () => Is.EqualTo(128));
            AddAssert("hitcircle scale adjust is 1", () => texture("hitcircle").ScaleAdjust, () => Is.EqualTo(1));
            AddAssert("@2x request stripped", () => textureWidth("hitcircle@2x"), () => Is.EqualTo(128));

            createResolver(() =>
            {
                writePng("images/hitcircle@2x.png", 128);
                return new SkinRetouches { Images = { ["hitcircle"] = "images/hitcircle@2x.png" } };
            });

            AddAssert("@2x file is 128 wide", () => textureWidth("hitcircle"), () => Is.EqualTo(128));
            AddAssert("@2x file scale adjust is 2", () => texture("hitcircle").ScaleAdjust, () => Is.EqualTo(2));
            AddAssert("@2x file display width is 64", () => texture("hitcircle").DisplayWidth, () => Is.EqualTo(64));
        }

        [Test]
        public void MissingImportedFileFallsBack()
        {
            createResolver(() => new SkinRetouches
            {
                Images = { ["hitcircle"] = "images/hitcircle.png" },
                Samples = { ["normal-hitnormal"] = "samples/normal-hitnormal.wav" },
            });

            AddAssert("missing image not answered", () => current.TryGetTexture("hitcircle", default, default, out _), () => Is.False);
            AddAssert("missing image still not answered", () => current.TryGetTexture("hitcircle", default, default, out _), () => Is.False);
            AddAssert("missing sample not answered", () => current.TryGetSample(new HitSampleInfo(HitSampleInfo.HIT_NORMAL, HitSampleInfo.BANK_NORMAL), out _), () => Is.False);
        }

        [Test]
        public void NumberedHitsoundUsesBaseRetouch()
        {
            createResolver(() =>
            {
                writeSample("samples/soft-hitclap.wav");
                return new SkinRetouches { Samples = { ["soft-hitclap"] = "samples/soft-hitclap.wav" } };
            });

            AddAssert("soft-hitclap2 answered", () => sample(new HitSampleInfo(HitSampleInfo.HIT_CLAP, HitSampleInfo.BANK_SOFT, suffix: "2")), () => Is.Not.Null);
        }

        [Test]
        public void SpinnerSpinPlainKey()
        {
            createResolver(() =>
            {
                writeSample("samples/spinnerspin.wav");
                return new SkinRetouches { Samples = { ["spinnerspin"] = "samples/spinnerspin.wav" } };
            });

            AddAssert("soft spinnerspin answered", () => sample(new HitSampleInfo("spinnerspin", HitSampleInfo.BANK_SOFT)), () => Is.Not.Null);
        }

        private void createResolver(Func<SkinRetouches> createRetouches) => AddStep("create resolver", () =>
        {
            resolver?.Dispose();
            resolver = new SkinRetouchResolver(createRetouches(), storage!, renderer, Audio);
        });

        private Texture texture(string name)
        {
            Assert.That(current.TryGetTexture(name, default, default, out var result), Is.True);
            return result!;
        }

        private int textureWidth(string name) => texture(name).Width;

        private ISample? sample(ISampleInfo info)
        {
            Assert.That(current.TryGetSample(info, out var result), Is.True);
            return result;
        }

        private void writePng(string path, int size)
        {
            using var image = new Image<Rgba32>(size, size, new Rgba32(255, 255, 255, 255));
            using var stream = storage!.CreateFileSafely(path);
            image.SaveAsPng(stream);
        }

        private void writeSample(string path)
        {
            using var source = TestResources.OpenResource("Samples/hitsound-no-delay.wav");
            using var target = storage!.CreateFileSafely(path);
            source.CopyTo(target);
        }

        private void cleanUp()
        {
            resolver?.Dispose();
            resolver = null;
            storage?.Dispose();
            storage = null;
        }

        private enum TestColour
        {
            SliderBorder,
        }
    }
}
