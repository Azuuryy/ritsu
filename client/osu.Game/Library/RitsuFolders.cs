// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;

namespace osu.Game.Library
{
    /// <summary>
    /// Tree operations on collection folders (<see cref="RitsuSubgroup"/>). Folders are stored flat with a parent link;
    /// a folder whose parent no longer exists is treated as a folder directly below its collection.
    /// </summary>
    internal static class RitsuFolders
    {
        public static Guid? EffectiveParent(IReadOnlyCollection<RitsuSubgroup> folders, RitsuSubgroup folder) =>
            folder.ParentId is { } parent && folders.Any(f => f.Id == parent && f.CollectionId == folder.CollectionId) ? parent : null;

        /// <summary>Folders directly below a collection (<paramref name="parentId"/> null) or below a folder, sorted by name.</summary>
        public static RitsuSubgroup[] Children(IReadOnlyCollection<RitsuSubgroup> folders, Guid collectionId, Guid? parentId) =>
            folders.Where(f => f.CollectionId == collectionId && EffectiveParent(folders, f) == parentId)
                   .OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

        /// <summary>The folder itself followed by every folder below it.</summary>
        public static IEnumerable<Guid> Subtree(IReadOnlyCollection<RitsuSubgroup> folders, Guid id)
        {
            var root = folders.FirstOrDefault(f => f.Id == id);
            if (root == null)
                yield break;

            var pending = new Queue<RitsuSubgroup>(new[] { root });
            var seen = new HashSet<Guid>();
            while (pending.Count > 0)
            {
                var folder = pending.Dequeue();
                if (!seen.Add(folder.Id))
                    continue;

                yield return folder.Id;
                foreach (var child in Children(folders, folder.CollectionId, folder.Id))
                    pending.Enqueue(child);
            }
        }

        /// <summary>The folders from the top of the collection down to <paramref name="id"/>.</summary>
        public static RitsuSubgroup[] Path(IReadOnlyCollection<RitsuSubgroup> folders, Guid id)
        {
            var path = new List<RitsuSubgroup>();
            var folder = folders.FirstOrDefault(f => f.Id == id);
            while (folder != null && path.All(f => f.Id != folder.Id))
            {
                path.Insert(0, folder);
                folder = EffectiveParent(folders, folder) is { } parent ? folders.First(f => f.Id == parent) : null;
            }

            return path.ToArray();
        }

        /// <summary>Difficulties placed in a folder, optionally with those of every folder below it.</summary>
        public static HashSet<string> Hashes(IReadOnlyCollection<RitsuSubgroup> folders, Guid id, bool includeDescendants)
        {
            var ids = includeDescendants ? Subtree(folders, id).ToHashSet() : new HashSet<Guid> { id };
            return folders.Where(f => ids.Contains(f.Id)).SelectMany(f => f.Hashes).ToHashSet();
        }

        /// <summary>
        /// The highest exclusive folder (or the collection itself) above <paramref name="folderId"/>, including the folder itself.
        /// Difficulties may then appear only once in that branch.
        /// </summary>
        public static Guid? ExclusiveRoot(IReadOnlyCollection<RitsuSubgroup> folders, IReadOnlySet<Guid> exclusive, Guid folderId)
        {
            var path = Path(folders, folderId);
            if (path.Length == 0)
                return null;
            if (exclusive.Contains(path[0].CollectionId))
                return path[0].CollectionId;

            return path.FirstOrDefault(f => exclusive.Contains(f.Id))?.Id;
        }

        /// <summary>Folders whose difficulties must stay unique, for an exclusive folder or collection.</summary>
        public static HashSet<Guid> ExclusiveScope(IReadOnlyCollection<RitsuSubgroup> folders, Guid root)
        {
            var collectionFolders = folders.Where(f => f.CollectionId == root).Select(f => f.Id).ToHashSet();
            return collectionFolders.Count > 0 ? collectionFolders : Subtree(folders, root).ToHashSet();
        }

        /// <summary>Number of difficulties that currently appear in more than one folder of an exclusive branch.</summary>
        public static int Duplicates(IReadOnlyCollection<RitsuSubgroup> folders, Guid root)
        {
            var scope = ExclusiveScope(folders, root);
            return folders.Where(f => scope.Contains(f.Id)).SelectMany(f => f.Hashes.Distinct())
                          .GroupBy(h => h).Count(g => g.Count() > 1);
        }

        public static void Add(List<RitsuSubgroup> folders, IReadOnlySet<Guid> exclusive, Guid folderId, IReadOnlyCollection<string> hashes)
        {
            int index = folders.FindIndex(f => f.Id == folderId);
            if (index == -1)
                return;

            if (ExclusiveRoot(folders, exclusive, folderId) is { } root)
            {
                var scope = ExclusiveScope(folders, root);
                var moved = hashes.ToHashSet();
                for (int i = 0; i < folders.Count; i++)
                {
                    if (i != index && scope.Contains(folders[i].Id) && folders[i].Hashes.Any(moved.Contains))
                        folders[i] = folders[i] with { Hashes = folders[i].Hashes.Where(h => !moved.Contains(h)).ToArray() };
                }
            }

            folders[index] = folders[index] with { Hashes = folders[index].Hashes.Concat(hashes).Distinct().ToArray() };
        }

        /// <summary>Whether <paramref name="folderId"/> can be moved below <paramref name="newParentId"/> (null for the top of its collection).</summary>
        public static bool CanMove(IReadOnlyCollection<RitsuSubgroup> folders, Guid folderId, Guid? newParentId)
        {
            var folder = folders.FirstOrDefault(f => f.Id == folderId);
            if (folder == null)
                return false;
            if (newParentId == null)
                return true;

            var parent = folders.FirstOrDefault(f => f.Id == newParentId);
            return parent != null && parent.CollectionId == folder.CollectionId && !Subtree(folders, folderId).Contains(parent.Id);
        }

        /// <summary>
        /// The folders of a collection after deleting <paramref name="folderId"/>.
        /// With <paramref name="keepContent"/>, its subfolders and difficulties move up to its parent; otherwise the whole branch is removed.
        /// Difficulties always stay in the collection itself.
        /// </summary>
        public static RitsuSubgroup[] Delete(IReadOnlyCollection<RitsuSubgroup> folders, Guid folderId, bool keepContent)
        {
            var folder = folders.FirstOrDefault(f => f.Id == folderId);
            if (folder == null)
                return folders.ToArray();

            if (!keepContent)
            {
                var removed = Subtree(folders, folderId).ToHashSet();
                return folders.Where(f => !removed.Contains(f.Id)).ToArray();
            }

            Guid? parent = EffectiveParent(folders, folder);
            return folders.Where(f => f.Id != folderId).Select(f =>
            {
                if (f.Id == parent)
                    return f with { Hashes = f.Hashes.Concat(folder.Hashes).Distinct().ToArray() };
                if (f.ParentId == folderId)
                    return f with { ParentId = parent };
                return f;
            }).ToArray();
        }
    }
}
