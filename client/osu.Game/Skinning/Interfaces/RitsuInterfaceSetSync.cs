// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Bindables;
using osu.Game.Configuration;

namespace osu.Game.Skinning.Interfaces
{
    public class RitsuInterfaceSetSync
    {
        public Bindable<bool> StableSwitch { get; } = new Bindable<bool>();

        public RitsuInterfaceSetSync(RitsuInterfaceSetStore sets, OsuConfigManager config)
        {
            config.KeepInterfaceSetOptionsInMemory();

            void applyActiveSet()
            {
                var active = sets.Active;
                config.SetValue(OsuSetting.ToriiLegacyFooterUseSkin, active.PlayMenuStart == RitsuComponentVersion.Stable);
                config.SetValue(OsuSetting.ToriiLegacySongSelectFooter, false);
                config.SetValue(OsuSetting.ToriiStableResults, active.Results == ResultsScreenStyle.Legacy);
                config.SetValue(OsuSetting.UseV2ResultsScreen, active.Results == ResultsScreenStyle.V2);
                StableSwitch.Value = active.ID == RitsuBuiltInSets.STABLE;
            }

            StableSwitch.BindValueChanged(e =>
            {
                if (e.NewValue != (sets.ActiveID == RitsuBuiltInSets.STABLE))
                    sets.ActiveID = e.NewValue ? RitsuBuiltInSets.STABLE : RitsuBuiltInSets.LAZER;
            });

            sets.Changed += applyActiveSet;
            applyActiveSet();
        }
    }
}
