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
        /// Ritsu: the whole retouched resting colour. When it is dynamic, <see cref="TintColour"/> follows it each frame.
        /// </summary>
        public RitsuColour? TintSource { get; set; }

        /// <summary>
        /// Ritsu: the whole retouched pressed colour. When it is dynamic, <see cref="PressedColour"/> follows it each frame.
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

        private RitsuColour? tintGradient => TintSource?.Kind == RitsuColourKind.Gradient ? TintSource : null;
        private RitsuColour? pressedGradient => PressedSource?.Kind == RitsuColourKind.Gradient ? PressedSource : null;
        // Only an image can draw a gradient; other cursors (Argon) keep showing the gradient's first colour.
        private bool hasGradient => (tintGradient != null || pressedGradient != null) && (ExpandTarget ?? this) is Sprite or TextureAnimation;

        private RitsuColourTracker? tintTracker;
        private RitsuColourTracker? pressedTracker;
        private bool pressed;
        private double colourFadeEnd;
        private bool colourPending;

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

            tintTracker = createTracker(TintSource);
            pressedTracker = createTracker(PressedSource);
            advanceColours();

            // Ritsu: apply the resting tint once the cursor content exists.
            if (hasGradient)
                showColour(targetColour);
            else if (hasColourRetouch)
                (ExpandTarget ?? this).Colour = TintColour ?? Color4.White;
        }

        protected override void Update()
        {
            base.Update();

            // Ritsu: a dynamic colour moves the cursor's colour directly; a change during a press or release fade is applied when the fade ends.
            colourPending |= advanceColours();

            if (hasGradient)
            {
                var target = targetColour;
                float amount = blendDuration > 0 ? (float)Interpolation.ApplyEasing(blendEasing, Math.Clamp((Time.Current - blendStart) / blendDuration, 0, 1)) : 1;
                showColour(RitsuGradientMotion.Blend(blendFrom ?? target, target, amount));
                return;
            }

            if (colourPending && Time.Current >= colourFadeEnd)
            {
                (ExpandTarget ?? this).Colour = currentColour;
                colourPending = false;
            }
        }

        private RitsuColourTracker? createTracker(RitsuColour? colour) => colour?.Kind == RitsuColourKind.Dynamic ? new RitsuColourTracker(colour, colourSources) : null;

        /// <summary>Updates <see cref="TintColour"/> and <see cref="PressedColour"/> from their dynamic colours; true if either changed.</summary>
        private bool advanceColours()
        {
            bool changed = false;

            if (tintTracker?.TryAdvance(out var tint) == true)
            {
                TintColour = tint;
                changed = true;
            }

            if (pressedTracker?.TryAdvance(out var pressedColour) == true)
            {
                PressedColour = pressedColour;
                changed = true;
            }

            return changed;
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
            RitsuGradientEffect.Show(target, gradient ? colour : null, shaders, colourSources);
            shownColour = colour;
        }

        private void startBlend(double duration, Easing easing)
        {
            blendFrom = shownColour;
            blendStart = Time.Current;
            blendDuration = duration;
            blendEasing = easing;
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

            colourFadeEnd = Time.Current + pressed_colour_duration;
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

            colourFadeEnd = Time.Current + released_colour_duration;
            (ExpandTarget ?? this).FadeColour(currentColour, released_colour_duration, Easing.OutQuad);
        }

        /// <summary>
        /// The an optional piece of the cursor to expand when in a clicked state.
        /// If null, the whole cursor will be affected by expansion.
        /// </summary>
        public Drawable? ExpandTarget { get; protected set; }
    }
}
