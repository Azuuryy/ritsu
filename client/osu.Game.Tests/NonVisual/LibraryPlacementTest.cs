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
        private SkinRetouchStore retouchStore = null!;
        private TestSceneSkinConfigurationLookup.UserSkinSource targetSkin = null!;

        [SetUp]
        public void SetUp()
        {
            storage = new TemporaryNativeStorage($"library-placement-{Guid.NewGuid():N}");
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
            var draft = new SkinRetouches();

            place(LibraryComponentType.HitCircle, files("hitcircle.png", "hitcircleoverlay@2x.png"), draft);
            var placed = new Dictionary<string, string>(draft.Images);

            Assert.That(placed.Keys, Is.EquivalentTo(new[] { "hitcircle", "hitcircleoverlay" }));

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
            place(LibraryComponentType.HitCircle, files("hitcircle.png", "hitcircle@2x.png"), draft);

            Assert.That(read(retouchStore.GetSkinStorage(target_skin), draft.Images["hitcircle"]), Is.EqualTo(content("hitcircle@2x.png")));
        }

        [Test]
        public void FontFollowsTheTargetPrefix()
        {
            targetSkin.Configuration.ConfigDictionary["ScorePrefix"] = "fonts/score";
            var draft = new SkinRetouches();

            place(LibraryComponentType.ScoreFont, files(Enumerable.Range(0, 10).Select(i => $"{i}.png").Append("comma.png").ToArray()), draft);

            Assert.That(draft.Images.Keys, Is.EquivalentTo(Enumerable.Range(0, 10).Select(i => $"fonts/score-{i}").Append("fonts/score-comma")));
        }

        [Test]
        public void BackslashPrefixIsKeptAsLookedUp()
        {
            targetSkin.Configuration.ConfigDictionary["HitCirclePrefix"] = @"fonts\circle";
            var draft = new SkinRetouches();

            place(LibraryComponentType.HitCircleNumbers, files("1.png"), draft);

            Assert.That(draft.Images.Keys, Is.EqualTo(new[] { @"fonts\circle-1" }));
            Assert.That(retouchStore.GetSkinStorage(target_skin).Exists(draft.Images[@"fonts\circle-1"]), Is.True);
        }

        [Test]
        public void FontFromAnotherPrefixLandsUnderTheTargetPrefix()
        {
            targetSkin.Configuration.ConfigDictionary["ScorePrefix"] = "nums";
            var draft = new SkinRetouches();

            // Keys as SkinComponentReader gives them: glyph layers, whatever prefix the source skin used.
            place(LibraryComponentType.ScoreFont, files("0.png", "1@2x.png"), draft);

            Assert.That(draft.Images.Keys, Is.EquivalentTo(new[] { "nums-0", "nums-1" }));
            Assert.That(draft.Images["nums-1"], Does.EndWith("@2x.png"));
        }

        [Test]
        public void RetouchedPrefixWins()
        {
            var draft = new SkinRetouches { Config = { ["ComboPrefix"] = "mine" } };
            place(LibraryComponentType.ComboFont, files("x.png"), draft);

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

            place(LibraryComponentType.HitJudgements, files("hit300-0.png", "hit300-1.png"), draft);

            Assert.That(draft.Images.Keys, Is.EquivalentTo(new[] { "hit300-0", "hit300-1", "hit100-0" }));
            Assert.That(draft.Images["hit100-0"], Is.EqualTo("images/f.png"));
        }

        [Test]
        public void MissingLayerKeepsTargetFile()
        {
            var draft = new SkinRetouches();
            place(LibraryComponentType.HitCircle, files("hitcircle.png"), draft);

            Assert.That(draft.Images, Does.Not.ContainKey("hitcircleoverlay"));
        }

        [Test]
        public void ConfigIsPlaced()
        {
            var draft = new SkinRetouches();
            place(LibraryComponentType.Cursor, files("cursor.png"), new Dictionary<string, string> { ["CursorExpand"] = "0", ["CursorRotate"] = "1" }, draft);

            Assert.That(draft.Config, Is.EqualTo(new Dictionary<string, string> { ["CursorExpand"] = "0", ["CursorRotate"] = "1" }));
        }

        [Test]
        public void SoundsBecomeSampleRetouches()
        {
            var draft = new SkinRetouches();
            place(LibraryComponentType.SoundSet, files("soft-hitclap.ogg", "combobreak.wav"), draft);

            Assert.That(draft.Samples.Keys, Is.EquivalentTo(new[] { "soft-hitclap", "combobreak" }));
            Assert.That(draft.Images, Is.Empty);
        }

        private void place(LibraryComponentType type, IReadOnlyDictionary<string, byte[]> files, SkinRetouches draft) =>
            place(type, files, new Dictionary<string, string>(), draft);

        private void place(LibraryComponentType type, IReadOnlyDictionary<string, byte[]> files, IReadOnlyDictionary<string, string> config, SkinRetouches draft) =>
            LibraryPlacement.Place(type, files, config, retouchStore, target_skin, targetSkin, draft);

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
