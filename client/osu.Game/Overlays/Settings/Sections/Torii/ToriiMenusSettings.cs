// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Overlays.Notifications;

namespace osu.Game.Overlays.Settings.Sections.Torii
{
    public partial class ToriiMenusSettings : SettingsSubsection
    {
        protected override LocalisableString Header => "Theme";

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            var customHueEnabled = config.GetBindable<bool>(OsuSetting.CustomUIHueEnabled);
            var accentHueEnabled = config.GetBindable<bool>(OsuSetting.CustomUIAccentEnabled);
            var accentHuePicker = new FormHuePicker
            {
                Caption = "Accent hue",
                HintText = "Hue applied to highlights, hovers and accent colours.",
                Current = config.GetBindable<float>(OsuSetting.CustomUIAccentHue),
            };
            // The picker stays editable while "Separate accent hue" is off: the shared
            // config bindable must not be disabled, and the toggle alone decides whether
            // the accent applies (see CustomUiHueHelper.ResolveAccentHue).

            Children = new Drawable[]
            {
                new UIThemeDropdownAndRestart(),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Custom UI hue",
                    HintText = "Tint the UI (menus, overlays, settings) to a custom hue instead of the theme default.",
                    Current = customHueEnabled,
                })
                {
                    Keywords = new[] { @"hue", @"colour", @"color", @"accent", @"tint", @"theme" },
                },
                new SettingsItemV2(new FormHuePicker
                {
                    Caption = "UI hue",
                    HintText = "Base hue applied across the UI when custom hue is enabled.",
                    Current = config.GetBindable<float>(OsuSetting.CustomUIHue),
                })
                {
                    Keywords = new[] { @"hue", @"colour", @"color", @"tint" },
                }.ShowOnlyWith("Custom UI hue", customHueEnabled),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Separate accent hue",
                    HintText = "Use a different hue for highlights, hovers and accents.",
                    Current = accentHueEnabled,
                })
                {
                    Keywords = new[] { @"accent", @"hue", @"highlight", @"hover" },
                }.ShowOnlyWith("Custom UI hue", customHueEnabled),
                new SettingsItemV2(accentHuePicker)
                {
                    Keywords = new[] { @"accent", @"hue", @"highlight" },
                }.ShowOnlyWith("Separate accent hue", customHueEnabled, accentHueEnabled),
            };

            // Master "Custom UI hue" toggle drives all three per-scope apply
            // flags (menu / overlays / settings panel) in lock-step: master ON
            // forces all three ON, master OFF forces all three OFF. Without this
            // the menu/toolbar never tints (its flag defaults off) and stale
            // configs can end up inconsistent. Schedule() defers off the BDL
            // thread because the cascade animates hue-tinted drawables, which
            // the framework only allows to mutate from the load/update threads.
            // torii: el cascade de este flag a los tres alcances se mudo a OsuGame, porque aca solo corria
            // cuando alguien abria el panel de settings por primera vez: prender el tono desde otro lado (el
            // wizard de bienvenida) dejaba el menu y la toolbar sin tenir hasta ese momento.
        }
    }
}
