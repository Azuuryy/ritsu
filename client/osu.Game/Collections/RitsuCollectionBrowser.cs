// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Library;
using osu.Game.Localisation;
using osuTK;

namespace osu.Game.Collections
{
    /// <summary>
    /// Tree and panel layout, styled like the play queue: every collection and its nested folders on the left,
    /// the selected one's difficulties on the right. Difficulties are dragged from the right onto the tree.
    /// </summary>
    internal partial class RitsuCollectionBrowser : CompositeDrawable
    {
        private readonly RitsuFolderTree tree;
        private readonly RitsuFolderPanel panel;
        private readonly RitsuDragGhost ghost;
        private readonly OsuTextBox newCollection;
        private OsuScrollContainer treeScroll = null!;
        private Guid? pendingReveal;

        internal readonly Bindable<RitsuFolderNode?> Selection = new Bindable<RitsuFolderNode?>();

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        public RitsuCollectionBrowser(ManageCollectionsDialog manager, RitsuLibrary library)
        {
            RelativeSizeAxes = Axes.Both;
            tree = new RitsuFolderTree(manager, library, Selection);
            ghost = new RitsuDragGhost();
            panel = new RitsuFolderPanel(manager, library, Selection, tree, ghost);
            tree.NodeMenu = panel.NodeMenu;
            newCollection = new OsuTextBox
            {
                RelativeSizeAxes = Axes.X,
                Height = 40,
                PlaceholderText = CollectionsStrings.CreateNew,
                ReleaseFocusOnCommit = false,
            };
        }

        internal RitsuFolderTree Tree => tree;

        internal OsuScrollContainer TreeScroll => treeScroll;

        internal OsuTextBox NewCollectionBox => newCollection;

        internal RitsuFolderPanel Panel => panel;

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                new OsuContextMenuContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Relative, 0.4f),
                            new Dimension(GridSizeMode.Absolute, 10),
                            new Dimension(),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Masking = true,
                                    CornerRadius = 8,
                                    Children = new Drawable[]
                                    {
                                        new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                                        new GridContainer
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            RowDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                                            Content = new[]
                                            {
                                                new Drawable[]
                                                {
                                                    treeScroll = new OsuScrollContainer
                                                    {
                                                        RelativeSizeAxes = Axes.Both,
                                                        ScrollbarOverlapsContent = false,
                                                        Child = new Container
                                                        {
                                                            RelativeSizeAxes = Axes.X,
                                                            AutoSizeAxes = Axes.Y,
                                                            Padding = new MarginPadding(8),
                                                            Child = tree,
                                                        },
                                                    },
                                                },
                                                new Drawable[]
                                                {
                                                    new Container
                                                    {
                                                        RelativeSizeAxes = Axes.X,
                                                        AutoSizeAxes = Axes.Y,
                                                        Padding = new MarginPadding(8),
                                                        Child = newCollection,
                                                    },
                                                },
                                            },
                                        },
                                    },
                                },
                                Empty(),
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Masking = true,
                                    CornerRadius = 8,
                                    Children = new Drawable[]
                                    {
                                        new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Padding = new MarginPadding(10),
                                            Child = panel,
                                        },
                                    },
                                },
                            },
                        },
                    },
                },
                // the ghost's own parent has no padding, so a screen position maps directly to its position.
                new Container { RelativeSizeAxes = Axes.Both, Child = ghost },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            newCollection.OnCommit += (_, _) =>
            {
                string name = newCollection.Text.Trim();
                if (name.Length == 0)
                    return;

                var created = realm.Write(r => r.Add(new BeatmapCollection(name)).ID);
                newCollection.Text = string.Empty;
                pendingReveal = created;
                Selection.Value = new RitsuFolderNode(created, null);
            };
        }

        public string Filter
        {
            set
            {
                // a filter may hide the collection that was just added, so it is no longer revealed.
                pendingReveal = null;
                tree.Filter = value;
            }
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();
            revealPendingCollection();
        }

        /// <summary>
        /// Scrolls the tree so a collection that was just added sits in the middle of the visible part of the tree.
        /// The scroll never goes past either end of the list. Runs once the new row has been laid out.
        /// </summary>
        private void revealPendingCollection()
        {
            if (pendingReveal is not { } id)
                return;

            var row = tree.Rows.FirstOrDefault(r => r.Node.FolderId == null && r.Node.CollectionId == id);
            if (row == null || !row.IsLoaded)
                return;

            pendingReveal = null;

            double rowCentre = treeScroll.GetChildPosInContent(row, row.DrawSize / 2);
            treeScroll.ScrollTo(Math.Clamp(rowCentre - treeScroll.DisplayableContent / 2, 0, treeScroll.ScrollableExtent));
        }

        public new MarginPadding Padding
        {
            get => base.Padding;
            set => base.Padding = value;
        }
    }

    /// <summary>
    /// Follows the cursor while difficulties are dragged onto the tree: the first title, how many more are selected,
    /// and what dropping does where the cursor is.
    /// </summary>
    internal partial class RitsuDragGhost : CompositeDrawable
    {
        private OsuSpriteText title = null!;
        private OsuSpriteText more = null!;
        private OsuSpriteText action = null!;

        public RitsuDragGhost()
        {
            AutoSizeAxes = Axes.Both;
            Alpha = 0;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            InternalChild = new Container
            {
                AutoSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 6,
                BorderThickness = 1.5f,
                BorderColour = colours.Pink1,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Margin = new MarginPadding { Horizontal = 10, Vertical = 6 },
                        Children = new Drawable[]
                        {
                            new FillFlowContainer
                            {
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(6, 0),
                                Children = new Drawable[]
                                {
                                    new SpriteIcon { Icon = FontAwesome.Solid.Music, Size = new Vector2(11), Colour = colours.Pink1, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                                    title = new TruncatingSpriteText { MaxWidth = 260, Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                                },
                            },
                            more = new OsuSpriteText { Font = OsuFont.GetFont(size: 12), Colour = RitsuCollectionStyle.SecondaryText },
                            action = new OsuSpriteText { Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold), Colour = colours.Pink1 },
                        },
                    },
                },
            };
        }

        public void Begin(string firstTitle, int others, Vector2 screenSpacePosition)
        {
            title.Text = firstTitle;
            more.Text = others > 0 ? $"+{others} more selected" : string.Empty;
            more.Alpha = others > 0 ? 1 : 0;
            Move(screenSpacePosition, string.Empty);
            this.FadeTo(0.92f, 100);
        }

        public void Move(Vector2 screenSpacePosition, string description)
        {
            action.Text = description;
            action.Alpha = description.Length > 0 ? 1 : 0;
            if (Parent != null)
                Position = Parent.ToLocalSpace(screenSpacePosition) + new Vector2(14, 10);
        }

        public void End() => this.FadeOut(100);
    }
}
