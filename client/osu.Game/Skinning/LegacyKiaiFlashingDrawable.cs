// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Audio.Track;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game.Beatmaps.ControlPoints;
using osu.Framework.Graphics.Shaders;
using osu.Game.Graphics.Containers;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Skinning
{
    public partial class LegacyKiaiFlashingDrawable : BeatSyncedContainer
    {
        public Color4 KiaiGlowColour
        {
            get => FlashingDrawable.Colour;
            set => FlashingDrawable.Colour = value;
        }

        private readonly Drawable mainDrawable;
        public readonly Drawable FlashingDrawable;

        private const float flash_opacity = 0.3f;

        // Ritsu: allow per-skin retouches to disable the beat-driven overlay.
        public bool FlashEnabled { get; set; } = true;

        public LegacyKiaiFlashingDrawable(Func<Drawable?> creationFunc)
        {
            AutoSizeAxes = Axes.Both;

            Children = new[]
            {
                mainDrawable = (creationFunc.Invoke() ?? Empty()).With(d =>
                {
                    d.Anchor = Anchor.Centre;
                    d.Origin = Anchor.Centre;
                }),
                FlashingDrawable = (creationFunc.Invoke() ?? Empty()).With(d =>
                {
                    d.Anchor = Anchor.Centre;
                    d.Origin = Anchor.Centre;
                    d.Alpha = 0;
                    d.Blending = BlendingParameters.Additive;
                })
            };
        }

        /// <summary>
        /// Torii: swap the texture of BOTH inner sprites (the main one + the kiai-flash
        /// overlay) at runtime. Used by <c>LegacyMainCirclePiece</c>
        /// to pick a different hitcircle texture per combo color slot
        /// (<c>hitcircle1.png</c>, <c>hitcircle2.png</c>, …) without rebuilding the
        /// drawable tree on every pool-acquisition. No-op for non-<see cref="Sprite"/>
        /// inner children — the factory the caller passes us must produce sprites for
        /// the texture swap to land; if it produced something else (a composite, an
        /// animation), this returns silently without throwing.
        /// </summary>
        public void SetTexture(Texture? texture)
        {
            if (mainDrawable is Sprite mainSprite)
                mainSprite.Texture = texture;
            if (FlashingDrawable is Sprite flashSprite)
                flashSprite.Texture = texture;
        }

        /// <summary>
        /// Ritsu: draws both inner images (the main one and the kiai flash) tinted by <paramref name="gradient"/>, or as usual when null
        /// (Skin Workshop colours).
        /// </summary>
        public void ShowGradient(RitsuColour? gradient, ShaderManager shaders, IRitsuColourSources? sources)
        {
            RitsuGradientEffect.Show(mainDrawable, gradient, shaders, sources);
            RitsuGradientEffect.Show(FlashingDrawable, gradient, shaders, sources);
        }

        protected override void OnNewBeat(int beatIndex, TimingControlPoint timingPoint, EffectControlPoint effectPoint, ChannelAmplitudes amplitudes)
        {
            if (!FlashEnabled || !effectPoint.KiaiMode)
                return;

            FlashingDrawable
                .FadeTo(flash_opacity)
                .Then()
                .FadeOut(Math.Max(80, timingPoint.BeatLength - 80), Easing.OutSine);
        }
    }
}
