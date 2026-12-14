// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Sprites;

namespace osu.Game.Skinning.Retouches
{
    /// <summary>
    /// Ritsu: the shapes of a code-drawn piece (Argon, Triangles) that take its colour, drawn as one gradient spanning the piece
    /// (Skin Workshop colours, part 2b).
    /// </summary>
    public static class RitsuGradientShapes
    {
        /// <summary>
        /// Every sprite (a <see cref="osu.Framework.Graphics.Shapes.Box"/> included) and every icon in <paramref name="root"/> or below it,
        /// through containers. Other drawables are skipped and not entered.
        /// </summary>
        public static IEnumerable<Drawable> In(Drawable root)
        {
            switch (root)
            {
                case Sprite or SpriteIcon:
                    yield return root;

                    break;

                case IContainerEnumerable<Drawable> container:
                    foreach (var child in container.Children)
                    {
                        foreach (var shape in In(child))
                            yield return shape;
                    }

                    break;
            }
        }

        /// <summary>
        /// Draws every shape of <paramref name="roots"/> with its part of <paramref name="gradient"/> spanning <paramref name="frame"/>,
        /// or as usual when null.
        /// </summary>
        public static void Show(IEnumerable<Drawable> roots, Drawable frame, RitsuColour? gradient, ShaderManager shaders, IRitsuColourSources? sources,
                                bool tintBorder = false)
        {
            foreach (var root in roots)
            {
                foreach (var shape in In(root))
                    RitsuGradientEffect.Show(shape, gradient, shaders, sources, gradient == null ? null : frame, tintBorder);
            }
        }
    }
}
