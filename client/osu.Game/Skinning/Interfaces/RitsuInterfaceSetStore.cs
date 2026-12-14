// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.LocalPriority;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>
    /// Ritsu: the interface sets, in <c>ritsu/interfaces/sets/</c>, shared by every profile and never written into a skin (part 2a).
    /// The built-in sets come first and are never stored or changed; editing one stores a copy instead.
    /// </summary>
    public class RitsuInterfaceSetStore
    {
        private const string active_file = "active.json";
        private const string conversion_marker = "converted";

        private readonly Storage storage;
        private readonly List<RitsuInterfaceSet> playerSets = new List<RitsuInterfaceSet>();
        private readonly List<string> failedFiles = new List<string>();
        private string activeID = RitsuBuiltInSets.LAZER;

        /// <summary>Raised after a save, a deletion or a change of the active set.</summary>
        public event Action? Changed;

        internal event Func<RitsuInterfaceSet, bool>? ActivationRequested;

        public RitsuInterfaceSetStore(Storage gameStorage)
        {
            storage = gameStorage.GetStorageForDirectory("ritsu/interfaces/sets");
            load();
        }

        /// <summary>The built-in sets, then the player's sets. Built-in entries are fresh copies.</summary>
        public IReadOnlyList<RitsuInterfaceSet> Sets => RitsuBuiltInSets.All.Concat(playerSets).ToList();

        /// <summary>Files that could not be read. They are left on disk as they are.</summary>
        public IReadOnlyList<string> FailedFiles => failedFiles;

        public string ActiveID
        {
            get => activeID;
            set
            {
                string id = Get(value) != null ? value : RitsuBuiltInSets.LAZER;

                if (activeID == id)
                    return;

                activeID = id;
                LocalDurableFile.WriteText(storage, active_file, JsonConvert.SerializeObject(new ActiveFile { ID = id }, Formatting.Indented));
                Changed?.Invoke();
            }
        }

        public RitsuInterfaceSet Active => Get(activeID) ?? RitsuBuiltInSets.All[0];

        internal bool ConversionComplete => storage.Exists(conversion_marker);

        internal void MarkConversionComplete() => LocalDurableFile.WriteText(storage, conversion_marker, "1");

        public void RequestActivation(string id)
        {
            if (id == ActiveID || Get(id) is not RitsuInterfaceSet requested)
                return;

            if (ActivationRequested?.GetInvocationList().Cast<Func<RitsuInterfaceSet, bool>>().Any(handle => handle(requested)) != true)
                ActiveID = id;
        }

        /// <summary>The set with this ID; built-in sets are returned as fresh copies.</summary>
        public RitsuInterfaceSet? Get(string? id)
        {
            if (id == null)
                return null;

            return RitsuBuiltInSets.All.FirstOrDefault(s => s.ID == id) ?? playerSets.FirstOrDefault(s => s.ID == id);
        }

        /// <summary>
        /// Changes a set and stores it. A built-in set is copied first ("Stable (copy)"); an unknown ID makes a copy of the active set, under that
        /// ID. Returns the ID the change was stored under. The active set does not change.
        /// </summary>
        public string Edit(string id, Action<RitsuInterfaceSet> change)
        {
            var existing = Get(id);
            RitsuInterfaceSet target;

            if (existing == null)
            {
                target = Active.Copy(UniqueName($"{Active.Name} (copy)"));
                target.ID = id;
            }
            else if (existing.IsBuiltIn)
                target = existing.Copy(UniqueName($"{existing.Name} (copy)"));
            else
                target = existing;

            change(target);
            save(target);
            return target.ID;
        }

        /// <summary>Stores a copy of a set, named after it ("Stable (copy)"). Returns the copy's ID; the active set does not change.</summary>
        public string Duplicate(string id)
        {
            var source = Get(id) ?? Active;
            var copy = source.Copy(UniqueName($"{source.Name} (copy)"));
            save(copy);
            return copy.ID;
        }

        /// <summary>Deletes a player's set. Built-in sets are never deleted. Deleting the active set makes Lazer active.</summary>
        public void Delete(string id)
        {
            if (RitsuBuiltInSets.IsBuiltIn(id) || playerSets.All(s => s.ID != id))
                return;

            storage.Delete(fileFor(id));
            storage.Delete(fileFor(id) + LocalDurableFile.BACKUP_SUFFIX);
            playerSets.RemoveAll(s => s.ID == id);

            if (activeID == id)
                ActiveID = RitsuBuiltInSets.LAZER;
            else
                Changed?.Invoke();
        }

        /// <summary>The name, or the name with a number, so that no two sets share it.</summary>
        public string UniqueName(string name)
        {
            var names = Sets.Select(s => s.Name).ToHashSet();

            if (!names.Contains(name))
                return name;

            for (int i = 2;; i++)
            {
                string candidate = $"{name} {i}";
                if (!names.Contains(candidate))
                    return candidate;
            }
        }

        private void save(RitsuInterfaceSet set)
        {
            set.FormatVersion = RitsuInterfaceSet.CURRENT_FORMAT;

            foreach (var entry in new[] { set.Gameplay, set.PlayMenu, set.ResultsLayout })
            {
                if (entry == null)
                    continue;

                entry.FormatVersion = RitsuInterfaceVersion.CURRENT_FORMAT;
                entry.ID = set.ID;
                entry.Name = set.Name;
            }

            LocalDurableFile.WriteText(storage, fileFor(set.ID), JsonConvert.SerializeObject(set, Formatting.Indented));

            int index = playerSets.FindIndex(s => s.ID == set.ID);
            if (index >= 0)
                playerSets[index] = set;
            else
                playerSets.Add(set);

            Changed?.Invoke();
        }

        private static string fileFor(string id) => $"{id}.json";

        private void load()
        {
            foreach (string path in storage.GetFiles(".", "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                if (Path.GetFileName(path) == active_file)
                    continue;

                var set = read<RitsuInterfaceSet>(path, s => s.FormatVersion <= RitsuInterfaceSet.CURRENT_FORMAT && !string.IsNullOrEmpty(s.ID)
                                                             && !RitsuBuiltInSets.IsBuiltIn(s.ID)
                                                             && (s.Gameplay == null || s.Gameplay.HasValidStructure)
                                                             && (s.PlayMenu == null || s.PlayMenu.HasValidStructure)
                                                             && (s.ResultsLayout == null || s.ResultsLayout.HasValidStructure));

                if (set != null && playerSets.All(s => s.ID != set.ID))
                    playerSets.Add(set);
                else
                    failedFiles.Add(path);
            }

            string? stored = read<ActiveFile>(active_file, _ => true)?.ID;
            activeID = Get(stored) != null ? stored! : RitsuBuiltInSets.LAZER;
        }

        /// <summary>Reads a file, or its backup if it cannot be read. Never moves or rewrites either.</summary>
        private T? read<T>(string path, Func<T, bool> valid) where T : class
        {
            foreach (string candidate in new[] { path, path + LocalDurableFile.BACKUP_SUFFIX })
            {
                if (!storage.Exists(candidate))
                    continue;

                try
                {
                    using var stream = storage.GetStream(candidate);
                    using var reader = new StreamReader(stream);
                    var parsed = JsonConvert.DeserializeObject<T>(reader.ReadToEnd());

                    if (parsed != null && valid(parsed))
                        return parsed;
                }
                catch (Exception e)
                {
                    Logger.Log($"Ritsu: could not read interface set file {candidate} ({e.Message}).");
                }
            }

            return null;
        }

        private class ActiveFile
        {
            public string? ID { get; set; }
        }
    }
}
