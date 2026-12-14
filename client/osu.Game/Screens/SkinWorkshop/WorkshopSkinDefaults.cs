// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Graphics;
using osu.Game.Skinning;
using osuTK.Graphics;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// The values a skin uses on its own, without retouches. The workshop shows them in controls the draft does not set,
    /// so a retouch starts from the skin's colours instead of a neutral value.
    /// </summary>
    public sealed class WorkshopSkinDefaults
    {
        public static readonly WorkshopSkinDefaults NONE = new WorkshopSkinDefaults();

        /// <summary>Legacy spinners use this background colour when the skin does not set one.</summary>
        private static readonly Colour4 legacy_spinner_background = new Colour4(100, 100, 100, 255);

        public IReadOnlyList<Colour4>? ComboColours { get; init; }

        public Colour4? SliderTrack { get; init; }

        public Colour4? SliderBorder { get; init; }

        public Colour4? SliderBall { get; init; }

        public Colour4? SpinnerBackground { get; init; }

        /// <summary>
        /// Reads the defaults from a skin instance which has no retouches attached.
        /// Colours the skin does not define stay unset, except where Legacy gameplay has a fixed fallback.
        /// </summary>
        public static WorkshopSkinDefaults From(ISkin skin, bool legacy)
        {
            var combo = skin.GetConfig<GlobalSkinColours, IReadOnlyList<Color4>>(GlobalSkinColours.ComboColours)?.Value;

            return new WorkshopSkinDefaults
            {
                ComboColours = combo?.Count > 0 ? combo.Select(c => (Colour4)c).ToList() : null,
                SliderTrack = custom(skin, "SliderTrackOverride"),
                SliderBorder = custom(skin, "SliderBorder") ?? (legacy ? Colour4.White : null),
                SliderBall = custom(skin, "SliderBall"),
                SpinnerBackground = custom(skin, "SpinnerBackground") ?? (legacy ? legacy_spinner_background : null),
            };
        }

        private static Colour4? custom(ISkin skin, string name)
        {
            var colour = skin.GetConfig<SkinCustomColourLookup, Color4>(new SkinCustomColourLookup(name))?.Value;
            return colour.HasValue ? (Colour4)colour.Value : null;
        }
    }
}
