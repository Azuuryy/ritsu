// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using SharpFNT;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Advanced;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// Ritsu: the stable interface's Aller font with shorter digits. osu!stable draws its figures lower than those of the bundled
    /// font, at the same width; here they are squashed towards the baseline, and everything else is left alone.
    /// </summary>
    public class LegacyDigitGlyphStore : RawCachingGlyphStore
    {
        internal const float DIGIT_HEIGHT = 0.85f;

        public LegacyDigitGlyphStore(ResourceStore<byte[]> store, string assetName, IResourceStore<TextureUpload>? textureLoader = null)
            : base(store, assetName, textureLoader)
        {
        }

        protected override TextureUpload LoadCharacter(Character character)
        {
            var original = base.LoadCharacter(character);

            // The loaded character does not say which it is: find the digit it belongs to.
            if (!isDigit(character))
                return original;

            using (original)
                return squash(original, (float)Baseline! - character.YOffset);
        }

        private bool isDigit(Character character)
        {
            for (char c = '0'; c <= '9'; c++)
            {
                if (Font!.Characters.TryGetValue(c, out var digit) && ReferenceEquals(digit, character))
                    return true;
            }

            return false;
        }

        // Each row is taken from the one as far from the baseline, divided by the height kept; the image keeps its size, so the metrics hold.
        private static TextureUpload squash(TextureUpload source, float baseline)
        {
            int width = source.Width, height = source.Height;
            var image = new Image<Rgba32>(width, height);
            var pixels = source.Data;

            for (int y = 0; y < height; y++)
            {
                float from = baseline + (y + 0.5f - baseline) / DIGIT_HEIGHT - 0.5f;
                int above = (int)MathF.Floor(from);
                float share = from - above;
                var row = image.DangerousGetPixelRowMemory(y).Span;

                for (int x = 0; x < width; x++)
                {
                    float a = above >= 0 && above < height ? pixels[above * width + x].A : 0;
                    float b = above + 1 >= 0 && above + 1 < height ? pixels[(above + 1) * width + x].A : 0;
                    row[x] = new Rgba32(255, 255, 255, (byte)MathF.Round(a + (b - a) * share));
                }
            }

            return new TextureUpload(image);
        }
    }
}
