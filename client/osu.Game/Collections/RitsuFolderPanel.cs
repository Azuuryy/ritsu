// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Library;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osuTK;

namespace osu.Game.Collections
{
    /// <summary>
    /// Shows the content of the collection or folder selected in a <see cref="RitsuFolderTree"/>:
    /// folder actions, the exclusive option, adding the current map, moving folders and difficulties, and the difficulty list.
    /// </summary>
    internal partial class RitsuFolderPanel : CompositeDrawable
    {
        private readonly ManageCollectionsDialog manager;
        private readonly RitsuLibrary library;
        private readonly Bindable<RitsuFolderNode?> selection;

        private readonly FillFlowContainer content;
        private readonly OsuSpriteText breadcrumb;
        private readonly OsuSpriteText placeholder;
        private readonly FillFlowContainer actions;
        private readonly OsuCheckbox exclusive;
        private readonly OsuTextFlowContainer exclusiveNote;
        private readonly FillFlowContainer membership;
        private readonly OsuDropdown<Destination> destination;
        private readonly RoundedButton moveFolder;
        private readonly RoundedButton moveSelected;
        private readonly BasicSearchTextBox search;
        private readonly OsuCheckbox includeSubfolders;
        private readonly RoundedButton remove;
        private readonly FillFlowContainer rows;

        private readonly HashSet<string> selected = new HashSet<string>();
        private (string Hash, string Label)[] difficulties = Array.Empty<(string, string)>();
        private int visibleLimit = 100;
        private bool refreshing;
        private RitsuFolderNode? shownNode;
        private IDisposable? subscription;
        private IBindable<ManageCollectionsDialog.MembershipTarget?> target = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private IDialogOverlay? dialogs { get; set; }

        public RitsuFolderPanel(ManageCollectionsDialog manager, RitsuLibrary library, Bindable<RitsuFolderNode?> selection)
        {
            this.manager = manager;
            this.library = library;
            this.selection = selection;
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            InternalChildren = new Drawable[]
            {
                placeholder = new OsuSpriteText { Text = "Select a collection or folder", Alpha = 0.6f, Margin = new MarginPadding(6) },
                content = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 6),
                    Children = new Drawable[]
                    {
                        breadcrumb = new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Font = OsuFont.Default.With(size: 18, weight: FontWeight.SemiBold) },
                        actions = buttonRow(),
                        exclusive = new OsuCheckbox(false)
                        {
                            RelativeSizeAxes = Axes.X,
                            LabelText = "Keep each difficulty in only one folder below this",
                        },
                        exclusiveNote = new OsuTextFlowContainer(t => t.Font = OsuFont.Default.With(size: 13))
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Alpha = 0.75f,
                        },
                        membership = buttonRow(),
                        new GridContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                            RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                            Content = new[]
                            {
                                new Drawable[]
                                {
                                    new Container
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Padding = new MarginPadding { Right = 5 },
                                        Child = destination = new OsuDropdown<Destination> { RelativeSizeAxes = Axes.X },
                                    },
                                    new FillFlowContainer
                                    {
                                        AutoSizeAxes = Axes.Both,
                                        Direction = FillDirection.Horizontal,
                                        Spacing = new Vector2(5, 0),
                                        Children = new Drawable[]
                                        {
                                            moveFolder = new RoundedButton { Width = 115, Height = 30, Text = "Move folder", Action = moveFolderToDestination },
                                            moveSelected = new RoundedButton { Width = 125, Height = 30, Text = "Move selected", Action = moveSelectedToDestination },
                                        },
                                    },
                                },
                            },
                        },
                        search = new BasicSearchTextBox { RelativeSizeAxes = Axes.X, Height = 32, PlaceholderText = "Find difficulties" },
                        includeSubfolders = new OsuCheckbox(false)
                        {
                            RelativeSizeAxes = Axes.X,
                            LabelText = "Include subfolders",
                            Current = { Value = true },
                        },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Full,
                            Spacing = new Vector2(5),
                            Children = new Drawable[]
                            {
                                remove = new RoundedButton { Width = 170, Height = 28, Text = "Remove selected", Action = removeSelected },
                                new RoundedButton { Width = 65, Height = 28, Text = "Undo", Action = manager.UndoRemoval },
                            },
                        },
                        rows = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 2),
                        },
                    },
                },
            };
        }

        public new MarginPadding Padding
        {
            get => base.Padding;
            set => base.Padding = value;
        }

        private static FillFlowContainer buttonRow() => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Full,
            Spacing = new Vector2(5),
        };

        protected override void LoadComplete()
        {
            base.LoadComplete();
            target = manager.Target.GetBoundCopy();
            target.BindValueChanged(_ => Scheduler.AddOnce(Refresh));
            selection.BindValueChanged(_ => Scheduler.AddOnce(Refresh));
            library.Changed += onExternalChange;
            manager.RemovalUndone += onExternalChange;
            subscription = realm.RegisterForNotifications(r => r.All<BeatmapCollection>(), (_, _) => Scheduler.AddOnce(Refresh));
            search.Current.ValueChanged += _ =>
            {
                visibleLimit = 100;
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
                breadcrumb.Text = string.Join("  ›  ", path.Select(f => f.Name).Prepend(collectionName));

                Guid key = node.FolderId ?? node.CollectionId;
                var exclusiveIds = library.ExclusiveFolders.ToHashSet();
                exclusive.Current.Value = exclusiveIds.Contains(key);
                exclusiveNote.Text = exclusiveNoteText(folders, exclusiveIds, node, key);

                includeSubfolders.Alpha = folder == null ? 0 : 1;
                moveFolder.Alpha = folder == null ? 0 : 1;
                remove.Text = folder == null ? "Remove from collection" : "Remove from folder";

                if (node != shownNode)
                {
                    rebuildActions(node, folder, collectionName);
                    search.Text = string.Empty;
                    shownNode = node;
                }

                rebuildMembership(node);
                updateDestinations(node, collectionName, folders);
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
                return "An enclosing folder already keeps each difficulty in one place: adding a difficulty here removes it from its other folders.";
            if (!exclusiveIds.Contains(key))
                return string.Empty;

            int duplicates = RitsuFolders.Duplicates(folders, key);
            return duplicates == 0
                ? "Adding a difficulty to a folder below removes it from the others."
                : $"{duplicates} difficulties are already in several folders. They stay there until you place them again; each new placement replaces the older ones.";
        }

        private void rebuildActions(RitsuFolderNode node, RitsuSubgroup? folder, string collectionName)
        {
            actions.Clear();
            actions.Add(new RoundedButton
            {
                Width = 130,
                Height = 30,
                Text = folder == null ? "New folder" : "New subfolder",
                Action = () => dialogs?.Push(new RitsuInputDialog(folder == null ? "New folder" : "New subfolder", string.Empty, name =>
                {
                    if (name.Length == 0)
                        return "Enter a name.";
                    if (manager.CreateFolder(node.CollectionId, node.FolderId, name) is { } created)
                        selection.Value = new RitsuFolderNode(node.CollectionId, created.Id);
                    return null;
                })),
            });

            if (folder != null)
            {
                actions.Add(new RoundedButton
                {
                    Width = 100,
                    Height = 30,
                    Text = "Rename",
                    Action = () => dialogs?.Push(new RitsuInputDialog("Rename folder", folder.Name, name =>
                    {
                        if (name.Length == 0)
                            return "Enter a name.";
                        manager.RenameFolder(folder.Id, name);
                        return null;
                    })),
                });
                actions.Add(new DangerousRoundedButton
                {
                    Width = 100,
                    Height = 30,
                    Text = "Delete",
                    Action = () => deleteFolder(folder.Id),
                });
            }
            else
            {
                actions.Add(new RoundedButton
                {
                    Width = 100,
                    Height = 30,
                    Text = "Rename",
                    Action = () => dialogs?.Push(new RitsuInputDialog("Rename collection", collectionName, name =>
                    {
                        if (name.Length == 0)
                            return "Enter a name.";
                        realm.Write(r =>
                        {
                            if (r.Find<BeatmapCollection>(node.CollectionId) is { } collection)
                                collection.Name = name;
                        });
                        return null;
                    })),
                });
                actions.Add(new DangerousRoundedButton
                {
                    Width = 150,
                    Height = 30,
                    Text = "Delete collection",
                    Action = () =>
                    {
                        var live = realm.Run(r => r.Find<BeatmapCollection>(node.CollectionId)?.ToLive(realm));
                        if (live == null)
                            return;
                        if (live.PerformRead(c => c.BeatmapMD5Hashes.Count) == 0)
                            manager.DeleteCollection(node.CollectionId);
                        else
                            dialogs?.Push(new DeleteCollectionDialog(live, () => manager.DeleteCollection(node.CollectionId)));
                    },
                });
            }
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

        private void rebuildMembership(RitsuFolderNode node)
        {
            membership.Clear();
            if (target.Value is not { } selection)
            {
                membership.Alpha = 0;
                return;
            }

            membership.Alpha = 1;
            string where = node.FolderId == null ? "collection" : "folder";
            if (selection.DifficultyHash is { } hash)
                membership.Add(new RoundedButton { Width = 190, Height = 30, Text = $"Add difficulty to {where}", Action = () => manager.AddToFolder(node.CollectionId, node.FolderId, new[] { hash }) });
            if (selection.SetHashes.Length > 0)
                membership.Add(new RoundedButton { Width = 170, Height = 30, Text = $"Add set to {where}", Action = () => manager.AddToFolder(node.CollectionId, node.FolderId, selection.SetHashes) });
        }

        private void updateDestinations(RitsuFolderNode node, string collectionName, RitsuSubgroup[] folders)
        {
            var entries = folders.Where(f => f.CollectionId == node.CollectionId)
                                 .Select(f => new Destination(f.Id, RitsuCollectionMenu.FolderPath(folders, f.Id)))
                                 .OrderBy(d => d.Label, StringComparer.CurrentCultureIgnoreCase)
                                 .Prepend(new Destination(null, $"{collectionName} (no folder)"))
                                 .ToArray();

            var current = destination.Items.ToArray();
            if (current.SequenceEqual(entries))
                return;

            var previous = destination.Current.Value;
            foreach (var item in current)
                destination.RemoveDropdownItem(item);
            foreach (var item in entries)
                destination.AddDropdownItem(item);
            destination.Current.Value = entries.Contains(previous) ? previous : entries.First();
        }

        private void refreshDifficulties()
        {
            if (selection.Value is not { } node)
                return;

            var folders = library.Subgroups;
            var folderHashes = node.FolderId is { } id ? RitsuFolders.Hashes(folders, id, includeSubfolders.Current.Value) : null;
            difficulties = realm.Run(r =>
            {
                var hashes = r.Find<BeatmapCollection>(node.CollectionId)?.BeatmapMD5Hashes.AsEnumerable() ?? Enumerable.Empty<string>();
                if (folderHashes != null)
                    hashes = hashes.Where(folderHashes.Contains);

                return hashes.Distinct().Select(hash =>
                {
                    var map = r.All<BeatmapInfo>().FirstOrDefault(b => b.MD5Hash == hash);
                    string label = map == null ? $"Unavailable difficulty · {hash}" : $"{map.Metadata.Title} [{map.DifficultyName}]";
                    return (hash, label);
                }).OrderBy(b => b.label, StringComparer.CurrentCultureIgnoreCase).ToArray();
            });
            selected.IntersectWith(difficulties.Select(d => d.Hash));
            refreshRows();
        }

        private void refreshRows()
        {
            rows.Clear();
            var filtered = difficulties.Where(d => d.Label.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase)).ToArray();
            foreach (var (hash, label) in filtered.Take(visibleLimit))
            {
                var row = new RoundedButton { RelativeSizeAxes = Axes.X, Height = 26 };
                void update() => row.Text = $"{(selected.Contains(hash) ? "☑" : "☐")}  {label}";
                row.Action = () =>
                {
                    if (!selected.Add(hash))
                        selected.Remove(hash);
                    updateSelectionButtons();
                    update();
                };
                update();
                rows.Add(row);
            }

            if (filtered.Length > visibleLimit)
            {
                rows.Add(new RoundedButton
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 28,
                    Text = "Show more difficulties",
                    Action = () =>
                    {
                        visibleLimit += 100;
                        refreshRows();
                    },
                });
            }

            if (difficulties.Length == 0)
                rows.Add(new OsuSpriteText { Text = "No difficulties here yet.", Alpha = 0.6f, Margin = new MarginPadding(4) });

            updateSelectionButtons();
        }

        private void updateSelectionButtons()
        {
            remove.Enabled.Value = selected.Count > 0;
            moveSelected.Enabled.Value = selected.Count > 0;
        }

        private void removeSelected()
        {
            if (selected.Count == 0 || selection.Value is not { } node)
                return;

            manager.RemoveMembers(node.CollectionId, node.FolderId, selected.ToArray(), includeSubfolders.Current.Value);
            selected.Clear();
            Refresh();
        }

        private void moveSelectedToDestination()
        {
            if (selected.Count == 0 || selection.Value is not { } node || destination.Current.Value is not { } to)
                return;

            manager.MoveMembers(node.CollectionId, node.FolderId, to.FolderId, selected.ToArray(), includeSubfolders.Current.Value);
            selected.Clear();
            Refresh();
        }

        private void moveFolderToDestination()
        {
            if (selection.Value is not { FolderId: { } folder } || destination.Current.Value is not { } to)
                return;

            manager.MoveFolder(folder, to.FolderId);
            Refresh();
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

        private sealed record Destination(Guid? FolderId, string Label)
        {
            public override string ToString() => Label;
        }
    }
}
