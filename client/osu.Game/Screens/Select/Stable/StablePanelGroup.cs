// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Diagnostics;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Graphics.Sprites;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.Stable
{
    public partial class StablePanelGroup : StableCarouselPanel
    {
        private OsuSpriteText title = null!;

        protected override Drawable CreateContent() => new Container
        {
            RelativeSizeAxes = Axes.Both,
            // As stable: the group's name and how many maps it holds, in one large line a little above the middle.
            Child = title = Text(36, 25, HEIGHT / 2 - 3),
        };

        protected override Color4 RestingColour => Expanded.Value ? OPEN_GROUP : GROUP;

        protected override bool IsOpen => Expanded.Value;

        protected override bool HasActiveText => Expanded.Value || Selected.Value;

        protected override void PrepareForUse()
        {
            Debug.Assert(Item != null);

            int maps = Item.NestedItemCount;
            title.Text = LocalisableString.Interpolate($"{((GroupDefinition)Item.Model).Title} ({maps:N0} {(maps == 1 ? "map" : "maps")})");

            base.PrepareForUse();
        }
    }
}
