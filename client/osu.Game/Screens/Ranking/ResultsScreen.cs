// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Sample;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Screens;
using osu.Game.Audio;
using osu.Game.Beatmaps;
using osu.Game.Commands;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Online.Placeholders;
using osu.Game.Overlays;
using osu.Game.Overlays.ToriiBriefing;
using osu.Game.Overlays.Volume;
using osu.Game.Scoring;
using osu.Game.Screens.Play;
using osu.Game.Screens.Ranking.Arranged;
using osu.Game.Screens.Ranking.Expanded;
using osu.Game.Screens.Ranking.Expanded.Accuracy;
using osu.Game.Screens.Ranking.Statistics;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.Ranking
{
    [Cached]
    public abstract partial class ResultsScreen : ScreenWithBeatmapBackground, IKeyBindingHandler<GlobalAction>
    {
        protected const float BACKGROUND_BLUR = 10;
        private static readonly float screen_height = 768 - TwoLayerButton.SIZE_EXTENDED.Y;

        public override bool DisallowExternalBeatmapRulesetChanges => true;

        public override bool? AllowGlobalTrackControl => true;

        protected override OverlayActivation InitialOverlayActivationMode => OverlayActivation.UserTriggered;

        public readonly Bindable<ScoreInfo?> SelectedScore = new Bindable<ScoreInfo?>();

        public readonly BindableBool IsPersonalBest = new BindableBool();
        public readonly Bindable<ScoreInfo?> ComparisonScore = new Bindable<ScoreInfo?>();
        public readonly BindableBool V2DetailsVisible = new BindableBool();
        public readonly BindableBool V2LeaderboardVisible = new BindableBool();

        public readonly ScoreInfo? Score;

        protected virtual bool SupportsArrangement => false;

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private osu.Game.Online.API.IAPIProvider localApi { get; set; } = null!;

        internal RitsuArrangedResults? Arranged { get; private set; }

        /// <summary>Ritsu: everything the screen shows of its own, hidden behind an arrangement.</summary>
        internal Drawable StockContent { get; private set; } = null!;

        internal Visibility DetailsVisibility => StatisticsPanel.State.Value;

        // Ritsu: the style can change while the screen is open, with the interface set.
        private PopoverContainer popover = null!;
        private RitsuInterfaceLayoutSet? interfaces;
        private RitsuComponentVersion? arrangedStart;
        private ResultsScreenStyle appliedStyle;
        private readonly List<ScoreInfo> fetchedScores = new List<ScoreInfo>();

        protected ScorePanelList ScorePanelList { get; private set; } = null!;

        protected VerticalScrollContainer VerticalScrollContent { get; private set; } = null!;

        [Resolved]
        private Player? player { get; set; }

        [Resolved]
        private BeatmapManager beatmapManager { get; set; } = null!;

        private bool skipExitTransition;

        /// <summary>
        /// torii: seteado por <see cref="LegacyRankingOverlay"/> en el modo stable post-gameplay:
        /// la vista detallada (el ranking panel legacy) es la UNICA vista — el chrome stock
        /// (score panel list) no se ve nunca, back sale del screen directo en vez de "cerrar"
        /// la vista de detalles, y Select no la togglea.
        /// </summary>
        internal bool LegacyStableDirectMode;

        private LegacyRankingOverlay? legacyOverlay;

        protected StatisticsPanel StatisticsPanel { get; private set; } = null!;

        private Drawable bottomPanel = null!;
        private V2ResultsFooter v2Footer = null!;
        private Box classicFooterBackground = null!;
        private FillFlowContainer buttons = null!;
        private Container<ScorePanel> detachedPanelContainer = null!;

        private Task lastFetchTask = Task.CompletedTask;

        private readonly Bindable<bool> useV2ResultsScreen = new Bindable<bool>();
        private readonly Bindable<bool> useLegacyResults = new Bindable<bool>();
        private Container v2PanelContainer = null!;
        private ShearedButton layoutButton = null!;
        private ShearedButton backButton = null!;
        private bool showingOriginalLayout;
        private bool v2PanelLoading;
        private bool hasEntered;

        private ToriiResultsNoticeOverlay? noticeOverlay;
        private readonly Bindable<bool> noticeSeen = new Bindable<bool>();

        private bool v2LayoutEnabled => !useLegacyResults.Value && useV2ResultsScreen.Value && this is SoloResultsScreen && Score?.BeatmapInfo != null;
        private bool showingV2Layout => v2LayoutEnabled && !showingOriginalLayout;
        private bool shouldFlairForCurrentScore => player != null && Score?.User.IsBot == false && !(useLegacyResults.Value && this is SoloResultsScreen);

        /// <summary>
        /// Whether the user can retry the beatmap from the results screen.
        /// </summary>
        public bool AllowRetry { get; init; }

        /// <summary>
        /// Whether the user can watch the replay of the completed play from the results screen.
        /// </summary>
        public bool AllowWatchingReplay { get; init; } = true;

        /// <summary>
        /// Whether the provided score is for a local user's play.
        /// This will trigger elements like the user's ranking to display.
        /// </summary>
        public bool IsLocalPlay { get; init; }

        private Sample? popInSample;

        [Cached]
        private OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Aquamarine);

        protected ResultsScreen(ScoreInfo? score)
        {
            Score = score;

            SelectedScore.Value = score;
        }

        [BackgroundDependencyLoader]
        private void load(AudioManager audio, OsuConfigManager config, RitsuInterfaceLayoutSet? interfaces)
        {
            config.BindWith(Configuration.OsuSetting.UseV2ResultsScreen, useV2ResultsScreen);
            config.BindWith(Configuration.OsuSetting.ToriiStableResults, useLegacyResults);
            config.BindWith(Configuration.OsuSetting.ToriiResultsNoticeSeen, noticeSeen);

            this.interfaces = interfaces;
            appliedStyle = currentStyle();
            bool arrange = arrangementStart() != null;

            popInSample = audio.Samples.Get(@"UI/overlay-pop-in");

            popover = new PopoverContainer
            {
                RelativeSizeAxes = Axes.Both,
                Child = new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            VerticalScrollContent = new VerticalScrollContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                ScrollbarVisible = false,
                                Child = new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Children = new Drawable[]
                                    {
                                        StatisticsPanel = new StatisticsPanel
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Score = { BindTarget = SelectedScore },
                                            AchievedScore = IsLocalPlay && Score != null ? Score : null,
                                        },
                                        ScorePanelList = new ScorePanelList
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            SelectedScore = { BindTarget = SelectedScore },
                                            PostExpandAction = () => StatisticsPanel.ToggleVisibility()
                                        },
                                        detachedPanelContainer = new Container<ScorePanel>
                                        {
                                            RelativeSizeAxes = Axes.Both
                                        },
                                        v2PanelContainer = new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Alpha = 0,
                                        },
                                    }
                                }
                            },
                        },
                        new[]
                        {
                            bottomPanel = new Container
                            {
                                Anchor = Anchor.BottomLeft,
                                Origin = Anchor.BottomLeft,
                                RelativeSizeAxes = Axes.X,
                                Height = TwoLayerButton.SIZE_EXTENDED.Y,
                                Alpha = 0,
                                Children = new Drawable[]
                                {
                                    classicFooterBackground = new Box
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Colour = Color4Extensions.FromHex("#333")
                                    },
                                    buttons = new FillFlowContainer
                                    {
                                        Anchor = Anchor.Centre,
                                        Origin = Anchor.Centre,
                                        AutoSizeAxes = Axes.Both,
                                        Spacing = new Vector2(5),
                                        Direction = FillDirection.Horizontal
                                    },
                                }
                            }
                        }
                    },
                    RowDimensions = new[]
                    {
                        new Dimension(),
                        new Dimension(GridSizeMode.AutoSize)
                    }
                }
            };

            InternalChild = popover;
            StockContent = popover.Child;

            ((Container)bottomPanel).Add(v2Footer = new V2ResultsFooter
            {
                Alpha = 0,
                Score = Score,
                AllowWatchingReplay = AllowWatchingReplay,
                BackAction = () =>
                {
                    if (!OnBackButton())
                        this.Exit();
                },
                RankingAction = () =>
                {
                    foreach (var panel in v2PanelContainer.Children.OfType<V2ResultsPanel>())
                        panel.ToggleLeaderboard();
                },
                DetailsAction = () =>
                {
                    foreach (var panel in v2PanelContainer.Children.OfType<V2ResultsPanel>())
                        panel.ToggleDetails();
                },
                RetryAction = player != null && AllowRetry ? restartPlayer : null,
                SimulateAction = openSimulation,
            });

            v2Footer.DetailsVisible.BindTo(V2DetailsVisible);
            v2Footer.LeaderboardVisible.BindTo(V2LeaderboardVisible);
            SelectedScore.BindValueChanged(change => v2Footer.CanSimulate.Value = change.NewValue?.BeatmapInfo != null, true);

            if (Score != null)
            {
                // only show flair / animation when arriving after watching a play that isn't autoplay.
                bool shouldFlair = !arrange && shouldFlairForCurrentScore;

                ScorePanelList.AddScore(Score, shouldFlair && !v2LayoutEnabled);

                if (!arrange && v2LayoutEnabled)
                    v2PanelContainer.Add(new V2ResultsPanel(Score, shouldFlair));

                // this is mostly for medal display.
                // we don't want the medal animation to trample on the results screen animation, so we (ab)use `OverlayActivationMode`
                // to give the results screen enough time to play the animation out before the medals can be shown.
                Scheduler.AddDelayed(() => OverlayActivationMode.Value = OverlayActivation.All, shouldFlair ? AccuracyCircle.TOTAL_DURATION + 1000 : useLegacyResults.Value && this is SoloResultsScreen ? 4000 : 0);
            }

            buttons.Add(backButton = new ShearedButton
            {
                Text = CommonStrings.Back,
                Width = 140,
                Height = 30,
                DarkerColour = Color4Extensions.FromHex("#CF2BA5"),
                Action = this.Exit,
                Alpha = 0,
            });

            buttons.Add(layoutButton = new ShearedButton
            {
                Width = 220,
                Height = 30,
                Action = () =>
                {
                    StatisticsPanel.Hide();
                    showingOriginalLayout = !showingOriginalLayout;
                    updateResultsLayout();
                },
                Alpha = 0,
            });

            buttons.AddRange(createActionButtons());

            // for simplicity, only allow a quick replay restart when coming from a replay player where we know the replay is ready to be played.
            bool allowHotkeyRetry = (AllowWatchingReplay && player is ReplayPlayer) || (player != null && AllowRetry);

            if (allowHotkeyRetry)
            {
                AddInternal(new HotkeyRetryOverlay
                {
                    Action = () =>
                    {
                        if (!this.IsCurrentScreen()) return;

                        if (Arranged == null && showingV2Layout && v2Footer.RetryButton.Enabled.Value)
                        {
                            v2Footer.RetryButton.TriggerClick();
                            return;
                        }

                        skipExitTransition = true;
                        player?.Restart(true);
                    },
                });
            }

            // torii: results estilo stable. montado ENCIMA de todo el contenido del screen: la
            // vista de detalles (statistics panel) pasa a mostrarse como el ranking panel de
            // stable, la barra stock de abajo se re-estiliza flotante y el back button pasa a ser
            // el legacy skineado. Depth MinValue: los subclasses (multi team results) agregan su
            // chrome DESPUES de este load y quedaria dibujado encima del panel legacy si no.
            if (arrange)
                showArrangement(entering: true);
            else if (useLegacyResults.Value)
                addLegacyOverlay();

            AddInternal(noticeOverlay = new ToriiResultsNoticeOverlay(noticeSeen)
            {
                Depth = float.MinValue + 1,
            });
        }

        internal GrayButton CreateSimulationButton()
        {
            var button = new GrayButton(FontAwesome.Solid.Calculator)
            {
                Name = "Simulate score",
                Size = new Vector2(75, 30),
                TooltipText = "Simulate score",
                Action = openSimulation,
            };
            SelectedScore.BindValueChanged(change => button.Enabled.Value = change.NewValue?.BeatmapInfo != null, true);
            return button;
        }

        private void openSimulation()
        {
            if (!this.IsCurrentScreen() || SelectedScore.Value is not { BeatmapInfo: { } beatmap } score)
                return;

            var working = Beatmap.Value.BeatmapInfo.ID == beatmap.ID && Beatmap.Value is not DummyWorkingBeatmap
                ? Beatmap.Value
                : beatmapManager.GetWorkingBeatmap(beatmap);
            if (working is DummyWorkingBeatmap)
                return;

            var style = useLegacyResults.Value ? ResultsScreenStyle.Legacy
                : showingV2Layout ? ResultsScreenStyle.V2
                : ResultsScreenStyle.Default;
            this.Push(new RitsuSimulationScreen(working, score, style));
        }

        private List<Drawable> createActionButtons()
        {
            var actions = new List<Drawable>();

            if (AllowWatchingReplay)
            {
                actions.Add(new ReplayDownloadButton(SelectedScore.Value)
                {
                    Score = { BindTarget = SelectedScore },
                    Width = 300
                });
            }

            if (player != null && AllowRetry)
                actions.Add(new RetryButton { Width = 300 });

            // torii: render a video (rojo) + nota de la play (azul), entre retry y
            // collections. bindeados a SelectedScore asi tambien salen en playlist/
            // multi/daily challenge (el score se resuelve despues del load); cada boton
            // se auto-muestra cuando aplica (render: score online; nota: propio online).
            actions.Add(new RenderVideoButton(SelectedScore.Value)
            {
                Score = { BindTarget = SelectedScore },
            });
            actions.Add(new AddNoteButton(SelectedScore.Value)
            {
                Score = { BindTarget = SelectedScore },
            });
            actions.Add(CreateSimulationButton());

            if (Score?.BeatmapInfo != null)
                actions.Add(new CollectionButton(Score.BeatmapInfo) { Score = Score });

            if (Score?.BeatmapInfo?.BeatmapSet != null && Score.BeatmapInfo.BeatmapSet.OnlineID > 0)
                actions.Add(new FavouriteButton(Score.BeatmapInfo.BeatmapSet));

            return actions;
        }

        private ResultsScreenStyle currentStyle() => useLegacyResults.Value ? ResultsScreenStyle.Legacy
            : useV2ResultsScreen.Value ? ResultsScreenStyle.V2
            : ResultsScreenStyle.Default;

        /// <summary>Ritsu: what the active set's results layout is drawn from, or null when the screen is not arranged.</summary>
        private RitsuComponentVersion? arrangementStart()
        {
            var style = currentStyle();
            var active = interfaces?.Results.Store.Sets.Active;
            RitsuComponentVersion? start = active?.Results == style ? RitsuResultsBlocks.StartingPointFor(style) : null;

            return SupportsArrangement && Score?.BeatmapInfo != null
                                       && active?.ResultsLayout is { HasValidStructure: true, Layers.Count: > 0 } layout
                                       && layout.StartingPoint == start
                ? start
                : null;
        }

        private void showArrangement(bool entering)
        {
            arrangedStart = arrangementStart()!.Value;

            var shown = SelectedScore.Value ?? Score!;
            var actions = createActionButtons();
            foreach (var action in actions.Where(b => b is ReplayDownloadButton or RetryButton))
                action.Width = 180;

            StockContent.Hide();
            popover.Add(Arranged = new RitsuArrangedResults(arrangedStart.Value, new Bindable<ScoreInfo>(shown), withOwnScore(fetchedScores))
            {
                Back = () =>
                {
                    if (!OnBackButton())
                        this.Exit();
                },
                Buttons = actions.ToArray(),
                Animate = entering,
                Flair = entering && shouldFlairForCurrentScore,
                Retry = player != null && AllowRetry ? restartPlayer : null,
                Simulate = openSimulation,
                AllowWatchingReplay = AllowWatchingReplay,
                Applaud = () => PlayApplause(shown.Rank),
                // Like the unarranged stable screen: only the player's own scores have an online ranking page.
                SecondPage = shown.UserID == localApi.LocalUser.Value?.OnlineID ? s => new LegacyOnlineRanking(s) : null,
            });
            Arranged.SelectedScore.BindValueChanged(s => SelectedScore.Value = s.NewValue);
            BackButtonVisibility.Value = false;

            // The stable results have no top bar.
            if (!entering && arrangedStart == RitsuComponentVersion.Stable)
                game?.Toolbar.Hide();
        }

        private IReadOnlyList<ScoreInfo> withOwnScore(IReadOnlyList<ScoreInfo> others)
            => others.Count == 0 ? Array.Empty<ScoreInfo>() : others.Prepend(Score!).ToArray();

        private void addLegacyOverlay(bool applaud = true)
            => AddInternal(legacyOverlay = new LegacyRankingOverlay(this, StatisticsPanel, VerticalScrollContent, bottomPanel, autoShowDetails: this is SoloResultsScreen)
            {
                Depth = float.MinValue,
                Applauds = applaud,
            });

        /// <summary>Ritsu: follows a change of style or interface set while the screen is open.</summary>
        private void applyStyle()
        {
            var style = currentStyle();

            if (style != appliedStyle)
                showingOriginalLayout = false;

            appliedStyle = style;

            var start = arrangementStart();

            if (start != arrangedStart && Arranged != null)
            {
                // The unarranged stable ranking has no top bar either: showing it in between would make it flash.
                if (arrangedStart == RitsuComponentVersion.Stable && style != ResultsScreenStyle.Legacy && this.IsCurrentScreen())
                    game?.Toolbar.Show();

                popover.Remove(Arranged, true);
                Arranged = null;
                arrangedStart = null;
                StockContent.Show();
            }

            if (legacyOverlay != null && style != ResultsScreenStyle.Legacy)
            {
                legacyOverlay.Restore();
                RemoveInternal(legacyOverlay, true);
                legacyOverlay = null;
                LegacyStableDirectMode = false;
                bottomPanel.Alpha = 1;
                StatisticsPanel.Hide();
            }

            updateResultsLayout();

            if (start != null && Arranged == null)
            {
                StatisticsPanel.Hide();
                showArrangement(entering: false);
            }
            else if (start == null && style == ResultsScreenStyle.Legacy && legacyOverlay == null)
                // The score was already applauded when the screen was entered.
                addLegacyOverlay(applaud: false);
        }

        private void onSetsChanged() => Scheduler.AddOnce(applyStyle);

        protected override void Dispose(bool isDisposing)
        {
            if (interfaces != null)
                interfaces.Results.Store.Sets.Changed -= onSetsChanged;

            base.Dispose(isDisposing);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            StatisticsPanel.State.BindValueChanged(onStatisticsStateChanged, true);
            updateResultsLayout();
            useV2ResultsScreen.BindValueChanged(_ => Scheduler.AddOnce(applyStyle));
            useLegacyResults.BindValueChanged(_ => Scheduler.AddOnce(applyStyle));

            if (interfaces != null)
                interfaces.Results.Store.Sets.Changed += onSetsChanged;

            fetchScores(null);
        }

        private void restartPlayer()
        {
            skipExitTransition = true;
            player!.Restart(true);
        }

        public IEnumerable<ScoreInfo> GetOverviewScores() => ScorePanelList.GetScorePanels().Select(p => p.Score);

        public void SelectOverviewScore(ScoreInfo score)
        {
            Schedule(() =>
            {
                V2LeaderboardVisible.Value = false;
                V2DetailsVisible.Value = false;
                SelectedScore.Value = score;
                v2PanelContainer.Clear();
                v2PanelContainer.Add(new V2ResultsPanel(score));
            });
        }

        private void showOriginalResults(bool showStatistics)
        {
            V2LeaderboardVisible.Value = false;
            V2DetailsVisible.Value = false;

            foreach (var panel in v2PanelContainer.Children.OfType<V2ResultsPanel>())
            {
                panel.CloseLeaderboard();
                panel.CloseDetails();
            }

            showingOriginalLayout = true;
            updateResultsLayout();
            if (showStatistics && SelectedScore.Value != null)
                StatisticsPanel.Show();
        }

        private void updateResultsLayout()
        {
            if (showingV2Layout)
            {
                VerticalScrollContent.ScrollToStart(false);
                StatisticsPanel.Hide();
                SelectedScore.Value = Score;
            }
            else
            {
                V2LeaderboardVisible.Value = false;
                V2DetailsVisible.Value = false;

                foreach (var panel in v2PanelContainer.Children.OfType<V2ResultsPanel>())
                {
                    panel.CloseLeaderboard();
                    panel.CloseDetails();
                }
            }

            BackButtonVisibility.Value = Arranged == null && !showingV2Layout && !useLegacyResults.Value;
            VerticalScrollContent.FitToViewport = showingV2Layout;
            v2Footer.Alpha = showingV2Layout ? 1 : 0;
            classicFooterBackground.Alpha = showingV2Layout ? 0 : 1;
            buttons.Alpha = showingV2Layout ? 0 : 1;
            bottomPanel.Height = useLegacyResults.Value ? 0 : showingV2Layout ? DrawWidth * V2ResultsFooter.DESIGN_HEIGHT / 1280 : TwoLayerButton.SIZE_EXTENDED.Y;

            ScorePanelList.Alpha = showingV2Layout ? 0 : 1;
            ScorePanelList.HandleInput = !showingV2Layout;
            detachedPanelContainer.Alpha = showingV2Layout ? 0 : 1;
            v2PanelContainer.Alpha = showingV2Layout ? 1 : 0;
            layoutButton.Alpha = v2LayoutEnabled ? 1 : 0;
            backButton.Alpha = v2LayoutEnabled ? 1 : 0;
            layoutButton.Text = showingV2Layout ? ResultsScreenStrings.LeaderboardAndDetails : ResultsScreenStrings.ScoreOverview;

            foreach (var button in buttons.Children.OfType<ReplayDownloadButton>())
                button.Width = v2LayoutEnabled ? 180 : 300;

            foreach (var button in buttons.Children.OfType<RetryButton>())
                button.Width = v2LayoutEnabled ? 180 : 300;

            // The arranged screen draws Modern V2 through its blocks: the panel would only load out of sight.
            if (showingV2Layout && v2PanelContainer.Count == 0 && !v2PanelLoading && Score != null && arrangementStart() == null)
            {
                v2PanelLoading = true;
                LoadComponentAsync(new V2ResultsPanel(Score, shouldFlairForCurrentScore), panel =>
                {
                    v2PanelContainer.Add(panel);
                    v2PanelLoading = false;
                });
            }

            if (hasEntered && this.IsCurrentScreen())
                ApplyToBackground(b => b.BlurAmount.Value = showingV2Layout ? 0 : BACKGROUND_BLUR);
        }

        protected override void Update()
        {
            base.Update();

            if (Arranged != null)
                return;

            if (showingV2Layout)
                bottomPanel.Height = DrawWidth * V2ResultsFooter.DESIGN_HEIGHT / 1280;

            if (ScorePanelList.IsScrolledToStart)
                fetchScores(-1);
            else if (ScorePanelList.IsScrolledToEnd)
                fetchScores(1);
        }

        #region Applause

        private PoolableSkinnableSample? rankApplauseSound;

        public void PlayApplause(ScoreRank rank)
        {
            const double applause_volume = 0.8f;

            if (!this.IsCurrentScreen())
                return;

            // Ritsu: a sample already on screen has to leave it before it is disposed of; one still loading never joins.
            if (rankApplauseSound?.Parent != null)
                RemoveInternal(rankApplauseSound, true);
            else
                rankApplauseSound?.Dispose();

            var applauseSamples = new List<string>();

            if (rank >= ScoreRank.B)
                // when rank is B or higher, play legacy applause sample on legacy skins.
                applauseSamples.Insert(0, @"applause");

            switch (rank)
            {
                default:
                case ScoreRank.D:
                    applauseSamples.Add(@"Results/applause-d");
                    break;

                case ScoreRank.C:
                    applauseSamples.Add(@"Results/applause-c");
                    break;

                case ScoreRank.B:
                    applauseSamples.Add(@"Results/applause-b");
                    break;

                case ScoreRank.A:
                    applauseSamples.Add(@"Results/applause-a");
                    break;

                case ScoreRank.S:
                case ScoreRank.SH:
                case ScoreRank.X:
                case ScoreRank.XH:
                    applauseSamples.Add(@"Results/applause-s");
                    break;
            }

            LoadComponentAsync(rankApplauseSound = new PoolableSkinnableSample(new SampleInfo(applauseSamples.ToArray())), s =>
            {
                if (!this.IsCurrentScreen() || s != rankApplauseSound)
                    return;

                AddInternal(rankApplauseSound);

                rankApplauseSound.VolumeTo(applause_volume);
                rankApplauseSound.Play();
            });
        }

        #endregion

        /// <summary>
        /// Fetches the next page of scores in the given direction.
        /// </summary>
        /// <param name="direction">The direction, or <c>null</c> to fetch any scores.</param>
        private void fetchScores(int? direction)
        {
            Debug.Assert(direction == null || direction == -1 || direction == 1);

            if (!lastFetchTask.IsCompleted)
                return;

            lastFetchTask = Task.Run(async () =>
            {
                ScoreInfo[] scores;

                switch (direction)
                {
                    default:
                        scores = await FetchScores().ConfigureAwait(false);
                        break;

                    case -1:
                    case 1:
                        scores = await FetchNextPage(direction.Value).ConfigureAwait(false);
                        break;
                }

                await addScores(scores).ConfigureAwait(false);
            });
        }

        /// <summary>
        /// Performs a fetch/refresh of scores to be displayed.
        /// </summary>
        protected virtual Task<ScoreInfo[]> FetchScores() => Task.FromResult<ScoreInfo[]>([]);

        /// <summary>
        /// Performs a fetch of the next page of scores. This is invoked every frame.
        /// </summary>
        /// <param name="direction">The fetch direction. -1 to fetch scores greater than the current start of the list, and 1 to fetch scores lower than the current end of the list.</param>
        protected virtual Task<ScoreInfo[]> FetchNextPage(int direction) => Task.FromResult<ScoreInfo[]>([]);

        private Task addScores(ScoreInfo[] scores)
        {
            var tcs = new TaskCompletionSource();

            Schedule(() =>
            {
                if (scores.Length > 0)
                {
                    fetchedScores.AddRange(scores);
                    Arranged?.SetOtherScores(withOwnScore(fetchedScores));
                }

                foreach (var s in scores)
                {
                    var panel = ScorePanelList.AddScore(s);
                    if (detachedPanel != null)
                        panel.Alpha = 0;
                }

                // allow a frame for scroll container to adjust its dimensions with the added scores before fetching again.
                Schedule(tcs.SetResult);

                if (ScorePanelList.IsEmpty)
                {
                    // This can happen if for example a beatmap that is part of a playlist hasn't been played yet.
                    VerticalScrollContent.Add(new MessagePlaceholder(LeaderboardStrings.NoRecordsYet));
                }

                OnScoresAdded(scores);
            });

            return tcs.Task;
        }

        /// <summary>
        /// Invoked after online scores are fetched and added to the list.
        /// </summary>
        /// <param name="scores">The scores that were added.</param>
        protected virtual void OnScoresAdded(ScoreInfo[] scores)
        {
        }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            base.OnEntering(e);
            hasEntered = true;

            ApplyToBackground(b =>
            {
                b.BlurAmount.Value = showingV2Layout ? 0 : BACKGROUND_BLUR;
                b.FadeColour(OsuColour.Gray(0.5f), 250);
            });

            bottomPanel.FadeTo(1, 250);

            popInSample?.Play();

            if (Arranged == null && v2LayoutEnabled && !noticeSeen.Value)
            {
                Scheduler.AddDelayed(() =>
                {
                    if (this.IsCurrentScreen() && showingV2Layout)
                        noticeOverlay?.Show();
                }, 800);
            }
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            if (base.OnExiting(e))
                return true;

            // This is a stop-gap safety against components holding references to gameplay after exiting the gameplay flow.
            // Right now, HitEvents are only used up to the results screen. If this changes in the future we need to remove
            // HitObject references from HitEvent.
            Score?.HitEvents.Clear();

            if (!skipExitTransition)
                this.FadeOut(100);

            rankApplauseSound?.Stop();
            return false;
        }

        public override bool OnBackButton()
        {
            if (Arranged != null)
                return Arranged.HandleBackScroll();

            if (noticeOverlay?.State.Value == Visibility.Visible)
            {
                noticeOverlay.Hide();
                return true;
            }

            // torii: en el modo stable directo no hay vista intermedia a la que "volver" (el
            // chrome stock no se ve nunca): si la vista esta scrolleada en los extras primero
            // vuelve arriba, y despues back sale del screen de una, como stable.
            if (LegacyStableDirectMode)
                return legacyOverlay?.HandleBackScroll() == true;

            if (showingV2Layout && v2PanelContainer.Children.OfType<V2ResultsPanel>().Any(p => p.CloseLeaderboard() || p.CloseDetails()))
                return true;

            if (v2LayoutEnabled && showingOriginalLayout && StatisticsPanel.State.Value != Visibility.Visible)
            {
                showingOriginalLayout = false;
                updateResultsLayout();
                return true;
            }

            if (StatisticsPanel.State.Value == Visibility.Visible)
            {
                StatisticsPanel.Hide();
                return true;
            }

            return false;
        }

        private ScorePanel? detachedPanel;

        private void onStatisticsStateChanged(ValueChangedEvent<Visibility> state)
        {
            if (state.NewValue == Visibility.Visible)
            {
                Debug.Assert(SelectedScore.Value != null);
                // Detach the panel in its original location, and move into the desired location in the local container.
                var expandedPanel = ScorePanelList.GetPanelForScore(SelectedScore.Value);
                var screenSpacePos = expandedPanel.ScreenSpaceDrawQuad.TopLeft;

                // Detach and move into the local container.
                ScorePanelList.Detach(expandedPanel);
                detachedPanelContainer.Add(expandedPanel);

                // Move into its original location in the local container first, then to the final location.
                float origLocation = detachedPanelContainer.ToLocalSpace(screenSpacePos).X;
                expandedPanel.MoveToX(origLocation)
                             .Then()
                             .MoveToX(StatisticsPanel.SIDE_PADDING, 400, Easing.OutElasticQuarter);

                // Hide contracted panels.
                foreach (var contracted in ScorePanelList.GetScorePanels().Where(p => p.State == PanelState.Contracted))
                    contracted.FadeOut(150, Easing.OutQuint);
                ScorePanelList.HandleInput = false;

                // Dim background.
                ApplyToBackground(b => b.FadeColour(OsuColour.Gray(0.4f), 400, Easing.OutQuint));

                detachedPanel = expandedPanel;
            }
            else if (detachedPanel != null)
            {
                var screenSpacePos = detachedPanel.ScreenSpaceDrawQuad.TopLeft;

                // Remove from the local container and re-attach.
                detachedPanelContainer.Remove(detachedPanel, false);
                ScorePanelList.Attach(detachedPanel);

                // Move into its original location in the attached container first, then to the final location.
                float origLocation = detachedPanel.Parent!.ToLocalSpace(screenSpacePos).X;
                detachedPanel.MoveToX(origLocation)
                             .Then()
                             .MoveToX(0, 250, Easing.OutElasticQuarter);

                // Show contracted panels.
                foreach (var contracted in ScorePanelList.GetScorePanels().Where(p => p.State == PanelState.Contracted))
                    contracted.FadeIn(150, Easing.OutQuint);
                ScorePanelList.HandleInput = true;

                // Un-dim background.
                ApplyToBackground(b => b.FadeColour(OsuColour.Gray(0.5f), 250, Easing.OutQuint));

                detachedPanel = null;
            }
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Repeat)
                return false;

            switch (e.Action)
            {
                case GlobalAction.QuickExit:
                    if (this.IsCurrentScreen())
                    {
                        this.Exit();
                        return true;
                    }

                    break;

                case GlobalAction.Select:
                    // torii: en el modo stable directo la vista detallada es la unica vista;
                    // togglearla revelaria el chrome stock escondido.
                    if (Arranged != null || LegacyStableDirectMode)
                        return true;

                    if (showingV2Layout)
                    {
                        foreach (var panel in v2PanelContainer.Children.OfType<V2ResultsPanel>())
                            panel.ToggleDetails();

                        return true;
                    }

                    if (SelectedScore.Value != null)
                        StatisticsPanel.ToggleVisibility();
                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        protected partial class VerticalScrollContainer : OsuScrollContainer
        {
            public bool FitToViewport { get; set; }

            protected override Container<Drawable> Content => content;

            private readonly Container content;

            protected override bool OnScroll(ScrollEvent e) => !e.ControlPressed && !e.AltPressed && !e.ShiftPressed && !e.SuperPressed;

            public VerticalScrollContainer()
            {
                Masking = false;

                base.Content.Add(content = new Container { RelativeSizeAxes = Axes.X });
            }

            protected override void Update()
            {
                base.Update();
                content.Height = FitToViewport ? DrawHeight : Math.Max(screen_height, DrawHeight);
            }
        }
    }
}
