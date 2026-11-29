using System.Diagnostics;
using System.Text.Json;
using osu.Framework.Allocation;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Statistics;
using osu.Game;
using osu.Game.Configuration;
using osu.Game.Beatmaps;
using osu.Game.IO;
using osu.Game.Overlays;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Performance;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Scoring;
using osu.Game.Screens.Edit;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Play;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.Select;
using SixLabors.ImageSharp;

internal partial class SmokeGame : OsuGame
{
    private const int variant_seed = 3817;

    private readonly string fixtures;
    private readonly string evidence;
    private readonly NetworkAudit audit;
    private readonly bool reopen;
    private readonly bool linked;
    private readonly bool? frameBenchmark;
    private readonly bool spikesOnly;
    private FrameProfileCapture? frameCapture;
    private RitsuFrameProfiler? spikeProfiler;
    private Task<string>? spikeExport;
    private List<FrameProfileFrame>? spikeBenchmarkFrames;
    private int spikeDroppedFrames;
    private int spikeDroppedOperations;
    private long benchmarkLoadStart;
    private long benchmarkGameplayStart;
    private long benchmarkGameplayEnd;
    private BeatmapInfo? frameBeatmap;
    private readonly Stopwatch elapsed = Stopwatch.StartNew();
    private readonly List<string> checks = new();
    private Task pending = Task.CompletedTask;
    private int stage;
    private Player? player;
    private Score? savedScore;
    private bool complete;
    private double nextAction;

    public SmokeGame(string fixtures, string evidence, NetworkAudit audit, bool reopen = false, bool linked = false,
                     bool? frameBenchmark = null, bool spikesOnly = false)
    {
        this.fixtures = fixtures;
        this.evidence = evidence;
        this.audit = audit;
        this.reopen = reopen;
        this.linked = linked;
        this.frameBenchmark = frameBenchmark;
        this.spikesOnly = spikesOnly;
        Directory.CreateDirectory(evidence);
    }

    public override void SetHost(GameHost host)
    {
        // A test run must not reuse the baseline host's imported library.
        var profileStorage = host.GetStorage(Path.Combine(evidence, "profile"));
        Storage = profileStorage;
        if (linked)
        {
            string linkedPath = Path.Combine(evidence, "linked-library");
            Directory.CreateDirectory(linkedPath);
            using (var linkedConfig = new OsuConfigManager(host.GetStorage(linkedPath)))
                linkedConfig.SetValue(OsuSetting.ShowFirstRunSetup, false);
            using (var config = new StorageConfigManager(profileStorage))
                config.SetValue(StorageConfig.FullPath, linkedPath);
            Storage = new OsuStorage(host, profileStorage);
        }

        base.SetHost(host);
        LocalConfig.SetValue(OsuSetting.ShowFirstRunSetup, false);
        LocalConfig.SetValue(OsuSetting.ShowToriiWelcome, false);
    }

    protected override void Update()
    {
        base.Update();
        if (complete) return;
        try
        {
            spikeProfiler?.SetScreen(ScreenStack?.CurrentScreen?.GetType().Name ?? "None");
            if (elapsed.Elapsed.TotalSeconds > 150) throw new TimeoutException($"Smoke test timed out at stage {stage} ({ScreenStack?.CurrentScreen?.GetType().Name})");
            if (!pending.IsCompleted || Time.Current < nextAction) return;
            pending.GetAwaiter().GetResult();
            switch (stage)
            {
                case 0:
                    if (ScreenStack?.CurrentScreen is not MainMenu menu || !menu.IsLoaded) return;
                    if (elapsed.Elapsed.TotalSeconds < 10) return;
                    Check(!API.IsLoggedIn, "menu available without an account");
                    if (linked)
                        Check(Path.GetFullPath(Storage.GetFullPath(".")).TrimEnd(Path.DirectorySeparatorChar)
                              == Path.Combine(evidence, "linked-library"), "uses the isolated linked library in place");
                    if (reopen)
                    {
                        var persistedInfo = ScoreManager.Query(s => s.Hash != "") ?? throw new Exception("Score missing after restart");
                        savedScore = ScoreManager.GetScore(persistedInfo) ?? throw new Exception("Replay missing after restart");
                        Check(savedScore.Replay?.Frames.Count > 0, "score and replay persisted across process restart");
                        checkVariantScore(savedScore.ScoreInfo);
                        if (frameBenchmark.HasValue)
                        {
                            if (spikesOnly)
                            {
                                spikeBenchmarkFrames = new List<FrameProfileFrame>(150_000);
                                spikeProfiler = new RitsuFrameProfiler(Host.GetStorage(Path.Combine(evidence, "spike-benchmark")), Host);
                                spikeExport = spikeProfiler.StartContinuous(action => Scheduler.Add(action),
                                    spikesOnly: true, inspectSegment: collectSpikeBenchmark);
                            }
                            else
                                frameCapture = new FrameProfileCapture(150_000, 150_000, frameBenchmark.Value);
                            frameBeatmap = persistedInfo.BeatmapInfo!;
                        }
                        Beatmap.Value = BeatmapManager.GetWorkingBeatmap(persistedInfo.BeatmapInfo!);
                        Ruleset.Value = persistedInfo.Ruleset;
                        SelectedMods.Value = persistedInfo.Mods;
                        ScreenStack.Push(frameBenchmark.HasValue ? new BenchmarkSongSelect() : new SoloSongSelect());
                        stage = frameBenchmark.HasValue ? 40 : 30;
                        nextAction = Time.Current + 1500;
                        break;
                    }
                    pending = Capture("01-menu");
                    stage++;
                    break;
                case 1:
                    BeatmapManager.PresentImport = null;
                    pending = Task.WhenAll(BeatmapManager.Import(Path.Combine(fixtures, "ritsu-validation.osz")), SkinManager.Import(Path.Combine(fixtures, "ritsu-validation.osk")));
                    stage++;
                    break;
                case 2:
                    var beatmap = BeatmapManager.QueryBeatmap("Metadata.Title == $0", "Ritsu offline validation") ?? throw new Exception("Imported beatmap missing");
                    var skin = SkinManager.GetAllUsableSkins().FirstOrDefault(s => s.PerformRead(i => i.Name.Contains("ritsu-validation", StringComparison.Ordinal) || i.Name.Contains("Ritsu validation skin", StringComparison.Ordinal))) ?? throw new Exception("Imported skin missing");
                    Check(true, "beatmap and legacy skin imported locally");
                    Check(File.Exists(Path.Combine(fixtures, "ritsu-validation.osz")) && File.Exists(Path.Combine(fixtures, "ritsu-validation.osk")), "source archives are preserved after import");
                    LocalConfig.SetValue(OsuSetting.Skin, skin.PerformRead(s => s.ID.ToString()));
                    Beatmap.Value = BeatmapManager.GetWorkingBeatmap(beatmap);
                    Ruleset.Value = beatmap.Ruleset;
                    ScreenStack.Push(new SoloSongSelect());
                    stage++;
                    nextAction = Time.Current + 2000;
                    break;
                case 3:
                    if (ScreenStack.CurrentScreen is not SoloSongSelect select || !select.IsLoaded) return;
                    pending = Capture("02-selection");
                    stage++;
                    break;
                case 4:
                    SelectedMods.Value = new Mod[]
                    {
                        new OsuModNoFail(),
                        new OsuModRandomV2
                        {
                            Seed = { Value = variant_seed },
                            CustomAngle = { Value = true },
                            SeparatePatterns = { Value = true },
                            JumpPatterns = { Value = 1 << 11 },
                        },
                    };
                    player = new BackgroundSoloPlayer();
                    ScreenStack.Push(new BackgroundPlayerLoader(() => player));
                    stage++;
                    nextAction = Time.Current + 4500;
                    break;
                case 5:
                    if (ScreenStack.CurrentScreen is not Player p || !p.LoadedBeatmapSuccessfully) return;
                    Check(true, "solo RandomV2 gameplay loaded (NF, no synthetic input)");
                    File.WriteAllText(Path.Combine(evidence, "variant-positions.json"), variantPositions(p));
                    pending = Capture("03-gameplay");
                    stage++;
                    break;
                case 6:
                    if (ScreenStack.CurrentScreen is not ResultsScreen results || !results.IsLoaded) return;
                    var scoreInfo = ScoreManager.Query(s => s.Hash != "");
                    if (scoreInfo == null) return;
                    savedScore = ScoreManager.GetScore(scoreInfo) ?? throw new Exception("Saved replay was not readable");
                    Check(savedScore.Replay != null && savedScore.Replay.Frames.Count > 0, "normal score and recorded replay saved");
                    checkVariantScore(savedScore.ScoreInfo);
                    stage = 18;
                    nextAction = Time.Current + 1800;
                    break;
                case 18:
                    pending = Capture("04-results");
                    stage = 7;
                    break;
                case 7:
                    pending = ScoreManager.Export(savedScore!.ScoreInfo);
                    stage++;
                    break;
                case 8:
                    string exportedReplay = Directory.GetFiles(Storage.GetFullPath("exports"), "*.osr", SearchOption.AllDirectories).FirstOrDefault() ?? throw new Exception("Exported replay missing");
                    Check(true, "replay exported to an OSR file");
                    pending = ScoreManager.Import(exportedReplay);
                    stage = 17;
                    break;
                case 17:
                    Check(true, "exported OSR re-import completed");
                    PerformFromScreen(screen =>
                    {
                        SelectedMods.Value = savedScore!.ScoreInfo.Mods;
                        screen.Push(new BackgroundPlayerLoader(() => new BackgroundReplayPlayer(savedScore)));
                    }, new[] { typeof(SoloSongSelect) });
                    stage = 9;
                    nextAction = Time.Current + 5000;
                    break;
                case 9:
                    if (ScreenStack.CurrentScreen is not ReplayPlayer replay || !replay.LoadedBeatmapSuccessfully) return;
                    Check(true, "saved replay playback loaded");
                    checkVariantPositions(replay);
                    pending = Capture("05-replay");
                    stage++;
                    break;
                case 10:
                    if (ScreenStack.CurrentScreen is not ResultsScreen) return;
                    PerformFromScreen(screen => screen.Push(new EditorLoader()), new[] { typeof(SoloSongSelect) });
                    stage++;
                    nextAction = Time.Current + 4000;
                    break;
                case 11:
                    if (ScreenStack.CurrentScreen is not Editor editor || !editor.IsLoaded) return;
                    Check(true, "existing beatmap editor loaded");
                    pending = Capture("06-beatmap-editor");
                    stage++;
                    break;
                case 12:
                    PerformFromScreen(_ => { Dependencies.Get<SkinEditorOverlay>().Show(); }, new[] { typeof(SoloSongSelect) });
                    stage++;
                    nextAction = Time.Current + 4000;
                    break;
                case 13:
                    var skinEditor = Dependencies.Get<SkinEditorOverlay>();
                    if (skinEditor.State.Value != osu.Framework.Graphics.Containers.Visibility.Visible) return;
                    Check(true, "existing skin layout editor loaded");
                    pending = Capture("07-skin-editor");
                    stage++;
                    break;
                case 14:
                    Dependencies.Get<SkinEditorOverlay>().Hide();
                    Dependencies.Get<SettingsOverlay>().Show();
                    stage++;
                    nextAction = Time.Current + 1500;
                    break;
                case 15:
                    pending = Capture("08-settings");
                    stage++;
                    break;
                case 16:
                    Check(audit.AttemptCount == 0, "no observed HTTP, DNS or socket attempt throughout the session");
                    Finish(null);
                    break;
                case 40:
                    if (ScreenStack.CurrentScreen is not BenchmarkSongSelect benchmark || !benchmark.IsLoaded) return;
                    benchmark.Search("Ritsu offline validation");
                    _ = BeatmapManager.GetWorkingBeatmap(frameBeatmap!).Beatmap;
                    stage++;
                    nextAction = Time.Current + 1500;
                    break;
                case 41:
                    if (ScreenStack.CurrentScreen is not BenchmarkSongSelect warm) return;
                    warm.Search(string.Empty);
                    _ = BeatmapManager.GetWorkingBeatmap(frameBeatmap!).Beatmap;
                    stage = 30;
                    nextAction = Time.Current + 1500;
                    break;
                case 30:
                    if (ScreenStack.CurrentScreen is not SoloSongSelect) return;
                    benchmarkLoadStart = Stopwatch.GetTimestamp();
                    ScreenStack.Push(new BackgroundPlayerLoader(() =>
                    {
                        var replay = new BackgroundReplayPlayer(savedScore!);
                        if (frameBenchmark.HasValue)
                        {
                            replay.OnGameplayStarted += () => benchmarkGameplayStart = Stopwatch.GetTimestamp();
                            replay.OnShowingResults += () => benchmarkGameplayEnd = Stopwatch.GetTimestamp();
                        }
                        return replay;
                    }));
                    stage = 31;
                    nextAction = Time.Current + 4500;
                    break;
                case 31:
                    if (ScreenStack.CurrentScreen is not ReplayPlayer restarted || !restarted.LoadedBeatmapSuccessfully) return;
                    Check(true, "replay playback loaded after process restart");
                    checkVariantPositions(restarted);
                    if (!frameBenchmark.HasValue) pending = Capture("09-replay-after-restart");
                    stage = 32;
                    nextAction = Time.Current + 1800;
                    break;
                case 32:
                    if (frameBenchmark.HasValue && benchmarkGameplayEnd == 0 && benchmarkGameplayStart > 0 && Stopwatch.GetElapsedTime(benchmarkGameplayStart).TotalSeconds < 10)
                        return;
                    Check(audit.AttemptCount == 0, "no observed network attempt after restart");
                    Finish(null);
                    break;
            }
        }
        catch (Exception exception)
        {
            Finish(exception.ToString());
        }
    }

    private void collectSpikeBenchmark(FrameProfileSegment segment)
    {
        spikeBenchmarkFrames!.AddRange(segment.Frames);
        spikeDroppedFrames += segment.DroppedFrames;
        spikeDroppedOperations += segment.DroppedOperations;
    }

    private void writeFrameBenchmark(IReadOnlyList<FrameProfileFrame> recordedFrames, int droppedFrames, int droppedOperations)
    {
        double milliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
        long openingEnd = benchmarkGameplayStart + 2 * Stopwatch.Frequency;
        long playbackEnd = benchmarkGameplayEnd == 0 ? Stopwatch.GetTimestamp() : benchmarkGameplayEnd;

        object[] summarise(IEnumerable<FrameProfileFrame> source) => source.GroupBy(f => f.Thread).Select(group =>
        {
            var frames = group.OrderBy(f => f.End - f.Start).ToArray();
            double percentile(double fraction)
            {
                var frame = frames[(int)Math.Ceiling(fraction * frames.Length) - 1];
                return milliseconds(frame.End - frame.Start);
            }
            return new
            {
                Thread = group.Key,
                Frames = frames.Length,
                P50 = percentile(0.50),
                P95 = percentile(0.95),
                P99 = percentile(0.99),
                P999 = percentile(0.999),
                Max = percentile(1),
                FrameSeconds = frames.Sum(f => milliseconds(f.End - f.Start)) / 1000,
                Above8 = frames.Count(f => milliseconds(f.End - f.Start) > 8),
                Above167 = frames.Count(f => milliseconds(f.End - f.Start) > 16.7),
                AboveBudget = frames.Count(f => f.BudgetMs > 0 && milliseconds(f.End - f.Start) > f.BudgetMs),
                AllocatedBytes = frameBenchmark == true ? frames.Sum(f => f.AllocatedBytes) : (long?)null,
            };
        }).ToArray();
        var threads = summarise(recordedFrames);
        if (threads.Length == 0)
            throw new InvalidOperationException("The benchmark captured no frame timings.");
        if (benchmarkGameplayStart <= benchmarkLoadStart)
            throw new InvalidOperationException("The benchmark did not observe the start of gameplay.");

        var phases = new[] { (Name: "Loading", Start: benchmarkLoadStart, End: benchmarkGameplayStart),
                             (Name: "Entry", Start: benchmarkGameplayStart, End: Math.Min(openingEnd, playbackEnd)),
                             (Name: "Gameplay", Start: openingEnd, End: playbackEnd) };
        ulong firstGameplayPublication = recordedFrames.FirstOrDefault(f => f.Thread == "Update" && f.Start >= benchmarkGameplayStart && f.ProducedFrame != 0).ProducedFrame;
        var firstGameplayDraw = recordedFrames.FirstOrDefault(f => firstGameplayPublication != 0 && f.Thread == "Draw" && f.ProducedFrame >= firstGameplayPublication);
        string name = spikesOnly ? "frame-spikes" : frameBenchmark == true ? "frame-instrumented" : "frame-baseline";
        File.WriteAllText(Path.Combine(evidence, name + ".json"), JsonSerializer.Serialize(new
        {
            Build = typeof(OsuGame).Assembly.GetName().Version?.ToString(),
            Renderer = Host.ResolvedRenderer.ToString(),
            UpdateLimitHz = double.IsFinite(Host.MaximumUpdateHz) ? Host.MaximumUpdateHz : (double?)null,
            OS = Environment.OSVersion.VersionString,
            Cpu = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER"),
            LogicalProcessors = Environment.ProcessorCount,
            Metadata = FrameProfileCapture.CreateMetadata(Host, typeof(OsuGame).Assembly),
            ReplayHash = savedScore?.ScoreInfo.Hash,
            LoadMs = milliseconds(benchmarkGameplayStart - benchmarkLoadStart),
            FirstGameplayDrawEndMs = firstGameplayDraw.End > 0 ? milliseconds(firstGameplayDraw.End - benchmarkLoadStart) : (double?)null,
            DroppedFrames = droppedFrames,
            DroppedOperations = droppedOperations,
            Threads = threads,
            Phases = phases.Select(phase => new
            {
                phase.Name,
                Focused = summarise(recordedFrames.Where(f => !f.Unfocused && f.Start >= phase.Start && f.Start < phase.End)),
                Unfocused = summarise(recordedFrames.Where(f => f.Unfocused && f.Start >= phase.Start && f.Start < phase.End)),
            }),
        }));
    }

    private partial class BenchmarkSongSelect : SoloSongSelect
    {
        public void Search(string query) => FilterControl.SearchQuery.Value = query;
    }

    private void checkVariantScore(ScoreInfo score)
    {
        var variant = score.Mods.OfType<OsuModRandomV2>().Single();
        Check(variant.Seed.Value == variant_seed && variant.TransformationVersion.Value == 2 && variant.SeparatePatterns.Value && variant.JumpPatterns.Value == 1 << 11,
            "score retained RandomV2 seed, settings and transformation version");
    }

    private void checkVariantPositions(Player player) =>
        Check(variantPositions(player) == File.ReadAllText(Path.Combine(evidence, "variant-positions.json")), "replay reconstructed the playable variant positions");

    private static string variantPositions(Player player) => JsonSerializer.Serialize(player.GameplayState.Beatmap.HitObjects.OfType<OsuHitObject>()
        .Select(obj => new { obj.StartTime, obj.Position.X, obj.Position.Y, EndX = obj.EndPosition.X, EndY = obj.EndPosition.Y }));

    private void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks.Add(message);
        Console.WriteLine("PASS: " + message);
    }

    private Task Capture(string name) => Task.Run(async () =>
    {
        using var screenshot = await Host.TakeScreenshotAsync();
        await screenshot.SaveAsPngAsync(Path.Combine(evidence, name + ".png"));
    });

    private void Finish(string? error)
    {
        complete = true;
        if (frameBenchmark.HasValue)
        {
            frameCapture?.Dispose();
            if (spikeProfiler != null && spikeExport != null)
            {
                spikeProfiler.Stop();
                spikeExport.GetAwaiter().GetResult();
                if (error == null)
                    writeFrameBenchmark(spikeBenchmarkFrames!, spikeDroppedFrames, spikeDroppedOperations);
            }
            else if (error == null && frameCapture != null)
            {
                var snapshot = frameCapture.Snapshot();
                writeFrameBenchmark(snapshot.Frames, snapshot.DroppedFrames, snapshot.DroppedOperations);
            }
            Environment.ExitCode = error == null ? 0 : 1;
            Console.WriteLine(error ?? "PASS: frame benchmark");
            Host.Exit();
            return;
        }

        audit.Save(Path.Combine(evidence, reopen ? "reopen-network.json" : "network.json"));
        File.WriteAllText(Path.Combine(evidence, reopen ? "reopen-result.json" : "result.json"), JsonSerializer.Serialize(new { success = error == null, stage, checks, error, seconds = elapsed.Elapsed.TotalSeconds }, new JsonSerializerOptions { WriteIndented = true }));
        Environment.ExitCode = error == null ? 0 : 1;
        Console.WriteLine(error ?? "PASS: full offline smoke test");
        Host.Exit();
    }

    private partial class BackgroundPlayerLoader : PlayerLoader
    {
        protected override bool ReadyForGameplay => true;

        public BackgroundPlayerLoader(Func<Player> createPlayer) : base(createPlayer)
        {
        }
    }

    private partial class BackgroundSoloPlayer : SoloPlayer
    {
        protected override bool PauseOnFocusLost => false;
        public BackgroundSoloPlayer() : base(new PlayerConfiguration { AutomaticallySkipIntro = true, AllowUserInteraction = false }) { }
    }

    private partial class BackgroundReplayPlayer : ReplayPlayer
    {
        protected override bool PauseOnFocusLost => false;
        public BackgroundReplayPlayer(Score score) : base(score, new PlayerConfiguration { AutomaticallySkipIntro = true, AllowUserInteraction = false }) { }
    }
}
