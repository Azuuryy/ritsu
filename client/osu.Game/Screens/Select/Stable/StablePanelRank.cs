// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Game.Scoring;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Screens.Select.Stable
{
    /// <summary>Ritsu: the local rank of a beatmap, drawn with the skin's small rank letter.</summary>
    internal partial class StablePanelRank : PanelLocalRankDisplay
    {
        private readonly Sprite letter;

        private ScoreRank? rank;

        /// <summary>Told when the letter appears or goes.</summary>
        public Action? Changed { get; set; }

        public bool Shown => rank != null;

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        public StablePanelRank()
        {
            // As stable, the image starts at the place given to the display: a skin may make it as wide as the panel, to paint it.
            AddInternal(letter = new Sprite { Origin = Anchor.CentreLeft, Alpha = 0 });
        }

        protected override void ShowRank(ScoreRank? rank)
        {
            this.rank = rank;
            letter.Texture = rank == null ? null : StableCarouselSkin.Texture(skin, skins, $"ranking-{rank}-small");
            letter.Alpha = rank == null ? 0 : 1;
            letter.Size = letter.Texture == null ? Vector2.Zero : new Vector2(letter.Texture.DisplayWidth, letter.Texture.DisplayHeight);
            Changed?.Invoke();
        }

        /// <summary>Draws the letter again with the current skin's image.</summary>
        public void Refresh()
        {
            if (IsLoaded)
                ShowRank(rank);
        }
    }
}
