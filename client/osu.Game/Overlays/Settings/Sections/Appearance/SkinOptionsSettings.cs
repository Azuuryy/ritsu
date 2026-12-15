// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;

namespace osu.Game.Overlays.Settings.Sections.Appearance
{
    public partial class SkinOptionsSettings : SettingsSubPart
    {
        protected override LocalisableString Header => @"Options";

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            Add(new SettingsItemV2(new FormCheckBox
            {
                Caption = "Show hit circle numbers",
                Current = config.GetBindable<bool>(OsuSetting.ShowHitCircleNumbers),
            })
            {
                Keywords = new[] { "skin", "numbers", "circles", "slider heads" },
            });

            Add(new SettingsItemV2(new FormCheckBox
            {
                Caption = SkinSettingsStrings.CycleSkinsThroughFavoritesOnly,
                HintText = SkinSettingsStrings.CycleSkinsThroughFavoritesOnlyDescription,
                Current = config.GetBindable<bool>(OsuSetting.CycleSkinsThroughFavoritesOnly),
            })
            {
                Keywords = new[] { "skin", "cycle", "favourite", "favorite", "pin", "hotkey", "keybind" },
            });
        }
    }
}
