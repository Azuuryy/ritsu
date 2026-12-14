// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Newtonsoft.Json;

namespace osu.Game.Skinning.Retouches
{
    public class SkinRetouches
    {
        public const int CURRENT_VERSION = 1;

        public int Version { get; set; } = CURRENT_VERSION;
        public List<string> ExactColours { get; set; } = new();

        public bool ShouldSerializeExactColours() => ExactColours.Count > 0;
        public List<RitsuColour>? ComboColours { get; set; }
        public RitsuColour? SliderTrack { get; set; }
        public RitsuColour? SliderBorder { get; set; }
        public RitsuColour? SliderBall { get; set; }
        public RitsuColour? SpinnerBackground { get; set; }
        public RitsuColour? CursorTint { get; set; }
        public RitsuColour? CursorPressedColour { get; set; }
        public RitsuColour? CursorTrailColour { get; set; }
        public string? HealthBarColour { get; set; }
        public string? ScoreFontColour { get; set; }
        public string? ComboFontColour { get; set; }
        public float? CursorScale { get; set; }
        public float? CursorTrailLength { get; set; }
        public float? CursorTrailDensity { get; set; }
        public float? CursorTrailWidth { get; set; }
        public float? CursorPressedScale { get; set; }
        public bool? CursorTrailEnabled { get; set; }
        public float? CircleScale { get; set; }
        public float? SliderScale { get; set; }
        public float? SliderThickness { get; set; }
        public float? SliderBorderWidth { get; set; }
        public RitsuColour? ApproachCircleColour { get; set; }

        // Ritsu: the colour a circle or slider takes once judged (Skin Workshop colours, part 4). Fixed or gradient, never turning.
        public RitsuColour? Judgement300Colour { get; set; }
        public RitsuColour? Judgement100Colour { get; set; }
        public RitsuColour? Judgement50Colour { get; set; }
        public RitsuColour? JudgementMissColour { get; set; }
        public float? ApproachCircleScale { get; set; }
        public float? SpinnerScale { get; set; }
        public bool? ShowHitCircleNumbers { get; set; }
        public bool? ShowApproachCircles { get; set; }
        public bool? ShowHitLighting { get; set; }
        public bool? ShowFollowPoints { get; set; }
        public bool? ShowKiaiFlash { get; set; }
        public Dictionary<string, string> Images { get; set; } = new();
        public Dictionary<string, string> Samples { get; set; } = new();

        /// <summary>
        /// skin.ini values carried by placed library components, by setting name
        /// (<see cref="SkinConfiguration.LegacySetting"/> or the osu! ruleset's skin configuration).
        /// </summary>
        public Dictionary<string, string> Config { get; set; } = new();

        [JsonIgnore]
        public bool IsEmpty => ComboColours == null && SliderTrack == null && SliderBorder == null && SliderBall == null
                               && SpinnerBackground == null && CursorTint == null && CursorPressedColour == null
                               && CursorTrailColour == null && HealthBarColour == null && ScoreFontColour == null
                               && ComboFontColour == null && CursorScale == null && CursorTrailLength == null && CursorTrailDensity == null && CursorTrailWidth == null && CursorPressedScale == null
                               && CursorTrailEnabled == null && ShowHitCircleNumbers == null && ShowApproachCircles == null
                               && ShowHitLighting == null && ShowFollowPoints == null && ShowKiaiFlash == null
                               && CircleScale == null && SliderScale == null && SliderThickness == null && SpinnerScale == null
                               && SliderBorderWidth == null && ApproachCircleColour == null && ApproachCircleScale == null
                               && Judgement300Colour == null && Judgement100Colour == null && Judgement50Colour == null && JudgementMissColour == null
                               && ExactColours.Count == 0 && Images.Count == 0 && Samples.Count == 0 && Config.Count == 0;

        public SkinRetouches Clone()
        {
            var clone = (SkinRetouches)MemberwiseClone();
            clone.ComboColours = ComboColours?.ToList();
            clone.ExactColours = ExactColours.ToList();
            clone.Images = new Dictionary<string, string>(Images);
            clone.Samples = new Dictionary<string, string>(Samples);
            clone.Config = new Dictionary<string, string>(Config);
            return clone;
        }

        public void Clamp()
        {
            // A hand-edited file may contain "Images": null; later code relies on both dictionaries existing.
            Images ??= new Dictionary<string, string>();
            Samples ??= new Dictionary<string, string>();
            Config ??= new Dictionary<string, string>();
            ExactColours ??= new List<string>();
            ExactColours = ExactColours.Where(name => Enum.GetNames<RitsuColourElement>().Contains(name, StringComparer.Ordinal))
                                       .Distinct(StringComparer.Ordinal).ToList();

            if (ComboColours != null)
            {
                ComboColours.RemoveAll(colour => colour == null);

                for (int i = 0; i < ComboColours.Count; i++)
                    ComboColours[i] = clampColour(ComboColours[i]);

                if (ComboColours.Count == 0)
                    ComboColours = null;
            }

            SliderTrack = clampColour(SliderTrack);
            SliderBorder = clampColour(SliderBorder);
            SliderBall = clampColour(SliderBall);
            SpinnerBackground = clampColour(SpinnerBackground);
            CursorTint = clampColour(CursorTint);
            CursorPressedColour = clampColour(CursorPressedColour);
            CursorTrailColour = clampColour(CursorTrailColour);
            ApproachCircleColour = clampColour(ApproachCircleColour);
            Judgement300Colour = clampStillColour(Judgement300Colour);
            Judgement100Colour = clampStillColour(Judgement100Colour);
            Judgement50Colour = clampStillColour(Judgement50Colour);
            JudgementMissColour = clampStillColour(JudgementMissColour);

            CursorScale = clamp(CursorScale, CURSOR_SCALE);
            CursorTrailLength = clamp(CursorTrailLength, CURSOR_TRAIL_LENGTH);
            CursorTrailDensity = clamp(CursorTrailDensity, CURSOR_TRAIL_DENSITY);
            CursorTrailWidth = clamp(CursorTrailWidth, CURSOR_TRAIL_WIDTH);
            CursorPressedScale = clamp(CursorPressedScale, CURSOR_PRESSED_SCALE);
            CircleScale = clamp(CircleScale, OBJECT_SCALE);
            SliderScale = clamp(SliderScale, OBJECT_SCALE);
            SliderThickness = clamp(SliderThickness, SLIDER_THICKNESS);
            SliderBorderWidth = clamp(SliderBorderWidth, SLIDER_BORDER_WIDTH);
            ApproachCircleScale = clamp(ApproachCircleScale, OBJECT_SCALE);
            SpinnerScale = clamp(SpinnerScale, OBJECT_SCALE);
        }

        // Ritsu: the ranges offered by the Skin Workshop; gameplay clamps to the same values.
        public static readonly (float Min, float Max) CURSOR_SCALE = (0.1f, 10f);

        /// <summary>A multiplier of the trail's fade time. The trail keeps at most 2048 parts, so a very long one stays finite.</summary>
        public static readonly (float Min, float Max) CURSOR_TRAIL_LENGTH = (0.25f, 10f);

        /// <summary>A multiplier of how often trail parts appear. With a long trail, the 2048 parts kept may run out and cut its end.</summary>
        public static readonly (float Min, float Max) CURSOR_TRAIL_DENSITY = (0.25f, 100f);

        /// <summary>A multiplier of the size of each trail part.</summary>
        public static readonly (float Min, float Max) CURSOR_TRAIL_WIDTH = (0.1f, 5f);

        /// <summary>A multiplier of how much the cursor grows while pressed (the style's own growth at 1).</summary>
        public static readonly (float Min, float Max) CURSOR_PRESSED_SCALE = (0.5f, 3f);

        public static readonly (float Min, float Max) OBJECT_SCALE = (0.25f, 3f);
        public static readonly (float Min, float Max) SLIDER_THICKNESS = (0.1f, 1.5f);

        /// <summary>A multiplier of the slider body's border; 0 draws none.</summary>
        public static readonly (float Min, float Max) SLIDER_BORDER_WIDTH = (0f, 3f);

        public static float Clamp(float value, (float Min, float Max) range) => float.IsNaN(value) ? 1 : Math.Clamp(value, range.Min, range.Max);

        private static float? clamp(float? value, (float Min, float Max) range)
        {
            if (value is not float v || float.IsNaN(v))
                return null;

            return Math.Clamp(v, range.Min, range.Max);
        }

        // A judgement colour is fixed or a gradient that does not turn: a rotation is dropped, a dynamic colour is not kept.
        private static RitsuColour? clampStillColour(RitsuColour? colour) => colour?.Kind switch
        {
            RitsuColourKind.Fixed => colour,
            RitsuColourKind.Gradient => clampColour(colour).WithRotation(null),
            _ => null,
        };

        [return: NotNullIfNotNull(nameof(colour))]
        private static RitsuColour? clampColour(RitsuColour? colour)
        {
            switch (colour?.Kind)
            {
                case RitsuColourKind.Gradient:
                    float angle = float.IsFinite(colour.Angle) ? colour.Angle % 360 : 0;
                    return colour.WithAngle(angle < 0 ? (angle + 360) % 360 : angle).WithRotation(colour.Rotation?.Clamped());

                case RitsuColourKind.Dynamic:
                    return colour.Source switch
                    {
                        RitsuColourSource.Accuracy => colour.WithUntil(double.IsNaN(colour.Until)
                            ? RitsuColour.DEFAULT_ACCURACY_UNTIL
                            : Math.Clamp(colour.Until, RitsuColour.ACCURACY_UNTIL.Min, RitsuColour.ACCURACY_UNTIL.Max)),
                        RitsuColourSource.Misses => colour.WithUntil(double.IsNaN(colour.Until)
                            ? RitsuColour.DEFAULT_MISSES_UNTIL
                            : Math.Clamp(colour.Until, RitsuColour.MISSES_UNTIL.Min, RitsuColour.MISSES_UNTIL.Max)),
                        _ => colour,
                    };

                default:
                    return colour;
            }
        }
    }
}
