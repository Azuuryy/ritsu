using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Utils;

namespace osu.Game.Tests.NonVisual
{
    public class PerfectPerformanceWarmupTest
    {
        [Test]
        public void TestWorkerStoresCompleteEntriesAndSkipsThemOnRestart()
        {
            using var storage = new TemporaryNativeStorage($"pp-{Guid.NewGuid():N}");
            string database = storage.GetFullPath("perfect-pp.db", true);
            var ruleset = new OsuRuleset();

            // a library file and one whose content no longer matches its MD5.
            byte[] bytes;
            using (var stream = osu.Game.Tests.Resources.TestResources.OpenResource("Soleily - Renatus (Gamu) [Insane].osu"))
            using (var memory = new System.IO.MemoryStream())
            {
                stream.CopyTo(memory);
                bytes = memory.ToArray();
            }

            string path = storage.GetFullPath("map.osu", true);
            System.IO.File.WriteAllBytes(path, bytes);
            string md5 = Convert.ToHexStringLower(System.Security.Cryptography.MD5.HashData(bytes));
            string sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
            var job = new PerfectPerformanceWorker.Job(database, false, 7, new[]
            {
                new PerfectPerformanceWorker.Map(sha, md5, path),
                new PerfectPerformanceWorker.Map("changed", "0123", path),
            });

            var lines = new List<string>();
            PerfectPerformanceWorker.Calculate(job, ruleset, new PerfectPerformanceStorage(database), lines.Add, System.Threading.CancellationToken.None, workers: 2);
            Assert.That(lines.Last(l => l.StartsWith(PerfectPerformanceWorker.PROGRESS_PREFIX, StringComparison.Ordinal)), Is.EqualTo($"{PerfectPerformanceWorker.PROGRESS_PREFIX}16 16 8"),
                "every variant is counted, and the changed file is unavailable");

            var cache = new PerfectPerformanceStorage(database);
            foreach (var mods in PerfectPerformanceWarmup.CreateVariants(ruleset.RulesetInfo, false))
            {
                string key = BeatmapDifficultyCache.CreateStablePerformanceKey(7, "osu", sha, BeatmapDifficultyCache.CreatePerfectPerformanceModKey(mods));
                var entry = cache.ReadEntry(key);
                Assert.That(entry?.Stars, Is.Not.Null);
                Assert.That(PerfectPerformanceAttributes.Deserialize(entry!.Value.Attributes!, ruleset), Is.Not.Null);

                // the same value as a calculation in the game.
                var working = new FlatWorkingBeatmap(osu.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(new osu.Game.IO.LineBufferedReader(new System.IO.MemoryStream(bytes)))
                                                                         .Decode(new osu.Game.IO.LineBufferedReader(new System.IO.MemoryStream(bytes))));
                working.BeatmapInfo.Ruleset = ruleset.RulesetInfo;
                var expected = BeatmapDifficultyCache.CalculatePerfect(ruleset, new BeatmapDifficultyCache.PlayableCachedWorkingBeatmap(working), working.BeatmapInfo,
                    mods.Select(m => m.DeepClone()).ToArray(), default);
                Assert.That(entry.Value.PP, Is.EqualTo(expected.PerformanceAttributes!.Total));
            }

            lines.Clear();
            PerfectPerformanceWorker.Calculate(job with { Maps = new[] { job.Maps[0] } }, ruleset, cache, lines.Add, System.Threading.CancellationToken.None, workers: 2);
            Assert.That(lines.Last(l => l.StartsWith(PerfectPerformanceWorker.PROGRESS_PREFIX, StringComparison.Ordinal)), Is.EqualTo($"{PerfectPerformanceWorker.PROGRESS_PREFIX}8 8 0"),
                "a restarted worker finds every variant already stored");
        }

        [Test]
        public void TestWorkerRunnerReportsProgressFailuresAndPauses()
        {
            if (!OperatingSystem.IsWindows())
                Assert.Ignore("Uses cmd.exe as a stand-in worker.");

            static System.Diagnostics.Process? command(string arguments) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c " + arguments)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            });

            Assert.That(PerfectPerformanceWorkerRunner.TryParseProgress($"{PerfectPerformanceWorker.PROGRESS_PREFIX}12 40 3", out int done, out int unavailable), Is.True);
            Assert.That((done, unavailable), Is.EqualTo((12, 3)));
            Assert.That(PerfectPerformanceWorkerRunner.TryParseProgress("other output", out _, out _), Is.False);

            // a worker that cannot start: the precalculation falls back to the game.
            Assert.That(new PerfectPerformanceWorkerRunner("job") { StartProcess = (_, _) => null }.RunAsync(default).GetAwaiter().GetResult(), Is.False);

            // a worker that completes, writing its progress.
            var reports = new List<(int, int)>();
            var completing = new PerfectPerformanceWorkerRunner("job") { StartProcess = (_, _) => command($"echo {PerfectPerformanceWorker.PROGRESS_PREFIX}8 8 1") };
            completing.ProgressChanged += (d, u) => { lock (reports) reports.Add((d, u)); };
            Assert.That(completing.RunAsync(default).GetAwaiter().GetResult(), Is.True);
            Assert.That(reports, Does.Contain((8, 1)));

            // a worker that fails.
            Assert.Throws<InvalidOperationException>(() => new PerfectPerformanceWorkerRunner("job") { StartProcess = (_, _) => command("exit 3") }.RunAsync(default).GetAwaiter().GetResult());

            // a worker stopped by gameplay, then started again once gameplay ends.
            int starts = 0;
            bool playing = false;
            var pausing = new PerfectPerformanceWorkerRunner("job")
            {
                IsPaused = () => Volatile.Read(ref playing),
                StartProcess = (_, _) => ++starts == 1 ? command("ping -n 30 127.0.0.1 > nul") : command("exit 0"),
            };
            pausing.ProcessChanged += process =>
            {
                if (process != null && starts == 1)
                    Volatile.Write(ref playing, true);
            };
            pausing.Paused += () => Volatile.Write(ref playing, false);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Assert.That(pausing.RunAsync(default).GetAwaiter().GetResult(), Is.True);
            Assert.That(starts, Is.EqualTo(2), "stopped for gameplay, then started again");
            Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(10), "the long-running worker was stopped rather than waited for");
        }

        [TestCase(false, 8)]
        [TestCase(true, 36)]
        public void TestStandardVariants(bool full, int count)
        {
            var presets = PerfectPerformanceWarmup.CreateVariants(new OsuRuleset().RulesetInfo, full).ToArray();
            Assert.That(presets, Has.Length.EqualTo(count));
            Assert.That(presets.Select(mods => string.Join(",", mods.Select(mod => mod.Acronym).OrderBy(a => a))).Distinct().Count(), Is.EqualTo(count));
            Assert.That(presets.All(mods => mods.Count(m => m is ModHardRock or ModEasy) <= 1
                && mods.Count(m => m is ModDoubleTime or ModHalfTime) <= 1), Is.True);
            Assert.That(presets.SelectMany(mods => mods).All(mod => mod.UsesDefaultConfiguration), Is.True, "base mods only, with their default settings");
            Assert.That(presets.Select(mods => ModUtils.CalculateRateWithMods(mods)).Distinct(), Is.EquivalentTo(full ? new[] { 0.75, 1d, 1.5 } : new[] { 1d, 1.5 }));

            var groups = PerfectPerformanceWarmup.GroupVariantsForConversion(presets, full).ToArray();
            Assert.That(groups, Has.Length.EqualTo(full ? 3 : 2), "one converted beatmap per difficulty mod (none, HR, EZ)");
            Assert.That(groups.All(group => group.SkipWhile(mods => !mods.Any(m => m is ModHidden)).All(mods => mods.Any(m => m is ModHidden))), Is.True,
                "Hidden variants come last in each group");
        }

        [Test]
        public void TestAutomaticVariantsUseOnlyDefaultModsAndSettings()
        {
            var presets = PerfectPerformanceWarmup.CreateVariants(new OsuRuleset().RulesetInfo, false).ToArray();
            Assert.That(presets.SelectMany(mods => mods).Select(mod => mod.Acronym).Distinct(), Is.EquivalentTo(new[] { "HD", "DT", "HR" }));
            Assert.That(presets.SelectMany(mods => mods).OfType<ModDoubleTime>().All(mod => mod.SpeedChange.IsDefault), Is.True);
        }

        [Test]
        public void TestAutomaticCompletionMarkerIsScopedToLibraryAndVersion()
        {
            using var storage = new TemporaryNativeStorage($"pp-{Guid.NewGuid():N}");
            string path = storage.GetFullPath("perfect-pp.db", true);
            string marker = BeatmapDifficultyCache.CreateStablePerformanceKey(1, "osu", "library", "automatic-grid-v1");
            var cache = new PerfectPerformanceStorage(path);
            Assert.That(cache.HasMarker(marker), Is.False);
            cache.SaveMarker(marker);

            cache = new PerfectPerformanceStorage(path);
            Assert.That(cache.HasMarker(marker), Is.True);
            Assert.That(cache.HasMarker(BeatmapDifficultyCache.CreateStablePerformanceKey(2, "osu", "library", "automatic-grid-v1")), Is.False);
            Assert.That(cache.HasMarker(BeatmapDifficultyCache.CreateStablePerformanceKey(1, "osu", "other-library", "automatic-grid-v1")), Is.False);
        }

        [Test]
        public void TestClearRemovesValuesAndMarkersButNotTheJsonImport()
        {
            using var storage = new TemporaryNativeStorage($"pp-{Guid.NewGuid():N}");
            string path = storage.GetFullPath("perfect-pp.db", true);
            string key = BeatmapDifficultyCache.CreateStablePerformanceKey(1, "osu", "first", "[]");
            string marker = BeatmapDifficultyCache.CreateStablePerformanceKey(1, "osu", "library", "automatic-grid-v2");
            var cache = new PerfectPerformanceStorage(path);
            cache.ImportJson(() => new Dictionary<string, double>());
            cache.Save(new Dictionary<string, double> { [key] = 123 });
            cache.SaveMarker(marker);

            cache.Clear();

            Assert.That(cache.Read(key), Is.Null);
            Assert.That(cache.HasMarker(marker), Is.False, "the automatic precalculation runs again");
            Assert.That(cache.HasMarker("json-v2"), Is.True, "an old JSON cache is not imported again");
        }

        [Test]
        public void TestLegacyCacheAddsExactPreviewAndPreservesExistingPP()
        {
            using var storage = new TemporaryNativeStorage($"pp-{Guid.NewGuid():N}");
            string path = storage.GetFullPath("perfect-pp.db", true);
            string key = BeatmapDifficultyCache.CreateStablePerformanceKey(1, "osu", "first", "[]");
            string preset = PerfectPerformanceStorage.Preset(new[] { "1", "1", "osu", "unused", "[]" });

            SQLitePCL.Batteries_V2.Init();
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    CREATE TABLE performance (key TEXT PRIMARY KEY, preset TEXT NOT NULL, pp REAL NOT NULL);
                    INSERT INTO performance (key, preset, pp) VALUES ($key, $preset, 120.5);
                    """;
                command.Parameters.AddWithValue("$key", key);
                command.Parameters.AddWithValue("$preset", preset);
                command.ExecuteNonQuery();
            }

            var cache = new PerfectPerformanceStorage(path);
            Assert.That(cache.ReadEntry(key), Is.EqualTo(new PerfectPerformanceStorage.Entry(120.5)));
            cache.Save(new Dictionary<string, PerfectPerformanceStorage.Entry> { [key] = new PerfectPerformanceStorage.Entry(999, 4.012345678901234, 416) });
            cache.Save(new Dictionary<string, double> { [key] = 999 });

            cache = new PerfectPerformanceStorage(path);
            var expected = new PerfectPerformanceStorage.Entry(120.5, 4.012345678901234, 416);
            Assert.That(cache.ReadEntry(key), Is.EqualTo(expected));
            Assert.That(cache.ReadPreset(preset)[key], Is.EqualTo(expected));
            Assert.That(cache.ReadEntry(key)?.Preview, Is.EqualTo(new StarDifficulty(expected.Stars!.Value, 416)));
        }

        [Test]
        public void TestAttributesAreAddedToExistingEntriesOnce()
        {
            using var storage = new TemporaryNativeStorage($"pp-{Guid.NewGuid():N}");
            string path = storage.GetFullPath("perfect-pp.db", true);
            string key = BeatmapDifficultyCache.CreateStablePerformanceKey(1, "osu", "first", "[]");
            var cache = new PerfectPerformanceStorage(path);

            cache.Save(new Dictionary<string, PerfectPerformanceStorage.Entry> { [key] = new PerfectPerformanceStorage.Entry(120.5, 4.5, 400) });
            cache.Save(new Dictionary<string, PerfectPerformanceStorage.Entry> { [key] = new PerfectPerformanceStorage.Entry(999, 9, 9, "{\"first\":1}") });
            cache.Save(new Dictionary<string, PerfectPerformanceStorage.Entry> { [key] = new PerfectPerformanceStorage.Entry(999, 9, 9, "{\"second\":1}") });

            cache = new PerfectPerformanceStorage(path);
            Assert.That(cache.ReadEntry(key), Is.EqualTo(new PerfectPerformanceStorage.Entry(120.5, 4.5, 400, "{\"first\":1}")),
                "the existing PP and stars stay, and the first attributes are kept");
        }

        [Test]
        public void TestCachePersistsAndGroupsOnlyMatchingPreset()
        {
            using var storage = new TemporaryNativeStorage($"pp-{Guid.NewGuid():N}");
            string path = storage.GetFullPath("perfect-pp.db", true);
            var cache = new PerfectPerformanceStorage(path);
            string first = BeatmapDifficultyCache.CreateStablePerformanceKey(1, "osu", "first", "[]");
            string second = BeatmapDifficultyCache.CreateStablePerformanceKey(1, "osu", "second", "[]");
            string changed = BeatmapDifficultyCache.CreateStablePerformanceKey(2, "osu", "first", "[]");
            cache.Save(new Dictionary<string, double> { [first] = 120.5, [second] = 200 });
            cache = new PerfectPerformanceStorage(path);
            Assert.That(cache.Read(first), Is.EqualTo(120.5));
            Assert.That(cache.Read(changed), Is.Null);
            Assert.That(cache.ReadPreset(PerfectPerformanceStorage.Preset(new[] { "1", "1", "osu", "unused", "[]" })).Count, Is.EqualTo(2));
        }
    }
}
