// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Game.Beatmaps;

namespace osu.Game.Screens.Select.Stable
{
    /// <summary>Ritsu: a stable panel's picture of its beatmap, loaded once on screen and off the update thread.</summary>
    internal partial class StableThumbnail : CompositeDrawable
    {
        private BeatmapInfo? beatmap;

        public BeatmapInfo? Beatmap
        {
            set
            {
                if (ReferenceEquals(beatmap, value))
                    return;

                beatmap = value;
                ClearInternal();

                if (value != null)
                    AddInternal(new DelayedLoadUnloadWrapper(() => new Picture(value), 200, 5000) { RelativeSizeAxes = Axes.Both });
            }
        }

        public StableThumbnail()
        {
            Masking = true;
        }

        [LongRunningLoad]
        private partial class Picture : Sprite
        {
            private readonly BeatmapInfo beatmap;

            public Picture(BeatmapInfo beatmap)
            {
                this.beatmap = beatmap;

                RelativeSizeAxes = Axes.Both;
                Anchor = Anchor.Centre;
                Origin = Anchor.Centre;
                FillMode = FillMode.Fill;
            }

            [BackgroundDependencyLoader]
            private void load(BeatmapManager beatmaps) => Texture = beatmaps.GetWorkingBeatmap(beatmap).GetPanelBackground();

            protected override void LoadComplete()
            {
                base.LoadComplete();
                this.FadeInFromZero(200);
            }
        }
    }
}
