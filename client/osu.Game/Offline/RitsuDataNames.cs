// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.IO;
using osu.Framework.Platform;
using osu.Game.IO;

namespace osu.Game.Offline
{
    /// <summary>
    /// The names of the files and folders Ritsu writes.
    /// Ritsu's own data folder uses the Ritsu names. The old torii names are only read as a fallback: the old file is copied once to the Ritsu name, and the original is never moved, changed or deleted.
    /// A linked osu!lazer folder is shared with other clients (the Torii client reads torii.ini there), so it keeps the old names and never gets a Ritsu-named file.
    /// </summary>
    public static class RitsuDataNames
    {
        public const string CONFIG_FILENAME = "ritsu.ini";
        public const string LEGACY_CONFIG_FILENAME = "torii.ini";

        public const string SIDECAR_FOLDER = "ritsu";
        public const string LEGACY_SIDECAR_FOLDER = "torii";

        public const string JOURNAL_FILENAME = "ritsu-difficulty-recalc.journal";
        public const string LEGACY_JOURNAL_FILENAME = "torii-difficulty-recalc.journal";
        public const string JOURNAL_MIGRATED_MARKER = "ritsu-difficulty-recalc.journal.migrated";

        public const string VULKAN_MARKER = ".ritsu-vulkan-session";
        public const string LEGACY_VULKAN_MARKER = ".torii-vulkan-session";

        /// <summary>
        /// Whether a custom data path counts as a linked folder. The same rule as the Ritsu client's linked-storage check in <see cref="OsuGameBase"/>:
        /// the path must be set and accessible.
        /// </summary>
        public static bool IsLinkedPath(string? customPath, bool accessible) => !string.IsNullOrEmpty(customPath) && accessible;

        /// <summary>
        /// Whether <paramref name="storage"/> is a linked osu!lazer folder (the same rule as <see cref="OsuGameBase"/>: <see cref="OsuStorage.CustomStoragePath"/> is set and <see cref="OsuStorage.Error"/> is not <see cref="OsuStorageError.NotAccessible"/>).
        /// </summary>
        public static bool IsLinkedStorage(Storage storage)
            => storage is OsuStorage osuStorage && IsLinkedPath(osuStorage.CustomStoragePath, osuStorage.Error != OsuStorageError.NotAccessible);

        public static bool IsOwnStorage(Storage storage) => !IsLinkedStorage(storage);

        public static string ConfigFileName(Storage storage) => IsOwnStorage(storage) ? CONFIG_FILENAME : LEGACY_CONFIG_FILENAME;

        public static string SidecarFolderName(Storage storage) => IsOwnStorage(storage) ? SIDECAR_FOLDER : LEGACY_SIDECAR_FOLDER;

        public static string RecalcJournalName(Storage storage) => IsOwnStorage(storage) ? JOURNAL_FILENAME : LEGACY_JOURNAL_FILENAME;

        public static string VulkanMarkerName(bool linked) => linked ? LEGACY_VULKAN_MARKER : VULKAN_MARKER;

        /// <summary>
        /// Copies <paramref name="legacyPath"/> to <paramref name="ritsuPath"/> when the Ritsu-named file does not exist yet and the legacy one does.
        /// The legacy file is never moved, changed or deleted. Returns whether a copy was made.
        /// </summary>
        public static bool CopyLegacyFileOnce(Storage storage, string legacyPath, string ritsuPath)
        {
            if (storage.Exists(ritsuPath) || !storage.Exists(legacyPath))
                return false;

            using (Stream source = storage.GetStream(legacyPath, FileAccess.Read, FileMode.Open))
            using (Stream destination = storage.CreateFileSafely(ritsuPath))
                source.CopyTo(destination);

            return true;
        }

        /// <summary>
        /// Own storage only: copies one sidecar file from <c>torii/</c> to <c>ritsu/</c> once. Linked storage is left alone.
        /// </summary>
        public static void MigrateSidecarFile(Storage baseStorage, string fileName)
        {
            if (IsLinkedStorage(baseStorage))
                return;

            CopyLegacyFileOnce(baseStorage, $"{LEGACY_SIDECAR_FOLDER}/{fileName}", $"{SIDECAR_FOLDER}/{fileName}");
        }

        /// <summary>
        /// Own storage only: makes the Ritsu recalc journal from the legacy one. The marker is written first, so a legacy journal that was already finished
        /// (and deleted from the Ritsu name) is never copied back. Linked storage is left alone.
        /// </summary>
        public static void MigrateRecalcJournal(Storage storage)
        {
            if (IsLinkedStorage(storage) || storage.Exists(JOURNAL_MIGRATED_MARKER))
                return;

            using (storage.GetStream(JOURNAL_MIGRATED_MARKER, FileAccess.Write, FileMode.Create))
            {
            }

            CopyLegacyFileOnce(storage, LEGACY_JOURNAL_FILENAME, JOURNAL_FILENAME);
        }
    }
}
