// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Linq;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using osu.Framework.Testing;
using osu.Game.LocalPriority;
using osu.Game.Offline;

namespace osu.Game.Tests.NonVisual
{
    public class RitsuProfileMigrationTest
    {
        [TestCase(false)]
        [TestCase(true)]
        public void TestLegacyDirectoryMigrationKeepsProfileIdsAndDoesNotRestoreDeletedProfiles(bool recoverBackup)
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuProfileMigrationTest));
            Guid id = Guid.NewGuid();
            writeLegacyDirectory(storage, id, recoverBackup);

            var store = new LocalProfileStore(storage);
            Assert.That(store.ActiveProfile?.Id, Is.EqualTo(id));
            Assert.That(store.Options.LocalMapsGivePerformance, Is.False);
            Assert.That(storage.Exists("ritsu/local-profiles/avatars/profile.png"), Is.True);
            Assert.That(storage.Exists("ritsu/local-profiles/beatmap-tags.json"), Is.True);
            Assert.That(storage.Exists("ritsu/local-profiles/profiles.json.bak"), Is.EqualTo(recoverBackup));
            Assert.That(storage.Exists("osu-local/profiles.json"), Is.True);

            if (recoverBackup)
            {
                using (var stream = storage.GetStream("ritsu/local-profiles/profiles.json", System.IO.FileAccess.Write, System.IO.FileMode.Truncate))
                    stream!.WriteByte((byte)'{');

                store = new LocalProfileStore(storage);
                Assert.That(store.ActiveProfile?.Id, Is.EqualTo(id));
                Assert.That(store.Options.LocalMapsGivePerformance, Is.False);
            }

            store.DeleteProfile(id);
            store.Flush();
            Assert.That(new LocalProfileStore(storage).GetProfiles(), Is.Empty);
        }

        [Test]
        public void TestMigrationKeepsPopulatedDestinationAndLegacyFiles()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuProfileMigrationTest));
            var store = new LocalProfileStore(storage);
            var kept = store.CreateDefaultProfile();
            store.Flush();
            Guid oldId = Guid.NewGuid();
            writeLegacyDirectory(storage, oldId, recoverBackup: false);

            var reopened = new LocalProfileStore(storage);
            Assert.That(reopened.GetProfiles().Select(p => p.Id), Is.EqualTo(new[] { kept.Id }));
            Assert.That(storage.Exists("osu-local/profiles.json"), Is.True);
        }

        private static void writeLegacyDirectory(TemporaryNativeStorage storage, Guid id, bool recoverBackup)
        {
            var data = new JObject
            {
                ["ActiveProfileId"] = id,
                ["Options"] = new JObject { ["LocalMapsGivePerformance"] = true },
                ["Profiles"] = new JArray(new JObject { ["Id"] = id, ["UserId"] = -100, ["Name"] = "Old" })
            };
            LocalDurableFile.WriteText(storage, "osu-local/profiles.json", recoverBackup ? "{" : data.ToString());
            if (recoverBackup)
                LocalDurableFile.WriteText(storage, "osu-local/profiles.json.bak", data.ToString());
            LocalDurableFile.WriteText(storage, "osu-local/avatars/profile.png", "avatar");
            LocalDurableFile.WriteText(storage, "osu-local/beatmap-tags.json", "{}");
        }

        [Test]
        public void TestLinkedStorageProtectsRitsuRecordings()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuProfileMigrationTest));
            var profiles = new RitsuProfileManager(storage, null!);
            Guid id = profiles.ActiveProfileId;
            Guid localScore = Guid.NewGuid();
            Guid externalScore = Guid.NewGuid();
            profiles.AssociateNewScore(localScore, id, "osu", 0, "[]", localPlay: true);
            profiles.AssociateNewScore(externalScore, id, "osu", 0, "[]");

            using var linked = new LocalProfileManager(new LocalProfileStore(storage), profiles, linkedStorage: true, migratingProfiles: false);
            using var isolated = new LocalProfileManager(new LocalProfileStore(storage), profiles, linkedStorage: false, migratingProfiles: false);
            Assert.That(linked.CanDeleteScore(id, localScore), Is.False);
            Assert.That(isolated.CanDeleteScore(id, localScore), Is.True);
            Assert.That(isolated.CanDeleteScore(id, externalScore), Is.False);
        }

        [Test]
        public void TestRankedProfileKeepsItsIdentityAndRejectsExistingScores()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuProfileMigrationTest));
            var store = new LocalProfileStore(storage);
            var profiles = new RitsuProfileManager(storage, null!);
            var local = store.CreateProfile("Player");
            profiles.EnsureProfile(local.Id, local.Name);
            var ranked = store.GetOrCreateRankedProfile(42, "Player");
            profiles.EnsureProfile(ranked.Id, ranked.Name, ranked: true);
            Assert.That(ranked.Id, Is.Not.EqualTo(local.Id));
            Assert.That(ranked.Name, Is.Not.EqualTo(local.Name));
            Assert.That(store.GetOrCreateRankedProfile(42, "Renamed account").Id, Is.EqualTo(ranked.Id));

            var externalScore = Guid.NewGuid();
            var playedScore = Guid.NewGuid();
            profiles.AssociateNewScore(externalScore, ranked.Id, "osu", 0, "[]");
            Assert.That(profiles.GetScoreProfileId(externalScore), Is.Null);
            Assert.That(profiles.AssignStoredScore(externalScore, ranked.Id), Is.False);
            Assert.That(profiles.TransferScore(externalScore, local.Id, ranked.Id), Is.False);

            profiles.AssociateNewScore(playedScore, ranked.Id, "osu", 0, "[]", localPlay: true);
            Assert.That(profiles.GetScoreProfileId(playedScore), Is.EqualTo(ranked.Id));
            Assert.That(profiles.TransferScore(playedScore, ranked.Id, local.Id), Is.False);

            using var manager = new LocalProfileManager(store, profiles, linkedStorage: false, migratingProfiles: false);
            manager.Delete(ranked.Id, deleteScores: true);
            profiles.DeleteProfile(ranked.Id);
            store.DeleteProfile(ranked.Id);
            store.Flush();

            var reopened = new LocalProfileStore(storage);
            Assert.That(reopened.GetProfile(ranked.Id)?.RankedOsuId, Is.EqualTo(42));
            Assert.That(reopened.GetOrCreateRankedProfile(42, "Player").Id, Is.EqualTo(ranked.Id));
            Assert.That(new RitsuProfileManager(storage, null!).GetScoreProfileId(playedScore), Is.EqualTo(ranked.Id));
        }

        [Test]
        public void TestMigrationKeepsProfileIdsAndExistingScoreAssociations()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuProfileMigrationTest));
            var oldProfiles = new RitsuProfileManager(storage, null!);
            Guid first = oldProfiles.ActiveProfileId;
            oldProfiles.AddProfile("Second");
            Guid second = oldProfiles.ActiveProfileId;
            oldProfiles.SetIncludeRelaxAutopilot(true);
            Guid scoreId = Guid.NewGuid();
            oldProfiles.AssociateNewScore(scoreId, first, "osu", 0, "[]");

            var profiles = new RitsuProfileManager(storage, null!);
            var store = new LocalProfileStore(storage);
            Assert.That(store.MigrateRitsuProfiles(profiles), Is.True);
            Assert.That(store.GetProfiles().Select(profile => profile.Id), Is.EqualTo(new[] { first, second }));
            Assert.That(store.ActiveProfile?.Id, Is.EqualTo(second));
            Assert.That(store.ActiveProfile?.IncludeRelaxAutopilot, Is.True);
            Assert.That(profiles.GetScoreProfileId(scoreId), Is.EqualTo(first));

            store.CompleteRitsuMigration();
            var reopened = new LocalProfileStore(storage);
            Assert.That(reopened.MigrateRitsuProfiles(new RitsuProfileManager(storage, null!)), Is.False);
            Assert.That(reopened.ActiveProfile?.Id, Is.EqualTo(second));
            Assert.That(reopened.GetProfiles().Count, Is.EqualTo(2));
        }
    }
}
