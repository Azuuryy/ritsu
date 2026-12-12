// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics.Shaders;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Skinning.Default;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Utils;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Osu.Skinning.Legacy
{
    public partial class LegacySliderBody : PlaySliderBody
    {
        protected override DrawableSliderPath CreateSliderPath() => new LegacyDrawableSliderPath { WritesGradientCoordinates = DrawsGradient };

        protected override Color4 GetBorderColour(ISkinSource skin)
            => skin.GetConfig<OsuSkinColour, Color4>(OsuSkinColour.SliderBorder)?.Value ?? Color4.White;

        protected override Color4 GetBodyAccentColour(ISkinSource skin, Color4 hitObjectAccentColour)
            // legacy skins use a constant value for slider track alpha, regardless of the source colour.
            => (skin.GetConfig<OsuSkinColour, Color4>(OsuSkinColour.SliderTrackOverride)?.Value ?? hitObjectAccentColour).Opacity(0.7f);

        // Ritsu: Skin Workshop slider gradients (colours, part 3). Fixed retouched colours are answered through the skin.ini lookups above.
        // Only when the retouch is the colour shown: a beatmap skin's own slider colours win over it.
        protected override RitsuColour? GetTrackGradient(ISkinSource skin, RitsuColour? comboGradient)
            => TrackGradient(skin.GetRitsuColour(RitsuColourElement.SliderTrack), skin.GetConfig<OsuSkinColour, Color4>(OsuSkinColour.SliderTrackOverride)?.Value, comboGradient);

        protected override RitsuColour? GetBorderGradient(ISkinSource skin)
            => RitsuColourElements.GradientIfShown(skin.GetRitsuColour(RitsuColourElement.SliderBorder), skin.GetConfig<OsuSkinColour, Color4>(OsuSkinColour.SliderBorder)?.Value);

        protected override RitsuPathGradientEffect CreatePathEffect(ShaderManager shaders, RitsuColour? track, RitsuColour? border)
            => RitsuPathGradientEffect.Create(shaders, track, border, LegacyDrawableSliderPath.SHADOW_END, LegacyDrawableSliderPath.BorderEnd(BorderSize));

        protected override Color4 GetRetouchedTrackColour(Color4 colour) => colour.Opacity(0.7f);

        /// <summary>
        /// Ritsu: the gradient the track draws (Skin Workshop colours, part 3): the track retouch when it is the colour shown
        /// (<paramref name="shownTrack"/>, the skin chain's track colour; a beatmap's own wins); with no track colour shown, a gradient
        /// combo colour, except a conic one (a track has no single centre).
        /// </summary>
        public static RitsuColour? TrackGradient(RitsuColour? retouch, Color4? shownTrack, RitsuColour? comboGradient)
        {
            if (shownTrack != null)
                return RitsuColourElements.GradientIfShown(retouch, shownTrack);

            return comboGradient is { Kind: RitsuColourKind.Gradient } && comboGradient.Type != RitsuGradientType.Conic ? comboGradient : null;
        }

        private partial class LegacyDrawableSliderPath : DrawableSliderPath
        {
            // https://github.com/peppy/osu-stable-reference/blob/3ea48705eb67172c430371dcfc8a16a002ed0d3d/osu!/Graphics/Renderers/MmSliderRendererGL.cs#L59-L70
            private const float shadow_portion = 1 - (OsuLegacySkinTransformer.LEGACY_CIRCLE_RADIUS / OsuHitObject.OBJECT_RADIUS);
            private const float border_portion = 0.1875f;

            // Ritsu: where the shadow and the border end, from the edge (0) to the centre (1), for the gradient shader (colours, part 3).
            public const float SHADOW_END = shadow_portion;

            // Ritsu: the Skin Workshop border width widens or narrows the border band (BorderSize is 1 unless retouched).
            public static float BorderEnd(float borderSize) => Math.Min(shadow_portion + (border_portion - shadow_portion) * borderSize, 0.95f);

            private bool coloursInitialised;
            private Color4 lastAccentColour;
            private Color4 cachedOuterColour;
            private Color4 cachedInnerColour;

            protected override Color4 ColourAt(float position)
            {
                // The outer and inner colours depend only on the accent colour, so they are recalculated only when it changes.
                Color4 accent = AccentColour;
                if (!coloursInitialised || accent != lastAccentColour)
                {
                    lastAccentColour = accent;
                    cachedOuterColour = accent.Darken(0.1f);
                    cachedInnerColour = lighten(accent, 0.5f);
                    coloursInitialised = true;
                }

                Color4 shadow = new Color4(0, 0, 0, 0.25f);

                if (position <= shadow_portion)
                    return LegacyUtils.InterpolateNonLinear(position, Color4.Black.Opacity(0f), shadow, 0, shadow_portion);

                float border = BorderEnd(BorderSize);

                if (position <= border)
                    return BorderColour;

                return LegacyUtils.InterpolateNonLinear(position, cachedOuterColour, cachedInnerColour, border, 1);
            }

            /// <summary>
            /// Lightens a colour in a way more friendly to dark or strong colours.
            /// </summary>
            private static Color4 lighten(Color4 color, float amount)
            {
                amount *= 0.5f;
                return new Color4(
                    Math.Min(1, color.R * (1 + 0.5f * amount) + 1 * amount),
                    Math.Min(1, color.G * (1 + 0.5f * amount) + 1 * amount),
                    Math.Min(1, color.B * (1 + 0.5f * amount) + 1 * amount),
                    color.A);
            }
        }
    }
}
