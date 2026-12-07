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
            string id = store.Save(version);

            var loaded = new RitsuInterfaceStore(storage).Sets.Get(id)!.Gameplay!;
            var layers = loaded.Layers;

            Assert.That(loaded.FormatVersion, Is.EqualTo(2));
            Assert.That(loaded.ID, Is.EqualTo(id));
            Assert.That(loaded.Name, Is.EqualTo("Lazer (copy)"));
            Assert.That(layers.Select(l => l.Name), Is.EqualTo(new[] { "Layer 1", "Top" }));
            Assert.That(layers[0].Hidden || layers[0].Locked, Is.False);
            Assert.That(layers[1].Hidden && layers[1].Locked, Is.True);
            Assert.That(layers[0].Readable().Single().info.Position, Is.EqualTo(new Vector2(10, 20)));
            Assert.That(layers[0].Readable().Single().followsPlayfield, Is.False);
            Assert.That(layers[1].Readable().Single().info.Position, Is.EqualTo(new Vector2(30, 40)));
            Assert.That(layers[1].Readable().Single().followsPlayfield, Is.True);
        }

        [Test]
        public void ActiveVersionIsRemembered()
        {
            var store = new RitsuInterfaceStore(storage);
            var version = twoLayers();
            store.ActiveID = store.Save(version);

            var reloaded = new RitsuInterfaceStore(storage);
            Assert.That(reloaded.ActiveID, Is.EqualTo(version.ID));
            Assert.That(reloaded.Active?.ID, Is.EqualTo(version.ID));
            Assert.That(reloaded.Active!.Layers.Count, Is.EqualTo(2));
        }

        [Test]
        public void UnknownElementTypeIsKept()
        {
            var store = new RitsuInterfaceStore(storage);
            var version = twoLayers();
            var unknown = JObject.Parse("{ \"Type\": \"Ritsu.Removed, osu.Game\", \"Position\": { \"X\": 1, \"Y\": 2 } }");
            version.Layers[0].Elements.Add(new RitsuInterfaceElement { Info = unknown });
            store.ActiveID = store.Save(version);

            var layer = new RitsuInterfaceStore(storage).Active!.Layers[0];
            Assert.That(layer.Readable().Count(), Is.EqualTo(1));
            Assert.That(layer.Elements.Count, Is.EqualTo(2));

            var resaved = new RitsuInterfaceStore(storage);
            resaved.Save(resaved.Active!);
            Assert.That(new RitsuInterfaceStore(storage).Active!.Layers[0].Elements.Count, Is.EqualTo(2));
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
            Assert.That(reloaded.Sets.Sets.Where(s => !s.IsBuiltIn).Select(s => s.ID), Is.EqualTo(new[] { second.ID }));
            Assert.That(reloaded.ActiveID, Is.EqualTo(RitsuBuiltInSets.LAZER));
        }

        [Test]
        public void ScreensShareTheActiveSet()
        {
            var sets = new RitsuInterfaceSetStore(storage);
            var gameplay = new RitsuInterfaceStore(sets);
            var songSelect = new RitsuInterfaceStore(sets, RitsuInterfaceScreen.SongSelect);

            gameplay.ActiveID = gameplay.Save(twoLayers());

            Assert.That(songSelect.ActiveID, Is.EqualTo(gameplay.ActiveID));
            Assert.That(songSelect.Active, Is.Null);

            string id = songSelect.Save(twoLayers());

            Assert.That(id, Is.EqualTo(gameplay.ActiveID));
            Assert.That(songSelect.Active, Is.Not.Null);
            Assert.That(gameplay.Active!.Layers.Count, Is.EqualTo(2));
        }

        [Test]
        public void SavingOnABuiltInSetReturnsACopy()
        {
            var store = new RitsuInterfaceStore(storage);
            store.ActiveID = RitsuBuiltInSets.STABLE;
            var version = twoLayers();
            version.ID = RitsuBuiltInSets.STABLE;

            string id = store.Save(version);

            Assert.That(id, Is.Not.EqualTo(RitsuBuiltInSets.STABLE));
            Assert.That(store.Sets.Get(id)!.Gameplay!.Layers.Count, Is.EqualTo(2));
            Assert.That(store.Sets.Get(id)!.Name, Is.EqualTo("Stable (copy)"));
            Assert.That(store.Sets.Get(RitsuBuiltInSets.STABLE)!.Gameplay, Is.Null);
            Assert.That(store.ActiveID, Is.EqualTo(RitsuBuiltInSets.STABLE));
        }

        [Test]
        public void SavingANewVersionGoesIntoTheActivePlayerSet()
        {
            var store = new RitsuInterfaceStore(storage, RitsuInterfaceScreen.SongSelect);
            string mine = store.Sets.Edit(RitsuBuiltInSets.LAZER, s => s.Name = "Mine");
            store.ActiveID = mine;

            string id = store.Save(twoLayers());

            Assert.That(id, Is.EqualTo(mine));
            Assert.That(store.Sets.Get(mine)!.Name, Is.EqualTo("Mine"));
            Assert.That(store.Active!.Name, Is.EqualTo("Mine"));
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
