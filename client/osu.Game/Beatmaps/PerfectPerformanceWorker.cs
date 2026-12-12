// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Game.Beatmaps.Formats;
using osu.Game.IO;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;

namespace osu.Game.Beatmaps
{
    /// <summary>
    /// The scheduling priority of the separate Max PP process, compared to the game.
    /// </summary>
    public enum PerfectPerformanceWorkerPriority
    {
        [System.ComponentModel.Description("Lowest (idle)")]
        Lowest,

        [System.ComponentModel.Description("Low")]
        Low,

        [System.ComponentModel.Description("Normal")]
        Normal,

        [System.ComponentModel.Description("High")]
        High,
    }

    /// <summary>
    /// Runs the Max PP precalculation in a separate process started from the game executable.
    /// The process uses the server garbage collector, which lets several calculations run at once, while the game keeps
    /// its own collector and its low-latency mode during gameplay. Results go to the same SQLite cache as calculations made in the game.
    /// </summary>
    public static class PerfectPerformanceWorker
    {
        public const string ARGUMENT = "--ritsu-pp-worker";

        /// <summary>
        /// The executable which accepts <see cref="ARGUMENT"/>. Set by the desktop entry point; when null, the precalculation runs inside the game.
        /// </summary>
        public static string? ExecutablePath { get; set; }

        /// <param name="Workers">The number of difficulties calculated at once, or null for the default.</param>
        /// <param name="ParentProcessId">The game process. The worker exits when it is gone, so it never outlives the game.</param>
        internal sealed record Job(string DatabasePath, bool Full, int DifficultyVersion, Map[] Maps, int? Workers = null, int? ParentProcessId = null);

        /// <param name="Hash">The SHA-256 of the file, as stored in the library and used in cache keys.</param>
        /// <param name="MD5">The MD5 of the file, checked before calculating.</param>
        /// <param name="Path">The full path of the .osu file.</param>
        internal sealed record Map(string Hash, string MD5, string Path);

        /// <summary>
        /// A line written to standard output: the number of variants done (including those already in the cache) and unavailable so far.
        /// </summary>
        internal const string PROGRESS_PREFIX = "ritsu-pp-progress ";

        /// <summary>
        /// A line written once at the end with where the time went, for diagnostics.
        /// </summary>
        internal const string TIMING_PREFIX = "ritsu-pp-timing ";

        /// <summary>
        /// Starts the worker for a job. The caller reads progress from standard output and kills the process to stop it.
        /// </summary>
        public static ProcessPriorityClass PriorityClassFor(PerfectPerformanceWorkerPriority priority) => priority switch
        {
            PerfectPerformanceWorkerPriority.Lowest => ProcessPriorityClass.Idle,
            PerfectPerformanceWorkerPriority.Normal => ProcessPriorityClass.Normal,
            PerfectPerformanceWorkerPriority.High => ProcessPriorityClass.AboveNormal,
            _ => ProcessPriorityClass.BelowNormal,
        };

        /// <summary>
        /// Changes the priority of a running worker. Returns false when the process has exited or the change is not allowed.
        /// </summary>
        public static bool SetPriority(Process process, PerfectPerformanceWorkerPriority priority)
        {
            try
            {
                if (process.HasExited)
                    return false;

                process.PriorityClass = PriorityClassFor(priority);
                return true;
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or PlatformNotSupportedException)
            {
                return false;
            }
        }

        public static Process? Start(string jobPath, PerfectPerformanceWorkerPriority priority = PerfectPerformanceWorkerPriority.Low)
        {
            if (ExecutablePath == null)
                return null;

            var info = new ProcessStartInfo(ExecutablePath)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            info.ArgumentList.Add(ARGUMENT);
            info.ArgumentList.Add(jobPath);
            // measured on 1,000 difficulties with 8 variants each (i7-14700KF): the server collector lets the workers run in parallel,
            // its dynamic adaptation (DATAS) started with too few heaps and caused dozens of full collections (5.8 s → 5.2 s without it),
            // and compiling fully optimised code up front suits a process that runs a few seconds (5.1 s → 2.4 s).
            info.Environment["DOTNET_gcServer"] = "1";
            info.Environment["DOTNET_GCDynamicAdaptationMode"] = "0";
            info.Environment["DOTNET_TieredCompilation"] = "0";

            var process = Process.Start(info);
            if (process == null)
                return null;

            SetPriority(process, priority);
            return process;
        }

        /// <summary>
        /// The entry point of the worker process. Returns the process exit code.
        /// </summary>
        public static int Run(string jobPath, Ruleset ruleset)
        {
            try
            {
                disablePowerThrottling();

                var job = JsonConvert.DeserializeObject<Job>(File.ReadAllText(jobPath))
                          ?? throw new InvalidDataException("The Max PP job file is empty.");
                if (job.ParentProcessId is int parent)
                    exitWithParent(parent);

                var storage = new PerfectPerformanceStorage(job.DatabasePath);
                return Calculate(job, ruleset, storage, line => Console.Out.WriteLine(line), CancellationToken.None, job.Workers);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                return 1;
            }
        }

        /// <summary>
        /// Calculates every variant of every map of a job that is not complete in <paramref name="storage"/> yet.
        /// </summary>
        internal static int Calculate(Job job, Ruleset ruleset, PerfectPerformanceStorage storage, Action<string> report, CancellationToken token, int? workers = null)
        {
            var variants = PerfectPerformanceWarmup.CreateVariants(ruleset.RulesetInfo, job.Full).ToArray();
            var groups = PerfectPerformanceWarmup.GroupVariantsForConversion(variants, job.Full).ToArray();
            string[] modKeys = variants.Select(BeatmapDifficultyCache.CreatePerfectPerformanceModKey).ToArray();
            var modKeyOf = variants.Select((mods, index) => (mods, index)).ToDictionary(pair => pair.mods, pair => modKeys[pair.index]);

            var wall = Stopwatch.StartNew();
            long loadTicks = 0, saveTicks = 0;

            // what is already complete, per preset, so a restarted worker skips it.
            var complete = new HashSet<string>();
            foreach (string modKey in modKeys.Distinct())
            {
                string preset = PerfectPerformanceStorage.Preset(JsonConvert.DeserializeObject<string[]>(
                    BeatmapDifficultyCache.CreateStablePerformanceKey(job.DifficultyVersion, ruleset.ShortName, string.Empty, modKey))!);
                foreach (var (key, entry) in storage.ReadPreset(preset))
                {
                    if (entry.Stars.HasValue && entry.Attributes != null)
                        complete.Add(key);
                }
            }

            double presetMs = wall.Elapsed.TotalMilliseconds;
            int total = job.Maps.Length * variants.Length;
            int done = 0;
            int unavailable = 0;
            var pending = new List<KeyValuePair<string, PerfectPerformanceStorage.Entry>>();
            object pendingLock = new object();
            var reportTimer = Stopwatch.StartNew();

            void flush()
            {
                List<KeyValuePair<string, PerfectPerformanceStorage.Entry>> batch;
                lock (pendingLock)
                {
                    if (pending.Count == 0)
                        return;

                    batch = new List<KeyValuePair<string, PerfectPerformanceStorage.Entry>>(pending);
                    pending.Clear();
                }

                long start = Stopwatch.GetTimestamp();
                storage.Save(batch);
                Interlocked.Add(ref saveTicks, Stopwatch.GetTimestamp() - start);
            }

            void progress(bool force = false)
            {
                lock (reportTimer)
                {
                    if (!force && reportTimer.ElapsedMilliseconds < 250)
                        return;

                    reportTimer.Restart();
                    report($"{PROGRESS_PREFIX}{Volatile.Read(ref done)} {total} {Volatile.Read(ref unavailable)}");
                }
            }

            var options = new ParallelOptions { MaxDegreeOfParallelism = workers ?? BeatmapDifficultyCache.DefaultPerformanceWorkers, CancellationToken = token };

            Parallel.ForEach(job.Maps, options, map =>
            {
                string keyOf(Mod[] mods) => BeatmapDifficultyCache.CreateStablePerformanceKey(job.DifficultyVersion, ruleset.ShortName, map.Hash, modKeyOf[mods]);

                var missing = variants.Where(mods => !complete.Contains(keyOf(mods))).ToHashSet();
                Interlocked.Add(ref done, variants.Length - missing.Count);

                if (missing.Count > 0)
                {
                    long loadStart = Stopwatch.GetTimestamp();
                    var working = load(map, ruleset);
                    Interlocked.Add(ref loadTicks, Stopwatch.GetTimestamp() - loadStart);
                    var sliderEvents = new SliderEventGenerator.EventCache();

                    foreach (var group in groups)
                    {
                        // every variant of a group shares one playable beatmap, as in the game.
                        var shared = working == null ? null : new BeatmapDifficultyCache.PlayableCachedWorkingBeatmap(working, shareHidden: group.Length > 1, sliderEvents: sliderEvents);

                        foreach (var mods in group)
                        {
                            token.ThrowIfCancellationRequested();

                            if (!missing.Contains(mods))
                                continue;

                            var entry = shared == null ? null : calculate(ruleset, shared, working!.BeatmapInfo, mods);
                            if (entry is { } value)
                            {
                                lock (pendingLock)
                                    pending.Add(new KeyValuePair<string, PerfectPerformanceStorage.Entry>(keyOf(mods), value));
                            }
                            else
                                Interlocked.Increment(ref unavailable);

                            Interlocked.Increment(ref done);
                        }
                    }
                }

                bool full;
                lock (pendingLock)
                    full = pending.Count >= 500;
                if (full)
                    flush();

                progress();
            });

            flush();
            progress(force: true);
            report($"{TIMING_PREFIX}workers={options.MaxDegreeOfParallelism} serverGC={System.Runtime.GCSettings.IsServerGC} total={wall.Elapsed.TotalMilliseconds:F0}ms "
                   + $"presets={presetMs:F0}ms load={TimeSpan.FromTicks(loadTicks * TimeSpan.TicksPerSecond / Stopwatch.Frequency).TotalMilliseconds:F0}ms(sum) "
                   + $"save={TimeSpan.FromTicks(saveTicks * TimeSpan.TicksPerSecond / Stopwatch.Frequency).TotalMilliseconds:F0}ms gc={GC.CollectionCount(0)}/{GC.CollectionCount(2)} pause={GC.GetTotalPauseDuration().TotalMilliseconds:F0}ms");
            return 0;
        }

        private static PerfectPerformanceStorage.Entry? calculate(Ruleset ruleset, BeatmapDifficultyCache.PlayableCachedWorkingBeatmap shared, BeatmapInfo beatmap, Mod[] mods)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                var result = BeatmapDifficultyCache.CalculatePerfect(ruleset, shared, beatmap, mods.Select(mod => mod.DeepClone()).ToArray(), timeout.Token);
                double? pp = result.PerformanceAttributes?.Total;
                if (pp is not double value || !double.IsFinite(value) || value < 0)
                    return null;

                return new PerfectPerformanceStorage.Entry(value, result.Stars, result.MaxCombo, result.Perfect?.Serialize());
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                Logger.Log($"Max PP worker could not calculate {beatmap.MD5Hash}: {e.Message}");
                return null;
            }
        }

        private static WorkingBeatmap? load(Map map, Ruleset ruleset)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(map.Path);
                if (!string.Equals(Convert.ToHexStringLower(MD5.HashData(bytes)), map.MD5, StringComparison.Ordinal))
                    return null;

                using var stream = new MemoryStream(bytes);
                using var reader = new LineBufferedReader(stream);
                var beatmap = Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
                beatmap.BeatmapInfo.Ruleset = ruleset.RulesetInfo;
                beatmap.BeatmapInfo.MD5Hash = map.MD5;
                beatmap.BeatmapInfo.Hash = map.Hash;
                return new FlatWorkingBeatmap(beatmap);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
            {
                return null;
            }
        }

        private static void exitWithParent(int processId)
        {
            Process parent;

            try
            {
                parent = Process.GetProcessById(processId);
            }
            catch (ArgumentException)
            {
                Environment.Exit(2);
                return;
            }

            new Thread(() =>
            {
                parent.WaitForExit();
                Environment.Exit(2);
            }) { IsBackground = true, Name = "Ritsu PP worker parent watch" }.Start();
        }

        /// <summary>
        /// Windows may treat a process without a window as an efficiency-mode background process and run it on efficiency cores or at lower clocks.
        /// The worker already runs below normal priority, so it opts out of that throttling to finish sooner.
        /// </summary>
        private static void disablePowerThrottling() => DisablePowerThrottling(PowerThrottlingExecutionSpeed);

        /// <summary>Power throttling control bit for execution speed (EcoQoS).</summary>
        public const uint PowerThrottlingExecutionSpeed = 1;

        /// <summary>Power throttling control bit for timer resolution.</summary>
        public const uint PowerThrottlingIgnoreTimerResolution = 4;

        /// <summary>
        /// Opts the current process out of the Windows power throttling named by <paramref name="controlMask"/>.
        /// Does nothing on other platforms.
        /// </summary>
        public static void DisablePowerThrottling(uint controlMask)
        {
            if (!OperatingSystem.IsWindows())
                return;

            var state = new PowerThrottlingState { Version = 1, ControlMask = controlMask, StateMask = 0 };
            SetProcessInformation(Process.GetCurrentProcess().Handle, 4, ref state, Marshal.SizeOf<PowerThrottlingState>());
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PowerThrottlingState
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr process, int informationClass, ref PowerThrottlingState information, int size);
    }
}
