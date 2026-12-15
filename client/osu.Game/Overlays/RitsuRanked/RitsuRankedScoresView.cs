// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Offline.Ranked;
using osu.Game.Scoring;
using osu.Game.Utils;
using osuTK;

namespace osu.Game.Overlays.RitsuRanked
{
    /// <summary>
    /// A player's best Ranked scores, and for the signed-in player, what they sent recently.
    /// </summary>
    internal partial class RitsuRankedScoresView : FillFlowContainer
    {
        private readonly string title;
        private readonly IReadOnlyList<RitsuRankedBest> best;
        private readonly IReadOnlyList<RitsuRankedSubmission>? recent;

        [Resolved(canBeNull: true)]
        private BeatmapManager? beatmaps { get; set; }

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        [Resolved(canBeNull: true)]
        private OsuConfigManager? config { get; set; }

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public RitsuRankedScoresView(string title, IReadOnlyList<RitsuRankedBest> best, IReadOnlyList<RitsuRankedSubmission>? recent)
        {
            this.title = title;
            this.best = best;
            this.recent = recent;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Direction = FillDirection.Vertical;
            Spacing = new Vector2(0, 12);
            Padding = new MarginPadding { Horizontal = WaveOverlayContainer.HORIZONTAL_PADDING, Vertical = 20 };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Add(new OsuSpriteText { Text = title, Font = OsuFont.GetFont(size: 20, weight: FontWeight.SemiBold) });

            var bestColumn = column("Best scores", "one per difficulty and mods",
                best.Count == 0 ? "No ranked scores in this mode yet." : null,
                best.Select(bestRow));

            if (recent == null)
            {
                Add(bestColumn);
                return;
            }

            Add(new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.Absolute, 24), new Dimension() },
                Content = new[]
                {
                    new[]
                    {
                        bestColumn,
                        Empty(),
                        column("Recent submissions", null,
                            recent.Count == 0 ? "Nothing sent yet." : null,
                            recent.Select(recentRow)),
                    },
                },
            });
        }

        private Drawable column(string heading, string? caption, string? empty, IEnumerable<Drawable> rows)
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
            };

            flow.Add(new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Margin = new MarginPadding { Bottom = 4 },
                Children = new Drawable[]
                {
                    new OsuSpriteText { Text = heading, Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold) },
                    new DimText(caption ?? string.Empty) { Anchor = Anchor.BottomLeft, Origin = Anchor.BottomLeft },
                },
            });

            if (empty != null)
                flow.Add(new DimText(empty) { Margin = new MarginPadding { Vertical = 10 } });

            flow.AddRange(rows);
            return flow;
        }

        private Drawable bestRow(RitsuRankedBest score)
        {
            var beatmap = RitsuRankedBeatmapLookup.Find(beatmaps, score.Beatmap);

            return new RitsuRankedRow(
                new[]
                {
                    new Dimension(GridSizeMode.Absolute, 36),
                    new Dimension(),
                    new Dimension(GridSizeMode.Absolute, 70),
                    new Dimension(GridSizeMode.Absolute, 70),
                    new Dimension(GridSizeMode.Absolute, 100),
                    new Dimension(GridSizeMode.Absolute, 50),
                },
                new Drawable[]
                {
                    rank(score.Score.Rank),
                    RitsuRankedRow.Text(RitsuRankedBeatmapLookup.Title(beatmap)),
                    RitsuRankedRow.Text(mods(score.Score.Mods.Select(m => m.Acronym)), dim: true),
                    RitsuRankedRow.Text(score.Score.Accuracy.FormatAccuracy(), anchor: Anchor.CentreRight),
                    RitsuRankedRow.Text($"{score.Score.TotalScore:N0}", anchor: Anchor.CentreRight),
                    RitsuRankedRow.Text($"#{score.Position}", dim: true, anchor: Anchor.CentreRight),
                },
                beatmap == null ? null : () => RitsuRankedBeatmapLookup.Present(game, config, beatmap));
        }

        private Drawable recentRow(RitsuRankedSubmission submission)
        {
            var beatmap = RitsuRankedBeatmapLookup.Find(beatmaps, submission.Beatmap);
            Enum.TryParse(submission.Rank, true, out ScoreRank scoreRank);

            return new RitsuRankedRow(
                new[]
                {
                    new Dimension(GridSizeMode.Absolute, 36),
                    new Dimension(),
                    new Dimension(GridSizeMode.Absolute, 60),
                    new Dimension(GridSizeMode.Absolute, 100),
                    new Dimension(GridSizeMode.Absolute, 70),
                    new Dimension(GridSizeMode.Absolute, 90),
                },
                new Drawable[]
                {
                    rank(scoreRank),
                    RitsuRankedRow.Text(RitsuRankedBeatmapLookup.Title(beatmap)),
                    RitsuRankedRow.Text(mods(submission.Mods), dim: true),
                    RitsuRankedRow.Text($"{submission.TotalScore:N0}", anchor: Anchor.CentreRight),
                    submission.NewBest
                        ? new OsuSpriteText
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            Text = "new best",
                            Colour = colours.Lime1,
                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                        }
                        : Empty(),
                    new DrawableDate(submission.SubmittedAt, 13, false)
                    {
                        Anchor = Anchor.CentreRight,
                        Origin = Anchor.CentreRight,
                    },
                },
                beatmap == null ? null : () => RitsuRankedBeatmapLookup.Present(game, config, beatmap));
        }

        private static LocalisableString mods(IEnumerable<string> acronyms)
        {
            string joined = string.Join(" ", acronyms.Where(a => !string.IsNullOrEmpty(a)));
            return joined.Length == 0 ? "NM" : joined;
        }

        private static Drawable rank(ScoreRank rank) => new OsuSpriteText
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Text = rank.GetDescription(),
            Colour = OsuColour.ForRank(rank),
            Font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold),
        };

        private partial class DimText : OsuSpriteText
        {
            public DimText(string text)
            {
                Text = text;
                Font = OsuFont.GetFont(size: 12);
            }

            [BackgroundDependencyLoader]
            private void load(OverlayColourProvider colourProvider) => Colour = colourProvider.Content2;
        }
    }
}
