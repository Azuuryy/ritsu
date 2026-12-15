// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Overlays.Settings.Sections.Twitch;

namespace osu.Game.Overlays.Settings.Sections
{
    /// <summary>
    /// The opt-in Twitch chat requests.
    /// </summary>
    public partial class TwitchSection : SettingsSection
    {
        public override LocalisableString Header => @"Twitch";

        public override IEnumerable<LocalisableString> FilterTerms => base.FilterTerms.Concat(new LocalisableString[] { @"chat", @"stream" });

        public override Drawable CreateIcon() => new SpriteIcon
        {
            Icon = FontAwesome.Brands.Twitch
        };

        public TwitchSection()
        {
            if (!Offline.RitsuOffline.Enabled)
                return;

            Add(new RitsuTwitchSettings());
            Add(new RitsuTwitchRequestSettings());
            Add(new RitsuTwitchModerationSettings());
        }
    }
}
