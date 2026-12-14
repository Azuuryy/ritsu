// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;

namespace osu.Game.Overlays.Settings.Sections.UserInterface
{
    public partial class GeneralSettings : SettingsSubsection
    {
        protected override LocalisableString Header => CommonStrings.General;

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            Children = new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = UserInterfaceStrings.CursorRotation,
                    Current = config.GetBindable<bool>(OsuSetting.CursorRotation)
                })
                {
                    Keywords = [@"spin"],
                },
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = UserInterfaceStrings.MenuCursorSize,
                    Current = config.GetBindable<float>(OsuSetting.MenuCursorSize),
                    KeyboardStep = 0.01f,
                    LabelFormat = v => $"{v:0.##}x"
                }),
                // Ritsu: the look of pop-up dialogs and other panels (see RitsuInterfacePalette).
                new SettingsItemV2(new FormEnumDropdown<RitsuInterfaceStyle>
                {
                    Caption = UserInterfaceStrings.InterfaceStyle,
                    Current = config.GetBindable<RitsuInterfaceStyle>(OsuSetting.RitsuInterfaceStyle),
                })
                {
                    Keywords = [@"interface", @"style", @"popup", @"dialog", @"panel", @"glass", @"calm", @"ritsu"],
                },
                new SettingsItemV2(new RitsuInterfaceBackgroundDropdown
                {
                    Caption = "Interface background",
                    HintText = "The background drawn by the Ritsu background interface style.",
                    Current = config.GetBindable<RitsuBackgroundStyle>(OsuSetting.RitsuInterfaceBackground),
                })
                {
                    Keywords = [@"interface", @"background", @"popup", @"panel", @"ritsu"],
                },
                // Torii: three-way menu cursor style.
                //   LazerDefault → upstream menu cursor (the textured
                //                  arrow with the additive flash).
                //   SkinCursor   → user's skin gameplay cursor
                //                  (cursor.png + cursormiddle.png),
                //                  same pipeline as the playfield —
                //                  switches live when skin changes,
                //                  scales with GameplayCursorSize.
                //   ToriiCursor  → translucent pink ring with white
                //                  centre dot, scaled with
                //                  GameplayCursorSize. Used regardless
                //                  of skin (overrides skin cursor).
                // All three honour the GameplayCursorSize bindable
                // end-to-end and show the equipped cosmetic trail.
                new SettingsItemV2(new FormEnumDropdown<osu.Game.Graphics.Cursor.MenuCursorStyle>
                {
                    Caption = @"Menu cursor style",
                    Current = config.GetBindable<osu.Game.Graphics.Cursor.MenuCursorStyle>(OsuSetting.MenuCursorStyle),
                })
                {
                    Keywords = [@"cursor", @"gameplay", @"skin", @"torii", @"style"],
                },
                // Ritsu: a skin's own HUD layout takes over the player's interface when on (Skin Workshop interfaces, part 1).
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = @"Skin interfaces override the current interface when they exist",
                    Current = config.GetBindable<bool>(OsuSetting.RitsuSkinInterfacesOverride),
                })
                {
                    Keywords = [@"skin", @"hud", @"layout", @"interface", @"workshop"],
                },
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = UserInterfaceStrings.Parallax,
                    Current = config.GetBindable<float>(OsuSetting.MenuParallaxScale),
                    DisplayAsPercentage = true,
                    LabelFormat = v => v == 0 ? CommonStrings.Disabled : FormSliderBar<float>.DefaultLabelFormat(v, true),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Parallax during gameplay",
                    Current = config.GetBindable<bool>(OsuSetting.GameplayParallax),
                })
                {
                    Keywords = [@"parallax", @"background", @"gameplay", @"motion"],
                },
                new SettingsItemV2(new FormSliderBar<double>
                {
                    Caption = UserInterfaceStrings.HoldToConfirmActivationTime,
                    Current = config.GetBindable<double>(OsuSetting.UIHoldActivationDelay),
                    KeyboardStep = 50,
                    LabelFormat = v => $"{v:N0} ms",
                })
                {
                    Keywords = [@"delay"],
                    ApplyClassicDefault = c => ((IHasCurrentValue<double>)c).Current.Value = 0,
                },
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Auto-hide toolbar",
                    HintText = "Keep the top toolbar hidden and only reveal it when you move the cursor to the very top of the screen, then it tucks away again on its own. Great with the stable song select, where a hidden toolbar gives the full classic layout.",
                    Current = config.GetBindable<bool>(OsuSetting.ToriiAutoHideToolbar),
                    NewFeatureId = NewFeatureRegistry.AutoHideToolbar,
                })
                {
                    Keywords = new[] { @"toolbar", @"taskbar", @"navbar", @"auto", @"hide", @"reveal", @"hover", @"immersive", @"torii" },
                },
            };
        }
    }
}
