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
    /// Ritsu: the interface versions saved per screen before interface sets, in <c>ritsu/interfaces/gameplay/</c> and
    /// <c>ritsu/interfaces/song-select/</c>. Read only, for the conversion to sets: the folder is never written, moved or deleted (part 2a).
    /// </summary>
    public class RitsuInterfaceFolder
    {
        private const string active_file = "active.json";

        private readonly Storage storage;
        private readonly List<RitsuInterfaceVersion> versions = new List<RitsuInterfaceVersion>();
        private readonly List<string> failedFiles = new List<string>();

        public RitsuInterfaceScreen Screen { get; }

        public RitsuInterfaceFolder(Storage gameStorage, RitsuInterfaceScreen screen)
        {
            Screen = screen;
            storage = gameStorage.GetStorageForDirectory(screen switch
            {
                RitsuInterfaceScreen.Gameplay => "ritsu/interfaces/gameplay",
                RitsuInterfaceScreen.SongSelect => "ritsu/interfaces/song-select",
                _ => throw new ArgumentOutOfRangeException(nameof(screen)),
            });
            load();
        }

        public IReadOnlyList<RitsuInterfaceVersion> Versions => versions;

        /// <summary>Files that could not be read. They are left on disk as they are.</summary>
        public IReadOnlyList<string> FailedFiles => failedFiles;

        public string? ActiveID { get; private set; }

        public RitsuInterfaceVersion? Active => versions.FirstOrDefault(v => v.ID == ActiveID);

        private void load()
        {
            foreach (string path in storage.GetFiles(".", "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                if (Path.GetFileName(path) == active_file)
                    continue;

                var version = read<RitsuInterfaceVersion>(path, v => v.HasValidStructure && !string.IsNullOrEmpty(v.ID));

                if (version != null)
                    versions.Add(version);
                else
                    failedFiles.Add(path);
            }

            ActiveID = read<ActiveFile>(active_file, _ => true)?.ID;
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
