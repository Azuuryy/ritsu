// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace osu.Game.Skinning.Retouches
{
    public class SkinRetouches
    {
        public const int CURRENT_VERSION = 1;

        public int Version { get; set; } = CURRENT_VERSION;
        public List<string>? ComboColours { get; set; }
        public string? SliderTrack { get; set; }
        public string? SliderBorder { get; set; }
        public string? SliderBall { get; set; }
        public string? SpinnerBackground { get; set; }
        public string? CursorTint { get; set; }
        public string? CursorPressedColour { get; set; }
        public string? CursorTrailColour { get; set; }
        public float? CursorScale { get; set; }
        public float? CursorTrailLength { get; set; }
        public bool? CursorTrailEnabled { get; set; }
        public bool? ShowHitCircleNumbers { get; set; }
        public bool? ShowApproachCircles { get; set; }
        public bool? ShowHitLighting { get; set; }
        public bool? ShowFollowPoints { get; set; }
        public bool? ShowKiaiFlash { get; set; }
        public Dictionary<string, string> Images { get; set; } = new();
        public Dictionary<string, string> Samples { get; set; } = new();

        [JsonIgnore]
        public bool IsEmpty => ComboColours == null && SliderTrack == null && SliderBorder == null && SliderBall == null
                               && SpinnerBackground == null && CursorTint == null && CursorPressedColour == null
                               && CursorTrailColour == null && CursorScale == null && CursorTrailLength == null
                               && CursorTrailEnabled == null && ShowHitCircleNumbers == null && ShowApproachCircles == null
                               && ShowHitLighting == null && ShowFollowPoints == null && ShowKiaiFlash == null
                               && Images.Count == 0 && Samples.Count == 0;

        public SkinRetouches Clone()
        {
            var clone = (SkinRetouches)MemberwiseClone();
            clone.ComboColours = ComboColours?.ToList();
            clone.Images = new Dictionary<string, string>(Images);
            clone.Samples = new Dictionary<string, string>(Samples);
            return clone;
        }

        public void Clamp()
        {
            // A hand-edited file may contain "Images": null; later code relies on both dictionaries existing.
            Images ??= new Dictionary<string, string>();
            Samples ??= new Dictionary<string, string>();

            if (CursorScale is float scale && float.IsNaN(scale))
                CursorScale = null;
            if (CursorTrailLength is float length && float.IsNaN(length))
                CursorTrailLength = null;

            if (CursorScale.HasValue)
                CursorScale = System.Math.Clamp(CursorScale.Value, 0.5f, 2.0f);
            if (CursorTrailLength.HasValue)
                CursorTrailLength = System.Math.Clamp(CursorTrailLength.Value, 0.25f, 3.0f);
        }
    }
}
