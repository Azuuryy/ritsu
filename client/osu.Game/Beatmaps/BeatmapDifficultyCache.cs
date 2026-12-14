// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using osu.Framework.Statistics;
using osu.Framework.Platform;
using osu.Game.Online.API;
using osu.Framework.Allocation;
using osu.Framework.Audio.Track;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics.Textures;
using osu.Framework.Lists;
using osu.Framework.Logging;
using osu.Framework.Threading;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.IO;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osu.Game.Scoring;
using osu.Game.Skinning;
using osu.Game.Storyboards;
using osu.Game.Utils;

namespace osu.Game.Beatmaps
{
    /// <summary>
    /// A component which performs and acts as a central cache for difficulty calculations of beatmap/ruleset/mod combinations.
    /// Currently not persisted between game sessions.
    /// </summary>
    public partial class BeatmapDifficultyCache : MemoryCachingComponent<BeatmapDifficultyCache.DifficultyCacheLookup, StarDifficulty?>
    {
        // Too many simultaneous updates can lead to stutters. One thread seems to work fine for song select display purposes.
        private readonly ThreadedTaskScheduler updateScheduler = new ThreadedTaskScheduler(1, nameof(BeatmapDifficultyCache));

        /// <summary>
        /// All bindables that should be updated along with the current ruleset + mods.
        /// </summary>
        private readonly WeakList<BindableStarDifficulty> trackedBindables = new WeakList<BindableStarDifficulty>();

        /// <summary>
        /// Cancellation sources used by tracked bindables.
        /// </summary>
        private readonly List<CancellationTokenSource> linkedCancellationSources = new List<CancellationTokenSource>();

        /// <summary>
        /// Lock to be held when operating on <see cref="trackedBindables"/> or <see cref="linkedCancellationSources"/>.
        /// </summary>
        private readonly Lock bindableUpdateLock = new Lock();

        private CancellationTokenSource trackedUpdateCancellationSource = new CancellationTokenSource();

        [Resolved]
        private BeatmapManager beatmapManager { get; set; } = null!;

        [Resolved]
        private Bindable<RulesetInfo> currentRuleset { get; set; } = null!;

        [Resolved]
        private Bindable<IReadOnlyList<Mod>> currentMods { get; set; } = null!;

        private const string performance_cache_file = "ritsu/perfect-pp-cache-v2.json";
        private const int performance_algorithm_version = 1;
        private readonly object performanceCacheLock = new object();
        private readonly Dictionary<string, PerfectPerformanceStorage.Entry> performanceCache = new Dictionary<string, PerfectPerformanceStorage.Entry>();
        private readonly Dictionary<string, PerfectPerformanceStorage.Entry> pendingPerformance = new Dictionary<string, PerfectPerformanceStorage.Entry>();
        private PerfectPerformanceStorage? performanceStorage;
        private readonly ThreadedTaskScheduler backgroundScheduler = new ThreadedTaskScheduler(Math.Min(8, Math.Max(1, Environment.ProcessorCount - 2)), "Ritsu PP background");
        private const int performance_save_threshold = 200;
        private readonly object performanceCacheWriteLock = new object();
        private bool performanceSaveQueued;

        internal int? BenchmarkWorkers { get; private set; }

        /// <summary>
        /// The full path of the SQLite Max PP cache, when it could be opened.
        /// </summary>
        internal string? PerformanceDatabasePath { get; private set; }

        /// <summary>
        /// The number of difficulties calculated at once by default. With the workstation garbage collector, collections stop every worker
        /// and more than two workers were measured slower; with the server collector, up to eight workers kept scaling on a 28-thread CPU.
        /// </summary>
        /// <summary>
        /// The number of difficulties calculated at once by the separate Max PP process, which always uses the server collector.
        /// </summary>
        internal static int WorkerProcessWorkers => Math.Clamp(Environment.ProcessorCount / 3, 1, 8);

        internal static int DefaultPerformanceWorkers => System.Runtime.GCSettings.IsServerGC
            ? Math.Clamp(Environment.ProcessorCount / 3, 1, 8)
            : Math.Min(2, Math.Max(1, Environment.ProcessorCount - 2));

        [BackgroundDependencyLoader]
        private void load(Storage storage, GameHost host)
        {
            Storage local = storage is OsuStorage osuStorage ? host.GetStorage(osuStorage.DefaultStoragePath) : storage;
            string path = "ritsu/perfect-pp-cache.db";
            if (int.TryParse(Environment.GetEnvironmentVariable("RITSU_PP_BENCHMARK_WORKERS"), out int workers) && workers is 1 or 2 or 4 or 8)
            {
                BenchmarkWorkers = Math.Min(workers, Math.Max(1, Environment.ProcessorCount - 2));
                path = $"ritsu/pp-benchmark/{workers}-{Guid.NewGuid():N}.db";
                Logger.Log($"Ritsu Max PP benchmark: {BenchmarkWorkers} worker(s), cold cache at {local.GetFullPath(path)}");
            }

            // ritsu: perfect-pp-cache-v1.json is no longer read. Its keys contained the identifier of the build which wrote them,
            // so no later build could match them, and loading it kept about 12 MB of keys in memory. The file is left in place.

            try
            {
                performanceStorage = new PerfectPerformanceStorage(local.GetFullPath(path, true));
                PerformanceDatabasePath = local.GetFullPath(path);
                if (!BenchmarkWorkers.HasValue)
                    performanceStorage.ImportJson(() => loadPerformanceCache(storage, performance_cache_file));
            }
            catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException or UnauthorizedAccessException)
            {
                Logger.Error(e, "Failed to open the Ritsu PP cache");
                if (!BenchmarkWorkers.HasValue)
                {
                    foreach (var pair in loadPerformanceCache(storage, performance_cache_file))
                        performanceCache[pair.Key] = new PerfectPerformanceStorage.Entry(pair.Value);
                }
            }
        }

        internal static Dictionary<string, double> loadPerformanceCache(Storage storage, string filename)
        {
            try
            {
                if (!storage.Exists(filename)) return new Dictionary<string, double>();
                using var stream = storage.GetStream(filename, FileAccess.Read, FileMode.Open);
                using var reader = new StreamReader(stream);
                return JsonConvert.DeserializeObject<Dictionary<string, double>>(reader.ReadToEnd()) ?? new Dictionary<string, double>();
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                Logger.Error(e, $"Failed to load Ritsu PP cache {filename}");
                return new Dictionary<string, double>();
            }
        }

        internal static string CreateStablePerformanceKey(int difficultyVersion, string ruleset, string beatmapHash, string mods)
            => JsonConvert.SerializeObject(new[] { performance_algorithm_version.ToString(), difficultyVersion.ToString(), ruleset, beatmapHash, mods });

        internal static void WritePerformanceCache(Storage storage, string filename, IReadOnlyDictionary<string, double> entries)
        {
            using var stream = storage.CreateFileSafely(filename);
            using var writer = new StreamWriter(stream);
            writer.Write(JsonConvert.SerializeObject(entries));
        }

        internal static IEnumerable<Mod> FilterPerformanceMods(IEnumerable<Mod>? mods)
            => NormaliseRateMods(mods).Where(AffectsDifficultyAttributes);

        private static readonly ConcurrentDictionary<(Assembly, Type), Type?> rate_mod_equivalents = new ConcurrentDictionary<(Assembly, Type), Type?>();

        /// <summary>
        /// Ritsu: Nightcore and Daycore only differ from Double Time and Half Time by the pitch of the track, and the pitch setting of
        /// Double Time and Half Time only changes the sound, so they have the same difficulty and performance. They are replaced by
        /// Double Time and Half Time at the same speed, so every variant shares one cached value instead of being calculated again.
        /// </summary>
        internal static IEnumerable<Mod> NormaliseRateMods(IEnumerable<Mod>? mods)
            => mods?.Select(NormaliseRateMod) ?? Enumerable.Empty<Mod>();

        internal static Mod NormaliseRateMod(Mod mod)
        {
            switch (mod)
            {
                case ModNightcore nightcore:
                    return createEquivalent<ModDoubleTime>(nightcore, nightcore.SpeedChange.Value) ?? mod;

                case ModDaycore daycore:
                    return createEquivalent<ModHalfTime>(daycore, daycore.SpeedChange.Value) ?? mod;

                case ModDoubleTime { AdjustPitch.Value: true } doubleTime:
                    return createEquivalent<ModDoubleTime>(doubleTime, doubleTime.SpeedChange.Value) ?? mod;

                case ModHalfTime { AdjustPitch.Value: true } halfTime:
                    return createEquivalent<ModHalfTime>(halfTime, halfTime.SpeedChange.Value) ?? mod;

                default:
                    return mod;
            }
        }

        /// <summary>
        /// Creates the ruleset's own <typeparamref name="T"/> (found in the assembly of <paramref name="source"/>) at the given speed.
        /// </summary>
        private static Mod? createEquivalent<T>(Mod source, double speed) where T : ModRateAdjust
        {
            var type = rate_mod_equivalents.GetOrAdd((source.GetType().Assembly, typeof(T)), key =>
            {
                var candidates = key.Item1.GetTypes()
                                          .Where(t => !t.IsAbstract && key.Item2.IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
                                          .Take(2).ToArray();
                return candidates.Length == 1 ? candidates[0] : null;
            });

            if (type == null)
                return null;

            var equivalent = (ModRateAdjust)Activator.CreateInstance(type)!;
            equivalent.SpeedChange.Value = speed;

            // A difficulty change must stay part of the key.
            if (source is IKeepArOdRate from && equivalent is IKeepArOdRate to)
                to.KeepArAndOd.Value = from.KeepArAndOd.Value;

            return equivalent;
        }

        /// <summary>
        /// Whether a mod can change the difficulty attributes, or the maximum statistics of a perfect score, of a beatmap.
        /// Other mods can still change the performance of a score, which is then calculated again from stored attributes
        /// (see <see cref="PerfectPerformanceAttributes"/>), without a new difficulty calculation.
        /// </summary>
        internal static bool AffectsDifficultyAttributes(Mod mod) => ModUtils.FlattenMods(new[] { mod }).Any(m =>
            StarRatingApproximator.ModAffectsDifficulty(m)
            || m is IApplicableToBeatmapConverter or IApplicableAfterBeatmapConversion or IApplicableToBeatmapProcessor
                or IApplicableToHitObject or IApplicableToBeatmap or IApplicableToDifficulty);

        internal static string CreatePerfectPerformanceModKey(IEnumerable<Mod>? mods)
            => JsonConvert.SerializeObject(FilterPerformanceMods(mods).OrderBy(mod => mod.Acronym)
                .Select(mod => new { Type = mod.GetType().FullName, Settings = new APIMod(mod) }));

        /// <summary>
        /// Identifies every mod with its settings, including mods which only change the performance formula.
        /// </summary>
        internal static string CreatePerfectPerformanceSessionKey(IEnumerable<Mod>? mods)
            => JsonConvert.SerializeObject(NormaliseRateMods(mods).OrderBy(mod => mod.Acronym)
                .Select(mod => new { Type = mod.GetType().FullName, Settings = new APIMod(mod) }));

        internal Task<StarDifficulty?> GetProfileDifficultyAsync(BeatmapInfo map, RulesetInfo ruleset, IReadOnlyList<Mod> mods, CancellationToken token)
            => GetAsync(new DifficultyCacheLookup(map, ruleset, mods) { Background = true }, token);

        internal PerfectPerformanceLookup CreatePerfectPerformanceLookup(RulesetInfo? ruleset, IReadOnlyList<Mod>? mods)
            => new PerfectPerformanceLookup(this, ruleset, mods);

        internal sealed class PerfectPerformanceLookup
        {
            private readonly BeatmapDifficultyCache owner;
            private readonly RulesetInfo? ruleset;
            private readonly Mod[] mods;

            // every mod, for the performance calculator. Mods missing from `mods` do not change the difficulty attributes (see AffectsDifficultyAttributes).
            private readonly Mod[] allMods;
            private readonly bool hasPerformanceOnlyMods;
            private readonly Dictionary<string, Ruleset> rulesets = new Dictionary<string, Ruleset>();
            internal string ModKey { get; }
            internal string SessionKey { get; }
            private readonly Dictionary<string, int> versions = new Dictionary<string, int>();

            internal PerfectPerformanceLookup(BeatmapDifficultyCache owner, RulesetInfo? ruleset, IReadOnlyList<Mod>? mods)
            {
                this.owner = owner;
                this.ruleset = ruleset;
                this.mods = FilterPerformanceMods(mods).OrderBy(m => m.Acronym).Select(m => m.DeepClone()).ToArray();
                allMods = NormaliseRateMods(mods).OrderBy(m => m.Acronym).Select(m => m.DeepClone()).ToArray();
                hasPerformanceOnlyMods = allMods.Length != this.mods.Length;
                ModKey = CreatePerfectPerformanceModKey(this.mods);
                SessionKey = CreatePerfectPerformanceSessionKey(allMods);
            }

            /// <summary>
            /// The PP of a stored entry with all the mods of this lookup.
            /// Null when performance-only mods are selected and the entry has no stored attributes yet.
            /// </summary>
            private double? valueOf(BeatmapInfo beatmap, PerfectPerformanceStorage.Entry entry)
            {
                if (!hasPerformanceOnlyMods)
                    return entry.PP;

                if (entry.Attributes == null)
                    return null;

                Ruleset? instance;
                var info = ruleset ?? beatmap.Ruleset;
                lock (rulesets)
                {
                    if (!rulesets.TryGetValue(info.ShortName, out instance))
                    {
                        instance = info.CreateInstance();
                        rulesets[info.ShortName] = instance;
                    }
                }

                var attributes = owner.parsePerfectAttributes(entry.Attributes, instance);
                double? pp = attributes?.CalculatePerformance(instance, beatmap, allMods)?.Total;
                return pp is double value && double.IsFinite(value) && value >= 0 ? value : null;
            }

            private readonly Dictionary<string, Dictionary<string, PerfectPerformanceStorage.Entry>> loadedPresets = new Dictionary<string, Dictionary<string, PerfectPerformanceStorage.Entry>>();

            private string? getKey(BeatmapInfo beatmap)
            {
                if (owner.beatmapManager == null || string.IsNullOrEmpty(beatmap.Hash))
                    return null;
                var info = ruleset ?? beatmap.Ruleset;
                int version;
                lock (versions)
                {
                    if (!versions.TryGetValue(info.ShortName, out version))
                        versions[info.ShortName] = version = info.CreateInstance().CreateDifficultyCalculator(owner.beatmapManager.DefaultBeatmap).Version;
                }
                return CreateStablePerformanceKey(version, info.ShortName, beatmap.Hash, ModKey);
            }

            internal bool TryGet(BeatmapInfo beatmap, out double value, bool requireStars = false)
            {
                double? cached = getCached(getKey(beatmap)) is { } entry && (!requireStars || entry.Stars.HasValue) ? valueOf(beatmap, entry) : null;
                value = cached ?? 0;
                return cached.HasValue;
            }

            private PerfectPerformanceStorage.Entry? getCached(string? stable)
            {
                using var measurement = FrameProfileCapture.Measure("PerfectPP.Lookup");
                lock (owner.performanceCacheLock)
                {
                    if (stable != null && owner.performanceCache.TryGetValue(stable, out var entry) && double.IsFinite(entry.PP) && entry.PP >= 0)
                    {
                        FrameProfileCapture.Count("PerfectPP.hit", 1);
                        return entry;
                    }
                }
                FrameProfileCapture.Count("PerfectPP.miss", 1);
                return null;
            }

            internal double? ReadPersisted(BeatmapInfo beatmap, bool loadPreset)
                => readPersisted(getKey(beatmap), loadPreset) is { } entry ? valueOf(beatmap, entry) : null;

            internal StarDifficulty? ReadPreview(BeatmapInfo beatmap, bool loadPreset)
            {
                if (beatmap.Ruleset.ShortName != "osu")
                    return null;

                string? stable = getKey(beatmap);
                if (stable == null)
                    return null;

                lock (owner.performanceCacheLock)
                {
                    if (owner.performanceCache.TryGetValue(stable, out var cached) && cached.Preview is StarDifficulty preview)
                        return preview;
                }

                return readPersisted(stable, loadPreset)?.Preview;
            }

            internal void RememberPreview(BeatmapInfo beatmap, StarDifficulty difficulty)
            {
                string? stable = getKey(beatmap);
                if (stable != null)
                    rememberDifficulty(stable, difficulty);
            }

            private void rememberDifficulty(string stable, StarDifficulty difficulty)
            {
                if (difficulty.PerformanceAttributes?.Total is double value && double.IsFinite(value) && value >= 0)
                    owner.rememberPerformance(stable, new PerfectPerformanceStorage.Entry(value, difficulty.Stars, difficulty.MaxCombo, difficulty.Perfect?.Serialize()));
            }

            private PerfectPerformanceStorage.Entry? readPersisted(string? stable, bool loadPreset)
            {
                if (stable == null || owner.performanceStorage == null)
                    return null;

                try
                {
                    if (!loadPreset)
                        return owner.performanceStorage.ReadEntry(stable);

                    string preset = PerfectPerformanceStorage.Preset(JsonConvert.DeserializeObject<string[]>(stable)!);
                    lock (loadedPresets)
                    {
                        if (!loadedPresets.TryGetValue(preset, out var entries))
                            loadedPresets.Add(preset, entries = owner.performanceStorage.ReadPreset(preset));

                        return entries.TryGetValue(stable, out var entry) ? entry : null;
                    }
                }
                catch (Microsoft.Data.Sqlite.SqliteException e)
                {
                    Logger.Error(e, "Failed to read the Ritsu PP cache");
                    return null;
                }
            }

            internal double? Calculate(BeatmapInfo beatmap, CancellationToken cancellationToken) =>
                CalculateAsync(beatmap, cancellationToken, background: false).GetAwaiter().GetResult();

            /// <summary>
            /// Calculates a missing value for a Song Select session on the background threads, so several difficulties can be calculated at once
            /// without delaying the single thread used for previews. The result is kept like a foreground calculation.
            /// </summary>
            internal double? CalculateInBackground(BeatmapInfo beatmap, CancellationToken cancellationToken, bool requireStars = false) =>
                CalculateAsync(beatmap, cancellationToken, background: false, backgroundThreads: true, requireStars: requireStars).GetAwaiter().GetResult();

            internal async Task<double?> CalculateAsync(BeatmapInfo beatmap, CancellationToken cancellationToken, bool background, bool loadPreset = true, Lazy<WorkingBeatmap>? workingBeatmap = null, Action? onCacheMiss = null,
                                                            Lazy<PlayableCachedWorkingBeatmap>? sharedPlayableBeatmap = null, bool backgroundThreads = false, bool requireStars = false)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string? stable = getKey(beatmap);

                // the background precalculation also fills the stars and the attributes of entries saved before they were stored.
                bool complete(PerfectPerformanceStorage.Entry entry) => background
                    ? entry.Stars.HasValue && entry.Attributes != null
                    : !requireStars || entry.Stars.HasValue;

                if (getCached(stable) is { } memory && complete(memory) && valueOf(beatmap, memory) is double fromMemory)
                    return fromMemory;

                if (readPersisted(stable, loadPreset) is { } stored && complete(stored) && valueOf(beatmap, stored) is double fromStorage)
                    return fromStorage;

                onCacheMiss?.Invoke();
                using var measurement = FrameProfileCapture.Measure("PerfectPP.Calculate");
                var key = new DifficultyCacheLookup(beatmap, ruleset ?? beatmap.Ruleset, mods)
                {
                    Background = background || backgroundThreads,
                    WarmupOnly = background,
                    WorkingBeatmap = workingBeatmap,
                    SharedPlayableBeatmap = sharedPlayableBeatmap,
                };
                var difficulty = await owner.GetAsync(key, cancellationToken).ConfigureAwait(false);
                if (stable != null && difficulty.HasValue)
                    rememberDifficulty(stable, difficulty.Value);

                if (hasPerformanceOnlyMods)
                {
                    var serialized = difficulty?.Perfect?.Serialize();
                    return serialized == null || difficulty?.PerformanceAttributes?.Total is not double
                        ? null
                        : valueOf(beatmap, new PerfectPerformanceStorage.Entry(difficulty.Value.PerformanceAttributes!.Total, Attributes: serialized));
                }

                double? pp = difficulty?.PerformanceAttributes?.Total;
                return pp is double result && double.IsFinite(result) && result >= 0 ? result : null;
            }
        }

        private readonly Dictionary<string, PerfectPerformanceAttributes?> parsedPerfectAttributes = new Dictionary<string, PerfectPerformanceAttributes?>();

        /// <summary>
        /// Reads stored attributes once and keeps them, since performance-only mods are applied to the same entries many times while a library is shown.
        /// </summary>
        private PerfectPerformanceAttributes? parsePerfectAttributes(string serialized, Ruleset ruleset)
        {
            lock (parsedPerfectAttributes)
            {
                if (parsedPerfectAttributes.TryGetValue(serialized, out var parsed))
                    return parsed;
            }

            var attributes = PerfectPerformanceAttributes.Deserialize(serialized, ruleset);

            lock (parsedPerfectAttributes)
            {
                if (parsedPerfectAttributes.Count > 16384)
                    parsedPerfectAttributes.Clear();
                parsedPerfectAttributes[serialized] = attributes;
            }

            return attributes;
        }

        private void rememberPerformance(string key, PerfectPerformanceStorage.Entry value)
        {
            lock (performanceCacheLock)
            {
                if (performanceCache.TryGetValue(key, out var existing) && existing.Stars.HasValue && (existing.Attributes != null || value.Attributes == null))
                    return;

                performanceCache[key] = value;
                if (performanceCache.Count > 65536)
                    performanceCache.Remove(performanceCache.Keys.First());
                if (performanceStorage == null)
                    return;

                pendingPerformance[key] = value;
                queuePerformanceSave();
            }
        }

        private void queuePerformanceSave()
        {
            if (performanceSaveQueued || pendingPerformance.Count < performance_save_threshold)
                return;

            performanceSaveQueued = true;
            _ = Task.Run(() =>
            {
                bool saved = savePerformanceCache();
                lock (performanceCacheLock)
                {
                    performanceSaveQueued = false;
                    if (saved)
                        queuePerformanceSave();
                }
            });
        }

        internal void FlushPerfectPerformanceCache() => savePerformanceCache();

        internal bool HasPerfectPerformanceMarker(string marker) => performanceStorage?.HasMarker(marker) == true;

        /// <summary>
        /// Removes every Max PP value, in memory and in the SQLite cache, so the next precalculation calculates everything again.
        /// Must not run while a precalculation writes to the cache (see <see cref="PerfectPerformanceWarmup.ClearCache"/>).
        /// </summary>
        internal void ClearPerfectPerformanceCache()
        {
            lock (performanceCacheWriteLock)
            {
                lock (performanceCacheLock)
                {
                    performanceCache.Clear();
                    pendingPerformance.Clear();
                }

                performanceStorage?.Clear();
            }

            Logger.Log("Ritsu Max PP cache cleared");
        }

        internal void SavePerfectPerformanceMarker(string marker)
        {
            if (performanceStorage != null && savePerformanceCache())
                performanceStorage.SaveMarker(marker);
        }

        private bool savePerformanceCache()
        {
            lock (performanceCacheWriteLock)
            {
                Dictionary<string, PerfectPerformanceStorage.Entry> snapshot;
                lock (performanceCacheLock)
                {
                    if (pendingPerformance.Count == 0)
                        return true;

                    snapshot = new Dictionary<string, PerfectPerformanceStorage.Entry>(pendingPerformance);
                    pendingPerformance.Clear();
                }

                try
                {
                    performanceStorage!.Save(snapshot);
                    return true;
                }
                catch (Microsoft.Data.Sqlite.SqliteException e)
                {
                    lock (performanceCacheLock)
                    {
                        foreach (var pair in snapshot)
                        {
                            if (!pendingPerformance.TryGetValue(pair.Key, out var pending) || pending.Stars == null)
                                pendingPerformance[pair.Key] = pair.Value;
                        }
                    }
                    Logger.Error(e, "Failed to save the Ritsu PP cache");
                    return false;
                }
            }
        }

        private ModSettingChangeTracker? modSettingChangeTracker;
        private ScheduledDelegate? debouncedModSettingsChange;

        /// <summary>
        /// Invoked on the update thread whenever a bindable from <see cref="GetBindableDifficulty"/> receives a difficulty for the current ruleset and mods.
        /// Invoked once per bindable update, so a beatmap tracked by multiple bindables is reported once for each of them.
        /// </summary>
        internal event Action<IBeatmapInfo, StarDifficulty>? TrackedDifficultyUpdated;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            currentRuleset.BindValueChanged(_ => Scheduler.AddOnce(updateTrackedBindables));

            currentMods.BindValueChanged(mods =>
            {
                // A change in bindable here doesn't guarantee that mods have actually changed.
                // However, we *do* want to make sure that the mod *references* are the same;
                // `SequenceEqual()` without a comparer would fall back to `IEquatable`.
                // Failing to ensure reference equality can cause setting change tracking to fail later.
                if (mods.OldValue.SequenceEqual(mods.NewValue, ReferenceEqualityComparer.Instance))
                    return;

                modSettingChangeTracker?.Dispose();

                Scheduler.AddOnce(updateTrackedBindables);

                modSettingChangeTracker = new ModSettingChangeTracker(mods.NewValue);
                modSettingChangeTracker.SettingChanged += _ =>
                {
                    lock (bindableUpdateLock)
                    {
                        debouncedModSettingsChange?.Cancel();
                        debouncedModSettingsChange = Scheduler.AddDelayed(updateTrackedBindables, 100);
                    }
                };
            }, true);
        }

        /// <summary>
        /// Notify this cache that a beatmap has been invalidated/updated.
        /// </summary>
        /// <param name="oldBeatmap">The old beatmap model.</param>
        /// <param name="newBeatmap">The updated beatmap model.</param>
        public void Invalidate(IBeatmapInfo oldBeatmap, IBeatmapInfo newBeatmap)
        {
            base.Invalidate(lookup => lookup.BeatmapInfo.Equals(oldBeatmap));

            lock (bindableUpdateLock)
            {
                bool trackedBindablesRefreshRequired = false;

                foreach (var bsd in trackedBindables.Where(bsd => bsd.BeatmapInfo.Equals(oldBeatmap)))
                {
                    bsd.BeatmapInfo = newBeatmap;
                    trackedBindablesRefreshRequired = true;
                }

                if (trackedBindablesRefreshRequired)
                    Scheduler.AddOnce(updateTrackedBindables);
            }
        }

        /// <summary>
        /// Retrieves a bindable containing the star difficulty of a <see cref="BeatmapInfo"/> that follows the currently-selected ruleset and mods.
        /// </summary>
        /// <param name="beatmapInfo">The <see cref="BeatmapInfo"/> to get the difficulty of.</param>
        /// <param name="cancellationToken">An optional <see cref="CancellationToken"/> which stops updating the star difficulty for the given <see cref="BeatmapInfo"/>.</param>
        /// <param name="computationDelay">A delay in milliseconds before performing the </param>
        /// <returns>A bindable that is updated to contain the star difficulty when it becomes available. May be an approximation while in an initial calculating state.</returns>
        public IBindable<StarDifficulty> GetBindableDifficulty(IBeatmapInfo beatmapInfo, CancellationToken cancellationToken = default, int computationDelay = 0)
            => getBindableDifficulty(beatmapInfo, cancellationToken, computationDelay, usePreview: false);

        internal IBindable<StarDifficulty> GetBindableDifficultyPreview(IBeatmapInfo beatmapInfo, CancellationToken cancellationToken, int computationDelay = 0)
            => getBindableDifficulty(beatmapInfo, cancellationToken, computationDelay, usePreview: true);

        private IBindable<StarDifficulty> getBindableDifficulty(IBeatmapInfo beatmapInfo, CancellationToken cancellationToken, int computationDelay, bool usePreview)
        {
            var bindable = new BindableStarDifficulty(beatmapInfo, cancellationToken, usePreview)
            {
                // Start with the mod-adjusted star rating (cached exact value or approximation) instead of zero.
                Value = new StarDifficulty(getEffectiveStarRating(beatmapInfo), 0)
            };

            lock (bindableUpdateLock)
            {
                var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(trackedUpdateCancellationSource.Token, cancellationToken);
                linkedCancellationSources.Add(linkedSource);

                updateBindable(bindable, currentRuleset.Value, currentMods.Value, linkedSource, computationDelay);

                trackedBindables.Add(bindable);
            }

            return bindable;
        }

        /// <summary>
        /// Retrieves the difficulty of a <see cref="IBeatmapInfo"/>.
        /// </summary>
        /// <param name="beatmapInfo">The <see cref="IBeatmapInfo"/> to get the difficulty of.</param>
        /// <param name="rulesetInfo">The <see cref="IRulesetInfo"/> to get the difficulty with.</param>
        /// <param name="mods">The <see cref="Mod"/>s to get the difficulty with.</param>
        /// <param name="cancellationToken">An optional <see cref="CancellationToken"/> which stops computing the star difficulty.</param>
        /// <param name="computationDelay">In the case a cached lookup was not possible, a value in milliseconds of to wait until performing potentially intensive lookup.</param>
        /// <returns>
        /// The requested <see cref="StarDifficulty"/>, if non-<see langword="null"/>.
        /// A <see langword="null"/> return value indicates that the difficulty process failed or was interrupted early,
        /// and as such there is no usable star difficulty value to be returned.
        /// </returns>
        public virtual Task<StarDifficulty?> GetDifficultyAsync(IBeatmapInfo beatmapInfo, IRulesetInfo? rulesetInfo = null, IEnumerable<Mod>? mods = null,
                                                                CancellationToken cancellationToken = default, int computationDelay = 0)
        {
            // In the case that the user hasn't given us a ruleset, use the beatmap's default ruleset.
            rulesetInfo ??= beatmapInfo.Ruleset;

            var localBeatmapInfo = beatmapInfo as BeatmapInfo;
            var localRulesetInfo = rulesetInfo as RulesetInfo;

            // Difficulty can only be computed if the beatmap and ruleset are locally available.
            if (localBeatmapInfo == null || localRulesetInfo == null)
            {
                // If not, fall back to the existing star difficulty (e.g. from an online source).
                return Task.FromResult<StarDifficulty?>(new StarDifficulty(beatmapInfo.StarRating, (beatmapInfo as IBeatmapOnlineInfo)?.MaxCombo ?? 0));
            }

            return GetAsync(new DifficultyCacheLookup(localBeatmapInfo, localRulesetInfo, mods), cancellationToken, computationDelay);
        }

        /// <summary>
        /// Retrieves the currently cached difficulty if available without performing an asynchronous computation.
        /// </summary>
        /// <param name="beatmapInfo">The beatmap to check.</param>
        /// <param name="rulesetInfo">The ruleset to check with.</param>
        /// <param name="mods">The mods to check with.</param>
        /// <returns>The cached <see cref="StarDifficulty"/> if available; otherwise <c>null</c>.</returns>
        public StarDifficulty? GetExistingDifficulty(IBeatmapInfo beatmapInfo, IRulesetInfo? rulesetInfo = null, IEnumerable<Mod>? mods = null)
        {
            rulesetInfo ??= beatmapInfo.Ruleset;

            if (beatmapInfo is not BeatmapInfo localBeatmapInfo || rulesetInfo is not RulesetInfo localRulesetInfo)
                return null;

            var lookup = new DifficultyCacheLookup(localBeatmapInfo, localRulesetInfo, mods);
            bool found = CheckExists(lookup, out var existing);
            FrameProfileCapture.Count(found ? "DifficultyCache.hit" : "DifficultyCache.miss", 1);
            return found ? existing : null;
        }

        /// <summary>
        /// Retrieves the effective star rating for a beatmap, considering active mods and cached difficulties.
        /// If not yet computed in the difficulty cache, falls back to a fast approximation for difficulty-altering mods.
        /// </summary>
        /// <param name="beatmapInfo">The beatmap.</param>
        /// <param name="rulesetInfo">The ruleset.</param>
        /// <param name="mods">The mods.</param>
        /// <returns>The effective star rating.</returns>
        public double GetEffectiveStarRating(BeatmapInfo beatmapInfo, IRulesetInfo? rulesetInfo = null, IEnumerable<Mod>? mods = null)
        {
            if (mods == null || !ModUtils.FlattenMods(mods).Any(StarRatingApproximator.ModAffectsDifficulty))
                return beatmapInfo.StarRating;

            var existing = GetExistingDifficulty(beatmapInfo, rulesetInfo, mods);
            if (existing != null)
                return existing.Value.Stars;

            return StarRatingApproximator.Approximate(beatmapInfo, rulesetInfo, mods);
        }

        /// <summary>
        /// Creates a lookup which returns the same values as <see cref="GetEffectiveStarRating"/> for many beatmaps with the same ruleset and mods.
        /// The mods are ordered, copied and checked for difficulty adjustments once, rather than for every beatmap.
        /// </summary>
        /// <param name="rulesetInfo">The ruleset.</param>
        /// <param name="mods">The mods. Their settings must not change while the lookup is in use.</param>
        internal EffectiveStarRatingLookup CreateEffectiveStarRatingLookup(IRulesetInfo? rulesetInfo, IEnumerable<Mod>? mods)
            => new EffectiveStarRatingLookup(this, rulesetInfo, mods);

        private double getEffectiveStarRating(IBeatmapInfo beatmapInfo) => beatmapInfo is BeatmapInfo localBeatmapInfo
            ? GetEffectiveStarRating(localBeatmapInfo, currentRuleset.Value, currentMods.Value)
            : beatmapInfo.StarRating;

        protected override Task<StarDifficulty?> ComputeValueAsync(DifficultyCacheLookup lookup, CancellationToken cancellationToken = default)
        {
            return Task.Factory.StartNew(() =>
            {
                if (CheckExists(lookup, out var existing))
                    return existing;

                return computeDifficulty(lookup, cancellationToken);
            }, cancellationToken, TaskCreationOptions.HideScheduler | TaskCreationOptions.RunContinuationsAsynchronously, lookup.Background ? backgroundScheduler : updateScheduler);
        }

        protected override bool CacheNullValues => false;

        protected override bool SharePendingComputations => true;

        protected override bool CacheComputedValue(DifficultyCacheLookup lookup) => !lookup.WarmupOnly;

        public Task<List<TimedDifficultyAttributes>> GetTimedDifficultyAttributesAsync(IWorkingBeatmap beatmap, Ruleset ruleset, Mod[] mods, CancellationToken cancellationToken = default)
        {
            return Task.Factory.StartNew(() => ruleset.CreateDifficultyCalculator(beatmap).CalculateTimed(mods, cancellationToken),
                cancellationToken,
                TaskCreationOptions.HideScheduler | TaskCreationOptions.RunContinuationsAsynchronously,
                updateScheduler);
        }

        /// <summary>
        /// Updates all tracked <see cref="BindableStarDifficulty"/> using the current ruleset and mods.
        /// </summary>
        private void updateTrackedBindables()
        {
            lock (bindableUpdateLock)
            {
                cancelTrackedBindableUpdate();

                foreach (var b in trackedBindables)
                {
                    // Cancelled bindables belong to consumers that have moved on (e.g. pooled carousel panels now showing another beatmap).
                    if (!b.CancellationToken.IsCancellationRequested)
                    {
                        double seed = getEffectiveStarRating(b.BeatmapInfo);

                        // Only seed when the star rating actually changes, so non-difficulty mod changes (e.g. NF) don't drop the attributes.
                        if (seed != b.Value.Stars)
                            b.Value = new StarDifficulty(seed, b.Value.MaxCombo);
                    }

                    var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(trackedUpdateCancellationSource.Token, b.CancellationToken);
                    linkedCancellationSources.Add(linkedSource);

                    updateBindable(b, currentRuleset.Value, currentMods.Value, linkedSource);
                }
            }
        }

        /// <summary>
        /// Cancels the existing update of all tracked <see cref="BindableStarDifficulty"/> via <see cref="updateTrackedBindables"/>.
        /// </summary>
        private void cancelTrackedBindableUpdate()
        {
            lock (bindableUpdateLock)
            {
                debouncedModSettingsChange?.Cancel();
                debouncedModSettingsChange = null;

                trackedUpdateCancellationSource.Cancel();
                trackedUpdateCancellationSource = new CancellationTokenSource();

                foreach (var c in linkedCancellationSources)
                    c.Dispose();

                linkedCancellationSources.Clear();
            }
        }

        /// <summary>
        /// Updates the value of a <see cref="BindableStarDifficulty"/> with a given ruleset + mods.
        /// </summary>
        /// <param name="bindable">The <see cref="BindableStarDifficulty"/> to update.</param>
        /// <param name="rulesetInfo">The <see cref="IRulesetInfo"/> to update with.</param>
        /// <param name="mods">The <see cref="Mod"/>s to update with.</param>
        /// <param name="linkedCancellationTokenSource">
        /// A cancellation token source that may be used to cancel this update.
        /// This token will be cancelled in one of two scenarios:
        /// <list type="bullet">
        /// <item>The owner of the bindable has requested the cancellation.</item>
        /// <item>An <see cref="Invalidate"/> call has been issued, and as such ongoing calculations must be aborted to avoid stale values being potentially written to bindables.</item>
        /// </list>
        /// </param>
        /// <param name="computationDelay">In the case a cached lookup was not possible, a value in milliseconds of to wait until performing potentially intensive lookup.</param>
        private PerfectPerformanceLookup? createPreviewLookup(IRulesetInfo? rulesetInfo, Mod[] mods)
            => (rulesetInfo == null || rulesetInfo is RulesetInfo { ShortName: "osu" })
               && FilterPerformanceMods(mods).Count() == mods.Length
                ? new PerfectPerformanceLookup(this, (RulesetInfo?)rulesetInfo, mods)
                : null;

        internal async Task<StarDifficulty?> GetDifficultyPreviewAsync(IBeatmapInfo beatmap, IRulesetInfo? ruleset, IEnumerable<Mod>? mods, CancellationToken token, int computationDelay = 0)
        {
            if (beatmap is not BeatmapInfo local || local.Ruleset.ShortName != "osu")
                return await GetDifficultyAsync(beatmap, ruleset, mods, token, computationDelay).ConfigureAwait(false);

            ruleset ??= local.Ruleset;
            var orderedMods = DifficultyCacheLookup.OrderMods(mods);
            if (ruleset is RulesetInfo localRuleset &&
                CheckExists(DifficultyCacheLookup.FromOrderedMods(local, localRuleset, orderedMods), out var existing) &&
                existing.HasValue)
                return existing;

            var (lookup, preview) = await Task.Factory.StartNew(() =>
            {
                var previewLookup = createPreviewLookup(ruleset, orderedMods);
                return (previewLookup, previewLookup?.ReadPreview(local, loadPreset: false));
            }, token, TaskCreationOptions.HideScheduler | TaskCreationOptions.RunContinuationsAsynchronously, updateScheduler).ConfigureAwait(false);
            if (preview.HasValue)
                return preview;

            var difficulty = await GetDifficultyAsync(local, ruleset, orderedMods, token, computationDelay).ConfigureAwait(false);
            if (difficulty is { DifficultyAttributes: not null } computed)
                lookup?.RememberPreview(local, computed);
            return difficulty;
        }

        private void updateBindable(BindableStarDifficulty bindable, IRulesetInfo? rulesetInfo, IEnumerable<Mod>? mods, CancellationTokenSource linkedCancellationTokenSource, int computationDelay = 0)
        {
            // The bindable's beatmap may be replaced by Invalidate() before this completes, so report the beatmap this computation was for.
            var beatmapInfo = bindable.BeatmapInfo;

            // GetDifficultyAsync will fall back to existing data from IBeatmapInfo if not locally available
            // (contrary to GetAsync)
            var calculation = bindable.UsePreview
                ? GetDifficultyPreviewAsync(beatmapInfo, rulesetInfo, mods, linkedCancellationTokenSource.Token, computationDelay)
                : GetDifficultyAsync(beatmapInfo, rulesetInfo, mods, linkedCancellationTokenSource.Token, computationDelay);
            calculation.ContinueWith(task =>
                    {
                        // We're on a threadpool thread, but we should exit back to the update thread so consumers can safely handle value-changed events.
                        Schedule(() =>
                        {
                            if (!linkedCancellationTokenSource.IsCancellationRequested)
                            {
                                StarDifficulty? starDifficulty = task.GetResultSafely();

                                if (starDifficulty != null)
                                {
                                    bindable.Value = starDifficulty.Value;
                                    TrackedDifficultyUpdated?.Invoke(beatmapInfo, starDifficulty.Value);
                                }
                            }

                            // Once the linked cancellation token source is of no remaining use to anybody, clean it up.
                            lock (bindableUpdateLock)
                            {
                                linkedCancellationSources.Remove(linkedCancellationTokenSource);
                                linkedCancellationTokenSource.Dispose();
                            }
                        });
                    },
                    // This continuation MUST run even if the antecedent `GetDifficultyAsync()` call was canceled in order to clean up `linkedCancellationTokenSource`.
                    // Due to this, `ContinueWith()` CANNOT accept `linkedCancellationTokenSource.Token` here, because if it did, then in an event of a cancellation,
                    // the continuation would never be scheduled for execution.
                    CancellationToken.None);
        }

        /// <summary>
        /// Computes the difficulty defined by a <see cref="DifficultyCacheLookup"/> key, and stores it to the timed cache.
        /// </summary>
        /// <param name="key">The <see cref="DifficultyCacheLookup"/> that defines the computation parameters.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The <see cref="StarDifficulty"/>.</returns>
        private StarDifficulty? computeDifficulty(in DifficultyCacheLookup key, CancellationToken cancellationToken = default)
        {
            // In the case that the user hasn't given us a ruleset, use the beatmap's default ruleset.
            var beatmapInfo = key.BeatmapInfo;
            var rulesetInfo = key.Ruleset;

            try
            {
                var ruleset = rulesetInfo.CreateInstance();
                Debug.Assert(ruleset != null);

                using var measurement = FrameProfileCapture.Measure("DifficultyCache.Calculate");
                var source = key.WorkingBeatmap?.Value ?? beatmapManager.GetWorkingBeatmap(beatmapInfo);
                if (key.WorkingBeatmap != null && source.BeatmapInfo.Hash != beatmapInfo.Hash)
                    return null;

                var workingBeatmap = key.SharedPlayableBeatmap?.Value ?? new PlayableCachedWorkingBeatmap(source);
                return CalculatePerfect(ruleset, workingBeatmap, key.BeatmapInfo, key.OrderedMods, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // no need to log, cancellations are expected as part of normal operation.
                return null;
            }
            catch (BeatmapInvalidForRulesetException invalidForRuleset)
            {
                if (rulesetInfo.Equals(beatmapInfo.Ruleset))
                    Logger.Error(invalidForRuleset, $"Failed to convert {beatmapInfo.OnlineID} to the beatmap's default ruleset ({beatmapInfo.Ruleset}).");

                return null;
            }
            catch (Exception unknownException)
            {
                Logger.Error(unknownException, "Failed to calculate beatmap difficulty");

                return null;
            }
        }

        /// <summary>
        /// Calculates the difficulty and the performance of a perfect score. Variants sharing <paramref name="workingBeatmap"/> reuse its playable beatmap,
        /// skill results, legacy score values and maximum statistics.
        /// </summary>
        internal static StarDifficulty CalculatePerfect(Ruleset ruleset, PlayableCachedWorkingBeatmap workingBeatmap, BeatmapInfo beatmapInfo, Mod[] mods, CancellationToken cancellationToken)
        {
            IBeatmap playableBeatmap = workingBeatmap.GetPlayableBeatmap(ruleset.RulesetInfo, mods, cancellationToken);

            var difficultyCalculator = ruleset.CreateDifficultyCalculator(workingBeatmap);
            difficultyCalculator.SharedCalculation = workingBeatmap.SharedCalculation;
            var difficulty = difficultyCalculator.Calculate(mods, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            var performanceCalculator = ruleset.CreatePerformanceCalculator();
            if (performanceCalculator == null)
                return new StarDifficulty(difficulty, new PerformanceAttributes());

            // the maximum statistics depend on the playable beatmap only, so variants sharing it (rate and Hidden) simulate the perfect play once.
            // The total score depends on the mods, but the performance calculators do not read it.
            Dictionary<HitResult, int> maximumStatistics;
            int maximumCombo;
            long maximumTotalScore = 0;

            if (workingBeatmap.SharedCalculation != null && workingBeatmap.PerfectScore is { } shared)
                (maximumStatistics, maximumCombo) = shared;
            else
            {
                ScoreProcessor scoreProcessor = ruleset.CreateScoreProcessor();
                scoreProcessor.Mods.Value = mods;
                scoreProcessor.ApplyBeatmap(playableBeatmap);
                cancellationToken.ThrowIfCancellationRequested();

                maximumStatistics = new Dictionary<HitResult, int>(scoreProcessor.MaximumStatistics);
                maximumCombo = scoreProcessor.MaximumCombo;
                maximumTotalScore = scoreProcessor.MaximumTotalScore;
                if (workingBeatmap.SharedCalculation != null)
                    workingBeatmap.PerfectScore = (maximumStatistics, maximumCombo);
            }

            ScoreInfo perfectScore = new ScoreInfo(beatmapInfo, ruleset.RulesetInfo)
            {
                Passed = true,
                Accuracy = 1,
                Mods = mods,
                MaxCombo = maximumCombo,
                Combo = maximumCombo,
                TotalScore = maximumTotalScore,
                Statistics = new Dictionary<HitResult, int>(maximumStatistics),
                MaximumStatistics = new Dictionary<HitResult, int>(maximumStatistics)
            };

            var performance = performanceCalculator.Calculate(perfectScore, difficulty);
            cancellationToken.ThrowIfCancellationRequested();

            return new StarDifficulty(difficulty, performance)
            {
                Perfect = new PerfectPerformanceAttributes(difficulty, maximumStatistics, maximumCombo),
            };
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            modSettingChangeTracker?.Dispose();

            cancelTrackedBindableUpdate();
            Clear();
            updateScheduler.Dispose();
            backgroundScheduler.Dispose();
            if (isDisposing)
                FlushPerfectPerformanceCache();
        }

        public readonly struct DifficultyCacheLookup : IEquatable<DifficultyCacheLookup>
        {
            public readonly BeatmapInfo BeatmapInfo;
            private readonly string beatmapHash;
            public readonly RulesetInfo Ruleset;
            public readonly Mod[] OrderedMods;
            internal bool Background { get; init; }
            internal bool WarmupOnly { get; init; }
            internal Lazy<WorkingBeatmap>? WorkingBeatmap { get; init; }
            internal Lazy<PlayableCachedWorkingBeatmap>? SharedPlayableBeatmap { get; init; }

            public DifficultyCacheLookup(BeatmapInfo beatmapInfo, RulesetInfo? ruleset, IEnumerable<Mod>? mods)
                : this(beatmapInfo, ruleset, OrderMods(mods))
            {
            }

            /// <param name="beatmapInfo">The beatmap.</param>
            /// <param name="ruleset">The ruleset.</param>
            /// <param name="orderedMods">Mods returned by <see cref="OrderMods"/>. Used as-is, without ordering or copying.</param>
            private DifficultyCacheLookup(BeatmapInfo beatmapInfo, RulesetInfo? ruleset, Mod[] orderedMods)
            {
                BeatmapInfo = beatmapInfo;
                beatmapHash = beatmapInfo.Hash;
                // In the case that the user hasn't given us a ruleset, use the beatmap's default ruleset.
                Ruleset = ruleset ?? BeatmapInfo.Ruleset;
                OrderedMods = orderedMods;
            }

            /// <summary>
            /// Creates a lookup from mods which were already prepared by <see cref="OrderMods"/>, so many lookups can share one array.
            /// </summary>
            internal static DifficultyCacheLookup FromOrderedMods(BeatmapInfo beatmapInfo, RulesetInfo? ruleset, Mod[] orderedMods)
                => new DifficultyCacheLookup(beatmapInfo, ruleset, orderedMods);

            /// <summary>
            /// Orders and copies mods into the form stored in <see cref="OrderedMods"/>.
            /// Nightcore and Daycore become Double Time and Half Time (see <see cref="NormaliseRateMods"/>), so they share one cached difficulty.
            /// </summary>
            internal static Mod[] OrderMods(IEnumerable<Mod>? mods)
                => NormaliseRateMods(mods).OrderBy(m => m.Acronym).Select(mod => mod.DeepClone()).ToArray();

            public bool Equals(DifficultyCacheLookup other)
                => BeatmapInfo.Equals(other.BeatmapInfo)
                   && beatmapHash == other.beatmapHash
                   && Ruleset.Equals(other.Ruleset)
                   && OrderedMods.SequenceEqual(other.OrderedMods);

            public override int GetHashCode()
            {
                var hashCode = new HashCode();

                hashCode.Add(BeatmapInfo.ID);
                hashCode.Add(beatmapHash);
                hashCode.Add(Ruleset.ShortName);

                foreach (var mod in OrderedMods)
                    hashCode.Add(mod);

                return hashCode.ToHashCode();
            }
        }

        /// <summary>
        /// Returns the same values as <see cref="GetEffectiveStarRating"/> for a fixed ruleset and set of mods.
        /// </summary>
        internal sealed class EffectiveStarRatingLookup
        {
            private readonly BeatmapDifficultyCache cache;
            private readonly IRulesetInfo? rulesetInfo;
            private readonly Mod[] orderedMods;
            private readonly Mod[] flattenedMods;
            private readonly double rate;
            private readonly bool modsAffectDifficulty;
            private readonly PerfectPerformanceLookup? previewLookup;

            public EffectiveStarRatingLookup(BeatmapDifficultyCache cache, IRulesetInfo? rulesetInfo, IEnumerable<Mod>? mods)
            {
                this.cache = cache;
                this.rulesetInfo = rulesetInfo;

                if (mods != null)
                {
                    flattenedMods = ModUtils.FlattenMods(mods).ToArray();
                    modsAffectDifficulty = flattenedMods.Any(StarRatingApproximator.ModAffectsDifficulty);
                    rate = ModUtils.CalculateRateWithMods(mods);
                }
                else
                {
                    flattenedMods = Array.Empty<Mod>();
                    modsAffectDifficulty = false;
                    rate = 1.0;
                }

                orderedMods = modsAffectDifficulty ? DifficultyCacheLookup.OrderMods(mods) : Array.Empty<Mod>();
                if (modsAffectDifficulty)
                    previewLookup = cache.createPreviewLookup(rulesetInfo, orderedMods);
            }

            public double GetEffectiveStarRating(BeatmapInfo beatmapInfo)
            {
                if (!modsAffectDifficulty)
                    return beatmapInfo.StarRating;

                // same as GetExistingDifficulty, but sharing one ordered copy of the mods across all lookups
                if ((rulesetInfo ?? beatmapInfo.Ruleset) is RulesetInfo localRulesetInfo
                    && cache.CheckExists(DifficultyCacheLookup.FromOrderedMods(beatmapInfo, localRulesetInfo, orderedMods), out var existing)
                    && existing != null)
                    return existing.Value.Stars;

                return previewLookup?.ReadPreview(beatmapInfo, loadPreset: true)?.Stars
                       ?? StarRatingApproximator.Approximate(beatmapInfo, rulesetInfo, rate, flattenedMods);
            }
        }

        private class BindableStarDifficulty : Bindable<StarDifficulty>
        {
            public IBeatmapInfo BeatmapInfo;
            public readonly CancellationToken CancellationToken;
            public readonly bool UsePreview;

            public BindableStarDifficulty(IBeatmapInfo beatmapInfo, CancellationToken cancellationToken, bool usePreview)
            {
                BeatmapInfo = beatmapInfo;
                CancellationToken = cancellationToken;
                UsePreview = usePreview;
            }
        }

        /// <summary>
        /// A working beatmap that caches its playable representation.
        /// </summary>
        internal sealed class PlayableCachedWorkingBeatmap : IWorkingBeatmap
        {
            private readonly IWorkingBeatmap working;
            private readonly bool shareHidden;
            private readonly SliderEventGenerator.EventCache? sliderEvents;
            private IBeatmap? playable;
            private bool hiddenApplied;

            internal SharedDifficultyCalculation? SharedCalculation { get; }

            /// <summary>
            /// The maximum statistics and combo of the shared playable beatmap, once a variant has simulated them.
            /// </summary>
            internal (Dictionary<HitResult, int> Statistics, int Combo)? PerfectScore { get; set; }

            public PlayableCachedWorkingBeatmap(IWorkingBeatmap working, bool shareHidden = false, SliderEventGenerator.EventCache? sliderEvents = null)
            {
                this.working = working;
                this.shareHidden = shareHidden;
                this.sliderEvents = sliderEvents;
                if (shareHidden)
                    SharedCalculation = new SharedDifficultyCalculation();
            }

            public IBeatmap GetPlayableBeatmap(IRulesetInfo ruleset, IReadOnlyList<Mod> mods)
                => shareHidden ? GetPlayableBeatmap(ruleset, mods, default) : playable ??= working.GetPlayableBeatmap(ruleset, mods);

            public IBeatmap GetPlayableBeatmap(IRulesetInfo ruleset, IReadOnlyList<Mod> mods, CancellationToken cancellationToken)
            {
                // the playable beatmap only feeds calculations, so its objects are created without the bindings and samples used for display
                // and editing. Mods which rebuild the beatmap (variants, conversion mods) may read those samples, so they keep the full objects.
                using var calculation = mods.Any(rebuildsBeatmap) ? default : HitObjectCalculationScope.Begin();

                if (playable == null)
                {
                    using var scope = new SliderEventGenerator.CacheScope(sliderEvents);
                    playable = working.GetPlayableBeatmap(ruleset, mods, cancellationToken);
                    hiddenApplied = shareHidden && mods.Any(mod => mod is ModHidden);
                }
                else if (shareHidden && !hiddenApplied && mods.OfType<ModHidden>().FirstOrDefault() is { } hidden)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    hidden.ApplyToBeatmap(playable);
                    hiddenApplied = true;
                }

                return playable;
            }

            private static bool rebuildsBeatmap(Mod mod) => mod is IBeatmapVariant or IApplicableAfterBeatmapConversion or IApplicableToBeatmapConverter;

            IBeatmapInfo IWorkingBeatmap.BeatmapInfo => working.BeatmapInfo;
            bool IWorkingBeatmap.BeatmapLoaded => working.BeatmapLoaded;
            bool IWorkingBeatmap.TrackLoaded => working.TrackLoaded;
            IBeatmap IWorkingBeatmap.Beatmap => working.Beatmap;
            Texture IWorkingBeatmap.GetBackground() => working.GetBackground();
            Texture IWorkingBeatmap.GetPanelBackground() => working.GetPanelBackground();
            Waveform IWorkingBeatmap.Waveform => working.Waveform;
            Storyboard IWorkingBeatmap.Storyboard => working.Storyboard;
            ISkin IWorkingBeatmap.Skin => working.Skin;
            Track IWorkingBeatmap.Track => working.Track;
            Track IWorkingBeatmap.LoadTrack() => working.LoadTrack();
            Stream IWorkingBeatmap.GetStream(string storagePath) => working.GetStream(storagePath);
            void IWorkingBeatmap.BeginAsyncLoad() => working.BeginAsyncLoad();
            void IWorkingBeatmap.CancelAsyncLoad() => working.CancelAsyncLoad();
            void IWorkingBeatmap.PrepareTrackForPreview(bool looping, double? offsetFromPreviewPoint) => working.PrepareTrackForPreview(looping, offsetFromPreviewPoint);
        }
    }
}
