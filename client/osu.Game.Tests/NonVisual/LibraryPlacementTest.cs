// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Skinning;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Skins;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class LibraryPlacementTest
    {
        private static readonly Guid target_skin = Guid.NewGuid();

        private TemporaryNativeStorage storage = null!;
        private ComponentLibraryStore library = null!;
        private SkinRetouchStore retouchStore = null!;
        private TestSceneSkinConfigurationLookup.UserSkinSource targetSkin = null!;

        [SetUp]
        public void SetUp()
        {
            storage = new TemporaryNativeStorage($"library-placement-{Guid.NewGuid():N}");
            library = new ComponentLibraryStore(storage);
            retouchStore = new SkinRetouchStore(storage);
            targetSkin = new TestSceneSkinConfigurationLookup.UserSkinSource();
        }

        [TearDown]
        public void TearDown()
        {
            targetSkin.Dispose();
            storage.Dispose();
        }

        [Test]
        public void PlacedFilesAreCopiesNotLinks()
        {
            var component = add(LibraryComponentType.HitCircle, "hitcircle.png", "hitcircleoverlay@2x.png");
            var draft = new SkinRetouches();

            place(component, draft);
            var placed = new Dictionary<string, string>(draft.Images);
            library.Delete(component.ID);

            Assert.That(placed.Keys, Is.EquivalentTo(new[] { "hitcircle", "hitcircleoverlay" }));
            Assert.That(draft.Images, Is.EqualTo(placed));

            var skinStorage = retouchStore.GetSkinStorage(target_skin);

            foreach (string path in placed.Values)
                Assert.That(skinStorage.Exists(path), Is.True, path);

            Assert.That(placed["hitcircleoverlay"], Does.EndWith("@2x.png"));
            Assert.That(read(skinStorage, placed["hitcircle"]), Is.EqualTo(content("hitcircle.png")));
        }

        [Test]
        public void HighResolutionFileIsPreferred()
        {
            var draft = new SkinRetouches();
            place(add(LibraryComponentType.HitCircle, "hitcircle.png", "hitcircle@2x.png"), draft);

            Assert.That(read(retouchStore.GetSkinStorage(target_skin), draft.Images["hitcircle"]), Is.EqualTo(content("hitcircle@2x.png")));
        }

        [Test]
        public void FontFollowsTheTargetPrefix()
        {
            targetSkin.Configuration.ConfigDictionary["ScorePrefix"] = "fonts/score";
            var draft = new SkinRetouches();

            place(add(LibraryComponentType.ScoreFont, Enumerable.Range(0, 10).Select(i => $"{i}.png").Append("comma.png").ToArray()), draft);

            Assert.That(draft.Images.Keys, Is.EquivalentTo(Enumerable.Range(0, 10).Select(i => $"fonts/score-{i}").Append("fonts/score-comma")));
        }

        [Test]
        public void BackslashPrefixIsKeptAsLookedUp()
        {
            targetSkin.Configuration.ConfigDictionary["HitCirclePrefix"] = @"fonts\circle";
            var draft = new SkinRetouches();

            place(add(LibraryComponentType.HitCircleNumbers, "1.png"), draft);

            Assert.That(draft.Images.Keys, Is.EqualTo(new[] { @"fonts\circle-1" }));
            Assert.That(retouchStore.GetSkinStorage(target_skin).Exists(draft.Images[@"fonts\circle-1"]), Is.True);
        }

        [Test]
        public void RetouchedPrefixWins()
        {
            var draft = new SkinRetouches { Config = { ["ComboPrefix"] = "mine" } };
            place(add(LibraryComponentType.ComboFont, "x.png"), draft);

            Assert.That(draft.Images.Keys, Is.EqualTo(new[] { "mine-x" }));
        }

        [Test]
        public void NewFramesReplaceOldFrames()
        {
            var draft = new SkinRetouches
            {
                Images =
                {
                    ["hit300-0"] = "images/a.png", ["hit300-1"] = "images/b.png", ["hit300-2"] = "images/c.png", ["hit300-3"] = "images/d.png",
                    ["hit300"] = "images/e.png", ["hit100-0"] = "images/f.png",
                },
            };

            place(add(LibraryComponentType.HitJudgements, "hit300-0.png", "hit300-1.png"), draft);

            Assert.That(draft.Images.Keys, Is.EquivalentTo(new[] { "hit300-0", "hit300-1", "hit100-0" }));
            Assert.That(draft.Images["hit100-0"], Is.EqualTo("images/f.png"));
        }

        [Test]
        public void MissingLayerKeepsTargetFile()
        {
            var draft = new SkinRetouches();
            place(add(LibraryComponentType.HitCircle, "hitcircle.png"), draft);

            Assert.That(draft.Images, Does.Not.ContainKey("hitcircleoverlay"));
        }

        [Test]
        public void ConfigIsPlaced()
        {
            var draft = new SkinRetouches();
            var component = library.Add("Cursor", LibraryComponentType.Cursor, null, files("cursor.png"),
                new Dictionary<string, string> { ["CursorExpand"] = "0", ["CursorRotate"] = "1" });

            place(component, draft);

            Assert.That(draft.Config, Is.EqualTo(new Dictionary<string, string> { ["CursorExpand"] = "0", ["CursorRotate"] = "1" }));
        }

        [Test]
        public void SoundsBecomeSampleRetouches()
        {
            var draft = new SkinRetouches();
            place(add(LibraryComponentType.SoundSet, "soft-hitclap.ogg", "combobreak.wav"), draft);

            Assert.That(draft.Samples.Keys, Is.EquivalentTo(new[] { "soft-hitclap", "combobreak" }));
            Assert.That(draft.Images, Is.Empty);
        }

        private void place(LibraryComponent component, SkinRetouches draft) =>
            LibraryPlacement.Place(component, library, retouchStore, target_skin, targetSkin, draft);

        private LibraryComponent add(LibraryComponentType type, params string[] fileNames) =>
            library.Add(type.ToString(), type, null, files(fileNames), new Dictionary<string, string>());

        private static Dictionary<string, byte[]> files(params string[] fileNames) => fileNames.ToDictionary(name => name, content);

        private static byte[] content(string fileName) => System.Text.Encoding.UTF8.GetBytes(fileName);

        private static byte[] read(osu.Framework.Platform.Storage skinStorage, string path)
        {
            using var stream = skinStorage.GetStream(path);
            using var memory = new System.IO.MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
    }
}
