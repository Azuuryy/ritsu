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
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.Osu.Skinning;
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

        // Ritsu: access the built-in Legacy textures for the real animation lookup.
        [Resolved]
        private SkinManager skins { get; set; } = null!;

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
            createResolver(() => new SkinRetouches { ComboColours = new() { "#FF0000FF", "#00FF00FF" } });

            AddAssert("index 3 gives second colour", () =>
            {
                Assert.That(current.TryGetConfig<SkinComboColourLookup, Color4>(new SkinComboColourLookup(3, new Mock<IHasComboInformation>().Object), out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo(new Color4(0, 255, 0, 255)));
        }

        [Test]
        public void ComboColoursSkipInvalidEntries()
        {
            createResolver(() => new SkinRetouches { ComboColours = new() { "#FF0000FF", null! } });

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
        public void RitsuLookupGivesTheWholeColour()
        {
            var tint = RitsuColour.Dynamic(RitsuColourSource.Accuracy, 0.9, new[] { Color4.Red, Color4.Blue });
            createResolver(() => new SkinRetouches { CursorTint = tint });

            AddAssert("whole colour answered", () =>
            {
                Assert.That(current.TryGetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(RitsuColourElement.CursorTint), out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo(tint));

            AddAssert("colour lookup gives the first stop", () =>
            {
                Assert.That(current.TryGetConfig<RitsuSkinSetting, Color4>(RitsuSkinSetting.CursorTint, out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo(Color4.Red));

            AddAssert("unset element not answered", () => current.TryGetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(RitsuColourElement.SliderBall), out _),
                () => Is.False);
        }

        [Test]
        public void ExactFixedColourUsesTwoStopRecolourGradient()
        {
            createResolver(() => new SkinRetouches { CursorTint = "#336699", ExactColours = new() { "CursorTint" } });
            AddAssert("fixed exact colour becomes repeated linear stops", () =>
            {
                Assert.That(current.TryGetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(RitsuColourElement.CursorTint), out var value), Is.True);
                Assert.That(value!.Value.Kind, Is.EqualTo(RitsuColourKind.Gradient));
                Assert.That(value.Value.Type, Is.EqualTo(RitsuGradientType.Linear));
                Assert.That(value.Value.Stops, Is.EqualTo(new[] { new Color4(0x33, 0x66, 0x99, 0xff), new Color4(0x33, 0x66, 0x99, 0xff) }));
                Assert.That(current.TryGetConfig<RitsuSkinSetting, Color4>(RitsuSkinSetting.CursorTint, out var firstStop), Is.True);
                Assert.That(firstStop!.Value, Is.EqualTo(new Color4(0x33, 0x66, 0x99, 0xff)));
                return value.Value.Recolour;
            }, () => Is.True);
        }

        [Test]
        public void ExactIsIgnoredForElementsThatCannotRecolour()
        {
            var trail = new Color4(0x33, 0x66, 0x99, 0xff);
            createResolver(() => new SkinRetouches { CursorTrailColour = "#336699", ExactColours = new() { "CursorTrail" } });
            AddAssert("trail stays a plain fixed colour", () =>
            {
                Assert.That(current.TryGetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(RitsuColourElement.CursorTrail), out var value), Is.True);
                Assert.That(value!.Value.Kind, Is.EqualTo(RitsuColourKind.Fixed));
                Assert.That(value.Value.Recolour, Is.False);
                return value.Value.Rest;
            }, () => Is.EqualTo(trail));
        }

        [Test]
        public void ExactGradientPreservesItsStopsAndEnablesRecolour()
        {
            var original = RitsuColour.Gradient(RitsuGradientType.Radial, 0, new[] { Color4.Red, Color4.Blue });
            createResolver(() => new SkinRetouches { ApproachCircleColour = original, ExactColours = new() { "ApproachCircle" } });
            AddAssert("gradient preserved with recolour", () =>
            {
                Assert.That(current.TryGetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(RitsuColourElement.ApproachCircle), out var value), Is.True);
                Assert.That(value!.Value, Is.EqualTo(original.WithRecolour(true)));
                return value.Value.Recolour;
            }, () => Is.True);
        }

        [Test]
        public void ExactDoesNotAlterDynamicOrUnselectedColour()
        {
            var dynamic = RitsuColour.Dynamic(RitsuColourSource.Accuracy, 0.9, new[] { Color4.Red, Color4.Blue });
            createResolver(() => new SkinRetouches { CursorTint = dynamic, CursorPressedColour = "#336699", ExactColours = new() { "CursorTint" } });
            AddAssert("dynamic remains unchanged", () =>
            {
                Assert.That(current.TryGetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(RitsuColourElement.CursorTint), out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo(dynamic));
            AddAssert("unselected colour remains unchanged", () =>
            {
                Assert.That(current.TryGetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(RitsuColourElement.CursorPressed), out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo(RitsuColour.Fixed(new Color4(0x33, 0x66, 0x99, 0xff))));
        }

        [Test]
        public void ComboLookupWrapsLikeTheColourList()
        {
            createResolver(() => new SkinRetouches { ComboColours = new() { "#FF0000", "#00FF00", "#0000FF" } });

            AddAssert("index 4 gives the second colour", () =>
            {
                Assert.That(current.TryGetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(RitsuColourElement.Combo, 4), out var value), Is.True);
                return value!.Value.Rest;
            }, () => Is.EqualTo(new Color4(0, 255, 0, 255)));
        }

        [Test]
        public void SkinWithoutRetouchesHasNoRitsuColour()
        {
            AddAssert("no built-in skin answers", () =>
            {
                var builtIn = new Skin[] { skins.DefaultClassicSkin, new ArgonSkin(skins), new TrianglesSkin(skins) };
                bool any = false;

                foreach (var skin in builtIn)
                {
                    foreach (var element in Enum.GetValues<RitsuColourElement>())
                        any |= skin.GetRitsuColour(element) != null;
                }

                return any;
            }, () => Is.False);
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

        // Ritsu: a handled null suppresses original frames only while the imported texture is readable.
        [TestCase("sliderb", "")]
        [TestCase("sliderfollowcircle", "-")]
        public void ImportedAnimationUsesOnlyFrameZero(string element, string separator)
        {
            const string path = "images/replacement@2x.png";
            createResolver(() =>
            {
                writePng(path, 16);
                return new SkinRetouches { Images = { [element] = path } };
            });

            AddAssert("frame zero is the imported texture", () => texture($"{element}{separator}0"), () => Is.SameAs(texture(element)));
            AddAssert("frame zero keeps its scale", () => texture($"{element}{separator}0").ScaleAdjust, () => Is.EqualTo(2));
            AddAssert("later frames are absent", () =>
            {
                foreach (int frame in new[] { 1, 23 })
                {
                    Assert.That(current.TryGetTexture($"{element}{separator}{frame}", default, default, out var result), Is.True);
                    Assert.That(result, Is.Null);
                }

                return true;
            });

            createResolver(() => new SkinRetouches { Images = { [element] = "images/missing.png" } });
            AddAssert("missing import leaves frame zero to the skin", () => !current.TryGetTexture($"{element}{separator}0", default, default, out _));
            AddAssert("missing import leaves later frames to the skin", () => !current.TryGetTexture($"{element}{separator}1", default, default, out _));
        }

        // Ritsu: verify Legacy's animation lookup stops even when the underlying skin ships a second frame.
        [Test]
        public void LegacySliderBallAnimationIsReplacedByOneImage()
        {
            AddAssert("legacy animation uses only the imported texture", () =>
            {
                const string path = "images/sliderb.png";
                writePng(path, 16);
                using var legacy = new DefaultLegacySkin(skins);
                Assert.That(legacy.GetTextures("sliderb", default, default, true, "", null, out _).Length, Is.GreaterThan(1));
                legacy.Retouches = new SkinRetouchResolver(new SkinRetouches { Images = { ["sliderb"] = path } }, storage!, renderer, null);
                var textures = legacy.GetTextures("sliderb", default, default, true, "", null, out _);
                Assert.That(textures, Has.Length.EqualTo(1));
                return textures[0].Width;
            }, () => Is.EqualTo(16));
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

        // Ritsu: the max-bonus gameplay lookup shares the import unless it has an explicit retouch.
        [TestCase(false)]
        [TestCase(true)]
        public void SpinnerBonusMaxUsesRetouch(bool explicitMax)
        {
            const string bonusPath = "samples/spinnerbonus.wav";
            const string maxPath = "samples/spinnerbonus-max.wav";
            createResolver(() =>
            {
                writeSample(bonusPath);
                var retouches = new SkinRetouches { Samples = { ["spinnerbonus"] = bonusPath } };
                if (explicitMax)
                {
                    writeSample(maxPath);
                    retouches.Samples["spinnerbonus-max"] = maxPath;
                }

                return retouches;
            });

            var bonus = new HitSampleInfo("spinnerbonus", HitSampleInfo.BANK_SOFT);
            var max = new DrawableSpinner.SpinnerBonusMaxSampleInfo(bonus);
            AddAssert("ordinary bonus uses its own retouch", () => sample(bonus)!.Name, () => Is.EqualTo(bonusPath));
            AddAssert("max bonus chooses the applicable retouch", () => sample(max)!.Name, () => Is.EqualTo(explicitMax ? maxPath : bonusPath));
        }

        [Test]
        public void ImportedFramesHideTheSkinsExtraFrames()
        {
            createResolver(() =>
            {
                writePng("images/hit300-0.png", 16);
                writePng("images/hit300-1.png", 16);
                return new SkinRetouches { Images = { ["hit300-0"] = "images/hit300-0.png", ["hit300-1"] = "images/hit300-1.png" } };
            });

            AddAssert("imported frame answered", () => current.TryGetTexture("hit300-1", default, default, out var texture) && texture != null);
            AddAssert("extra frame handled as missing", () =>
            {
                bool handled = current.TryGetTexture("hit300-2", default, default, out var texture);
                return handled && texture == null;
            });
        }

        [Test]
        public void SingleImageStillReplacesAnAnimation()
        {
            createResolver(() =>
            {
                writePng("images/scorebar-colour.png", 16);
                return new SkinRetouches { Images = { ["scorebar-colour"] = "images/scorebar-colour.png" } };
            });

            AddAssert("first frame is the image", () => current.TryGetTexture("scorebar-colour-0", default, default, out var texture) && texture != null);
            AddAssert("later frames handled as missing", () =>
            {
                bool handled = current.TryGetTexture("scorebar-colour-3", default, default, out var texture);
                return handled && texture == null;
            });
        }

        [Test]
        public void ConfigRetouchAnswersLegacySettings()
        {
            createResolver(() => new SkinRetouches { Config = { ["ScoreOverlap"] = "-2", ["HitCirclePrefix"] = "fonts/num", ["CursorRotate"] = "0" } });

            AddAssert("overlap answered", () =>
            {
                Assert.That(current.TryGetConfig<SkinConfiguration.LegacySetting, float>(SkinConfiguration.LegacySetting.ScoreOverlap, out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo(-2f));
            AddAssert("prefix answered", () =>
            {
                Assert.That(current.TryGetConfig<SkinConfiguration.LegacySetting, string>(SkinConfiguration.LegacySetting.HitCirclePrefix, out var value), Is.True);
                return value!.Value;
            }, () => Is.EqualTo("fonts/num"));
            AddAssert("osu! setting answered from 0/1", () =>
            {
                Assert.That(current.TryGetConfig<OsuSkinConfiguration, bool>(OsuSkinConfiguration.CursorRotate, out var value), Is.True);
                return value!.Value;
            }, () => Is.False);
            AddAssert("unset setting not answered", () => current.TryGetConfig<SkinConfiguration.LegacySetting, float>(SkinConfiguration.LegacySetting.ComboOverlap, out _), () => Is.False);
        }

        [Test]
        public void UnparseableConfigRetouchIsNotAnswered()
        {
            createResolver(() => new SkinRetouches { Config = { ["ScoreOverlap"] = "abc" } });
            AddAssert("not answered", () => current.TryGetConfig<SkinConfiguration.LegacySetting, float>(SkinConfiguration.LegacySetting.ScoreOverlap, out _), () => Is.False);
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
