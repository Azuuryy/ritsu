// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;

namespace osu.Game.Screens.Select
{
    /// <summary>Ritsu: how the stable beatmap list moves. Temporary: both are kept while they are compared (part 2e).</summary>
    public enum RitsuStableListMovement
    {
        Lazer,
        Stable,
    }

    /// <summary>Ritsu: the figures of a list's movement.</summary>
    internal sealed class RitsuListMovement
    {
        /// <summary>How long a panel takes to cover half of the way to its place.</summary>
        public double MoveHalfTime { get; private init; }

        /// <summary>How fast the scroll settles after the wheel and after a drag: the smaller, the longer it glides.</summary>
        public double ScrollDecay { get; private init; }

        public double DragDecay { get; private init; }

        /// <summary>How long a panel takes to move left or back.</summary>
        public double PanelEaseDuration { get; private init; }

        /// <summary>How far right a panel is, from where it is between the middle (0) and an edge (1) of the list. Null for lazer's circle.</summary>
        public Func<float, float>? PanelX { get; private init; }

        // Lazer's figures are those of the framework and of the carousel.
        private static readonly RitsuListMovement lazer = new RitsuListMovement
        {
            MoveHalfTime = 50,
            ScrollDecay = 0.01,
            DragDecay = 0.0035,
            PanelEaseDuration = 400,
        };

        // A first reading of stable's, to be adjusted against it.
        private static readonly RitsuListMovement stable = new RitsuListMovement
        {
            MoveHalfTime = 90,
            ScrollDecay = 0.006,
            DragDecay = 0.002,
            PanelEaseDuration = 600,
            PanelX = distance => distance * 90,
        };

        public static RitsuListMovement For(RitsuStableListMovement movement) => movement == RitsuStableListMovement.Stable ? stable : lazer;
    }
}
