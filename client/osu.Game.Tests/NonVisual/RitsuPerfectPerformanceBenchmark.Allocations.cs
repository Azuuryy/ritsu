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
    // Sampled allocations by type.
    public partial class RitsuPerfectPerformanceBenchmark
    {
        /// <summary>
        /// Samples allocations by type (about one sample per 100 KB allocated) while RITSU_PP_STEP_LIMIT difficulties are converted and calculated
        /// with the base variants on one thread, and reports the types that allocate the most. RITSU_PP_STEP_PHASE=convert limits it to conversion.
        /// </summary>
        [Test]
        public void MeasureAllocationsByType()
        {
            string? directory = Environment.GetEnvironmentVariable("RITSU_PP_STEP_DIR");
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                Assert.Ignore("Set RITSU_PP_STEP_DIR.");

            int limit = int.TryParse(Environment.GetEnvironmentVariable("RITSU_PP_STEP_LIMIT"), out int parsed) ? parsed : 200;
            bool convertOnly = Environment.GetEnvironmentVariable("RITSU_PP_STEP_PHASE") == "convert";
            var ruleset = new OsuRuleset();
            var groups = PerfectPerformanceWarmup.GroupVariantsForConversion(PerfectPerformanceWarmup.CreateVariants(ruleset.RulesetInfo, false), false).ToArray();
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

            using var listener = new AllocationListener();
            long before = GC.GetAllocatedBytesForCurrentThread();

            foreach (var beatmap in maps)
            {
                var working = new FlatWorkingBeatmap(beatmap);
                var sliderEvents = new SliderEventGenerator.EventCache();

                foreach (var group in groups)
                {
                    var shared = new BeatmapDifficultyCache.PlayableCachedWorkingBeatmap(working, true, sliderEvents);

                    if (convertOnly)
                    {
                        shared.GetPlayableBeatmap(ruleset.RulesetInfo, group[0], default);
                        continue;
                    }

                    foreach (var mods in group)
                        BeatmapDifficultyCache.CalculatePerfect(ruleset, shared, working.BeatmapInfo, mods.Select(m => m.DeepClone()).ToArray(), default);
                }
            }

            long total = GC.GetAllocatedBytesForCurrentThread() - before;
            var text = new StringBuilder();
            text.AppendLine($"{maps.Count} difficulties, {(convertOnly ? "conversion only" : "8 base variants")}, {total / 1048576.0:N0} MB allocated on this thread ({total / Math.Max(1, maps.Count) / 1024.0:N0} KB per difficulty)");
            text.AppendLine("| Type | Sampled MB | Share |");
            text.AppendLine("|---|---:|---:|");
            long sampled = listener.Totals.Values.Sum();
            foreach (var (type, bytes) in listener.Totals.OrderByDescending(p => p.Value).Take(40))
                text.AppendLine($"| {type} | {bytes / 1048576.0:N1} | {(double)bytes / Math.Max(1, sampled):P1} |");

            TestContext.Progress.WriteLine(text.ToString());
            string? output = Environment.GetEnvironmentVariable("RITSU_PP_STEP_OUT");
            if (!string.IsNullOrEmpty(output))
                File.WriteAllText(output, text.ToString());
        }

        /// <summary>Collects the runtime's sampled allocation events (one per ~100 KB) by type name.</summary>
        private sealed class AllocationListener : System.Diagnostics.Tracing.EventListener
        {
            public readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> Totals = new System.Collections.Concurrent.ConcurrentDictionary<string, long>();

            protected override void OnEventSourceCreated(System.Diagnostics.Tracing.EventSource source)
            {
                if (source.Name == "Microsoft-Windows-DotNETRuntime")
                    EnableEvents(source, System.Diagnostics.Tracing.EventLevel.Verbose, (System.Diagnostics.Tracing.EventKeywords)0x1);
            }

            protected override void OnEventWritten(System.Diagnostics.Tracing.EventWrittenEventArgs e)
            {
                if (e.EventName?.StartsWith("GCAllocationTick", StringComparison.Ordinal) != true || e.Payload == null)
                    return;

                int nameIndex = e.PayloadNames!.IndexOf("TypeName");
                int amountIndex = e.PayloadNames.IndexOf("AllocationAmount64");
                if (nameIndex < 0)
                    return;

                long amount = amountIndex >= 0 ? Convert.ToInt64(e.Payload[amountIndex]) : 100 * 1024;
                Totals.AddOrUpdate((string)e.Payload[nameIndex]!, amount, (_, current) => current + amount);
            }
        }

    }
}
