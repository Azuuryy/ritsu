// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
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

        private bool hasColourRetouch => TintColour != null || PressedColour != null;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // Ritsu: apply the resting tint once the cursor content exists.
            if (hasColourRetouch)
                (ExpandTarget ?? this).Colour = TintColour ?? Color4.White;
        }

        public virtual void Expand()
        {
            ExpandTarget?.ScaleTo(released_scale)
                        .ScaleTo(pressed_scale, 400, Easing.OutElasticHalf);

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
            if (!hasColourRetouch)
                return;

            (ExpandTarget ?? this).FadeColour(PressedColour ?? TintColour ?? Color4.White, pressed_colour_duration, Easing.Out);
        }

        /// <summary>
        /// Ritsu: fades the cursor back to its retouched resting colour. Does nothing without a colour retouch.
        /// </summary>
        public void FadeToRestingColour()
        {
            if (!hasColourRetouch)
                return;

            (ExpandTarget ?? this).FadeColour(TintColour ?? Color4.White, released_colour_duration, Easing.OutQuad);
        }

        /// <summary>
        /// The an optional piece of the cursor to expand when in a clicked state.
        /// If null, the whole cursor will be affected by expansion.
        /// </summary>
        public Drawable? ExpandTarget { get; protected set; }
    }
}
