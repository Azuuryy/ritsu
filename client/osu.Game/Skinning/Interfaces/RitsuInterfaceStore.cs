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
    /// Ritsu: the gameplay interface versions, in <c>ritsu/interfaces/gameplay/</c>, shared by every profile and never written into a skin
    /// (Skin Workshop interfaces, part 1).
    /// </summary>
    public class RitsuInterfaceStore
    {
        private const string active_file = "active.json";

        private readonly Storage storage;
        private readonly List<RitsuInterfaceVersion> versions = new List<RitsuInterfaceVersion>();
        private readonly List<string> failedFiles = new List<string>();
        private string? activeID;

        /// <summary>Raised after a save, a deletion or a change of the active version.</summary>
        public event Action? Changed;

        /// <summary>The screen these versions lay out.</summary>
        public RitsuInterfaceScreen Screen { get; }

        public RitsuInterfaceStore(Storage gameStorage, RitsuInterfaceScreen screen = RitsuInterfaceScreen.Gameplay)
        {
            Screen = screen;
            // Ritsu: each screen keeps its versions in its own folder (Interface Workshop, part 1a).
            storage = gameStorage.GetStorageForDirectory(screen == RitsuInterfaceScreen.SongSelect ? "ritsu/interfaces/song-select" : "ritsu/interfaces/gameplay");
            load();
        }

        public IReadOnlyList<RitsuInterfaceVersion> Versions => versions;

        /// <summary>Files that could not be read. They are left on disk as they are.</summary>
        public IReadOnlyList<string> FailedFiles => failedFiles;

        public string? ActiveID
        {
            get => activeID;
            set
            {
                if (activeID == value)
                    return;

                activeID = value;
                LocalDurableFile.WriteText(storage, active_file, JsonConvert.SerializeObject(new ActiveFile { ID = value }, Formatting.Indented));
                Changed?.Invoke();
            }
        }

        public RitsuInterfaceVersion? Active => versions.FirstOrDefault(v => v.ID == activeID);

        public void Save(RitsuInterfaceVersion version)
        {
            version.FormatVersion = RitsuInterfaceVersion.CURRENT_FORMAT;

            LocalDurableFile.WriteText(storage, fileFor(version.ID), JsonConvert.SerializeObject(version, Formatting.Indented));

            int index = versions.FindIndex(v => v.ID == version.ID);
            if (index >= 0)
                versions[index] = version;
            else
                versions.Add(version);

            Changed?.Invoke();
        }

        public void Delete(string id)
        {
            storage.Delete(fileFor(id));
            storage.Delete(fileFor(id) + LocalDurableFile.BACKUP_SUFFIX);
            versions.RemoveAll(v => v.ID == id);

            if (activeID == id)
                ActiveID = null;
            else
                Changed?.Invoke();
        }

        private static string fileFor(string id) => $"{id}.json";

        private void load()
        {
            foreach (string path in storage.GetFiles(".", "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                if (Path.GetFileName(path) == active_file)
                    continue;

                var version = read<RitsuInterfaceVersion>(path, v => v.FormatVersion <= RitsuInterfaceVersion.CURRENT_FORMAT && !string.IsNullOrEmpty(v.ID));

                if (version != null)
                    versions.Add(version);
                else
                    failedFiles.Add(path);
            }

            activeID = read<ActiveFile>(active_file, _ => true)?.ID;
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
                    Logger.Log($"Ritsu: could not read interface file {candidate} ({e.Message}).");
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
