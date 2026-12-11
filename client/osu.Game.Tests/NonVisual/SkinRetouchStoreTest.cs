// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Testing;
using osu.Game.LocalPriority;
using osu.Game.Skinning.Retouches;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class SkinRetouchStoreTest
    {
        private TemporaryNativeStorage storage = null!;

        [SetUp]
        public void SetUp() => storage = new TemporaryNativeStorage($"skin-retouch-{Guid.NewGuid():N}");

        [TearDown]
        public void TearDown() => storage.Dispose();

        [Test]
        public void LoadWithoutFileReturnsEmpty()
        {
            Guid id = Guid.NewGuid();
            Assert.That(new SkinRetouchStore(storage).Load(id).IsEmpty, Is.True);
            Assert.That(storage.Exists($"ritsu/skins/{id}"), Is.False);
        }

        [Test]
        public void SaveThenLoadRoundTrips()
        {
            Guid id = Guid.NewGuid();
            var store = new SkinRetouchStore(storage);
            int calls = 0;
            Guid savedId = Guid.Empty;
            store.Saved += value => { calls++; savedId = value; };
            store.Save(id, new SkinRetouches
            {
                ComboColours = new() { "#FF0000FF", "#00FF00FF" },
                CursorScale = 1.5f,
                ShowFollowPoints = false,
                Images = { ["hitcircle"] = "images/hitcircle.png" }
            });

            var loaded = new SkinRetouchStore(storage).Load(id);
            Assert.That(loaded.ComboColours!.Select(colour => colour.Rest.ToHex()), Is.EqualTo(new[] { "#FF0000", "#00FF00" }));
            Assert.That(loaded.CursorScale, Is.EqualTo(1.5f));
            Assert.That(loaded.ShowFollowPoints, Is.False);
            Assert.That(loaded.Images["hitcircle"], Is.EqualTo("images/hitcircle.png"));
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(savedId, Is.EqualTo(id));
        }

        [Test]
        public void ExactColoursClampCloneAndRoundTrip()
        {
            var retouches = new SkinRetouches { ExactColours = new() { "CursorTint", "CursorTint", "unknown", "0" } };
            retouches.Clamp();
            Assert.That(retouches.ExactColours, Is.EqualTo(new[] { "CursorTint" }));
            Assert.That(retouches.Clone().ExactColours, Is.EqualTo(retouches.ExactColours));
            Assert.That(retouches.Clone().ExactColours, Is.Not.SameAs(retouches.ExactColours));

            Guid id = Guid.NewGuid();
            var store = new SkinRetouchStore(storage);
            store.Save(id, retouches);
            Assert.That(store.Load(id).ExactColours, Is.EqualTo(new[] { "CursorTint" }));
            Assert.That(new SkinRetouches { ExactColours = new() { "ApproachCircle" } }.IsEmpty, Is.False);
            Assert.That(JsonConvert.SerializeObject(new SkinRetouches()), Does.Not.Contain("ExactColours"));
        }

        [Test]
        public void OldFileKeepsItsColours()
        {
            Guid id = Guid.NewGuid();
            File.WriteAllText(storage.GetFullPath($"ritsu/skins/{id}/retouches.json", true),
                """
                {
                    "Version": 1,
                    "ComboColours": ["#FF0000", "nope", "#0000FF"],
                    "SliderTrack": "#112233",
                    "SliderBorder": "#223344",
                    "SliderBall": "#334455",
                    "SpinnerBackground": "#445566",
                    "CursorTint": "#556677",
                    "CursorPressedColour": "#667788",
                    "CursorTrailColour": "#778899",
                    "ApproachCircleColour": "#8899AA",
                    "HealthBarColour": "#99AABB",
                    "ScoreFontColour": "#AABBCC",
                    "ComboFontColour": "#BBCCDD"
                }
                """);

            var loaded = new SkinRetouchStore(storage).Load(id);
            assertFixed(loaded.SliderTrack, "#112233");
            assertFixed(loaded.SliderBorder, "#223344");
            assertFixed(loaded.SliderBall, "#334455");
            assertFixed(loaded.SpinnerBackground, "#445566");
            assertFixed(loaded.CursorTint, "#556677");
            assertFixed(loaded.CursorPressedColour, "#667788");
            assertFixed(loaded.CursorTrailColour, "#778899");
            assertFixed(loaded.ApproachCircleColour, "#8899AA");
            Assert.That(loaded.HealthBarColour, Is.EqualTo("#99AABB"));
            Assert.That(loaded.ScoreFontColour, Is.EqualTo("#AABBCC"));
            Assert.That(loaded.ComboFontColour, Is.EqualTo("#BBCCDD"));
            Assert.That(loaded.ComboColours!.Select(colour => colour.Kind), Is.All.EqualTo(RitsuColourKind.Fixed));
            Assert.That(loaded.ComboColours!.Select(colour => colour.Rest.ToHex()), Is.EqualTo(new[] { "#FF0000", "#0000FF" }));
            Assert.That(loaded.ExactColours, Is.Empty);

            static void assertFixed(RitsuColour? colour, string hex)
            {
                Assert.That(colour, Is.Not.Null);
                Assert.That(colour!.Kind, Is.EqualTo(RitsuColourKind.Fixed));
                Assert.That(colour.Rest.ToHex(), Is.EqualTo(hex));
            }
        }

        [Test]
        public void CorruptFileLoadsEmptyAndContentIsKept()
        {
            Guid id = Guid.NewGuid();
            string path = $"ritsu/skins/{id}/retouches.json";
            File.WriteAllText(storage.GetFullPath(path, true), "{not json");
            Assert.That(new SkinRetouchStore(storage).Load(id).IsEmpty, Is.True);
            Assert.That(File.ReadAllText(storage.GetFullPath(path + LocalDurableFile.BROKEN_SUFFIX)), Is.EqualTo("{not json"));
        }

        [Test]
        public void FutureVersionLoadsEmptyAndIsKept()
        {
            Guid id = Guid.NewGuid();
            string path = $"ritsu/skins/{id}/retouches.json";
            const string content = "{\"Version\": 99}";
            File.WriteAllText(storage.GetFullPath(path, true), content);
            Assert.That(new SkinRetouchStore(storage).Load(id).IsEmpty, Is.True);
            Assert.That(File.ReadAllText(storage.GetFullPath(path)), Is.EqualTo(content));
        }

        [Test]
        public void OutOfRangeValuesAreClamped()
        {
            Guid id = Guid.NewGuid();
            File.WriteAllText(storage.GetFullPath($"ritsu/skins/{id}/retouches.json", true),
                "{\"CursorScale\":90,\"CursorTrailLength\":0,\"CircleScale\":0.01,\"SliderScale\":40,\"SliderThickness\":9,\"SpinnerScale\":\"NaN\"}");
            var loaded = new SkinRetouchStore(storage).Load(id);
            Assert.That(loaded.CursorScale, Is.EqualTo(10f));
            Assert.That(loaded.CursorTrailLength, Is.EqualTo(0.25f));
            Assert.That(loaded.CircleScale, Is.EqualTo(0.25f));
            Assert.That(loaded.SliderScale, Is.EqualTo(3f));
            Assert.That(loaded.SliderThickness, Is.EqualTo(1.5f));
            Assert.That(loaded.SpinnerScale, Is.Null);
        }

        [Test]
        public void WideCursorRangesAreKept()
        {
            Guid id = Guid.NewGuid();
            File.WriteAllText(storage.GetFullPath($"ritsu/skins/{id}/retouches.json", true),
                "{\"CursorScale\":0.1,\"CursorTrailLength\":10,\"CursorTrailDensity\":100,\"CursorTrailWidth\":5,\"CursorPressedScale\":3}");
            var loaded = new SkinRetouchStore(storage).Load(id);
            Assert.That(loaded.CursorScale, Is.EqualTo(0.1f));
            Assert.That(loaded.CursorTrailLength, Is.EqualTo(10f));
            Assert.That(loaded.CursorTrailDensity, Is.EqualTo(100f));
            Assert.That(loaded.CursorTrailWidth, Is.EqualTo(5f));
            Assert.That(loaded.CursorPressedScale, Is.EqualTo(3f));
        }

        [Test]
        public void TrailValuesStopAtTheirMaximum()
        {
            Guid id = Guid.NewGuid();
            File.WriteAllText(storage.GetFullPath($"ritsu/skins/{id}/retouches.json", true),
                "{\"CursorTrailLength\":20,\"CursorTrailDensity\":500,\"CursorTrailWidth\":50,\"CursorPressedScale\":9}");
            var loaded = new SkinRetouchStore(storage).Load(id);
            Assert.That(loaded.CursorTrailLength, Is.EqualTo(10f));
            Assert.That(loaded.CursorTrailDensity, Is.EqualTo(100f));
            Assert.That(loaded.CursorTrailWidth, Is.EqualTo(5f));
            Assert.That(loaded.CursorPressedScale, Is.EqualTo(3f));
        }

        [Test]
        public void NullDictionariesAreNormalised()
        {
            Guid id = Guid.NewGuid();
            File.WriteAllText(storage.GetFullPath($"ritsu/skins/{id}/retouches.json", true), "{\"Images\":null,\"Samples\":null}");
            var loaded = new SkinRetouchStore(storage).Load(id);
            Assert.That(loaded.Images, Is.Empty);
            Assert.That(loaded.Samples, Is.Empty);
            Assert.That(loaded.IsEmpty, Is.True);
            Assert.DoesNotThrow(() => loaded.Clone());
        }

        // Ritsu: import paths are unique so saved and draft retouches never point at overwritten content.
        [Test]
        public void ImportFileCopiesIntoSkinFolder()
        {
            Guid id = Guid.NewGuid();
            string source = Path.Combine(Path.GetTempPath(), $"skin-retouch-{Guid.NewGuid():N}.PNG");
            byte[] bytes = { 1, 2, 3, 4 };
            File.WriteAllBytes(source, bytes);
            try
            {
                var store = new SkinRetouchStore(storage);
                string imported = store.ImportFile(id, source, "images", "hitcircle");
                Assert.That(imported, Does.Match(@"^images/hitcircle-[0-9a-f]{8}\.png$"));
                using (var stream = store.GetSkinStorage(id).GetStream(imported))
                using (var memory = new MemoryStream())
                {
                    stream!.CopyTo(memory);
                    Assert.That(memory.ToArray(), Is.EqualTo(bytes));
                }
                Assert.That(File.ReadAllBytes(source), Is.EqualTo(bytes));
            }
            finally
            {
                File.Delete(source);
            }
        }

        // Ritsu: re-imports must not overwrite saved references, including the resolver's @2x scale marker.
        [Test]
        public void ImportFileKeepsRetinaSuffixAndDoesNotReuseNames()
        {
            Guid id = Guid.NewGuid();
            string source = Path.Combine(Path.GetTempPath(), $"skin-retouch-{Guid.NewGuid():N}@2X.PNG");
            File.WriteAllBytes(source, new byte[] { 1, 2, 3 });
            try
            {
                var store = new SkinRetouchStore(storage);
                string first = store.ImportFile(id, source, "images", "cursor");
                string second = store.ImportFile(id, source, "images", "cursor");

                Assert.That(first, Does.Match(@"^images/cursor-[0-9a-f]{8}@2x\.png$"));
                Assert.That(second, Does.Match(@"^images/cursor-[0-9a-f]{8}@2x\.png$"));
                Assert.That(second, Is.Not.EqualTo(first));
                Assert.That(store.GetSkinStorage(id).Exists(first), Is.True);
                Assert.That(store.GetSkinStorage(id).Exists(second), Is.True);
            }
            finally
            {
                File.Delete(source);
            }
        }

        [Test]
        public void ImportContentWritesTheBytes()
        {
            Guid id = Guid.NewGuid();
            var store = new SkinRetouchStore(storage);

            string path = store.ImportContent(id, new byte[] { 1, 2, 3 }, ".PNG", "images", "hitcircle@2x");

            Assert.That(path, Does.StartWith("images/hitcircle-").And.EndWith("@2x.png"));
            Assert.That(File.ReadAllBytes(store.GetSkinStorage(id).GetFullPath(path)), Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.Throws<ArgumentException>(() => store.ImportContent(id, new byte[] { 1 }, ".png", "images", "../escape"));
        }

        [Test]
        public void ImportFileRejectsUnknownKind()
        {
            Assert.Throws<ArgumentException>(() => new SkinRetouchStore(storage).ImportFile(Guid.NewGuid(), "file.png", "other", "name"));
        }

        // Ritsu: validate names before touching the destination, including separators on either platform.
        [TestCase("")]
        [TestCase(" ")]
        [TestCase(".")]
        [TestCase("..")]
        [TestCase("hit..circle")]
        [TestCase("nested/image")]
        [TestCase(@"nested\image")]
        [TestCase("../../sibling/image")]
        [TestCase(@"C:\image")]
        [TestCase("image:stream")]
        public void ImportFileRejectsNonFileNames(string name)
        {
            Guid id = Guid.NewGuid();
            var store = new SkinRetouchStore(storage);
            Assert.That(Assert.Throws<ArgumentException>(() => store.ImportFile(id, "file.png", "images", name))!.ParamName, Is.EqualTo("name"));
            Assert.That(storage.ExistsDirectory($"ritsu/skins/{id}"), Is.False);
        }

        [Test]
        public void CloneIsDeep()
        {
            var original = new SkinRetouches { ComboColours = new() { "#FF0000FF" }, Images = { ["hitcircle"] = "a.png" } };
            var clone = original.Clone();
            clone.ComboColours![0] = "#00FF00FF";
            clone.Images["hitcircle"] = "b.png";
            Assert.That(original.ComboColours![0].Rest.ToHex(), Is.EqualTo("#FF0000"));
            Assert.That(original.Images["hitcircle"], Is.EqualTo("a.png"));
        }
    }
}
