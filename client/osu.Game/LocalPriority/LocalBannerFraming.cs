// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using osuTK;

namespace osu.Game.LocalPriority
{
    /// <summary>
    /// Where a profile banner's picture sits in its area: a focal point (x and y from 0 to 1) and a zoom.
    /// The picture always fills the area, so no edge of the area is ever empty.
    /// </summary>
    public static class LocalBannerFraming
    {
        /// <summary>
        /// The most a banner can be zoomed in. Zoom below 1 is treated as 1 (the picture fills the area).
        /// </summary>
        public const float MAX_ZOOM = 4;

        /// <summary>
        /// Where the picture's top-left corner is inside the area, and its size.
        /// Zero or negative sizes give no picture: (zero, area).
        /// </summary>
        public static (Vector2 Position, Vector2 Size) Layout(Vector2 area, Vector2 image, float x, float y, float zoom)
        {
            if (!tryGetSize(area, image, zoom, out var size))
                return (Vector2.Zero, area);

            var position = area / 2 - new Vector2(x * size.X, y * size.Y);

            // Each axis stays in [area - size, 0], so the picture never leaves an edge of the area empty.
            float left = Math.Min(area.X - size.X, 0);
            float top = Math.Min(area.Y - size.Y, 0);

            position = new Vector2(
                Math.Min(Math.Max(position.X, left), 0),
                Math.Min(Math.Max(position.Y, top), 0));

            return (position, size);
        }

        /// <summary>
        /// The new focal point after dragging the picture by <paramref name="delta"/> pixels (dragging right moves the focal point left),
        /// limited to where <see cref="Layout"/> would not clamp it, so dragging back responds at once.
        /// </summary>
        public static (float X, float Y) Drag(Vector2 area, Vector2 image, float x, float y, float zoom, Vector2 delta)
        {
            if (!tryGetSize(area, image, zoom, out var size))
                return (x, y);

            float newX = x - delta.X / size.X;
            float newY = y - delta.Y / size.Y;

            return (clampFocal(newX, area.X, size.X), clampFocal(newY, area.Y, size.Y));
        }

        /// <summary>
        /// Focal points from which the picture's edge is still at the area's edge (0.5 * area / size on each side of the middle).
        /// </summary>
        private static float clampFocal(float focal, float areaLength, float sizeLength)
        {
            // Capped at a half: rounding must never make the range empty.
            float margin = Math.Min(areaLength / 2 / sizeLength, 0.5f);
            return Math.Min(Math.Max(focal, margin), 1 - margin);
        }

        private static bool tryGetSize(Vector2 area, Vector2 image, float zoom, out Vector2 size)
        {
            if (area.X <= 0 || area.Y <= 0 || image.X <= 0 || image.Y <= 0)
            {
                size = Vector2.Zero;
                return false;
            }

            // Fills the area on both axes at zoom 1, and more when zoomed in.
            float scale = Math.Max(area.X / image.X, area.Y / image.Y) * Math.Clamp(zoom, 1, MAX_ZOOM);
            size = image * scale;
            return true;
        }
    }
}
