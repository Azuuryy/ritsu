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
        protected override LocalisableString Header => "Menus";

        [Resolved(CanBeNull = true)]
        private IAPIProvider? api { get; set; }

        [Resolved(CanBeNull = true)]
        private INotificationOverlay? notifications { get; set; }

        // NSFW profile-media preference is server-authoritative (the server swaps
        // avatar/cover URLs for placeholders before they leave the API), so we GET
        // the current value on load and PATCH on toggle. suppressNsfwPatch stops the
        // initial GET assignment from echoing back as a redundant PATCH.
        private readonly Bindable<bool> nsfwProfileMediaBindable = new BindableBool();
        private bool suppressNsfwPatch;

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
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
                // NSFW profile media — mirrors the website's User Preferences toggle so
                // users get the same control in-game. Server-authoritative (see LoadComplete).
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Show NSFW profile media",
                    HintText = "Show avatars and cover images from profiles flagged as NSFW. Saved to your account.",
                    Current = nsfwProfileMediaBindable,
                    NewFeatureId = NewFeatureRegistry.NsfwProfileMedia,
                    ShowExplicitContentBadge = true,
                })
                {
                    Keywords = new[] { @"nsfw", @"explicit", @"adult", @"profile", @"media", @"avatar", @"cover", @"18" },
                },
                new UIThemeDropdownAndRestart(),
                // menu cursor style: mirroreado aca (tambien vive en UI > General, mismo key) asi el
                // que toca cosmeticos lo encuentra cerca.
                new SettingsItemV2(new FormEnumDropdown<osu.Game.Graphics.Cursor.MenuCursorStyle>
                {
                    Caption = @"Menu cursor style",
                    Current = config.GetBindable<osu.Game.Graphics.Cursor.MenuCursorStyle>(OsuSetting.MenuCursorStyle),
                })
                {
                    Keywords = new[] { @"cursor", @"gameplay", @"skin", @"torii", @"style" },
                },
                // toggle del server pulse (la pill del toolbar con currently-playing / plays-per-minute).
                // mismo bindable que ToriiServerPulseButton, apagarlo corta el polling al toque.
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Show server pulse on toolbar",
                    Current = config.GetBindable<bool>(OsuSetting.ToriiServerPulseEnabled),
                })
                {
                    Keywords = new[] { @"pulse", @"toolbar", @"server", @"activity", @"online", @"live", @"torii", @"playing", @"heartbeat" },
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
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Custom UI hue",
                    HintText = "Tint the UI (menus, overlays, settings) to a custom hue instead of the theme default.",
                    Current = config.GetBindable<bool>(OsuSetting.CustomUIHueEnabled),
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
                },
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Separate accent hue",
                    HintText = "Use a different hue for highlights, hovers and accents.",
                    Current = accentHueEnabled,
                })
                {
                    Keywords = new[] { @"accent", @"hue", @"highlight", @"hover" },
                },
                new SettingsItemV2(accentHuePicker)
                {
                    Keywords = new[] { @"accent", @"hue", @"highlight" },
                },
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

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (api == null)
                return;

            // NSFW profile media: (1) GET the saved value so the checkbox reflects the
            // user's real state (suppress the echo PATCH on that assignment); (2) PATCH
            // on toggle, reverting + notifying on failure so the checkbox never lies.
            var prefRequest = new GetToriiUserPreferencesRequest();
            prefRequest.Success += response => Schedule(() =>
            {
                suppressNsfwPatch = true;
                nsfwProfileMediaBindable.Value = response.ProfileMediaShowNsfw ?? false;
                suppressNsfwPatch = false;
            });
            api.Queue(prefRequest);

            nsfwProfileMediaBindable.BindValueChanged(e =>
            {
                if (suppressNsfwPatch || api == null)
                    return;

                var patch = PatchToriiUserPreferencesRequest.ProfileMediaShowNsfw(e.NewValue);
                patch.Failure += _ => Schedule(() =>
                {
                    suppressNsfwPatch = true;
                    nsfwProfileMediaBindable.Value = e.OldValue;
                    suppressNsfwPatch = false;

                    notifications?.Post(new SimpleErrorNotification
                    {
                        Text = "Couldn't save your NSFW profile media preference. Try again in a moment.",
                    });
                });
                api.Queue(patch);
            });
        }

    }
}
