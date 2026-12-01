// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;

namespace osu.Game.Rulesets.Difficulty
{
    /// <summary>
    /// Results shared by the difficulty calculations of several mod variants of one playable beatmap, such as the variants
    /// of the Max PP precalculation which differ only by clock rate, Hidden or Flashlight.
    /// A ruleset's calculator decides what it can share; everything it stores must give the same values as a calculation without sharing.
    /// Not thread-safe: the variants of one playable beatmap are calculated one after another.
    /// </summary>
    public sealed class SharedDifficultyCalculation
    {
        private readonly Dictionary<double, object> byClockRate = new Dictionary<double, object>(3);
        private readonly Dictionary<Type, object> byType = new Dictionary<Type, object>(2);

        /// <summary>
        /// The number of clock rates with shared results.
        /// </summary>
        public int ClockRateCount => byClockRate.Count;

        /// <summary>
        /// Returns the results shared by the variants at <paramref name="clockRate"/>, creating them the first time.
        /// </summary>
        public T GetForClockRate<T>(double clockRate, Func<T> create)
            where T : class
        {
            if (!byClockRate.TryGetValue(clockRate, out object? value))
                byClockRate.Add(clockRate, value = create());

            return (T)value;
        }

        /// <summary>
        /// Returns the results shared by the variants at <paramref name="clockRate"/>, or null when no variant at this rate has stored any yet.
        /// </summary>
        public T? FindForClockRate<T>(double clockRate)
            where T : class
            => byClockRate.TryGetValue(clockRate, out object? value) ? (T)value : null;

        /// <summary>
        /// Returns results which depend only on the playable beatmap, whatever the clock rate, creating them the first time.
        /// </summary>
        public T Get<T>(Func<T> create)
            where T : class
        {
            if (!byType.TryGetValue(typeof(T), out object? value))
                byType.Add(typeof(T), value = create());

            return (T)value;
        }
    }
}
