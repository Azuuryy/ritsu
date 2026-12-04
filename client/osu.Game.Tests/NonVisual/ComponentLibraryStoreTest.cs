// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Skinning.Library;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class ComponentLibraryStoreTest
    {
        private static readonly byte[] circle = { 1, 2, 3 };
        private static readonly byte[] circle_2x = { 4, 5, 6, 7 };

        private TemporaryNativeStorage storage = null!;

        [SetUp]
        public void SetUp() => storage = new TemporaryNativeStorage($"component-library-{Guid.NewGuid():N}");

        [TearDown]
        public void TearDown() => storage.Dispose();

        [Test]
        public void AddedComponentRoundTrips()
        {
            var store = new ComponentLibraryStore(storage);
            int changes = 0;
            store.Changed += () => changes++;

            var added = store.Add("Rafis hit circle", LibraryComponentType.HitCircle, "Rafis",
                new Dictionary<string, byte[]> { ["hitcircle.png"] = circle, ["hitcircle@2x.png"] = circle_2x },
                new Dictionary<string, string> { ["HitCircleOverlap"] = "-2" });

            Assert.That(changes, Is.EqualTo(1));

            var loaded = new ComponentLibraryStore(storage).All().Single();
            Assert.That(loaded.ID, Is.EqualTo(added.ID));
            Assert.That(loaded.Name, Is.EqualTo("Rafis hit circle"));
            Assert.That(loaded.Type, Is.EqualTo(LibraryComponentType.HitCircle));
            Assert.That(loaded.SourceSkin, Is.EqualTo("Rafis"));
            Assert.That(loaded.Config, Is.EqualTo(new Dictionary<string, string> { ["HitCircleOverlap"] = "-2" }));
            Assert.That(loaded.Files.Keys, Is.EquivalentTo(new[] { "hitcircle", "hitcircle@2x" }));
            Assert.That(read(store, loaded, "hitcircle"), Is.EqualTo(circle));
            Assert.That(read(store, loaded, "hitcircle@2x"), Is.EqualTo(circle_2x));
            Assert.That(File.ReadAllBytes(store.GetFilePath(loaded, "hitcircle@2x")!), Is.EqualTo(circle_2x));
            Assert.That(store.OpenFile(loaded, "approachcircle"), Is.Null);
            Assert.That(store.GetFilePath(loaded, "approachcircle"), Is.Null);
        }

        [Test]
        public void RenameKeepsFiles()
        {
            var store = new ComponentLibraryStore(storage);
            var added = addCircle(store, "Before");
            int changes = 0;
            store.Changed += () => changes++;

            store.Rename(added.ID, "After");

            var loaded = new ComponentLibraryStore(storage).All().Single();
            Assert.That(loaded.Name, Is.EqualTo("After"));
            Assert.That(read(store, loaded, "hitcircle"), Is.EqualTo(circle));
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void DeleteRemovesOnlyThatComponent()
        {
            var store = new ComponentLibraryStore(storage);
            var kept = addCircle(store, "Kept");
            var deleted = addCircle(store, "Deleted");

            store.Delete(deleted.ID);

            var all = new ComponentLibraryStore(storage).All();
            Assert.That(all.Select(c => c.ID), Is.EqualTo(new[] { kept.ID }));
            Assert.That(read(store, all.Single(), "hitcircle"), Is.EqualTo(circle));
            Assert.That(storage.ExistsDirectory($"ritsu/library/{deleted.ID}"), Is.False);
        }

        [Test]
        public void DamagedOrNewerManifestIsSkipped()
        {
            var store = new ComponentLibraryStore(storage);
            var valid = addCircle(store, "Valid");

            writeManifest(Guid.NewGuid(), "{");
            writeManifest(Guid.NewGuid(), "{ \"Version\": 99, \"Name\": \"Future\", \"Type\": \"HitCircle\" }");
            storage.GetStorageForDirectory("ritsu/library/not-a-component").GetFullPath("component.json", true);

            Assert.That(new ComponentLibraryStore(storage).All().Select(c => c.ID), Is.EqualTo(new[] { valid.ID }));
        }

        [TestCase("../x.png")]
        [TestCase("images/x.png")]
        [TestCase("x")]
        [TestCase("component.json")]
        public void FileNamesAreSanitised(string fileName)
        {
            var store = new ComponentLibraryStore(storage);

            Assert.Throws<ArgumentException>(() => store.Add("Bad", LibraryComponentType.HitCircle, null,
                new Dictionary<string, byte[]> { [fileName] = circle }, new Dictionary<string, string>()));
            Assert.That(store.All(), Is.Empty);
        }

        [Test]
        public void LayersCoverTheSpecTable()
        {
            Assert.That(LibraryComponentLayers.For(LibraryComponentType.HitCircle), Is.EqualTo(new[] { "hitcircle", "hitcircleoverlay" }));
            Assert.That(LibraryComponentLayers.For(LibraryComponentType.ScoreFont),
                Is.EqualTo(new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "comma", "dot", "percent", "x" }));
            Assert.That(LibraryComponentLayers.For(LibraryComponentType.ComboFont), Is.EqualTo(new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "x" }));
            Assert.That(LibraryComponentLayers.For(LibraryComponentType.HitCircleNumbers), Has.Count.EqualTo(10));
            Assert.That(LibraryComponentLayers.For(LibraryComponentType.HealthBar), Does.Contain("scorebar-colour").And.Contain("scorebar-marker"));
            Assert.That(LibraryComponentLayers.ConfigKeys(LibraryComponentType.Cursor),
                Is.EqualTo(new[] { "CursorExpand", "CursorCentre", "CursorRotate", "CursorTrailRotate" }));
            Assert.That(LibraryComponentLayers.ConfigKeys(LibraryComponentType.HealthBar), Is.EqualTo(new[] { "AnimationFramerate" }));

            foreach (var type in Enum.GetValues<LibraryComponentType>())
                Assert.That(LibraryComponentLayers.For(type), Is.Not.Empty, type.ToString());
        }

        private static LibraryComponent addCircle(ComponentLibraryStore store, string name) =>
            store.Add(name, LibraryComponentType.HitCircle, null, new Dictionary<string, byte[]> { ["hitcircle.png"] = circle }, new Dictionary<string, string>());

        private static byte[] read(ComponentLibraryStore store, LibraryComponent component, string layer)
        {
            using var stream = store.OpenFile(component, layer)!;
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }

        private void writeManifest(Guid id, string text) => File.WriteAllText(storage.GetStorageForDirectory($"ritsu/library/{id}").GetFullPath("component.json", true), text);
    }
}
