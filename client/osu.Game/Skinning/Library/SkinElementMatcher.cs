// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Game.Skinning.Retouches;

namespace osu.Game.Skinning.Library
{
    /// <summary>
    /// Ritsu: decides from file names alone whether a skin has its own version of an element, so the Skin Workshop library can list
    /// the skins worth showing without reading any image or sound.
    /// </summary>
    public static class SkinElementMatcher
    {
        private static readonly string[] image_extensions = { ".png", ".jpg" };
        private static readonly string[] sample_extensions = { ".wav", ".ogg", ".mp3" };

        /// <param name="type">The element.</param>
        /// <param name="fileNames">The skin's file names, as stored (folders included).</param>
        /// <param name="glyphPrefix">For numbers and fonts, the skin's prefix as its skin.ini writes it; null for the default prefix.</param>
        /// <param name="saved">The skin's saved retouches: an imported file for the element counts as the skin's own.</param>
        public static bool HasOwn(LibraryComponentType type, IEnumerable<string> fileNames, string? glyphPrefix, SkinRetouches saved)
        {
            bool sounds = type == LibraryComponentType.SoundSet;
            string[] extensions = sounds ? sample_extensions : image_extensions;
            var names = lookupNames(type, glyphPrefix);

            foreach (string file in fileNames)
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();

                if (extensions.Contains(extension) && matches(type, names, normalise(file[..^extension.Length])))
                    return true;
            }

            return (sounds ? saved.Samples : saved.Images).Keys.Any(key => matches(type, names, normalise(key)));
        }

        /// <summary>The element's lookup names: layers, or <c>prefix-glyph</c> for numbers and fonts.</summary>
        private static HashSet<string> lookupNames(LibraryComponentType type, string? glyphPrefix)
        {
            var layers = LibraryComponentLayers.For(type);

            // Ritsu: compared like file names, lower case (rank letters are upper case: ranking-S-small).
            if (defaultPrefix(type) is not string fallback)
                return layers.Select(normalise).ToHashSet();

            string prefix = normalise(glyphPrefix ?? fallback);
            return layers.Select(glyph => $"{prefix}-{glyph}").ToHashSet();
        }

        private static bool matches(LibraryComponentType type, HashSet<string> names, string name)
        {
            if (names.Contains(name))
                return true;

            // Glyph names are never animated.
            if (defaultPrefix(type) != null)
                return false;

            foreach (string layer in LibraryComponentLayers.For(type))
            {
                if (SkinRetouchResolver.AnimationPrefix(layer) is not string framePrefix)
                    continue;

                if (name.Length > framePrefix.Length && name.StartsWith(framePrefix, StringComparison.Ordinal)
                                                     && name.AsSpan(framePrefix.Length).IndexOfAnyExceptInRange('0', '9') < 0)
                    return true;
            }

            return false;
        }

        // The default prefixes (LegacySkinExtensions.GetFontPrefix), or null for elements without glyphs.
        private static string? defaultPrefix(LibraryComponentType type) => type switch
        {
            LibraryComponentType.HitCircleNumbers => "default",
            LibraryComponentType.ScoreFont or LibraryComponentType.ComboFont => "score",
            _ => null,
        };

        /// <summary>Lower case, <c>/</c> as the folder separator, without the <c>@2x</c> suffix.</summary>
        private static string normalise(string name)
        {
            name = name.Replace('\\', '/').ToLowerInvariant();
            return name.EndsWith("@2x", StringComparison.Ordinal) ? name[..^3] : name;
        }
    }
}
