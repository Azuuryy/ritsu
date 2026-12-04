// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
namespace osu.Game.Skinning.Retouches
{
    /// <summary>
    /// Ritsu-only skin configuration lookups. They are answered from the per-skin retouches
    /// (see <see cref="SkinRetouchResolver"/>), never from a skin's own files.
    /// </summary>
    public enum RitsuSkinSetting
    {
        /// <summary>Value type: <see cref="osuTK.Graphics.Color4"/>.</summary>
        CursorTint,

        /// <summary>Value type: <see cref="osuTK.Graphics.Color4"/>.</summary>
        CursorPressedColour,

        /// <summary>Value type: <see cref="float"/>.</summary>
        CursorScale,

        /// <summary>Value type: <see cref="bool"/>.</summary>
        CursorTrailEnabled,

        /// <summary>Value type: <see cref="float"/>.</summary>
        CursorTrailLength,

        /// <summary>Value type: <see cref="float"/>. How often trail parts appear, as a multiplier of the skin's spacing.</summary>
        CursorTrailDensity,

        /// <summary>Value type: <see cref="float"/>. Size of each trail part, as a multiplier of the skin's.</summary>
        CursorTrailWidth,

        /// <summary>Value type: <see cref="float"/>. Multiplies the cursor's size while pressed; also turns growth on for skins without CursorExpand.</summary>
        CursorPressedScale,

        /// <summary>Value type: <see cref="osuTK.Graphics.Color4"/>.</summary>
        CursorTrailColour,

        /// <summary>Value type: <see cref="bool"/>.</summary>
        ShowHitCircleNumbers,

        /// <summary>Value type: <see cref="bool"/>.</summary>
        ShowKiaiFlash,

        /// <summary>Value type: <see cref="float"/>. Visual size of hit circles and their approach circles; the hit area is unchanged.</summary>
        CircleScale,

        /// <summary>Value type: <see cref="float"/>. Visual size of slider heads, tails, repeats, ball and body; tracking is unchanged.</summary>
        SliderScale,

        /// <summary>Value type: <see cref="float"/>. Thickness of the slider body, on top of <see cref="SliderScale"/>.</summary>
        SliderThickness,

        /// <summary>Value type: <see cref="float"/>. Width of the slider body's border, as a multiplier of the skin's; 0 draws none.</summary>
        SliderBorderWidth,

        /// <summary>Value type: <see cref="osuTK.Graphics.Color4"/>. Replaces the combo colour of approach circles.</summary>
        ApproachCircleColour,

        /// <summary>Value type: <see cref="float"/>. Visual size of approach circles, on top of the circle size.</summary>
        ApproachCircleScale,

        /// <summary>Value type: <see cref="float"/>. Visual size of spinners.</summary>
        SpinnerScale,

        /// <summary>Value type: <see cref="osuTK.Graphics.Color4"/>. Multiplies the legacy health bar fill.</summary>
        HealthBarColour,

        /// <summary>Value type: <see cref="osuTK.Graphics.Color4"/>. Multiplies the legacy score counter's font.</summary>
        ScoreFontColour,

        /// <summary>Value type: <see cref="osuTK.Graphics.Color4"/>. Multiplies the legacy combo counter's font.</summary>
        ComboFontColour,
    }
}
