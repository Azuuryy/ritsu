// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Framework.Localisation;

namespace osu.Game.Overlays.Settings.Sections.Appearance
{
    /// <summary>
    /// The skin in use and its options, under one heading.
    /// </summary>
    public partial class SkinPartsSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Skin";

        public SkinPartsSettings()
        {
            Children = new Drawable[]
            {
                new CurrentSkinSettings(),
                new SkinOptionsSettings(),
            };
        }
    }
}
