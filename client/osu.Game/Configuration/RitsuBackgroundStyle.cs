// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.ComponentModel;

namespace osu.Game.Configuration
{
    /// <summary>
    /// Ritsu: the main menu background drawn when <see cref="BackgroundSource.Ritsu"/> is chosen.
    /// <see cref="Rotation"/> shows the other styles in turn.
    /// </summary>
    public enum RitsuBackgroundStyle
    {
        [Description("Rotation")]
        Rotation,

        [Description("Waves")]
        Waves,

        [Description("Bubbles")]
        Bubbles,

        [Description("Waves and bubbles")]
        WavesAndBubbles,

        [Description("Currents")]
        Currents,

        [Description("Triangles")]
        Triangles,

        [Description("Silk")]
        Silk,

        [Description("Ripples")]
        Ripples,

        [Description("Night hills")]
        NightHills,

        [Description("Soft clouds")]
        SoftClouds,

        [Description("Painted clouds")]
        PaintedClouds,

        [Description("Textured veils")]
        Veils,

        [Description("Spiral galaxy")]
        Galaxy,

        [Description("Milky way")]
        MilkyWay,

        [Description("Nebula")]
        Nebula,

        [Description("Crescent moon")]
        CrescentMoon,

        [Description("Shooting stars")]
        ShootingStars,

        [Description("Constellations")]
        Constellations,

        [Description("Ringed planet")]
        RingedPlanet,
    }
}
