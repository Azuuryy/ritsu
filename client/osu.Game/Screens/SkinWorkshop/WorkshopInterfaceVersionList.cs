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
    /// Ritsu: the interface versions of the Gameplay tab (Skin Workshop interfaces, part 1). The active one is marked; a click activates
    /// a version, a double-click renames it, and the right-click menu duplicates or deletes it. The tab carries the requests out.
    /// </summary>
    public partial class WorkshopInterfaceVersionList : CompositeDrawable
    {
        public event Action<RitsuInterfaceVersion>? ActivateRequested;
        public event Action? NewVersionRequested;
        public event Action<RitsuInterfaceVersion, string>? RenameRequested;
        public event Action<RitsuInterfaceVersion>? DuplicateRequested;
        public event Action<RitsuInterfaceVersion>? DeleteConfirmed;

        [Resolved]
        private RitsuInterfaceStore store { get; set; } = null!;

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        private FillFlowContainer<WorkshopInterfaceVersionRow> flow = null!;
        private OsuSpriteText summary = null!;
        private OsuSpriteText emptyText = null!;

        public IEnumerable<WorkshopInterfaceVersionRow> Rows => flow;

        public OsuClickableContainer NewVersionButton { get; private set; } = null!;

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                new OsuScrollContainer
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
                            NewVersionButton = new TextAction(FontAwesome.Solid.Plus, "New version")
                            {
                                Colour = colours.Pink1,
                                TooltipText = "Copy what is shown into a new version and make it active",
                                Action = () => NewVersionRequested?.Invoke(),
                            },
                            emptyText = new OsuSpriteText
                            {
                                Text = "No version yet: the skin's layout is shown",
                                Font = OsuFont.GetFont(size: 14),
                                Colour = RitsuCollectionStyle.SecondaryText,
                            },
                            flow = new FillFlowContainer<WorkshopInterfaceVersionRow>
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(0, 5),
                            },
                        },
                    },
                },
            };

            title.Text = "Interfaces";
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
            flow.ChildrenEnumerable = store.Versions.Select(version => new WorkshopInterfaceVersionRow(version, version.ID == store.ActiveID)
            {
                Action = () => ActivateRequested?.Invoke(version),
                Renamed = name => RenameRequested?.Invoke(version, name),
                Duplicate = () => DuplicateRequested?.Invoke(version),
                Delete = () => confirmDelete(version),
            });

            summary.Text = store.Versions.Count == 1 ? "1 version" : $"{store.Versions.Count} versions";
            emptyText.Alpha = store.Versions.Count == 0 ? 1 : 0;
        }

        private void confirmDelete(RitsuInterfaceVersion version)
        {
            if (dialogOverlay == null)
                DeleteConfirmed?.Invoke(version);
            else
                dialogOverlay.Push(new WorkshopDeleteVersionDialog(version.Name, () => DeleteConfirmed?.Invoke(version)));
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

    /// <summary>Ritsu: one interface version in the Gameplay tab's list.</summary>
    public partial class WorkshopInterfaceVersionRow : OsuClickableContainer, IHasContextMenu
    {
        public readonly RitsuInterfaceVersion Version;
        public readonly bool IsActive;

        public Action<string>? Renamed;
        public Action? Duplicate;
        public Action? Delete;

        private Box background = null!;
        private RitsuRenameText name = null!;

        public WorkshopInterfaceVersionRow(RitsuInterfaceVersion version, bool active)
        {
            Version = version;
            IsActive = active;
            RelativeSizeAxes = Axes.X;
            Height = 40;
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
                    Padding = new MarginPadding { Left = 38, Right = 12 },
                    Child = name = new RitsuRenameText(OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold), 30)
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = Version.Name,
                        Committed = n => Renamed?.Invoke(n),
                    },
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

            TooltipText = IsActive ? "The active interface, shown in game" : "Click to make it the active interface";
        }

        public MenuItem[] ContextMenuItems => new MenuItem[]
        {
            new OsuMenuItem("Rename", MenuItemType.Standard, () => name.BeginEdit()),
            new OsuMenuItem("Duplicate", MenuItemType.Standard, () => Duplicate?.Invoke()),
            new OsuMenuItem("Delete", MenuItemType.Destructive, () => Delete?.Invoke()),
        };

        protected override bool OnDoubleClick(DoubleClickEvent e)
        {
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

    /// <summary>Ritsu: asked before an interface version is deleted.</summary>
    public partial class WorkshopDeleteVersionDialog : DangerousActionDialog
    {
        public WorkshopDeleteVersionDialog(string name, Action delete)
        {
            BodyText = $"Delete the interface \"{name}\"? This cannot be undone.";
            DangerousAction = delete;
        }
    }
}
