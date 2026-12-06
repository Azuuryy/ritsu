// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Game.Database;
using osu.Game.IO;
using osu.Game.Skinning.Retouches;

namespace osu.Game.Skinning.Library
{
    /// <summary>
    /// Reads a component from an installed skin, for the Skin Workshop library. Each layer comes from the first of: the skin's imported
    /// retouch file, the skin's own file (for the built-in classic skin, the default legacy files). A layer the skin lacks is left out,
    /// so placing the component keeps the target's own. Only reads: nothing is written to the skin,
    /// its folder or the realm, so a linked osu!lazer skin is safe.
    /// </summary>
    public class SkinComponentReader
    {
        private static readonly string[] image_extensions = { ".png", ".jpg" };
        private static readonly string[] sample_extensions = { ".wav", ".ogg", ".mp3" };

        private readonly SkinRetouches retouches;
        private readonly Storage retouchStorage;
        private readonly IResourceStore<byte[]> skinFiles;
        // Only the built-in classic skin reads the default files: they are its own. Any other skin gives only what it has, so a layer
        // it lacks is never filled in with the classic one, and placing it keeps the target's own.
        private readonly IResourceStore<byte[]>? defaultFiles;
        private readonly Dictionary<string, string> skinConfig;

        /// <summary>
        /// Ritsu: the skin.ini <c>Version</c> as a skin.ini line would write it (<c>latest</c>, or a number); a skin without skin.ini counts as latest,
        /// as <see cref="LegacySkin"/> does. Copied pieces keep it, since some legacy elements are drawn differently by version.
        /// </summary>
        public string Version { get; }

        public SkinComponentReader(SkinInfo skin, SkinRetouches retouches, IStorageResourceProvider resources, Storage gameStorage)
        {
            this.retouches = retouches;
            retouchStorage = new SkinRetouchStore(gameStorage).GetSkinStorage(skin.ID);
            skinFiles = new RealmBackedResourceStore<SkinInfo>(skin.ToLive(resources.RealmAccess), resources.Files, null);
            defaultFiles = skin.ID == SkinInfo.CLASSIC_SKIN ? new NamespacedResourceStore<byte[]>(resources.Resources, "Skins/Legacy") : null;
            (skinConfig, Version) = readConfig(skinFiles);
        }

        /// <summary>
        /// The component's files (<c>&lt;layer&gt;[@2x].&lt;extension&gt;</c> → content, ready for <see cref="LibraryPlacement.Place"/>)
        /// and the skin.ini values of <see cref="LibraryComponentLayers.ConfigKeys"/> that the skin or its retouches set.
        /// </summary>
        public (IReadOnlyDictionary<string, byte[]> Files, IReadOnlyDictionary<string, string> Config) Read(LibraryComponentType type)
        {
            var files = new Dictionary<string, byte[]>();
            string? glyphPrefix = fontSetting(type);

            foreach (string layer in LibraryComponentLayers.For(type))
            {
                if (type == LibraryComponentType.SoundSet)
                    readLayer(files, layer, layer, layer, retouches.Samples, sample_extensions);
                else if (glyphPrefix != null)
                    readLayer(files, layer, $"{prefix(glyphPrefix)}-{layer}", $"{defaultPrefix(glyphPrefix)}-{layer}", retouches.Images, image_extensions);
                else
                    readLayer(files, layer, layer, layer, retouches.Images, image_extensions);
            }

            var config = new Dictionary<string, string>();

            foreach (string key in LibraryComponentLayers.ConfigKeys(type))
            {
                if (setting(key) is string value)
                    config[key] = value;
            }

            return (files, config);
        }

        /// <summary>
        /// Copies one layer, from the first source that has it, under the layer's name. Animated layers are never glyphs,
        /// so their frames keep their lookup names.
        /// </summary>
        private void readLayer(Dictionary<string, byte[]> files, string layer, string skinName, string defaultName, IReadOnlyDictionary<string, string> retouchFiles,
                               string[] extensions)
        {
            string? framePrefix = SkinRetouchResolver.AnimationPrefix(layer);

            if (readRetouch(files, layer, skinName, framePrefix, retouchFiles))
                return;

            if (readStore(files, skinFiles, layer, skinName, framePrefix, extensions))
                return;

            if (defaultFiles != null)
                readStore(files, defaultFiles, layer, defaultName, framePrefix, extensions);
        }

        // Same rule as the retouch resolver: imported frames replace the whole animation, else one imported image replaces it.
        private bool readRetouch(Dictionary<string, byte[]> files, string layer, string name, string? framePrefix, IReadOnlyDictionary<string, string> retouchFiles)
        {
            if (framePrefix != null && retouchFiles.ContainsKey(framePrefix + "0"))
            {
                for (int frame = 0; retouchFiles.TryGetValue(framePrefix + frame, out string? path); frame++)
                    addRetouch(files, framePrefix + frame, path);

                return true;
            }

            if (!retouchFiles.TryGetValue(name, out string? single))
                return false;

            addRetouch(files, layer, single);
            return true;
        }

        private void addRetouch(Dictionary<string, byte[]> files, string fileLayer, string relativePath)
        {
            if (!retouchStorage.Exists(relativePath))
                return;

            using var stream = retouchStorage.GetStream(relativePath);
            using var memory = new MemoryStream();
            stream.CopyTo(memory);

            bool retina = Path.GetFileNameWithoutExtension(relativePath).EndsWith("@2x", StringComparison.OrdinalIgnoreCase);
            files[$"{fileLayer}{(retina ? "@2x" : string.Empty)}{Path.GetExtension(relativePath).ToLowerInvariant()}"] = memory.ToArray();
        }

        /// <summary>Copies a layer's frames (until the first missing one), else its single file, at both resolutions.</summary>
        private static bool readStore(Dictionary<string, byte[]> files, IResourceStore<byte[]> store, string layer, string name, string? framePrefix,
                                      string[] extensions)
        {
            if (framePrefix != null && addFile(files, store, framePrefix + "0", framePrefix + "0", extensions))
            {
                for (int frame = 1; addFile(files, store, framePrefix + frame, framePrefix + frame, extensions); frame++)
                {
                }

                return true;
            }

            return addFile(files, store, name, layer, extensions);
        }

        /// <summary>Adds <paramref name="name"/> and <c>name@2x</c> under <paramref name="fileLayer"/>; true if either exists.</summary>
        private static bool addFile(Dictionary<string, byte[]> files, IResourceStore<byte[]> store, string name, string fileLayer, string[] extensions)
        {
            bool found = false;

            foreach (string resolution in new[] { string.Empty, "@2x" })
            {
                foreach (string extension in extensions)
                {
                    if (store.Get($"{name}{resolution}{extension}") is not byte[] content)
                        continue;

                    files[$"{fileLayer}{resolution}{extension}"] = content;
                    found = true;
                    break;
                }
            }

            return found;
        }

        private static string? fontSetting(LibraryComponentType type) => type switch
        {
            LibraryComponentType.ScoreFont => nameof(SkinConfiguration.LegacySetting.ScorePrefix),
            LibraryComponentType.ComboFont => nameof(SkinConfiguration.LegacySetting.ComboPrefix),
            LibraryComponentType.HitCircleNumbers => nameof(SkinConfiguration.LegacySetting.HitCirclePrefix),
            _ => null,
        };

        private string prefix(string fontSetting) => setting(fontSetting)?.Replace('\\', '/') ?? defaultPrefix(fontSetting);

        // The default legacy skin uses the default prefixes (LegacySkinExtensions.GetFontPrefix).
        private static string defaultPrefix(string fontSetting) => fontSetting == nameof(SkinConfiguration.LegacySetting.HitCirclePrefix) ? "default" : "score";

        /// <summary>A skin.ini value as the game reads it: the retouch value wins over the skin's own.</summary>
        private string? setting(string key) =>
            retouches.Config.TryGetValue(key, out string? retouched) ? retouched
            : skinConfig.TryGetValue(key, out string? own) ? own
            : null;

        private static (Dictionary<string, string>, string) readConfig(IResourceStore<byte[]> store)
        {
            var stream = store.GetStream(@"skin.ini");
            if (stream == null)
                return (new Dictionary<string, string>(), "latest");

            using (var reader = new LineBufferedReader(stream))
            {
                var configuration = new LegacySkinDecoder().Decode(reader);
                string version = configuration.IsLatestVersion || configuration.LegacyVersion == null
                    ? "latest"
                    : configuration.LegacyVersion.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return (configuration.ConfigDictionary, version);
            }
        }
    }
}
