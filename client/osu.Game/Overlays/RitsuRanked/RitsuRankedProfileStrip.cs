// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Threading;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Framework.Threading;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Offline.Ranked;
using osu.Game.Users.Drawables;
using osu.Game.Utils;
using osuTK;

namespace osu.Game.Overlays.RitsuRanked
{
    /// <summary>
    /// The player's Ranked account under the tabs: their place and numbers when signed in, or the action that comes next.
    /// The board stays readable without an account.
    /// </summary>
    internal partial class RitsuRankedProfileStrip : CompositeDrawable
    {
        /// <summary>
        /// The signed-in player's standing in the selected mode; null while loading or when it could not be read.
        /// </summary>
        public readonly Bindable<RitsuRankedPlayer?> Player = new Bindable<RitsuRankedPlayer?>();

        [Resolved(canBeNull: true)]
        private RitsuRankedAuth? auth { get; set; }

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private readonly IBindable<RitsuRankedState> state = new Bindable<RitsuRankedState>();
        private readonly Box background;
        private readonly Container content;
        private ScheduledDelegate? countdown;

        public RitsuRankedProfileStrip()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            InternalChildren = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both },
                content = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Horizontal = WaveOverlayContainer.HORIZONTAL_PADDING, Vertical = 14 },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            background.Colour = colourProvider.Background4;

            if (auth == null)
            {
                Hide();
                return;
            }

            state.BindTo(auth.State);
            state.BindValueChanged(_ => Scheduler.AddOnce(rebuild));
            Player.BindValueChanged(_ => Scheduler.AddOnce(rebuild));
            rebuild();
        }

        private void rebuild()
        {
            countdown?.Cancel();

            switch (state.Value)
            {
                case RitsuRankedState.SignedOut:
                    content.Child = prompt("Play for the Ranked board",
                        "Ranked uses your osu! account only to know who set a score. Ritsu never sees your osu! password.",
                        button("Connect my osu! account", signIn));
                    break;

                case RitsuRankedState.Waiting:
                    var detail = new OsuSpriteText { Font = OsuFont.GetFont(size: 13), Colour = colourProvider.Content2 };
                    content.Child = prompt("Finish signing in in your browser", detail,
                        button("Open the page again", () => auth?.ReopenBrowser()),
                        button("Cancel", () => auth?.CancelSignIn()));

                    countdown = Scheduler.AddDelayed(() =>
                    {
                        var left = auth?.WaitRemaining ?? TimeSpan.Zero;
                        detail.Text = $"Authorise Ritsu on the osu! page that just opened. This updates by itself Â· expires in {(int)left.TotalMinutes}:{left.Seconds:00}";
                    }, 1000, true);
                    countdown.RunTask();
                    break;

                case RitsuRankedState.Unreachable when auth?.Session.Value == null:
                    // A sign-in that could not reach the server: there is no account to show yet.
                    content.Child = prompt("The Ranked server can't be reached",
                        "Your plays stay saved locally. Try again in a moment.",
                        button("Try again", signIn));
                    break;

                default:
                    content.Child = account();
                    break;
            }
        }

        private void signIn()
        {
            if (auth != null)
                _ = auth.SignInAsync(CancellationToken.None);
        }

        private Drawable account()
        {
            var session = auth?.Session.Value;
            var player = Player.Value;

            Drawable status = state.Value switch
            {
                RitsuRankedState.Expired => new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(10, 0),
                    Children = new Drawable[]
                    {
                        statusText("Session expired", colours.Orange1),
                        button("Sign in again", signIn),
                    },
                },
                RitsuRankedState.Unreachable => statusText("Server unreachable Â· plays kept locally", colours.Red1),
                _ => new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(10, 0),
                    Children = new Drawable[]
                    {
                        statusText("Session active", colours.Lime1),
                        new OsuHoverContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Action = () => _ = auth?.SignOutAsync(),
                            Child = new OsuSpriteText { Text = "Sign out", Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold) },
                        },
                    },
                },
            };

            return new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(10, 0),
                            Children = new Drawable[]
                            {
                                new UpdateableFlag(RitsuRankedBeatmapLookup.Country(session?.CountryCode ?? string.Empty))
                                {
                                    Size = new Vector2(36, 26),
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                },
                                new FillFlowContainer
                                {
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Vertical,
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Children = new Drawable[]
                                    {
                                        new OsuSpriteText { Text = session?.Username ?? string.Empty, Font = OsuFont.GetFont(size: 20, weight: FontWeight.Bold) },
                                        new OsuSpriteText { Text = "osu! account linked", Font = OsuFont.GetFont(size: 12), Colour = colourProvider.Content2 },
                                    },
                                },
                            },
                        },
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(28, 0),
                            Margin = new MarginPadding { Left = 36 },
                            Children = new Drawable[]
                            {
                                stat("Ranked position", player?.Position is int position ? $"#{position}" : "â€”"),
                                stat("Ranked score", player == null ? "â€”" : $"{player.RankedScore:N0}"),
                                stat("Accuracy", player == null || player.PlayCount == 0 ? "â€”" : player.Accuracy.FormatAccuracy().ToString()),
                                stat("Plays", player == null ? "â€”" : $"{player.PlayCount:N0}"),
                                stat("Performance", "not counted yet", "The server ignores PP sent by the client until it calculates them itself."),
                            },
                        },
                        status.With(s =>
                        {
                            s.Anchor = Anchor.CentreRight;
                            s.Origin = Anchor.CentreRight;
                        }),
                    },
                },
            };
        }

        private Drawable stat(string label, string value, LocalisableString? tooltip = null) => new FillFlowContainer
        {
            AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Vertical,
            Children = new Drawable[]
            {
                new OsuSpriteText { Text = label, Font = OsuFont.GetFont(size: 12), Colour = colourProvider.Content2 },
                tooltip == null
                    ? new OsuSpriteText { Text = value, Font = OsuFont.GetFont(size: 18, weight: FontWeight.Light) }
                    : new RitsuRankedTooltipText
                    {
                        Text = value,
                        Font = OsuFont.GetFont(size: 18, weight: FontWeight.Light, italics: true),
                        Colour = colourProvider.Foreground1,
                        TooltipText = tooltip.Value,
                    },
            },
        };

        private static OsuSpriteText statusText(string text, Colour4 colour) => new OsuSpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Text = text,
            Colour = colour,
            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
        };

        private Drawable prompt(string title, string detail, params Drawable[] actions)
            => prompt(title, new OsuSpriteText { Text = detail, Font = OsuFont.GetFont(size: 13), Colour = colourProvider.Content2 }, actions);

        private Drawable prompt(string title, Drawable detail, params Drawable[] actions) => new GridContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
            ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
            Content = new[]
            {
                new Drawable[]
                {
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 4),
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Children = new[]
                        {
                            new OsuSpriteText { Text = title, Font = OsuFont.GetFont(size: 18, weight: FontWeight.SemiBold) },
                            detail,
                        },
                    },
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Anchor = Anchor.CentreRight,
                        Origin = Anchor.CentreRight,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(10, 0),
                        Children = actions,
                    },
                },
            },
        };

        private static RoundedButton button(string text, Action action) => new RoundedButton
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Width = 190,
            Text = text,
            Action = action,
        };
    }
}
