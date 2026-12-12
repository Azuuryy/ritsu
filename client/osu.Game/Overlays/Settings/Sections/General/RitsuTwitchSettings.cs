// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Library.Twitch;

namespace osu.Game.Overlays.Settings.Sections.General
{
    /// <summary>
    /// The opt-in Twitch chat requests. Off by default: only the channel the player types is read, anonymously.
    /// </summary>
    public partial class RitsuTwitchSettings : SettingsSubsection
    {
        protected override LocalisableString Header => "Twitch requests";

        [Resolved(canBeNull: true)]
        private RitsuTwitchController? twitch { get; set; }

        private SettingsNote? status;
        private IBindable<RitsuChatState>? state;
        private Bindable<string> channelConfig = new Bindable<string>(string.Empty);

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            var enabled = config.GetBindable<bool>(OsuSetting.RitsuTwitchEnabled);
            var autoAdd = config.GetBindable<bool>(OsuSetting.RitsuTwitchAutoAdd);
            var blocked = config.GetBindable<string>(OsuSetting.RitsuTwitchBlockedUsers);

            channelConfig = config.GetBindable<string>(OsuSetting.RitsuTwitchChannel);

            // The channel and the blocked list are written to the config on commit only, so typing does not reconnect.
            var channelText = new Bindable<string>(channelConfig.Value);
            var channelField = new FormTextBox
            {
                Caption = "Twitch channel",
                PlaceholderText = "channel name",
                HintText = "The chat of this channel is read for beatmap requests. Only the name is used: no account is connected.",
                Current = channelText,
            };
            var channelItem = new SettingsItemV2(channelField)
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

            var blockedText = new Bindable<string>(blocked.Value);
            var blockedField = new FormTextBox
            {
                Caption = "Blocked viewers",
                PlaceholderText = "name1, name2",
                HintText = "Links posted by these viewers are ignored for this session. Separate names with commas.",
                Current = blockedText,
            };
            blockedField.OnCommit += (_, _) => blocked.Value = blockedText.Value;

            Add(new SettingsItemV2(new FormCheckBox
            {
                Caption = "Read requests from Twitch chat",
                HintText = "Reads the chat of the channel below, anonymously and read-only. Nothing is sent to Twitch.",
                Current = enabled,
            })
            {
                Keywords = new[] { "twitch", "chat", "requests" },
            });

            Add(channelItem);
            channelItem.Note.Value = invalidChannelNote(channelConfig.Value);

            Add(new SettingsItemV2(new FormCheckBox
            {
                Caption = "Add requests automatically",
                HintText = "Requests whose difficulty is installed join the play queue without a click. Nothing is downloaded automatically.",
                Current = autoAdd,
            })
            {
                Keywords = new[] { "twitch", "queue", "automatic" },
            });

            Add(new SettingsItemV2(blockedField)
            {
                ShowRevertToDefaultButton = false,
                Keywords = new[] { "twitch", "block", "viewers" },
            });

            Add(status = new SettingsNote { RelativeSizeAxes = Axes.X });

            if (twitch == null)
                status.Current.Value = new SettingsNote.Data("Twitch requests are not available.", SettingsNote.Type.Informational);
            else
            {
                state = twitch.State.GetBoundCopy();
                state.BindValueChanged(e => status.Current.Value = describe(e.NewValue), true);
            }
        }

        private SettingsNote.Data describe(RitsuChatState state)
        {
            string channel = channelConfig.Value;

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
