// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Formats;
using osu.Game.IO;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Difficulty;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Scoring;

namespace osu.Game.Tests.NonVisual
{
    // Throughput and per-step timing with several workers.
    public partial class RitsuPerfectPerformanceBenchmark
    {
        /// <summary>
        /// Decodes RITSU_PP_STEP_LIMIT difficulties first, then runs their 8 production variants on RITSU_PP_STEP_WORKERS threads (one difficulty per worker at a time)
        /// and reports the wall time. Set DOTNET_gcServer=1 to compare garbage collectors.
        /// </summary>
        [Test]
        public void MeasureParallelThroughput()
        {
            string? directory = Environment.GetEnvironmentVariable("RITSU_PP_STEP_DIR");
            int workers = int.TryParse(Environment.GetEnvironmentVariable("RITSU_PP_STEP_WORKERS"), out int requested) ? requested : 0;
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory) || workers < 1)
                Assert.Ignore("Set RITSU_PP_STEP_DIR and RITSU_PP_STEP_WORKERS.");

            int limit = int.TryParse(Environment.GetEnvironmentVariable("RITSU_PP_STEP_LIMIT"), out int parsed) ? parsed : 300;
            var ruleset = new OsuRuleset();
            bool full = Environment.GetEnvironmentVariable("RITSU_PP_STEP_FULL") == "1";
            var groups = PerfectPerformanceWarmup.GroupVariantsForConversion(PerfectPerformanceWarmup.CreateVariants(ruleset.RulesetInfo, full), full).ToArray();
            var maps = new List<Beatmap>();

            foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                if (maps.Count >= limit)
                    break;
                if (!isBeatmapFile(file))
                    continue;

                try
                {
                    using var stream = File.OpenRead(file);
                    using var reader = new LineBufferedReader(stream);
                    var beatmap = osu.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
                    if (beatmap.BeatmapInfo.Ruleset.OnlineID == 0 && beatmap.HitObjects.Count > 0)
                    {
                        beatmap.BeatmapInfo.Ruleset = ruleset.RulesetInfo;
                        maps.Add(beatmap);
                    }
                }
                catch
                {
                }
            }

            int gen0 = GC.CollectionCount(0), gen2 = GC.CollectionCount(2);
            var pause = GC.GetTotalPauseDuration();
            var wall = Stopwatch.StartNew();

            System.Threading.Tasks.Parallel.ForEach(maps, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers }, beatmap =>
            {
                var working = new FlatWorkingBeatmap(beatmap);
                var sliderEvents = new SliderEventGenerator.EventCache();

                foreach (var group in groups)
                {
                    var shared = new BeatmapDifficultyCache.PlayableCachedWorkingBeatmap(working, group.Length > 1, sliderEvents);
                    foreach (var mods in group)
                        BeatmapDifficultyCache.CalculatePerfect(ruleset, shared, working.BeatmapInfo, mods.Select(m => m.DeepClone()).ToArray(), default);
                }
            });

            wall.Stop();
            string line = $"variants={groups.Sum(g => g.Length)} workers={workers} gcServer={System.Runtime.GCSettings.IsServerGC} maps={maps.Count} wall={wall.Elapsed.TotalSeconds:N2}s per map={wall.Elapsed.TotalMilliseconds / maps.Count:N2}ms "
                          + $"gc0={GC.CollectionCount(0) - gen0} gc2={GC.CollectionCount(2) - gen2} pause={(GC.GetTotalPauseDuration() - pause).TotalMilliseconds:N0}ms";
            TestContext.Progress.WriteLine(line);

            string? output = Environment.GetEnvironmentVariable("RITSU_PP_STEP_OUT");
            if (!string.IsNullOrEmpty(output))
                File.AppendAllText(output, line + Environment.NewLine);
        }

        /// <summary>
        /// The per-step breakdown with RITSU_PP_STEP_WORKERS difficulties at once. Each worker times its own steps; the report sums them,
        /// so a step whose total grows with the worker count is contended (locks, memory bandwidth or garbage collection).
        /// </summary>
        [Test]
        public void MeasureParallelSteps()
        {
            string? directory = Environment.GetEnvironmentVariable("RITSU_PP_STEP_DIR");
            int workers = int.TryParse(Environment.GetEnvironmentVariable("RITSU_PP_STEP_WORKERS"), out int requested) ? requested : 0;
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory) || workers < 1)
                Assert.Ignore("Set RITSU_PP_STEP_DIR and RITSU_PP_STEP_WORKERS.");

            int limit = int.TryParse(Environment.GetEnvironmentVariable("RITSU_PP_STEP_LIMIT"), out int parsed) ? parsed : 300;
            var ruleset = new OsuRuleset();
            var variants = createVariants(ruleset);
            var files = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).Where(isBeatmapFile).Take(limit * 2).ToArray();
            var parts = new System.Collections.Concurrent.ConcurrentBag<RitsuPerfectPerformanceBenchmark>();
            using var local = new System.Threading.ThreadLocal<RitsuPerfectPerformanceBenchmark>(() =>
            {
                var part = new RitsuPerfectPerformanceBenchmark();
                parts.Add(part);
                return part;
            });
            int maps = 0;
            var wall = Stopwatch.StartNew();

            System.Threading.Tasks.Parallel.ForEach(files, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers }, file =>
            {
                if (System.Threading.Volatile.Read(ref maps) >= limit)
                    return;

                var part = local.Value!;
                byte[] bytes = part.time("1 read file", () => File.ReadAllBytes(file));
                part.time("2 hash MD5+SHA256", () => hash(bytes));
                Beatmap beatmap;

                try
                {
                    beatmap = part.time("3 decode .osu", () =>
                    {
                        using var stream = new MemoryStream(bytes);
                        using var reader = new LineBufferedReader(stream);
                        return osu.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
                    });
                }
                catch
                {
                    return;
                }

                if (beatmap.BeatmapInfo.Ruleset.OnlineID != 0 || beatmap.HitObjects.Count == 0)
                    return;

                beatmap.BeatmapInfo.Ruleset = ruleset.RulesetInfo;
                System.Threading.Interlocked.Increment(ref maps);
                part.measureVariants(new FlatWorkingBeatmap(beatmap), ruleset, variants);
            });

            wall.Stop();
            foreach (var part in parts)
            {
                foreach (var (step, value) in part.totals)
                {
                    totals.TryGetValue(step, out var current);
                    totals[step] = (current.Ms + value.Ms, current.Bytes + value.Bytes, current.Calls + value.Calls);
                }
            }

            report(maps, 0, 0, variants.SelectMany(g => g).Count(), wall.Elapsed);
        }

    }
}
