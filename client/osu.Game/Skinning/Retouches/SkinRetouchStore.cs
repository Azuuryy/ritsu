// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Buffers;
using System.IO;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.LocalPriority;

namespace osu.Game.Skinning.Retouches
{
    public class SkinRetouchStore
    {
        // Ritsu: also reject Windows filename punctuation when running on Unix.
        private static readonly SearchValues<char> invalid_import_characters = SearchValues.Create(new string(Path.GetInvalidFileNameChars()) + "/\\:\"<>|?*");

        private readonly Storage storage;

        public event Action<Guid>? Saved;

        public SkinRetouchStore(Storage gameStorage) => storage = gameStorage.GetStorageForDirectory("ritsu/skins");

        public SkinRetouches Load(Guid skinId)
        {
            string path = $"{skinId}/retouches.json";

            try
            {
                SkinRetouches? result = LocalDurableFile.Read(storage, path, text =>
                {
                    var parsed = JsonConvert.DeserializeObject<SkinRetouches>(text);
                    if (parsed != null && parsed.Version > SkinRetouches.CURRENT_VERSION)
                        throw new NotSupportedException($"Unsupported retouch version {parsed.Version}.");
                    parsed?.Clamp();
                    return parsed;
                });
                return result ?? new SkinRetouches();
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Ritsu: could not load retouches for skin {skinId}; using empty retouches.");
                return new SkinRetouches();
            }
        }

        public void Save(Guid skinId, SkinRetouches retouches)
        {
            string path = $"{skinId}/retouches.json";
            LocalDurableFile.WriteText(storage, path, JsonConvert.SerializeObject(retouches, Formatting.Indented));
            Saved?.Invoke(skinId);
        }

        public string ImportFile(Guid skinId, string sourcePath, string kind, string name)
        {
            // Ritsu: a retina source keeps its suffix even when the name has none.
            bool retinaSource = Path.GetFileNameWithoutExtension(sourcePath).EndsWith("@2x", StringComparison.OrdinalIgnoreCase);
            return import(skinId, Path.GetExtension(sourcePath), kind, name, retinaSource, targetPath => File.Copy(sourcePath, targetPath));
        }

        /// <summary>Writes <paramref name="content"/> as a new retouch file, named and checked like <see cref="ImportFile"/>.</summary>
        public string ImportContent(Guid skinId, byte[] content, string extension, string kind, string name) =>
            import(skinId, extension, kind, name, false, targetPath => File.WriteAllBytes(targetPath, content));

        private string import(Guid skinId, string extension, string kind, string name, bool retinaSource, Action<string> write)
        {
            if (kind != "images" && kind != "samples")
                throw new ArgumentException("Kind must be 'images' or 'samples'.", nameof(kind));

            // Ritsu: import keys must be portable file names, even on platforms with fewer invalid characters.
            if (string.IsNullOrWhiteSpace(name) || name.Contains("..", StringComparison.Ordinal)
                || name.AsSpan().ContainsAny(invalid_import_characters)
                || name.EndsWith('.') || name.EndsWith(' '))
                throw new ArgumentException("Name must be a plain file name.", nameof(name));

            extension = extension.ToLowerInvariant();
            // Ritsu: imported files are immutable references from drafts and saved retouches, so every import gets its own name.
            bool nameHasRetinaSuffix = name.EndsWith("@2x", StringComparison.OrdinalIgnoreCase);
            bool retina = nameHasRetinaSuffix || retinaSource;
            string baseName = nameHasRetinaSuffix ? name[..^3] : name;
            string uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
            string relativePath = $"{kind}/{baseName}-{uniqueSuffix}{(retina ? "@2x" : string.Empty)}{extension}";
            var targetStorage = GetSkinStorage(skinId);
            // Ritsu: NativeStorage's prefix check alone does not enforce a directory boundary.
            string kindPath = targetStorage.GetFullPath(kind);
            string targetPath = targetStorage.GetFullPath(relativePath);
            if (!string.Equals(Path.GetDirectoryName(targetPath), kindPath, StringComparison.Ordinal))
                throw new ArgumentException("The import must stay inside its kind folder.", nameof(name));

            Directory.CreateDirectory(kindPath);
            write(targetPath);
            return relativePath.Replace('\\', '/');
        }

        public Storage GetSkinStorage(Guid skinId) => storage.GetStorageForDirectory(skinId.ToString());
    }
}
