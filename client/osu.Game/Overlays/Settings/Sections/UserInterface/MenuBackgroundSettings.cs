// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;

namespace osu.Game.Overlays.Settings.Sections.UserInterface
{
    /// <summary>
    /// Everything drawn behind the menus and their panels.
    /// </summary>
    public partial class MenuBackgroundSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Backgrounds";

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            Children = new Drawable[]
            {
                new SettingsItemV2(new RitsuInterfaceBackgroundDropdown
                {
                    Caption = "Interface background",
                    HintText = "The background drawn by the Ritsu background interface style.",
                    Current = config.GetBindable<RitsuBackgroundStyle>(OsuSetting.RitsuInterfaceBackground),
                })
                {
                    Keywords = new[] { @"interface", @"background", @"popup", @"panel", @"ritsu" },
                },
                new SettingsItemV2(new FormEnumDropdown<BackgroundSource>
                {
                    Caption = UserInterfaceStrings.BackgroundSource,
                    Current = config.GetBindable<BackgroundSource>(OsuSetting.MenuBackgroundSource),
                }),
                new SettingsItemV2(new FormEnumDropdown<RitsuBackgroundStyle>
                {
                    Caption = UserInterfaceStrings.RitsuBackground,
                    Current = config.GetBindable<RitsuBackgroundStyle>(OsuSetting.RitsuBackgroundStyle),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = UserInterfaceStrings.RitsuBackgroundAnimation,
                    Current = config.GetBindable<bool>(OsuSetting.RitsuBackgroundAnimation),
                }),
                new SettingsItemV2(new FormEnumDropdown<SeasonalBackgroundMode>
                {
                    Caption = UserInterfaceStrings.SeasonalBackgrounds,
                    Current = config.GetBindable<SeasonalBackgroundMode>(OsuSetting.SeasonalBackgroundMode),
                }),
            };
        }
    }
}
