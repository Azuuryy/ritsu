// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Graphics;

namespace osu.Game.Overlays.Settings
{
    /// <summary>
    /// The actions of a section that delete something, kept apart from the everyday ones at its end.
    /// </summary>
    public abstract partial class DangerZoneSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => @"Danger zone";

        private Drawable header = null!;

        // The base class builds the heading before this class resolves anything, so the colour comes afterwards.
        protected override Drawable CreateHeader() => header = base.CreateHeader();

        [BackgroundDependencyLoader]
        private void load(OsuColour colours) => header.Colour = colours.Red1;
    }
}
