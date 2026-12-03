// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.IO;
using NUnit.Framework;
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
            Assert.That(loaded.ComboColours, Is.EqualTo(new[] { "#FF0000FF", "#00FF00FF" }));
            Assert.That(loaded.CursorScale, Is.EqualTo(1.5f));
            Assert.That(loaded.ShowFollowPoints, Is.False);
            Assert.That(loaded.Images["hitcircle"], Is.EqualTo("images/hitcircle.png"));
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(savedId, Is.EqualTo(id));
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
            File.WriteAllText(storage.GetFullPath($"ritsu/skins/{id}/retouches.json", true), "{\"CursorScale\":9,\"CursorTrailLength\":0}");
            var loaded = new SkinRetouchStore(storage).Load(id);
            Assert.That(loaded.CursorScale, Is.EqualTo(2.0f));
            Assert.That(loaded.CursorTrailLength, Is.EqualTo(0.25f));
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
                Assert.That(store.ImportFile(id, source, "images", "hitcircle"), Is.EqualTo("images/hitcircle.png"));
                using (var stream = store.GetSkinStorage(id).GetStream("images/hitcircle.png"))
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

        [Test]
        public void ImportFileRejectsUnknownKind()
        {
            Assert.Throws<ArgumentException>(() => new SkinRetouchStore(storage).ImportFile(Guid.NewGuid(), "file.png", "other", "name"));
        }

        [Test]
        public void CloneIsDeep()
        {
            var original = new SkinRetouches { ComboColours = new() { "#FF0000FF" }, Images = { ["hitcircle"] = "a.png" } };
            var clone = original.Clone();
            clone.ComboColours![0] = "#00FF00FF";
            clone.Images["hitcircle"] = "b.png";
            Assert.That(original.ComboColours![0], Is.EqualTo("#FF0000FF"));
            Assert.That(original.Images["hitcircle"], Is.EqualTo("a.png"));
        }
    }
}
