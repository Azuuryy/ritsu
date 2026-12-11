// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Screens.Play.HUD;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>Ritsu: the one-time conversion of saved versions and display options into interface sets (part 2a).</summary>
    [TestFixture]
    public class RitsuInterfaceSetConversionTest
    {
        private TemporaryNativeStorage storage = null!;

        [SetUp]
        public void SetUp() => storage = new TemporaryNativeStorage("ritsu-interface-conversion");

        [TearDown]
        public void TearDown() => storage.Dispose();

        private static RitsuInterfaceVersion version(string name) => RitsuInterfaceVersion.CreateFrom(name, new Dictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]>
        {
            [RitsuInterfaceZone.SharedHud] = new[] { new SerialisedDrawableInfo { Type = typeof(DefaultScoreCounter) } },
        });

        private string folder(RitsuInterfaceScreen screen) => screen == RitsuInterfaceScreen.SongSelect ? "ritsu/interfaces/song-select" : "ritsu/interfaces/gameplay";

        private RitsuInterfaceVersion writeOld(RitsuInterfaceScreen screen, string name, bool active = false)
        {
            var saved = version(name);
            File.WriteAllText(storage.GetFullPath($"{folder(screen)}/{saved.ID}.json", true), JsonConvert.SerializeObject(saved, Formatting.Indented));

            if (active)
                File.WriteAllText(storage.GetFullPath($"{folder(screen)}/active.json", true), JsonConvert.SerializeObject(new { ID = saved.ID }));

            return saved;
        }

        private RitsuInterfaceSetStore convert(bool stable = false, bool legacyFooter = false, ResultsScreenStyle results = ResultsScreenStyle.Default)
        {
            var sets = new RitsuInterfaceSetStore(storage);
            RitsuInterfaceSetConversion.Run(storage, sets, new RitsuInterfaceSetConversion.OldOptions(stable, legacyFooter, results));
            return sets;
        }

        private static IEnumerable<RitsuInterfaceSet> playerSets(RitsuInterfaceSetStore sets) => sets.Sets.Where(s => !s.IsBuiltIn);

        [TestCase(false, ResultsScreenStyle.Default, RitsuBuiltInSets.LAZER)]
        [TestCase(true, ResultsScreenStyle.Legacy, RitsuBuiltInSets.STABLE)]
        [TestCase(false, ResultsScreenStyle.V2, RitsuBuiltInSets.G0V0)]
        [TestCase(true, ResultsScreenStyle.Legacy, RitsuBuiltInSets.STABLE, true)]
        public void ConversionPicksTheMatchingBuiltInSet(bool stable, ResultsScreenStyle results, string expected, bool legacyFooter = false)
        {
            var sets = convert(stable, legacyFooter, results);

            Assert.That(sets.ActiveID, Is.EqualTo(expected));
            Assert.That(playerSets(sets), Is.Empty);
            Assert.That(new RitsuInterfaceSetStore(storage).ActiveID, Is.EqualTo(expected));
        }

        [Test]
        public void ConversionCreatesMyInterfaceForOtherCombinations()
        {
            var sets = convert(stable: true, results: ResultsScreenStyle.V2);

            var mine = sets.Active;
            Assert.That(mine.IsBuiltIn, Is.False);
            Assert.That(mine.Name, Is.EqualTo("My interface"));
            Assert.That(mine.PlayMenuStart, Is.EqualTo(RitsuComponentVersion.Stable));
            Assert.That(mine.Results, Is.EqualTo(ResultsScreenStyle.V2));
            Assert.That(mine.PlayMenu, Is.Null);
            Assert.That(mine.Gameplay, Is.Null);
        }

        [Test]
        public void ConversionKeepsLegacyFooterAsALayout()
        {
            var sets = convert(legacyFooter: true);

            var mine = sets.Active;
            Assert.That(mine.Name, Is.EqualTo("My interface"));
            Assert.That(mine.PlayMenuStart, Is.EqualTo(RitsuComponentVersion.Lazer));

            var frames = mine.PlayMenu!.Layers.SelectMany(l => l.Readable()).Select(e => e.info)
                             .Where(i => i.Type == typeof(RitsuMainComponent)).ToArray();
            var applied = frames.Select(f =>
            {
                var frame = new RitsuMainComponent();
                frame.ApplySerialisedInfo(f);
                return frame;
            }).ToArray();
            Assert.That(applied.Select(f => f.ComponentID.Value), Is.EquivalentTo(new[] { RitsuSongSelectComponents.FOOTER, RitsuSongSelectComponents.BACK_BUTTON }));
            Assert.That(applied.Select(f => f.Version.Value), Is.All.EqualTo(RitsuComponentVersion.Stable));
        }

        [Test]
        public void LegacyFooterCompletesAnOldLayoutWithoutFooterFrames()
        {
            writeOld(RitsuInterfaceScreen.SongSelect, "Mine", active: true);

            var sets = convert(legacyFooter: true);

            var mine = sets.Active;
            Assert.That(mine.Name, Is.EqualTo("My interface"));
            Assert.That(mine.PlayMenu!.Layers.SelectMany(l => l.Readable()).Count(e => e.info.Type != typeof(RitsuMainComponent)), Is.EqualTo(1), "the old element is kept");

            var applied = mine.PlayMenu.Layers.SelectMany(l => l.Readable()).Select(e => e.info).Where(i => i.Type == typeof(RitsuMainComponent)).Select(f =>
            {
                var frame = new RitsuMainComponent();
                frame.ApplySerialisedInfo(f);
                return frame;
            }).ToArray();
            Assert.That(applied.Select(f => f.ComponentID.Value), Is.EquivalentTo(new[] { RitsuSongSelectComponents.FOOTER, RitsuSongSelectComponents.BACK_BUTTON }));
            Assert.That(applied.Select(f => f.Version.Value), Is.All.EqualTo(RitsuComponentVersion.Stable));
        }

        [Test]
        public void ConversionRunsOnceEvenIfTheSettingIsLost()
        {
            writeOld(RitsuInterfaceScreen.SongSelect, "Mine", active: true);
            var options = new RitsuInterfaceSetConversion.OldOptions(false, false, ResultsScreenStyle.Default);

            var sets = new RitsuInterfaceSetStore(storage);
            Assert.That(RitsuInterfaceSetConversion.RunOnce(storage, sets, false, options), Is.True);
            int count = sets.Sets.Count;
            string active = sets.ActiveID;

            // Another linked folder's settings, without the "converted" value.
            var reopened = new RitsuInterfaceSetStore(storage);
            Assert.That(RitsuInterfaceSetConversion.RunOnce(storage, reopened, false, options), Is.False);
            Assert.That(reopened.Sets, Has.Count.EqualTo(count));
            Assert.That(reopened.ActiveID, Is.EqualTo(active));
        }

        [Test]
        public void ConversionDoneBeforeTheMarkerIsNotRunAgain()
        {
            writeOld(RitsuInterfaceScreen.SongSelect, "Mine", active: true);
            var options = new RitsuInterfaceSetConversion.OldOptions(false, false, ResultsScreenStyle.Default);

            var sets = new RitsuInterfaceSetStore(storage);
            Assert.That(RitsuInterfaceSetConversion.RunOnce(storage, sets, true, options), Is.False);
            Assert.That(playerSets(sets), Is.Empty);
            Assert.That(RitsuInterfaceSetConversion.RunOnce(storage, new RitsuInterfaceSetStore(storage), false, options), Is.False, "the earlier conversion is now marked");
        }

        [Test]
        public void ConversionTurnsVersionsIntoSets()
        {
            writeOld(RitsuInterfaceScreen.Gameplay, "Competition", active: true);
            writeOld(RitsuInterfaceScreen.Gameplay, "Relaxed");
            writeOld(RitsuInterfaceScreen.SongSelect, "Song Select");

            var sets = convert(stable: true, results: ResultsScreenStyle.Legacy);

            Assert.That(playerSets(sets).Select(s => s.Name), Is.EquivalentTo(new[] { "Competition", "Relaxed", "Song Select", "My interface" }));
            Assert.That(sets.Get(playerSets(sets).Single(s => s.Name == "Relaxed").ID)!.Gameplay, Is.Not.Null);
            Assert.That(playerSets(sets).Single(s => s.Name == "Song Select").PlayMenu, Is.Not.Null);
            Assert.That(playerSets(sets).Single(s => s.Name == "Song Select").PlayMenuStart, Is.EqualTo(RitsuComponentVersion.Stable));

            var mine = sets.Active;
            Assert.That(mine.Name, Is.EqualTo("My interface"));
            Assert.That(mine.Gameplay, Is.Not.Null);
            Assert.That(mine.PlayMenu, Is.Null);
            Assert.That(mine.Results, Is.EqualTo(ResultsScreenStyle.Legacy));
        }

        [Test]
        public void ConversionLeavesOldFoldersUntouched()
        {
            writeOld(RitsuInterfaceScreen.Gameplay, "Competition", active: true);
            writeOld(RitsuInterfaceScreen.SongSelect, "Song Select", active: true);

            var before = snapshot();
            convert();

            Assert.That(snapshot(), Is.EqualTo(before));
        }

        private Dictionary<string, string> snapshot() => new[] { RitsuInterfaceScreen.Gameplay, RitsuInterfaceScreen.SongSelect }
                                                         .SelectMany(s => Directory.GetFiles(storage.GetFullPath(folder(s))))
                                                         .ToDictionary(f => f, File.ReadAllText);
    }
}
