// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Overlays.Settings.Sections.Torii;
using osu.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Localisation;
using osu.Game.Overlays.Settings.Sections.Online;

namespace osu.Game.Overlays.Settings.Sections
{
    public partial class OnlineSection : SettingsSection
    {
        public override LocalisableString Header => OnlineSettingsStrings.OnlineSectionHeader;

        public override Drawable CreateIcon() => new SpriteIcon
        {
            Icon = OsuIcon.Online
        };

        public OnlineSection()
        {
            Children = new Drawable[]
            {
                new ContentDownloadSettings(),
                new AlertsAndPrivacySettings(),
            };

            if (RuntimeInfo.IsDesktop)
                Add(new IntegrationSettings());

            // Server features: this whole tab is left out of the offline build.
            Add(new ToriiAuraSettings());
            Add(new ToriiServerSettings());
            Add(new ToriiBriefingSettings());
        }
    }
}
