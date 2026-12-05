// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;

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
        private static readonly RitsuGradientType[] shapes = { RitsuGradientType.Linear, RitsuGradientType.Radial };
        private static readonly RitsuGradientType[] trail = { RitsuGradientType.AlongObject };
        private static readonly RitsuGradientType[] slider = { RitsuGradientType.Linear, RitsuGradientType.Radial, RitsuGradientType.AlongObject };

        /// <summary>The gradient types an element can draw (spec table: a circle has no length; trail parts are too small for linear or radial).</summary>
        public static IReadOnlyList<RitsuGradientType> GradientTypes(RitsuColourElement element) => element switch
        {
            RitsuColourElement.CursorTrail => trail,
            RitsuColourElement.SliderTrack or RitsuColourElement.SliderBorder => slider,
            _ => shapes,
        };

        /// <summary>The retouched colour of <paramref name="element"/>, or null when nothing retouches it.</summary>
        public static RitsuColour? GetRitsuColour(this ISkin skin, RitsuColourElement element, int comboIndex = 0)
            => skin.GetConfig<RitsuColourLookup, RitsuColour>(new RitsuColourLookup(element, comboIndex))?.Value;
    }
}
