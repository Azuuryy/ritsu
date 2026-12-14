// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;

namespace osu.Game.Skinning.Retouches
{
    /// <summary>What turns a rotating gradient (Nathan, 2026-12-05: "Beat + vitesse libre").</summary>
    public enum RitsuRotationDrive
    {
        /// <summary>A fraction of a turn per beat, from the map's timing points.</summary>
        Beat,

        /// <summary>Turns per second.</summary>
        Speed,
    }

    /// <summary>
    /// Ritsu: how a linear or conic gradient turns during the map. The turn is smooth; a negative value turns the other way.
    /// </summary>
    public sealed record RitsuGradientRotation(RitsuRotationDrive Drive, double Turns)
    {
        public const double DEFAULT_BEAT_TURNS = 0.25;
        public const double DEFAULT_SPEED_TURNS = 0.5;

        public static readonly (double Min, double Max) BEAT_TURNS = (-1, 1);
        public static readonly (double Min, double Max) SPEED_TURNS = (-2, 2);

        public static RitsuGradientRotation Default(RitsuRotationDrive drive)
            => new RitsuGradientRotation(drive, drive == RitsuRotationDrive.Beat ? DEFAULT_BEAT_TURNS : DEFAULT_SPEED_TURNS);

        public (double Min, double Max) Range => Drive == RitsuRotationDrive.Beat ? BEAT_TURNS : SPEED_TURNS;

        /// <summary>This rotation with its turns within <see cref="Range"/>; a value that is not a number becomes 0.</summary>
        public RitsuGradientRotation Clamped()
        {
            double turns = double.IsFinite(Turns) ? Math.Clamp(Turns, Range.Min, Range.Max) : 0;
            return turns.Equals(Turns) ? this : this with { Turns = turns };
        }
    }
}
