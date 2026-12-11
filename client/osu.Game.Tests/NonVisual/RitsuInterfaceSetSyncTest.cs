// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuInterfaceSetSyncTest
    {
        [TestCase(RitsuBuiltInSets.LAZER, false, false, false)]
        [TestCase(RitsuBuiltInSets.STABLE, true, true, false)]
        [TestCase(RitsuBuiltInSets.G0V0, false, false, true)]
        public void BuiltInSetsGiveTodaysOptions(string id, bool stable, bool legacyResults, bool v2Results)
        {
            using var storage = new TemporaryNativeStorage("ritsu-interface-sync");
            using var config = new OsuConfigManager(storage);
            var sets = new RitsuInterfaceSetStore(storage) { ActiveID = id };

            config.SetValue(OsuSetting.ToriiLegacyFooterUseSkin, !stable);
            config.SetValue(OsuSetting.ToriiLegacySongSelectFooter, true);
            config.SetValue(OsuSetting.ToriiStableResults, !legacyResults);
            config.SetValue(OsuSetting.UseV2ResultsScreen, !v2Results);

            var sync = new RitsuInterfaceSetSync(sets, config);

            assertOptions(config, stable, legacyResults, v2Results);
            Assert.That(sync.StableSwitch.Value, Is.EqualTo(id == RitsuBuiltInSets.STABLE));
        }

        [Test]
        public void PlayerSetDrivesTheOptions()
        {
            using var storage = new TemporaryNativeStorage("ritsu-interface-sync");
            using var config = new OsuConfigManager(storage);
            var sets = new RitsuInterfaceSetStore(storage);
            var sync = new RitsuInterfaceSetSync(sets, config);

            string id = sets.Edit(RitsuBuiltInSets.STABLE, set => set.Results = ResultsScreenStyle.V2);
            sets.ActiveID = id;

            assertOptions(config, true, false, true);
            Assert.That(sync.StableSwitch.Value, Is.False);

            sets.Edit(id, set => set.PlayMenuStart = RitsuComponentVersion.Lazer);
            assertOptions(config, false, false, true);
        }

        [Test]
        public void StableSwitchSwitchesSets()
        {
            using var storage = new TemporaryNativeStorage("ritsu-interface-sync");
            using var config = new OsuConfigManager(storage);
            var sets = new RitsuInterfaceSetStore(storage);
            var sync = new RitsuInterfaceSetSync(sets, config);

            Assert.That(sync.StableSwitch.Value, Is.False);
            sync.StableSwitch.Value = true;
            Assert.That(sets.ActiveID, Is.EqualTo(RitsuBuiltInSets.STABLE));

            sync.StableSwitch.Value = false;
            Assert.That(sets.ActiveID, Is.EqualTo(RitsuBuiltInSets.LAZER));

            sets.ActiveID = RitsuBuiltInSets.STABLE;
            Assert.That(sync.StableSwitch.Value, Is.True);

            sets.ActiveID = RitsuBuiltInSets.G0V0;
            Assert.That(sync.StableSwitch.Value, Is.False);
            Assert.That(sets.ActiveID, Is.EqualTo(RitsuBuiltInSets.G0V0));
        }

        [Test]
        public void SetOptionsStayInMemoryWhenOtherSettingsAreSaved()
        {
            using var storage = new TemporaryNativeStorage("ritsu-interface-sync");
            using var config = new OsuConfigManager(storage);
            var sets = new RitsuInterfaceSetStore(storage);
            config.SetValue(OsuSetting.ToriiLegacyFooterUseSkin, false);
            config.SetValue(OsuSetting.ToriiLegacySongSelectFooter, true);
            config.SetValue(OsuSetting.ToriiStableResults, false);
            config.SetValue(OsuSetting.UseV2ResultsScreen, true);

            var sync = new RitsuInterfaceSetSync(sets, config);
            sync.StableSwitch.Value = true;
            assertOptions(config, true, true, false);
            Assert.That(config.Save(), Is.True);

            using var reopened = new OsuConfigManager(storage);
            Assert.That(reopened.Get<bool>(OsuSetting.ToriiLegacyFooterUseSkin), Is.False);
            Assert.That(reopened.Get<bool>(OsuSetting.ToriiLegacySongSelectFooter), Is.True);
            Assert.That(reopened.Get<bool>(OsuSetting.ToriiStableResults), Is.False);
            Assert.That(reopened.Get<bool>(OsuSetting.UseV2ResultsScreen), Is.True);
        }

        private static void assertOptions(OsuConfigManager config, bool stable, bool legacyResults, bool v2Results)
        {
            Assert.That(config.Get<bool>(OsuSetting.ToriiLegacyFooterUseSkin), Is.EqualTo(stable));
            Assert.That(config.Get<bool>(OsuSetting.ToriiLegacySongSelectFooter), Is.False);
            Assert.That(config.Get<bool>(OsuSetting.ToriiStableResults), Is.EqualTo(legacyResults));
            Assert.That(config.Get<bool>(OsuSetting.UseV2ResultsScreen), Is.EqualTo(v2Results));
        }
    }
}
