// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.IO;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.IO.Stores;
using osu.Game.IO;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>
    /// Ritsu: a legacy skin made of one interface element's files (a copied piece, or a library tile's picture). What it does not have is left to
    /// the skin around it.
    /// </summary>
    public class RitsuPieceSkin : LegacySkin
    {
        public RitsuPieceSkin(string name, IResourceStore<byte[]> files, IStorageResourceProvider? resources)
            : base(new SkinInfo { Name = name }, resources, files)
        {
        }

        /// <summary>The skin.ini values a piece keeps: the source's drawing settings, its Version, the font prefixes its renamed glyphs use, its colour.</summary>
        public static IReadOnlyDictionary<string, string> ConfigFor(LibraryComponentType imageSet, IReadOnlyDictionary<string, string> config, string version,
                                                                   SkinRetouches retouches)
        {
            var pieceConfig = new Dictionary<string, string>(config) { ["Version"] = version };

            // Normalise renames glyphs to the default prefix; naming it here keeps the active skin's own prefix (fonts/score) from being used.
            if (imageSet is LibraryComponentType.ScoreFont or LibraryComponentType.ComboFont)
            {
                pieceConfig["ScorePrefix"] = "score";
                pieceConfig["ComboPrefix"] = "score";
            }

            string? colour = imageSet switch
            {
                LibraryComponentType.HealthBar => retouches.HealthBarColour,
                LibraryComponentType.ScoreFont => retouches.ScoreFontColour,
                LibraryComponentType.ComboFont => retouches.ComboFontColour,
                _ => null,
            };

            if (!string.IsNullOrWhiteSpace(colour))
                pieceConfig[COLOUR_KEY] = colour.Trim();

            return pieceConfig;
        }

        /// <summary>The skin.ini key holding the colour retouch the source skin applied to the element.</summary>
        public const string COLOUR_KEY = "RitsuColour";

        /// <summary>
        /// The element's colour retouch is the piece's own: its copied colour, else white, so the active skin's retouch never tints it.
        /// </summary>
        public override IBindable<TValue>? GetConfig<TLookup, TValue>(TLookup lookup)
        {
            if (lookup is RitsuSkinSetting setting && setting is RitsuSkinSetting.HealthBarColour or RitsuSkinSetting.ScoreFontColour or RitsuSkinSetting.ComboFontColour)
            {
                Color4 colour = Configuration.ConfigDictionary.TryGetValue(COLOUR_KEY, out string? hex) && Colour4.TryParseHex(hex, out var parsed)
                    ? parsed
                    : Color4.White;
                return new Bindable<Color4>(colour) as IBindable<TValue>;
            }

            return base.GetConfig<TLookup, TValue>(lookup);
        }

        /// <summary>
        /// The files of <paramref name="imageSet"/> as <see cref="SkinComponentReader.Read"/> gives them, renamed to what this skin looks up: font glyphs
        /// (<c>0@2x.png</c>, <c>comma.png</c>) take the default font prefix (<c>score-0@2x.png</c>), since a piece's <c>skin.ini</c> sets none.
        /// Folders are dropped; other sets keep their names.
        /// </summary>
        public static IReadOnlyDictionary<string, byte[]> Normalise(LibraryComponentType imageSet, IReadOnlyDictionary<string, byte[]> files)
        {
            bool glyphs = imageSet is LibraryComponentType.ScoreFont or LibraryComponentType.ComboFont;
            var normalised = new Dictionary<string, byte[]>();

            foreach (var (name, content) in files)
            {
                string file = Path.GetFileName(name.Replace('\\', '/'));
                normalised[glyphs ? $"score-{file}" : file] = content;
            }

            return normalised;
        }
    }
}
