// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using osu.Framework.IO.Stores;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Skinning.Library;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: an interface element copied from a skin (Skin Workshop interface library).</summary>
    /// <param name="ID">The folder's name under <c>ritsu/interfaces/pieces</c>.</param>
    /// <param name="ComponentType">The legacy component it draws, as <c>Full.Type.Name, Assembly</c>.</param>
    /// <param name="ImageSet">The images copied.</param>
    /// <param name="SourceSkinID">The skin they were copied from.</param>
    /// <param name="SourceName">That skin's name when they were copied.</param>
    public record RitsuInterfacePiece(string ID, string ComponentType, [property: JsonConverter(typeof(StringEnumConverter))] LibraryComponentType ImageSet,
                                      Guid SourceSkinID, string SourceName);

    /// <summary>
    /// Ritsu: copies of skins' interface elements, in Ritsu's own data, shared by profiles like the interface versions. A piece is a folder holding
    /// the images, a <c>skin.ini</c> with the values that change how they are drawn, and <c>piece.json</c>. Equal copies from the same skin share one folder. Nothing is
    /// ever deleted here, and skins are never written.
    /// </summary>
    public class RitsuInterfacePieceStore
    {
        private const string record_file = "piece.json";
        private const string configuration_file = "skin.ini";

        private readonly Storage storage;
        private readonly HashSet<string> reported = new HashSet<string>();

        public RitsuInterfacePieceStore(Storage gameStorage)
        {
            storage = gameStorage.GetStorageForDirectory("ritsu/interfaces/pieces");
        }

        /// <summary>Copies an element's files and returns its piece's id. The same input gives the same id, and an existing folder is kept as it is.</summary>
        public string Create(Type component, LibraryComponentType imageSet, Guid sourceSkinID, string sourceName, IReadOnlyDictionary<string, byte[]> files,
                             IReadOnlyDictionary<string, string> config)
        {
            string id = idOf(component, imageSet, sourceSkinID, sourceName, files, config);

            if (storage.Exists($"{id}/{record_file}"))
                return id;

            var folder = storage.GetStorageForDirectory(id);

            foreach (var (name, content) in files)
            {
                using var stream = folder.CreateFileSafely(Path.GetFileName(name));
                stream.Write(content);
            }

            using (var stream = folder.CreateFileSafely(configuration_file))
                stream.Write(SkinIni(sourceName, config));

            // Written last: a folder without it is an unfinished copy and is written again.
            var record = new RitsuInterfacePiece(id, $"{component.FullName}, {component.Assembly.GetName().Name}", imageSet, sourceSkinID, singleLine(sourceName));
            using (var stream = folder.CreateFileSafely(record_file))
                stream.Write(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(record, Formatting.Indented)));

            return id;
        }

        /// <summary>The piece, or null when its folder is missing or unreadable.</summary>
        public RitsuInterfacePiece? Get(string id)
        {
            if (!isValid(id) || !storage.Exists($"{id}/{record_file}"))
            {
                report(id, "is missing");
                return null;
            }

            try
            {
                using var reader = new StreamReader(storage.GetStream($"{id}/{record_file}"));
                var piece = JsonConvert.DeserializeObject<RitsuInterfacePiece>(reader.ReadToEnd());
                return piece == null ? null : piece with { ID = id };
            }
            catch (Exception e)
            {
                report(id, $"could not be read ({e.Message})");
                return null;
            }
        }

        /// <summary>The piece's files (images and <c>skin.ini</c>), or null when its folder is missing.</summary>
        public IResourceStore<byte[]>? FilesOf(string id)
            => isValid(id) && storage.Exists($"{id}/{record_file}") ? new StorageBackedResourceStore(storage.GetStorageForDirectory(id)) : null;

        /// <summary>The <c>skin.ini</c> of a piece: its source's name and the values that change how its files are drawn.</summary>
        public static byte[] SkinIni(string sourceName, IReadOnlyDictionary<string, string> config)
        {
            var ini = new StringBuilder("[General]\n");
            ini.Append($"Name: {singleLine(sourceName)}\n");

            foreach (var (key, value) in config.OrderBy(c => c.Key, StringComparer.Ordinal))
                ini.Append($"{singleLine(key)}: {singleLine(value)}\n");

            return Encoding.UTF8.GetBytes(ini.ToString());
        }

        private void report(string id, string problem)
        {
            lock (reported)
            {
                if (reported.Add(id))
                    Logger.Log($"Ritsu: the interface piece {id} {problem}; the active skin draws its element instead.");
            }
        }

        // Ids are 16 lower-case hexadecimal characters: nothing else names a folder here.
        private static bool isValid(string id) => id.Length == 16 && id.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

        private static string singleLine(string text) => text.Replace('\r', ' ').Replace('\n', ' ');

        // The source is part of the id: equal files from two skins are two pieces, each naming and marking its own skin.
        private static string idOf(Type component, LibraryComponentType imageSet, Guid sourceSkinID, string sourceName, IReadOnlyDictionary<string, byte[]> files,
                                   IReadOnlyDictionary<string, string> config)
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

            void add(string text) => hash.AppendData(Encoding.UTF8.GetBytes(text + "\0"));

            add(component.FullName ?? component.Name);
            add(imageSet.ToString());
            add(sourceSkinID.ToString());
            add(sourceName);

            foreach (var (name, content) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                add(name);
                hash.AppendData(content);
            }

            foreach (var (key, value) in config.OrderBy(c => c.Key, StringComparer.Ordinal))
                add($"{key}={value}");

            return Convert.ToHexString(hash.GetHashAndReset())[..16].ToLowerInvariant();
        }
    }
}
