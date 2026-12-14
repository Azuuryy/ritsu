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

        [Resolved(canBeNull: true)]
        private RitsuTwitchAccount? account { get; set; }

        private SettingsNote? status;
        private IBindable<RitsuChatState>? state;
        private Bindable<string> channelConfig = new Bindable<string>(string.Empty);
        private Bindable<string> channelText = new Bindable<string>(string.Empty);
        private SettingsItemV2 channelItem = null!;
        private readonly Bindable<bool> signedInCopy = new Bindable<bool>();
        private bool isSignedIn;

        // Bound to the configuration: the same values as the play queue's Twitch settings.
        private readonly BindableNumber<int> queueLimit = new BindableNumber<int> { MinValue = 1, MaxValue = RitsuTwitchRequests.MAX_PENDING };
        private readonly BindableNumber<int> viewerLimit = new BindableNumber<int> { MinValue = 1, MaxValue = RitsuTwitchRules.MAX_VIEWER_LIMIT };
        private readonly BindableNumber<double> starMinimum = new BindableNumber<double> { MinValue = 0, MaxValue = RitsuTwitchRules.NO_MAXIMUM_STARS, Precision = 0.1 };
        private readonly BindableNumber<double> starMaximum = new BindableNumber<double> { MinValue = 0, MaxValue = RitsuTwitchRules.NO_MAXIMUM_STARS, Precision = 0.1 };

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            var enabled = config.GetBindable<bool>(OsuSetting.RitsuTwitchEnabled);
            var autoAdd = config.GetBindable<bool>(OsuSetting.RitsuTwitchAutoAdd);
            var blocked = config.GetBindable<string>(OsuSetting.RitsuTwitchBlockedUsers);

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

            var blockedText = new Bindable<string>(blocked.Value);
            blocked.BindValueChanged(e => blockedText.Value = e.NewValue);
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

            Add(new RitsuTwitchAccountControl(account, config));

            // Signed in, the chat of the account's own channel is read: the typed channel is not needed then.
            if (account != null)
                signedInCopy.BindTo(account.SignedIn);

            signedInCopy.BindValueChanged(e => updateChannelNeeded(e.NewValue), true);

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

            queueLimit.BindTo(config.GetBindable<int>(OsuSetting.RitsuTwitchQueueLimit));
            viewerLimit.BindTo(config.GetBindable<int>(OsuSetting.RitsuTwitchViewerLimit));
            starMinimum.BindTo(config.GetBindable<double>(OsuSetting.RitsuTwitchStarMinimum));
            starMaximum.BindTo(config.GetBindable<double>(OsuSetting.RitsuTwitchStarMaximum));

            Add(new SettingsItemV2(new FormSliderBar<int>
            {
                Caption = "Queue limit",
                HintText = "How many requests can wait in the play queue, pending or queued from Twitch. Up to 50.",
                Current = queueLimit,
                KeyboardStep = 1,
            })
            {
                Keywords = new[] { "twitch", "queue", "limit" },
            });

            Add(new SettingsItemV2(new FormSliderBar<int>
            {
                Caption = "Requests per viewer",
                HintText = "How many requests one viewer can have at once, pending or still in the play queue. Up to 10.",
                Current = viewerLimit,
                KeyboardStep = 1,
            })
            {
                Keywords = new[] { "twitch", "viewer", "limit" },
            });

            Add(new SettingsItemV2(new FormSliderBar<double>
            {
                Caption = "Minimum star rating",
                HintText = "Requests below this star rating are refused.",
                Current = starMinimum,
                KeyboardStep = 0.1f,
                LabelFormat = v => $"{v:0.0} stars",
            })
            {
                Keywords = new[] { "twitch", "stars", "minimum" },
            });

            Add(new SettingsItemV2(new FormSliderBar<double>
            {
                Caption = "Maximum star rating",
                HintText = "Requests above this star rating are refused. At 10, there is no maximum.",
                Current = starMaximum,
                KeyboardStep = 0.1f,
                LabelFormat = v => v >= RitsuTwitchRules.NO_MAXIMUM_STARS ? "No maximum" : $"{v:0.0} stars",
            })
            {
                Keywords = new[] { "twitch", "stars", "maximum" },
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
