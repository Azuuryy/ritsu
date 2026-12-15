// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using System.Collections.Generic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Localisation;
using osu.Game.Overlays.Settings.Sections.UserInterface;

namespace osu.Game.Overlays.Settings.Sections
{
    public partial class UserInterfaceSection : SettingsSection
    {
        public override LocalisableString Header => @"Menus";

        public override IEnumerable<LocalisableString> FilterTerms => base.FilterTerms.Concat(new LocalisableString[] { UserInterfaceStrings.UserInterfaceSectionHeader });

        public override Drawable CreateIcon() => new SpriteIcon
        {
            Icon = OsuIcon.UserInterface
        };

        public UserInterfaceSection()
        {
            Children = new Drawable[]
            {
                new GeneralSettings(),
                new MainMenuSettings(),
                new SongSelectSettings(),
            };
        }
    }
}
