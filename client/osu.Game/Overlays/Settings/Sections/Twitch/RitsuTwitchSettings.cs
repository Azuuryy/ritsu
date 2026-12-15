// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Library.Twitch;

namespace osu.Game.Overlays.Settings.Sections.Twitch
{
    /// <summary>
    /// The opt-in Twitch chat requests. Off by default: only the channel the player types is read, anonymously.
    /// </summary>
    public partial class RitsuTwitchSettings : SettingsSubsection
    {
        protected override LocalisableString Header => "Connection";

        [Resolved(canBeNull: true)]
        private RitsuTwitchController? twitch { get; set; }

        [Resolved(canBeNull: true)]
        private RitsuTwitchAccount? account { get; set; }

        private SettingsNote? status;
        private IBindable<RitsuChatState>? state;
        private Bindable<string> channelConfig = new Bindable<string>(string.Empty);
        private Bindable<string> channelText = new Bindable<string>(string.Empty);
        private SettingsItemV2 channelItem = null!;
        private readonly Bindable<bool> signedInCopy = new Bindable<bool>();
        private bool isSignedIn;

        [Resolved(canBeNull: true)]
        private SettingsPanel? panel { get; set; }

        private RitsuTwitchAccountControl accountControl = null!;
        private Bindable<bool> enabled = null!;
        private IBindable<bool>? searching;

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            enabled = config.GetBindable<bool>(OsuSetting.RitsuTwitchEnabled);

            channelConfig = config.GetBindable<string>(OsuSetting.RitsuTwitchChannel);

            // The channel and the blocked list are written to the config on commit only, so typing does not reconnect.
            channelText = new Bindable<string>(channelConfig.Value);

            // A change made elsewhere (the play queue's Twitch settings) shows here too.
            channelConfig.BindValueChanged(e => channelText.Value = e.NewValue);
            var channelField = new FormTextBox
            {
                Caption = "Twitch channel",
                PlaceholderText = "channel name",
                HintText = "The chat of this channel is read for beatmap requests. Only the name is used: no account is connected.",
                Current = channelText,
            };
            channelItem = new SettingsItemV2(channelField)
            {
                // the text field keeps its own value, so the revert button would not reset the configuration.
                ShowRevertToDefaultButton = false,
                Keywords = new[] { "twitch", "chat", "requests", "channel" },
            };

            channelField.OnCommit += (_, _) =>
            {
                channelConfig.Value = channelText.Value.Trim();
                channelItem.Note.Value = invalidChannelNote(channelConfig.Value);
            };

            Add(new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = SettingsPanel.CONTENT_PADDING,
                Child = status = new SettingsNote { RelativeSizeAxes = Axes.X },
            });

            Add(new SettingsItemV2(new FormCheckBox
            {
                Caption = "Read requests from Twitch chat",
                HintText = "Reads the chat of the channel below, anonymously and read-only. Nothing is sent to Twitch.",
                Current = enabled,
            })
            {
                Keywords = new[] { "twitch", "chat", "requests" },
            });

            Add(accountControl = new RitsuTwitchAccountControl(account, config)
            {
                Padding = SettingsPanel.CONTENT_PADDING,
            });

            // Signed in, the chat of the account's own channel is read: the typed channel is not needed then.
            if (account != null)
                signedInCopy.BindTo(account.SignedIn);

            signedInCopy.BindValueChanged(e => updateChannelNeeded(e.NewValue), true);

            Add(channelItem.ShowOnlyWith("Read requests from Twitch chat", enabled));
            channelItem.Note.Value = invalidChannelNote(channelConfig.Value);

            searching = panel?.Searching.GetBoundCopy();
            searching?.BindValueChanged(_ => updateAccountShown());
            signedInCopy.BindValueChanged(_ => updateAccountShown());
            enabled.BindValueChanged(_ =>
            {
                updateAccountShown();
                updateChannelNeeded(isSignedIn);
            }, true);

            if (twitch == null)
                status.Current.Value = new SettingsNote.Data("Twitch requests are not available.", SettingsNote.Type.Informational);
            else
            {
                state = twitch.State.GetBoundCopy();
                state.BindValueChanged(e => status.Current.Value = describe(e.NewValue), true);
            }
        }

        // Signed in, the account stays reachable while requests are off, to disconnect it.
        private void updateAccountShown() => accountControl.Alpha = enabled.Value || signedInCopy.Value || searching?.Value == true ? 1 : 0;

        private void updateChannelNeeded(bool signedIn)
        {
            isSignedIn = signedIn;
            channelText.Disabled = signedIn;

            channelItem.Note.Value = signedIn
                ? new SettingsNote.Data("Not needed while signed in: the chat of your own channel is read.", SettingsNote.Type.Informational)
                : invalidChannelNote(channelConfig.Value);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
                signedInCopy.UnbindAll();

            base.Dispose(isDisposing);
        }

        private SettingsNote.Data describe(RitsuChatState state)
        {
            string channel = isSignedIn ? "your channel" : channelConfig.Value;

            string text = state switch
            {
                RitsuChatState.Connecting => $"Connecting to the chat of {channel}...",
                RitsuChatState.Connected => $"Connected to the chat of {channel}.",
                RitsuChatState.Retrying => "The chat connection was lost. Retrying...",
                _ => "Off.",
            };

            return new SettingsNote.Data(text, SettingsNote.Type.Informational);
        }

        private static SettingsNote.Data? invalidChannelNote(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || RitsuTwitchIrcSource.NormaliseChannel(value) != null)
                return null;

            return new SettingsNote.Data("Enter a Twitch channel name: 4 to 25 letters, digits or underscores. Nothing is connected.", SettingsNote.Type.Warning);
        }
    }
}
