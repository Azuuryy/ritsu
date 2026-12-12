// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Library.Twitch;
using osu.Game.Overlays;
using osu.Game.Screens.Select;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Library
{
    /// <summary>
    /// The play queue of Song Select (Tab): the selected difficulty with its queue actions, the queued difficulties in order
    /// (drag to reorder, play now, remove) and the queue actions (shuffle, clear, start or stop).
    /// </summary>
    internal partial class RitsuQueuePanel : OverlayContainer
    {
        private const float spacing = 8;
        private const int maxVisibleRequests = 2;
        private const float requestRowHeight = 44;
        private const float requestRowSpacing = 5;
        private static readonly Color4 background = new Color4(25, 24, 34, 255);
        private static readonly Color4 surface = new Color4(35, 33, 47, 255);
        private static readonly Color4 secondaryText = new Color4(157, 153, 179, 255);

        private readonly OsuGame game;
        private readonly SongSelect songSelect;
        private readonly Bindable<WorkingBeatmap> selection = new Bindable<WorkingBeatmap>();
        private readonly Bindable<bool> twitchEnabled = new Bindable<bool>();

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        // Null when the Twitch controller is not available: the requests section is then never shown.
        [Resolved(canBeNull: true)]
        private RitsuTwitchController? twitch { get; set; }

        // the sheared buttons read it; Song Select provides the same scheme.
        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        private OsuSpriteText summary = null!;
        private Container runningBadge = null!;
        private Container selectedCard = null!;
        private Container requestsContainer = null!;
        private Drawable upNextActions = null!;
        private QueueList list = null!;
        private Container emptyState = null!;
        private ShearedButton startButton = null!;

        public RitsuQueuePanel(OsuGame game, SongSelect songSelect)
        {
            this.game = game;
            this.songSelect = songSelect;
            Anchor = Anchor.TopRight;
            Origin = Anchor.TopRight;
            RelativeSizeAxes = Axes.Both;
            Size = new Vector2(0.35f, 0.86f);
            Y = 60;
            Masking = true;
            CornerRadius = 8;
            Depth = -100;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            // read from the game's dependencies: a test scene may provide another configuration to the panel.
            twitchEnabled.BindTo(game.Dependencies.Get<OsuConfigManager>().GetBindable<bool>(OsuSetting.RitsuTwitchEnabled));
            twitchEnabled.BindValueChanged(_ => scheduleRequestsRefresh());

            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = background },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding(12),
                    RowDimensions = new[]
                    {
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(),
                        new Dimension(GridSizeMode.AutoSize),
                    },
                    Content = new[]
                    {
                        new Drawable[] { createHeader() },
                        new Drawable[]
                        {
                            new FillFlowContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(0, 4),
                                Margin = new MarginPadding { Top = spacing },
                                Children = new Drawable[]
                                {
                                    sectionLabel("Selected"),
                                    selectedCard = new Container { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y },
                                }
                            }
                        },
                        new Drawable[] { requestsContainer = new Container { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y } },
                        new Drawable[] { createUpNextHeader() },
                        new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.Both,
                                Children = new Drawable[]
                                {
                                    list = new QueueList(game, songSelect) { RelativeSizeAxes = Axes.Both },
                                    emptyState = createEmptyState(),
                                }
                            }
                        },
                        new Drawable[]
                        {
                            startButton = new ShearedButton
                            {
                                RelativeSizeAxes = Axes.X,
                                Width = 0.97f,
                                Height = 40,
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Margin = new MarginPadding { Top = spacing },
                                Action = toggleRunning,
                            }
                        },
                    }
                },
            };

            list.Items.CollectionChanged += onListChanged;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            game.RitsuQueue.Changed += Refresh;
            if (twitch != null)
                twitch.Requests.Changed += scheduleRequestsRefresh;

            selection.BindTo(songSelect.BeatmapForQueue);
            selection.BindValueChanged(_ => Refresh(), true);
        }

        protected override void PopIn()
        {
            Refresh();
            this.FadeIn(120);
        }

        protected override void PopOut() => this.FadeOut(120);

        public void Refresh()
        {
            if (!IsLoaded)
                return;

            var queue = game.RitsuQueue;
            var items = queue.Snapshot();

            // the list is only rebuilt when the queue changed elsewhere, so a drag in progress is not interrupted.
            if (!list.Items.SequenceEqual(items))
            {
                syncing = true;
                list.Items.Clear();
                list.Items.AddRange(items);
                syncing = false;
            }

            double length = items.Select(item => game.ResolveRitsuQueueBeatmap(item.Hash)?.Length ?? 0).Sum();
            summary.Text = items.Length == 0 ? "Empty" : $"{items.Length} {(items.Length == 1 ? "map" : "maps")} · {formatLength(length)}";
            runningBadge.Alpha = queue.Running ? 1 : 0;

            emptyState.Alpha = items.Length == 0 ? 1 : 0;
            upNextActions.Alpha = items.Length == 0 ? 0 : 1;

            startButton.Text = queue.Running ? "Stop queue" : "Start queue";
            startButton.Enabled.Value = queue.Running || items.Length > 0;
            startButton.LighterColour = queue.Running ? colours.Red1 : colours.Blue1;
            startButton.DarkerColour = queue.Running ? colours.Red3 : colours.Blue3;
            startButton.TextColour = queue.Running ? Color4.White : colours.Blue4;

            refreshSelectedCard();
            refreshRequests();
        }

        private bool syncing;

        // Requests can arrive in a burst, and while the panel is closed: rebuild the section once per frame at most.
        private void scheduleRequestsRefresh() => Scheduler.AddOnce(refreshRequests);

        private void refreshRequests()
        {
            if (!IsLoaded)
                return;

            requestsContainer.Clear();

            var controller = twitch;
            var pending = controller?.Requests.Pending ?? Array.Empty<RitsuTwitchRequest>();

            if (controller == null || !(twitchEnabled.Value || pending.Count > 0))
                return;

            requestsContainer.Add(createRequestsSection(controller, pending));
        }

        private Drawable createRequestsSection(RitsuTwitchController controller, IReadOnlyList<RitsuTwitchRequest> pending)
        {
            var section = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Margin = new MarginPadding { Top = spacing + 4 },
                Children = new Drawable[] { sectionLabel("Twitch requests") },
            };

            if (pending.Count == 0)
            {
                section.Add(new OsuSpriteText { Text = "No requests yet.", Colour = secondaryText, Font = OsuFont.GetFont(size: 13) });
                return section;
            }

            // the list is capped at a few rows so that it does not push the queue out of view: the rest scrolls.
            int visible = Math.Min(pending.Count, maxVisibleRequests);

            section.Add(new OsuScrollContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = visible * requestRowHeight + (visible - 1) * requestRowSpacing,
                ScrollbarOverlapsContent = false,
                Child = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, requestRowSpacing),
                    Children = pending.Select(request => createRequestRow(controller, request)).ToArray(),
                },
            });

            return section;
        }

        private Drawable createRequestRow(RitsuTwitchController controller, RitsuTwitchRequest request)
        {
            int beatmapId = request.BeatmapId;

            return new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = requestRowHeight,
                Masking = true,
                CornerRadius = 6,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = surface },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 10, Right = 8 },
                        ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Direction = FillDirection.Vertical,
                                    Children = new Drawable[]
                                    {
                                        new TruncatingSpriteText
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Text = request.Title,
                                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                        },
                                        new OsuSpriteText { Text = $"requested by {request.Viewer}", Colour = secondaryText, Font = OsuFont.GetFont(size: 12) },
                                    }
                                },
                                new FillFlowContainer
                                {
                                    AutoSizeAxes = Axes.Both,
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(12, 0),
                                    Padding = new MarginPadding { Left = 6 },
                                    Children = new Drawable[]
                                    {
                                        request.Hash != null
                                            ? new TextAction(FontAwesome.Solid.Plus, "Add", () => controller.Accept(beatmapId))
                                            {
                                                Colour = colours.Pink1,
                                                TooltipText = "Add to the play queue",
                                            }
                                            : new TextAction(FontAwesome.Solid.Download, "Download", () => controller.Download(beatmapId))
                                            {
                                                Colour = colours.Pink1,
                                                TooltipText = "Download this difficulty from the catalogues",
                                            },
                                        new TextAction(FontAwesome.Solid.Times, "Dismiss", () => controller.Dismiss(beatmapId)) { Colour = secondaryText },
                                    }
                                },
                            }
                        }
                    },
                }
            };
        }

        private void onListChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            // a drag reorders the list: apply the new order to the queue.
            if (syncing || e.Action != NotifyCollectionChangedAction.Move || e.OldItems?[0] is not RitsuQueueItem item)
                return;

            game.RitsuQueue.MoveTo(item.Hash, e.NewStartingIndex);
        }

        private void toggleRunning()
        {
            if (game.RitsuQueue.Running)
                game.RitsuQueue.Stop();
            else
            {
                Hide();
                game.StartRitsuQueue(songSelect);
            }
        }

        private Drawable createHeader() => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = 36,
            Masking = true,
            CornerRadius = 6,
            Shear = OsuGame.SHEAR,
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = new Color4(42, 40, 56, 255) },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Shear = -OsuGame.SHEAR,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8, 0),
                    Padding = new MarginPadding { Left = 12 },
                    Children = new Drawable[]
                    {
                        new SpriteIcon { Icon = FontAwesome.Solid.ListOl, Size = new Vector2(14), Colour = colours.Pink1, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        new OsuSpriteText { Text = "Play queue", Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        summary = new OsuSpriteText { Colour = secondaryText, Font = OsuFont.GetFont(size: 14), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        runningBadge = badge("PLAYING", colours.Blue1),
                    }
                },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Shear = -OsuGame.SHEAR,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(4, 0),
                    Padding = new MarginPadding { Right = 6 },
                    Children = new Drawable[]
                    {
                        keyHint("Tab"),
                        new IconButton
                        {
                            Icon = FontAwesome.Solid.Times,
                            Size = new Vector2(28),
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            TooltipText = "Close",
                            Action = Hide,
                        },
                    }
                },
            }
        };

        private Drawable createUpNextHeader() => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Margin = new MarginPadding { Top = spacing + 4, Bottom = 4 },
            Children = new Drawable[]
            {
                sectionLabel("Up next", Anchor.CentreLeft),
                upNextActions = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(12, 0),
                    Children = new Drawable[]
                    {
                        new TextAction(FontAwesome.Solid.Random, "Shuffle", () => game.RitsuQueue.Shuffle(new Random())) { Colour = colours.Pink1 },
                        new TextAction(FontAwesome.Solid.Trash, "Clear", () => game.RitsuQueue.Clear()) { Colour = secondaryText },
                    }
                },
            }
        };

        private Container createEmptyState() => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Masking = true,
            CornerRadius = 8,
            BorderThickness = 2,
            BorderColour = new Color4(58, 55, 80, 255),
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = background, AlwaysPresent = true },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 6),
                    Padding = new MarginPadding(16),
                    Children = new Drawable[]
                    {
                        new SpriteIcon { Icon = FontAwesome.Solid.ListOl, Size = new Vector2(24), Colour = colours.Pink1, Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre },
                        centred(new OsuSpriteText { Text = "Build your next session", Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold) }),
                        centredText("Add the selected difficulty, or right-click a difficulty and choose Add to play queue."),
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(4, 0),
                            Children = new Drawable[]
                            {
                                keyHint("Ctrl"), keyHint("Q"),
                                new OsuSpriteText { Text = "adds the selection", Colour = secondaryText, Font = OsuFont.GetFont(size: 13), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                            }
                        },
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(4, 0),
                            Children = new Drawable[]
                            {
                                keyHint("Ctrl"), keyHint("Shift"), keyHint("Q"),
                                new OsuSpriteText { Text = "plays it next", Colour = secondaryText, Font = OsuFont.GetFont(size: 13), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                            }
                        },
                    }
                },
            }
        };

        private void refreshSelectedCard()
        {
            var current = songSelect.BeatmapForQueue.Value;
            var info = current.BeatmapInfo;

            if (info.BeatmapSet == null)
            {
                selectedCard.Child = new OsuSpriteText { Text = "No difficulty selected.", Colour = secondaryText };
                return;
            }

            var queue = game.RitsuQueue;
            bool queued = queue.Contains(info);
            int position = Array.FindIndex(queue.Snapshot(), item => item.Hash == info.MD5Hash);

            selectedCard.Child = new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Masking = true,
                CornerRadius = 6,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = new Color4(47, 44, 64, 255) },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Children = new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 58,
                                Children = new Drawable[]
                                {
                                    new DelayedLoadWrapper(() => new BeatmapBackground(current) { RelativeSizeAxes = Axes.Both }, timeBeforeLoad: 0) { RelativeSizeAxes = Axes.Both },
                                    new Box { RelativeSizeAxes = Axes.Both, Colour = ColourInfo.GradientVertical(Color4.Black.Opacity(0.2f), Color4.Black.Opacity(0.75f)) },
                                    new FillFlowContainer
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Anchor = Anchor.BottomLeft,
                                        Origin = Anchor.BottomLeft,
                                        Direction = FillDirection.Vertical,
                                        Padding = new MarginPadding { Horizontal = 10, Bottom = 5 },
                                        Children = new Drawable[]
                                        {
                                            new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = info.Metadata.Title, Font = OsuFont.GetFont(size: 17, weight: FontWeight.SemiBold) },
                                            new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = info.Metadata.Artist, Font = OsuFont.GetFont(size: 13), Colour = new Color4(200, 196, 218, 255) },
                                        }
                                    },
                                }
                            },
                            difficultyLine(info, Axes.X, 10),
                            new GridContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 32,
                                Padding = new MarginPadding { Horizontal = 10, Bottom = 8 },
                                ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.Absolute, 6), new Dimension(GridSizeMode.Relative, 0.42f) },
                                Content = new[]
                                {
                                    new Drawable[]
                                    {
                                        new ShearedButton
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Height = 1,
                                            TextSize = 14,
                                            Text = queued ? $"In queue · #{position + 1} · Remove" : "Add to queue",
                                            LighterColour = queued ? new Color4(58, 55, 80, 255) : colours.Pink1,
                                            DarkerColour = queued ? new Color4(47, 44, 64, 255) : colours.Pink3,
                                            TextColour = queued ? Color4.White : colours.Pink4,
                                            Enabled = { Value = queued || queue.CanAdd(info) },
                                            Action = () =>
                                            {
                                                if (queued)
                                                    queue.Remove(info.MD5Hash);
                                                else
                                                    queue.Add(info);
                                            },
                                        },
                                        Empty(),
                                        new ShearedButton
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Height = 1,
                                            TextSize = 14,
                                            Text = "Play next",
                                            LighterColour = new Color4(58, 55, 80, 255),
                                            DarkerColour = new Color4(47, 44, 64, 255),
                                            TextColour = Color4.White,
                                            Enabled = { Value = RitsuBeatmapQueue.IsAvailable(info) && position != 0 },
                                            Action = () => game.QueueRitsuBeatmapNext(info),
                                        },
                                    }
                                }
                            },
                        }
                    },
                }
            };
        }

        /// <summary>
        /// Star rating, difficulty name and length on one line.
        /// </summary>
        private static Drawable difficultyLine(BeatmapInfo info, Axes sizeAxes, float horizontalPadding) => new GridContainer
        {
            RelativeSizeAxes = sizeAxes,
            Height = 28,
            Padding = new MarginPadding { Horizontal = horizontalPadding },
            ColumnDimensions = new[] { new Dimension(GridSizeMode.AutoSize), new Dimension(), new Dimension(GridSizeMode.AutoSize) },
            Content = new[]
            {
                new Drawable[]
                {
                    new StarRatingDisplay(new StarDifficulty(info.StarRating, 0), StarRatingDisplaySize.Small) { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                    new TruncatingSpriteText
                    {
                        RelativeSizeAxes = Axes.X,
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Padding = new MarginPadding { Horizontal = 6 },
                        Text = info.DifficultyName,
                        Font = OsuFont.GetFont(size: 14),
                    },
                    new OsuSpriteText { Text = formatLength(info.Length), Colour = secondaryText, Font = OsuFont.GetFont(size: 13), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                }
            }
        };

        internal static string formatLength(double milliseconds)
        {
            var time = TimeSpan.FromMilliseconds(milliseconds);
            return time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}" : $"{(int)time.TotalMinutes}:{time.Seconds:00}";
        }

        private static Drawable sectionLabel(string text, Anchor anchor = Anchor.TopLeft) => new OsuSpriteText
        {
            Text = text,
            Colour = secondaryText,
            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
            Anchor = anchor,
            Origin = anchor,
        };

        private static Drawable centred(Drawable drawable)
        {
            drawable.Anchor = Anchor.TopCentre;
            drawable.Origin = Anchor.TopCentre;
            return drawable;
        }

        private static Drawable centredText(string text) => new OsuTextFlowContainer(t =>
        {
            t.Font = OsuFont.GetFont(size: 13);
            t.Colour = secondaryText;
        })
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            TextAnchor = Anchor.TopCentre,
            Text = text,
        };

        private static Container keyHint(string key) => new Container
        {
            AutoSizeAxes = Axes.Both,
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Masking = true,
            CornerRadius = 4,
            BorderThickness = 1,
            BorderColour = new Color4(74, 71, 96, 255),
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = background, AlwaysPresent = true },
                new OsuSpriteText { Text = key, Font = OsuFont.GetFont(size: 12), Colour = new Color4(185, 181, 204, 255), Margin = new MarginPadding { Horizontal = 5, Vertical = 1 } },
            }
        };

        private static Container badge(string text, Color4 colour) => new Container
        {
            AutoSizeAxes = Axes.Both,
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Masking = true,
            CornerRadius = 4,
            BorderThickness = 1.5f,
            BorderColour = colour,
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Alpha = 0, AlwaysPresent = true },
                new OsuSpriteText { Text = text, Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold), Colour = colour, Margin = new MarginPadding { Horizontal = 5, Vertical = 1 } },
            }
        };

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                game.RitsuQueue.Changed -= Refresh;
                selection.UnbindAll();
                twitchEnabled.UnbindAll();

                if (twitch != null)
                    twitch.Requests.Changed -= scheduleRequestsRefresh;
            }

            base.Dispose(isDisposing);
        }

        /// <summary>
        /// A small icon and text action, for secondary actions on the list.
        /// </summary>
        private partial class TextAction : OsuClickableContainer
        {
            public TextAction(IconUsage icon, string text, Action action)
            {
                AutoSizeAxes = Axes.Both;
                Action = action;
                Child = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(4, 0),
                    Children = new Drawable[]
                    {
                        new SpriteIcon { Icon = icon, Size = new Vector2(11), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        new OsuSpriteText { Text = text, Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                    }
                };
            }

            protected override bool OnHover(HoverEvent e)
            {
                this.FadeTo(0.75f, 100);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                this.FadeTo(1, 100);
                base.OnHoverLost(e);
            }
        }

        private partial class QueueList : OsuRearrangeableListContainer<RitsuQueueItem>
        {
            private readonly OsuGame game;
            private readonly SongSelect songSelect;

            public QueueList(OsuGame game, SongSelect songSelect)
            {
                this.game = game;
                this.songSelect = songSelect;
                ListContainer.Spacing = new Vector2(0, 5);
            }

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            protected override OsuRearrangeableListItem<RitsuQueueItem> CreateOsuDrawable(RitsuQueueItem item) => new QueueRow(item, game, songSelect, colours, () => Items.IndexOf(item));
        }

        private partial class QueueRow : OsuRearrangeableListItem<RitsuQueueItem>
        {
            private readonly OsuGame game;
            private readonly SongSelect songSelect;
            private readonly Func<int> index;

            // passed in: the base item builds its content before the dependencies of this class are resolved.
            private readonly OsuColour colours;

            private Container frame = null!;
            private Box hoverBox = null!;
            private OsuSpriteText number = null!;
            private Container nextBadge = null!;
            private FillFlowContainer actions = null!;

            public QueueRow(RitsuQueueItem item, OsuGame game, SongSelect songSelect, OsuColour colours, Func<int> index)
                : base(item)
            {
                this.colours = colours;
                this.game = game;
                this.songSelect = songSelect;
                this.index = index;
                HandleColour = secondaryText;
            }

            protected override Drawable CreateContent()
            {
                var map = game.ResolveRitsuQueueBeatmap(Model.Hash);

                return frame = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 50,
                    Masking = true,
                    CornerRadius = 6,
                    BorderColour = colours.Pink1,
                    Alpha = map == null ? 0.55f : 1,
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = surface },
                        hoverBox = new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.White, Alpha = 0 },
                        new OsuClickableContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Action = () => game.SelectRitsuQueueItem(songSelect, Model.Hash),
                            TooltipText = map == null ? string.Empty : "Select in Song Select",
                        },
                        new GridContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Left = 4, Right = 8 },
                            ColumnDimensions = new[]
                            {
                                new Dimension(GridSizeMode.Absolute, 22),
                                new Dimension(GridSizeMode.Absolute, 48),
                                new Dimension(),
                                new Dimension(GridSizeMode.AutoSize),
                            },
                            Content = new[]
                            {
                                new Drawable[]
                                {
                                    number = new OsuSpriteText
                                    {
                                        Anchor = Anchor.Centre,
                                        Origin = Anchor.Centre,
                                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                    },
                                    new Container
                                    {
                                        Size = new Vector2(40),
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Masking = true,
                                        CornerRadius = 4,
                                        Children = new Drawable[]
                                        {
                                            new Box { RelativeSizeAxes = Axes.Both, Colour = new Color4(68, 68, 68, 255) },
                                            map == null
                                                ? Empty()
                                                : new DelayedLoadWrapper(() => new BeatmapBackground(game.GetRitsuQueueWorkingBeatmap(map)) { RelativeSizeAxes = Axes.Both }, timeBeforeLoad: 0)
                                                    { RelativeSizeAxes = Axes.Both },
                                        }
                                    },
                                    new FillFlowContainer
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Direction = FillDirection.Vertical,
                                        Children = new Drawable[]
                                        {
                                            new TruncatingSpriteText
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                Text = map?.Metadata.Title ?? Model.Title,
                                                Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold),
                                            },
                                            map == null
                                                ? new OsuSpriteText { Text = "Not in this library", Colour = colours.Red1, Font = OsuFont.GetFont(size: 13) }
                                                : difficultyLine(map, Axes.X, 0).With(d => d.Height = 22),
                                        }
                                    },
                                    new Container
                                    {
                                        AutoSizeAxes = Axes.Both,
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight,
                                        Padding = new MarginPadding { Left = 6 },
                                        Children = new Drawable[]
                                        {
                                            nextBadge = badge("NEXT", colours.Pink1),
                                            actions = new FillFlowContainer
                                            {
                                                AutoSizeAxes = Axes.Both,
                                                Anchor = Anchor.CentreRight,
                                                Origin = Anchor.CentreRight,
                                                Direction = FillDirection.Horizontal,
                                                Alpha = 0,
                                                Children = new Drawable[]
                                                {
                                                    map == null
                                                        ? Empty()
                                                        : new IconButton
                                                        {
                                                            Icon = FontAwesome.Solid.Play,
                                                            Size = new Vector2(26),
                                                            IconScale = new Vector2(0.75f),
                                                            TooltipText = "Play now",
                                                            Action = () => game.PlayRitsuQueueItemNow(songSelect, Model.Hash),
                                                        },
                                                    new IconButton
                                                    {
                                                        Icon = FontAwesome.Solid.Times,
                                                        Size = new Vector2(26),
                                                        IconScale = new Vector2(0.8f),
                                                        IconColour = colours.Red1,
                                                        TooltipText = "Remove",
                                                        Action = () => game.RitsuQueue.Remove(Model.Hash),
                                                    },
                                                }
                                            },
                                        }
                                    },
                                }
                            }
                        },
                    }
                };
            }

            protected override void Update()
            {
                base.Update();

                int position = index();
                bool first = position == 0;
                number.Text = (position + 1).ToString();
                number.Colour = first ? colours.Pink1 : secondaryText;
                frame.BorderThickness = first ? 1.5f : 0;
                nextBadge.Alpha = first && !IsHovered ? 1 : 0;
            }

            protected override bool OnHover(HoverEvent e)
            {
                hoverBox.FadeTo(0.06f, 100);
                actions.FadeIn(100);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                hoverBox.FadeOut(100);
                actions.FadeOut(100);
                base.OnHoverLost(e);
            }
        }
    }
}
