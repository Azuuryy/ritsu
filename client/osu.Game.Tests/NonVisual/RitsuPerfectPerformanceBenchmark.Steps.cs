// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Formats;
using osu.Game.IO;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Difficulty;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Scoring;

namespace osu.Game.Tests.NonVisual
{
    // Per-step timing of the base variants, single thread (MeasureEachStep).
    public partial class RitsuPerfectPerformanceBenchmark
    {
        [Test]
        public void MeasureEachStep()
        {
            string? directory = Environment.GetEnvironmentVariable("RITSU_PP_STEP_DIR");
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                Assert.Ignore("Set RITSU_PP_STEP_DIR to a beatmap files folder.");

            int limit = int.TryParse(Environment.GetEnvironmentVariable("RITSU_PP_STEP_LIMIT"), out int parsed) ? parsed : 300;
            var ruleset = new OsuRuleset();
            var variants = createVariants(ruleset);
            int maps = 0, objects = 0, failures = 0;
            var wall = Stopwatch.StartNew();

            foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                if (maps >= limit)
                    break;
                if (!isBeatmapFile(file))
                    continue;

                byte[] bytes = time("1 read file", () => File.ReadAllBytes(file));
                time("2 hash MD5+SHA256", () => hash(bytes));

                Beatmap beatmap;

                try
                {
                    beatmap = time("3 decode .osu", () =>
                    {
                        using var stream = new MemoryStream(bytes);
                        using var reader = new LineBufferedReader(stream);
                        return osu.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
                    });
                }
                catch
                {
                    failures++;
                    continue;
                }

                if (beatmap.BeatmapInfo.Ruleset.OnlineID != 0 || beatmap.HitObjects.Count == 0)
                    continue;

                beatmap.BeatmapInfo.Ruleset = ruleset.RulesetInfo;
                time("4 beatmap statistics", () => beatmap.BeatmapInfo.UpdateStatisticsFromBeatmap(beatmap));
                maps++;
                objects += beatmap.HitObjects.Count;

                try
                {
                    if (Environment.GetEnvironmentVariable("RITSU_PP_STEP_PRODUCTION") == "1")
                        measureProduction(new FlatWorkingBeatmap(beatmap), ruleset, variants);
                    else
                        measureVariants(new FlatWorkingBeatmap(beatmap), ruleset, variants);

                    if (Environment.GetEnvironmentVariable("RITSU_PP_STEP_DETAIL") == "1")
                        measureDetail(new FlatWorkingBeatmap(beatmap), ruleset);
                }
                catch (Exception e)
                {
                    failures++;
                    TestContext.Progress.WriteLine($"{Path.GetFileName(file)}: {e.GetType().Name} {e.Message}");
                }
            }

            wall.Stop();
            report(maps, objects, failures, variants.SelectMany(g => g).Count(), wall.Elapsed);
        }

        /// <summary>
        /// Runs the 8 variants through the production calculation (<see cref="BeatmapDifficultyCache.CalculatePerfect"/>) as one step,
        /// to compare totals before and after a change without the per-step instrumentation.
        /// </summary>
        private void measureProduction(WorkingBeatmap working, OsuRuleset ruleset, Mod[][][] groups)
        {
            var sliderEvents = new SliderEventGenerator.EventCache();

            foreach (var group in groups)
            {
                var shared = new BeatmapDifficultyCache.PlayableCachedWorkingBeatmap(working, true, sliderEvents);

                foreach (var mods in group)
                {
                    var result = time("16 production CalculatePerfect (8 variants)", () => BeatmapDifficultyCache.CalculatePerfect(ruleset, shared, working.BeatmapInfo, mods, default));
                    Assert.That(double.IsFinite(result.PerformanceAttributes!.Total), Is.True);
                }
            }
        }

        private void measureVariants(WorkingBeatmap working, OsuRuleset ruleset, Mod[][][] groups)
        {
            var sliderEvents = new SliderEventGenerator.EventCache();

            foreach (var group in groups)
            {
                // the production warmup shares one playable and one skill-result store per group.
                var shared = new BeatmapDifficultyCache.PlayableCachedWorkingBeatmap(working, true, sliderEvents);
                bool first = true;

                foreach (var mods in group)
                {
                    time(first ? "5 convert + mods (playable)" : "6 apply HD to shared playable", () => shared.GetPlayableBeatmap(ruleset.RulesetInfo, mods, default));
                    first = false;

                    var calculator = new TimedCalculator(this, ruleset.RulesetInfo, shared) { SharedCalculation = shared.SharedCalculation };
                    var difficulty = time("12 rest of Calculate", () => calculator.Calculate(mods), subtractNested: true);
                    var playable = shared.GetPlayableBeatmap(ruleset.RulesetInfo, mods, default);

                    var processor = time("13 score processor (max stats)", () =>
                    {
                        var scoreProcessor = ruleset.CreateScoreProcessor();
                        scoreProcessor.Mods.Value = mods;
                        scoreProcessor.ApplyBeatmap(playable);
                        return scoreProcessor;
                    });

                    var score = time("14 perfect ScoreInfo", () => new ScoreInfo(working.BeatmapInfo, ruleset.RulesetInfo)
                    {
                        Passed = true,
                        Accuracy = 1,
                        Mods = mods,
                        MaxCombo = processor.MaximumCombo,
                        Combo = processor.MaximumCombo,
                        TotalScore = processor.MaximumTotalScore,
                        Statistics = processor.MaximumStatistics,
                        MaximumStatistics = processor.MaximumStatistics,
                    });

                    double pp = time("15 performance calculator", () => ruleset.CreatePerformanceCalculator()!.Calculate(score, difficulty).Total);
                    Assert.That(double.IsFinite(pp), Is.True);
                }
            }
        }

        /// <summary>
        /// Splits the two largest steps: the conversion of the NM and HR playables, and each skill's full pass at 1.0x and 1.5x.
        /// These run once more per difficulty, outside the totals above, with the same order of operations as production.
        /// </summary>
        private void measureDetail(WorkingBeatmap working, OsuRuleset ruleset)
        {
            var sliderEvents = new SliderEventGenerator.EventCache();

            foreach (var mods in new[] { Array.Empty<Mod>(), new Mod[] { new OsuModHardRock() } })
            {
                string group = mods.Length == 0 ? "NM" : "HR";
                using var scope = new SliderEventGenerator.CacheScope(sliderEvents);

                var converter = ruleset.CreateBeatmapConverter(working.Beatmap);
                var converted = time($"convert {group}: a converter.Convert (clone, sort, objects)", () => converter.Convert());
                time($"convert {group}: b difficulty mods", () =>
                {
                    foreach (var mod in IApplicableToDifficulty.InApplicationOrder(mods))
                        mod.ApplyToDifficulty(converted.Difficulty);
                });
                var processor = ruleset.CreateBeatmapProcessor(converted);
                time($"convert {group}: c processor.PreProcess (combo)", () => processor.PreProcess());
                time($"convert {group}: d ApplyDefaults (nested objects, slider paths)", () =>
                {
                    foreach (var obj in converted.HitObjects)
                        obj.ApplyDefaults(converted.ControlPointInfo, converted.Difficulty);
                });
                time($"convert {group}: e mods on hit objects (HR reflection)", () =>
                {
                    foreach (var mod in mods.OfType<IApplicableToHitObject>())
                    {
                        foreach (var obj in converted.HitObjects)
                            mod.ApplyToHitObject(obj);
                    }
                });
                time($"convert {group}: f processor.PostProcess (stacking)", () => processor.PostProcess());

                foreach (var rateMods in new[] { mods, mods.Append(new OsuModDoubleTime()).ToArray() })
                {
                    var calculator = new TimedCalculator(this, ruleset.RulesetInfo, new FlatPlayable(working, converted));
                    calculator.MeasureSkillsSeparately(converted, rateMods);
                }
            }
        }

    }
}
