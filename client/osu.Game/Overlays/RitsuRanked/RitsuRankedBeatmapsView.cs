// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Offline.Ranked;
using osuTK;

namespace osu.Game.Overlays.RitsuRanked
{
    /// <summary>
    /// Beatmaps with Ranked scores in the selected mode, and the signed-in player's place on each.
    /// </summary>
    internal partial class RitsuRankedBeatmapsView : FillFlowContainer
    {
        private readonly IReadOnlyList<RitsuRankedBeatmap> rankedBeatmaps;

        [Resolved(canBeNull: true)]
        private BeatmapManager? beatmaps { get; set; }

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        [Resolved(canBeNull: true)]
        private OsuConfigManager? config { get; set; }

        public RitsuRankedBeatmapsView(IReadOnlyList<RitsuRankedBeatmap> rankedBeatmaps)
        {
            this.rankedBeatmaps = rankedBeatmaps;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Direction = FillDirection.Vertical;
            Spacing = new Vector2(0, 4);
            Padding = new MarginPadding { Horizontal = WaveOverlayContainer.HORIZONTAL_PADDING, Vertical = 20 };
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider)
        {
            Add(new OsuSpriteText
            {
                Text = "Beatmaps with ranked scores, and your place on each. Click one you have to open it in Song Select.",
                Font = OsuFont.GetFont(size: 13),
                Colour = colourProvider.Content2,
                Margin = new MarginPadding { Bottom = 8 },
            });

            if (rankedBeatmaps.Count == 0)
            {
                Add(new RitsuRankedMessage("No ranked scores in this mode yet."));
                return;
            }

            foreach (var ranked in rankedBeatmaps)
            {
                var beatmap = RitsuRankedBeatmapLookup.Find(beatmaps, ranked.Beatmap);

                Add(new RitsuRankedRow(
                    new[]
                    {
                        new Dimension(),
                        new Dimension(GridSizeMode.Absolute, 110),
                        new Dimension(GridSizeMode.Absolute, 140),
                        new Dimension(GridSizeMode.Absolute, 70),
                    },
                    new Drawable[]
                    {
                        RitsuRankedRow.Text(RitsuRankedBeatmapLookup.Title(beatmap), dim: beatmap == null),
                        RitsuRankedRow.Text(ranked.Players == 1 ? "1 player" : $"{ranked.Players:N0} players", dim: true, anchor: Anchor.CentreRight),
                        ranked.LastPlayedAt is { } lastPlayed
                            ? new DrawableDate(lastPlayed, 13, false) { Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight }
                            : RitsuRankedRow.Text("â€”", dim: true, anchor: Anchor.CentreRight),
                        RitsuRankedRow.Text(ranked.MyPosition is int position ? $"#{position}" : "â€”", anchor: Anchor.CentreRight),
                    },
                    beatmap == null ? null : () => RitsuRankedBeatmapLookup.Present(game, config, beatmap)));
            }
        }
    }
}
