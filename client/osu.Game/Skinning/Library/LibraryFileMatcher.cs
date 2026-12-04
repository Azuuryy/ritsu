// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace osu.Game.Skinning.Library
{
    /// <summary>
    /// Builds a library component from files named the way skins name them (<c>cursortrail@2x.png</c>, <c>score-0.png</c>,
    /// <c>hit300-1.png</c>), choosing among a category's types the one most of the files belong to.
    /// </summary>
    public static class LibraryFileMatcher
    {
        private static readonly string[] image_extensions = { ".png", ".jpg" };
        private static readonly string[] sample_extensions = { ".wav", ".ogg", ".mp3" };

        public readonly record struct Result(LibraryComponentType? Type, IReadOnlyDictionary<string, string> Files, IReadOnlyList<string> Skipped);

        /// <summary>
        /// Matches <paramref name="paths"/> to the layers of one of <paramref name="types"/>.
        /// <see cref="Result.Files"/> maps a component file name (<c>&lt;layer&gt;[@2x].&lt;extension&gt;</c>) to its source path;
        /// files that match no layer of the chosen type are <see cref="Result.Skipped"/>, by file name.
        /// </summary>
        public static Result Match(IReadOnlyList<LibraryComponentType> types, IReadOnlyList<string> paths)
        {
            LibraryComponentType? best = null;
            Dictionary<string, string> bestFiles = new Dictionary<string, string>();

            foreach (var type in types)
            {
                var files = new Dictionary<string, string>();

                foreach (string path in paths)
                {
                    if (fileNameFor(type, Path.GetFileName(path)) is string fileName)
                        files.TryAdd(fileName, path);
                }

                if (files.Count > bestFiles.Count)
                {
                    best = type;
                    bestFiles = files;
                }
            }

            var used = bestFiles.Values.ToHashSet();
            return new Result(best, bestFiles, paths.Where(p => !used.Contains(p)).Select(Path.GetFileName).OfType<string>().ToList());
        }

        /// <summary>The component file name <paramref name="fileName"/> becomes in a component of <paramref name="type"/>, or null.</summary>
        private static string? fileNameFor(LibraryComponentType type, string fileName)
        {
            string extension = Path.GetExtension(fileName).ToLowerInvariant();
            if (!(type == LibraryComponentType.SoundSet ? sample_extensions : image_extensions).Contains(extension))
                return null;

            string stem = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
            bool retina = stem.EndsWith("@2x", StringComparison.Ordinal);
            if (retina)
                stem = stem[..^3];

            var layers = LibraryComponentLayers.For(type);
            string? layer = null;

            if (isGlyphType(type))
            {
                // Fonts are named "<prefix>-<glyph>"; the prefix is the source skin's and is not kept.
                string glyph = stem[(stem.LastIndexOf('-') + 1)..];
                if (layers.Contains(glyph))
                    layer = glyph;
            }
            else if (layers.Contains(stem))
                layer = stem;
            else
            {
                foreach (string baseName in layers)
                {
                    if (Retouches.SkinRetouchResolver.AnimationPrefix(baseName) is string framePrefix && stem.Length > framePrefix.Length
                        && stem.StartsWith(framePrefix, StringComparison.Ordinal) && stem.AsSpan(framePrefix.Length).IndexOfAnyExceptInRange('0', '9') < 0)
                        layer = stem;
                }
            }

            return layer == null ? null : $"{layer}{(retina ? "@2x" : string.Empty)}{extension}";
        }

        private static bool isGlyphType(LibraryComponentType type) =>
            type is LibraryComponentType.ScoreFont or LibraryComponentType.ComboFont or LibraryComponentType.HitCircleNumbers;

        /// <summary>The name of a type as shown to the player.</summary>
        public static string TitleOf(LibraryComponentType type) => type switch
        {
            LibraryComponentType.HitCircle => "Hit circle",
            LibraryComponentType.ApproachCircle => "Approach circle",
            LibraryComponentType.HitCircleNumbers => "Hit circle numbers",
            LibraryComponentType.SliderBall => "Slider ball",
            LibraryComponentType.Spinner => "Spinner",
            LibraryComponentType.Cursor => "Cursor",
            LibraryComponentType.HitJudgements => "Hit judgements",
            LibraryComponentType.FollowPoint => "Follow point",
            LibraryComponentType.HealthBar => "Health bar",
            LibraryComponentType.ScoreFont => "Score font",
            LibraryComponentType.ComboFont => "Combo font",
            LibraryComponentType.SoundSet => "Sound set",
            _ => type.ToString(),
        };
    }
}
