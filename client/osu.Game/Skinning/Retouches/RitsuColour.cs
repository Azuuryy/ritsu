// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Utils;
using osuTK.Graphics;

namespace osu.Game.Skinning.Retouches
{
    [JsonConverter(typeof(RitsuColourJsonConverter))]
    public sealed class RitsuColour : IEquatable<RitsuColour>
    {
        public const int MIN_STOPS = 2;
        public const int MAX_STOPS = 8;
        public const double DEFAULT_ACCURACY_UNTIL = 0.9;
        public const int DEFAULT_MISSES_UNTIL = 10;

        public static readonly (double Min, double Max) ACCURACY_UNTIL = (0.5, 0.99);
        public static readonly (int Min, int Max) MISSES_UNTIL = (1, 100);

        public RitsuColourKind Kind { get; }
        public IReadOnlyList<Color4> Stops { get; }
        public RitsuGradientType Type { get; }
        public float Angle { get; }
        public RitsuColourSource Source { get; }
        public double Until { get; }
        public Color4 Rest => Stops[0];

        private RitsuColour(RitsuColourKind kind, IReadOnlyList<Color4> stops, RitsuGradientType type = default, float angle = 0, RitsuColourSource source = default, double until = 0)
        {
            Kind = kind;
            Stops = stops;
            Type = type;
            Angle = angle;
            Source = source;
            Until = until;
        }

        public static RitsuColour Fixed(Color4 colour) => new RitsuColour(RitsuColourKind.Fixed, Array.AsReadOnly(new[] { colour }));

        public static RitsuColour Gradient(RitsuGradientType type, float angle, IReadOnlyList<Color4> stops) =>
            new RitsuColour(RitsuColourKind.Gradient, copyStops(stops), type, type == RitsuGradientType.Linear ? angle : 0);

        public static RitsuColour Dynamic(RitsuColourSource source, double until, IReadOnlyList<Color4> stops) =>
            new RitsuColour(RitsuColourKind.Dynamic, copyStops(stops), source: source, until: source == RitsuColourSource.Progression ? 0 : until);

        private static IReadOnlyList<Color4> copyStops(IReadOnlyList<Color4> stops)
        {
            if (stops.Count is < MIN_STOPS or > MAX_STOPS)
                throw new ArgumentOutOfRangeException(nameof(stops));

            return Array.AsReadOnly(stops.ToArray());
        }

        public static bool TryParseHex(string? hex, [NotNullWhen(true)] out RitsuColour? colour)
        {
            if (!string.IsNullOrWhiteSpace(hex) && Colour4.TryParseHex(hex.Trim(), out var parsed))
            {
                colour = Fixed(parsed);
                return true;
            }

            colour = null;
            return false;
        }

        public static implicit operator RitsuColour(string hex) =>
            TryParseHex(hex, out var colour) ? colour : throw new FormatException($"Invalid colour hex: '{hex}'.");

        public Color4 At(double fraction)
        {
            double position = clampFraction(fraction) * (Stops.Count - 1);
            int index = (int)position;

            if (index == Stops.Count - 1)
                return Stops[index];

            double amount = position - index;
            Color4 from = Stops[index];
            Color4 to = Stops[index + 1];

            return new Color4(
                (float)Interpolation.Lerp(from.R, to.R, amount),
                (float)Interpolation.Lerp(from.G, to.G, amount),
                (float)Interpolation.Lerp(from.B, to.B, amount),
                (float)Interpolation.Lerp(from.A, to.A, amount));
        }

        public double Fraction(IRitsuColourSources? sources)
        {
            if (sources == null)
                return 0;

            if (sources.Simulated > 0)
                return clampFraction(sources.Simulated);

            return clampFraction(Source switch
            {
                RitsuColourSource.Accuracy => (1 - sources.Accuracy) / (1 - Until),
                RitsuColourSource.Misses => sources.Misses / Until,
                _ => sources.Progression,
            });
        }

        public Color4 Current(IRitsuColourSources? sources) => Kind == RitsuColourKind.Dynamic ? At(Fraction(sources)) : Rest;

        private static double clampFraction(double value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);

        internal RitsuColour WithAngle(float angle) => Angle.Equals(angle) ? this : new RitsuColour(Kind, Stops, Type, angle, Source, Until);

        internal RitsuColour WithUntil(double until) => Until.Equals(until) ? this : new RitsuColour(Kind, Stops, Type, Angle, Source, until);

        public bool Equals(RitsuColour? other)
        {
            if (ReferenceEquals(this, other))
                return true;

            if (other == null || Kind != other.Kind || Type != other.Type || !Angle.Equals(other.Angle) || Source != other.Source
                || !Until.Equals(other.Until) || Stops.Count != other.Stops.Count)
                return false;

            for (int i = 0; i < Stops.Count; i++)
            {
                if (Stops[i].ToHex() != other.Stops[i].ToHex())
                    return false;
            }

            return true;
        }

        public override bool Equals(object? obj) => obj is RitsuColour other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(Kind);
            hash.Add(Type);
            hash.Add(Angle);
            hash.Add(Source);
            hash.Add(Until);

            foreach (var stop in Stops)
                hash.Add(stop.ToHex());

            return hash.ToHashCode();
        }
    }

    public enum RitsuColourKind
    {
        Fixed,
        Gradient,
        Dynamic,
    }

    public enum RitsuGradientType
    {
        Linear,
        Radial,
        AlongObject,
    }

    public enum RitsuColourSource
    {
        Progression,
        Accuracy,
        Misses,
    }

    public interface IRitsuColourSources
    {
        double Progression { get; }
        double Accuracy { get; }
        int Misses { get; }
        double Simulated { get; }
    }
}
