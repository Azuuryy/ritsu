// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Animations;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Utils;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Osu.UI.Cursor
{
    public abstract partial class SkinnableCursor : CompositeDrawable
    {
        private const float pressed_scale = 1.2f;
        private const float released_scale = 1f;

        // Ritsu: fade durations of the retouched cursor colours (Skin Workshop).
        private const double pressed_colour_duration = 100;
        private const double released_colour_duration = 400;

        /// <summary>
        /// Ritsu: the retouched colour of the cursor at rest. When this and <see cref="PressedColour"/> are both null, the cursor colour is never changed.
        /// </summary>
        public Color4? TintColour { get; set; }

        /// <summary>
        /// Ritsu: the retouched colour of the cursor while a button is held.
        /// </summary>
        public Color4? PressedColour { get; set; }

        /// <summary>
        /// Ritsu: the whole retouched resting colour.
        /// </summary>
        public RitsuColour? TintSource { get; set; }

        /// <summary>
        /// Ritsu: the whole retouched pressed colour.
        /// </summary>
        public RitsuColour? PressedSource { get; set; }

        [Resolved(CanBeNull = true)]
        private IRitsuColourSources? colourSources { get; set; }

        [Resolved]
        private ShaderManager shaders { get; set; } = null!;

        // Ritsu: a gradient colour is drawn by the cursor image's shader; a press or release blends the shown colour towards the other one.
        private RitsuColour? shownColour;
        private RitsuColour? blendFrom;
        private double blendStart;
        private double blendDuration;
        private Easing blendEasing;

        // Whether the shown colour is the one the cursor rests on, so nothing is left to redo each frame.
        private bool settled;

        private RitsuColour? tintGradient => TintSource?.Kind == RitsuColourKind.Gradient ? TintSource : null;
        private RitsuColour? pressedGradient => PressedSource?.Kind == RitsuColourKind.Gradient ? PressedSource : null;
        // An image draws a gradient itself; a code-drawn cursor (Argon) draws it over its shapes and rings (colours, part 2b).
        private bool hasGradient => tintGradient != null || pressedGradient != null;

        private bool pressed;

        /// <summary>
        /// Ritsu: the retouched pressed size (Skin Workshop), a multiplier of how much the cursor grows while pressed.
        /// </summary>
        public float PressedScaleMultiplier { get; private set; } = 1;

        [Resolved(CanBeNull = true)]
        private ISkinSource? skinSource { get; set; }

        private bool hasColourRetouch => TintColour != null || PressedColour != null;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            PressedScaleMultiplier = SkinRetouches.Clamp(skinSource?.GetConfig<RitsuSkinSetting, float>(RitsuSkinSetting.CursorPressedScale)?.Value ?? 1,
                SkinRetouches.CURSOR_PRESSED_SCALE);

            // Ritsu: apply the resting tint once the cursor content exists.
            if (hasGradient)
                showColour(targetColour);
            else if (hasColourRetouch)
                (ExpandTarget ?? this).Colour = TintColour ?? Color4.White;
        }

        protected override void Update()
        {
            base.Update();

            if (!hasGradient)
                return;

            float amount = blendDuration > 0 ? (float)Interpolation.ApplyEasing(blendEasing, Math.Clamp((Time.Current - blendStart) / blendDuration, 0, 1)) : 1;

            if (amount >= 1 && settled)
                return;

            var target = targetColour;
            showColour(RitsuGradientMotion.Blend(blendFrom ?? target, target, amount));
            settled = amount >= 1;
        }

        private Color4 currentColour => (pressed ? PressedColour ?? TintColour : TintColour) ?? Color4.White;

        // The colour the cursor fades to, gradient or not, when one of its colours is a gradient.
        private RitsuColour targetColour
        {
            get
            {
                if (pressed && pressedGradient != null)
                    return pressedGradient;

                if (pressed && PressedColour != null)
                    return RitsuColour.Fixed(PressedColour.Value);

                return tintGradient ?? RitsuColour.Fixed(TintColour ?? Color4.White);
            }
        }

        private void showColour(RitsuColour colour)
        {
            var target = ExpandTarget ?? this;
            bool gradient = colour.Kind == RitsuColourKind.Gradient;

            target.Colour = gradient ? Color4.White : colour.Rest;

            if (target is Sprite or TextureAnimation)
                RitsuGradientEffect.Show(target, gradient ? colour : null, shaders, colourSources);
            else
                RitsuGradientShapes.Show(new[] { target }, target, gradient ? colour : null, shaders, colourSources, tintBorder: true);

            shownColour = colour;
        }

        private void startBlend(double duration, Easing easing)
        {
            blendFrom = shownColour;
            blendStart = Time.Current;
            blendDuration = duration;
            blendEasing = easing;
            settled = false;
        }

        public virtual void Expand()
        {
            ExpandTarget?.ScaleTo(released_scale)
                        .ScaleTo(pressed_scale * PressedScaleMultiplier, 400, Easing.OutElasticHalf);

            FadeToPressedColour();
        }

        public virtual void Contract()
        {
            ExpandTarget?.ScaleTo(released_scale, 400, Easing.OutQuad);

            FadeToRestingColour();
        }

        /// <summary>
        /// Ritsu: fades the cursor to its retouched pressed colour. Does nothing without a colour retouch.
        /// </summary>
        public void FadeToPressedColour()
        {
            pressed = true;

            if (hasGradient)
            {
                startBlend(pressed_colour_duration, Easing.Out);
                return;
            }

            if (!hasColourRetouch)
                return;

            (ExpandTarget ?? this).FadeColour(currentColour, pressed_colour_duration, Easing.Out);
        }

        /// <summary>
        /// Ritsu: fades the cursor back to its retouched resting colour. Does nothing without a colour retouch.
        /// </summary>
        public void FadeToRestingColour()
        {
            pressed = false;

            if (hasGradient)
            {
                startBlend(released_colour_duration, Easing.OutQuad);
                return;
            }

            if (!hasColourRetouch)
                return;

            (ExpandTarget ?? this).FadeColour(currentColour, released_colour_duration, Easing.OutQuad);
        }

        /// <summary>
        /// The an optional piece of the cursor to expand when in a clicked state.
        /// If null, the whole cursor will be affected by expansion.
        /// </summary>
        public Drawable? ExpandTarget { get; protected set; }
    }
}
