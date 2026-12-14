// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Linq;
using osu.Game.Beatmaps.ControlPoints;
using osuTK.Graphics;

namespace osu.Game.Skinning.Retouches
{
    /// <summary>
    /// Ritsu: how gradients move: their rotation over the map's time, and the blend between two colours while the cursor is pressed or released.
    /// </summary>
    public static class RitsuGradientMotion
    {
        /// <summary>
        /// The beats elapsed at <paramref name="time"/>, counted from the first timing point (negative before it), each section of the map
        /// at its own beat length. Without timing points, the default beat length applies from time 0.
        /// </summary>
        public static double Beats(double time, ControlPointInfo? controlPoints)
        {
            var points = controlPoints?.TimingPoints;

            if (points == null || points.Count == 0)
                return time / TimingControlPoint.DEFAULT.BeatLength;

            double beats = 0;

            for (int i = 0; i < points.Count; i++)
            {
                var point = points[i];
                double end = i + 1 < points.Count ? points[i + 1].Time : double.PositiveInfinity;

                if (time <= end || i == 0 && time < point.Time)
                    return beats + (time - point.Time) / point.BeatLength;

                beats += (end - point.Time) / point.BeatLength;
            }

            return beats;
        }

        /// <summary>The turns <paramref name="rotation"/> has made at the sources' time; 0 without rotation or outside gameplay.</summary>
        public static double Turns(RitsuGradientRotation? rotation, IRitsuColourSources? sources)
        {
            if (rotation == null || sources == null)
                return 0;

            return rotation.Drive == RitsuRotationDrive.Beat
                ? Beats(sources.Time, sources.ControlPoints) * rotation.Turns
                : sources.Time / 1000 * rotation.Turns;
        }

        /// <summary>
        /// The colour <paramref name="amount"/> of the way from <paramref name="from"/> to <paramref name="to"/> (spec, pressed colour transitions):
        /// two gradients with the same number of stops, or a fixed colour and a gradient, fade stop by stop (a fixed colour counts as all
        /// stops equal); anything else switches halfway.
        /// </summary>
        public static RitsuColour Blend(RitsuColour from, RitsuColour to, float amount)
        {
            amount = Math.Clamp(amount, 0, 1);

            if (amount == 0)
                return from;

            if (amount == 1)
                return to;

            bool fades = from.Kind != RitsuColourKind.Dynamic && to.Kind != RitsuColourKind.Dynamic
                         && (from.Stops.Count == to.Stops.Count || from.Kind == RitsuColourKind.Fixed || to.Kind == RitsuColourKind.Fixed);

            if (!fades)
                return amount < 0.5f ? from : to;

            if (from.Kind == RitsuColourKind.Fixed && to.Kind == RitsuColourKind.Fixed)
                return RitsuColour.Fixed(lerp(from.Rest, to.Rest, amount));

            var shape = to.Kind == RitsuColourKind.Gradient ? to : from;
            int count = Math.Max(from.Stops.Count, to.Stops.Count);
            var stops = Enumerable.Range(0, count).Select(i => lerp(stopAt(from, i), stopAt(to, i), amount)).ToArray();

            return RitsuColour.Gradient(shape.Type, shape.Angle, stops, shape.Rotation);
        }

        private static Color4 stopAt(RitsuColour colour, int index) => colour.Kind == RitsuColourKind.Fixed ? colour.Rest : colour.Stops[index];

        private static Color4 lerp(Color4 a, Color4 b, float amount)
            => new Color4(a.R + (b.R - a.R) * amount, a.G + (b.G - a.G) * amount, a.B + (b.B - a.B) * amount, a.A + (b.A - a.A) * amount);
    }
}
