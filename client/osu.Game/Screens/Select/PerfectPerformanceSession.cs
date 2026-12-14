// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Screens.Select
{
    internal enum PerfectPerformanceState { Pending, Available, Unavailable }

    internal readonly record struct PerfectPerformanceResult(PerfectPerformanceState State, double Value = 0);

    internal sealed class PerfectPerformanceSession : IDisposable
    {
        private readonly object sync = new object();
        private readonly Dictionary<(Guid id, string hash), PerfectPerformanceResult> results = new Dictionary<(Guid id, string hash), PerfectPerformanceResult>();
        private readonly Queue<BeatmapInfo> queue = new Queue<BeatmapInfo>();
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private readonly Func<BeatmapInfo, (bool found, double value)> tryCached;
        private readonly Func<BeatmapInfo, CancellationToken, double?> calculate;
        private readonly Action flush;
        private readonly bool processMissingValues;
        private readonly string? rulesetName;
        private readonly string? modKey;

        internal bool CalculatesMissingValues { get; }
        private readonly Action<PerfectPerformanceSession> changed;
        private readonly Stopwatch elapsed = Stopwatch.StartNew();
        private bool running;
        private int completed;
        private int cacheHits;
        private int failures;
        private Guid? currentBeatmap;
        private long currentStart;

        /// <summary>
        /// The number of difficulties calculated at once, the same as the automatic precalculation.
        /// </summary>
        internal static int DefaultWorkers => BeatmapDifficultyCache.DefaultPerformanceWorkers;

        private readonly int workers = 1;
        private int lastReported;
        internal bool CalculatesStars { get; }

        internal PerfectPerformanceSession(BeatmapDifficultyCache cache, RulesetInfo? ruleset, IReadOnlyList<Mod>? mods, Action<PerfectPerformanceSession> changed,
                                           bool allowCalculations = true, bool requireStars = false)
        {
            var lookup = cache.CreatePerfectPerformanceLookup(ruleset, mods);
            CalculatesStars = requireStars;
            tryCached = beatmap => (lookup.TryGet(beatmap, out double value, requireStars), value);
            calculate = allowCalculations
                ? (beatmap, token) => lookup.CalculateInBackground(beatmap, token, requireStars)
                : (beatmap, _) => lookup.ReadPersisted(beatmap, loadPreset: true);
            workers = cache.BenchmarkWorkers ?? DefaultWorkers;
            flush = cache.FlushPerfectPerformanceCache;
            this.changed = changed;
            processMissingValues = true;
            CalculatesMissingValues = allowCalculations;
            rulesetName = ruleset?.ShortName;
            modKey = lookup.SessionKey;
            Logger.Log($"Ritsu PP calculation session started, calculations enabled: {allowCalculations}");
        }

        internal PerfectPerformanceSession(Func<BeatmapInfo, (bool found, double value)> tryCached, Func<BeatmapInfo, CancellationToken, double?> calculate, Action flush, Action<PerfectPerformanceSession> changed, bool allowCalculations = true)
        {
            this.tryCached = tryCached;
            this.calculate = calculate;
            this.flush = flush;
            this.changed = changed;
            processMissingValues = allowCalculations;
            CalculatesMissingValues = allowCalculations;
        }

        internal bool Matches(RulesetInfo? ruleset, IReadOnlyList<Mod>? mods, bool calculateMissing, bool requireStars)
            => CalculatesMissingValues == calculateMissing && CalculatesStars == requireStars && rulesetName == ruleset?.ShortName
               && modKey == BeatmapDifficultyCache.CreatePerfectPerformanceSessionKey(mods);

        internal (int completed, int total, int cached, int failures) Progress
        {
            get { lock (sync) return (completed, results.Count, cacheHits, failures); }
        }

        internal PerfectPerformanceResult Get(BeatmapInfo beatmap)
        {
            lock (sync)
            {
                var key = (beatmap.ID, beatmap.Hash);
                if (results.TryGetValue(key, out var existing)) return existing;
                if (cancellation.IsCancellationRequested) return new PerfectPerformanceResult(PerfectPerformanceState.Unavailable);
                try
                {
                    var cached = tryCached(beatmap);
                    if (cached.found)
                    {
                        cacheHits++;
                        completed++;
                        return results[key] = new PerfectPerformanceResult(PerfectPerformanceState.Available, cached.value);
                    }
                }
                catch (Exception e)
                {
                    if (failures < 5) Logger.Error(e, $"Ritsu PP cache lookup failed for beatmap {beatmap.ID}");
                    failures++;
                    completed++;
                    return results[key] = new PerfectPerformanceResult(PerfectPerformanceState.Unavailable);
                }
                if (!processMissingValues)
                {
                    completed++;
                    return results[key] = new PerfectPerformanceResult(PerfectPerformanceState.Unavailable);
                }
                var pending = new PerfectPerformanceResult(PerfectPerformanceState.Pending);
                results[key] = pending;
                queue.Enqueue(beatmap);
                if (!running)
                {
                    running = true;
                    changed(this);
                    _ = Task.Run(run);
                }
                return pending;
            }
        }

        private void run()
        {
            using var diagnosticTimer = new Timer(_ =>
            {
                lock (sync)
                {
                    if (currentBeatmap == null) return;
                    Logger.Log($"Ritsu PP active: {completed}/{results.Count}, cached={cacheHits}, unavailable={failures}, beatmap={currentBeatmap}, current={elapsed.ElapsedMilliseconds - currentStart}ms, elapsed={elapsed.ElapsedMilliseconds}ms");
                }
            }, null, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(15));
            try
            {
                while (true)
                {
                    if (workers == 1)
                        work();
                    else
                        Task.WaitAll(Enumerable.Range(0, workers).Select(_ => Task.Run(work)).ToArray());

                    // a difficulty queued after the last worker found the queue empty is picked up here.
                    lock (sync)
                    {
                        if (queue.Count > 0)
                            continue;

                        running = false;
                        break;
                    }
                }

                var progress = Progress;
                Logger.Log($"Ritsu PP session batch finished in {elapsed.ElapsedMilliseconds}ms with {workers} worker(s): {progress.completed}/{progress.total}, cached={progress.cached}, unavailable={progress.failures}");
                changed(this);
            }
            catch (Exception e) when (e is OperationCanceledException || (e is AggregateException aggregate && aggregate.InnerExceptions.All(inner => inner is OperationCanceledException)))
            {
                var progress = Progress;
                Logger.Log($"Ritsu PP session cancelled after {elapsed.ElapsedMilliseconds}ms: {progress.completed}/{progress.total}, cached={progress.cached}, unavailable={progress.failures}");
            }
            catch (Exception e)
            {
                Logger.Error(e, "Ritsu PP session failed");
                lock (sync)
                {
                    running = false;
                    foreach (var id in new List<(Guid id, string hash)>(results.Keys))
                    {
                        if (results[id].State != PerfectPerformanceState.Pending) continue;
                        results[id] = new PerfectPerformanceResult(PerfectPerformanceState.Unavailable);
                        completed++;
                        failures++;
                    }
                    queue.Clear();
                }
                changed(this);
            }
            finally
            {
                flush();
            }
        }

        /// <summary>
        /// Calculates queued difficulties until the queue is empty. Several of these run at once when <see cref="workers"/> is above one.
        /// </summary>
        private void work()
        {
            {
                while (true)
                {
                    BeatmapInfo beatmap;
                    lock (sync)
                    {
                        cancellation.Token.ThrowIfCancellationRequested();
                        if (queue.Count == 0)
                            break;
                        beatmap = queue.Dequeue();
                        currentBeatmap = beatmap.ID;
                        currentStart = elapsed.ElapsedMilliseconds;
                    }
                    double? pp;
                    try { pp = calculate(beatmap, cancellation.Token); }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { throw; }
                    catch (OperationCanceledException) { pp = null; }
                    catch (Exception e)
                    {
                        if (failures < 5) Logger.Error(e, $"Ritsu PP calculation failed for beatmap {beatmap.ID}");
                        pp = null;
                    }
                    lock (sync)
                    {
                        currentBeatmap = null;
                        results[(beatmap.ID, beatmap.Hash)] = pp.HasValue ? new PerfectPerformanceResult(PerfectPerformanceState.Available, pp.Value) : new PerfectPerformanceResult(PerfectPerformanceState.Unavailable);
                        completed++;
                        if (!pp.HasValue) failures++;
                    }
                    if (Interlocked.Increment(ref lastReported) >= 5)
                    {
                        Interlocked.Exchange(ref lastReported, 0);
                        var current = Progress;
                        if ((current.completed - current.cached) % 250 == 0)
                            Logger.Log($"Ritsu PP progress: {current.completed}/{current.total}, cached={current.cached}, unavailable={current.failures}, elapsed={elapsed.ElapsedMilliseconds}ms");
                        changed(this);
                    }
                }
            }
        }

        public void Dispose()
        {
            cancellation.Cancel();
            _ = Task.Run(flush);
        }
    }
}
