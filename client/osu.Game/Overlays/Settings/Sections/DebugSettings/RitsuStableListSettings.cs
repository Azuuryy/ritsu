// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Screens.Select;

namespace osu.Game.Overlays.Settings.Sections.DebugSettings
{
    /// <summary>Ritsu: temporary, while the two movements of the stable beatmap list are compared.</summary>
    public partial class RitsuStableListSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Stable beatmap list";

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            Add(new SettingsItemV2(new FormEnumDropdown<RitsuStableListMovement>
            {
                Caption = "Stable list movement",
                HintText = "Temporary: how the stable beatmap list moves, to compare the two.",
                Current = config.GetBindable<RitsuStableListMovement>(OsuSetting.RitsuStableListMovement),
            })
            {
                Keywords = new[] { "stable", "beatmap", "carousel", "scroll" },
            });
        }
    }
}
