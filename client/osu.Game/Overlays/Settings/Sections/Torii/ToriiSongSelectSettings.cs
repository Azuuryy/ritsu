// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;

namespace osu.Game.Overlays.Settings.Sections.Torii
{
    /// <summary>
    /// torii: opciones que SOLO afectan el song select. el stable song select vive aca; el "strictly
    /// vertical UI" tambien esta espejado en Settings -> User Interface -> Song Select (mismo bindable).
    ///
    /// Ritsu: the stable song select, legacy footer and stable results options moved to the Interface set choice (Settings, User
    /// Interface; interface sets, part 2a).
    /// </summary>
    public partial class ToriiSongSelectSettings : SettingsSubsection
    {
        protected override LocalisableString Header => "Song Select";

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            Children = new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Use stable font (Aller)",
                    Current = config.GetBindable<bool>(OsuSetting.ToriiLegacyFont),
                    HintText = "The legacy (stable-style) song select uses the modern lazer font by default. Turn this on to use osu!stable's own \"Aller\" font "
                               + "across it for a 1:1 stable look. Applies next time you open song select.",
                    NewFeatureId = NewFeatureRegistry.LegacyFont,
                })
                {
                    Keywords = new[] { @"font", @"aller", @"typeface", @"stable", @"legacy", @"song", @"select", @"torii" },
                },
                // mirror del toggle de Settings -> User Interface -> Song Select (mismo bindable, en sync).
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = UserInterfaceStrings.UnslantedSongSelectUI,
                    HintText = UserInterfaceStrings.UnslantedSongSelectUIDescription,
                    Current = config.GetBindable<bool>(OsuSetting.UnslantedSongSelectUI),
                })
                {
                    Keywords = new[] { @"slant", @"unslant", @"vertical", @"straight", @"shear", @"song", @"select", @"torii" },
                },
            };
        }
    }
}
