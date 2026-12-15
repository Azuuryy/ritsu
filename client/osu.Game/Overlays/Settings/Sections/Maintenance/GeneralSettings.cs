// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.Localisation;
using osu.Game.Screens;
using osu.Game.Screens.Utility;

namespace osu.Game.Overlays.Settings.Sections.Maintenance
{
    public partial class GeneralSettings : SettingsSubsection
    {
        protected override LocalisableString Header => CommonStrings.General;

        [BackgroundDependencyLoader]
        private void load(IPerformFromScreenRunner? performer)
        {
            Add(new SettingsButtonV2
            {
                Text = DebugSettingsStrings.RunLatencyCertifier,
                Action = () => performer?.PerformFromScreen(menu => menu.Push(new LatencyCertifierScreen()))
            });
        }
    }
}
