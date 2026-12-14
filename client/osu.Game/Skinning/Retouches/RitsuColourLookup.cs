// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using osu.Game.Rulesets.Scoring;
using osuTK.Graphics;

namespace osu.Game.Skinning.Retouches
{
    /// <summary>Ritsu: the elements whose colour the Skin Workshop retouches.</summary>
    public enum RitsuColourElement
    {
        Combo,
        ApproachCircle,
        CursorTint,
        CursorPressed,
        CursorTrail,
        SliderTrack,
        SliderBorder,
        SliderBall,
        SpinnerBackground,
        Judgement300,
        Judgement100,
        Judgement50,
        JudgementMiss,
    }

    /// <summary>
    /// Ritsu: asks a skin for the whole retouched colour of an element, with its kind and stops. The <c>Color4</c> lookups of the same
    /// colours keep answering its first stop.
    /// </summary>
    public readonly record struct RitsuColourLookup(RitsuColourElement Element, int ComboIndex = 0);

    public static class RitsuColourElements
    {
        private static readonly RitsuGradientType[] shapes = { RitsuGradientType.Linear, RitsuGradientType.Radial, RitsuGradientType.Conic };
        private static readonly RitsuGradientType[] trail = { RitsuGradientType.AlongObject };
        private static readonly RitsuGradientType[] slider = { RitsuGradientType.Linear, RitsuGradientType.Radial, RitsuGradientType.AlongObject };

        // The same types as shapes, in an array of their own: a judgement colour shows for one animation and does not turn (spec).
        private static readonly RitsuGradientType[] judgements = { RitsuGradientType.Linear, RitsuGradientType.Radial, RitsuGradientType.Conic };

        /// <summary>The gradient types an element can draw (spec table: a circle has no length; trail parts are too small for linear or radial).</summary>
        public static IReadOnlyList<RitsuGradientType> GradientTypes(RitsuColourElement element) => element switch
        {
            RitsuColourElement.CursorTrail => trail,
            RitsuColourElement.SliderTrack or RitsuColourElement.SliderBorder => slider,
            RitsuColourElement.Judgement300 or RitsuColourElement.Judgement100 or RitsuColourElement.Judgement50 or RitsuColourElement.JudgementMiss => judgements,
            _ => shapes,
        };

        /// <summary>
        /// Whether an element can be recoloured by luminance ("exact colour"): it draws its gradient through the texture gradient shader.
        /// The cursor trail has its own shader and the slider track and border draw a path gradient, so they are left out.
        /// </summary>
        public static bool SupportsExactColour(RitsuColourElement element)
            => element is not (RitsuColourElement.CursorTrail or RitsuColourElement.SliderTrack or RitsuColourElement.SliderBorder)
               && GradientTypes(element).Count > 0;

        /// <summary>The judgement colour element of a circle's or slider's result; null for results without one (ticks, ignored results).</summary>
        public static RitsuColourElement? ForJudgement(HitResult result) => result switch
        {
            HitResult.Great => RitsuColourElement.Judgement300,
            HitResult.Ok => RitsuColourElement.Judgement100,
            HitResult.Meh => RitsuColourElement.Judgement50,
            HitResult.Miss => RitsuColourElement.JudgementMiss,
            _ => null,
        };

        /// <summary>Whether a gradient of this type can turn on this element (spec: linear and conic, on round shapes only).</summary>
        public static bool Rotates(RitsuColourElement element, RitsuGradientType type) => RitsuColour.HasAngle(type) && GradientTypes(element) == shapes;

        /// <summary>
        /// <paramref name="colour"/> when it is the colour the skin chain shows (<paramref name="shown"/>, its <c>Color4</c> answer, is its first stop);
        /// null otherwise. A beatmap's own colours answer that lookup first, and a retouch must not take over from them.
        /// </summary>
        public static RitsuColour? IfShown(RitsuColour? colour, Color4? shown)
            => colour != null && shown is Color4 s && pack(s) == pack(colour.Rest) ? colour : null;

        private static uint pack(Color4 colour) => (uint)byteOf(colour.R) << 24 | (uint)byteOf(colour.G) << 16 | (uint)byteOf(colour.B) << 8 | byteOf(colour.A);

        private static byte byteOf(float channel) => (byte)Math.Clamp(Math.Round(channel * 255), 0, 255);

        /// <summary><paramref name="colour"/> when it is a gradient and is the colour shown (see <see cref="IfShown"/>); null otherwise.</summary>
        public static RitsuColour? GradientIfShown(RitsuColour? colour, Color4? shown)
            => IfShown(colour, shown) is { Kind: RitsuColourKind.Gradient } gradient ? gradient : null;

        /// <summary>The retouched colour of <paramref name="element"/>, or null when nothing retouches it.</summary>
        public static RitsuColour? GetRitsuColour(this ISkin skin, RitsuColourElement element, int comboIndex = 0)
            => skin.GetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(element, comboIndex))?.Value;
    }
}
