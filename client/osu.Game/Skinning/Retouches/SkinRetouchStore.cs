// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.IO;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.LocalPriority;

namespace osu.Game.Skinning.Retouches
{
    public class SkinRetouchStore
    {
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
            if (kind != "images" && kind != "samples")
                throw new ArgumentException("Kind must be 'images' or 'samples'.", nameof(kind));

            string extension = Path.GetExtension(sourcePath).ToLowerInvariant();
            string relativePath = $"{kind}/{name}{extension}";
            var targetStorage = GetSkinStorage(skinId);
            string targetPath = targetStorage.GetFullPath(relativePath, true);
            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
            File.Copy(sourcePath, targetPath, true);
            return relativePath.Replace('\\', '/');
        }

        public Storage GetSkinStorage(Guid skinId) => storage.GetStorageForDirectory(skinId.ToString());
    }
}
