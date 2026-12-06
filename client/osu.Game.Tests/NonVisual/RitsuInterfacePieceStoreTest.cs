// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osu.Game.Screens.SkinWorkshop;
using osuTK.Graphics;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuInterfacePieceStoreTest
    {
        private static readonly byte[] a = { 1, 2, 3 };
        private static readonly byte[] b = { 4, 5, 6 };

        private TemporaryNativeStorage storage = null!;
        private RitsuInterfacePieceStore store = null!;

        [SetUp]
        public void SetUp()
        {
            storage = new TemporaryNativeStorage("ritsu-interface-pieces");
            store = new RitsuInterfacePieceStore(storage);
        }

        [TearDown]
        public void TearDown() => storage.Dispose();

        private string createHealthBar(string name = "WhiteCat") => store.Create(typeof(LegacyHealthDisplay), LibraryComponentType.HealthBar, Guid.Empty, name,
            new Dictionary<string, byte[]> { ["scorebar-bg.png"] = a, ["scorebar-colour@2x.png"] = b },
            new Dictionary<string, string> { ["AnimationFramerate"] = "30" });

        [Test]
        public void CreateWritesFilesSkinIniAndRecord()
        {
            string id = createHealthBar();

            var piece = store.Get(id);
            Assert.That(piece, Is.Not.Null);
            Assert.That(piece!.SourceName, Is.EqualTo("WhiteCat"));
            Assert.That(piece.ImageSet, Is.EqualTo(LibraryComponentType.HealthBar));
            Assert.That(Type.GetType(piece.ComponentType), Is.EqualTo(typeof(LegacyHealthDisplay)));
            Assert.That(store.FilesOf(id)!.Get("scorebar-colour@2x.png"), Is.EqualTo(b));

            using var ini = new StreamReader(store.FilesOf(id)!.GetStream("skin.ini"));
            string text = ini.ReadToEnd();
            Assert.That(text, Does.Contain("Name: WhiteCat"));
            Assert.That(text, Does.Contain("AnimationFramerate: 30"));
        }

        [Test]
        public void SameInputReusesTheFolder()
        {
            string first = createHealthBar();
            string second = createHealthBar();

            Assert.That(second, Is.EqualTo(first));
            Assert.That(storage.GetStorageForDirectory("ritsu/interfaces/pieces").GetDirectories(string.Empty).Count(), Is.EqualTo(1));
        }

        [Test]
        public void FontPiecesNameTheirOwnPrefix()
        {
            var config = RitsuPieceSkin.ConfigFor(LibraryComponentType.ComboFont, new Dictionary<string, string>(), "2.7", new SkinRetouches());

            Assert.That(config["ScorePrefix"], Is.EqualTo("score"));
            Assert.That(config["ComboPrefix"], Is.EqualTo("score"));
            Assert.That(config["Version"], Is.EqualTo("2.7"));
        }

        [Test]
        public void PieceKeepsItsColourRetouchAndAnswersWhiteWithout()
        {
            var config = RitsuPieceSkin.ConfigFor(LibraryComponentType.HealthBar, new Dictionary<string, string>(), "latest",
                new SkinRetouches { HealthBarColour = "#ff0000" });

            using (var coloured = pieceSkin(config))
                Assert.That(coloured.GetConfig<RitsuSkinSetting, Color4>(RitsuSkinSetting.HealthBarColour)?.Value, Is.EqualTo(Color4.Red));

            using (var plain = pieceSkin(new Dictionary<string, string>()))
                Assert.That(plain.GetConfig<RitsuSkinSetting, Color4>(RitsuSkinSetting.ScoreFontColour)?.Value, Is.EqualTo(Color4.White));
        }

        private static RitsuPieceSkin pieceSkin(IReadOnlyDictionary<string, string> config) => new RitsuPieceSkin("Piece",
            new WorkshopSkinTile.MemoryByteStore(new Dictionary<string, byte[]> { ["skin.ini"] = RitsuInterfacePieceStore.SkinIni("Piece", config) }), null);

        [Test]
        public void EqualFilesFromTwoSkinsAreTwoPieces()
        {
            string fromFirst = store.Create(typeof(LegacyHealthDisplay), LibraryComponentType.HealthBar, Guid.NewGuid(), "WhiteCat",
                new Dictionary<string, byte[]> { ["scorebar-bg.png"] = a }, new Dictionary<string, string>());
            string fromSecond = store.Create(typeof(LegacyHealthDisplay), LibraryComponentType.HealthBar, Guid.NewGuid(), "WhiteCat copy",
                new Dictionary<string, byte[]> { ["scorebar-bg.png"] = a }, new Dictionary<string, string>());

            Assert.That(fromSecond, Is.Not.EqualTo(fromFirst));
            Assert.That(store.Get(fromSecond)!.SourceName, Is.EqualTo("WhiteCat copy"));
        }

        [Test]
        public void GlyphsTakeTheDefaultPrefix()
        {
            var files = RitsuPieceSkin.Normalise(LibraryComponentType.ComboFont, new Dictionary<string, byte[]> { ["0@2x.png"] = a, ["x.png"] = b });
            Assert.That(files.Keys, Is.EquivalentTo(new[] { "score-0@2x.png", "score-x.png" }));

            var bar = RitsuPieceSkin.Normalise(LibraryComponentType.HealthBar, new Dictionary<string, byte[]> { ["scorebar-bg.png"] = a });
            Assert.That(bar.Keys, Is.EquivalentTo(new[] { "scorebar-bg.png" }));
        }

        [TestCase("0123456789abcdef")]
        [TestCase("../../escape")]
        public void MissingOrInvalidIdGivesNull(string id)
        {
            Assert.That(store.Get(id), Is.Null);
            Assert.That(store.FilesOf(id), Is.Null);
        }

        [Test]
        public void SourceNameCannotBreakSkinIni()
        {
            string id = createHealthBar("Bad" + Environment.NewLine + "Name: Evil");
            using var ini = new StreamReader(store.FilesOf(id)!.GetStream("skin.ini"));
            Assert.That(ini.ReadToEnd(), Does.Not.Contain(Environment.NewLine + "Name: Evil"));
        }
    }
}
