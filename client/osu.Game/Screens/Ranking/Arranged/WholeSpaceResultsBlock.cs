// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Shapes;
using osuTK;

namespace osu.Game.Screens.Ranking.Arranged
{
    /// <summary>
    /// Ritsu: one block of the arranged results drawn from a whole screen's pieces. It covers the whole 1366x768 space, so its pieces sit
    /// where their screen puts them, and gives the frames an outline around them.
    /// </summary>
    internal abstract partial class WholeSpaceResultsBlock : CompositeDrawable
    {
        /// <summary>What outlines the block.</summary>
        public Drawable Outline { get; } = new Box { Alpha = 0 };

        /// <summary>What a picture of the block shows.</summary>
        public abstract Drawable Subject { get; }

        /// <summary>The pieces the outline surrounds.</summary>
        protected abstract IEnumerable<Drawable> Outlined { get; }

        /// <summary>Whether pieces reaching past the screen are outlined only up to its edges.</summary>
        protected virtual bool ClipsOutline => false;

        protected WholeSpaceResultsBlock()
        {
            RelativeSizeAxes = Axes.Both;
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            RectangleF? union = null;

            foreach (var piece in Outlined)
            {
                var quad = piece.ScreenSpaceDrawQuad.AABBFloat;
                union = union is RectangleF so ? RectangleF.Union(so, quad) : quad;
            }

            if (union is not RectangleF bounds)
                return;

            var topLeft = ToLocalSpace(bounds.TopLeft);
            var bottomRight = ToLocalSpace(bounds.BottomRight);

            if (ClipsOutline)
            {
                topLeft = Vector2.Clamp(topLeft, Vector2.Zero, DrawSize);
                bottomRight = Vector2.Clamp(bottomRight, Vector2.Zero, DrawSize);
            }

            Outline.Position = topLeft;
            Outline.Size = bottomRight - topLeft;
        }
    }
}
