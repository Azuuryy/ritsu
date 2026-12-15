// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;

namespace osu.Game.Overlays.Settings
{
    /// <summary>
    /// The heading of a group of sections in the settings sidebar. Hidden while the sidebar is contracted.
    /// </summary>
    public partial class SidebarGroupLabel : CompositeDrawable
    {
        public readonly LocalisableString Text;

        private readonly IBindable<bool> expanded;

        public SidebarGroupLabel(LocalisableString text, IBindable<bool> expanded)
        {
            Text = text;
            this.expanded = expanded.GetBoundCopy();

            RelativeSizeAxes = Axes.X;
            Height = 28;
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider)
        {
            InternalChild = new OsuSpriteText
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                X = 20,
                Y = -2,
                Text = Text.ToUpper(),
                Font = OsuFont.Default.With(size: 11, weight: FontWeight.Bold),
                Colour = colourProvider.Foreground1,
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            expanded.BindValueChanged(e => this.FadeTo(e.NewValue ? 1 : 0, 200), true);
        }
    }
}
