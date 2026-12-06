// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using NUnit.Framework;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Testing;
using osu.Game.Rulesets.Scoring;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>Ritsu: the judgement colours of the Skin Workshop (colours, part 4).</summary>
    [TestFixture]
    public class RitsuColourJudgementTest
    {
        private static readonly RitsuColour conic = RitsuColour.Gradient(RitsuGradientType.Conic, 0, new[] { Color4.Red, Color4.Black });

        [Test]
        public void JudgementColoursRoundTrip()
        {
            using var storage = new TemporaryNativeStorage($"ritsu-judgement-{Guid.NewGuid():N}");
            Guid id = Guid.NewGuid();
            File.WriteAllText(storage.GetFullPath($"ritsu/skins/{id}/retouches.json", true),
                """
                {
                    "Version": 1,
                    "Judgement300Colour": "#66CCFF",
                    "JudgementMissColour": { "Kind": "Gradient", "Type": "Conic", "Stops": ["#FF0000", "#000000"] }
                }
                """);

            var store = new SkinRetouchStore(storage);
            var loaded = store.Load(id);
            Assert.That(loaded.Judgement300Colour!.Kind, Is.EqualTo(RitsuColourKind.Fixed));
            Assert.That(loaded.Judgement300Colour.Rest.ToHex(), Is.EqualTo("#66CCFF"));
            Assert.That(conic.Equals(loaded.JudgementMissColour), Is.True);
            Assert.That(loaded.Judgement100Colour, Is.Null);
            Assert.That(loaded.Judgement50Colour, Is.Null);
            Assert.That(loaded.IsEmpty, Is.False);

            store.Save(id, loaded);
            var reloaded = new SkinRetouchStore(storage).Load(id);
            Assert.That(loaded.Judgement300Colour.Equals(reloaded.Judgement300Colour), Is.True);
            Assert.That(conic.Equals(reloaded.JudgementMissColour), Is.True);
            Assert.That(reloaded.Judgement100Colour, Is.Null);
        }

        [Test]
        public void OldFileHasNoJudgementColours()
        {
            var retouches = Newtonsoft.Json.JsonConvert.DeserializeObject<SkinRetouches>("{ \"Version\": 1, \"SliderTrack\": \"#112233\" }")!;
            retouches.Clamp();
            Assert.That(retouches.Judgement300Colour, Is.Null);
            Assert.That(retouches.Judgement100Colour, Is.Null);
            Assert.That(retouches.Judgement50Colour, Is.Null);
            Assert.That(retouches.JudgementMissColour, Is.Null);
        }

        [Test]
        public void JudgementGradientNeverRotates()
        {
            Assert.That(RitsuColourElements.GradientTypes(RitsuColourElement.Judgement300),
                Is.EqualTo(new[] { RitsuGradientType.Linear, RitsuGradientType.Radial, RitsuGradientType.Conic }));
            Assert.That(RitsuColourElements.Rotates(RitsuColourElement.JudgementMiss, RitsuGradientType.Conic), Is.False);
            Assert.That(RitsuColourElements.Rotates(RitsuColourElement.Judgement50, RitsuGradientType.Linear), Is.False);
            Assert.That(RitsuColourElements.Rotates(RitsuColourElement.Combo, RitsuGradientType.Conic), Is.True);
        }

        [Test]
        public void RotationInAFileIsDropped()
        {
            var retouches = Newtonsoft.Json.JsonConvert.DeserializeObject<SkinRetouches>(
                "{ \"Judgement100Colour\": { \"Kind\": \"Gradient\", \"Type\": \"Conic\", \"Rotation\": { \"Drive\": \"Beat\", \"Turns\": 0.5 }, \"Stops\": [\"#FF0000\", \"#000000\"] } }")!;
            retouches.Clamp();
            Assert.That(conic.Equals(retouches.Judgement100Colour), Is.True);
        }

        [TestCase(HitResult.Great, RitsuColourElement.Judgement300)]
        [TestCase(HitResult.Ok, RitsuColourElement.Judgement100)]
        [TestCase(HitResult.Meh, RitsuColourElement.Judgement50)]
        [TestCase(HitResult.Miss, RitsuColourElement.JudgementMiss)]
        public void ResultMapsToItsElement(HitResult result, RitsuColourElement element)
            => Assert.That(RitsuColourElements.ForJudgement(result), Is.EqualTo(element));

        [TestCase(HitResult.LargeTickHit)]
        [TestCase(HitResult.IgnoreHit)]
        [TestCase(HitResult.SliderTailHit)]
        public void OtherResultsHaveNoElement(HitResult result)
            => Assert.That(RitsuColourElements.ForJudgement(result), Is.Null);

        [Test]
        public void ClearCirclesClearsJudgements()
        {
            var draft = new SkinRetouches
            {
                Judgement300Colour = RitsuColour.Fixed(Color4.Blue),
                Judgement100Colour = RitsuColour.Fixed(Color4.Green),
                Judgement50Colour = RitsuColour.Fixed(Color4.Yellow),
                JudgementMissColour = conic,
            };

            WorkshopSettingsPanel.Clear(draft, WorkshopCategory.Circles);

            Assert.That(draft.IsEmpty, Is.True);
        }
    }
}
