// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Collections;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: around the workshop's previewed screen, so where it ends can be seen: what the screen draws past its edges (the list, the
    /// background, the logo) is dimmed, and the screen is outlined. The editor's tools are drawn over it.
    /// </summary>
    internal partial class WorkshopScreenSurround : CompositeDrawable
    {
        // Past the editor's own edges at any window size; the editor clips it.
        private const float reach = 4000;

        /// <summary>The dimmed areas: above, below, left and right of the screen.</summary>
        public IReadOnlyList<Drawable> Shades => shades;

        public bool ShowOutline
        {
            set => outline.Alpha = value ? 1 : 0;
        }

        private readonly Box[] shades;
        private readonly Container outline;

        public WorkshopScreenSurround()
        {
            shades = new[]
            {
                new Box { Anchor = Anchor.TopCentre, Origin = Anchor.BottomCentre, Size = new Vector2(reach * 2, reach) },
                new Box { Anchor = Anchor.BottomCentre, Origin = Anchor.TopCentre, Size = new Vector2(reach * 2, reach) },
                new Box { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreRight, RelativeSizeAxes = Axes.Y, Width = reach },
                new Box { Anchor = Anchor.CentreRight, Origin = Anchor.CentreLeft, RelativeSizeAxes = Axes.Y, Width = reach },
            };

            foreach (var shade in shades)
            {
                shade.Colour = RitsuCollectionStyle.Background;
                shade.Alpha = 0.8f;
                AddInternal(shade);
            }

            AddInternal(outline = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                BorderThickness = 2,
                BorderColour = Color4.White.Opacity(0.5f),
                // A border is only drawn over a child that is.
                Child = new Box { RelativeSizeAxes = Axes.Both, Alpha = 0, AlwaysPresent = true },
            });
        }
    }
}
