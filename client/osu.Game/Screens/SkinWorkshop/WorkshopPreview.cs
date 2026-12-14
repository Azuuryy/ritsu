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
using osu.Game.Screens.Play.Leaderboards;
using osu.Game.Screens.Ranking;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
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

        protected override bool AllowFallingBackToParent => !BuildsOwnSkin;
        public override bool PropagatePositionalInputSubTree => FollowsMouse;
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

        /// <summary>Behind the gameplay.</summary>
        protected virtual Colour4 BackgroundColour => RitsuCollectionStyle.Background;

        /// <summary>Shown when there is nothing to play.</summary>
        protected virtual string EmptyText => "Select an osu! map to preview";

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
                new Box { RelativeSizeAxes = Axes.Both, Colour = BackgroundColour },
                gameplay = new Container { RelativeSizeAxes = Axes.Both },
                emptyState = new OsuSpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Text = EmptyText,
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
            ShowingHud.BindValueChanged(_ =>
            {
                if (playback == null)
                    return;

                showEmptyState();
                UpdateSource();
            });
            Draft.BindValueChanged(_ =>
            {
                if (!ComparingOriginal.Value)
                    scheduleSkinRebuild(draft_debounce);
            });
            ComparingOriginal.BindValueChanged(_ => scheduleSkinRebuild(0));

            // A preview holding others draws nothing itself, so the skin is applied now rather than with a first playback.
            if (NeedsSkin)
                scheduleSkinRebuild(0);

            beatmapSelection.BindValueChanged(_ => UpdateSource(), true);
        }

        /// <summary>The retouches the skin is built with; the draft unless a subclass shows it differently.</summary>
        protected virtual SkinRetouches DraftToDraw(SkinRetouches draft) => draft;

        /// <summary>Rebuilds the skin as after a draft edit (subclasses whose <see cref="DraftToDraw"/> changed).</summary>
        protected void RequestSkinRebuild()
        {
            if (IsLoaded && !ComparingOriginal.Value)
                scheduleSkinRebuild(draft_debounce);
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
            if (EditedSkin.Value == null || !NeedsSkin)
                return;

            if (previewSkin != null && PlaybackLoading)
            {
                scheduleSkinRebuild(draft_debounce);
                return;
            }

            applySkin();
        }

        private void applySkin()
        {
            var draft = ComparingOriginal.Value ? new SkinRetouches() : DraftToDraw(Draft.Value);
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

        /// <summary>Whether this preview builds the edited skin. Without it, the skin comes from the preview it sits in.</summary>
        protected virtual bool BuildsOwnSkin => true;

        /// <summary>Whether the skin is needed now. By default, while something plays; a preview holding others always needs it.</summary>
        protected virtual bool NeedsSkin => playback != null;

        /// <summary>Whether a player is still loading. The skin is not swapped under it until it is ready.</summary>
        internal virtual bool PlaybackLoading => playback != null && !playback.Player.IsLoaded;

        /// <summary>The gameplay cursor of the current playback, once its playfield is loaded.</summary>
        protected Drawable? PlaybackCursor => playback?.Player.Playfield?.Cursor?.ActiveCursor;

        /// <summary>Whether autoplay's cursor is drawn.</summary>
        protected virtual bool ShowsAutoplayCursor => true;

        /// <summary>
        /// Ritsu: shows the HUD and the active interface, as in game (the full preview). Off by default: retouch previews show the skin alone.
        /// A change starts the playback again.
        /// </summary>
        public readonly BindableBool ShowingHud = new BindableBool();

        /// <summary>Ritsu: whether the HUD and the gameplay layouts are shown (the Gameplay tab, Skin Workshop interfaces part 1).</summary>
        protected virtual bool ShowsHud => ShowingHud.Value;

        /// <summary>The player of the current playback, if any.</summary>
        internal Player? PlaybackPlayer => playback?.Player;

        /// <summary>Asks for the played beatmap to be chosen again, once per frame at most.</summary>
        protected void UpdateSource() => Scheduler.AddOnce(updateBeatmap);

        /// <summary>The beatmap to play, or null to show <see cref="EmptyText"/>. By default, the osu! difficulty selected by Now Playing.</summary>
        protected virtual WorkingBeatmap? SelectSource(RulesetInfo osu)
        {
            var beatmap = beatmapSelection.Value;

            if (beatmap is DummyWorkingBeatmap || beatmap.BeatmapSetInfo.Protected)
                return null;

            // Ritsu: only preview the difficulty selected by Now Playing.
            return beatmap.BeatmapInfo.Ruleset.OnlineID == osu.OnlineID ? beatmap : null;
        }

        /// <summary>A private copy of <paramref name="source"/> for one playback, with a silent virtual track.</summary>
        protected virtual WorkingBeatmap CreatePlaybackBeatmap(WorkingBeatmap source) => new PreviewBeatmap(source, audio);

        /// <summary>The clock gameplay follows. By default, the Now Playing track.</summary>
        protected virtual IPreviewClock CreateClock(WorkingBeatmap source) => new MusicClock(musicController);

        /// <summary>How much the playfield is enlarged around its centre.</summary>
        protected virtual float GetZoom(WorkingBeatmap source) => 1;

        /// <summary>Whether autoplay plays the beatmap. Without it, nothing is hit and the skin's cursor follows the mouse over the preview.</summary>
        protected virtual bool UsesAutoplay(WorkingBeatmap source) => true;

        /// <summary>Whether the mouse reaches the playback, for the skin's cursor to follow it.</summary>
        protected virtual bool FollowsMouse => false;

        /// <summary>Whether the playback's hit sounds are heard.</summary>
        protected virtual bool IsAudible(WorkingBeatmap source) => true;

        private void updateBeatmap()
        {
            if (stopped)
                return;

            var auto = osuRuleset?.GetAutoplayMod();
            var beatmap = osuRuleset == null ? null : SelectSource(osuRuleset.RulesetInfo);

            if (auto == null || beatmap == null)
            {
                showEmptyState();
                return;
            }

            var ruleset = osuRuleset!.RulesetInfo;

            if (ReferenceEquals(playback?.Source, beatmap))
                return;

            showEmptyState();
            rebuild?.Cancel();
            if (BuildsOwnSkin)
                applySkin();
            // Ritsu: retain the private beatmap while following the active music.
            var next = new PreviewPlayback(beatmap, CreatePlaybackBeatmap(beatmap), ruleset, UsesAutoplay(beatmap) ? auto.CreateScoreFromReplayData : null,
                CreateClock(beatmap), GetZoom(beatmap), ShowsAutoplayCursor, ShowsHud);
            if (!IsAudible(beatmap))
                next.Mute();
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

        internal virtual void Stop()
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
            private readonly Container zoomed;
            private readonly float zoom;
            private readonly Track track;
            private readonly bool showsHud;

            // Ritsu: give the player a read-only clock separate from its private track.
            public PreviewPlayback(WorkingBeatmap source, WorkingBeatmap previewBeatmap, RulesetInfo ruleset, Func<IBeatmap, IReadOnlyList<Mod>, Score>? createScore,
                                   IPreviewClock clock, float zoom, bool showsAutoplayCursor, bool showsHud = false)
            {
                Source = source;
                this.ruleset = new Bindable<RulesetInfo>(ruleset);
                track = previewBeatmap.LoadTrack();
                beatmap = new Bindable<WorkingBeatmap>(previewBeatmap);

                this.zoom = zoom;
                this.showsHud = showsHud;
                Player = new EndlessPlayer(createScore, clock, showsAutoplayCursor, showsHud);
                RelativeSizeAxes = Axes.Both;
                Child = audioContainer = new AudioContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new DrawSizePreservingFillContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        TargetDrawSize = new Vector2(1024, 768),
                        Strategy = DrawSizePreservationStrategy.Minimum,
                        Child = new SkinProvidingContainer(showsHud ? null : new PreviewHudSkin())
                        {
                            // Ritsu: laid out at full size, then enlarged around the playfield centre; the preview's mask crops the rest.
                            Child = zoomed = new Container
                            {
                                RelativeSizeAxes = Axes.Both,
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Scale = new Vector2(zoom),
                                Child = stack = new OsuScreenStack { Name = nameof(WorkshopPreview) },
                            },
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

                // Ritsu: without the HUD, the skin is shown alone: the active interface stays out of the playfield too.
                if (!showsHud)
                    dependencies.Cache(new RitsuInterfaceHidden());

                return dependencies;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                stack.Push(Player);
            }

            protected override void Update()
            {
                base.Update();

                // Ritsu: the osu! playfield sits slightly below the screen centre, an offset the zoom would multiply. Enlarged
                // previews are moved so the playfield centre stays in the middle.
                if (zoom == 1 || Player.Playfield is not { IsLoaded: true } playfield || zoomed.Parent is not { } parent)
                    return;

                var centre = parent.ToLocalSpace(playfield.ScreenSpaceDrawQuad.Centre);
                zoomed.Position -= centre - parent.DrawSize / 2;
            }

            public void Mute() => audioContainer.Volume.Value = 0;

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
            private readonly Func<IBeatmap, IReadOnlyList<Mod>, Score>? createScore;

            // Ritsu: detach the follower when the preview leaves the hierarchy.
            private readonly IPreviewClock musicClock;

            protected override UserActivity? InitialActivity => null;
            protected override bool PauseOnFocusLost => false;
            public override bool? ApplyModTrackAdjustments => null;
            // Ritsu: the embedded player never owns music transport or adjustments.
            protected override bool ManagesGlobalMusic => false;

            /// <param name="createScore">The autoplay score, or null for the mouse to play.</param>
            private readonly bool showsAutoplayCursor;

            private readonly bool showsHud;

            // Ritsu: the HUD's leaderboard shows no one in a preview.
            [Cached(typeof(IGameplayLeaderboardProvider))]
            private readonly EmptyGameplayLeaderboardProvider leaderboardProvider = new EmptyGameplayLeaderboardProvider();

            public EndlessPlayer(Func<IBeatmap, IReadOnlyList<Mod>, Score>? createScore, IPreviewClock musicClock, bool showsAutoplayCursor, bool showsHud = false)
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
                this.showsAutoplayCursor = showsAutoplayCursor;
                this.showsHud = showsHud;
            }

            // Ritsu: a mouse-played preview keeps an empty score: nothing is recorded, imported or tied to a profile.
            /// <summary>The playfield, once the player has loaded the beatmap.</summary>
            public Playfield? Playfield => LoadedBeatmapSuccessfully ? DrawableRuleset?.Playfield : null;

            protected override Score CreateScore(IBeatmap beatmap) => createScore?.Invoke(beatmap, Mods.Value) ?? new Score();

            // Ritsu: evaluate the autoplay replay at the sampled music position, including on seeks.
            protected override void PrepareReplay()
            {
                ((FrameStabilityContainer)DrawableRuleset.FrameStableClock).FollowReferenceClock = true;

                // Ritsu: without autoplay the mouse plays, and nothing is recorded.
                if (createScore == null)
                    return;

                DrawableRuleset.SetReplayScore(Score);

                if (!showsAutoplayCursor)
                    DrawableRuleset.Cursor?.Hide();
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

                if (LoadedBeatmapSuccessfully && !showsHud)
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

            private readonly IPreviewClock musicClock;

            // Ritsu: apply the same offset pipeline as normal gameplay.
            public PreviewGameplayClock(WorkingBeatmap beatmap, double gameplayStart, IPreviewClock musicClock)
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

        /// <summary>A read-only clock gameplay follows, which can be detached when the playback stops.</summary>
        protected interface IPreviewClock : IClock
        {
            ChannelAmplitudes CurrentAmplitudes { get; }

            void Detach();
        }

        // Ritsu: resolve the active track on each read and expose no playback controls.
        private sealed class MusicClock : IPreviewClock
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
