// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Screens.Footer;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.Ranking.Arranged
{
    /// <summary>Ritsu: one g0v0 (Modern V2) block of the arranged results: a piece of the score panel, or of its bottom bar.</summary>
    internal partial class G0v0ResultsBlock : WholeSpaceResultsBlock
    {
        // Modern V2 is designed 1280 wide; its bottom bar takes the same share of this space as of the screen.
        private const float scale = 1366f / 1280;
        private const float footer_height = ScreenFooter.HEIGHT * scale;

        private readonly Drawable subject;
        private readonly Func<IEnumerable<Drawable>> outlined;

        public override Drawable Subject => subject;

        protected override IEnumerable<Drawable> Outlined => outlined().Where(p => p.IsPresent);

        protected override bool ClipsOutline => true;

        /// <summary>The score panel this block draws a piece of, if it does.</summary>
        public V2ResultsPanel? Panel { get; }

        /// <summary>The bottom bar this block draws a part of, if it does.</summary>
        public V2ResultsFooter? Footer { get; }

        public G0v0ResultsBlock(V2ResultsPanel panel)
        {
            Panel = panel;
            subject = panel;
            outlined = () => panel.BlockPieces;

            AddInternal(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Bottom = footer_height },
                Child = panel,
            });
            AddInternal(Outline);
        }

        public G0v0ResultsBlock(V2ResultsFooter footer)
        {
            Footer = footer;
            subject = footer;
            outlined = () => footer.BlockPieces;

            AddInternal(new Container
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Size = new Vector2(1280, ScreenFooter.HEIGHT),
                Scale = new Vector2(scale),
                Child = footer,
            });
            AddInternal(Outline);
        }

        public static bool DrawsFooter(string id) => id is RitsuResultsBlocks.BUTTONS or RitsuResultsBlocks.BACK;
    }
}
