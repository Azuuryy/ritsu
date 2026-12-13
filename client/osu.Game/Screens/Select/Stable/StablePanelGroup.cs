// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Diagnostics;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.Stable
{
    public partial class StablePanelGroup : StableCarouselPanel
    {
        private OsuSpriteText title = null!;
        private OsuSpriteText count = null!;

        protected override Drawable CreateContent() => new FillFlowContainer
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            X = 30,
            AutoSizeAxes = Axes.Both,
            Spacing = new Vector2(12, 0),
            Children = new Drawable[]
            {
                title = Text(24, 0, 0, true),
                count = Text(18, 0, 0),
            }
        };

        protected override Color4 RestingColour => GROUP;

        protected override bool IsOpen => Expanded.Value;

        protected override void PrepareForUse()
        {
            Debug.Assert(Item != null);

            title.Text = ((GroupDefinition)Item.Model).Title;
            count.Text = Item.NestedItemCount.ToString("N0");

            base.PrepareForUse();
        }
    }
}
