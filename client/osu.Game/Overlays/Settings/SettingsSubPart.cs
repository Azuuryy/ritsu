// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;

namespace osu.Game.Overlays.Settings
{
    /// <summary>
    /// A part of a subsection, under a heading smaller than the subsection's: section, subsection, part, settings.
    /// </summary>
    public abstract partial class SettingsSubPart : SettingsSubsection
    {
        private Drawable header = null!;

        protected override Drawable CreateHeader() => header = new OsuSpriteText
        {
            Text = Header.ToUpper(),
            Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold),
            Margin = new MarginPadding { Top = 10, Horizontal = 5 },
            Padding = SettingsPanel.CONTENT_PADDING,
        };

        // The base class builds the heading before this class resolves anything, so the colour comes afterwards.
        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider) => header.Colour = colourProvider.Light1;
    }
}
