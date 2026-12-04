// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Skinning.Retouches;

namespace osu.Game.Skinning.Library
{
    /// <summary>
    /// Puts a library component on a skin's retouch draft. Its files are copied into the skin's retouch folder, so the placed
    /// component never depends on the library afterwards; nothing is written into the skin itself.
    /// </summary>
    public static class LibraryPlacement
    {
        private const string high_resolution = "@2x";

        /// <param name="component">The library component to place.</param>
        /// <param name="library">The library holding its files.</param>
        /// <param name="retouchStore">Where the copies go.</param>
        /// <param name="targetSkin">The ID of the skin being retouched.</param>
        /// <param name="targetSkinSource">The skin being retouched, for its font prefixes.</param>
        /// <param name="draft">The retouch draft to change. Layers the component lacks are left to the skin's own files.</param>
        public static void Place(LibraryComponent component, ComponentLibraryStore library, SkinRetouchStore retouchStore, Guid targetSkin, ISkin targetSkinSource,
                                 SkinRetouches draft)
        {
            bool sounds = component.Type == LibraryComponentType.SoundSet;
            var retouchFiles = sounds ? draft.Samples : draft.Images;
            string? glyphPrefix = glyphPrefixOf(component.Type, targetSkinSource, draft);

            // One retouch file per lookup: when both resolutions exist, the high resolution one is drawn at its own scale.
            var layers = component.Files.Keys
                                  .GroupBy(stripResolution)
                                  .Select(g => (Name: g.Key, Layer: g.OrderByDescending(l => l.EndsWith(high_resolution, StringComparison.Ordinal)).First()))
                                  .ToList();

            clearReplacedAnimations(component.Type, layers.Select(l => l.Name).ToHashSet(), retouchFiles);

            foreach (var (name, layer) in layers)
            {
                string? sourcePath = library.GetFilePath(component, layer);
                if (sourcePath == null)
                    continue;

                string key = glyphPrefix != null ? $"{glyphPrefix}-{name}" : name;
                string importName = layer.EndsWith(high_resolution, StringComparison.Ordinal) ? key + high_resolution : key;

                // Retouch import names are plain file names; a font prefix's folder is kept in the key only.
                retouchFiles[key] = retouchStore.ImportFile(targetSkin, sourcePath, sounds ? "samples" : "images", importName.Replace('/', '_').Replace('\\', '_'));
            }

            foreach (var (setting, value) in component.Config)
                draft.Config[setting] = value;
        }

        /// <summary>
        /// Removes the draft's frames and single image of every animation the component brings, so old frames never mix with new ones.
        /// </summary>
        private static void clearReplacedAnimations(LibraryComponentType type, IReadOnlySet<string> placedNames, Dictionary<string, string> retouchFiles)
        {
            foreach (string baseName in LibraryComponentLayers.For(type))
            {
                if (SkinRetouchResolver.AnimationPrefix(baseName) is not string framePrefix)
                    continue;

                if (!placedNames.Any(n => n == baseName || isFrame(n, framePrefix)))
                    continue;

                foreach (string key in retouchFiles.Keys.Where(k => k == baseName || isFrame(k, framePrefix)).ToList())
                    retouchFiles.Remove(key);
            }
        }

        private static bool isFrame(string name, string framePrefix) =>
            name.Length > framePrefix.Length && name.StartsWith(framePrefix, StringComparison.Ordinal) && name.AsSpan(framePrefix.Length).IndexOfAnyExceptInRange('0', '9') < 0;

        /// <summary>The target's prefix for a font or numbers component (a retouched prefix wins), or null for other types.</summary>
        private static string? glyphPrefixOf(LibraryComponentType type, ISkin target, SkinRetouches draft)
        {
            (LegacyFont font, string setting) = type switch
            {
                LibraryComponentType.ScoreFont => (LegacyFont.Score, nameof(SkinConfiguration.LegacySetting.ScorePrefix)),
                LibraryComponentType.ComboFont => (LegacyFont.Combo, nameof(SkinConfiguration.LegacySetting.ComboPrefix)),
                LibraryComponentType.HitCircleNumbers => (LegacyFont.HitCircle, nameof(SkinConfiguration.LegacySetting.HitCirclePrefix)),
                _ => (default, string.Empty),
            };

            if (setting.Length == 0)
                return null;

            string prefix = draft.Config.TryGetValue(setting, out string? retouched) ? retouched : target.GetFontPrefix(font);
            // The key is the exact name the game looks up, so the prefix is kept as the skin writes it.
            return prefix;
        }

        private static string stripResolution(string layer) =>
            layer.EndsWith(high_resolution, StringComparison.Ordinal) ? layer[..^high_resolution.Length] : layer;
    }
}
