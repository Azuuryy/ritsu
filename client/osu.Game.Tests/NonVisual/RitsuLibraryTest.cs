// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Performance;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Catch;
using osu.Framework.Statistics;
using osu.Framework.Platform;
using osu.Game.Commands;
using osu.Game.Library;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Offline;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Filter;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuLibraryTest
    {
        [Test]
        public void AddingStoresModsAndNoModIsExplicit()
        {
            string directory = Path.Combine(Path.GetTempPath(), "ritsu-library-mods-" + Guid.NewGuid().ToString("N"));
            try
            {
                var library = new RitsuLibrary(new NativeStorage(directory));
                Guid collection = Guid.NewGuid();
                library.SaveCollectionMods(collection, "map", "osu", "[{\"Acronym\":\"HD\",\"Settings\":{}}]");
                Assert.That(library.GetCollectionMods(collection, "map")?.Mods, Is.EqualTo("[{\"Acronym\":\"HD\",\"Settings\":{}}]"));
                library.SaveCollectionMods(collection, "map", "osu", "[]");
                Assert.That(library.GetCollectionMods(collection, "map")?.Mods, Is.EqualTo("[]"));
                library.SaveCollectionMods(collection, "map", "osu", null);
                Assert.That(library.GetCollectionMods(collection, "map"), Is.Null);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        [Test]
        public void OldLibraryWithoutCollectionModsLoads()
        {
            string directory = Path.Combine(Path.GetTempPath(), "ritsu-library-old-" + Guid.NewGuid().ToString("N"));
            try
            {
                var storage = new NativeStorage(directory);
                using (var stream = storage.GetStorageForDirectory("ritsu").GetStream("library.json", FileAccess.Write, FileMode.Create))
                using (var writer = new StreamWriter(stream))
                    writer.Write("{\"Searches\":[],\"Subgroups\":[],\"Presets\":[]}");
                Assert.That(new RitsuLibrary(storage).GetCollectionMods(Guid.NewGuid(), "map"), Is.Null);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void TestSimulationUsesModePerformanceCalculator(int mode)
        {
            using var archive = new System.IO.Compression.ZipArchive(osu.Game.Tests.Resources.TestResources.GetTestBeatmapStream(true));
            using var file = archive.Entries.First(entry => entry.Name.EndsWith(".osu", StringComparison.OrdinalIgnoreCase)).Open();
            using var reader = new osu.Game.IO.LineBufferedReader(file);
            var decoded = osu.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
            var working = new osu.Game.Tests.Beatmaps.TestWorkingBeatmap(decoded);
            osu.Game.Rulesets.Ruleset ruleset = mode switch
            {
                1 => new osu.Game.Rulesets.Taiko.TaikoRuleset(),
                2 => new CatchRuleset(),
                3 => new osu.Game.Rulesets.Mania.ManiaRuleset(),
                _ => new OsuRuleset(),
            };
            var mods = Array.Empty<Mod>();
            using var simulation = new RitsuSimulation(working, ruleset.RulesetInfo, mods, default);
            var difficulty = ruleset.CreateDifficultyCalculator(working).Calculate(mods);
            var calculator = ruleset.CreatePerformanceCalculator()!;
            var perfect = simulation.Calculate(new Dictionary<HitResult, int>(), null, null);
            Assert.That(perfect.Accuracy, Is.EqualTo(1));
            Assert.That(perfect.PP, Is.EqualTo(calculator.Calculate(perfect, difficulty).Total).Within(0.000001));
            Assert.That(simulation.PerfectPP, Is.EqualTo(perfect.PP));

            var changes = new Dictionary<HitResult, int> { [HitResult.Miss] = 1 };
            if (mode == 0 && simulation.Groups.Any(group => group.Best == HitResult.SliderTailHit))
                changes.Add(HitResult.IgnoreMiss, 1);

            var imperfect = simulation.Calculate(changes, null, null);
            Assert.That(imperfect.Accuracy, Is.LessThan(1));
            Assert.That(imperfect.PP, Is.EqualTo(calculator.Calculate(imperfect, difficulty).Total).Within(0.000001));
        }

        [Test]
        public Task TestPreferencesPersistAndStayOutsideLinkedDatabase() => Task.Run(() =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "ritsu-library-" + Guid.NewGuid().ToString("N"));

            try
            {
                var app = new NativeStorage(Path.Combine(directory, "app"));
                var linked = new NativeStorage(Path.Combine(directory, "linked"));
                var library = new RitsuLibrary(app);
                Guid firstProfile = Guid.NewGuid();
                Guid secondProfile = Guid.NewGuid();
                Guid score = Guid.NewGuid();
                Guid searchId = Guid.NewGuid();
                Guid collectionId = Guid.NewGuid();
                var state = new RitsuSearchState("stars>=3", collectionId.ToString(), 3, 8, 10, 200, true,
                    SortMode.PerformancePoints, GroupMode.Difficulty, true, false, 100, true);
                var preset = new RitsuSessionPreset(Guid.NewGuid(), "Warm-up", "osu", "[]", Guid.NewGuid().ToString(), 1, true, state);

                using (var realm = new RealmAccess(linked, "client"))
                {
                    realm.Write(r => r.Add(new BeatmapCollection("Practice") { ID = collectionId }));
                    RitsuCollectionMenu.Add(realm, collectionId, new[] { "map", "map", "another-map" });
                    RitsuCollectionMenu.Add(realm, collectionId, new[] { "map" });
                    Assert.That(realm.Run(r => r.Find<BeatmapCollection>(collectionId)!.BeatmapMD5Hashes.ToArray()),
                        Is.EqualTo(new[] { "map", "another-map" }));

                    library.SaveSearch(searchId, "Practice", state);
                    library.AddSmartCollection(searchId, "Current practice");
                    library.SaveSubgroup(new RitsuSubgroup(Guid.NewGuid(), collectionId, "Warm-up", new[] { "map", "another-map" }));
                    library.RemoveSubgroupMembers(collectionId, new HashSet<string> { "another-map" });
                    library.ToggleMarkedScore(firstProfile, score);
                    library.SavePreset(preset);
                    library.SetMenuOrder("sort", new RitsuMenuOrder { Mode = RitsuMenuOrderMode.MostUsed, Pins = new[] { "Title" } });
                }

                var reloaded = new RitsuLibrary(app);
                Assert.That(linked.Exists("ritsu/library.json"), Is.False);
                Assert.That(reloaded.Searches.Single().State, Is.EqualTo(state));
                Assert.That(reloaded.Subgroups.Single().Hashes, Is.EqualTo(new[] { "map" }));
                Assert.That(reloaded.Presets.Single(), Is.EqualTo(preset));
                Assert.That(reloaded.MenuOrder("sort").Pins, Is.EqualTo(new[] { "Title" }));
                Assert.That(reloaded.GetMarkedScores(firstProfile), Is.EqualTo(new[] { score }));
                Assert.That(reloaded.GetMarkedScores(secondProfile), Is.Empty);

                reloaded.SaveSearch(searchId, "Practice", state with { Query = "length<2m" });
                Assert.That(reloaded.Searches.Single(s => s.Id == reloaded.SmartCollections.Single().SearchId).State.Query, Is.EqualTo("length<2m"));
                reloaded.DeleteSearch(searchId);
                Assert.That(new RitsuLibrary(app).SmartCollections, Is.Empty);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        });

        [Test]
        public void TestSmartCollectionUsesBestScoreAndLocalWeek()
        {
            var timeZone = TimeZoneInfo.CreateCustomTimeZone("Ritsu test zone", TimeSpan.FromHours(1), "UTC+1", "UTC+1");
            var monday = new DateTimeOffset(2026, 11, 9, 0, 30, 0, TimeSpan.FromHours(1));
            var map = new BeatmapInfo { Hash = "practice", Length = 75000 };
            var scores = new List<ScoreInfo>
            {
                score(1000, 2, monday.AddHours(-2)),
                score(500, 9, monday.AddHours(-3)),
            };
            var criteria = new FilterCriteria();
            FilterQueryParser.ApplyQueries(criteria, "length<2m pbmisses>=1 pbmisses<=3 playedthisweek=no");
            criteria.PlayHistory = new Lazy<RitsuPlayHistory>(() => new RitsuPlayHistory(scores, monday, timeZone));
            Assert.That(BeatmapCarouselFilterMatching.CheckCriteriaMatch(map, criteria), Is.True);

            scores.Add(score(300, 10, monday));
            criteria.PlayHistory = new Lazy<RitsuPlayHistory>(() => new RitsuPlayHistory(scores, monday, timeZone));
            Assert.That(BeatmapCarouselFilterMatching.CheckCriteriaMatch(map, criteria), Is.False);
            Assert.That(BeatmapCarouselFilterMatching.CheckCriteriaMatch(new BeatmapInfo { Hash = "unplayed", Length = 90000 }, criteria), Is.False);

            ScoreInfo score(int total, int misses, DateTimeOffset date) => new ScoreInfo
            {
                BeatmapHash = map.Hash,
                TotalScore = total,
                Date = date,
                Statistics = new Dictionary<HitResult, int> { [HitResult.Miss] = misses },
            };
        }

        [Test]
        public void TestCompletionReplacesOnlyTokenAtCursor()
        {
            var completion = RitsuSearchCompletion.Get("artist=Camellia status=ran length<2m", 26).Single();
            Assert.That(completion.Query, Is.EqualTo("artist=Camellia status=Ranked length<2m"));
            Assert.That(completion.Caret, Is.EqualTo("artist=Camellia status=Ranked".Length));
        }

        [TestCase(0.75, false)]
        [TestCase(1.0, false)]
        [TestCase(1.39, false)]
        [TestCase(0.75, true)]
        [TestCase(1.39, true)]
        public void TestApproachRateCompensation(double rate, bool useCatch)
        {
            osu.Game.Rulesets.Ruleset ruleset = useCatch ? new CatchRuleset() : new OsuRuleset();
            var da = (ModDifficultyAdjust)ruleset.CreateModFromAcronym("DA")!;
            da.OverallDifficulty.Value = 7;
            Mod[]? mods = new Mod[] { da };
            Assert.That(RitsuTargetBpmDialog.TryCompensateAr(ruleset, 8, rate, ref mods, out double? effectiveAr), Is.Null);
            Assert.That(effectiveAr, Is.EqualTo(8).Within(0.02));
            Assert.That(mods!.OfType<ModDifficultyAdjust>().Single().OverallDifficulty.Value, Is.EqualTo(7));
            Assert.That(da.RitsuApproachRate!.Value.Setting.Value, Is.Null);
        }

        [Test]
        public void TestApproachRateCompensationEnablesExtendedLimits()
        {
            var ruleset = new OsuRuleset();
            Mod[]? mods = Array.Empty<Mod>();
            Assert.That(RitsuTargetBpmDialog.TryCompensateAr(ruleset, 0, 1.5, ref mods, out double? effectiveAr), Is.Null);
            Assert.That(effectiveAr, Is.EqualTo(0).Within(0.02));
            var adjust = mods!.OfType<ModDifficultyAdjust>().Single();
            Assert.That(adjust.ExtendedLimits.Value, Is.True);
            Assert.That(adjust.RitsuApproachRate!.Value.Setting.Value, Is.LessThan(0));
        }

        [Test]
        public void TestApproachRateCompensationRejectsLimitsAndConflicts()
        {
            var ruleset = new OsuRuleset();
            Mod[]? mods = Array.Empty<Mod>();
            Assert.That(RitsuTargetBpmDialog.TryCompensateAr(ruleset, 0, 3, ref mods, out _), Is.Not.Null);
            mods = new Mod[] { new OsuModHardRock() };
            Assert.That(RitsuTargetBpmDialog.TryCompensateAr(ruleset, 8, 1.3, ref mods, out _), Is.Not.Null);
        }

        [Test]
        public void TestQueueSkipsUnavailableEntriesAndOnlyConsumesAfterSelection()
        {
            var queue = new RitsuBeatmapQueue();
            var first = map("first");
            var second = map("second");
            Assert.That(queue.Add(first), Is.True);
            Assert.That(queue.Add(first), Is.False);
            Assert.That(queue.Add(second), Is.True);
            Assert.That(queue.Move("second", -1), Is.True);
            Assert.That(queue.Snapshot().Select(i => i.Hash), Is.EqualTo(new[] { "second", "first" }));
            Assert.Throws<InvalidOperationException>(() => queue.SelectNext(hash => hash == "first" ? first : null,
                _ => throw new InvalidOperationException()));
            Assert.That(queue.Snapshot().Select(i => i.Hash), Is.EqualTo(new[] { "first" }));
            Assert.That(queue.SelectNext(_ => first, selected => Assert.That(selected, Is.SameAs(first))), Is.True);
            Assert.That(queue.Snapshot(), Is.Empty);

            static BeatmapInfo map(string hash)
            {
                var beatmap = new BeatmapInfo { MD5Hash = hash };
                var set = new BeatmapSetInfo();
                beatmap.BeatmapSet = set;
                return beatmap;
            }
        }

        [Test]
        public void TestQueueReordersShufflesAndRuns()
        {
            var queue = new RitsuBeatmapQueue();
            var a = map("a");
            var b = map("b");
            var c = map("c");
            queue.Add(a);
            queue.Add(b);
            string[] order() => queue.Snapshot().Select(i => i.Hash).ToArray();

            // play next puts a new or queued difficulty first.
            Assert.That(queue.AddNext(c), Is.True);
            Assert.That(order(), Is.EqualTo(new[] { "c", "a", "b" }));
            Assert.That(queue.AddNext(b), Is.True);
            Assert.That(order(), Is.EqualTo(new[] { "b", "c", "a" }));
            Assert.That(queue.AddNext(b), Is.False);

            // dragging moves an entry to an index.
            Assert.That(queue.MoveTo("b", 2), Is.True);
            Assert.That(order(), Is.EqualTo(new[] { "c", "a", "b" }));
            Assert.That(queue.MoveTo("b", 3), Is.False);

            // shuffling keeps every entry and changes the order.
            Assert.That(queue.Shuffle(new Random(1)), Is.True);
            Assert.That(order(), Is.EquivalentTo(new[] { "a", "b", "c" }));
            Assert.That(order(), Is.Not.EqualTo(new[] { "c", "a", "b" }));

            // a running queue advances only after a play of the difficulty it selected.
            BeatmapInfo? resolve(string hash) => new[] { a, b, c }.Single(m => m.MD5Hash == hash);
            BeatmapInfo? selected = null;
            string first = order()[0];
            Assert.That(queue.Start(resolve, m => selected = m), Is.True);
            Assert.That(queue.Running, Is.True);
            Assert.That(selected!.MD5Hash, Is.EqualTo(first));
            Assert.That(queue.ShouldAdvanceAfterPlaying(selected), Is.True);
            Assert.That(queue.ShouldAdvanceAfterPlaying(map("other")), Is.False);

            // playing an entry now makes it the current one.
            string second = order()[1];
            Assert.That(queue.Take(second), Is.True);
            Assert.That(queue.Current, Is.EqualTo(second));
            Assert.That(queue.Count, Is.EqualTo(1));

            Assert.That(queue.SelectNext(resolve, m => selected = m), Is.True);
            Assert.That(queue.Running, Is.True, "the last difficulty is still being played");
            Assert.That(queue.SelectNext(resolve, _ => Assert.Fail("nothing is left")), Is.False);
            Assert.That(queue.Running, Is.False, "the queue stops once it is finished");
            Assert.That(queue.Current, Is.Null);

            queue.Add(a);
            queue.Start(resolve, _ => { });
            Assert.That(queue.Clear(), Is.True);
            Assert.That(queue.Running, Is.False);
            Assert.That(queue.Count, Is.Zero);

            static BeatmapInfo map(string hash) => new BeatmapInfo { MD5Hash = hash, BeatmapSet = new BeatmapSetInfo() };
        }

        [Test]
        public void TestCommandMatchingAndAvailability()
        {
            var command = new RitsuCommand("test", "/test action", "Test action", "[argument]", () => false, _ => new RitsuCommandInvocation(() => { }));
            var registry = new RitsuCommandRegistry(command);
            Assert.That(registry.Match("/TEST ACTION argument"), Is.SameAs(command));
            Assert.That(registry.Match("/test actions"), Is.Null);
            Assert.That(RitsuCommandRegistry.Bind(command, string.Empty).Error, Is.Not.Null);
        }

        [Test]
        public async Task TestFrameProfilerWritesOfflineReport()
        {
            using var storage = new TemporaryNativeStorage("ritsu-frame-report");
            using var host = new HeadlessGameHost("ritsu-frame-report");
            var profiler = new RitsuFrameProfiler(storage, host);
            var export = profiler.Start(action => action(), TimeSpan.FromMilliseconds(150));
            using (FrameProfileCapture.Measure("test-operation"))
                FrameProfileCapture.Count("test.size", 42);
            await export.ConfigureAwait(false);

            string directory = storage.GetDirectories(string.Empty).Single();
            string json = File.ReadAllText(storage.GetFullPath(Path.Combine(directory, "trace.json")));
            string html = File.ReadAllText(storage.GetFullPath(Path.Combine(directory, "report.html")));
            Assert.That(json, Does.Contain("\"SchemaVersion\":1").And.Contain("test-operation").And.Contain("\"Gen2\":"));
            Assert.That(json, Does.Contain("\"PrivateBytes\":").And.Contain("\"ProcessCpuTicks\":"));
            Assert.That(html, Does.Contain(json).And.Contain("Ritsu frame profile"));
            Assert.That(profiler.CanStart, Is.True);
            Assert.That(profiler.IsContinuous, Is.False);
        }

        [Test]
        public async Task TestContinuousFrameProfilerWritesSegments()
        {
            using var storage = new TemporaryNativeStorage("ritsu-frame-continuous");
            using var host = new HeadlessGameHost("ritsu-frame-continuous");
            var profiler = new RitsuFrameProfiler(storage, host);
            profiler.SetScreen("FirstScreen");
            var export = profiler.StartContinuous(action => action(), TimeSpan.FromMilliseconds(100));
            Assert.That(profiler.IsContinuous && profiler.IsRunning, Is.True);
            using (FrameProfileCapture.Measure("first-operation"))
                FrameProfileCapture.Count("test.size", 1);
            await Task.Delay(700).ConfigureAwait(false);
            profiler.SetScreen("SecondScreen");
            using (FrameProfileCapture.Measure("second-operation"))
                FrameProfileCapture.Count("test.size", 2);
            profiler.Stop();
            string message = await export.ConfigureAwait(false);

            string directory = storage.GetDirectories(string.Empty).Single();
            string[] segments = storage.GetFiles(directory, "segment-*.json.gz").Order().ToArray();
            Assert.That(segments, Has.Length.GreaterThanOrEqualTo(2));
            Assert.That(message, Does.Contain($"({segments.Length} segments)").And.Not.Contain("safety cap"));

            string firstSegment = readSegment(storage, segments[0]);
            string lastSegment = readSegment(storage, segments[^1]);
            Assert.That(firstSegment, Does.Contain("\"SchemaVersion\":2").And.Contain("first-operation").And.Contain("FirstScreen").And.Not.Contain("second-operation"));
            Assert.That(lastSegment, Does.Contain("second-operation").And.Contain("SecondScreen"));

            string summary = File.ReadAllText(storage.GetFullPath(Path.Combine(directory, "summary.json")));
            string html = File.ReadAllText(storage.GetFullPath(Path.Combine(directory, "report.html")));
            Assert.That(summary, Does.Contain("\"InProgress\":false").And.Contain("first-operation").And.Contain("second-operation"));
            Assert.That(html, Does.Contain(summary).And.Contain("Ritsu continuous frame profile"));
            string[] writes = File.ReadAllLines(storage.GetFullPath(Path.Combine(directory, "segment-writes.jsonl")));
            Assert.That(writes, Has.Length.EqualTo(segments.Length));
            for (int i = 0; i < writes.Length; i++)
            {
                using var entry = JsonDocument.Parse(writes[i]);
                var root = entry.RootElement;
                Assert.That(root.GetProperty("Segment").GetInt32(), Is.EqualTo(i + 1));
                Assert.That(root.GetProperty("Final").GetBoolean(), Is.EqualTo(i == writes.Length - 1));
                var phases = root.GetProperty("Phases").EnumerateArray().ToArray();
                Assert.That(phases.Select(p => p.GetProperty("Name").GetString()), Is.EqualTo(new[] { "Drain", "EncodeAndWriteGzip", "CloseFile", "Summarise", "PublishReport" }));
                Assert.That(phases.All(p => p.GetProperty("EndMs").GetDouble() >= p.GetProperty("StartMs").GetDouble()
                                            && p.GetProperty("AllocatedBytes").GetInt64() >= 0), Is.True);
            }
            Assert.That(storage.GetFiles(directory, "*.tmp"), Is.Empty);
            Assert.That(profiler.CanStart, Is.True);
        }

        [Test]
        public void TestDrawSpikeSelectionKeepsOnlyNearbyFramesAndOperations()
        {
            FrameProfileFrame frame(string thread, ulong index, long start, long end) => new FrameProfileFrame(thread, 1, index, 0, start, end,
                1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

            var slow = frame("Draw", 2, 100, 108) with { DrawPhases = new[] { new FrameProfileDrawPhase("Present", 101, 108) } };
            using var segment = new FrameProfileSegment(0, 1_000,
                new[] { frame("Draw", 1, 80, 87), frame("Update", 8, 91, 92), slow, frame("Draw", 3, 109, 110), frame("Update", 9, 121, 150) },
                new[] { new FrameProfileOperation("near", 112, 1, 1, null), new FrameProfileOperation("far", 125, 1, 1, null) }, 1, 2);
            using var selected = RitsuFrameProfiler.SelectDrawSpikes(segment, out int count);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(selected!.Frames.Select(f => f.FrameIndex), Is.EqualTo(new ulong[] { 8, 2, 3 }));
            Assert.That(selected.Frames[1].DrawPhases, Is.EqualTo(slow.DrawPhases));
            Assert.That(selected.Operations.Select(o => o.Name), Is.EqualTo(new[] { "near" }));
            Assert.That(selected.DroppedOperations, Is.EqualTo(2));
        }

        [Test]
        public async Task TestDrawSpikeCaptureSkipsEmptySegments()
        {
            using var storage = new TemporaryNativeStorage("ritsu-draw-spikes");
            using var host = new HeadlessGameHost("ritsu-draw-spikes");
            var profiler = new RitsuFrameProfiler(storage, host);
            await profiler.StartContinuous(action => action(), maximumDuration: TimeSpan.FromMilliseconds(1), spikesOnly: true).ConfigureAwait(false);

            string directory = storage.GetDirectories(string.Empty).Single();
            Assert.That(storage.GetFiles(directory, "*.json.gz"), Is.Empty);
            string summary = File.ReadAllText(storage.GetFullPath(Path.Combine(directory, "summary.json")));
            Assert.That(summary, Does.Contain("\"DrawSpikes\":0").And.Contain("\"ThresholdMs\":8"));
        }

        [Test]
        public async Task TestContinuousFrameProfilerStopsAtSafetyCap()
        {
            using var storage = new TemporaryNativeStorage("ritsu-frame-cap");
            using var host = new HeadlessGameHost("ritsu-frame-cap");
            var profiler = new RitsuFrameProfiler(storage, host);
            string message = await profiler.StartContinuous(action => action(), maximumDuration: TimeSpan.FromMilliseconds(1)).ConfigureAwait(false);

            string directory = storage.GetDirectories(string.Empty).Single();
            Assert.That(message, Does.Contain("safety cap").And.Contain("(1 segments)"));
            Assert.That(storage.GetFiles(directory, "segment-*.json.gz").Count(), Is.EqualTo(1));
            Assert.That(File.ReadAllText(storage.GetFullPath(Path.Combine(directory, "summary.json"))), Does.Contain("safety cap"));
            Assert.That(profiler.CanStart, Is.True);
        }

        private static string readSegment(Storage storage, string path)
        {
            using var stream = storage.GetStream(path);
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip);
            return reader.ReadToEnd();
        }

        [Test]
        public void TestFrameCaptureDrainKeepsRecording()
        {
            using var capture = new FrameProfileCapture(4, 4);
            FrameProfileCapture.Count("before", 1);
            Assert.That(capture.PendingOperations, Is.EqualTo(1));

            var first = capture.Drain();
            Assert.That(first.Operations.Select(o => o.Name), Is.EqualTo(new[] { "before" }));
            Assert.That(capture.IsActive, Is.True);
            Assert.That(capture.PendingOperations, Is.Zero);

            FrameProfileCapture.Count("after", 2);
            var second = capture.Drain();
            Assert.That(second.Operations.Select(o => o.Name), Is.EqualTo(new[] { "after" }));
            Assert.That(second.StartTimestamp, Is.GreaterThanOrEqualTo(first.StartTimestamp));

            FrameProfileCapture.Count("last", 3);
            Assert.That(capture.Snapshot().Operations.Select(o => o.Name), Is.EqualTo(new[] { "last" }));
            Assert.That(capture.IsActive, Is.False);
        }

        [Test]
        public void TestFrameCaptureOverflowAndNewSession()
        {
            using var first = new FrameProfileCapture(1, 1);
            using (FrameProfileCapture.Measure("operation"))
                FrameProfileCapture.Count("count", 2);
            var snapshot = first.Snapshot();
            Assert.That(snapshot.Operations.Select(o => o.Name), Is.EqualTo(new[] { "count" }));
            Assert.That(snapshot.DroppedOperations, Is.EqualTo(1));
            Assert.That(snapshot.Operations[0].Start, Is.GreaterThanOrEqualTo(snapshot.StartTimestamp));

            using var second = new FrameProfileCapture(1, 1);
            Assert.That(second.Snapshot().DroppedOperations, Is.Zero);
        }

        [Test]
        public void TestTargetBpmRate()
        {
            Assert.That(RitsuTargetBpmDialog.TryBuildMods(new OsuRuleset(), Array.Empty<Mod>(), 180, 250, out var mods, out var achieved), Is.Null);
            Assert.That(mods!.OfType<ModRateAdjust>().Single().SpeedChange.Value, Is.EqualTo(1.39).Within(0.001));
            Assert.That(achieved, Is.EqualTo(250.2).Within(0.001));
            Assert.That(RitsuTargetBpmDialog.TryBuildMods(new OsuRuleset(), mods!, 180, 180, out var normal, out _), Is.Null);
            Assert.That(normal, Is.Empty);
            Assert.That(RitsuTargetBpmDialog.TryBuildMods(new OsuRuleset(), mods, 180, 400, out _, out _), Is.Not.Null);
        }
    }
}
