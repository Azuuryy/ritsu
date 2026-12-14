// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the Skin Workshop's sounds as grids, like the editor's sample settings: hit sounds by bank and sample, then slider and other
    /// sounds. Each cell is a <see cref="WorkshopFileRow"/> in its cell form.
    /// </summary>
    public partial class WorkshopSoundGrid : FillFlowContainer
    {
        private const float label_width = 48;
        private const float cell_spacing = 4;

        private static readonly string[] banks = { "normal", "soft", "drum" };

        public WorkshopSoundGrid(IReadOnlyDictionary<string, WorkshopFileRow> cells)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Direction = FillDirection.Vertical;
            Spacing = new osuTK.Vector2(0, 4);

            Add(new WorkshopSectionTitle("Hit sounds"));
            Add(grid(cells, new[] { "hitnormal", "hitwhistle", "hitfinish", "hitclap" }, new[] { "normal", "whistle", "finish", "clap" }, banks,
                (bank, sample) => $"{bank}-{sample}"));

            Add(new WorkshopSectionTitle("Slider"));
            Add(grid(cells, new[] { "slidertick", "sliderslide" }, new[] { "tick", "slide" }, banks, (bank, sample) => $"{bank}-{sample}"));

            Add(new WorkshopSectionTitle("Other"));
            Add(grid(cells, new[] { "spinnerspin", "spinnerbonus", "combobreak" }, new[] { "spin", "bonus", "combo break" }, new[] { string.Empty },
                (_, sample) => sample));
        }

        private static Drawable grid(IReadOnlyDictionary<string, WorkshopFileRow> cells, string[] samples, string[] titles, string[] rows,
                                     System.Func<string, string, string> keyOf)
        {
            Drawable header(string text, Anchor anchor) => new OsuSpriteText
            {
                Anchor = anchor,
                Origin = anchor,
                Text = text,
                Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                Colour = RitsuCollectionStyle.SecondaryText,
            };

            var content = new List<Drawable[]>
            {
                new[] { Empty() }.Concat(titles.Select(title => header(title, Anchor.BottomCentre))).ToArray(),
            };

            foreach (string row in rows)
            {
                content.Add(new[] { header(row, Anchor.CentreLeft) }
                            .Concat(samples.Select(sample => cells.TryGetValue(keyOf(row, sample), out var cell)
                                ? new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding(cell_spacing / 2), Child = cell }
                                : Empty()))
                            .ToArray());
            }

            return new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 10 },
                ColumnDimensions = new[] { new Dimension(GridSizeMode.Absolute, label_width) }
                                   .Concat(samples.Select(_ => new Dimension())).ToArray(),
                RowDimensions = new[] { new Dimension(GridSizeMode.Absolute, 20) }
                                .Concat(rows.Select(_ => new Dimension(GridSizeMode.Absolute, 44 + cell_spacing))).ToArray(),
                Content = content.ToArray(),
            };
        }
    }
}
