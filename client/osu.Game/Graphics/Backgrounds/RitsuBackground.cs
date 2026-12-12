// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osu.Game.Configuration;
using osuTK;

namespace osu.Game.Graphics.Backgrounds
{
    /// <summary>
    /// Ritsu: a main menu background of one <see cref="RitsuBackgroundStyle"/>. Static styles draw a texture; the cloud styles are drawn by
    /// <see cref="RitsuCloudsEffect"/> at half resolution and, when animated, redrawn at most 30 times a second.
    /// </summary>
    public partial class RitsuBackground : Background
    {
        private const double frame_interval = 33;

        private readonly RitsuBackgroundStyle style;
        private readonly bool animate;
        private readonly int cloudMode;

        private BufferedContainer cloudBuffer;
        private RitsuCloudsEffect cloudsEffect;
        private double pendingMilliseconds;

        public RitsuBackground(RitsuBackgroundStyle style, bool animate)
            : base(textureName(style))
        {
            this.style = style;
            this.animate = animate;
            cloudMode = cloudModeOf(style);

            if (cloudMode < 0)
                return;

            RemoveInternal(Sprite, false);

            AddInternal(cloudBuffer = new BufferedContainer(cachedFrameBuffer: true)
            {
                RelativeSizeAxes = Axes.Both,
                FrameBufferScale = new Vector2(0.5f),
                RedrawOnScale = false,
                Child = Sprite,
            });
        }

        /// <summary>The style this background draws.</summary>
        public RitsuBackgroundStyle Style => style;

        [BackgroundDependencyLoader]
        private void load(ShaderManager shaders, IRenderer renderer)
        {
            if (cloudMode < 0)
                return;

            // The veils keep their image; the other clouds are drawn over a white pixel.
            if (cloudMode < 2)
            {
                Sprite.Texture = renderer.WhitePixel;
                Sprite.FillMode = FillMode.Stretch;
            }

            cloudsEffect = RitsuCloudsEffect.Create(shaders, cloudMode);
            Sprite.ShaderEffect = cloudsEffect;
        }

        protected override Drawable BlurContent => (Drawable)cloudBuffer ?? Sprite;

        protected override void Update()
        {
            base.Update();

            if (cloudsEffect == null || !animate)
                return;

            pendingMilliseconds += Time.Elapsed;

            if (pendingMilliseconds < frame_interval)
                return;

            // A long stall advances the clouds by at most 100 ms, as the design page does.
            cloudsEffect.Time += (float)Math.Min(pendingMilliseconds, 100) / 1000;
            pendingMilliseconds = 0;

            Sprite.Invalidate(Invalidation.DrawNode);

            // A blurred background caches its blur, which the sprite's invalidation does not reach.
            BlurBuffer?.ForceRedraw();
        }

        public override bool Equals(Background other) => other is RitsuBackground ritsu && ritsu.style == style && ritsu.animate == animate;

        private static string textureName(RitsuBackgroundStyle style) => style switch
        {
            RitsuBackgroundStyle.Waves => "Ritsu/Backgrounds/waves",
            RitsuBackgroundStyle.Bubbles => "Ritsu/Backgrounds/bubbles",
            RitsuBackgroundStyle.WavesAndBubbles => "Ritsu/Backgrounds/waves-and-bubbles",
            RitsuBackgroundStyle.Currents => "Ritsu/Backgrounds/currents",
            RitsuBackgroundStyle.Triangles => "Ritsu/Backgrounds/triangles",
            RitsuBackgroundStyle.Silk => "Ritsu/Backgrounds/silk",
            RitsuBackgroundStyle.Ripples => "Ritsu/Backgrounds/ripples",
            RitsuBackgroundStyle.NightHills => "Ritsu/Backgrounds/night-hills",
            RitsuBackgroundStyle.Veils => "Ritsu/Backgrounds/veils",
            RitsuBackgroundStyle.Galaxy => "Ritsu/Backgrounds/galaxy",
            RitsuBackgroundStyle.MilkyWay => "Ritsu/Backgrounds/milky-way",
            RitsuBackgroundStyle.Nebula => "Ritsu/Backgrounds/nebula",
            RitsuBackgroundStyle.CrescentMoon => "Ritsu/Backgrounds/crescent-moon",
            RitsuBackgroundStyle.ShootingStars => "Ritsu/Backgrounds/shooting-stars",
            RitsuBackgroundStyle.Constellations => "Ritsu/Backgrounds/constellations",
            RitsuBackgroundStyle.RingedPlanet => "Ritsu/Backgrounds/ringed-planet",
            RitsuBackgroundStyle.SoftClouds => string.Empty,
            RitsuBackgroundStyle.PaintedClouds => string.Empty,
            _ => throw new ArgumentOutOfRangeException(nameof(style), style, "Rotation is chosen by the screen, not drawn."),
        };

        /// <summary>The cloud mode of a style (0 soft, 1 painted, 2 veils), or -1 for a static style.</summary>
        private static int cloudModeOf(RitsuBackgroundStyle style) => style switch
        {
            RitsuBackgroundStyle.SoftClouds => 0,
            RitsuBackgroundStyle.PaintedClouds => 1,
            RitsuBackgroundStyle.Veils => 2,
            _ => -1,
        };
    }
}
