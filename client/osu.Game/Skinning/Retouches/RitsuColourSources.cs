// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Bindables;
using osu.Framework.Timing;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Scoring;

namespace osu.Game.Skinning.Retouches
{
    /// <summary>
    /// Ritsu: the values a dynamic <see cref="RitsuColour"/> follows during a map (Skin Workshop colours).
    /// </summary>
    public interface IRitsuColourSources
    {
        /// <summary>The position in the map, 0 at the first object's start, 1 at the last object's end.</summary>
        double Progression { get; }

        /// <summary>The current accuracy, 0 to 1.</summary>
        double Accuracy { get; }

        /// <summary>The number of missed objects.</summary>
        int Misses { get; }

        /// <summary>The workshop's Simulate value, 0 to 1, which replaces every source; null when not simulating.</summary>
        double? Simulated { get; }

        /// <summary>The time gradients turn with, in milliseconds.</summary>
        double Time { get; }

        /// <summary>The map's timing, for gradients turning with the beat; null outside a map.</summary>
        ControlPointInfo? ControlPoints { get; }
    }

    /// <summary>
    /// Ritsu: the workshop's Simulate slider, shared with the players of its previews.
    /// </summary>
    public class RitsuColourSimulation
    {
        public readonly BindableDouble Value = new BindableDouble { MinValue = 0, MaxValue = 1, Precision = 0.001 };

        /// <summary>
        /// Whether 0 is simulated too. A gameplay preview follows its real sources at 0; a still view, whose own progression means nothing,
        /// shows the first shade instead.
        /// </summary>
        public bool AppliesAtZero { get; init; }

        /// <summary>
        /// The clock rotating gradients turn with instead of the gameplay clock: a still view holds its frame, but its gradients keep turning.
        /// </summary>
        public IClock? RotationClock { get; init; }
    }

    /// <summary>
    /// Ritsu: the colour sources of a player: its clock between the first and last objects, and its score processor.
    /// Values are read when asked, so nothing runs for colours that are not dynamic.
    /// </summary>
    public class GameplayColourSources : IRitsuColourSources
    {
        private readonly Func<double> currentTime;
        private readonly double firstStart;
        private readonly double lastEnd;
        private readonly ScoreProcessor scoreProcessor;
        private readonly RitsuColourSimulation? simulation;

        public GameplayColourSources(Func<double> currentTime, double firstStart, double lastEnd, ScoreProcessor scoreProcessor, RitsuColourSimulation? simulation,
                                     ControlPointInfo? controlPoints = null)
        {
            ControlPoints = controlPoints;
            this.currentTime = currentTime;
            this.firstStart = firstStart;
            this.lastEnd = lastEnd;
            this.scoreProcessor = scoreProcessor;
            this.simulation = simulation;
        }

        public double Progression
        {
            get
            {
                double time = currentTime();

                // A map whose first object starts where the last one ends (a single circle) jumps from 0 to 1 at that object.
                if (lastEnd <= firstStart)
                    return time < firstStart ? 0 : 1;

                return Math.Clamp((time - firstStart) / (lastEnd - firstStart), 0, 1);
            }
        }

        public double Accuracy => scoreProcessor.Accuracy.Value;

        public int Misses => scoreProcessor.Statistics.TryGetValue(HitResult.Miss, out int misses) ? misses : 0;

        public double Time => simulation?.RotationClock?.CurrentTime ?? currentTime();

        public ControlPointInfo? ControlPoints { get; }

        public double? Simulated => simulation is { } s && (s.AppliesAtZero || s.Value.Value > 0) ? s.Value.Value : null;
    }
}
