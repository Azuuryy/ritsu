// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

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
using osu.Game.Input.Bindings;
using osu.Game.Beatmaps;
using osu.Game.Library;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Backdrops;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Offline;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays;
using osu.Game.Resources.Localisation.Web;
using osuTK;
using osuTK.Input;

namespace osu.Game.Collections
{
    public partial class ManageCollectionsDialog : OsuFocusedOverlayContainer
    {
        private const float maximum_width = 760;
        private const float tree_layout_width = 1080;
        private const double enter_duration = 500;
        private const double exit_duration = 200;

        protected override string PopInSampleName => @"UI/overlay-big-pop-in";
        protected override string PopOutSampleName => @"UI/overlay-big-pop-out";

        private IDisposable? duckOperation;

        internal readonly Bindable<MembershipTarget?> Target = new Bindable<MembershipTarget?>();

        internal sealed record MembershipTarget(string Label, string? DifficultyHash, string[] SetHashes);

        private TruncatingSpriteText targetLabel = null!;
        private BasicSearchTextBox searchTextBox = null!;
        private DrawableCollectionList? list;
        private RitsuCollectionBrowser? browser;

        private Action? undo;
        internal event Action? RemovalUndone;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private RitsuLibrary? library { get; set; }

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        internal RitsuLibrary? Library => library;

        /// <summary>
        /// Whether to show Ritsu's folder tree and panel when the library is available. Tests of the plain collection list,
        /// the layout used without a library, turn it off.
        /// </summary>
        internal bool UseFolderBrowser { get; init; } = true;

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Key == Key.Tab && this.MoveFocusToNextTabStop(e.ShiftPressed, requireFocusedChild: false))
                return true;

            return base.OnKeyDown(e);
        }

        public override void Show()
        {
            Target.Value = null;
            base.Show();
        }

        public void ShowForBeatmap(BeatmapInfo difficulty) => showFor(difficulty.BeatmapSet, difficulty);

        public void ShowForSet(BeatmapSetInfo set, BeatmapInfo? selection) =>
            showFor(set, selection?.BeatmapSet?.ID == set.ID ? selection : null);

        private void showFor(BeatmapSetInfo? set, BeatmapInfo? difficulty)
        {
            var hashes = set is { DeletePending: false, Protected: false }
                ? set.Beatmaps.Select(beatmap => beatmap.MD5Hash).Where(hash => !string.IsNullOrEmpty(hash)).Distinct().ToArray()
                : Array.Empty<string>();
            string? difficultyHash = set is { DeletePending: true } ? null : difficulty?.MD5Hash;
            if (string.IsNullOrEmpty(difficultyHash))
                difficultyHash = null;
            string label = difficulty != null
                ? $"{difficulty.Metadata.Title} · {difficulty.DifficultyName}"
                : set?.Metadata.Title ?? string.Empty;
            Target.Value = new MembershipTarget(label, difficultyHash, hashes);
            base.Show();
        }

        internal void ChangeMembership(Guid collectionId, IEnumerable<string> hashes, bool add)
        {
            string[] targets = hashes.Where(h => !string.IsNullOrEmpty(h)).Distinct().ToArray();
            if (add)
            {
                if (RitsuCollectionMenu.Add(realm, collectionId, targets))
                    game?.CaptureRitsuCollectionMods(collectionId, targets);
            }
            else
                RemoveMembers(collectionId, null, targets);

            if (library != null)
                RitsuMenuOrdering.RecordUse(library, RitsuMenuOrdering.Collections, collectionId.ToString());
        }

        internal void RemoveMembers(Guid collectionId, Guid? subgroupId, IEnumerable<string> hashes, bool includeSubfolders = false)
        {
            var requested = hashes.ToHashSet();
            if (subgroupId != null)
            {
                if (library == null || library.Subgroups.All(s => s.Id != subgroupId || s.CollectionId != collectionId))
                    return;

                var folders = library.Subgroups;
                var scope = includeSubfolders ? RitsuFolders.Subtree(folders, subgroupId.Value).ToHashSet() : new HashSet<Guid> { subgroupId.Value };
                if (!folders.Any(f => scope.Contains(f.Id) && f.Hashes.Any(requested.Contains)))
                    return;

                changeFolders(collectionId, current => current.Select(f => scope.Contains(f.Id)
                    ? f with { Hashes = f.Hashes.Where(h => !requested.Contains(h)).ToArray() }
                    : f));
                return;
            }

            var removedFromCollection = realm.Write(r =>
            {
                var collection = r.Find<BeatmapCollection>(collectionId);
                if (collection == null)
                    return Array.Empty<string>();

                var removed = collection.BeatmapMD5Hashes.Where(requested.Contains).ToArray();
                foreach (string hash in removed)
                    collection.BeatmapMD5Hashes.Remove(hash);
                if (removed.Length > 0)
                    collection.LastModified = DateTimeOffset.UtcNow;
                return removed;
            });

            if (removedFromCollection.Length == 0)
                return;

            var removedSet = removedFromCollection.ToHashSet();
            var subgroupMembers = library?.Subgroups.Where(s => s.CollectionId == collectionId)
                                          .Select(s => (s.Id, Hashes: s.Hashes.Where(removedSet.Contains).ToArray()))
                                          .Where(s => s.Hashes.Length > 0).ToArray();

            try
            {
                if (subgroupMembers is { Length: > 0 })
                    library!.RemoveSubgroupMembers(collectionId, removedSet);
            }
            catch
            {
                RitsuCollectionMenu.Add(realm, collectionId, removedFromCollection);
                throw;
            }

            undo = () =>
            {
                if (RitsuCollectionMenu.Add(realm, collectionId, removedFromCollection) && subgroupMembers != null)
                {
                    foreach (var (id, members) in subgroupMembers)
                        restoreSubgroupMembers(id, members);
                }
            };
        }

        private void restoreSubgroupMembers(Guid id, IEnumerable<string> hashes)
        {
            var subgroup = library?.Subgroups.FirstOrDefault(s => s.Id == id);
            if (subgroup != null)
                library!.SaveSubgroup(subgroup with { Hashes = subgroup.Hashes.Union(hashes).ToArray() });
        }

        internal void DeleteSubgroup(Guid id) => DeleteFolder(id, false);

        /// <summary>
        /// Deletes a folder. With <paramref name="keepContent"/>, its subfolders and difficulties move up to its parent;
        /// otherwise the folder and every folder below it are deleted. Difficulties always stay in the collection.
        /// </summary>
        internal void DeleteFolder(Guid id, bool keepContent)
        {
            if (library?.Subgroups.FirstOrDefault(s => s.Id == id) is not { } folder)
                return;

            changeFolders(folder.CollectionId, current => RitsuFolders.Delete(current.ToArray(), id, keepContent));
        }

        internal RitsuSubgroup? CreateFolder(Guid collectionId, Guid? parentId, string name)
        {
            if (library == null || string.IsNullOrWhiteSpace(name))
                return null;

            var folder = new RitsuSubgroup(Guid.NewGuid(), collectionId, name.Trim(), Array.Empty<string>(), parentId);
            changeFolders(collectionId, current => current.Append(folder));
            return folder;
        }

        internal void RenameFolder(Guid id, string name)
        {
            if (library?.Subgroups.FirstOrDefault(s => s.Id == id) is not { } folder || string.IsNullOrWhiteSpace(name))
                return;

            changeFolders(folder.CollectionId, current => current.Select(f => f.Id == id ? f with { Name = name.Trim() } : f));
        }

        /// <summary>Moves a folder below another folder of the same collection, or to the top of the collection when <paramref name="parentId"/> is null.</summary>
        internal bool MoveFolder(Guid id, Guid? parentId)
        {
            if (library?.Subgroups.FirstOrDefault(s => s.Id == id) is not { } folder || !RitsuFolders.CanMove(library.Subgroups, id, parentId))
                return false;
            if (RitsuFolders.EffectiveParent(library.Subgroups, folder) == parentId)
                return false;

            changeFolders(folder.CollectionId, current => current.Select(f => f.Id == id ? f with { ParentId = parentId } : f));
            return true;
        }

        /// <summary>Adds difficulties to the collection and, when given, to one of its folders.</summary>
        internal void AddToFolder(Guid collectionId, Guid? folderId, IEnumerable<string> hashes, bool captureMods = true)
        {
            string[] added = hashes.Where(h => !string.IsNullOrEmpty(h)).Distinct().ToArray();
            if (added.Length == 0 || !RitsuCollectionMenu.Add(realm, collectionId, added))
                return;

            if (captureMods)
                game?.CaptureRitsuCollectionMods(collectionId, added);

            if (folderId == null || library == null)
                return;

            var before = library.Subgroups.Where(f => f.CollectionId == collectionId).ToArray();
            library.AddToSubgroup(folderId.Value, added);
            undo = () => library.ReplaceSubgroups(collectionId, before);
        }

        /// <summary>
        /// Moves difficulties from a folder (or from every folder when <paramref name="fromFolder"/> is null) to another folder
        /// (or out of the folders when <paramref name="toFolder"/> is null). They stay in the collection.
        /// </summary>
        internal void MoveMembers(Guid collectionId, Guid? fromFolder, Guid? toFolder, IEnumerable<string> hashes, bool includeSubfolders)
        {
            if (library == null || (fromFolder == toFolder && toFolder != null))
                return;

            var moved = hashes.ToHashSet();
            var exclusive = library.ExclusiveFolders.ToHashSet();
            changeFolders(collectionId, current =>
            {
                var folders = current.ToList();
                HashSet<Guid> scope;
                if (fromFolder == null)
                    scope = folders.Select(f => f.Id).ToHashSet();
                else
                    scope = includeSubfolders ? RitsuFolders.Subtree(folders, fromFolder.Value).ToHashSet() : new HashSet<Guid> { fromFolder.Value };

                for (int i = 0; i < folders.Count; i++)
                {
                    if (scope.Contains(folders[i].Id) && folders[i].Id != toFolder)
                        folders[i] = folders[i] with { Hashes = folders[i].Hashes.Where(h => !moved.Contains(h)).ToArray() };
                }

                if (toFolder != null)
                    RitsuFolders.Add(folders, exclusive, toFolder.Value, moved);
                return folders;
            });
        }

        /// <summary>
        /// Adds difficulties to another collection (and one of its folders when given), as one step that the undo button reverts.
        /// The mods saved with them in <paramref name="fromCollection"/> go along. With <paramref name="move"/>, they are also removed from
        /// that collection, so they move instead of being copied.
        /// </summary>
        internal void CopyMembers(Guid toCollection, Guid? toFolder, IReadOnlyCollection<string> hashes, Guid fromCollection, bool move)
        {
            Guid? moveFromCollection = move ? fromCollection : null;

            var before = realm.Run(r => r.Find<BeatmapCollection>(toCollection)?.BeatmapMD5Hashes.ToHashSet());
            if (before == null)
                return;

            var foldersBefore = library?.Subgroups.Where(f => f.CollectionId == toCollection).ToArray();
            string[] added = hashes.Where(h => !string.IsNullOrEmpty(h) && !before.Contains(h)).Distinct().ToArray();
            AddToFolder(toCollection, toFolder, hashes, false);

            // Only the difficulties that are new to the target take the source's entry (or lose a stale one); the others keep theirs.
            if (library != null && fromCollection != toCollection)
            {
                foreach (string hash in added)
                {
                    var saved = library.GetCollectionMods(fromCollection, hash);
                    library.SaveCollectionMods(toCollection, hash, saved?.Ruleset ?? string.Empty, saved?.Mods);
                }
            }

            Action? undoRemoval = null;
            if (moveFromCollection is { } source && source != toCollection)
            {
                var previous = undo;
                RemoveMembers(source, null, hashes);
                if (undo != previous)
                    undoRemoval = undo;
            }

            undo = () =>
            {
                undoRemoval?.Invoke();
                realm.Write(r =>
                {
                    if (r.Find<BeatmapCollection>(toCollection) is not { } collection)
                        return;

                    foreach (string hash in added)
                        collection.BeatmapMD5Hashes.Remove(hash);
                    if (added.Length > 0)
                        collection.LastModified = DateTimeOffset.UtcNow;
                });
                if (foldersBefore != null)
                    library!.ReplaceSubgroups(toCollection, foldersBefore);
            };
        }

        internal void RenameCollection(Guid id, string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return;

            realm.Write(r =>
            {
                if (r.Find<BeatmapCollection>(id) is { } collection && collection.Name != name.Trim())
                    collection.Name = name.Trim();
            });
        }

        /// <summary>Whether <see cref="UndoRemoval"/> has something to revert.</summary>
        internal bool CanUndo => undo != null;

        internal void SetExclusive(Guid folderOrCollection, bool exclusive)
        {
            if (library == null || library.ExclusiveFolders.Contains(folderOrCollection) == exclusive)
                return;

            library.SetExclusive(folderOrCollection, exclusive);
            undo = () => library.SetExclusive(folderOrCollection, !exclusive);
        }

        /// <summary>Applies a change to a collection's folders as one step that the undo button can revert.</summary>
        private void changeFolders(Guid collectionId, Func<IEnumerable<RitsuSubgroup>, IEnumerable<RitsuSubgroup>> change)
        {
            if (library == null)
                return;

            var before = library.Subgroups.Where(f => f.CollectionId == collectionId).ToArray();
            library.ReplaceSubgroups(collectionId, change(before).ToArray());
            undo = () => library.ReplaceSubgroups(collectionId, before);
        }

        internal void DeleteCollection(Guid id)
        {
            var snapshot = realm.Write(r =>
            {
                var collection = r.Find<BeatmapCollection>(id);
                if (collection == null)
                    return null;

                var copy = new DeletedCollection(collection.Name, collection.LastModified, collection.BeatmapMD5Hashes.ToArray());
                r.Remove(collection);
                return copy;
            });

            if (snapshot == null)
                return;

            undo = () => realm.Write(r =>
            {
                if (r.Find<BeatmapCollection>(id) != null)
                    return;

                var restored = r.Add(new BeatmapCollection(snapshot.Name) { ID = id, LastModified = snapshot.LastModified });
                foreach (string hash in snapshot.Hashes)
                    restored.BeatmapMD5Hashes.Add(hash);
            });
        }

        private sealed record DeletedCollection(string Name, DateTimeOffset LastModified, string[] Hashes);

        internal void UndoRemoval()
        {
            undo?.Invoke();
            RemovalUndone?.Invoke();
            undo = null;
        }

        [Resolved]
        private MusicController? musicController { get; set; }

        public ManageCollectionsDialog()
        {
            Anchor = Anchor.Centre;
            Origin = Anchor.Centre;

            RelativeSizeAxes = Axes.Y;
            Size = new Vector2(maximum_width, 0.8f);

            Masking = true;
            CornerRadius = 10;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            Children = new Drawable[]
            {
                // torii dark glass: fondo del dialog de colecciones como vidrio
                new GlassBackdrop
                {
                    TintColour = colours.GreySeaFoamDark.Opacity(ThemeAware.GlassAlpha(0.8f)),
                    RelativeSizeAxes = Axes.Both,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        RowDimensions = new[]
                        {
                            new Dimension(GridSizeMode.AutoSize),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Children = new Drawable[]
                                    {
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.Centre,
                                            Origin = Anchor.Centre,
                                            Text = CollectionsStrings.ManageCollectionsTitle,
                                            Font = OsuFont.GetFont(size: 30),
                                            Padding = new MarginPadding { Vertical = 10 },
                                        },
                                        new IconButton
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            X = 10,
                                            // the folder browser has its own Undo next to the collection's actions.
                                            Alpha = library != null && !UseFolderBrowser ? 1 : 0,
                                            Icon = FontAwesome.Solid.Undo,
                                            TooltipText = "Undo last removal",
                                            Action = UndoRemoval,
                                        },
                                        new IconButton
                                        {
                                            Anchor = Anchor.CentreRight,
                                            Origin = Anchor.CentreRight,
                                            Icon = FontAwesome.Solid.Times,
                                            Colour = colours.GreySeaFoamDarker,
                                            Scale = new Vector2(0.8f),
                                            X = -10,
                                            Action = () => State.Value = Visibility.Hidden
                                        }
                                    }
                                }
                            },
                            new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Masking = true,
                                    Children = new Drawable[]
                                    {
                                        new Box
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            // the folder browser uses the play queue's colours.
                                            Colour = library != null && UseFolderBrowser ? RitsuCollectionStyle.Surface : colours.GreySeaFoamDarker,
                                        },
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Padding = new MarginPadding(10),
                                            Children = new Drawable[]
                                            {
                                                // Ritsu's folder tree and panel needs its library; without it, the plain collection list is shown.
                                                library != null && UseFolderBrowser
                                                    ? browser = new RitsuCollectionBrowser(this, library) { Depth = 1 }
                                                    : new Container
                                                    {
                                                        RelativeSizeAxes = Axes.Both,
                                                        Children = new Drawable[]
                                                        {
                                                            list = new DrawableCollectionList(this)
                                                            {
                                                                Padding = new MarginPadding { Vertical = 50 },
                                                                RelativeSizeAxes = Axes.Both,
                                                            },
                                                            new Container
                                                            {
                                                                RelativeSizeAxes = Axes.X,
                                                                AutoSizeAxes = Axes.Y,
                                                                Anchor = Anchor.BottomLeft,
                                                                Origin = Anchor.BottomLeft,
                                                                Children = new Drawable[]
                                                                {
                                                                    new NewCollectionEntryItem()
                                                                }
                                                            },
                                                        },
                                                    },
                                                searchTextBox = new BasicSearchTextBox
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    Height = 40,
                                                    ReleaseFocusOnCommit = false,
                                                    HoldFocus = true,
                                                    PlaceholderText = HomeStrings.SearchPlaceholder,
                                                },
                                                targetLabel = new TruncatingSpriteText
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    Y = 45,
                                                    Padding = new MarginPadding { Horizontal = 6 },
                                                    Alpha = 0,
                                                },
                                            }
                                        },
                                    }
                                }
                            },
                        }
                    }
                }
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Target.BindValueChanged(_ => updatePadding(), true);
            searchTextBox.Current.BindValueChanged(_ =>
            {
                if (list != null)
                    list.SearchTerm = searchTextBox.Current.Value;
                if (browser != null)
                    browser.Filter = searchTextBox.Current.Value;
            });
        }

        private void updatePadding()
        {
            var selection = Target.Value;
            targetLabel.Text = selection == null ? string.Empty : $"For {selection.Label}";
            targetLabel.Alpha = selection == null ? 0 : 1;
            float top = selection == null ? 50 : 73;
            if (list != null)
                list.Padding = new MarginPadding { Top = top, Bottom = 50 };
            if (browser != null)
                browser.Padding = new MarginPadding { Top = top };
        }

        protected override void Update()
        {
            base.Update();

            if (Parent != null)
                Width = Math.Min(browser != null ? tree_layout_width : maximum_width, Parent.ChildSize.X * 0.92f);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            duckOperation?.Dispose();
        }

        protected override void PopIn()
        {
            duckOperation = musicController?.Duck(new DuckParameters
            {
                DuckVolumeTo = 1,
                DuckDuration = 100,
                RestoreDuration = 100,
            });

            this.FadeIn(enter_duration, Easing.OutQuint);
            this.ScaleTo(0.9f).Then().ScaleTo(1f, enter_duration, Easing.OutQuint);
        }

        protected override void PopOut()
        {
            base.PopOut();

            duckOperation?.Dispose();

            this.FadeOut(exit_duration, Easing.OutQuint);
            this.ScaleTo(0.9f, exit_duration);

            // Ensure that textboxes commit
            GetContainingFocusManager()?.TriggerFocusContention(this);
        }

        private partial class NewCollectionEntryItem : DrawableCollectionListItem
        {
            [Resolved]
            private RealmAccess realm { get; set; } = null!;

            public NewCollectionEntryItem()
                : base(new BeatmapCollection().ToLiveUnmanaged(), false)
            {
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                TextBox.OnCommit += (_, _) =>
                {
                    if (string.IsNullOrEmpty(TextBox.Text))
                        return;

                    realm.Write(r => r.Add(new BeatmapCollection(TextBox.Text)));
                    TextBox.Text = string.Empty;
                };
            }
        }
    }
}
