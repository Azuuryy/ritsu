// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Library;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Collections
{
    /// <summary>A collection, or one of its folders when <see cref="FolderId"/> is set.</summary>
    internal sealed record RitsuFolderNode(Guid CollectionId, Guid? FolderId);

    /// <summary>
    /// Shows collections and their nested folders as a tree. Clicking a row selects it, the chevron opens or closes it,
    /// and a folder can be dragged onto another folder (or onto its collection) of the same collection to move it there.
    /// </summary>
    internal partial class RitsuFolderTree : CompositeDrawable
    {
        private const float row_height = 30;
        private const float indent = 18;

        private readonly ManageCollectionsDialog manager;
        private readonly RitsuLibrary library;
        private readonly Bindable<RitsuFolderNode?> selection;
        private readonly FillFlowContainer<Row> rows;

        internal IEnumerable<Row> Rows => rows;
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
                Spacing = new Vector2(0, 2),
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
            var folders = library.Subgroups;
            string? hash = target.Value?.DifficultyHash;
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
                    topFolders.Length > 0, open, hash != null && collection.Hashes.Contains(hash), FontAwesome.Solid.Book));

                if (open)
                    addFolders(folders, collection.ID, collection.Hashes, null, 1, collectionMatches && filtering, hash);
            }

            if (selection.Value is { } selected && !rows.Any(r => r.Node == selected) && !isValid(selected, folders, collections.Select(c => c.ID)))
                selection.Value = null;

            updateHighlights();
        }

        private static bool isValid(RitsuFolderNode node, RitsuSubgroup[] folders, IEnumerable<Guid> collections) =>
            collections.Contains(node.CollectionId) && (node.FolderId == null || folders.Any(f => f.Id == node.FolderId && f.CollectionId == node.CollectionId));

        private bool matches(RitsuSubgroup folder) =>
            filter.Length == 0 || folder.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase);

        private void addFolders(RitsuSubgroup[] folders, Guid collectionId, HashSet<string> members, Guid? parent, int depth, bool showAll, string? hash)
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
                rows.Add(new Row(this, new RitsuFolderNode(collectionId, folder.Id), folder.Name, hashes.Count, depth, hasChildren, open,
                    hash != null && folder.Hashes.Contains(hash), open && hasChildren ? FontAwesome.Solid.FolderOpen : FontAwesome.Solid.Folder));

                if (open)
                    addFolders(folders, collectionId, members, folder.Id, depth + 1, showAll || matches(folder), hash);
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

        private void updateHighlights()
        {
            foreach (var row in rows)
                row.SetState(row.Node == selection.Value, row == dropTarget && dropTarget != dragged);
        }

        private Row? rowAt(Vector2 screenSpacePosition) => rows.FirstOrDefault(r => r.ScreenSpaceDrawQuad.Contains(screenSpacePosition));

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

        internal partial class Row : OsuClickableContainer
        {
            public readonly RitsuFolderNode Node;

            private readonly RitsuFolderTree tree;
            private readonly Box background;
            private readonly OsuSpriteText name;
            private readonly bool containsTarget;
            private bool selected;
            private bool dropHighlight;

            public Row(RitsuFolderTree tree, RitsuFolderNode node, string label, int count, int depth, bool hasChildren, bool open, bool containsTarget, IconUsage icon)
            {
                this.tree = tree;
                this.containsTarget = containsTarget;
                Node = node;
                RelativeSizeAxes = Axes.X;
                Height = row_height;
                Masking = true;
                CornerRadius = 6;
                TooltipText = node.FolderId == null ? "Collection" : "Drag onto another folder of this collection to move it";
                Action = () => tree.select(this);

                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both, Alpha = 0 },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.Y,
                        AutoSizeAxes = Axes.X,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(6, 0),
                        Padding = new MarginPadding { Left = 4 + depth * indent },
                        Children = new Drawable[]
                        {
                            new ChevronButton(hasChildren, open) { Action = () => tree.toggle(this) },
                            new SpriteIcon { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Size = new Vector2(13), Icon = icon },
                            name = new OsuSpriteText { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Text = label },
                        },
                    },
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreRight,
                        Origin = Anchor.CentreRight,
                        X = -8,
                        Text = count.ToString(),
                        Font = OsuFont.Default.With(size: 12, weight: FontWeight.SemiBold),
                        Alpha = 0.7f,
                    },
                };
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                if (containsTarget)
                    name.Colour = tree.colours.Green1;
            }

            public void SetState(bool selected, bool dropHighlight)
            {
                this.selected = selected;
                this.dropHighlight = dropHighlight;
                updateBackground();
            }

            private void updateBackground()
            {
                if (dropHighlight)
                {
                    background.Colour = tree.colours.Green3.Darken(0.4f);
                    background.Alpha = 1;
                }
                else if (selected)
                {
                    background.Colour = tree.colours.Blue3.Darken(0.45f);
                    background.Alpha = 1;
                }
                else
                {
                    background.Colour = Color4.White;
                    background.Alpha = IsHovered ? 0.07f : 0;
                }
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

            protected override bool OnDragStart(DragStartEvent e) => Node.FolderId != null;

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
