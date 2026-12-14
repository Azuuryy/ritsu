// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Screens.Select.Filter;

namespace osu.Game.Library
{
    internal sealed class RitsuLibrary
    {
        private const string filename = "library.json";
        private readonly Storage storage;
        private LibraryData data;
        private readonly object sync = new object();

        public event Action? Changed;

        public RitsuLibrary(Storage storage)
        {
            this.storage = storage.GetStorageForDirectory("ritsu");
            data = new LibraryData();
            try
            {
                if (!this.storage.Exists(filename))
                    return;

                using var stream = this.storage.GetStream(filename, FileAccess.Read, FileMode.Open);
                using var reader = new StreamReader(stream);
                data = JsonConvert.DeserializeObject<LibraryData>(reader.ReadToEnd()) ?? new LibraryData();
            }
            catch (Exception e) when (e is JsonException or IOException)
            {
                Logger.Error(e, "Could not read Ritsu library preferences.");
            }
        }

        public RitsuPinnedSearch[] Searches => read(d => d.Searches.ToArray());
        public RitsuSmartCollection[] SmartCollections => read(d => d.SmartCollections.ToArray());
        public RitsuSubgroup[] Subgroups => read(d => d.Subgroups.ToArray());
        public RitsuSessionPreset[] Presets => read(d => d.Presets.ToArray());
        public RitsuCollectionMods[] CollectionMods => read(d => d.CollectionMods.ToArray());

        public RitsuCollectionMods? GetCollectionMods(Guid collectionId, string hash) =>
            read(d => d.CollectionMods.FirstOrDefault(m => m.CollectionId == collectionId && m.Hash == hash));

        public void SaveCollectionMods(Guid collectionId, string hash, string ruleset, string? mods) => change(d =>
        {
            d.CollectionMods.RemoveAll(m => m.CollectionId == collectionId && m.Hash == hash);
            if (mods != null)
                d.CollectionMods.Add(new RitsuCollectionMods(collectionId, hash, ruleset, mods));
        });
        public Guid[] ExclusiveFolders => read(d => d.ExclusiveFolders.ToArray());

        public void SaveSearch(Guid id, string name, RitsuSearchState state)
        {
            change(d =>
            {
                int index = d.Searches.FindIndex(s => s.Id == id);
                var search = new RitsuPinnedSearch(id, name.Trim(), state);
                if (index == -1)
                    d.Searches.Add(search);
                else
                    d.Searches[index] = search;
            });
        }

        public void DeleteSearch(Guid id) => change(d =>
        {
            d.Searches.RemoveAll(s => s.Id == id);
            d.SmartCollections.RemoveAll(c => c.SearchId == id);
        });

        public void AddSmartCollection(Guid searchId, string name) => change(d =>
        {
            if (d.Searches.Any(s => s.Id == searchId))
                d.SmartCollections.Add(new RitsuSmartCollection(Guid.NewGuid(), searchId, name.Trim()));
        });

        public void DeleteSmartCollection(Guid id) => change(d => d.SmartCollections.RemoveAll(c => c.Id == id));

        public void SaveSubgroup(RitsuSubgroup subgroup) => change(d =>
        {
            int index = d.Subgroups.FindIndex(s => s.Id == subgroup.Id);
            if (index == -1)
                d.Subgroups.Add(subgroup);
            else
                d.Subgroups[index] = subgroup;
        });

        /// <summary>Deletes a folder and every folder below it. Difficulties stay in the collection.</summary>
        public void DeleteSubgroup(Guid id) => change(d =>
        {
            var removed = RitsuFolders.Subtree(d.Subgroups, id).ToHashSet();
            d.Subgroups.RemoveAll(s => removed.Contains(s.Id));
            d.ExclusiveFolders.RemoveWhere(removed.Contains);
        });

        /// <summary>Replaces every folder of a collection at once, used by undo and tree edits.</summary>
        public void ReplaceSubgroups(Guid collectionId, IEnumerable<RitsuSubgroup> folders) => change(d =>
        {
            d.Subgroups.RemoveAll(s => s.CollectionId == collectionId);
            d.Subgroups.AddRange(folders.Where(s => s.CollectionId == collectionId));
        });

        /// <summary>
        /// Adds difficulties to a folder. When the folder sits below an exclusive folder (or an exclusive collection),
        /// the difficulties are removed from the other folders of that branch so the latest placement wins.
        /// </summary>
        public void AddToSubgroup(Guid folderId, IEnumerable<string> hashes)
        {
            string[] added = hashes.Where(h => !string.IsNullOrEmpty(h)).Distinct().ToArray();
            if (added.Length > 0)
                change(d => RitsuFolders.Add(d.Subgroups, d.ExclusiveFolders, folderId, added));
        }

        public void SetExclusive(Guid folderOrCollection, bool exclusive) => change(d =>
        {
            if (exclusive)
                d.ExclusiveFolders.Add(folderOrCollection);
            else
                d.ExclusiveFolders.Remove(folderOrCollection);
        });

        public void RemoveSubgroupMembers(Guid collectionId, IReadOnlySet<string> hashes) => change(d =>
        {
            for (int i = 0; i < d.Subgroups.Count; i++)
            {
                var subgroup = d.Subgroups[i];
                if (subgroup.CollectionId == collectionId && subgroup.Hashes.Any(hashes.Contains))
                    d.Subgroups[i] = subgroup with { Hashes = subgroup.Hashes.Where(h => !hashes.Contains(h)).ToArray() };
            }
        });

        public void SavePreset(RitsuSessionPreset preset) => change(d =>
        {
            int index = d.Presets.FindIndex(p => p.Id == preset.Id);
            if (index == -1)
                d.Presets.Add(preset);
            else
                d.Presets[index] = preset;
        });

        public void DeletePreset(Guid id) => change(d => d.Presets.RemoveAll(p => p.Id == id));

        public Guid[] GetMarkedScores(Guid profileId) =>
            read(d => d.MarkedScores.TryGetValue(profileId, out var scores) ? scores.ToArray() : Array.Empty<Guid>());

        public void ToggleMarkedScore(Guid profileId, Guid scoreId) => change(d =>
        {
            if (!d.MarkedScores.TryGetValue(profileId, out var scores))
                d.MarkedScores.Add(profileId, scores = new HashSet<Guid>());
            if (!scores.Remove(scoreId))
                scores.Add(scoreId);
        });

        public RitsuMenuOrder MenuOrder(string menu) => read(d => d.MenuOrders.GetValueOrDefault(menu) ?? new RitsuMenuOrder());

        public void SetMenuOrder(string menu, RitsuMenuOrder order) => change(d => d.MenuOrders[menu] = order);

        private T read<T>(Func<LibraryData, T> read)
        {
            lock (sync)
                return read(data);
        }

        private void change(Action<LibraryData> update)
        {
            lock (sync)
            {
                var next = data.Copy();
                update(next);
                string json = JsonConvert.SerializeObject(next, Formatting.Indented);
                string temporary = $".library-{Guid.NewGuid():N}.tmp";

                try
                {
                    using (var stream = storage.GetStream(temporary, FileAccess.Write, FileMode.CreateNew))
                    using (var writer = new StreamWriter(stream))
                        writer.Write(json);
                    storage.Move(temporary, filename);
                }
                finally
                {
                    if (storage.Exists(temporary))
                        storage.Delete(temporary);
                }

                data = next;
            }
            Changed?.Invoke();
        }

        private sealed class LibraryData
        {
            public List<RitsuPinnedSearch> Searches { get; set; } = new List<RitsuPinnedSearch>();
            public List<RitsuSmartCollection> SmartCollections { get; set; } = new List<RitsuSmartCollection>();
            public List<RitsuSubgroup> Subgroups { get; set; } = new List<RitsuSubgroup>();
            public List<RitsuSessionPreset> Presets { get; set; } = new List<RitsuSessionPreset>();
            public List<RitsuCollectionMods> CollectionMods { get; set; } = new List<RitsuCollectionMods>();
            public Dictionary<Guid, HashSet<Guid>> MarkedScores { get; set; } = new Dictionary<Guid, HashSet<Guid>>();
            public Dictionary<string, RitsuMenuOrder> MenuOrders { get; set; } = new Dictionary<string, RitsuMenuOrder>();
            public HashSet<Guid> ExclusiveFolders { get; set; } = new HashSet<Guid>();

            public LibraryData Copy() => new LibraryData
            {
                Searches = new List<RitsuPinnedSearch>(Searches),
                SmartCollections = new List<RitsuSmartCollection>(SmartCollections),
                Subgroups = new List<RitsuSubgroup>(Subgroups),
                Presets = new List<RitsuSessionPreset>(Presets),
                CollectionMods = new List<RitsuCollectionMods>(CollectionMods),
                MarkedScores = MarkedScores.ToDictionary(p => p.Key, p => new HashSet<Guid>(p.Value)),
                MenuOrders = new Dictionary<string, RitsuMenuOrder>(MenuOrders),
                ExclusiveFolders = new HashSet<Guid>(ExclusiveFolders),
            };
        }
    }

    internal sealed record RitsuSearchState(string Query, string Collection, double MinimumStars, double MaximumStars,
                                            double MinimumPP, double MaximumPP, bool Converted, SortMode Sort, GroupMode Group,
                                            bool ReverseSort, bool ReverseGroup, int PPGroupInterval, bool CalculatePerformance);

    internal sealed record RitsuPinnedSearch(Guid Id, string Name, RitsuSearchState State);
    internal sealed record RitsuSmartCollection(Guid Id, Guid SearchId, string Name);
    /// <summary>
    /// A folder inside a collection. <see cref="ParentId"/> is null for a folder directly below the collection,
    /// otherwise it names another folder of the same collection. Folders saved before nesting existed have no parent.
    /// <see cref="Hashes"/> are the difficulties placed directly in this folder; they are always members of the collection.
    /// </summary>
    internal sealed record RitsuSubgroup(Guid Id, Guid CollectionId, string Name, string[] Hashes, Guid? ParentId = null);
    internal sealed record RitsuSessionPreset(Guid Id, string Name, string Ruleset, string Mods, string Skin, int HudVisibility, bool KeyOverlay, RitsuSearchState Search);
    internal sealed record RitsuCollectionMods(Guid CollectionId, string Hash, string Ruleset, string Mods);

    internal enum RitsuMenuOrderMode
    {
        Manual,
        Alphabetical,
        MostUsed,
    }

    internal sealed record RitsuMenuOrder
    {
        public RitsuMenuOrderMode Mode { get; init; }
        public string[] Order { get; init; } = Array.Empty<string>();
        public string[] Pins { get; init; } = Array.Empty<string>();
        public Dictionary<string, int> Uses { get; init; } = new Dictionary<string, int>();

        public T[] Apply<T>(IEnumerable<T> items, Func<T, string> key, Func<T, string> label)
        {
            var ordered = items.OrderByDescending(item => Pins.Contains(key(item)));
            return (Mode switch
            {
                RitsuMenuOrderMode.Alphabetical => ordered.ThenBy(label, StringComparer.CurrentCultureIgnoreCase),
                RitsuMenuOrderMode.MostUsed => ordered.ThenByDescending(item => Uses.GetValueOrDefault(key(item))),
                _ => ordered.ThenBy(item => Array.IndexOf(Order, key(item)) is int index && index >= 0 ? index : int.MaxValue),
            }).ToArray();
        }
    }
}
