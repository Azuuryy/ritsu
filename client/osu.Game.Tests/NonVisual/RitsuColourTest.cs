// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using osu.Framework.Extensions.Color4Extensions;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuColourTest
    {
        [Test]
        public void HexStringReadsAsFixed()
        {
            var colour = readColour("\"#FF0000\"");
            Assert.That(colour!.Kind, Is.EqualTo(RitsuColourKind.Fixed));
            Assert.That(colour.Rest.ToHex(), Is.EqualTo("#FF0000"));
        }

        [TestCase("""{ "Kind": "Gradient", "Type": "Linear", "Angle": 90, "Stops": ["#FF66AA", "#66CCFF"] }""", RitsuColourKind.Gradient, RitsuGradientType.Linear, 90, RitsuColourSource.Progression, 0, 2)]
        [TestCase("""{ "Kind": "Gradient", "Type": "Radial", "Stops": ["#FFFFFF", "#FF66AA", "#331122"] }""", RitsuColourKind.Gradient, RitsuGradientType.Radial, 0, RitsuColourSource.Progression, 0, 3)]
        [TestCase("""{ "Kind": "Gradient", "Type": "AlongObject", "Stops": ["#FF66AA", "#66CCFF"] }""", RitsuColourKind.Gradient, RitsuGradientType.AlongObject, 0, RitsuColourSource.Progression, 0, 2)]
        [TestCase("""{ "Kind": "Dynamic", "Source": "Accuracy", "Until": 0.9, "Stops": ["#66CCFF", "#FF3344"] }""", RitsuColourKind.Dynamic, RitsuGradientType.Linear, 0, RitsuColourSource.Accuracy, 0.9, 2)]
        [TestCase("""{ "Kind": "Dynamic", "Source": "Misses", "Until": 10, "Stops": ["#66CCFF", "#FF3344"] }""", RitsuColourKind.Dynamic, RitsuGradientType.Linear, 0, RitsuColourSource.Misses, 10, 2)]
        [TestCase("""{ "Kind": "Dynamic", "Source": "Progression", "Stops": ["#66CCFF", "#AA66FF", "#FF3344"] }""", RitsuColourKind.Dynamic, RitsuGradientType.Linear, 0, RitsuColourSource.Progression, 0, 3)]
        public void ObjectsReadForEachKind(string json, RitsuColourKind kind, RitsuGradientType type, float angle, RitsuColourSource source, double until, int count)
        {
            var colour = readColour(json);
            Assert.That(colour, Is.Not.Null);
            Assert.That(colour!.Kind, Is.EqualTo(kind));
            Assert.That(colour.Type, Is.EqualTo(type));
            Assert.That(colour.Angle, Is.EqualTo(angle));
            Assert.That(colour.Source, Is.EqualTo(source));
            Assert.That(colour.Until, Is.EqualTo(until));
            Assert.That(colour.Stops, Has.Count.EqualTo(count));
            Assert.That(readColour(JsonConvert.SerializeObject(colour)), Is.EqualTo(colour));
        }

        [Test]
        public void FixedWritesAsHex()
        {
            Assert.That(JsonConvert.SerializeObject(RitsuColour.Fixed(Color4.Red)), Is.EqualTo("\"#FF0000\""));
            var gradient = RitsuColour.Gradient(RitsuGradientType.Linear, 90, new[] { Color4.Red, Color4.Blue });
            Assert.That((string?)JObject.Parse(JsonConvert.SerializeObject(gradient))["Kind"], Is.EqualTo("Gradient"));
        }

        [TestCase("""{ "Kind": "Unknown", "Stops": ["#FF0000", "#0000FF"] }""")]
        [TestCase("""{ "Kind": "Gradient", "Type": "Linear", "Stops": ["#FF0000"] }""")]
        [TestCase("""{ "Kind": "Gradient", "Type": "Linear", "Stops": ["#FF0000", "#FF0000", "#FF0000", "#FF0000", "#FF0000", "#FF0000", "#FF0000", "#FF0000", "#FF0000"] }""")]
        [TestCase("""{ "Kind": "Gradient", "Type": "Linear", "Stops": ["#FF0000", "nope"] }""")]
        public void InvalidValuesAreDropped(string json) => Assert.That(readColour(json), Is.Null);

        [Test]
        public void StopsAreSpreadEvenly()
        {
            var gradient = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { Color4.Red, Color4.Green, Color4.Blue });
            Assert.That(gradient.At(0), Is.EqualTo(Color4.Red));
            Assert.That(gradient.At(0.5), Is.EqualTo(Color4.Green));
            Assert.That(gradient.At(0.25), Is.EqualTo(new Color4(Color4.Red.R / 2, Color4.Green.G / 2, 0f, 1f)));
            Assert.That(gradient.At(2), Is.EqualTo(Color4.Blue));
        }

        [Test]
        public void SourcesHoldAtTheirLimits()
        {
            Color4[] stops = { Color4.Red, Color4.Blue };
            var accuracy = RitsuColour.Dynamic(RitsuColourSource.Accuracy, 0.9, stops);
            var misses = RitsuColour.Dynamic(RitsuColourSource.Misses, 10, stops);
            var progression = RitsuColour.Dynamic(RitsuColourSource.Progression, 0, stops);

            Assert.That(accuracy.Fraction(new Sources { Accuracy = 1 }), Is.Zero);
            Assert.That(accuracy.Fraction(new Sources { Accuracy = 0.95 }), Is.EqualTo(0.5).Within(1e-10));
            Assert.That(accuracy.Fraction(new Sources { Accuracy = 0.8 }), Is.EqualTo(1));
            Assert.That(misses.Fraction(new Sources { Misses = 0 }), Is.Zero);
            Assert.That(misses.Fraction(new Sources { Misses = 5 }), Is.EqualTo(0.5));
            Assert.That(misses.Fraction(new Sources { Misses = 25 }), Is.EqualTo(1));
            Assert.That(progression.Fraction(new Sources { Progression = 0.75 }), Is.EqualTo(0.75));

            foreach (var colour in new[] { accuracy, misses, progression })
            {
                Assert.That(colour.Fraction(null), Is.Zero);
                Assert.That(colour.Fraction(new Sources { Accuracy = 0.8, Misses = 25, Progression = 1, Simulated = 0.3 }), Is.EqualTo(0.3));
                Assert.That(colour.Fraction(new Sources { Accuracy = 0.8, Misses = 25, Progression = 1, Simulated = 0 }), Is.Zero);
            }
        }

        [Test]
        public void CurrentIsFirstStopUnlessDynamic()
        {
            var sources = new Sources { Progression = 1, Simulated = 1 };
            Color4[] stops = { Color4.Red, Color4.Blue };
            var fixedColour = RitsuColour.Fixed(Color4.Red);
            var gradient = RitsuColour.Gradient(RitsuGradientType.Linear, 90, stops);
            var dynamicColour = RitsuColour.Dynamic(RitsuColourSource.Progression, 0, stops);

            Assert.That(fixedColour.Current(sources), Is.EqualTo(fixedColour.Rest));
            Assert.That(gradient.Current(sources), Is.EqualTo(gradient.Rest));
            Assert.That(dynamicColour.Current(null), Is.EqualTo(dynamicColour.Rest));
            Assert.That(dynamicColour.Current(sources), Is.EqualTo(Color4.Blue));
        }

        [Test]
        public void ClampKeepsLimitsInRange()
        {
            var accuracy = readColour("""{ "Kind": "Dynamic", "Source": "Accuracy", "Until": 0.2, "Stops": ["#FF0000", "#0000FF"] }""");
            var misses = readColour("""{ "Kind": "Dynamic", "Source": "Misses", "Until": 500, "Stops": ["#FF0000", "#0000FF"] }""");
            var gradient = readColour("""{ "Kind": "Gradient", "Type": "Linear", "Angle": 450, "Stops": ["#FF0000", "#0000FF"] }""");

            Assert.That(accuracy!.Until, Is.EqualTo(0.5));
            Assert.That(misses!.Until, Is.EqualTo(100));
            Assert.That(gradient!.Angle, Is.EqualTo(90));
        }

        private static readonly Color4[] stops2 = { Color4.Red, Color4.Blue };
        private static readonly Color4[] stops3 = { Color4.Red, Color4.Lime, Color4.Blue };

        [Test]
        public void ConicKeepsItsAngle() => Assert.That(RitsuColour.Gradient(RitsuGradientType.Conic, 45, stops2).Angle, Is.EqualTo(45));

        [Test]
        public void RotationOnlyOnLinearAndConic()
        {
            var spin = new RitsuGradientRotation(RitsuRotationDrive.Beat, 0.25);
            Assert.That(RitsuColour.Gradient(RitsuGradientType.Conic, 0, stops2, spin).Rotation, Is.EqualTo(spin));
            Assert.That(RitsuColour.Gradient(RitsuGradientType.Linear, 0, stops2, spin).Rotation, Is.EqualTo(spin));
            Assert.That(RitsuColour.Gradient(RitsuGradientType.Radial, 0, stops2, spin).Rotation, Is.Null);
            // 0 turns stays a rotation (the picker's slider crosses 0 without closing).
            Assert.That(RitsuColour.Gradient(RitsuGradientType.Conic, 0, stops2, spin with { Turns = 0 }).Rotation, Is.EqualTo(spin with { Turns = 0 }));
        }

        [Test]
        public void RotationRoundTrips()
        {
            var colour = RitsuColour.Gradient(RitsuGradientType.Conic, 30, stops3, new RitsuGradientRotation(RitsuRotationDrive.Speed, -0.5));
            string json = JsonConvert.SerializeObject(colour);
            Assert.That(json, Does.Contain("\"Rotation\":{\"Drive\":\"Speed\",\"Turns\":-0.5}"));
            Assert.That(json, Does.Contain("\"Angle\":30"));
            Assert.That(readColour(json), Is.EqualTo(colour));
        }

        [TestCase("""{ "Drive": "Wobble", "Turns": 1 }""")]
        [TestCase("""{ "Drive": "Beat", "Turns": "fast" }""")]
        [TestCase("""{ "Drive": "Beat" }""")]
        [TestCase("\"Beat\"")]
        public void InvalidRotationIsDropped(string rotation)
        {
            var colour = readColour("{ \"Kind\": \"Gradient\", \"Type\": \"Conic\", \"Rotation\": " + rotation + ", \"Stops\": [\"#FF0000\", \"#0000FF\"] }");
            Assert.That(colour, Is.Not.Null);
            Assert.That(colour!.Type, Is.EqualTo(RitsuGradientType.Conic));
            Assert.That(colour.Rotation, Is.Null);
        }

        [Test]
        public void RotationTurnsAreClamped()
        {
            Assert.That(readColour(conic("Beat", 3))!.Rotation, Is.EqualTo(new RitsuGradientRotation(RitsuRotationDrive.Beat, 1)));
            Assert.That(readColour(conic("Speed", -9))!.Rotation, Is.EqualTo(new RitsuGradientRotation(RitsuRotationDrive.Speed, -2)));
        }

        [Test]
        public void EqualityIncludesRotation()
        {
            var slow = RitsuColour.Gradient(RitsuGradientType.Conic, 0, stops2, new RitsuGradientRotation(RitsuRotationDrive.Beat, 0.25));
            var fast = RitsuColour.Gradient(RitsuGradientType.Conic, 0, stops2, new RitsuGradientRotation(RitsuRotationDrive.Beat, 0.5));
            Assert.That(slow, Is.Not.EqualTo(fast));
            Assert.That(slow, Is.Not.EqualTo(RitsuColour.Gradient(RitsuGradientType.Conic, 0, stops2)));
            Assert.That(slow, Is.EqualTo(RitsuColour.Gradient(RitsuGradientType.Conic, 0, stops2, new RitsuGradientRotation(RitsuRotationDrive.Beat, 0.25))));
        }

        [Test]
        public void ConicOnlyOnShapes()
        {
            Assert.That(RitsuColourElements.GradientTypes(RitsuColourElement.ApproachCircle), Does.Contain(RitsuGradientType.Conic));
            Assert.That(RitsuColourElements.GradientTypes(RitsuColourElement.SliderTrack), Does.Not.Contain(RitsuGradientType.Conic));
            Assert.That(RitsuColourElements.GradientTypes(RitsuColourElement.CursorTrail), Does.Not.Contain(RitsuGradientType.Conic));
            Assert.That(RitsuColourElements.Rotates(RitsuColourElement.ApproachCircle, RitsuGradientType.Conic), Is.True);
            Assert.That(RitsuColourElements.Rotates(RitsuColourElement.Combo, RitsuGradientType.Linear), Is.True);
            Assert.That(RitsuColourElements.Rotates(RitsuColourElement.ApproachCircle, RitsuGradientType.Radial), Is.False);
            Assert.That(RitsuColourElements.Rotates(RitsuColourElement.SliderTrack, RitsuGradientType.Linear), Is.False);
        }

        private static string conic(string drive, double turns)
            => "{ \"Kind\": \"Gradient\", \"Type\": \"Conic\", \"Rotation\": { \"Drive\": \"" + drive + "\", \"Turns\": " + turns.ToString(System.Globalization.CultureInfo.InvariantCulture) + " }, \"Stops\": [\"#FF0000\", \"#0000FF\"] }";

        private static RitsuColour? readColour(string json)
        {
            var retouches = JsonConvert.DeserializeObject<SkinRetouches>("{\"CursorTint\":" + json + "}")!;
            retouches.Clamp();
            return retouches.CursorTint;
        }

        private class Sources : IRitsuColourSources
        {
            public double Progression { get; init; }
            public double Accuracy { get; init; }
            public int Misses { get; init; }
            public double? Simulated { get; init; }
            public double Time { get; init; }
            public osu.Game.Beatmaps.ControlPoints.ControlPointInfo? ControlPoints { get; init; }
        }
    }
}
