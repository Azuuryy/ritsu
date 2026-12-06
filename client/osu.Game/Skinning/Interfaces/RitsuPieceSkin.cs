// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.IO;
using osu.Framework.IO.Stores;
using osu.Game.IO;
using osu.Game.Skinning.Library;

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
