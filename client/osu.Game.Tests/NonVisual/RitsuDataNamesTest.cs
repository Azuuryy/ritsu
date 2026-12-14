// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.IO;
using osu.Game.Offline;
using osu.Game.Skinning;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuDataNamesTest
    {
        private TemporaryNativeStorage storage = null!;

        [SetUp]
        public void SetUp() => storage = new TemporaryNativeStorage($"ritsu-data-names-{Guid.NewGuid():N}");

        [TearDown]
        public void TearDown() => storage.Dispose();

        private void write(string path, string text)
        {
            File.WriteAllText(storage.GetFullPath(path, true), text);
        }

        private byte[] read(string path) => File.ReadAllBytes(storage.GetFullPath(path));

        private bool exists(string path) => File.Exists(storage.GetFullPath(path));

        [Test]
        public void TestOwnStorageCopiesToriiIniOnce()
        {
            write("torii.ini", "ForceSDL3 = 1\nToken = test-token\n");
            byte[] legacy = read("torii.ini");

            using (var config = new OsuConfigManager(storage))
                Assert.That(config.Get<bool>(OsuSetting.ForceSDL3), Is.True);

            Assert.That(exists("ritsu.ini"), Is.True);
            Assert.That(read("torii.ini"), Is.EqualTo(legacy));
        }

        [Test]
        public void TestOwnStorageWithRitsuIniIgnoresToriiIni()
        {
            write("ritsu.ini", "ForceSDL3 = 0\n");
            write("torii.ini", "ForceSDL3 = 1\nToken = test-token\n");
            byte[] legacy = read("torii.ini");

            using (var config = new OsuConfigManager(storage))
                Assert.That(config.Get<bool>(OsuSetting.ForceSDL3), Is.False);

            Assert.That(read("torii.ini"), Is.EqualTo(legacy));
        }

        [Test]
        public void TestLinkedStorageKeepsToriiIniAndCreatesNoRitsuIni()
        {
            using var host = new HeadlessGameHost("ritsu-data-names-linked");
            using var defaultStorage = new TemporaryNativeStorage($"ritsu-data-names-default-{Guid.NewGuid():N}");
            using var linkedFolder = new TemporaryNativeStorage($"ritsu-data-names-linked-{Guid.NewGuid():N}");

            // the same way the first-run wizard links a folder: the path is stored, and OsuStorage points at it on start.
            new OsuStorage(host, defaultStorage).ChangeDataPath(linkedFolder.GetFullPath("."));
            var linked = new OsuStorage(host, defaultStorage);

            Assert.That(RitsuDataNames.IsLinkedStorage(linked), Is.True);
            Assert.That(RitsuDataNames.ConfigFileName(linked), Is.EqualTo("torii.ini"));

            File.WriteAllText(linkedFolder.GetFullPath("torii.ini"), "ForceSDL3 = 1\nToken = test-token\n");

            using (var config = new OsuConfigManager(linked))
                Assert.That(config.Get<bool>(OsuSetting.ForceSDL3), Is.True);

            Assert.That(File.Exists(linkedFolder.GetFullPath("ritsu.ini")), Is.False);
            Assert.That(File.Exists(linkedFolder.GetFullPath("torii.ini")), Is.True);
            Assert.That(Directory.Exists(linkedFolder.GetFullPath("ritsu")), Is.False);
        }

        [Test]
        public void TestRenameKeepsExistingProfile()
        {
            var pinned = Guid.NewGuid();
            write("torii.ini", "ForceSDL3 = 1\nToken = test-token\n");
            write("torii/pinned-skins.json", $"[\"{pinned}\"]");
            write("torii-difficulty-recalc.journal", "osu:20260621\n" + Guid.NewGuid() + "\n");

            byte[] legacyConfig = read("torii.ini");
            byte[] legacyPinned = read("torii/pinned-skins.json");
            byte[] legacyJournal = read("torii-difficulty-recalc.journal");

            using (var config = new OsuConfigManager(storage))
                Assert.That(config.Get<bool>(OsuSetting.ForceSDL3), Is.True);

            RitsuDataNames.MigrateSidecarFile(storage, "pinned-skins.json");
            RitsuDataNames.MigrateRecalcJournal(storage);

            Assert.That(read("torii.ini"), Is.EqualTo(legacyConfig));
            Assert.That(read("torii/pinned-skins.json"), Is.EqualTo(legacyPinned));
            Assert.That(read("torii-difficulty-recalc.journal"), Is.EqualTo(legacyJournal));

            Assert.That(read("ritsu/pinned-skins.json"), Is.EqualTo(legacyPinned));
            Assert.That(read("ritsu-difficulty-recalc.journal"), Is.EqualTo(legacyJournal));

            var skins = new PinnedSkinsStore(storage);
            Assert.That(skins.IsPinned(pinned), Is.True);
        }

        [Test]
        public void TestOwnSidecarCopiesLegacyFileOnce()
        {
            var pinned = Guid.NewGuid();
            write("torii/pinned-skins.json", $"[\"{pinned}\"]");

            RitsuDataNames.MigrateSidecarFile(storage, "pinned-skins.json");
            Assert.That(exists("ritsu/pinned-skins.json"), Is.True);

            // a Ritsu-named file that already exists wins: the legacy one is not copied over it.
            write("ritsu/pinned-skins.json", "[]");
            write("torii/pinned-skins.json", $"[\"{Guid.NewGuid()}\"]");
            RitsuDataNames.MigrateSidecarFile(storage, "pinned-skins.json");

            Assert.That(read("ritsu/pinned-skins.json"), Is.EqualTo(System.Text.Encoding.UTF8.GetBytes("[]")));
        }

        [Test]
        public void TestLinkedSidecarIsNotMigrated()
        {
            using var host = new HeadlessGameHost("ritsu-data-names-linked-sidecar");
            using var defaultStorage = new TemporaryNativeStorage($"ritsu-data-names-default-{Guid.NewGuid():N}");
            using var linkedFolder = new TemporaryNativeStorage($"ritsu-data-names-linked-{Guid.NewGuid():N}");

            new OsuStorage(host, defaultStorage).ChangeDataPath(linkedFolder.GetFullPath("."));
            var linked = new OsuStorage(host, defaultStorage);

            Directory.CreateDirectory(linkedFolder.GetFullPath("torii"));
            File.WriteAllText(linkedFolder.GetFullPath("torii/pinned-skins.json"), "[]");

            RitsuDataNames.MigrateSidecarFile(linked, "pinned-skins.json");
            RitsuDataNames.MigrateRecalcJournal(linked);

            Assert.That(Directory.Exists(linkedFolder.GetFullPath("ritsu")), Is.False);
            Assert.That(File.Exists(linkedFolder.GetFullPath("ritsu-difficulty-recalc.journal.migrated")), Is.False);
            Assert.That(RitsuDataNames.RecalcJournalName(linked), Is.EqualTo("torii-difficulty-recalc.journal"));
            Assert.That(RitsuDataNames.SidecarFolderName(linked), Is.EqualTo("torii"));
        }

        [Test]
        public void TestStaleLegacyJournalIsNotResurrected()
        {
            write("torii-difficulty-recalc.journal", "osu:20260621\n");

            RitsuDataNames.MigrateRecalcJournal(storage);
            Assert.That(exists("ritsu-difficulty-recalc.journal"), Is.True);
            Assert.That(exists("ritsu-difficulty-recalc.journal.migrated"), Is.True);

            // the Ritsu journal is deleted when a run completes; the legacy file stays where it is and must not come back.
            File.Delete(storage.GetFullPath("ritsu-difficulty-recalc.journal"));
            RitsuDataNames.MigrateRecalcJournal(storage);

            Assert.That(exists("ritsu-difficulty-recalc.journal"), Is.False);
            Assert.That(exists("torii-difficulty-recalc.journal"), Is.True);
        }

        [Test]
        public void TestPathRuleForLinkedFolders()
        {
            Assert.That(RitsuDataNames.IsLinkedPath(null, true), Is.False);
            Assert.That(RitsuDataNames.IsLinkedPath(string.Empty, true), Is.False);
            Assert.That(RitsuDataNames.IsLinkedPath(@"C:\lazer", false), Is.False);
            Assert.That(RitsuDataNames.IsLinkedPath(@"C:\lazer", true), Is.True);
        }

        [Test]
        public void TestVulkanMarkerNames()
        {
            Assert.That(RitsuDataNames.VulkanMarkerName(false), Is.EqualTo(".ritsu-vulkan-session"));
            Assert.That(RitsuDataNames.VulkanMarkerName(true), Is.EqualTo(".torii-vulkan-session"));
        }

        [Test]
        public void TestOwnStorageNames()
        {
            Assert.That(RitsuDataNames.IsOwnStorage(storage), Is.True);
            Assert.That(RitsuDataNames.ConfigFileName(storage), Is.EqualTo("ritsu.ini"));
            Assert.That(RitsuDataNames.SidecarFolderName(storage), Is.EqualTo("ritsu"));
            Assert.That(RitsuDataNames.RecalcJournalName(storage), Is.EqualTo("ritsu-difficulty-recalc.journal"));
        }
    }
}
