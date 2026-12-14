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
    /// Ritsu: a main menu background of one <see cref="RitsuBackgroundStyle"/>. The cloud styles are drawn by <see cref="RitsuCloudsEffect"/> at
    /// half resolution and, when animated, redrawn at most 30 times a second. Every other style is its texture, moved slowly by
    /// <see cref="RitsuMotionEffect"/> and, for some styles, covered by <see cref="RitsuParticles"/>. Nothing moves when animation is off.
    /// </summary>
    public partial class RitsuBackground : Background
    {
        private const double frame_interval = 33;

        private const int motion_none = 0;
        private const int motion_flow = 1;
        private const int motion_sway = 2;
        private const int motion_ripple = 3;
        private const int motion_swirl = 4;

        private readonly RitsuBackgroundStyle style;
        private readonly bool animate;
        private readonly int cloudMode;
        private readonly Motion motion;

        private BufferedContainer cloudBuffer;
        private RitsuCloudsEffect cloudsEffect;
        private double pendingMilliseconds;

        private Container motionContent;
        private RitsuMotionEffect motionEffect;
        private double pendingBlurMilliseconds;

        public RitsuBackground(RitsuBackgroundStyle style, bool animate)
            : base(textureName(style))
        {
            this.style = style;
            this.animate = animate;
            cloudMode = cloudModeOf(style);

            if (cloudMode < 0)
            {
                // With animation off a style is only its texture: no shader and no particles.
                motion = animate ? motionOf(style) : new Motion(motion_none, false, RitsuParticles.Kinds.None);

                if (motion.Particles == RitsuParticles.Kinds.None)
                    return;

                RemoveInternal(Sprite, false);

                motionContent = new Container { RelativeSizeAxes = Axes.Both };
                motionContent.Add(Sprite);
                motionContent.Add(new RitsuParticles(motion.Particles));

                AddInternal(motionContent);
                return;
            }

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
            {
                if (motion.Mode == motion_none && !motion.Twinkle)
                    return;

                motionEffect = RitsuMotionEffect.Create(shaders, motion.Mode, motion.Twinkle);
                Sprite.ShaderEffect = motionEffect;
                return;
            }

            // The veils keep their image; the other clouds are drawn over a white pixel.
            if (cloudMode < 2)
            {
                Sprite.Texture = renderer.WhitePixel;
                Sprite.FillMode = FillMode.Stretch;
            }

            cloudsEffect = RitsuCloudsEffect.Create(shaders, cloudMode);
            Sprite.ShaderEffect = cloudsEffect;
        }

        protected override Drawable BlurContent => (Drawable)cloudBuffer ?? (Drawable)motionContent ?? Sprite;

        protected override void Update()
        {
            base.Update();

            if (!animate)
                return;

            if (cloudsEffect != null)
            {
                updateClouds();
                return;
            }

            if (motionEffect != null)
            {
                // A long stall advances the motion by at most 100 ms, as for the clouds.
                motionEffect.Time += (float)Math.Min(Time.Elapsed, 100) / 1000;
                Sprite.Invalidate(Invalidation.DrawNode);
            }

            // Particles move on their own; a blurred background caches its blur, so it is redrawn at most 30 times a second.
            if (BlurBuffer != null && (motionEffect != null || motionContent != null))
            {
                pendingBlurMilliseconds += Time.Elapsed;

                if (pendingBlurMilliseconds >= frame_interval)
                {
                    pendingBlurMilliseconds = 0;
                    BlurBuffer.ForceRedraw();
                }
            }
        }

        private void updateClouds()
        {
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

        /// <summary>How a non-cloud style moves: its shader mode, whether stars twinkle, and which particles it has.</summary>
        private static Motion motionOf(RitsuBackgroundStyle style) => style switch
        {
            RitsuBackgroundStyle.Waves => new Motion(motion_sway, false, RitsuParticles.Kinds.None),
            RitsuBackgroundStyle.Bubbles => new Motion(motion_none, false, RitsuParticles.Kinds.Bubbles),
            RitsuBackgroundStyle.WavesAndBubbles => new Motion(motion_sway, false, RitsuParticles.Kinds.Bubbles),
            RitsuBackgroundStyle.Currents => new Motion(motion_flow, false, RitsuParticles.Kinds.None),
            RitsuBackgroundStyle.Triangles => new Motion(motion_none, false, RitsuParticles.Kinds.Triangles),
            RitsuBackgroundStyle.Silk => new Motion(motion_flow, false, RitsuParticles.Kinds.None),
            RitsuBackgroundStyle.Ripples => new Motion(motion_ripple, false, RitsuParticles.Kinds.None),
            RitsuBackgroundStyle.NightHills => new Motion(motion_sway, true, RitsuParticles.Kinds.None),
            RitsuBackgroundStyle.Galaxy => new Motion(motion_swirl, true, RitsuParticles.Kinds.None),
            RitsuBackgroundStyle.MilkyWay => new Motion(motion_flow, true, RitsuParticles.Kinds.None),
            RitsuBackgroundStyle.Nebula => new Motion(motion_flow, true, RitsuParticles.Kinds.None),
            RitsuBackgroundStyle.CrescentMoon => new Motion(motion_sway, true, RitsuParticles.Kinds.None),
            RitsuBackgroundStyle.ShootingStars => new Motion(motion_none, true, RitsuParticles.Kinds.ShootingStars),
            RitsuBackgroundStyle.Constellations => new Motion(motion_none, true, RitsuParticles.Kinds.None),
            RitsuBackgroundStyle.RingedPlanet => new Motion(motion_none, true, RitsuParticles.Kinds.None),
            _ => new Motion(motion_none, false, RitsuParticles.Kinds.None),
        };

        private readonly record struct Motion(int Mode, bool Twinkle, RitsuParticles.Kinds Particles);
    }
}
