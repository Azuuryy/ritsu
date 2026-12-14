// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Timing;
using osu.Game.Beatmaps.ControlPoints;

namespace osu.Game.Skinning.Retouches
{
    /// <summary>
    /// Ritsu: the timing used by rotating Skin Workshop gradients.
    /// </summary>
    public interface IRitsuColourSources
    {
        /// <summary>The time gradients turn with, in milliseconds.</summary>
        double Time { get; }

        /// <summary>The map's timing, for gradients turning with the beat; null outside a map.</summary>
        ControlPointInfo? ControlPoints { get; }
    }

    // Ritsu: the enlarged workshop view holds its gameplay frame while gradients follow this clock.
    internal sealed record RitsuColourClock(IClock Clock);

    internal sealed class GameplayColourSources : IRitsuColourSources
    {
        private readonly Func<double> currentTime;
        private readonly RitsuColourClock? rotationClock;

        public GameplayColourSources(Func<double> currentTime, ControlPointInfo? controlPoints, RitsuColourClock? rotationClock = null)
        {
            this.currentTime = currentTime;
            this.rotationClock = rotationClock;
            ControlPoints = controlPoints;
        }

        public double Time => rotationClock?.Clock.CurrentTime ?? currentTime();

        public ControlPointInfo? ControlPoints { get; }
    }
}
