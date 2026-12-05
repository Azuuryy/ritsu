// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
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

        /// <summary>The gradient types an element can draw (spec table: a circle has no length; trail parts are too small for linear or radial).</summary>
        public static IReadOnlyList<RitsuGradientType> GradientTypes(RitsuColourElement element) => element switch
        {
            RitsuColourElement.CursorTrail => trail,
            RitsuColourElement.SliderTrack or RitsuColourElement.SliderBorder => slider,
            _ => shapes,
        };

        /// <summary>Whether a gradient of this type can turn on this element (spec: linear and conic, on round shapes only).</summary>
        public static bool Rotates(RitsuColourElement element, RitsuGradientType type) => RitsuColour.HasAngle(type) && GradientTypes(element) == shapes;

        /// <summary>
        /// <paramref name="colour"/> when it is the colour the skin chain shows (<paramref name="shown"/>, its <c>Color4</c> answer, is its first stop);
        /// null otherwise. A beatmap's own colours answer that lookup first, and a retouch must not take over from them.
        /// </summary>
        public static RitsuColour? IfShown(RitsuColour? colour, Color4? shown)
            => colour != null && shown is Color4 s && RitsuColourTracker.Pack(s) == RitsuColourTracker.Pack(colour.Rest) ? colour : null;

        /// <summary><paramref name="colour"/> when it is a gradient and is the colour shown (see <see cref="IfShown"/>); null otherwise.</summary>
        public static RitsuColour? GradientIfShown(RitsuColour? colour, Color4? shown)
            => IfShown(colour, shown) is { Kind: RitsuColourKind.Gradient } gradient ? gradient : null;

        /// <summary>A tracker when <paramref name="colour"/> is dynamic and is the colour shown (see <see cref="IfShown"/>); null otherwise.</summary>
        public static RitsuColourTracker? TrackIfShown(RitsuColour? colour, Color4? shown, IRitsuColourSources? sources)
            => IfShown(colour, shown) is { Kind: RitsuColourKind.Dynamic } dynamic ? new RitsuColourTracker(dynamic, sources) : null;

        /// <summary>The retouched colour of <paramref name="element"/>, or null when nothing retouches it.</summary>
        public static RitsuColour? GetRitsuColour(this ISkin skin, RitsuColourElement element, int comboIndex = 0)
            => skin.GetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(element, comboIndex))?.Value;
    }
}
