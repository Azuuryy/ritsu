// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.Beatmaps
{
    /// <summary>
    /// Everything a performance calculator reads from a difficulty calculation for a perfect score:
    /// the difficulty attributes and the maximum statistics and combo of the playable beatmap.
    /// Stored with a Max PP entry so that mods which only change the performance formula (Blinds, Traceable, Spun Out…)
    /// are applied by running the performance calculator again, without calculating the difficulty again.
    /// </summary>
    internal sealed class PerfectPerformanceAttributes
    {
        public DifficultyAttributes Difficulty { get; }
        public IReadOnlyDictionary<HitResult, int> MaximumStatistics { get; }
        public int MaximumCombo { get; }

        public PerfectPerformanceAttributes(DifficultyAttributes difficulty, IReadOnlyDictionary<HitResult, int> maximumStatistics, int maximumCombo)
        {
            Difficulty = difficulty;
            MaximumStatistics = maximumStatistics;
            MaximumCombo = maximumCombo;
        }

        /// <summary>
        /// Calculates the performance of a perfect score with <paramref name="mods"/>, which may include mods that the attributes were not calculated with
        /// as long as those mods do not change the difficulty attributes.
        /// </summary>
        public PerformanceAttributes? CalculatePerformance(Ruleset ruleset, BeatmapInfo beatmap, Mod[] mods)
        {
            var calculator = ruleset.CreatePerformanceCalculator();
            if (calculator == null)
                return null;

            var statistics = new Dictionary<HitResult, int>(MaximumStatistics);
            var score = new ScoreInfo(beatmap, ruleset.RulesetInfo)
            {
                Passed = true,
                Accuracy = 1,
                Mods = mods,
                MaxCombo = MaximumCombo,
                Combo = MaximumCombo,
                Statistics = statistics,
                MaximumStatistics = new Dictionary<HitResult, int>(MaximumStatistics),
            };

            return calculator.Calculate(score, Difficulty);
        }

        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> properties = new ConcurrentDictionary<Type, PropertyInfo[]>();

        // every public value property except the mods, which belong to the lookup rather than the stored attributes.
        private static PropertyInfo[] valueProperties(Type type) => properties.GetOrAdd(type, t => t
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0 && p.Name != nameof(DifficultyAttributes.Mods))
            .Where(p => isValue(p.PropertyType))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ToArray());

        private static bool isValue(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            return type == typeof(double) || type == typeof(float) || type == typeof(int) || type == typeof(long) || type == typeof(bool);
        }

        public string Serialize()
        {
            var values = new JObject();
            foreach (var property in valueProperties(Difficulty.GetType()))
            {
                object? value = property.GetValue(Difficulty);
                values[property.Name] = value == null ? JValue.CreateNull() : new JValue(value);
            }

            return new JObject
            {
                ["type"] = Difficulty.GetType().FullName,
                ["values"] = values,
                ["statistics"] = new JObject(MaximumStatistics.OrderBy(s => (int)s.Key).Select(s => new JProperty(((int)s.Key).ToString(CultureInfo.InvariantCulture), s.Value))),
                ["combo"] = MaximumCombo,
            }.ToString(Formatting.None);
        }

        /// <summary>
        /// Reads attributes written by <see cref="Serialize"/>. Returns null when they belong to another ruleset or can no longer be read.
        /// </summary>
        public static PerfectPerformanceAttributes? Deserialize(string json, Ruleset ruleset)
        {
            try
            {
                var root = JObject.Parse(json);
                string? typeName = root.Value<string>("type");
                var type = typeName == null ? null : ruleset.GetType().Assembly.GetType(typeName) ?? typeof(DifficultyAttributes).Assembly.GetType(typeName);
                if (type == null || !typeof(DifficultyAttributes).IsAssignableFrom(type) || Activator.CreateInstance(type) is not DifficultyAttributes difficulty)
                    return null;

                var values = (JObject?)root["values"];
                var expected = valueProperties(type);
                if (values == null || values.Count != expected.Length)
                    return null;

                foreach (var property in expected)
                {
                    var token = values[property.Name];
                    if (token == null)
                        return null;

                    property.SetValue(difficulty, token.Type == JTokenType.Null ? null : token.ToObject(property.PropertyType));
                }

                var statistics = ((JObject?)root["statistics"])?.Properties()
                                 .ToDictionary(p => (HitResult)int.Parse(p.Name, CultureInfo.InvariantCulture), p => p.Value.Value<int>())
                                 ?? new Dictionary<HitResult, int>();
                return new PerfectPerformanceAttributes(difficulty, statistics, root.Value<int>("combo"));
            }
            catch (Exception e) when (e is JsonException or FormatException or InvalidCastException or ArgumentException or OverflowException)
            {
                return null;
            }
        }
    }
}
