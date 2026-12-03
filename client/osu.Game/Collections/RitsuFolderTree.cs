// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Library;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Collections
{
    /// <summary>A collection, or one of its folders when <see cref="FolderId"/> is set.</summary>
    internal sealed record RitsuFolderNode(Guid CollectionId, Guid? FolderId);

    /// <summary>
    /// Shows collections and their nested folders as a tree. Clicking a row selects it, the chevron opens or closes it,
    /// a double-click renames it, and a folder can be dragged onto another folder (or onto its collection) of the same collection.
    /// When the manager was opened for a difficulty, each row has buttons to add or remove that difficulty and its set.
    /// Difficulties dragged from the <see cref="RitsuFolderPanel"/> are dropped on a row.
    /// </summary>
    internal partial class RitsuFolderTree : CompositeDrawable
    {
        private const float row_height = 32;
        private const float indent = 18;
        private const float button_size = 24;

        private readonly ManageCollectionsDialog manager;
        private readonly RitsuLibrary library;
        private readonly Bindable<RitsuFolderNode?> selection;
        private readonly FillFlowContainer<Row> rows;

        internal IEnumerable<Row> Rows => rows;

        /// <summary>The right-click menu of a row, given its node and how to start renaming it.</summary>
        internal Func<RitsuFolderNode, Action, MenuItem[]>? NodeMenu;
        private readonly HashSet<Guid> expanded = new HashSet<Guid>();
        private string filter = string.Empty;
        private IDisposable? subscription;
        private IBindable<ManageCollectionsDialog.MembershipTarget?> target = null!;
        private Row? dragged;
        private Row? dropTarget;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved]
        private TextureStore textures { get; set; } = null!;

        public RitsuFolderTree(ManageCollectionsDialog manager, RitsuLibrary library, Bindable<RitsuFolderNode?> selection)
        {
            this.manager = manager;
            this.library = library;
            this.selection = selection;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            InternalChild = rows = new FillFlowContainer<Row>
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 3),
            };
        }

        public string Filter
        {
            set
            {
                filter = value.Trim();
                if (IsLoaded)
                    Refresh();
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            subscription = realm.RegisterForNotifications(r => r.All<BeatmapCollection>(), (_, _) => Scheduler.AddOnce(Refresh));
            library.Changed += onLibraryChanged;
            manager.RemovalUndone += onLibraryChanged;
            target = manager.Target.GetBoundCopy();
            target.BindValueChanged(_ => Scheduler.AddOnce(Refresh));
            selection.BindValueChanged(change =>
            {
                if (change.NewValue != null)
                    expandTo(change.NewValue);
                Scheduler.AddOnce(Refresh);
            });
            Refresh();
        }

        private void onLibraryChanged() => Schedule(() => Scheduler.AddOnce(Refresh));

        private void expandTo(RitsuFolderNode node)
        {
            expanded.Add(node.CollectionId);
            if (node.FolderId is { } folder)
            {
                foreach (var parent in RitsuFolders.Path(library.Subgroups, folder))
                    expanded.Add(parent.Id);
            }
        }

        internal void Refresh()
        {
            // a rebuild would drop a name being typed; the change shows once it is committed.
            if (rows.Any(r => r.Renaming))
                return;

            var folders = library.Subgroups;
            var collections = realm.Run(r => r.All<BeatmapCollection>().AsEnumerable()
                                              .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                                              .Select(c => (c.ID, c.Name, Hashes: c.BeatmapMD5Hashes.ToHashSet())).ToArray());

            rows.Clear();
            bool filtering = filter.Length > 0;
            foreach (var collection in collections)
            {
                bool collectionMatches = !filtering || collection.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase);
                bool anyFolderMatches = folders.Any(f => f.CollectionId == collection.ID && matches(f));
                if (!collectionMatches && !anyFolderMatches)
                    continue;

                var topFolders = RitsuFolders.Children(folders, collection.ID, null);
                bool open = filtering || expanded.Contains(collection.ID);
                rows.Add(new Row(this, new RitsuFolderNode(collection.ID, null), collection.Name, collection.Hashes.Count, 0,
                    topFolders.Length > 0, open, membership(collection.Hashes), FontAwesome.Solid.Book));

                if (open)
                    addFolders(folders, collection.ID, collection.Hashes, null, 1, collectionMatches && filtering);
            }

            if (selection.Value is { } selected && !rows.Any(r => r.Node == selected) && !isValid(selected, folders, collections.Select(c => c.ID)))
                selection.Value = null;

            updateHighlights();
        }

        /// <summary>Whether a collection or folder holding <paramref name="members"/> contains the difficulty and set the manager was opened for.</summary>
        private Membership? membership(IReadOnlySet<string> members)
        {
            if (target.Value is not { } current)
                return null;

            bool? difficulty = current.DifficultyHash == null ? null : members.Contains(current.DifficultyHash);
            int inSet = current.SetHashes.Count(members.Contains);
            return new Membership(difficulty, current.SetHashes.Length > 0 && inSet == current.SetHashes.Length, inSet > 0, current.SetHashes.Length > 0);
        }

        private static bool isValid(RitsuFolderNode node, RitsuSubgroup[] folders, IEnumerable<Guid> collections) =>
            collections.Contains(node.CollectionId) && (node.FolderId == null || folders.Any(f => f.Id == node.FolderId && f.CollectionId == node.CollectionId));

        private bool matches(RitsuSubgroup folder) =>
            filter.Length == 0 || folder.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase);

        private void addFolders(RitsuSubgroup[] folders, Guid collectionId, HashSet<string> members, Guid? parent, int depth, bool showAll)
        {
            foreach (var folder in RitsuFolders.Children(folders, collectionId, parent))
            {
                var subtree = RitsuFolders.Subtree(folders, folder.Id).ToArray();
                if (!showAll && filter.Length > 0 && !folders.Where(f => subtree.Contains(f.Id)).Any(matches))
                    continue;

                var hashes = RitsuFolders.Hashes(folders, folder.Id, true);
                hashes.IntersectWith(members);
                bool hasChildren = subtree.Length > 1;
                bool open = filter.Length > 0 || expanded.Contains(folder.Id);
                var direct = folder.Hashes.Where(members.Contains).ToHashSet();
                rows.Add(new Row(this, new RitsuFolderNode(collectionId, folder.Id), folder.Name, hashes.Count, depth, hasChildren, open,
                    membership(direct), open && hasChildren ? FontAwesome.Solid.FolderOpen : FontAwesome.Solid.Folder));

                if (open)
                    addFolders(folders, collectionId, members, folder.Id, depth + 1, showAll || matches(folder));
            }
        }

        private void toggle(Row row)
        {
            Guid id = row.Node.FolderId ?? row.Node.CollectionId;
            if (!expanded.Remove(id))
                expanded.Add(id);
            Refresh();
        }

        private void select(Row row)
        {
            Guid id = row.Node.FolderId ?? row.Node.CollectionId;
            expanded.Add(id);
            if (selection.Value == row.Node)
                Refresh();
            else
                selection.Value = row.Node;
        }

        private void rename(RitsuFolderNode node, string name)
        {
            if (node.FolderId is { } folder)
                manager.RenameFolder(folder, name);
            else
                manager.RenameCollection(node.CollectionId, name);
        }

        /// <summary>Adds or removes the difficulty (or its whole set) the manager was opened for.</summary>
        private void changeMembership(RitsuFolderNode node, bool wholeSet, bool add)
        {
            if (target.Value is not { } current)
                return;

            string[] hashes = wholeSet ? current.SetHashes : current.DifficultyHash is { } hash ? new[] { hash } : Array.Empty<string>();
            if (hashes.Length == 0)
                return;

            // removing works like Remove in the panel: the difficulty leaves the collection and all its folders.
            if (add && node.FolderId is { } folder)
                manager.AddToFolder(node.CollectionId, folder, hashes);
            else
                manager.ChangeMembership(node.CollectionId, hashes, add);
        }

        private void updateHighlights()
        {
            foreach (var row in rows)
                row.SetState(row.Node == selection.Value, row == dropTarget && dropTarget != dragged);
        }

        private Row? rowAt(Vector2 screenSpacePosition) => rows.FirstOrDefault(r => r.ScreenSpaceDrawQuad.Contains(screenSpacePosition));

        /// <summary>The collection or folder under the cursor while difficulties are dragged from the panel, highlighted as the drop target.</summary>
        internal RitsuFolderNode? TrackDifficultyDrag(Vector2? screenSpacePosition)
        {
            dragged = null;
            dropTarget = screenSpacePosition is { } position ? rowAt(position) : null;
            updateHighlights();
            return dropTarget?.Node;
        }

        private bool canDrop(Row source, Row? destination) =>
            destination != null && source.Node.FolderId is { } folder && destination.Node.CollectionId == source.Node.CollectionId
            && RitsuFolders.CanMove(library.Subgroups, folder, destination.Node.FolderId);

        private void dragTo(Row source, Vector2 position)
        {
            dragged = source;
            var candidate = rowAt(position);
            dropTarget = canDrop(source, candidate) ? candidate : null;
            updateHighlights();
        }

        private void drop(Row source, Vector2 position)
        {
            var destination = rowAt(position);
            dragged = null;
            dropTarget = null;
            if (canDrop(source, destination) && manager.MoveFolder(source.Node.FolderId!.Value, destination!.Node.FolderId))
            {
                expanded.Add(destination.Node.FolderId ?? destination.Node.CollectionId);
                selection.Value = source.Node;
            }

            Refresh();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                subscription?.Dispose();
                library.Changed -= onLibraryChanged;
                manager.RemovalUndone -= onLibraryChanged;
            }

            base.Dispose(isDisposing);
        }

        /// <param name="Difficulty">Whether the difficulty is there, or null when the manager was opened for a set only.</param>
        /// <param name="WholeSet">Whether every difficulty of the set is there.</param>
        /// <param name="AnyOfSet">Whether at least one difficulty of the set is there.</param>
        /// <param name="HasSet">Whether there is a set to add.</param>
        internal sealed record Membership(bool? Difficulty, bool WholeSet, bool AnyOfSet, bool HasSet)
        {
            public bool Contains => Difficulty ?? AnyOfSet;
        }

        internal partial class Row : OsuClickableContainer, IHasContextMenu
        {
            public readonly RitsuFolderNode Node;

            private readonly RitsuFolderTree tree;
            private readonly Membership? membership;
            private readonly string label;
            private readonly int count;
            private readonly int depth;
            private readonly bool hasChildren;
            private readonly bool open;
            private readonly IconUsage icon;

            private Box background = null!;
            private RitsuRenameText name = null!;
            private bool selected;
            private bool dropHighlight;

            internal bool Renaming => name.Editing;

            public MenuItem[] ContextMenuItems => tree.NodeMenu?.Invoke(Node, name.BeginEdit) ?? Array.Empty<MenuItem>();

            public Row(RitsuFolderTree tree, RitsuFolderNode node, string label, int count, int depth, bool hasChildren, bool open, Membership? membership, IconUsage icon)
            {
                this.tree = tree;
                this.membership = membership;
                this.label = label;
                this.count = count;
                this.depth = depth;
                this.hasChildren = hasChildren;
                this.open = open;
                this.icon = icon;
                Node = node;
                RelativeSizeAxes = Axes.X;
                Height = row_height;
                Masking = true;
                CornerRadius = 6;
                BorderColour = tree.colours.Pink1;
                TooltipText = node.FolderId == null
                    ? "Double-click to rename"
                    : "Double-click to rename. Drag onto another folder of this collection to move it";
                Action = () => tree.select(this);
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                var buttons = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(3, 0),
                };

                if (membership is { } current)
                {
                    if (current.Difficulty is { } hasDifficulty)
                    {
                        buttons.Add(membershipButton(new SpriteIcon { Icon = hasDifficulty ? FontAwesome.Solid.Minus : FontAwesome.Solid.Plus, Size = new Vector2(11) },
                            hasDifficulty ? "Remove this difficulty from the collection" : "Add this difficulty", () => tree.changeMembership(Node, false, !hasDifficulty)));
                    }

                    if (current.HasSet)
                    {
                        buttons.Add(membershipButton(new Sprite
                            {
                                Name = "Beatmap set icon",
                                Texture = tree.textures.Get(current.WholeSet ? "Ritsu/collection-set-remove" : "Ritsu/collection-set-add"),
                                Size = new Vector2(16),
                            },
                            current.WholeSet ? "Remove the beatmap set from the collection" : "Add the beatmap set", () => tree.changeMembership(Node, true, !current.WholeSet)));
                    }
                }

                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 4 + depth * indent, Right = 4 },
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 18),
                            new Dimension(GridSizeMode.Absolute, 20),
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new ChevronButton(hasChildren, open) { Action = () => tree.toggle(this) },
                                new SpriteIcon { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Size = new Vector2(13), Icon = icon },
                                name = new RitsuRenameText(OsuFont.GetFont(size: 15), row_height - 4)
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = label,
                                    Committed = newName => tree.rename(Node, newName),
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Margin = new MarginPadding { Horizontal = 6 },
                                    Text = count.ToString(),
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                    Colour = RitsuCollectionStyle.SecondaryText,
                                },
                                buttons,
                            },
                        },
                    },
                };

                updateBackground();
            }

            private Drawable membershipButton(Drawable iconDrawable, string description, Action action)
            {
                bool contains = membership?.Contains == true;
                iconDrawable.Anchor = Anchor.Centre;
                iconDrawable.Origin = Anchor.Centre;
                iconDrawable.Colour = contains ? RitsuCollectionStyle.ContainsText : tree.colours.Pink1;

                return new OsuAnimatedButton
                {
                    Name = description,
                    TooltipText = description,
                    Size = new Vector2(button_size),
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Children = new[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = contains ? RitsuCollectionStyle.ContainsControl : RitsuCollectionStyle.Control, Depth = 1 },
                        iconDrawable,
                    },
                    Action = action,
                };
            }

            public void SetState(bool selected, bool dropHighlight)
            {
                this.selected = selected;
                this.dropHighlight = dropHighlight;
                updateBackground();
            }

            private void updateBackground()
            {
                if (background == null)
                    return;

                BorderThickness = selected || dropHighlight ? 1.5f : 0;
                name.TextColour = selected ? tree.colours.Pink1 : Color4.White;

                if (dropHighlight)
                    background.Colour = RitsuCollectionStyle.DropTarget;
                else if (membership?.Contains == true)
                    background.Colour = RitsuCollectionStyle.Contains;
                else
                    background.Colour = IsHovered || selected ? RitsuCollectionStyle.Raised : RitsuCollectionStyle.Surface;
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

            protected override bool OnDoubleClick(DoubleClickEvent e)
            {
                name.BeginEdit();
                return true;
            }

            protected override bool OnDragStart(DragStartEvent e) => Node.FolderId != null && !Renaming;

            protected override void OnDrag(DragEvent e) => tree.dragTo(this, e.ScreenSpaceMousePosition);

            protected override void OnDragEnd(DragEndEvent e) => tree.drop(this, e.ScreenSpaceMousePosition);
        }

        private partial class ChevronButton : OsuClickableContainer
        {
            public ChevronButton(bool hasChildren, bool open)
            {
                Anchor = Anchor.CentreLeft;
                Origin = Anchor.CentreLeft;
                Size = new Vector2(16, row_height);
                Alpha = hasChildren ? 1 : 0;
                Enabled.Value = hasChildren;
                Child = new SpriteIcon
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(10),
                    Icon = open ? FontAwesome.Solid.ChevronDown : FontAwesome.Solid.ChevronRight,
                };
            }

            // only take the click when the row has something to open, so the row itself still gets selected otherwise.
            public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => Enabled.Value && base.ReceivePositionalInputAt(screenSpacePos);
        }
    }
}
