// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Sample;
using osu.Framework.Audio.Track;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Textures;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Framework.Threading;
using osu.Framework.Timing;
using osu.Game.Audio;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Beatmaps.Formats;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.IO;
// Ritsu: follow the track used by Now Playing.
using osu.Game.Overlays;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.UI;
using osu.Game.Scoring;
using osu.Game.Screens.Play;
using osu.Game.Screens.Ranking;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Users;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    public partial class WorkshopPreview : SkinProvidingContainer
    {
        private const double draft_debounce = 150;

        public readonly Bindable<Live<SkinInfo>> EditedSkin = new Bindable<Live<SkinInfo>>();
        public readonly Bindable<SkinRetouches> Draft = new Bindable<SkinRetouches>(new SkinRetouches());
        public readonly BindableBool ComparingOriginal = new BindableBool();

        protected override bool AllowFallingBackToParent => false;
        public override bool PropagatePositionalInputSubTree => false;
        public override bool PropagateNonPositionalInputSubTree => false;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        // Ritsu: preview timing reads from the shared music controller.
        [Resolved]
        private MusicController musicController { get; set; } = null!;

        [Resolved]
        private AudioManager audio { get; set; } = null!;

        [Resolved]
        private IRenderer renderer { get; set; } = null!;

        private readonly Container gameplay;
        private readonly OsuSpriteText emptyState;
        private IBindable<WorkingBeatmap> beatmapSelection = null!;
        private Ruleset? osuRuleset;
        private PreviewPlayback? playback;
        private Skin? previewSkin;
        private Skin? trianglesFallback;
        private ScheduledDelegate? rebuild;
        private readonly List<Skin> retiredSkins = new List<Skin>();
        private bool stopped;

        public WorkshopPreview()
        {
            Masking = true;
            CornerRadius = 8;
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                gameplay = new Container { RelativeSizeAxes = Axes.Both },
                emptyState = new OsuSpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Text = "Select an osu! map to preview",
                    Font = OsuFont.GetFont(size: 18),
                    Colour = RitsuCollectionStyle.SecondaryText,
                },
            };
        }

        [BackgroundDependencyLoader]
        private void load(RulesetStore rulesets, IBindable<WorkingBeatmap> globalBeatmap)
        {
            osuRuleset = rulesets.GetRuleset(0)?.CreateInstance();
            beatmapSelection = globalBeatmap.GetBoundCopy();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            EditedSkin.BindValueChanged(_ => scheduleSkinRebuild(0));
            Draft.BindValueChanged(_ =>
            {
                if (!ComparingOriginal.Value)
                    scheduleSkinRebuild(draft_debounce);
            });
            ComparingOriginal.BindValueChanged(_ => scheduleSkinRebuild(0));

            beatmapSelection.BindValueChanged(_ => Scheduler.AddOnce(updateBeatmap), true);
        }

        private void scheduleSkinRebuild(double delay)
        {
            if (stopped)
                return;

            rebuild?.Cancel();
            rebuild = Scheduler.AddDelayed(rebuildSkin, delay);
        }

        private void rebuildSkin()
        {
            if (EditedSkin.Value == null || playback == null)
                return;

            if (previewSkin != null && !playback.Player.IsLoaded)
            {
                scheduleSkinRebuild(draft_debounce);
                return;
            }

            applySkin();
        }

        private void applySkin()
        {
            var draft = ComparingOriginal.Value ? new SkinRetouches() : Draft.Value;
            var next = EditedSkin.Value.PerformRead(info => skins.GetSkin(info, draft));
            var previous = previewSkin;
            previewSkin = next;

            var sources = new List<ISkin> { next };
            if (next is LegacySkin && next.SkinInfo.ID != SkinInfo.CLASSIC_SKIN)
                sources.Add(skins.DefaultClassicSkin);
            if (next is not TrianglesSkin)
                sources.Add(trianglesFallback ??= skins.GetSkin(TrianglesSkin.CreateInfo(), new SkinRetouches()));

            SetSources(sources);

            if (previous != null)
                retiredSkins.Add(previous);

            TriggerSourceChanged();
            SchedulerAfterChildren.AddOnce(disposeRetiredSkins);
        }

        private void disposeRetiredSkins()
        {
            foreach (var skin in retiredSkins)
                renderer.ScheduleDisposal(static retired => retired.Dispose(), skin);

            retiredSkins.Clear();
        }

        private void updateBeatmap()
        {
            if (stopped)
                return;

            var beatmap = beatmapSelection.Value;
            var auto = osuRuleset?.GetAutoplayMod();

            if (auto == null || beatmap is DummyWorkingBeatmap || beatmap.BeatmapSetInfo.Protected)
            {
                showEmptyState();
                return;
            }

            var ruleset = osuRuleset!.RulesetInfo;
            // Ritsu: only preview the difficulty selected by Now Playing.
            if (beatmap.BeatmapInfo.Ruleset.OnlineID != ruleset.OnlineID)
            {
                showEmptyState();
                return;
            }

            if (ReferenceEquals(playback?.Source, beatmap))
                return;

            showEmptyState();
            rebuild?.Cancel();
            applySkin();
            // Ritsu: retain the private beatmap while following the active music.
            var next = new PreviewPlayback(beatmap, ruleset, auto.CreateScoreFromReplayData, audio, musicController);
            playback = next;
            next.Player.OnLoadComplete += _ =>
            {
                if (!next.Player.LoadedBeatmapSuccessfully)
                    Schedule(() =>
                    {
                        if (playback == next)
                            showEmptyState();
                    });
            };
            gameplay.Child = next;
            emptyState.Hide();
        }

        private void showEmptyState()
        {
            if (playback is { } previous)
            {
                playback = null;
                previous.Stop();
                gameplay.Remove(previous, true);
            }

            emptyState.Show();
        }

        internal void Stop()
        {
            stopped = true;
            rebuild?.Cancel();
            showEmptyState();
            releaseSkins();
        }

        private void releaseSkins()
        {
            SetSources(Array.Empty<ISkin>());

            if (previewSkin != null)
                retiredSkins.Add(previewSkin);
            if (trianglesFallback != null)
                retiredSkins.Add(trianglesFallback);

            previewSkin = trianglesFallback = null;
            disposeRetiredSkins();
        }

        protected override void Dispose(bool isDisposing)
        {
            rebuild?.Cancel();
            base.Dispose(isDisposing);
            releaseSkins();
        }

        private class PreviewHudSkin : ISkin
        {
            public Drawable? GetDrawableComponent(ISkinComponentLookup lookup)
            {
                if (lookup is UserSkinComponentLookup userLookup)
                    lookup = userLookup.Component;

                return lookup is GlobalSkinnableContainerLookup { Lookup: GlobalSkinnableContainers.MainHUDComponents or GlobalSkinnableContainers.Playfield }
                    ? new Container { RelativeSizeAxes = Axes.Both }
                    : null;
            }

            public Texture? GetTexture(string componentName, WrapMode wrapModeS, WrapMode wrapModeT) => null;
            public ISample? GetSample(ISampleInfo sampleInfo) => null;

            public IBindable<TValue>? GetConfig<TLookup, TValue>(TLookup lookup)
                where TLookup : notnull
                where TValue : notnull => null;
        }

        private partial class PreviewPlayback : Container
        {
            public readonly WorkingBeatmap Source;
            public readonly EndlessPlayer Player;

            private readonly AudioContainer audioContainer;

            private readonly Bindable<WorkingBeatmap> beatmap;
            private readonly Bindable<RulesetInfo> ruleset;
            private readonly Bindable<IReadOnlyList<Mod>> mods = new Bindable<IReadOnlyList<Mod>>(Array.Empty<Mod>());
            private readonly OsuScreenStack stack;
            private readonly Track track;

            // Ritsu: give the player a read-only clock separate from its private track.
            public PreviewPlayback(WorkingBeatmap source, RulesetInfo ruleset, Func<IBeatmap, IReadOnlyList<Mod>, Score> createScore, AudioManager audio,
                                   MusicController musicController)
            {
                Source = source;
                this.ruleset = new Bindable<RulesetInfo>(ruleset);
                var previewBeatmap = new PreviewBeatmap(source, audio);
                track = previewBeatmap.LoadTrack();
                beatmap = new Bindable<WorkingBeatmap>(previewBeatmap);

                Player = new EndlessPlayer(createScore, new MusicClock(musicController));
                RelativeSizeAxes = Axes.Both;
                Child = audioContainer = new AudioContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new DrawSizePreservingFillContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        TargetDrawSize = new Vector2(1024, 768),
                        Strategy = DrawSizePreservationStrategy.Minimum,
                        Child = new SkinProvidingContainer(new PreviewHudSkin())
                        {
                            Child = stack = new OsuScreenStack { Name = nameof(WorkshopPreview) },
                        },
                    },
                };
            }

            protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
            {
                var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
                dependencies.CacheAs(beatmap.BeginLease(false));
                dependencies.CacheAs(ruleset.BeginLease(false));
                dependencies.CacheAs(mods.BeginLease(false));
                return dependencies;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                stack.Push(Player);
            }

            public void Stop()
            {
                audioContainer.Volume.Value = 0;
                track.Stop();

                if (Player.IsLoaded)
                    Player.StopPlayback();
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                track.Dispose();
            }
        }

        private class PreviewBeatmap : WorkingBeatmap
        {
            private readonly WorkingBeatmap source;

            public PreviewBeatmap(WorkingBeatmap source, AudioManager audio)
                : base(copyInfo(source.BeatmapInfo), audio)
            {
                this.source = source;
            }

            private static BeatmapInfo copyInfo(BeatmapInfo source)
            {
                var info = source.Clone();
                info.Difficulty = source.Difficulty.Clone();
                info.Metadata = source.Metadata.DeepClone();
                info.UserSettings = new BeatmapUserSettings { Offset = source.UserSettings?.Offset ?? 0 };
                info.BeatmapSet = new BeatmapSetInfo(new[] { info });
                return info;
            }

            protected override IBeatmap GetBeatmap()
            {
                if (source.BeatmapInfo.Path is { } path)
                {
                    var storagePath = source.BeatmapSetInfo.GetPathForFile(path);
                    using var file = storagePath == null ? null : source.GetStream(storagePath);
                    return file != null && file.ComputeMD5Hash() == BeatmapInfo.MD5Hash ? decode(file) : new Beatmap();
                }

                using var buffer = new MemoryStream();
                using (var writer = new StreamWriter(buffer, leaveOpen: true))
                    new LegacyBeatmapEncoder(source.Beatmap, null, null).Encode(writer);

                buffer.Position = 0;
                return decode(buffer);
            }

            private IBeatmap decode(Stream stream)
            {
                using var reader = new LineBufferedReader(stream);
                var decoded = Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
                decoded.BeatmapInfo.Hash = BeatmapInfo.Hash;
                decoded.BeatmapInfo.MD5Hash = BeatmapInfo.MD5Hash;
                return decoded;
            }

            public override Texture? GetBackground() => source.GetBackground();
            protected override Track GetBeatmapTrack() => GetVirtualTrack();
            protected internal override ISkin? GetSkin() => null;
            public override Stream? GetStream(string storagePath) => source.GetStream(storagePath);
        }

        private partial class EndlessPlayer : Player
        {
            private readonly Func<IBeatmap, IReadOnlyList<Mod>, Score> createScore;

            // Ritsu: detach the follower when the preview leaves the hierarchy.
            private readonly MusicClock musicClock;

            protected override UserActivity? InitialActivity => null;
            protected override bool PauseOnFocusLost => false;
            public override bool? ApplyModTrackAdjustments => null;
            // Ritsu: the embedded player never owns music transport or adjustments.
            protected override bool ManagesGlobalMusic => false;

            public EndlessPlayer(Func<IBeatmap, IReadOnlyList<Mod>, Score> createScore, MusicClock musicClock)
                : base(new PlayerConfiguration
                {
                    AllowPause = false,
                    AllowUserInteraction = false,
                    AllowRestart = false,
                    AllowSkipping = false,
                    ShowResults = false,
                })
            {
                this.createScore = createScore;
                this.musicClock = musicClock;
            }

            protected override Score CreateScore(IBeatmap beatmap) => createScore(beatmap, Mods.Value);

            // Ritsu: evaluate the autoplay replay at the sampled music position, including on seeks.
            protected override void PrepareReplay()
            {
                ((FrameStabilityContainer)DrawableRuleset.FrameStableClock).FollowReferenceClock = true;
                DrawableRuleset.SetReplayScore(Score);
            }

            protected override void StartGameplay()
            {
                // Ritsu: the music clock already has the correct position and running state.
            }

            protected override Task ImportScore(Score score) => Task.CompletedTask;

            protected override ResultsScreen CreateResults(ScoreInfo score)
                => throw new InvalidOperationException("The workshop preview does not show results.");

            public override void OnEntering(ScreenTransitionEvent e)
            {
                base.OnEntering(e);

                if (LoadedBeatmapSuccessfully)
                    HUDOverlay.ShowHud.Value = false;
            }

            public void StopPlayback()
            {
                // Ritsu: stop exposing a running preview clock before detaching the player.
                musicClock.Detach();
                GameplayClockContainer?.Stop();

                foreach (var sample in this.ChildrenOfType<PoolableSkinnableSample>())
                    sample.Stop();
            }

            protected override bool CheckModsAllowFailure() => false;

            // Ritsu: the music handles looping and restarts.
            protected override GameplayClockContainer CreateGameplayClockContainer(WorkingBeatmap beatmap, double gameplayStart)
                => new PreviewGameplayClock(beatmap, gameplayStart, musicClock);
        }

        private partial class PreviewGameplayClock : GameplayClockContainer, IBeatSyncProvider
        {
            private readonly WorkingBeatmap beatmap;

            private readonly MusicClock musicClock;

            // Ritsu: apply the same offset pipeline as normal gameplay.
            public PreviewGameplayClock(WorkingBeatmap beatmap, double gameplayStart, MusicClock musicClock)
                : base(musicClock, applyOffsets: true, requireDecoupling: false, followSource: true)
            {
                this.beatmap = beatmap;
                this.musicClock = musicClock;
                StartTime = GameplayStartTime = gameplayStart;
            }

            ControlPointInfo IBeatSyncProvider.ControlPoints => beatmap.Beatmap.ControlPointInfo;
            IClock IBeatSyncProvider.Clock => this;
            ChannelAmplitudes IHasAmplitudes.CurrentAmplitudes => musicClock.CurrentAmplitudes;
        }

        // Ritsu: resolve the active track on each read and expose no playback controls.
        private sealed class MusicClock : IClock
        {
            private MusicController? controller;

            public MusicClock(MusicController controller)
            {
                this.controller = controller;
            }

            public double CurrentTime => controller?.CurrentTrack.CurrentTime ?? 0;
            public double Rate => controller?.CurrentTrack.Rate ?? 1;
            public bool IsRunning => controller?.CurrentTrack.IsRunning == true;
            public ChannelAmplitudes CurrentAmplitudes => controller?.CurrentTrack.CurrentAmplitudes ?? default;

            public void Detach() => controller = null;
        }
    }
}
