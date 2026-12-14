// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Resources.Localisation.Web;
using osu.Game.Scoring;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.Ranking.Contracted;
using osu.Game.Screens.Ranking.Expanded;
using osu.Game.Screens.Ranking.Expanded.Statistics;
using osu.Game.Screens.Ranking.Statistics;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.Ranking.Arranged
{
    internal static class LazerResultsBlocks
    {
        internal static readonly IReadOnlyList<(string ID, RectangleF Bounds)> Places = new (string, RectangleF)[]
        {
            (RitsuResultsBlocks.TITLE, new RectangleF(40, 35, 550, 108)),
            (RitsuResultsBlocks.SCORE, new RectangleF(40, 158, 550, 265)),
            (RitsuResultsBlocks.RANK, new RectangleF(620, 101, 304, 304)),
            (RitsuResultsBlocks.GRAPH, new RectangleF(944, 35, 382, 355)),
            (RitsuResultsBlocks.MODS, new RectangleF(604, 53, 320, 42)),
            (RitsuResultsBlocks.OTHER_SCORES, new RectangleF(620, 415, 706, 248)),
            (RitsuResultsBlocks.BUTTONS, new RectangleF(300, 687, 1026, 52)),
            (RitsuResultsBlocks.BACK, new RectangleF(40, 687, 240, 52)),
        };

        internal static readonly IReadOnlyList<string> ScoreDependent = new[]
        {
            RitsuResultsBlocks.TITLE, RitsuResultsBlocks.SCORE, RitsuResultsBlocks.RANK, RitsuResultsBlocks.GRAPH, RitsuResultsBlocks.MODS,
        };

        internal static Drawable CreateForScore(string id, ScoreInfo score, IBeatmap? previewBeatmap) => id switch
        {
            RitsuResultsBlocks.TITLE => createTitle(score),
            RitsuResultsBlocks.SCORE => surface(new InstantScoreContent(score), 12),
            RitsuResultsBlocks.RANK => surface(ExpandedPanelMiddleContent.CreateAccuracyCircle(score, withFlair: false), 23),
            RitsuResultsBlocks.GRAPH => createGraph(score, previewBeatmap),
            // A score without mods leaves no empty panel.
            RitsuResultsBlocks.MODS when score.Mods.Length == 0 => Empty(),
            RitsuResultsBlocks.MODS => surface(new ModDisplay
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                ExpansionMode = ExpansionMode.AlwaysExpanded,
                Scale = new Vector2(0.65f),
                Current = { Value = score.Mods },
            }, 12),
            _ => throw new ArgumentOutOfRangeException(nameof(id)),
        };

        private static Drawable Empty() => new Container { RelativeSizeAxes = Axes.Both };

        private static Drawable createTitle(ScoreInfo score)
        {
            var beatmap = score.BeatmapInfo!;
            var metadata = beatmap.BeatmapSet?.Metadata ?? beatmap.Metadata;
            return surface(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 3),
                Children = new Drawable[]
                {
                    titleLine(new RomanisableString(metadata.TitleUnicode, metadata.Title), 26, FontWeight.SemiBold),
                    titleLine(beatmap.DifficultyName, 19, FontWeight.SemiBold),
                    titleLine(score.User.Username, 17, FontWeight.Regular),
                },
            }, 12);
        }

        private static Drawable titleLine(LocalisableString text, float size, FontWeight weight) => new TruncatingSpriteText
        {
            RelativeSizeAxes = Axes.X,
            Text = text,
            Font = OsuFont.Torus.With(size: size, weight: weight),
        };

        private static Drawable createGraph(ScoreInfo score, IBeatmap? previewBeatmap)
        {
            Drawable graphs = previewBeatmap == null
                ? new EmbeddedStatistics
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Score = { Value = score.HitEvents.Count == 0 ? null : score },
                    State = { Value = Visibility.Visible },
                }
                : new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    ChildrenEnumerable = score.Ruleset.CreateInstance().CreateStatisticsForScore(score, previewBeatmap)
                                              .Where(item => item.RequiresHitEvents)
                                              .Select(item => new StatisticItemContainer(item) { Width = 1 }),
                };

            return surface(new BasicScrollContainer { RelativeSizeAxes = Axes.Both, Child = graphs });
        }

        internal static Drawable CreateBack(Action? back) => surface(new ScreenBackButton
        {
            RelativeSizeAxes = Axes.Y,
            Height = 1,
            Action = back,
        });

        internal static Drawable CreateButtons(IEnumerable<Drawable> buttons) => surface(new FillFlowContainer
        {
            RelativeSizeAxes = Axes.Both,
            Direction = FillDirection.Horizontal,
            Spacing = new Vector2(10, 0),
            ChildrenEnumerable = buttons,
        });

        internal static Drawable CreateOtherScores(IReadOnlyList<ScoreInfo> scores, Action<ScoreInfo> select) => surface(new BasicScrollContainer(Direction.Horizontal)
        {
            RelativeSizeAxes = Axes.Both,
            Child = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.Y,
                AutoSizeAxes = Axes.X,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(10, 0),
                ChildrenEnumerable = scores.Select(score => new Container
                {
                    Size = new Vector2(ScorePanel.CONTRACTED_WIDTH, ScorePanel.CONTRACTED_HEIGHT),
                    Scale = new Vector2(0.59f),
                    Children = new Drawable[]
                    {
                        new ContractedPanelMiddleContent(score),
                        new ClickableContainer { RelativeSizeAxes = Axes.Both, Action = () => select(score) },
                    },
                }),
            },
        }, 8);

        private static Drawable surface(Drawable content, float padding = 0) => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Masking = true,
            CornerRadius = 12,
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.FromHex("#262432") },
                new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding(padding), Child = content },
            },
        };

        private partial class EmbeddedStatistics : StatisticsPanel
        {
            public EmbeddedStatistics()
                : base(embedded: true)
            {
            }

            protected override IEnumerable<StatisticItem> CreateStatisticItems(ScoreInfo newScore, IBeatmap playableBeatmap)
                => newScore.Ruleset.CreateInstance().CreateStatisticsForScore(newScore, playableBeatmap);

            protected override void PopIn() => Alpha = 1;

            protected override void PopOut() => Alpha = 0;
        }

        private partial class InstantScoreContent : CompositeDrawable
        {
            private readonly ScoreInfo score;
            private readonly List<StatisticDisplay> statistics = new List<StatisticDisplay>();

            public InstantScoreContent(ScoreInfo score)
            {
                this.score = score;
                RelativeSizeAxes = Axes.Both;
            }

            [BackgroundDependencyLoader]
            private void load(ScoreManager scores)
            {
                var counter = ExpandedPanelMiddleContent.CreateTotalScoreCounter(instant: true);
                counter.Current = scores.GetBindableTotalScore(score);

                InternalChild = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 8),
                    Children = new[]
                    {
                        counter,
                        ExpandedPanelMiddleContent.CreateStatistics(score, statistics, new InstantPerformance(score)),
                    },
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                ScheduleAfterChildren(() =>
                {
                    foreach (var statistic in statistics)
                    {
                        statistic.Appear();
                        statistic.FinishTransforms(true);
                    }
                });
            }
        }

        private partial class InstantPerformance : StatisticDisplay
        {
            private readonly ScoreInfo score;
            private OsuSpriteText text = null!;

            public InstantPerformance(ScoreInfo score)
                : base(BeatmapsetsStrings.ShowScoreboardHeaderspp)
            {
                this.score = score;
            }

            protected override Drawable CreateContent() => text = new OsuSpriteText
            {
                Font = OsuFont.Numeric.With(size: 24),
                Text = score.PP?.ToString("0") ?? "–",
            };

            [BackgroundDependencyLoader]
            private void load(BeatmapDifficultyCache difficultyCache, CancellationToken? cancellationToken)
            {
                if (score.PP.HasValue)
                    return;

                _ = computePerformance(difficultyCache, cancellationToken ?? CancellationToken.None);
            }

            private async Task computePerformance(BeatmapDifficultyCache difficultyCache, CancellationToken cancellationToken)
            {
                try
                {
                    var difficulty = await difficultyCache.GetDifficultyAsync(score.BeatmapInfo!, score.Ruleset, score.Mods, cancellationToken).ConfigureAwait(false);
                    var calculator = score.Ruleset.CreateInstance().CreatePerformanceCalculator();

                    if (difficulty?.DifficultyAttributes == null || calculator == null)
                        return;

                    double pp = (await calculator.CalculateAsync(score, difficulty.Value.DifficultyAttributes, cancellationToken).ConfigureAwait(false)).Total;
                    if (double.IsFinite(pp))
                        Schedule(() => text.Text = ToriiPausePenalty.Apply(pp, score.Pauses?.Count ?? 0).ToString("0"));
                }
                catch (OperationCanceledException)
                {
                }
            }
        }
    }
}
