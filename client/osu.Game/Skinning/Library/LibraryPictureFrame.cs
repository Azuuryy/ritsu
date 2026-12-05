// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using osu.Framework.Graphics.Primitives;
using osuTK;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Skinning.Library
{
    /// <summary>
    /// Ritsu: frames an element's picture in the Skin Workshop library on what it actually draws, so images with wide transparent margins
    /// are not drawn small or off centre.
    /// </summary>
    public static class LibraryPictureFrame
    {
        /// <summary>Pixels at or below this alpha (a faint glow's last ring, noise) are not counted as visible.</summary>
        public const byte INVISIBLE_ALPHA = 8;

        /// <summary>The visible part of an image, as fractions of its size; null when nothing is visible.</summary>
        public static RectangleF? VisibleArea(ReadOnlySpan<Rgba32> pixels, int width, int height)
        {
            int left = width, top = height, right = -1, bottom = -1;

            for (int y = 0; y < height; y++)
            {
                var row = pixels.Slice(y * width, width);

                for (int x = 0; x < width; x++)
                {
                    if (row[x].A <= INVISIBLE_ALPHA)
                        continue;

                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
            }

            if (right < 0)
                return null;

            return new RectangleF((float)left / width, (float)top / height, (float)(right - left + 1) / width, (float)(bottom - top + 1) / height);
        }

        /// <summary>
        /// The area the visible parts of <paramref name="layers"/> cover, in display units around their shared centre (layers are drawn centred
        /// on each other, as in game); null when there is none.
        /// </summary>
        /// <param name="layers">Each layer's display size and visible part (<see cref="VisibleArea"/>).</param>
        public static RectangleF? Frame(IEnumerable<(Vector2 Size, RectangleF Visible)> layers)
        {
            RectangleF? frame = null;

            foreach (var (size, visible) in layers)
            {
                var area = new RectangleF((visible.X - 0.5f) * size.X, (visible.Y - 0.5f) * size.Y, visible.Width * size.X, visible.Height * size.Y);
                frame = frame is RectangleF current ? RectangleF.Union(current, area) : area;
            }

            return frame;
        }
    }
}
