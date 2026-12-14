// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.Ranking.Expanded.Accuracy;
using osu.Game.Screens.Ranking.Expanded.Statistics;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.Ranking.Expanded
{
    /// <summary>
    /// The content that appears in the middle section of the <see cref="ScorePanel"/>.
    /// </summary>
    public partial class ExpandedPanelMiddleContent : CompositeDrawable
    {
        private const float padding = 10;

        private readonly ScoreInfo score;
        private readonly bool withFlair;
        private readonly Drawable? simulationHeadline;
        private readonly Drawable? simulationStatistics;
        private readonly Bindable<ScoreInfo>? simulationScore;
        private readonly Bindable<StarDifficulty>? simulationDifficulty;

        private readonly List<StatisticDisplay> statisticDisplays = new List<StatisticDisplay>();
        private readonly Dictionary<RitsuResultsComponent, Drawable> components = new Dictionary<RitsuResultsComponent, Drawable>();
        private FillFlowContainer componentLayout = null!;

        internal IReadOnlyDictionary<RitsuResultsComponent, Drawable> Components => components;

        internal void SetComponentOrder(IEnumerable<RitsuResultsComponent>? order)
        {
            var completed = RitsuResultsLayout.CompleteOrder(order);
            for (int i = 0; i < completed.Length; i++)
                componentLayout.SetLayoutPosition(components[completed[i]], i);
        }

        private RollingCounter<long> scoreCounter = null!;

        [Resolved]
        private ScoreManager scoreManager { get; set; } = null!;

        /// <summary>
        /// Creates a new <see cref="ExpandedPanelMiddleContent"/>.
        /// </summary>
        /// <param name="score">The score to display.</param>
        /// <param name="withFlair">Whether to add flair for a new score being set.</param>
        public ExpandedPanelMiddleContent(ScoreInfo score, bool withFlair = false)
        {
            this.score = score;
            this.withFlair = withFlair;

            RelativeSizeAxes = Axes.Both;
            Masking = true;

            Padding = new MarginPadding(padding);
        }

        internal ExpandedPanelMiddleContent(ScoreInfo score, Drawable headline, Drawable statistics, Bindable<ScoreInfo> preview,
                                            Bindable<StarDifficulty> difficulty)
            : this(score)
        {
            simulationHeadline = headline;
            simulationStatistics = statistics;
            simulationScore = preview;
            simulationDifficulty = difficulty;
        }

        [BackgroundDependencyLoader]
        private void load(RealmAccess realmAccess, BeatmapDifficultyCache beatmapDifficultyCache, RitsuInterfaceLayoutSet? interfaceLayouts)
        {
            var beatmap = score.BeatmapInfo!;
            var metadata = beatmap.BeatmapSet?.Metadata ?? beatmap.Metadata;
            string creator = metadata.Author.Username;

            StarDifficulty starDifficulty = new StarDifficulty(beatmap.StarRating, 0);

            // In some cases, the beatmap ferried through ScoreInfo actually represents an online beatmap.
            // If it isn't, we may be able to compute a more accurate difficulty from the ruleset and mods.
            if (simulationDifficulty == null && realmAccess.Run(r => r.Find<BeatmapInfo>(score.BeatmapInfo!.ID)) != null)
                starDifficulty = beatmapDifficultyCache.GetDifficultyAsync(score.BeatmapInfo!, score.Ruleset, score.Mods).GetResultSafely() ?? starDifficulty;

            var circleHolder = new Container
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Margin = new MarginPadding { Top = 40 },
                RelativeSizeAxes = Axes.X,
                Height = 230,
            };
            var stars = new StarRatingDisplay(starDifficulty) { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft };
            var mods = new ModDisplay
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                ExpansionMode = ExpansionMode.AlwaysExpanded,
                Scale = new Vector2(0.5f),
            };
            void showScore(ScoreInfo displayed)
            {
                circleHolder.Child = CreateAccuracyCircle(displayed, withFlair);
                mods.Current.Value = displayed.Mods;
            }

            if (simulationScore != null)
            {
                simulationScore.BindValueChanged(change => showScore(change.NewValue), true);
                stars.Current.BindTo(simulationDifficulty!);
            }
            else
                showScore(score);

            components.Add(RitsuResultsComponent.Beatmap, new ClickableMetadata(beatmap.OnlineID, metadata));
            components.Add(RitsuResultsComponent.Accuracy, circleHolder);
            components.Add(RitsuResultsComponent.Score, simulationHeadline ?? (scoreCounter = CreateTotalScoreCounter(playSamples: !withFlair)));
            if (scoreCounter != null)
            {
                scoreCounter.Alpha = 0;
                scoreCounter.AlwaysPresent = true;
            }

            components.Add(RitsuResultsComponent.Difficulty, new FillFlowContainer
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Children = new Drawable[]
                {
                    new FillFlowContainer
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        AutoSizeAxes = Axes.Both,
                        Spacing = new Vector2(5, 0),
                        Children = new Drawable[]
                        {
                            stars,
                            new DifficultyIcon(beatmap, score.Ruleset)
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(20),
                                TooltipType = DifficultyIconTooltipType.Extended,
                            },
                            mods
                        }
                    },
                    new TruncatingSpriteText
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Text = beatmap.DifficultyName,
                        Font = OsuFont.Torus.With(size: 16, weight: FontWeight.SemiBold),
                        MaxWidth = ScorePanel.EXPANDED_WIDTH - padding * 2,
                    },
                    new OsuTextFlowContainer(s => s.Font = OsuFont.Torus.With(size: 12))
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                    }.With(t =>
                    {
                        if (!string.IsNullOrEmpty(creator))
                        {
                            t.AddText("mapped by ");
                            t.AddText(creator, s => s.Font = s.Font.With(weight: FontWeight.SemiBold));
                        }
                    })
                }
            });
            var statistics = simulationStatistics ?? CreateStatistics(score, statisticDisplays);
            statistics.Margin = new MarginPadding { Top = 20 };
            components.Add(RitsuResultsComponent.Statistics, statistics);

            AddInternal(componentLayout = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                ChildrenEnumerable = components.Values,
            });
            SetComponentOrder(interfaceLayouts?.SongSelect.Store.Sets.Active.DefaultResultsOrder);

            if (simulationScore == null && score.Date != default)
                AddInternal(new PlayedOnText(score.Date, true));
        }

        internal static AccuracyCircle CreateAccuracyCircle(ScoreInfo score, bool withFlair) => new AccuracyCircle(score, withFlair)
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both,
            FillMode = FillMode.Fit,
        };

        internal static TotalScoreCounter CreateTotalScoreCounter(bool playSamples = false, bool instant = false)
        {
            TotalScoreCounter counter = instant ? new ImmediateTotalScoreCounter() : new TotalScoreCounter(playSamples);
            counter.Margin = new MarginPadding { Bottom = 5 };
            return counter;
        }

        private partial class ImmediateTotalScoreCounter : TotalScoreCounter
        {
            protected override double RollingDuration => 0;
        }

        internal static Drawable CreateStatistics(ScoreInfo score, List<StatisticDisplay> statisticDisplays, StatisticDisplay? performance = null)
        {
            var topStatistics = new StatisticDisplay[]
            {
                new AccuracyStatistic(score.Accuracy),
                new ComboStatistic(score.MaxCombo, score.GetMaximumAchievableCombo()),
                performance ?? new PerformanceStatistic(score),
            };
            var bottomStatistics = score.GetStatisticsForDisplay().Select(result => new HitResultStatistic(result)).ToArray();
            statisticDisplays.AddRange(topStatistics);
            statisticDisplays.AddRange(bottomStatistics);

            return new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 5),
                Children = new Drawable[]
                {
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Content = new[] { topStatistics },
                        RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) }
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Content = new[] { bottomStatistics.Where(s => s.Result <= HitResult.Perfect).ToArray() },
                        RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) }
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Content = new[] { bottomStatistics.Where(s => s.Result > HitResult.Perfect).ToArray() },
                        RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) }
                    }
                }
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (simulationScore != null)
                return;

            // Score counter value setting must be scheduled so it isn't transferred instantaneously
            ScheduleAfterChildren(() =>
            {
                using (BeginDelayedSequence(AccuracyCircle.ACCURACY_TRANSFORM_DELAY))
                {
                    scoreCounter.FadeIn();
                    scoreCounter.Current = scoreManager.GetBindableTotalScore(score);

                    double delay = 0;

                    foreach (var stat in statisticDisplays)
                    {
                        using (BeginDelayedSequence(delay))
                            stat.Appear();

                        delay += 200;
                    }
                }

                if (!withFlair)
                    FinishTransforms(true);
            });
        }

        internal partial class ClickableMetadata : OsuHoverContainer
        {
            [Resolved]
            private OsuGame? game { get; set; }

            public ClickableMetadata(int beatmapId, IBeatmapMetadataInfo metadata)
            {
                AutoSizeAxes = Axes.Both;

                Anchor = Anchor.TopCentre;
                Origin = Anchor.TopCentre;

                Child = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Children = new Drawable[]
                    {
                        new TruncatingSpriteText
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Text = new RomanisableString(metadata.TitleUnicode, metadata.Title),
                            Font = OsuFont.Torus.With(size: 20, weight: FontWeight.SemiBold),
                            MaxWidth = ScorePanel.EXPANDED_WIDTH - padding * 2,
                        },
                        new TruncatingSpriteText
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Text = new RomanisableString(metadata.ArtistUnicode, metadata.Artist),
                            Font = OsuFont.Torus.With(size: 14, weight: FontWeight.SemiBold),
                            MaxWidth = ScorePanel.EXPANDED_WIDTH - padding * 2,
                        }
                    }
                };

                if (beatmapId > 0)
                    Action = () => game?.ShowBeatmap(beatmapId);
            }
        }
    }
}
