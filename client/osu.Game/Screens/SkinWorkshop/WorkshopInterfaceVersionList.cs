// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the interface sets, the same list in both workshops (interface sets, part 2a). The built-in sets come first, with a lock; the
    /// active set is marked. A click activates a set, a double-click renames a player's set, and the right-click menu duplicates it or
    /// deletes a player's set. The editor carries the requests out.
    /// </summary>
    public partial class WorkshopInterfaceVersionList : CompositeDrawable
    {
        public event Action<RitsuInterfaceSet>? ActivateRequested;
        public event Action? NewVersionRequested;
        public event Action<RitsuInterfaceSet, string>? RenameRequested;
        public event Action<RitsuInterfaceSet>? DuplicateRequested;
        public event Action<RitsuInterfaceSet>? DeleteConfirmed;

        [Resolved]
        private RitsuInterfaceStore store { get; set; } = null!;

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        private FillFlowContainer<WorkshopInterfaceVersionRow> flow = null!;
        private OsuScrollContainer scroll = null!;
        private OsuSpriteText summary = null!;

        public IEnumerable<WorkshopInterfaceVersionRow> Rows => flow;

        public OsuClickableContainer NewVersionButton { get; private set; } = null!;

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                scroll = new OsuScrollContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding(10),
                        Spacing = new Vector2(0, 10),
                        Children = new Drawable[]
                        {
                            WorkshopCategoryList.CreateHeader(out _, out var title, out summary, colours, FontAwesome.Solid.LayerGroup),
                            NewVersionButton = new TextAction(FontAwesome.Solid.Plus, "New set")
                            {
                                Colour = colours.Pink1,
                                TooltipText = "Copy the active set, with what is shown, into a new set and make it active",
                                Action = () => NewVersionRequested?.Invoke(),
                            },
                            flow = new FillFlowContainer<WorkshopInterfaceVersionRow>
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(0, 4),
                            },
                        },
                    },
                },
            };

            title.Text = "Sets";
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            store.Changed += onStoreChanged;
            rebuild();
        }

        private void onStoreChanged() => Scheduler.AddOnce(rebuild);

        private void rebuild()
        {
            var sets = store.Sets.Sets;

            flow.ChildrenEnumerable = sets.Select(set => new WorkshopInterfaceVersionRow(set, set.ID == store.ActiveID)
            {
                Action = () => ActivateRequested?.Invoke(set),
                Renamed = name => RenameRequested?.Invoke(set, name),
                Duplicate = () => DuplicateRequested?.Invoke(set),
                Delete = () => confirmDelete(set),
            });

            summary.Text = $"{sets.Count} sets";

            // The built-in sets fill most of the section: the active set is scrolled into view.
            ScheduleAfterChildren(() =>
            {
                if (flow.FirstOrDefault(r => r.IsActive) is WorkshopInterfaceVersionRow active)
                    ScrollIntoView(active);
            });
        }

        /// <summary>Scrolls the list so <paramref name="row"/> is shown.</summary>
        public void ScrollIntoView(WorkshopInterfaceVersionRow row, bool animated = true) => scroll.ScrollIntoView(row, animated);

        private void confirmDelete(RitsuInterfaceSet set)
        {
            if (dialogOverlay == null)
                DeleteConfirmed?.Invoke(set);
            else
                dialogOverlay.Push(new WorkshopDeleteVersionDialog(set.Name, () => DeleteConfirmed?.Invoke(set)));
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (store.IsNotNull())
                store.Changed -= onStoreChanged;
        }

        private partial class TextAction : OsuClickableContainer
        {
            public TextAction(IconUsage icon, string text)
            {
                AutoSizeAxes = Axes.Both;
                Child = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Padding = new MarginPadding { Horizontal = 4 },
                    Children = new Drawable[]
                    {
                        new SpriteIcon { Size = new Vector2(12), Icon = icon, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        new OsuSpriteText
                        {
                            Text = text,
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                        },
                    },
                };
            }
        }
    }

    /// <summary>Ritsu: one interface set in the workshops' list. A built-in set shows a lock and can only be duplicated.</summary>
    public partial class WorkshopInterfaceVersionRow : OsuClickableContainer, IHasContextMenu
    {
        public readonly RitsuInterfaceSet Set;
        public readonly bool IsActive;

        /// <summary>Whether the row shows the lock of a built-in set.</summary>
        public bool ShowsLock => Set.IsBuiltIn;

        public Action<string>? Renamed;
        public Action? Duplicate;
        public Action? Delete;

        private Box background = null!;
        private RitsuRenameText name = null!;

        public WorkshopInterfaceVersionRow(RitsuInterfaceSet set, bool active)
        {
            Set = set;
            IsActive = active;
            RelativeSizeAxes = Axes.X;
            Height = 32;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            Masking = true;
            CornerRadius = 6;

            Children = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                new SpriteIcon
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    X = 14,
                    Size = new Vector2(12),
                    Icon = IsActive ? FontAwesome.Solid.CheckCircle : FontAwesome.Regular.Circle,
                    Colour = IsActive ? colours.Pink1 : RitsuCollectionStyle.SecondaryText,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Left = 38, Right = ShowsLock ? 34 : 12 },
                    Child = name = new RitsuRenameText(OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold), 30)
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = Set.Name,
                        Committed = n => Renamed?.Invoke(n),
                    },
                },
                new SpriteIcon
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    X = -14,
                    Size = new Vector2(11),
                    Icon = FontAwesome.Solid.Lock,
                    Colour = RitsuCollectionStyle.SecondaryText,
                    Alpha = ShowsLock ? 1 : 0,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 6,
                    BorderThickness = 2,
                    BorderColour = colours.Pink1,
                    Alpha = IsActive ? 1 : 0,
                    Child = new Box { RelativeSizeAxes = Axes.Both, Alpha = 0, AlwaysPresent = true },
                },
            };

            TooltipText = (IsActive ? "The active set, shown in game" : "Click to make it the active set")
                          + (ShowsLock ? ". Ritsu's own set: saving a change makes a copy" : string.Empty);
        }

        public MenuItem[] ContextMenuItems => ShowsLock
            ? new MenuItem[] { new OsuMenuItem("Duplicate", MenuItemType.Standard, () => Duplicate?.Invoke()) }
            : new MenuItem[]
            {
                new OsuMenuItem("Rename", MenuItemType.Standard, () => name.BeginEdit()),
                new OsuMenuItem("Duplicate", MenuItemType.Standard, () => Duplicate?.Invoke()),
                new OsuMenuItem("Delete", MenuItemType.Destructive, () => Delete?.Invoke()),
            };

        protected override bool OnDoubleClick(DoubleClickEvent e)
        {
            if (!ShowsLock)
                name.BeginEdit();
            return true;
        }

        protected override bool OnHover(HoverEvent e)
        {
            updateBackground();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            updateBackground();
            base.OnHoverLost(e);
        }

        private void updateBackground() => background.FadeColour(IsHovered ? RitsuCollectionStyle.Control : RitsuCollectionStyle.Raised, 150, Easing.OutQuint);
    }

    /// <summary>Ritsu: asked before an interface set is deleted.</summary>
    public partial class WorkshopDeleteVersionDialog : DangerousActionDialog
    {
        public WorkshopDeleteVersionDialog(string name, Action delete)
        {
            BodyText = $"Delete the interface set \"{name}\"? This cannot be undone.";
            DangerousAction = delete;
        }
    }
}
