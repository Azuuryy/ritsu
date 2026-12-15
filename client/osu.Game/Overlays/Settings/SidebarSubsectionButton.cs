// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;

namespace osu.Game.Overlays.Settings
{
    /// <summary>
    /// A subsection of the current section, listed under it in the settings sidebar.
    /// </summary>
    public partial class SidebarSubsectionButton : SidebarButton
    {
        public readonly LocalisableString Title;

        private OsuSpriteText text = null!;

        public SidebarSubsectionButton(LocalisableString title)
        {
            Title = title;

            RelativeSizeAxes = Axes.X;
            Height = 24;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Add(text = new OsuSpriteText
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                X = 50,
                Text = Title,
                Font = OsuFont.Default.With(size: 12),
            });
        }

        protected override void UpdateState()
        {
            base.UpdateState();
            text.Colour = IsHovered ? ColourProvider.Content1 : ColourProvider.Light3;
        }
    }
}
