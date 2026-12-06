// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Framework.Testing;
using osu.Game.Screens.Play.HUD;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>Ritsu: each screen keeps its own interface versions (Interface Workshop, part 1a).</summary>
    [TestFixture]
    public class RitsuInterfaceScreensTest
    {
        private TemporaryNativeStorage storage = null!;

        [SetUp]
        public void SetUp() => storage = new TemporaryNativeStorage("ritsu-interface-screens");

        [TearDown]
        public void TearDown() => storage.Dispose();

        private static RitsuInterfaceVersion version() => RitsuInterfaceVersion.CreateFrom("Mine", new Dictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]>
        {
            [RitsuInterfaceZone.SharedHud] = new[] { new SerialisedDrawableInfo { Type = typeof(DefaultScoreCounter) } },
        });

        [Test]
        public void SongSelectVersionsLiveInTheirOwnFolder()
        {
            var songSelect = new RitsuInterfaceStore(storage, RitsuInterfaceScreen.SongSelect);
            var saved = version();
            songSelect.Save(saved);

            Assert.That(songSelect.Screen, Is.EqualTo(RitsuInterfaceScreen.SongSelect));
            Assert.That(storage.GetStorageForDirectory("ritsu/interfaces/song-select").GetFiles(".").Any(f => f.Contains(saved.ID)), Is.True);
            Assert.That(new RitsuInterfaceStore(storage, RitsuInterfaceScreen.Gameplay).Versions, Is.Empty);
        }

        [Test]
        public void GameplayStoreIsUnchanged()
        {
            var gameplay = new RitsuInterfaceStore(storage);
            var saved = version();
            gameplay.Save(saved);

            Assert.That(gameplay.Screen, Is.EqualTo(RitsuInterfaceScreen.Gameplay));
            Assert.That(storage.GetStorageForDirectory("ritsu/interfaces/gameplay").GetFiles(".").Any(f => f.Contains(saved.ID)), Is.True);
            Assert.That(new RitsuInterfaceStore(storage, RitsuInterfaceScreen.SongSelect).Versions, Is.Empty);
        }

        [Test]
        public void SongSelectContainerMapsToItsZone()
        {
            var zone = RitsuInterfaceZones.Of(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.SongSelect));

            Assert.That(zone, Is.EqualTo(RitsuInterfaceZone.SongSelect));
            Assert.That(RitsuInterfaceZones.For(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.SongSelect)), Is.Null);
            Assert.That(RitsuInterfaceZones.ScreenOf(RitsuInterfaceZone.SongSelect), Is.EqualTo(RitsuInterfaceScreen.SongSelect));
            Assert.That(RitsuInterfaceZones.ScreenOf(RitsuInterfaceZone.Playfield), Is.EqualTo(RitsuInterfaceScreen.Gameplay));
        }

        [Test]
        public void GameplayLayoutsIgnoreSongSelect()
        {
            var store = new RitsuInterfaceStore(storage);
            var saved = version();
            store.Save(saved);
            store.ActiveID = saved.ID;

            var layouts = new RitsuInterfaceLayouts(store, new Bindable<bool>());

            Assert.That(layouts.CreateLayout(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.SongSelect), null!, null), Is.Null);
        }

        [Test]
        public void LayoutSetRoutesZonesToTheirScreen()
        {
            var set = new RitsuInterfaceLayoutSet(
                new RitsuInterfaceLayouts(new RitsuInterfaceStore(storage), new Bindable<bool>()),
                new RitsuInterfaceLayouts(new RitsuInterfaceStore(storage, RitsuInterfaceScreen.SongSelect), new Bindable<bool>()));

            Assert.That(set.For(RitsuInterfaceZone.SongSelect), Is.SameAs(set.SongSelect));
            Assert.That(set.For(RitsuInterfaceZone.RulesetHud), Is.SameAs(set.Gameplay));
        }

        [Test]
        public void SongSelectLayoutBuildsFromItsVersion()
        {
            var store = new RitsuInterfaceStore(storage, RitsuInterfaceScreen.SongSelect);
            var saved = version();
            store.Save(saved);
            store.ActiveID = saved.ID;

            var layouts = new RitsuInterfaceLayouts(store, new Bindable<bool>());
            var layout = layouts.CreateLayout(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.SongSelect), null!, null);

            Assert.That(layout, Is.Not.Null);
            Assert.That(layout!.Children.Count, Is.EqualTo(1));
            Assert.That(layouts.CreateLayout(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.MainHUDComponents), null!, null), Is.Null);
        }
    }
}
