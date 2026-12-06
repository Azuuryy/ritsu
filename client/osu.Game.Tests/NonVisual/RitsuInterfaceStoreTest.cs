// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.IO.Serialization;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Taiko;
using osu.Game.Screens.Play.HUD;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>Ritsu: interface versions saved apart from skins (Skin Workshop interfaces, part 1).</summary>
    [TestFixture]
    public class RitsuInterfaceStoreTest
    {
        private TemporaryNativeStorage storage = null!;

        [SetUp]
        public void SetUp() => storage = new TemporaryNativeStorage("ritsu-interface-store");

        [TearDown]
        public void TearDown() => storage.Dispose();

        private static SerialisedDrawableInfo element(float x, float y) => new SerialisedDrawableInfo { Type = typeof(DefaultScoreCounter), Position = new Vector2(x, y) };

        private static RitsuInterfaceVersion twoLayers()
        {
            var version = RitsuInterfaceVersion.CreateFrom("Competition", new Dictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]>
            {
                [RitsuInterfaceZone.SharedHud] = new[] { element(10, 20) },
            });

            var second = new RitsuInterfaceLayer { Name = "Top", Hidden = true, Locked = true };
            second.Add(element(30, 40), true);
            version.Layers.Add(second);
            return version;
        }

        [Test]
        public void SaveAndReloadKeepsLayersAndOrder()
        {
            var store = new RitsuInterfaceStore(storage);
            var version = twoLayers();
            store.Save(version);

            var loaded = new RitsuInterfaceStore(storage).Versions.Single();
            var layers = loaded.Layers;

            Assert.That(loaded.FormatVersion, Is.EqualTo(2));
            Assert.That(loaded.ID, Is.EqualTo(version.ID));
            Assert.That(loaded.Name, Is.EqualTo("Competition"));
            Assert.That(layers.Select(l => l.Name), Is.EqualTo(new[] { "Layer 1", "Top" }));
            Assert.That(layers[0].Hidden || layers[0].Locked, Is.False);
            Assert.That(layers[1].Hidden && layers[1].Locked, Is.True);
            Assert.That(layers[0].Readable().Single().info.Position, Is.EqualTo(new Vector2(10, 20)));
            Assert.That(layers[0].Readable().Single().followsPlayfield, Is.False);
            Assert.That(layers[1].Readable().Single().info.Position, Is.EqualTo(new Vector2(30, 40)));
            Assert.That(layers[1].Readable().Single().followsPlayfield, Is.True);
        }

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

            var loaded = new RitsuInterfaceStore(storage).Versions.Single();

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

            var loaded = new RitsuInterfaceStore(storage).Versions.Single();

            Assert.That(loaded.Layers.Select(l => l.Name), Is.EqualTo(new[] { "Layer 1 (playfield)", "Mine", "Layer 1 (screen, all modes)", "Layer 1 (screen)" }));
        }

        [Test]
        public void FormatOneIsWrittenAsFormatTwoOnSave()
        {
            string path = storage.GetFullPath("ritsu/interfaces/gameplay/old.json", true);
            File.WriteAllText(path, @"{ ""FormatVersion"": 1, ""ID"": ""old"", ""Name"": ""Old"", ""Zones"": { ""SharedHud"": [ { ""Name"": ""A"", ""Elements"": [] } ] } }");

            var store = new RitsuInterfaceStore(storage);
            store.Save(store.Versions.Single());

            var written = JObject.Parse(File.ReadAllText(path));
            Assert.That(written["FormatVersion"]!.Value<int>(), Is.EqualTo(2));
            Assert.That(written["Zones"], Is.Null);
            Assert.That(new RitsuInterfaceStore(storage).Versions.Single().Layers.Single().Name, Is.EqualTo("A"));
        }

        [Test]
        public void ActiveVersionIsRemembered()
        {
            var store = new RitsuInterfaceStore(storage);
            var version = twoLayers();
            store.Save(version);
            store.ActiveID = version.ID;

            var reloaded = new RitsuInterfaceStore(storage);
            Assert.That(reloaded.ActiveID, Is.EqualTo(version.ID));
            Assert.That(reloaded.Active?.ID, Is.EqualTo(version.ID));
        }

        [Test]
        public void DamagedFileIsLeftInPlace()
        {
            string path = storage.GetFullPath("ritsu/interfaces/gameplay/garbage.json", true);
            File.WriteAllText(path, "{");

            var store = new RitsuInterfaceStore(storage);

            Assert.That(store.Versions, Is.Empty);
            Assert.That(store.FailedFiles, Has.Some.EndsWith("garbage.json"));
            Assert.That(File.ReadAllText(path), Is.EqualTo("{"));
        }

        [Test]
        public void UnknownElementTypeIsKept()
        {
            var store = new RitsuInterfaceStore(storage);
            var version = twoLayers();
            var unknown = JObject.Parse("{ \"Type\": \"Ritsu.Removed, osu.Game\", \"Position\": { \"X\": 1, \"Y\": 2 } }");
            version.Layers[0].Elements.Add(new RitsuInterfaceElement { Info = unknown });
            store.Save(version);

            var layer = new RitsuInterfaceStore(storage).Versions.Single().Layers[0];
            Assert.That(layer.Readable().Count(), Is.EqualTo(1));
            Assert.That(layer.Elements.Count, Is.EqualTo(2));

            var resaved = new RitsuInterfaceStore(storage);
            resaved.Save(resaved.Versions.Single());
            Assert.That(new RitsuInterfaceStore(storage).Versions.Single().Layers[0].Elements.Count, Is.EqualTo(2));
        }

        [Test]
        public void DeleteRemovesOnlyThatVersion()
        {
            var store = new RitsuInterfaceStore(storage);
            var first = twoLayers();
            var second = first.Duplicate("Relaxed");
            store.Save(first);
            store.Save(second);
            store.ActiveID = first.ID;

            store.Delete(first.ID);

            var reloaded = new RitsuInterfaceStore(storage);
            Assert.That(reloaded.Versions.Select(v => v.ID), Is.EqualTo(new[] { second.ID }));
            Assert.That(reloaded.ActiveID, Is.Null);
        }

        [Test]
        public void ZoneForLookup()
        {
            var osu = new OsuRuleset().RulesetInfo;

            Assert.That(RitsuInterfaceZones.For(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.MainHUDComponents)), Is.EqualTo(RitsuInterfaceZone.SharedHud));
            Assert.That(RitsuInterfaceZones.For(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.MainHUDComponents, osu)), Is.EqualTo(RitsuInterfaceZone.RulesetHud));
            Assert.That(RitsuInterfaceZones.For(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.Playfield, osu)), Is.EqualTo(RitsuInterfaceZone.Playfield));
            Assert.That(RitsuInterfaceZones.For(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.SongSelect)), Is.Null);
            Assert.That(RitsuInterfaceZones.For(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.MainHUDComponents, new TaikoRuleset().RulesetInfo)), Is.Null);
        }

        [Test]
        public void DuplicateHasNewIds()
        {
            var version = twoLayers();
            var copy = version.Duplicate("Copy");

            Assert.That(copy.ID, Is.Not.EqualTo(version.ID));
            Assert.That(copy.Name, Is.EqualTo("Copy"));

            var layers = version.Layers;
            var copied = copy.Layers;
            Assert.That(copied.Select(l => l.ID), Is.Not.EquivalentTo(layers.Select(l => l.ID)));
            Assert.That(copied.Select(l => l.Name), Is.EqualTo(layers.Select(l => l.Name)));
            Assert.That(copied.Select(l => l.Elements.Count), Is.EqualTo(layers.Select(l => l.Elements.Count)));
        }
    }
}
