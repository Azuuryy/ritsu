// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Shapes;
using osu.Game.Scoring;
using osu.Game.Screens.RankingV2.Legacy;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Select;
using StablePanel = osu.Game.Screens.RankingV2.Legacy.LegacyRankingPanel;

namespace osu.Game.Screens.Ranking.Arranged
{
    /// <summary>
    /// Ritsu: one stable block of the arranged results. It covers the whole 1366x768 space, so its pieces sit where the unarranged
    /// stable screen puts them, and gives the frames an outline around them.
    /// </summary>
    internal partial class StableResultsBlock : CompositeDrawable
    {
        private readonly Func<Drawable> create;
        private Drawable content = null!;

        /// <summary>What outlines the block.</summary>
        public Drawable Outline { get; } = new Box { Alpha = 0 };

        public IEnumerable<Drawable> Pieces => content is StableResultsPieces pieces ? pieces.Pieces : Enumerable.Empty<Drawable>();

        /// <summary>The block's main piece: for the rank, the rank and not the light behind it.</summary>
        public Drawable Subject => content is StableResultsPieces pieces ? pieces.Pieces.First(p => p is not LegacyRankingBackgroundOverlay) : content;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private StableResultsBlock(Func<Drawable> create)
        {
            this.create = create;
            RelativeSizeAxes = Axes.Both;
        }

        public static StableResultsBlock Create(string id, ScoreInfo score, Action? back, bool example)
        {
            StableResultsBlock pieces(Func<IReadOnlyList<Drawable>> draw, bool replay = false)
                => new StableResultsBlock(() => new StableResultsPieces(score, null, draw) { HandlesReplay = replay, Example = example });

            return id switch
            {
                RitsuResultsBlocks.TITLE => new StableResultsBlock(() => new LegacyRankingOverlay.HeaderStrip(score)),
                RitsuResultsBlocks.SCORE => pieces(() => new Drawable[] { new StablePanel() }),
                RitsuResultsBlocks.RANK => pieces(() => new Drawable[] { new LegacyRankingBackgroundOverlay(), new LegacyRankingGrade() }),
                RitsuResultsBlocks.GRAPH => pieces(() => new Drawable[] { new LegacyRankingHealthGraph() }),
                RitsuResultsBlocks.PERFECT => pieces(() => new Drawable[] { new LegacyRankingPerfectIndicator() }),
                RitsuResultsBlocks.MODS => pieces(() => new Drawable[] { new StableResultsMods() }),
                RitsuResultsBlocks.BUTTONS => pieces(() => new Drawable[] { new LegacyRankingRetryButton(), new LegacyRankingWatchReplayButton() }, replay: true),
                RitsuResultsBlocks.BACK => new StableResultsBlock(() => new LegacyBackButton
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    Action = back,
                }),
                _ => throw new ArgumentOutOfRangeException(nameof(id)),
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            // The current skin, with the bundled classic skin for what it lacks, as the unarranged stable screen draws them.
            InternalChildren = new Drawable[]
            {
                new SkinProvidingContainer(skins.DefaultClassicSkin)
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new SkinProvidingContainer(skins.CurrentSkin.Value)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = content = create(),
                    },
                },
                Outline,
            };
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            // The spinning light behind the rank is decoration: it does not count.
            var targets = content is StableResultsPieces pieces ? pieces.Pieces.Where(p => p is not LegacyRankingBackgroundOverlay) : new[] { content };
            RectangleF? union = null;

            foreach (var target in targets)
            {
                var quad = target.ScreenSpaceDrawQuad.AABBFloat;
                union = union is RectangleF so ? RectangleF.Union(so, quad) : quad;
            }

            if (union is not RectangleF bounds)
                return;

            var topLeft = ToLocalSpace(bounds.TopLeft);
            Outline.Position = topLeft;
            Outline.Size = ToLocalSpace(bounds.BottomRight) - topLeft;
        }
    }
}
