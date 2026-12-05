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

        /// <summary>For cursors, pixels at or below this alpha (about 25 %, a soft glow) are left out of the frame.</summary>
        public const byte GLOW_ALPHA = 64;

        /// <summary>The size cursors are framed to, in a 96 px tile: most fit without being enlarged, and part of their glow still shows.</summary>
        public const float CURSOR_SIZE = 64;

        /// <summary>
        /// The visible part of an image, as fractions of its size; null when nothing is visible. With <paramref name="opaque"/>, its opaque
        /// part, leaving a soft glow out, or the glow itself for an image that is nothing else (many cursor trails).
        /// </summary>
        public static RectangleF? VisibleArea(ReadOnlySpan<Rgba32> pixels, int width, int height, bool opaque = false)
            => (opaque ? areaAbove(pixels, width, height, GLOW_ALPHA) : null) ?? areaAbove(pixels, width, height, INVISIBLE_ALPHA);

        /// <summary>
        /// The scale a cursor's <paramref name="frame"/> (in game units) is drawn at: fitted to <see cref="CURSOR_SIZE"/>, but never larger than
        /// the image's own pixels allow (<paramref name="pixelsPerUnit"/>: 1 for an image, 2 for an @2x one), so it stays sharp.
        /// </summary>
        public static float CursorScale(RectangleF frame, float pixelsPerUnit)
            => Math.Min(CURSOR_SIZE / Math.Max(frame.Width, frame.Height), pixelsPerUnit);

        private static RectangleF? areaAbove(ReadOnlySpan<Rgba32> pixels, int width, int height, byte threshold)
        {
            int left = width, top = height, right = -1, bottom = -1;

            for (int y = 0; y < height; y++)
            {
                var row = pixels.Slice(y * width, width);

                for (int x = 0; x < width; x++)
                {
                    if (row[x].A <= threshold)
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
