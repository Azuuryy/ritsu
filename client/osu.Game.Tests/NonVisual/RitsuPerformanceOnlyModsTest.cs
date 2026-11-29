// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.IO;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Scoring;
using osu.Game.Tests.Resources;
using osu.Game.Utils;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>
    /// A mod that does not affect the difficulty attributes must give exactly the same perfect-score PP whether the difficulty is calculated with it,
    /// or calculated without it and the stored attributes are passed to the performance calculator with it.
    /// </summary>
    [TestFixture]
    public class RitsuPerformanceOnlyModsTest
    {
        private static readonly string[] resources =
        {
            "Soleily - Renatus (Gamu) [Insane].osu",
            "Himeringo - Yotsuya-san ni Yoroshiku (RLC) [Winber1's Extreme].osu",
            "Kozato snow - Rengetsu Ouka (_Kiva) [Yuki YukI].osu",
        };

        [Test]
        public void TestPerformanceOnlyModsMatchAFullCalculation()
        {
            var ruleset = new OsuRuleset();
            var maps = loadMaps().ToArray();
            var failures = new List<string>();
            int performanceOnly = 0;

            var candidates = ModUtils.FlattenMods(ruleset.CreateAllMods())
                                     .Where(mod => mod.UserPlayable && mod is not ModAutoplay && !mod.GetType().IsAbstract)
                                     .GroupBy(mod => mod.GetType()).Select(g => g.First())
                                     .ToArray();

            foreach (var mod in candidates)
            {
                foreach (var others in new[] { Array.Empty<Mod>(), new Mod[] { new OsuModHidden(), new OsuModDoubleTime() }, new Mod[] { new OsuModHardRock() } })
                {
                    var mods = others.Append(mod.DeepClone()).ToArray();
                    if (!ModUtils.CheckCompatibleSet(mods))
                        continue;

                    var difficultyMods = BeatmapDifficultyCache.FilterPerformanceMods(mods).ToArray();
                    if (difficultyMods.Length == mods.Length)
                        continue;

                    performanceOnly++;

                    foreach (var (name, beatmap) in maps)
                    {
                        double full = calculate(ruleset, beatmap, mods).pp;
                        var (_, attributes) = calculate(ruleset, beatmap, difficultyMods);
                        var stored = PerfectPerformanceAttributes.Deserialize(attributes.Serialize(), ruleset)!;
                        double split = stored.CalculatePerformance(ruleset, beatmap.BeatmapInfo, mods)!.Total;

                        if (BitConverter.DoubleToInt64Bits(full) != BitConverter.DoubleToInt64Bits(split))
                            failures.Add($"{string.Join("+", mods.Select(m => m.Acronym))} on {name}: full {full:R}, from attributes {split:R}");
                    }
                }
            }

            TestContext.Progress.WriteLine("Performance-only mods: " + string.Join(", ", candidates.Where(m => !BeatmapDifficultyCache.AffectsDifficultyAttributes(m)).Select(m => m.Acronym)));
            Assert.That(performanceOnly, Is.GreaterThan(0), "some mods are classified as performance-only");
            Assert.That(failures, Is.Empty, string.Join(Environment.NewLine, failures));
        }

        private static (double pp, PerfectPerformanceAttributes attributes) calculate(OsuRuleset ruleset, IBeatmap source, Mod[] mods)
        {
            // the same steps as BeatmapDifficultyCache.computeDifficulty.
            var working = new FlatWorkingBeatmap(source);
            var playable = working.GetPlayableBeatmap(ruleset.RulesetInfo, mods);
            var difficulty = ruleset.CreateDifficultyCalculator(working).Calculate(mods);
            var processor = ruleset.CreateScoreProcessor();
            processor.Mods.Value = mods;
            processor.ApplyBeatmap(playable);

            var score = new ScoreInfo(working.BeatmapInfo, ruleset.RulesetInfo)
            {
                Passed = true,
                Accuracy = 1,
                Mods = mods,
                MaxCombo = processor.MaximumCombo,
                Combo = processor.MaximumCombo,
                TotalScore = processor.MaximumTotalScore,
                Statistics = processor.MaximumStatistics,
                MaximumStatistics = processor.MaximumStatistics,
            };

            double pp = ruleset.CreatePerformanceCalculator()!.Calculate(score, difficulty).Total;
            return (pp, new PerfectPerformanceAttributes(difficulty, processor.MaximumStatistics, processor.MaximumCombo));
        }

        private static IEnumerable<(string name, IBeatmap beatmap)> loadMaps()
        {
            foreach (string name in resources)
            {
                using var stream = TestResources.OpenResource(name);
                using var reader = new LineBufferedReader(stream);
                yield return (name, osu.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader));
            }

            // more maps from a local library when RITSU_PP_STEP_DIR is set (read only).
            string? directory = Environment.GetEnvironmentVariable("RITSU_PP_STEP_DIR");
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                yield break;

            int count = 0;
            foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                if (count >= 40)
                    yield break;

                byte[] head = new byte[32];
                using (var probe = File.OpenRead(file))
                    _ = probe.Read(head);
                if (!System.Text.Encoding.UTF8.GetString(head).Contains("osu file format", StringComparison.Ordinal))
                    continue;

                using var stream = File.OpenRead(file);
                using var reader = new LineBufferedReader(stream);
                Beatmap beatmap;
                try
                {
                    beatmap = osu.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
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
    }
}
