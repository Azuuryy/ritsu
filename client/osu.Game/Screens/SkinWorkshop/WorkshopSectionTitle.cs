// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: a section title in the Skin Workshop settings panel: a thin separator and a small caption, with room above it.
    /// </summary>
    public partial class WorkshopSectionTitle : CompositeDrawable
    {
        public readonly string Text;

        public WorkshopSectionTitle(string text)
        {
            Text = text;
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChild = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new osuTK.Vector2(0, 8),
                Margin = new MarginPadding { Top = 10 },
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 1,
                        Colour = RitsuCollectionStyle.Control,
                    },
                    new OsuSpriteText
                    {
                        Margin = new MarginPadding { Left = 10 },
                        Text = Text,
                        Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                        Colour = RitsuCollectionStyle.SecondaryText,
                    },
                },
            };
        }
    }
}
