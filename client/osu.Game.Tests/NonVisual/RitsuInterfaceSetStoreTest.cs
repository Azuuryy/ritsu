// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Screens.Play.HUD;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>Ritsu: interface sets, every screen's interface chosen for the whole client (part 2a).</summary>
    [TestFixture]
    public class RitsuInterfaceSetStoreTest
    {
        private TemporaryNativeStorage storage = null!;

        [SetUp]
        public void SetUp() => storage = new TemporaryNativeStorage("ritsu-interface-sets");

        [TearDown]
        public void TearDown() => storage.Dispose();

        private RitsuInterfaceSetStore open() => new RitsuInterfaceSetStore(storage);

        private static RitsuInterfaceVersion twoLayers(string name)
        {
            var version = new RitsuInterfaceVersion { Name = name };
            var first = new RitsuInterfaceLayer { Name = "Back" };
            first.Add(new SerialisedDrawableInfo { Type = typeof(DefaultScoreCounter), Position = new Vector2(10, 20) }, false);
            var second = new RitsuInterfaceLayer { Name = "Top", Hidden = true };
            second.Add(new SerialisedDrawableInfo { Type = typeof(DefaultScoreCounter), Position = new Vector2(30, 40) }, true);
            version.Layers.Add(first);
            version.Layers.Add(second);
            return version;
        }

        [Test]
        public void BuiltInSetsComeFirst()
        {
            var sets = open();

            Assert.That(sets.Sets.Select(s => s.ID), Is.EqualTo(new[] { RitsuBuiltInSets.LAZER, RitsuBuiltInSets.STABLE, RitsuBuiltInSets.G0V0 }));
            Assert.That(sets.Sets.All(s => s.IsBuiltIn));
            Assert.That(sets.Active.ID, Is.EqualTo(RitsuBuiltInSets.LAZER));
            Assert.That(sets.Get(RitsuBuiltInSets.LAZER)!.Results, Is.EqualTo(ResultsScreenStyle.Default));
            Assert.That(sets.Get(RitsuBuiltInSets.STABLE)!.PlayMenuStart, Is.EqualTo(RitsuComponentVersion.Stable));
            Assert.That(sets.Get(RitsuBuiltInSets.STABLE)!.Results, Is.EqualTo(ResultsScreenStyle.Legacy));
            Assert.That(sets.Get(RitsuBuiltInSets.G0V0)!.Results, Is.EqualTo(ResultsScreenStyle.V2));
            Assert.That(sets.Get(RitsuBuiltInSets.G0V0)!.PlayMenuStart, Is.EqualTo(RitsuComponentVersion.Lazer));
            Assert.That(sets.Sets.All(s => s.Gameplay == null && s.PlayMenu == null));
        }

        [Test]
        public void EditingABuiltInSetCreatesACopy()
        {
            var sets = open();
            string id = sets.Edit(RitsuBuiltInSets.STABLE, s => s.Results = ResultsScreenStyle.V2);

            Assert.That(id, Is.Not.EqualTo(RitsuBuiltInSets.STABLE));
            var copy = sets.Get(id)!;
            Assert.That(copy.Name, Is.EqualTo("Stable (copy)"));
            Assert.That(copy.IsBuiltIn, Is.False);
            Assert.That(copy.PlayMenuStart, Is.EqualTo(RitsuComponentVersion.Stable));
            Assert.That(copy.Results, Is.EqualTo(ResultsScreenStyle.V2));
            Assert.That(sets.Get(RitsuBuiltInSets.STABLE)!.Results, Is.EqualTo(ResultsScreenStyle.Legacy));
            Assert.That(sets.ActiveID, Is.EqualTo(RitsuBuiltInSets.LAZER));

            var reopened = open();
            Assert.That(reopened.Get(id)?.Name, Is.EqualTo("Stable (copy)"));
            Assert.That(reopened.Get(RitsuBuiltInSets.STABLE)!.Results, Is.EqualTo(ResultsScreenStyle.Legacy));
        }

        [Test]
        public void CopiesGetUniqueNames()
        {
            var sets = open();
            string first = sets.Edit(RitsuBuiltInSets.LAZER, _ => { });
            string second = sets.Edit(RitsuBuiltInSets.LAZER, _ => { });

            Assert.That(sets.Get(first)!.Name, Is.EqualTo("Lazer (copy)"));
            Assert.That(sets.Get(second)!.Name, Is.Not.EqualTo("Lazer (copy)"));
        }

        [Test]
        public void EditingAnUnknownIdCopiesTheActiveSet()
        {
            var sets = open();
            sets.ActiveID = RitsuBuiltInSets.G0V0;

            string id = sets.Edit("new-id", s => s.Name = "Mine");

            Assert.That(sets.Get(id)!.Results, Is.EqualTo(ResultsScreenStyle.V2));
            Assert.That(sets.Get(id)!.Name, Is.EqualTo("Mine"));
        }

        [Test]
        public void ActiveSetIsRemembered()
        {
            var sets = open();
            string id = sets.Edit(RitsuBuiltInSets.LAZER, _ => { });
            sets.ActiveID = id;

            Assert.That(open().ActiveID, Is.EqualTo(id));
        }

        [Test]
        public void MissingActiveSetFallsBackToLazer()
        {
            var sets = open();
            string id = sets.Edit(RitsuBuiltInSets.LAZER, _ => { });
            sets.ActiveID = id;

            storage.GetStorageForDirectory("ritsu/interfaces/sets").Delete($"{id}.json");
            storage.GetStorageForDirectory("ritsu/interfaces/sets").Delete($"{id}.json.bak");

            var reopened = open();
            Assert.That(reopened.ActiveID, Is.EqualTo(RitsuBuiltInSets.LAZER));
            Assert.That(reopened.Active.ID, Is.EqualTo(RitsuBuiltInSets.LAZER));
        }

        [Test]
        public void DamagedSetFileIsLeftInPlace()
        {
            var folder = storage.GetStorageForDirectory("ritsu/interfaces/sets");
            using (var stream = folder.CreateFileSafely("broken.json"))
            using (var writer = new StreamWriter(stream))
                writer.Write("{");

            var sets = open();

            Assert.That(sets.FailedFiles, Has.Count.EqualTo(1));
            Assert.That(sets.Sets, Has.Count.EqualTo(3));
            using (var reader = new StreamReader(folder.GetStream("broken.json")))
                Assert.That(reader.ReadToEnd(), Is.EqualTo("{"));
        }

        [TestCase("{\"ID\":\"mine\",\"Name\":\"Mine\",\"PlayMenu\":{\"Layers\":null}}")]
        [TestCase("{\"ID\":\"mine\",\"Name\":\"Mine\",\"Gameplay\":{\"Layers\":[null]}}")]
        [TestCase("{\"ID\":\"mine\",\"Name\":\"Mine\",\"PlayMenu\":{\"Layers\":[{\"Name\":\"Layer 1\",\"Elements\":null}]}}")]
        public void MalformedActiveSetFallsBackToLazer(string json)
        {
            var folder = storage.GetStorageForDirectory("ritsu/interfaces/sets");

            foreach (var (name, text) in new[] { ("mine.json", json), ("active.json", "{\"ID\":\"mine\"}") })
            {
                using var stream = folder.CreateFileSafely(name);
                using var writer = new StreamWriter(stream);
                writer.Write(text);
            }

            var sets = open();

            Assert.That(sets.ActiveID, Is.EqualTo(RitsuBuiltInSets.LAZER));
            Assert.That(sets.Get("mine"), Is.Null);
            Assert.That(sets.FailedFiles, Has.Count.EqualTo(1));
            using (var reader = new StreamReader(folder.GetStream("mine.json")))
                Assert.That(reader.ReadToEnd(), Is.EqualTo(json));
        }

        [Test]
        public void DeletingTheActivePlayerSetActivatesLazer()
        {
            var sets = open();
            string id = sets.Edit(RitsuBuiltInSets.STABLE, _ => { });
            sets.ActiveID = id;

            sets.Delete(id);

            Assert.That(sets.Get(id), Is.Null);
            Assert.That(sets.ActiveID, Is.EqualTo(RitsuBuiltInSets.LAZER));
            Assert.That(open().Get(id), Is.Null);
        }

        [Test]
        public void BuiltInSetsCannotBeDeleted()
        {
            var sets = open();
            sets.ActiveID = RitsuBuiltInSets.STABLE;

            sets.Delete(RitsuBuiltInSets.STABLE);

            Assert.That(sets.Get(RitsuBuiltInSets.STABLE), Is.Not.Null);
            Assert.That(sets.ActiveID, Is.EqualTo(RitsuBuiltInSets.STABLE));
        }

        [Test]
        public void BuiltInSetsCannotBeChangedThroughGet()
        {
            var sets = open();
            sets.Get(RitsuBuiltInSets.LAZER)!.Results = ResultsScreenStyle.Legacy;

            Assert.That(sets.Get(RitsuBuiltInSets.LAZER)!.Results, Is.EqualTo(ResultsScreenStyle.Default));
        }

        [Test]
        public void SetKeepsItsScreens()
        {
            var sets = open();
            string id = sets.Edit("mine", s =>
            {
                s.Name = "Mine";
                s.SetEntry(RitsuInterfaceScreen.Gameplay, twoLayers("Mine"));
                s.SetEntry(RitsuInterfaceScreen.SongSelect, twoLayers("Mine"));
                s.PlayMenuStart = RitsuComponentVersion.Stable;
            });

            var set = open().Get(id)!;
            Assert.That(set.Gameplay!.Layers.Select(l => l.Name), Is.EqualTo(new[] { "Back", "Top" }));
            Assert.That(set.Gameplay.Layers[1].Hidden, Is.True);
            Assert.That(set.EntryFor(RitsuInterfaceScreen.SongSelect)!.Layers.Select(l => l.Readable().Single().info.Position),
                Is.EqualTo(new[] { new Vector2(10, 20), new Vector2(30, 40) }));
            Assert.That(set.PlayMenuStart, Is.EqualTo(RitsuComponentVersion.Stable));
        }
    }
}
