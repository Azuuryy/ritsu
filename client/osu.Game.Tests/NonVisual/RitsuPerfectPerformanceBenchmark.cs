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
    /// <summary>
    /// Benchmarks of the Max PP calculation on a local beatmap library, run explicitly (they read real beatmap files, never the database).
    /// <list type="bullet">
    /// <item><description><c>MeasureEachStep</c> (Steps): the time of each step for the 8 automatic variants, on one thread; RITSU_PP_STEP_DETAIL=1 splits
    /// conversion and skills, RITSU_PP_STEP_PRODUCTION=1 times the production calculation as one step.</description></item>
    /// <item><description><c>MeasureParallelThroughput</c> and <c>MeasureParallelSteps</c> (Parallel): the same with RITSU_PP_STEP_WORKERS workers;
    /// RITSU_PP_STEP_FULL=1 uses the 36 variants of the full grid.</description></item>
    /// <item><description><c>MeasureAllocationsByType</c> (Allocations): sampled allocations by type; RITSU_PP_STEP_PHASE=convert limits it to conversion.</description></item>
    /// <item><description><c>MeasureEvaluators</c> (Evaluators): the time spent in each osu! evaluator and skill.</description></item>
    /// </list>
    /// RITSU_PP_STEP_DIR points at a lazer "files" folder or a folder of .osu files, RITSU_PP_STEP_LIMIT caps the number of difficulties,
    /// RITSU_PP_STEP_OUT names a report file, and RITSU_PP_STEP_NO_THROTTLE=1 keeps Windows from running the test process as a background process.
    /// </summary>
    [TestFixture]
    [Explicit("Benchmark on a local beatmap library")]
    public partial class RitsuPerfectPerformanceBenchmark
    {
        private static readonly string[] steps =
        {
            "1 read file", "2 hash MD5+SHA256", "3 decode .osu", "4 beatmap statistics",
            "5 convert + mods (playable)", "6 apply HD to shared playable", "7 difficulty objects", "8 sort objects",
            "9 create skills", "10 skill processing", "11 difficulty attributes", "12 rest of Calculate",
            "13 score processor (max stats)", "14 perfect ScoreInfo", "15 performance calculator", "16 production CalculatePerfect (8 variants)",
        };

        /// <summary>
        /// Windows may run a process without a window as an efficiency-mode background process (EcoQoS), on efficiency cores or at lower clocks.
        /// The game itself runs in the foreground, so the benchmark opts out when RITSU_PP_STEP_NO_THROTTLE=1 to measure comparable numbers.
        /// </summary>
        [OneTimeSetUp]
        public void DisablePowerThrottling()
        {
            if (Environment.GetEnvironmentVariable("RITSU_PP_STEP_NO_THROTTLE") != "1" || !OperatingSystem.IsWindows())
                return;

            var state = new PowerThrottlingState { Version = 1, ControlMask = 1, StateMask = 0 };
            bool ok = SetProcessInformation(System.Diagnostics.Process.GetCurrentProcess().Handle, 4, ref state, System.Runtime.InteropServices.Marshal.SizeOf<PowerThrottlingState>());
            TestContext.Progress.WriteLine($"Power throttling disabled: {ok}");
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct PowerThrottlingState
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr process, int informationClass, ref PowerThrottlingState information, int size);

        private readonly Dictionary<string, (double Ms, long Bytes, int Calls)> totals = new Dictionary<string, (double, long, int)>();

        /// <summary>A working beatmap whose playable is already converted.</summary>
        private class FlatPlayable : FlatWorkingBeatmap
        {
            private readonly IBeatmap playable;

            public FlatPlayable(WorkingBeatmap working, IBeatmap playable)
                : base(working.Beatmap)
            {
                this.playable = playable;
            }

            public override IBeatmap GetPlayableBeatmap(IRulesetInfo ruleset, IReadOnlyList<Mod> mods, System.Threading.CancellationToken token) => playable;
        }

        private static Mod[][][] createVariants(OsuRuleset ruleset)
        {
            Mod[] variant(bool hardRock, bool hidden, bool doubleTime)
            {
                var mods = new List<Mod>();
                if (hidden) mods.Add(new OsuModHidden());
                if (hardRock) mods.Add(new OsuModHardRock());
                if (doubleTime) mods.Add(new OsuModDoubleTime());
                return mods.ToArray();
            }

            // same order as PerfectPerformanceWarmup.GroupVariantsForConversion: no-HD variants first.
            return new[] { false, true }.Select(hardRock => new[]
            {
                variant(hardRock, false, false), variant(hardRock, false, true),
                variant(hardRock, true, false), variant(hardRock, true, true),
            }).ToArray();
        }

        private static bool isBeatmapFile(string file)
        {
            try
            {
                using var stream = File.OpenRead(file);
                Span<byte> head = stackalloc byte[64];
                int read = stream.Read(head);
                return Encoding.UTF8.GetString(head[..read]).TrimStart('﻿', ' ', '\r', '\n').StartsWith("osu file format", StringComparison.Ordinal);
            }
            catch (IOException)
            {
                return false;
            }
        }

        private static void hash(byte[] bytes)
        {
            // same incremental approach as WorkingBeatmapCache.computeBeatmapHashes.
            using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
            using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);

            try
            {
                using var stream = new MemoryStream(bytes);
                int read;

                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    md5.AppendData(buffer.AsSpan(0, read));
                    sha256.AppendData(buffer.AsSpan(0, read));
                }

                md5.GetHashAndReset();
                sha256.GetHashAndReset();
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        private double nestedMs;
        private long nestedBytes;

        private T time<T>(string step, Func<T> action, bool subtractNested = false)
        {
            double outerNested = nestedMs;
            long outerNestedBytes = nestedBytes;
            nestedMs = 0;
            nestedBytes = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();

            T result = action();

            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            double own = subtractNested ? ms - nestedMs : ms;
            long ownBytes = subtractNested ? bytes - nestedBytes : bytes;
            add(step, own, ownBytes);

            // the parent sees the whole duration of this step as nested time.
            nestedMs = outerNested + ms;
            nestedBytes = outerNestedBytes + bytes;
            return result;
        }

        private void time(string step, Action action) => time(step, () =>
        {
            action();
            return 0;
        });

        private void add(string step, double ms, long bytes)
        {
            totals.TryGetValue(step, out var current);
            totals[step] = (current.Ms + ms, current.Bytes + bytes, current.Calls + 1);
        }

        private void report(int maps, int objects, int failures, int variantsPerMap, TimeSpan wall)
        {
            double measured = totals.Values.Sum(t => t.Ms);
            var text = new StringBuilder();
            text.AppendLine($"{maps} osu!standard difficulties, {objects} hit objects, {variantsPerMap} variants each, {failures} failures, single thread, wall {wall.TotalSeconds:N1} s");
            text.AppendLine($"Measured total {measured / 1000:N2} s, {measured / Math.Max(1, maps):N1} ms per difficulty");
            text.AppendLine("| Step | Total ms | Share | ms / difficulty | MB allocated | Calls |");
            text.AppendLine("|---|---:|---:|---:|---:|---:|");

            foreach (string step in steps.Where(totals.ContainsKey))
            {
                var (ms, bytes, calls) = totals[step];
                text.AppendLine($"| {step} | {ms:N0} | {ms / measured:P1} | {ms / Math.Max(1, maps):N2} | {bytes / 1048576.0:N0} | {calls} |");
            }

            var detail = totals.Keys.Where(k => !steps.Contains(k)).OrderBy(k => k, StringComparer.Ordinal).ToArray();

            if (detail.Length > 0)
            {
                text.AppendLine();
                text.AppendLine("Detail (an extra pass per difficulty, not part of the totals above)");
                text.AppendLine("| Sub-step | Total ms | ms / difficulty | MB allocated |");
                text.AppendLine("|---|---:|---:|---:|");

                foreach (string step in detail)
                {
                    var (ms, bytes, _) = totals[step];
                    text.AppendLine($"| {step} | {ms:N0} | {ms / Math.Max(1, maps):N2} | {bytes / 1048576.0:N0} |");
                }
            }

            TestContext.Progress.WriteLine(text.ToString());
            string? output = Environment.GetEnvironmentVariable("RITSU_PP_STEP_OUT");
            if (!string.IsNullOrEmpty(output))
                File.WriteAllText(output, text.ToString());
        }

        private class TimedCalculator : OsuDifficultyCalculator
        {
            private readonly RitsuPerfectPerformanceBenchmark owner;
            private long processingStart;

            public TimedCalculator(RitsuPerfectPerformanceBenchmark owner, IRulesetInfo ruleset, IWorkingBeatmap beatmap)
                : base(ruleset, beatmap)
            {
                this.owner = owner;
            }

            public List<DifficultyHitObject> Objects(IBeatmap beatmap) => base.SortObjects(base.CreateDifficultyHitObjects(beatmap, Array.Empty<Mod>())).ToList();

            public Skill[] Skills(IBeatmap beatmap) => base.CreateSkills(beatmap, Array.Empty<Mod>());

            /// <summary>Runs each skill over all difficulty objects on its own, without shared results.</summary>
            public void MeasureSkillsSeparately(IBeatmap beatmap, Mod[] mods)
            {
                string rate = mods.Any(m => m is ModRateAdjust) ? "1.5x" : "1.0x";
                var objects = base.SortObjects(base.CreateDifficultyHitObjects(beatmap, mods)).ToList();
                var skills = base.CreateSkills(beatmap, mods);

                for (int i = 0; i < skills.Length; i++)
                {
                    var skill = skills[i];
                    string name = skill.GetType().Name + (skill.GetType() == skills.ElementAtOrDefault(i + 1)?.GetType() ? " (with sliders)" : string.Empty);
                    owner.time($"skill {rate}: {name}", () =>
                    {
                        foreach (var obj in objects)
                            skill.Process(obj);
                        return skill.DifficultyValue();
                    });
                }
            }

            protected override IEnumerable<DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods)
                => owner.time("7 difficulty objects", () => base.CreateDifficultyHitObjects(beatmap, mods).ToList());

            protected override IEnumerable<DifficultyHitObject> SortObjects(IEnumerable<DifficultyHitObject> input)
            {
                var sorted = owner.time("8 sort objects", () => base.SortObjects(input).ToList());
                processingStart = Stopwatch.GetTimestamp();
                return sorted;
            }

            protected override Skill[] CreateSkills(IBeatmap beatmap, Mod[] mods) => owner.time("9 create skills", () => base.CreateSkills(beatmap, mods));

            protected override DifficultyAttributes CreateDifficultyAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills)
            {
                if (processingStart != 0)
                {
                    // the skill loop runs between sorting the objects and creating the attributes.
                    double ms = Stopwatch.GetElapsedTime(processingStart).TotalMilliseconds;
                    owner.add("10 skill processing", ms, 0);
                    owner.nestedMs += ms;
                    processingStart = 0;
                }

                return owner.time("11 difficulty attributes", () => base.CreateDifficultyAttributes(beatmap, mods, skills));
            }
        }
    }
}
