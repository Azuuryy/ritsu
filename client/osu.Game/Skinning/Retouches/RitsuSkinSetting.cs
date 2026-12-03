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

        /// <summary>Value type: <see cref="osuTK.Graphics.Color4"/>.</summary>
        CursorTrailColour,

        /// <summary>Value type: <see cref="bool"/>.</summary>
        ShowHitCircleNumbers,

        /// <summary>Value type: <see cref="bool"/>.</summary>
        ShowKiaiFlash,
    }
}
