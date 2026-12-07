// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.IO.Serialization;
using osu.Game.Screens.Play.HUD;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>Ritsu: the per-screen folders saved before interface sets, read for the conversion and never written (part 2a).</summary>
    [TestFixture]
    public class RitsuInterfaceFolderTest
    {
        private TemporaryNativeStorage storage = null!;

        [SetUp]
        public void SetUp() => storage = new TemporaryNativeStorage("ritsu-interface-folder");

        [TearDown]
        public void TearDown() => storage.Dispose();

        [Test]
        public void FormatOneIsReadAsOneListWithoutRewriting()
        {
            string element(float x) => JsonConvert.SerializeObject(new SerialisedDrawableInfo { Type = typeof(DefaultScoreCounter), Position = new Vector2(x, 0) },
                JsonSerializableExtensions.CreateGlobalSettings());

            string format_one = $@"{{
  ""FormatVersion"": 1,
  ""ID"": ""old"",
  ""Name"": ""First build"",
  ""Zones"": {{
    ""SharedHud"": [ {{ ""ID"": ""a"", ""Name"": ""A"", ""Elements"": [ {element(1)} ] }} ],
    ""RulesetHud"": [ {{ ""ID"": ""b"", ""Name"": ""B"", ""Elements"": [ {element(2)} ] }} ],
    ""Playfield"": [ {{ ""ID"": ""c"", ""Name"": ""C"", ""Locked"": true, ""Elements"": [ {element(3)} ] }} ]
  }}
}}";
            string path = storage.GetFullPath("ritsu/interfaces/gameplay/old.json", true);
            File.WriteAllText(path, format_one);

            var loaded = new RitsuInterfaceFolder(storage, RitsuInterfaceScreen.Gameplay).Versions.Single();

            Assert.That(loaded.Layers.Select(l => l.Name), Is.EqualTo(new[] { "C", "A", "B" }));
            Assert.That(loaded.Layers.Select(l => l.ID), Is.EqualTo(new[] { "c", "a", "b" }));
            Assert.That(loaded.Layers[0].Locked, Is.True);
            Assert.That(loaded.Layers.Select(l => l.Elements.Single().FollowsPlayfield), Is.EqualTo(new[] { true, false, false }));
            Assert.That(loaded.Layers.Select(l => l.Readable().Single().info.Position.X), Is.EqualTo(new[] { 3f, 1f, 2f }));
            Assert.That(File.ReadAllText(path), Is.EqualTo(format_one));
        }

        [Test]
        public void FormatOneLayersWithTheSameNameAreToldApart()
        {
            string path = storage.GetFullPath("ritsu/interfaces/gameplay/old.json", true);
            File.WriteAllText(path, @"{ ""FormatVersion"": 1, ""ID"": ""old"", ""Name"": ""Old"", ""Zones"": {
  ""SharedHud"": [ { ""Name"": ""Layer 1"", ""Elements"": [] } ],
  ""RulesetHud"": [ { ""Name"": ""Layer 1"", ""Elements"": [] } ],
  ""Playfield"": [ { ""Name"": ""Layer 1"", ""Elements"": [] }, { ""Name"": ""Mine"", ""Elements"": [] } ] } }");

            var loaded = new RitsuInterfaceFolder(storage, RitsuInterfaceScreen.Gameplay).Versions.Single();

            Assert.That(loaded.Layers.Select(l => l.Name), Is.EqualTo(new[] { "Layer 1 (playfield)", "Mine", "Layer 1 (screen, all modes)", "Layer 1 (screen)" }));
        }

        [Test]
        public void DamagedFileIsLeftInPlace()
        {
            string path = storage.GetFullPath("ritsu/interfaces/gameplay/garbage.json", true);
            File.WriteAllText(path, "{");

            var store = new RitsuInterfaceFolder(storage, RitsuInterfaceScreen.Gameplay);

            Assert.That(store.Versions, Is.Empty);
            Assert.That(store.FailedFiles, Has.Some.EndsWith("garbage.json"));
            Assert.That(File.ReadAllText(path), Is.EqualTo("{"));
        }

        [Test]
        public void FolderIsNeverWritten()
        {
            string path = storage.GetFullPath("ritsu/interfaces/song-select/old.json", true);
            string active = storage.GetFullPath("ritsu/interfaces/song-select/active.json", true);
            File.WriteAllText(path, @"{ ""FormatVersion"": 1, ""ID"": ""old"", ""Name"": ""Old"", ""Zones"": { ""SongSelect"": [ { ""Name"": ""A"", ""Elements"": [] } ] } }");
            File.WriteAllText(active, @"{ ""ID"": ""old"" }");
            var written = File.GetLastWriteTimeUtc(path);

            var folder = new RitsuInterfaceFolder(storage, RitsuInterfaceScreen.SongSelect);
            var sets = new RitsuInterfaceStore(storage, RitsuInterfaceScreen.SongSelect);
            sets.Save(folder.Active!);

            Assert.That(folder.ActiveID, Is.EqualTo("old"));
            Assert.That(File.ReadAllText(active), Is.EqualTo(@"{ ""ID"": ""old"" }"));
            Assert.That(File.GetLastWriteTimeUtc(path), Is.EqualTo(written));
            Assert.That(Directory.GetFiles(Path.GetDirectoryName(path)!).Select(Path.GetFileName), Is.EquivalentTo(new[] { "old.json", "active.json" }));
        }
    }
}
