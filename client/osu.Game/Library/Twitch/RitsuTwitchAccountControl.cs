// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osuTK;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// The Twitch sign-in shown in the play queue and in Settings › Twitch: connect, the code to enter on Twitch, the signed-in account,
    /// and the reply option. It drives the shared <see cref="RitsuTwitchAccount"/>, so one attempt runs at a time whichever place started it.
    /// The verification page is only opened by the player's click.
    /// </summary>
    internal partial class RitsuTwitchAccountControl : FillFlowContainer
    {
        private readonly RitsuTwitchAccount? account;
        private readonly Bindable<bool> replies;
        private readonly Bindable<RitsuTwitchAccountState> state = new Bindable<RitsuTwitchAccountState>();

        private readonly OsuTextFlowContainer statusText;
        private readonly RitsuTwitchCodeSpoiler codeSpoiler;
        private readonly Container codeRow;
        private readonly RoundedButton copyButton;
        private readonly OsuTextFlowContainer errorText;
        private readonly RoundedButton connectButton;
        private readonly RoundedButton openButton;
        private readonly RoundedButton cancelButton;
        private readonly RoundedButton disconnectButton;
        private readonly FormCheckBox replyCheckBox;

        private RitsuTwitchDeviceCode? code;

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        [Resolved]
        private Clipboard clipboard { get; set; } = null!;

        /// <param name="account">The Twitch account. Null shows that sign-in is not available.</param>
        /// <param name="config">The configuration, for the reply option.</param>
        public RitsuTwitchAccountControl(RitsuTwitchAccount? account, OsuConfigManager config)
        {
            this.account = account;
            replies = config.GetBindable<bool>(OsuSetting.RitsuTwitchReplies);

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Direction = FillDirection.Vertical;
            Spacing = new Vector2(0, 6);

            Children = new Drawable[]
            {
                statusText = createText(13),
                codeRow = new Container
                {
                    AutoSizeAxes = Axes.Both,
                    Child = new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(8, 0),
                        Children = new Drawable[]
                        {
                            codeSpoiler = new RitsuTwitchCodeSpoiler(),
                            wrap(copyButton = createButton("Copy code", copyCode)),
                        }
                    }
                },
                errorText = createText(12),
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Full,
                    Spacing = new Vector2(8, 6),
                    Children = new Drawable[]
                    {
                        wrap(connectButton = createButton("Connect Twitch", () => account?.Connect())),
                        wrap(openButton = createButton("Open Twitch page", openVerificationPage)),
                        wrap(cancelButton = createButton("Cancel", () => account?.CancelSignIn())),
                        wrap(disconnectButton = createButton("Disconnect Twitch", () => account?.Disconnect())),
                    }
                },
                replyCheckBox = new FormCheckBox { Caption = "Reply in chat", Current = replies },
            };
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            errorText.Colour = colours.Red1;

            if (account == null)
            {
                statusText.Text = "Twitch sign-in is not available here.";
                showOnly();
                return;
            }

            state.BindTo(account.State);
            state.BindValueChanged(e => apply(e.NewValue), true);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                state.UnbindAll();
                replies.UnbindAll();
            }

            base.Dispose(isDisposing);
        }

        private void apply(RitsuTwitchAccountState value)
        {
            code = value.Code;

            statusText.Text = describe(value);
            codeSpoiler.Code = value.Code?.UserCode ?? string.Empty;
            copyButton.Text = "Copy code";
            errorText.Text = value.Message ?? string.Empty;

            setShown(codeRow, value.Code != null);
            setButtonShown(copyButton, value.Code != null);
            setShown(errorText, value.Message != null);
            setButtonShown(connectButton, value.Status == RitsuTwitchAccountStatus.SignedOut);
            setButtonShown(openButton, value.Status == RitsuTwitchAccountStatus.Waiting);
            setButtonShown(cancelButton, value.Status == RitsuTwitchAccountStatus.Starting || value.Status == RitsuTwitchAccountStatus.Waiting);
            setButtonShown(disconnectButton, value.Status == RitsuTwitchAccountStatus.SignedIn);
            setShown(replyCheckBox, value.Status == RitsuTwitchAccountStatus.SignedIn);
        }

        // Shows the controls that are present, and nothing else: the buttons of the current state only.
        private void showOnly()
        {
            setShown(codeRow, false);
            setButtonShown(copyButton, false);
            setShown(errorText, false);
            setButtonShown(connectButton, false);
            setButtonShown(openButton, false);
            setButtonShown(cancelButton, false);
            setButtonShown(disconnectButton, false);
            setShown(replyCheckBox, false);
        }

        // Copying works without showing the code.
        private void copyCode()
        {
            if (code == null)
                return;

            clipboard.SetText(code.UserCode);
            copyButton.Text = "Copied";
        }

        private void openVerificationPage()
        {
            if (code != null)
                game?.OpenTwitchSignIn(code.VerificationUri);
        }

        private static string describe(RitsuTwitchAccountState value) => value.Status switch
        {
            RitsuTwitchAccountStatus.Starting => "Starting the sign-in...",
            RitsuTwitchAccountStatus.Waiting => "Enter this code on Twitch, then the sign-in completes here:",
            RitsuTwitchAccountStatus.SignedIn => $"Signed in as {value.Login}.",
            _ => "No account connected: the typed channel is read anonymously.",
        };

        private static void setShown(Drawable drawable, bool shown) => drawable.Alpha = shown ? 1 : 0;

        // A settings search sets the alpha of every button, so a button is shown or hidden through its wrapper.
        private static Container wrap(Drawable button) => new Container { AutoSizeAxes = Axes.Both, Child = button };

        private static void setButtonShown(Drawable button, bool shown) => setShown(button.Parent!, shown);

        private static OsuTextFlowContainer createText(float size) => new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: size))
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
        };

        private static RoundedButton createButton(string text, System.Action action) => new RoundedButton
        {
            Text = text,
            Size = new Vector2(150, 30),
            Action = action,
        };
    }
}
