// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.IO;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>
    /// The automatic precalculation shares work between the variants of a difficulty (playable beatmap, skill results, difficulty objects,
    /// legacy score values, maximum statistics). Every value it produces must be identical, bit for bit, to an isolated calculation.
    /// Set RITSU_PP_STEP_DIR to a beatmap files folder to also check up to RITSU_PP_SHARED_LIMIT (default 40) difficulties from a local library.
    /// </summary>
    [TestFixture]
    public class RitsuSharedVariantsTest
    {
        private static readonly string[] resources =
        {
            "Soleily - Renatus (Gamu) [Insane].osu",
            "Himeringo - Yotsuya-san ni Yoroshiku (RLC) [Winber1's Extreme].osu",
            "Kozato snow - Rengetsu Ouka (_Kiva) [Yuki YukI].osu",
            "Within Temptation - The Unforgiving (Armin) [Marathon].osu",
        };

        [TestCase(false)]
        [TestCase(true)]
        public void TestSharedVariantsMatchIsolatedCalculations(bool full)
        {
            var ruleset = new OsuRuleset();
            var groups = PerfectPerformanceWarmup.GroupVariantsForConversion(PerfectPerformanceWarmup.CreateVariants(ruleset.RulesetInfo, full), full).ToArray();
            var failures = new List<string>();
            int compared = 0;

            foreach (var (name, beatmap) in loadMaps())
            {
                var working = new FlatWorkingBeatmap(beatmap);
                var sliderEvents = new SliderEventGenerator.EventCache();

                foreach (var group in groups)
                {
                    var shared = new BeatmapDifficultyCache.PlayableCachedWorkingBeatmap(working, true, sliderEvents);

                    foreach (var mods in group)
                    {
                        var sharedResult = BeatmapDifficultyCache.CalculatePerfect(ruleset, shared, working.BeatmapInfo, mods, default);
                        var isolated = BeatmapDifficultyCache.CalculatePerfect(ruleset, new BeatmapDifficultyCache.PlayableCachedWorkingBeatmap(new FlatWorkingBeatmap(beatmap)),
                            working.BeatmapInfo, mods.Select(m => m.DeepClone()).ToArray(), default);

                        string expected = describe(isolated);
                        string actual = describe(sharedResult);
                        compared++;

                        if (expected != actual)
                            failures.Add($"{string.Join("", mods.Select(m => m.Acronym))} on {name}:{Environment.NewLine}  isolated {expected}{Environment.NewLine}  shared   {actual}");
                    }
                }
            }

            Assert.That(compared, Is.GreaterThan(0));
            Assert.That(failures, Is.Empty, string.Join(Environment.NewLine, failures.Take(10)));
        }

        /// <summary>
        /// Compares every value with a reference file written before an optimisation: run once with RITSU_PP_GOLDEN pointing at a missing file
        /// to record the reference, then again after the change to compare.
        /// </summary>
        [Test]
        [Explicit("Needs RITSU_PP_GOLDEN")]
        public void TestValuesMatchRecordedReference()
        {
            string? golden = Environment.GetEnvironmentVariable("RITSU_PP_GOLDEN");
            if (string.IsNullOrEmpty(golden))
                Assert.Ignore("Set RITSU_PP_GOLDEN to a reference file path.");

            var ruleset = new OsuRuleset();
            bool full = Environment.GetEnvironmentVariable("RITSU_PP_GOLDEN_FULL") == "1";
            var groups = PerfectPerformanceWarmup.GroupVariantsForConversion(PerfectPerformanceWarmup.CreateVariants(ruleset.RulesetInfo, full), full).ToArray();
            var lines = new List<string>();

            foreach (var (name, beatmap) in loadMaps())
            {
                var working = new FlatWorkingBeatmap(beatmap);
                var sliderEvents = new SliderEventGenerator.EventCache();

                foreach (var group in groups)
                {
                    var shared = new BeatmapDifficultyCache.PlayableCachedWorkingBeatmap(working, group.Length > 1, sliderEvents);
                    foreach (var mods in group)
                        lines.Add($"{name} {string.Join("", mods.Select(m => m.Acronym))} {describe(BeatmapDifficultyCache.CalculatePerfect(ruleset, shared, working.BeatmapInfo, mods, default))}");
                }
            }

            if (!File.Exists(golden))
            {
                File.WriteAllLines(golden, lines);
                Assert.Pass($"Recorded {lines.Count} reference values.");
            }

            var expected = File.ReadAllLines(golden);
            Assert.That(lines.Count, Is.EqualTo(expected.Length));
            var different = lines.Zip(expected).Where(pair => pair.First != pair.Second).Select(pair => $"expected {pair.Second}{Environment.NewLine}actual   {pair.First}").ToArray();
            Assert.That(different, Is.Empty, $"{different.Length} of {lines.Count} values changed:{Environment.NewLine}{string.Join(Environment.NewLine, different.Take(5))}");
        }

        // every stored value plus the PP, with doubles written exactly.
        private static string describe(StarDifficulty result)
            => $"{BitConverter.DoubleToInt64Bits(result.PerformanceAttributes!.Total):X} {result.Perfect!.Serialize()}";

        private static IEnumerable<(string name, IBeatmap beatmap)> loadMaps()
        {
            foreach (string name in resources)
                yield return (name, decode(TestResources.OpenResource(name)));

            string? directory = Environment.GetEnvironmentVariable("RITSU_PP_STEP_DIR");
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                yield break;

            int limit = int.TryParse(Environment.GetEnvironmentVariable("RITSU_PP_SHARED_LIMIT"), out int parsed) ? parsed : 40;
            int count = 0;

            foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                if (count >= limit)
                    yield break;

                byte[] head = new byte[32];
                using (var probe = File.OpenRead(file))
                    _ = probe.Read(head);
                if (!System.Text.Encoding.UTF8.GetString(head).Contains("osu file format", StringComparison.Ordinal))
                    continue;

                IBeatmap beatmap;
                try
                {
                    beatmap = decode(File.OpenRead(file));
                }
                catch
                {
                    continue;
                }

                if (beatmap.BeatmapInfo.Ruleset.OnlineID != 0 || beatmap.HitObjects.Count == 0)
                    continue;

                count++;
                yield return (Path.GetFileName(file), beatmap);
            }
        }

        private static IBeatmap decode(Stream stream)
        {
            using (stream)
            using (var reader = new LineBufferedReader(stream))
            {
                var beatmap = osu.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader);

                // like a library beatmap, whose ruleset comes from the database (see PerfectPerformanceWorker.load).
                if (beatmap.BeatmapInfo.Ruleset.OnlineID == 0)
                    beatmap.BeatmapInfo.Ruleset = new OsuRuleset().RulesetInfo;
                return beatmap;
            }
        }
    }
}
