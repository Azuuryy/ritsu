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
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Library;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Rulesets.UI;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Collections
{
    /// <summary>
    /// Shows the collection or folder selected in a <see cref="RitsuFolderTree"/>, laid out like the play queue:
    /// a header (double-click the name to rename it), its actions, a search, and its difficulties.
    /// Difficulties are selected with a click (Ctrl and Shift add to the selection), opened with a double-click or the right-click menu,
    /// and dragged onto a collection or folder of the tree to move them there (or to copy them to another collection; Ctrl moves them).
    /// </summary>
    internal partial class RitsuFolderPanel : CompositeDrawable
    {
        private const int page_size = 100;

        private readonly ManageCollectionsDialog manager;
        private readonly RitsuLibrary library;
        private readonly Bindable<RitsuFolderNode?> selection;
        private readonly RitsuFolderTree tree;
        private readonly RitsuDragGhost ghost;

        private OsuSpriteText placeholder = null!;
        private GridContainer content = null!;
        private SpriteIcon titleIcon = null!;
        private OsuSpriteText titlePath = null!;
        private RitsuRenameText title = null!;
        private OsuSpriteText summary = null!;
        private TextAction newFolder = null!;
        private TextAction undo = null!;
        private TextAction delete = null!;
        private BasicSearchTextBox search = null!;
        private OsuCheckbox exclusive = null!;
        private OsuCheckbox includeSubfolders = null!;
        private OsuTextFlowContainer exclusiveNote = null!;
        private FillFlowContainer rows = null!;

        private readonly HashSet<string> selected = new HashSet<string>();
        private Entry[] entries = Array.Empty<Entry>();
        private Entry[] visible = Array.Empty<Entry>();
        private string? anchorHash;
        private int visibleLimit = page_size;
        private bool refreshing;
        private RitsuFolderNode? shownNode;
        private IDisposable? subscription;
        private string[] dragged = Array.Empty<string>();

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private IDialogOverlay? dialogs { get; set; }

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        public RitsuFolderPanel(ManageCollectionsDialog manager, RitsuLibrary library, Bindable<RitsuFolderNode?> selection, RitsuFolderTree tree, RitsuDragGhost ghost)
        {
            this.manager = manager;
            this.library = library;
            this.selection = selection;
            this.tree = tree;
            this.ghost = ghost;
            RelativeSizeAxes = Axes.Both;
        }

        /// <summary>The difficulties listed, in order.</summary>
        internal IEnumerable<MapRow> MapRows => rows.OfType<MapRow>();

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                placeholder = new OsuSpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Text = "Select a collection or folder",
                    Colour = RitsuCollectionStyle.SecondaryText,
                },
                content = new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    RowDimensions = new[]
                    {
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(),
                    },
                    Content = new[]
                    {
                        new Drawable[] { createHeader() },
                        new Drawable[] { createActions() },
                        new Drawable[] { createFilters() },
                        new Drawable[]
                        {
                            exclusiveNote = new OsuTextFlowContainer(t =>
                            {
                                t.Font = OsuFont.GetFont(size: 13);
                                t.Colour = RitsuCollectionStyle.SecondaryText;
                            })
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Padding = new MarginPadding { Horizontal = 4, Bottom = 6 },
                            },
                        },
                        new Drawable[]
                        {
                            new OsuScrollContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                ScrollbarOverlapsContent = false,
                                Child = rows = new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 5),
                                },
                            },
                        },
                    },
                },
            };
        }

        private Drawable createHeader() => new HeaderArea
        {
            RelativeSizeAxes = Axes.X,
            Height = 36,
            Masking = true,
            CornerRadius = 6,
            Shear = OsuGame.SHEAR,
            TooltipText = "Double-click to rename",
            DoubleClicked = () => title.BeginEdit(),
            Menu = () => selection.Value is { } node ? NodeMenu(node, title.BeginEdit) : Array.Empty<MenuItem>(),
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Shear = -OsuGame.SHEAR,
                    Padding = new MarginPadding { Horizontal = 14 },
                    ColumnDimensions = new[]
                    {
                        new Dimension(GridSizeMode.Absolute, 24),
                        new Dimension(GridSizeMode.AutoSize, maxSize: 220),
                        new Dimension(),
                        new Dimension(GridSizeMode.AutoSize),
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            titleIcon = new SpriteIcon { Size = new Vector2(14), Colour = colours.Pink1, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                            titlePath = new TruncatingSpriteText
                            {
                                MaxWidth = 220,
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Font = OsuFont.GetFont(size: 15),
                                Colour = RitsuCollectionStyle.SecondaryText,
                            },
                            title = new RitsuRenameText(OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold), 30)
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Committed = rename,
                            },
                            summary = new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Margin = new MarginPadding { Left = 10 },
                                Font = OsuFont.GetFont(size: 14),
                                Colour = RitsuCollectionStyle.SecondaryText,
                            },
                        },
                    },
                },
            },
        };

        private Drawable createActions() => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Padding = new MarginPadding { Horizontal = 6, Vertical = 10 },
            Children = new Drawable[]
            {
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(16, 0),
                    Children = new Drawable[]
                    {
                        newFolder = new TextAction(FontAwesome.Solid.FolderPlus, "New folder", createFolder) { Colour = colours.Pink1 },
                        new TextAction(FontAwesome.Solid.ListOl, "Add to queue", addAllToQueue)
                        {
                            Colour = RitsuCollectionStyle.SecondaryText,
                            TooltipText = "Add these difficulties to the end of the play queue",
                        },
                        undo = new TextAction(FontAwesome.Solid.Undo, "Undo", manager.UndoRemoval)
                        {
                            Colour = RitsuCollectionStyle.SecondaryText,
                            TooltipText = "Undo the last change",
                            Alpha = 0,
                        },
                    },
                },
                delete = new TextAction(FontAwesome.Solid.Trash, "Delete", deleteShown)
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Colour = colours.Red1,
                },
            },
        };

        private Drawable createFilters() => new GridContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Padding = new MarginPadding { Bottom = 6 },
            ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize), new Dimension(GridSizeMode.AutoSize) },
            RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
            Content = new[]
            {
                new Drawable[]
                {
                    search = new BasicSearchTextBox { RelativeSizeAxes = Axes.X, Height = 32, PlaceholderText = "Find difficulties" },
                    includeSubfolders = new OsuCheckbox(false)
                    {
                        RelativeSizeAxes = Axes.None,
                        Width = 150,
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Margin = new MarginPadding { Left = 12 },
                        LabelText = "Include subfolders",
                        Current = { Value = true },
                    },
                    new TooltipArea
                    {
                        AutoSizeAxes = Axes.Both,
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Margin = new MarginPadding { Left = 12 },
                        TooltipText = "Keep each difficulty in only one folder below this one: placing it in a folder takes it out of the others",
                        Child = exclusive = new OsuCheckbox(false)
                        {
                            RelativeSizeAxes = Axes.None,
                            Width = 140,
                            LabelText = "One folder only",
                        },
                    },
                },
            },
        };

        protected override void LoadComplete()
        {
            base.LoadComplete();
            selection.BindValueChanged(_ => Scheduler.AddOnce(Refresh));
            library.Changed += onExternalChange;
            manager.RemovalUndone += onExternalChange;
            subscription = realm.RegisterForNotifications(r => r.All<BeatmapCollection>(), (_, _) => Scheduler.AddOnce(Refresh));
            search.Current.ValueChanged += _ =>
            {
                visibleLimit = page_size;
                refreshRows();
            };
            includeSubfolders.Current.ValueChanged += _ =>
            {
                if (!refreshing)
                    refreshDifficulties();
            };
            exclusive.Current.ValueChanged += change =>
            {
                if (!refreshing && selection.Value is { } node)
                    manager.SetExclusive(node.FolderId ?? node.CollectionId, change.NewValue);
            };
            Refresh();
        }

        protected override void Update()
        {
            base.Update();
            undo.Alpha = manager.CanUndo ? 1 : 0;
        }

        private void onExternalChange() => Schedule(() => Scheduler.AddOnce(Refresh));

        internal void Refresh()
        {
            var node = selection.Value;
            string? collectionName = node == null ? null : realm.Run(r => r.Find<BeatmapCollection>(node.CollectionId)?.Name);
            var folders = library.Subgroups;
            var folder = node?.FolderId is { } id ? folders.FirstOrDefault(f => f.Id == id) : null;
            if (node == null || collectionName == null || (node.FolderId != null && folder == null))
            {
                placeholder.Alpha = 1;
                content.Alpha = 0;
                shownNode = null;
                return;
            }

            placeholder.Alpha = 0;
            content.Alpha = 1;
            refreshing = true;
            try
            {
                var path = folder == null ? Array.Empty<RitsuSubgroup>() : RitsuFolders.Path(folders, folder.Id);
                titleIcon.Icon = folder == null ? FontAwesome.Solid.Book : FontAwesome.Solid.FolderOpen;
                titlePath.Text = folder == null ? string.Empty : string.Concat(path.SkipLast(1).Select(f => f.Name).Prepend(collectionName).Select(n => n + "  ›  "));
                if (!title.Editing)
                    title.Text = folder?.Name ?? collectionName;

                Guid key = node.FolderId ?? node.CollectionId;
                var exclusiveIds = library.ExclusiveFolders.ToHashSet();
                exclusive.Current.Value = exclusiveIds.Contains(key);
                string note = exclusiveNoteText(folders, exclusiveIds, node, key);
                exclusiveNote.Text = note;
                exclusiveNote.Alpha = note.Length == 0 ? 0 : 1;

                includeSubfolders.Alpha = folder == null ? 0 : 1;
                newFolder.Text = folder == null ? "New folder" : "New subfolder";
                delete.TooltipText = folder == null ? "Delete this collection" : "Delete this folder";

                if (node != shownNode)
                {
                    search.Text = string.Empty;
                    selected.Clear();
                    anchorHash = null;
                    visibleLimit = page_size;
                    shownNode = node;
                }
            }
            finally
            {
                refreshing = false;
            }

            refreshDifficulties();
        }

        private static string exclusiveNoteText(RitsuSubgroup[] folders, IReadOnlySet<Guid> exclusiveIds, RitsuFolderNode node, Guid key)
        {
            if (node.FolderId is { } folder && RitsuFolders.ExclusiveRoot(folders, exclusiveIds, folder) is { } root && root != key)
                return "An enclosing folder keeps each difficulty in one place: adding a difficulty here removes it from its other folders.";
            if (!exclusiveIds.Contains(key))
                return string.Empty;

            int duplicates = RitsuFolders.Duplicates(folders, key);
            return duplicates == 0
                ? string.Empty
                : $"{duplicates} difficulties are already in several folders. They stay there until you place them again; each new placement replaces the older ones.";
        }

        private void rename(string name)
        {
            if (selection.Value is not { } node)
                return;

            if (node.FolderId is { } folder)
                manager.RenameFolder(folder, name);
            else
                manager.RenameCollection(node.CollectionId, name);
        }

        private void createFolder()
        {
            if (selection.Value is { } node)
                createFolder(node);
        }

        private void createFolder(RitsuFolderNode node)
        {
            string heading = node.FolderId == null ? "New folder" : "New subfolder";
            dialogs?.Push(new RitsuInputDialog(heading, string.Empty, name =>
            {
                if (name.Length == 0)
                    return "Enter a name.";
                if (manager.CreateFolder(node.CollectionId, node.FolderId, name) is { } created)
                    selection.Value = new RitsuFolderNode(node.CollectionId, created.Id);
                return null;
            }));
        }

        private void deleteShown()
        {
            if (selection.Value is { } node)
                deleteNode(node);
        }

        private void deleteNode(RitsuFolderNode node)
        {
            if (node.FolderId is { } folder)
            {
                deleteFolder(folder);
                return;
            }

            var live = realm.Run(r => r.Find<BeatmapCollection>(node.CollectionId)?.ToLive(realm));
            if (live == null)
                return;
            if (live.PerformRead(c => c.BeatmapMD5Hashes.Count) == 0)
                manager.DeleteCollection(node.CollectionId);
            else
                dialogs?.Push(new DeleteCollectionDialog(live, () => manager.DeleteCollection(node.CollectionId)));
        }

        private void deleteFolder(Guid id)
        {
            var folders = library.Subgroups;
            var folder = folders.FirstOrDefault(f => f.Id == id);
            if (folder == null)
                return;

            bool hasContent = folder.Hashes.Length > 0 || RitsuFolders.Children(folders, folder.CollectionId, id).Length > 0;
            Guid? parent = RitsuFolders.EffectiveParent(folders, folder);
            void delete(bool keepContent)
            {
                manager.DeleteFolder(id, keepContent);
                selection.Value = new RitsuFolderNode(folder.CollectionId, parent);
            }

            if (!hasContent)
                delete(false);
            else
                dialogs?.Push(new RitsuDeleteFolderDialog(folder.Name, parent == null, delete));
        }

        private void refreshDifficulties()
        {
            if (selection.Value is not { } node)
                return;

            var folders = library.Subgroups;
            var collectionFolders = folders.Where(f => f.CollectionId == node.CollectionId && f.Id != node.FolderId).ToArray();
            var folderHashes = node.FolderId is { } id ? RitsuFolders.Hashes(folders, id, includeSubfolders.Current.Value) : null;
            entries = realm.Run(r =>
            {
                var hashes = r.Find<BeatmapCollection>(node.CollectionId)?.BeatmapMD5Hashes.AsEnumerable() ?? Enumerable.Empty<string>();
                if (folderHashes != null)
                    hashes = hashes.Where(folderHashes.Contains);

                return hashes.Distinct().Select(hash =>
                {
                    var map = r.All<BeatmapInfo>().Where(b => b.MD5Hash == hash).AsEnumerable().OrderBy(b => b.Hidden).FirstOrDefault();
                    var inFolders = collectionFolders.Where(f => f.Hashes.Contains(hash)).Select(f => f.Name).ToArray();
                    string? tag = inFolders.Length switch
                    {
                        0 => null,
                        1 => inFolders[0],
                        _ => $"{inFolders[0]} +{inFolders.Length - 1}",
                    };

                    return map == null
                        ? new Entry(hash, $"Unavailable difficulty · {hash}", string.Empty, string.Empty, 0, 0, false, false, tag)
                        : new Entry(hash, map.Metadata.Title, map.Metadata.Artist, map.DifficultyName, map.StarRating, map.Length, true, !map.Hidden, tag);
                }).OrderBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(e => e.Stars).ToArray();
            });

            int count = entries.Length;
            summary.Text = $"{count} {(count == 1 ? "map" : "maps")}";
            selected.IntersectWith(entries.Select(e => e.Hash));
            refreshRows();
        }

        private void refreshRows()
        {
            rows.Clear();
            string term = search.Text.Trim();
            var filtered = term.Length == 0 ? entries : entries.Where(e => e.Matches(term)).ToArray();
            visible = filtered.Take(visibleLimit).ToArray();

            foreach (var entry in visible)
                rows.Add(new MapRow(this, entry));

            if (filtered.Length > visibleLimit)
            {
                rows.Add(new TextAction(FontAwesome.Solid.ChevronDown, "Show more difficulties", () =>
                {
                    visibleLimit += page_size;
                    refreshRows();
                })
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Margin = new MarginPadding { Vertical = 6 },
                    Colour = colours.Pink1,
                });
            }

            if (entries.Length == 0)
                rows.Add(emptyText("No difficulties here yet. Drag difficulties onto a collection or folder on the left to place them."));
            else if (filtered.Length == 0)
                rows.Add(emptyText("No difficulty matches this search."));

            updateRowStates();
        }

        private Drawable emptyText(string text) => new OsuTextFlowContainer(t =>
        {
            t.Font = OsuFont.GetFont(size: 14);
            t.Colour = RitsuCollectionStyle.SecondaryText;
        })
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            TextAnchor = Anchor.TopCentre,
            Margin = new MarginPadding { Top = 20 },
            Text = text,
        };

        private void updateRowStates()
        {
            foreach (var row in MapRows)
                row.Selected = selected.Contains(row.Entry.Hash);
        }

        private void click(MapRow row, bool control, bool shift)
        {
            string hash = row.Entry.Hash;
            if (shift && anchorHash != null && Array.FindIndex(visible, e => e.Hash == anchorHash) is var from and >= 0)
            {
                int to = Array.FindIndex(visible, e => e.Hash == hash);
                if (!control)
                    selected.Clear();
                for (int i = Math.Min(from, to); i <= Math.Max(from, to); i++)
                    selected.Add(visible[i].Hash);
            }
            else if (control)
            {
                if (!selected.Remove(hash))
                    selected.Add(hash);
                anchorHash = hash;
            }
            else
            {
                selected.Clear();
                selected.Add(hash);
                anchorHash = hash;
            }

            updateRowStates();
        }

        /// <summary>The difficulties an action on <paramref name="row"/> applies to: the whole selection when the row is part of it.</summary>
        private string[] targetsOf(MapRow row) =>
            selected.Contains(row.Entry.Hash) ? visible.Select(e => e.Hash).Where(selected.Contains).ToArray() : new[] { row.Entry.Hash };

        private BeatmapInfo? resolve(string hash) => game?.ResolveRitsuQueueBeatmap(hash);

        private void goTo(string hash)
        {
            if (game == null || resolve(hash) is not { } map)
                return;

            manager.Hide();
            if (selection.Value is { } node)
                game.GoToRitsuCollectionBeatmap(node.CollectionId, map);
            else
                game.GoToRitsuBeatmap(map);
        }

        private void playNow(string hash)
        {
            if (game == null || resolve(hash) is not { } map)
                return;

            manager.Hide();
            if (selection.Value is { } node)
                game.ApplyRitsuCollectionMods(node.CollectionId, map.MD5Hash);
            game.PlayRitsuBeatmapNow(map);
        }

        private void addAllToQueue() => game?.AddToRitsuQueue(entries.Select(e => e.Hash));

        /// <summary>The difficulties of a collection, or of a folder and its subfolders, sorted like the list.</summary>
        private string[] hashesOf(RitsuFolderNode node)
        {
            var folderHashes = node.FolderId is { } id ? RitsuFolders.Hashes(library.Subgroups, id, true) : null;
            return realm.Run(r =>
            {
                var hashes = r.Find<BeatmapCollection>(node.CollectionId)?.BeatmapMD5Hashes.AsEnumerable() ?? Enumerable.Empty<string>();
                return (folderHashes == null ? hashes : hashes.Where(folderHashes.Contains)).Distinct().ToArray();
            });
        }

        /// <summary>
        /// The right-click menu of a collection or folder, in the tree or in the header. <paramref name="rename"/> starts renaming it where it was clicked.
        /// </summary>
        internal MenuItem[] NodeMenu(RitsuFolderNode node, Action rename) => new MenuItem[]
        {
            new OsuMenuItem("Rename", MenuItemType.Standard, rename),
            new OsuMenuItem(node.FolderId == null ? "New folder" : "New subfolder", MenuItemType.Standard, () => createFolder(node)),
            new OsuMenuItem("Add to play queue", MenuItemType.Standard, game != null ? () => game.AddToRitsuQueue(sorted(node)) : null),
            new OsuMenuItem(node.FolderId == null ? "Delete collection" : "Delete folder", MenuItemType.Destructive, () => deleteNode(node)),
        };

        private string[] sorted(RitsuFolderNode node) => node == selection.Value ? entries.Select(e => e.Hash).ToArray() : hashesOf(node);

        private void remove(IReadOnlyCollection<string> hashes)
        {
            if (selection.Value is not { } node || hashes.Count == 0)
                return;

            // like a file explorer, a difficulty removed from a folder leaves the collection and all its folders;
            // dragging it onto the collection in the tree takes it out of a folder only.
            manager.RemoveMembers(node.CollectionId, null, hashes);
            selected.ExceptWith(hashes);
            Refresh();
        }

        private MenuItem[] menuFor(MapRow row)
        {
            string[] targets = targetsOf(row);
            bool available = row.Entry.Available && game != null;
            string count = targets.Length > 1 ? $" {targets.Length} difficulties" : string.Empty;

            return new MenuItem[]
            {
                new OsuMenuItem("Go to map", MenuItemType.Highlighted, available ? () => goTo(row.Entry.Hash) : null),
                new OsuMenuItem("Play now", MenuItemType.Standard, available ? () => playNow(row.Entry.Hash) : null),
                library.GetCollectionMods(selection.Value?.CollectionId ?? Guid.Empty, row.Entry.Hash) is { } savedMods
                    ? new OsuMenuItem(SongSelectStrings.UseTheseMods, MenuItemType.Standard, () => game?.ApplyRitsuCollectionMods(savedMods.CollectionId, row.Entry.Hash))
                    : null!,
                new OsuMenuItem($"Add{count} to play queue", MenuItemType.Standard, game != null ? () => game.AddToRitsuQueue(targets) : null),
                new OsuMenuItem($"Remove{count} from collection", MenuItemType.Destructive, () => remove(targets)),
            }.Where(item => item != null).ToArray();
        }

        private void beginDrag(MapRow row, Vector2 position)
        {
            if (!selected.Contains(row.Entry.Hash))
            {
                selected.Clear();
                selected.Add(row.Entry.Hash);
                anchorHash = row.Entry.Hash;
                updateRowStates();
            }

            dragged = targetsOf(row);
            ghost.Begin(row.Entry.Title, dragged.Length - 1, position);
        }

        private void drag(Vector2 position, bool control)
        {
            var target = tree.TrackDifficultyDrag(position);
            ghost.Move(position, dropDescription(target, control));
        }

        private void endDrag(Vector2 position, bool control)
        {
            var target = tree.TrackDifficultyDrag(position);
            tree.TrackDifficultyDrag(null);
            ghost.End();

            string[] hashes = dragged;
            dragged = Array.Empty<string>();
            if (target == null || selection.Value is not { } source || hashes.Length == 0 || isSamePlace(source, target))
                return;

            if (target.CollectionId == source.CollectionId)
                manager.MoveMembers(source.CollectionId, source.FolderId, target.FolderId, hashes, includeSubfolders.Current.Value);
            else
                manager.CopyMembers(target.CollectionId, target.FolderId, hashes, source.CollectionId, control);

            selected.Clear();
            Refresh();
        }

        private bool isSamePlace(RitsuFolderNode source, RitsuFolderNode target) =>
            source.CollectionId == target.CollectionId && source.FolderId == target.FolderId;

        private string dropDescription(RitsuFolderNode? target, bool control)
        {
            if (target == null || selection.Value is not { } source || isSamePlace(source, target))
                return string.Empty;
            if (target.CollectionId == source.CollectionId)
                return "Move here";

            return control ? "Move to this collection" : "Copy to this collection · hold Ctrl to move";
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                subscription?.Dispose();
                library.Changed -= onExternalChange;
                manager.RemovalUndone -= onExternalChange;
            }

            base.Dispose(isDisposing);
        }

        /// <summary>
        /// A difficulty of the list. <c>InLibrary</c> says whether it is in this library at all,
        /// <c>Available</c> whether it can be shown and played (in the library and not hidden).
        /// </summary>
        internal sealed record Entry(string Hash, string Title, string Artist, string Difficulty, double Stars, double Length, bool InLibrary, bool Available, string? FolderTag)
        {
            public bool Matches(string term) =>
                Title.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || Artist.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || Difficulty.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || (FolderTag?.Contains(term, StringComparison.CurrentCultureIgnoreCase) ?? false);
        }

        /// <summary>A difficulty of the list, shown like a play queue row.</summary>
        internal partial class MapRow : OsuClickableContainer, IHasContextMenu
        {
            public readonly Entry Entry;

            private readonly RitsuFolderPanel panel;
            private Container frame = null!;
            private Box background = null!;
            private Box hoverBox = null!;
            private FillFlowContainer actions = null!;
            private bool selected;

            public MapRow(RitsuFolderPanel panel, Entry entry)
            {
                this.panel = panel;
                Entry = entry;
                RelativeSizeAxes = Axes.X;
                Height = 50;
            }

            public bool Selected
            {
                get => selected;
                set
                {
                    selected = value;
                    if (IsLoaded)
                        updateState();
                }
            }

            public MenuItem[] ContextMenuItems => panel.menuFor(this);

            [BackgroundDependencyLoader]
            private void load()
            {
                var game = panel.game;
                var colours = panel.colours;

                Child = frame = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 6,
                    BorderColour = colours.Pink1,
                    Alpha = Entry.Available ? 1 : 0.55f,
                    Children = new Drawable[]
                    {
                        background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                        hoverBox = new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.White, Alpha = 0 },
                        new GridContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Left = 5, Right = 8 },
                            ColumnDimensions = new[]
                            {
                                new Dimension(GridSizeMode.Absolute, 48),
                                new Dimension(),
                                new Dimension(GridSizeMode.AutoSize),
                            },
                            Content = new[]
                            {
                                new Drawable[]
                                {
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
                                            !Entry.Available || game == null
                                                ? Empty()
                                                : new DelayedLoadWrapper(() => game.ResolveRitsuQueueBeatmap(Entry.Hash) is { } map
                                                    ? new BeatmapBackground(game.GetRitsuQueueWorkingBeatmap(map)) { RelativeSizeAxes = Axes.Both }
                                                    : Empty(), timeBeforeLoad: 0) { RelativeSizeAxes = Axes.Both },
                                        },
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
                                            titleLine(),
                                            !Entry.InLibrary
                                                ? new OsuSpriteText { Text = "Not in this library", Colour = colours.Red1, Font = OsuFont.GetFont(size: 13) }
                                                : difficultyLine(),
                                        },
                                    },
                                    // the hover actions follow the folder tag, which moves left when they appear.
                                    new FillFlowContainer
                                    {
                                        AutoSizeAxes = Axes.Both,
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight,
                                        Direction = FillDirection.Horizontal,
                                        Spacing = new Vector2(4, 0),
                                        Padding = new MarginPadding { Left = 6 },
                                        Children = new Drawable[]
                                        {
                                            Entry.FolderTag == null ? Empty() : folderTag(Entry.FolderTag),
                                            actions = new FillFlowContainer
                                            {
                                                AutoSizeAxes = Axes.Both,
                                                Anchor = Anchor.CentreLeft,
                                                Origin = Anchor.CentreLeft,
                                                Direction = FillDirection.Horizontal,
                                                Alpha = 0,
                                                Children = new Drawable[]
                                                {
                                                    !Entry.Available || game == null
                                                        ? Empty()
                                                        : new IconButton
                                                        {
                                                            Icon = FontAwesome.Solid.ArrowRight,
                                                            Size = new Vector2(26),
                                                            IconScale = new Vector2(0.75f),
                                                            TooltipText = "Go to map",
                                                            Action = () => panel.goTo(Entry.Hash),
                                                        },
                                                    new IconButton
                                                    {
                                                        Icon = FontAwesome.Solid.Times,
                                                        Size = new Vector2(26),
                                                        IconScale = new Vector2(0.8f),
                                                        IconColour = colours.Red1,
                                                        TooltipText = "Remove from collection",
                                                        Action = () => panel.remove(new[] { Entry.Hash }),
                                                    },
                                                },
                                            },
                                        },
                                    },
                                },
                            },
                        },
                    },
                };

                updateState();
            }

            /// <summary>The title, with the saved mods at its end. The title truncates first so the mods stay visible.</summary>
            private Drawable titleLine() => new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = 20,
                ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Padding = new MarginPadding { Right = 6 },
                            Text = Entry.Title,
                            Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold),
                        },
                        collectionModsDisplay(),
                    },
                },
            };

            private Drawable difficultyLine() => new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = 22,
                ColumnDimensions = new[] { new Dimension(GridSizeMode.AutoSize), new Dimension(), new Dimension(GridSizeMode.AutoSize), new Dimension(GridSizeMode.AutoSize) },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new StarRatingDisplay(new StarDifficulty(Entry.Stars, 0), StarRatingDisplaySize.Small) { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Padding = new MarginPadding { Horizontal = 6 },
                            Text = Entry.Difficulty,
                            Font = OsuFont.GetFont(size: 14),
                        },
                        new OsuSpriteText
                        {
                            Text = RitsuQueuePanel.formatLength(Entry.Length),
                            Colour = RitsuCollectionStyle.SecondaryText,
                            Font = OsuFont.GetFont(size: 13),
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                        },
                    },
                },
            };

            private Drawable collectionModsDisplay()
            {
                var saved = panel.library.GetCollectionMods(panel.selection.Value?.CollectionId ?? Guid.Empty, Entry.Hash);
                if (saved == null || panel.game?.GetRitsuCollectionMods(saved.CollectionId, Entry.Hash) is not { } mods)
                    return Empty();
                if (mods.Length == 0)
                    return new OsuSpriteText { Text = "NM", Colour = RitsuCollectionStyle.SecondaryText, Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft };

                return new FillFlowContainer<ModIcon>
                {
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(2),
                    ChildrenEnumerable = mods.Select(m => new ModIcon(m, showTooltip: false, showExtendedInformation: false) { Scale = new Vector2(0.28f) }),
                };
            }

            private static Drawable folderTag(string name) => new Container
            {
                AutoSizeAxes = Axes.Both,
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Masking = true,
                CornerRadius = 4,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Control },
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(4, 0),
                        Margin = new MarginPadding { Horizontal = 6, Vertical = 2 },
                        Children = new Drawable[]
                        {
                            new SpriteIcon { Icon = FontAwesome.Solid.Folder, Size = new Vector2(10), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                            new TruncatingSpriteText { MaxWidth = 120, Text = name, Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        },
                    },
                },
            };

            private void updateState()
            {
                frame.BorderThickness = selected ? 1.5f : 0;
                background.Colour = selected ? RitsuCollectionStyle.Raised : RitsuCollectionStyle.Surface;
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

            protected override bool OnClick(ClickEvent e)
            {
                panel.click(this, e.ControlPressed, e.ShiftPressed);
                return base.OnClick(e);
            }

            protected override bool OnDoubleClick(DoubleClickEvent e)
            {
                panel.goTo(Entry.Hash);
                return true;
            }

            protected override bool OnDragStart(DragStartEvent e)
            {
                panel.beginDrag(this, e.ScreenSpaceMousePosition);
                return true;
            }

            protected override void OnDrag(DragEvent e) => panel.drag(e.ScreenSpaceMousePosition, e.ControlPressed);

            protected override void OnDragEnd(DragEndEvent e) => panel.endDrag(e.ScreenSpaceMousePosition, e.ControlPressed);
        }

        /// <summary>A small icon and text action, as in the play queue.</summary>
        private partial class TextAction : OsuClickableContainer
        {
            private readonly OsuSpriteText label;
            private readonly FillFlowContainer flow;

            public TextAction(IconUsage icon, string text, Action action)
            {
                AutoSizeAxes = Axes.Both;
                Action = action;
                Child = flow = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(5, 0),
                    Children = new Drawable[]
                    {
                        new SpriteIcon { Icon = icon, Size = new Vector2(12), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        label = new OsuSpriteText { Text = text, Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                    },
                };
            }

            public LocalisableString Text
            {
                set => label.Text = value;
            }

            protected override bool OnHover(HoverEvent e)
            {
                // the content fades, so an owner can still hide the whole action.
                flow.FadeTo(0.75f, 100);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                flow.FadeTo(1, 100);
                base.OnHoverLost(e);
            }
        }

        /// <summary>The panel header: double-clicking it renames the collection or folder.</summary>
        private partial class HeaderArea : OsuClickableContainer, IHasContextMenu
        {
            public Action? DoubleClicked;
            public Func<MenuItem[]>? Menu;

            public MenuItem[] ContextMenuItems => Menu?.Invoke() ?? Array.Empty<MenuItem>();

            protected override bool OnDoubleClick(DoubleClickEvent e)
            {
                DoubleClicked?.Invoke();
                return true;
            }
        }

        private partial class TooltipArea : Container, IHasTooltip
        {
            public LocalisableString TooltipText { get; set; }
        }
    }
}
