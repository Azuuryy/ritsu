// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Overlays.Notifications;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API;
using osu.Framework.Bindables;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Dialog;

namespace osu.Game.Overlays.Settings.Sections.Torii
{
    public partial class ToriiServerSettings : SettingsSubsection
    {
        protected override LocalisableString Header => "Server";

        // Optional so test scenes without OsuGame / IDialogOverlay still bind cleanly.
        [Resolved(CanBeNull = true)]
        private OsuGame? game { get; set; }

        [Resolved(CanBeNull = true)]
        private IDialogOverlay? dialogOverlay { get; set; }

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
            var pulseEnabled = config.GetBindable<bool>(OsuSetting.ToriiServerPulseEnabled);

            Children = new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Show server pulse on toolbar",
                    HintText = "Live server activity widget (currently playing, plays per minute, top "
                               + "map). Turning it OFF fully removes it: no polling, no toolbar button, "
                               + "no background work at all, as if it didn't exist. Changing this "
                               + "restarts the game so it takes full effect.",
                    Current = pulseEnabled,
                })
                {
                    Keywords = new[] { @"pulse", @"server", @"activity", @"online", @"toolbar", @"playing", @"torii" },
                },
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
            };

            // suppress evita el loop infinito: revertir en Cancel re-dispara este handler.
            bool suppressPulseDialog = false;

            pulseEnabled.BindValueChanged(change =>
            {
                // Skip the initial bind; only a real user flip should prompt a restart.
                if (suppressPulseDialog || change.NewValue == change.OldValue)
                    return;

                dialogOverlay?.Push(new ConfirmDialog(
                    "The server pulse is built (or skipped) at startup, so the game needs to restart to fully apply this. It will close now, please open it again.",
                    () => game?.AttemptExit(),
                    () =>
                    {
                        suppressPulseDialog = true;
                        pulseEnabled.Value = change.OldValue;
                        suppressPulseDialog = false;
                    }));
            });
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
