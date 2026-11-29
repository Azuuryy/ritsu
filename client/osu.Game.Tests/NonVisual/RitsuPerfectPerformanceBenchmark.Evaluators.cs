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
    // Time spent in each osu! evaluator and skill.
    public partial class RitsuPerfectPerformanceBenchmark
    {
        /// <summary>
        /// Times every osu! evaluator over the difficulty objects of RITSU_PP_STEP_LIMIT difficulties at 1.0× (single thread),
        /// to show which per-object computation dominates the skill processing.
        /// </summary>
        [Test]
        public void MeasureEvaluators()
        {
            string? directory = Environment.GetEnvironmentVariable("RITSU_PP_STEP_DIR");
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                Assert.Ignore("Set RITSU_PP_STEP_DIR.");

            int limit = int.TryParse(Environment.GetEnvironmentVariable("RITSU_PP_STEP_LIMIT"), out int parsed) ? parsed : 300;
            var ruleset = new OsuRuleset();
            var timings = new Dictionary<string, double>();
            int maps = 0, objects = 0;

            void timeAll(string name, List<DifficultyHitObject> list, Func<DifficultyHitObject, double> evaluate)
            {
                double sink = 0;
                long start = Stopwatch.GetTimestamp();
                foreach (var obj in list)
                    sink += evaluate(obj);
                double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                timings[name] = timings.GetValueOrDefault(name) + ms;
                if (double.IsNaN(sink) && sink > 0)
                    TestContext.Progress.Write(string.Empty);
            }

            foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                if (maps >= limit)
                    break;
                if (!isBeatmapFile(file))
                    continue;

                Beatmap beatmap;
                try
                {
                    using var stream = File.OpenRead(file);
                    using var reader = new LineBufferedReader(stream);
                    beatmap = osu.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
                }
                catch
                {
                    continue;
                }

                if (beatmap.BeatmapInfo.Ruleset.OnlineID != 0 || beatmap.HitObjects.Count < 3)
                    continue;

                beatmap.BeatmapInfo.Ruleset = ruleset.RulesetInfo;
                var playable = new FlatWorkingBeatmap(beatmap).GetPlayableBeatmap(ruleset.RulesetInfo, Array.Empty<Mod>());
                var calculator = new TimedCalculator(this, ruleset.RulesetInfo, new FlatWorkingBeatmap(beatmap));
                var list = calculator.Objects(playable);
                maps++;
                objects += list.Count;

                timeAll("Speed: SpeedEvaluator", list, o => osu.Game.Rulesets.Osu.Difficulty.Evaluators.Speed.SpeedEvaluator.EvaluateDifficultyOf(o));
                timeAll("Speed: RhythmEvaluator", list, o => osu.Game.Rulesets.Osu.Difficulty.Evaluators.Speed.RhythmEvaluator.EvaluateDifficultyOf(o));
                timeAll("Aim: SnapAimEvaluator (sliders)", list, o => osu.Game.Rulesets.Osu.Difficulty.Evaluators.Aim.SnapAimEvaluator.EvaluateDifficultyOf(o, true));
                timeAll("Aim: SnapAimEvaluator (no sliders)", list, o => osu.Game.Rulesets.Osu.Difficulty.Evaluators.Aim.SnapAimEvaluator.EvaluateDifficultyOf(o, false));
                timeAll("Aim: FlowAimEvaluator (sliders)", list, o => osu.Game.Rulesets.Osu.Difficulty.Evaluators.Aim.FlowAimEvaluator.EvaluateDifficultyOf(o, true));
                timeAll("Aim: FlowAimEvaluator (no sliders)", list, o => osu.Game.Rulesets.Osu.Difficulty.Evaluators.Aim.FlowAimEvaluator.EvaluateDifficultyOf(o, false));
                timeAll("Aim: AgilityEvaluator", list, o => osu.Game.Rulesets.Osu.Difficulty.Evaluators.Aim.AgilityEvaluator.EvaluateDifficultyOf(o));
                timeAll("Reading: ReadingEvaluator (no HD)", list, o => osu.Game.Rulesets.Osu.Difficulty.Evaluators.ReadingEvaluator.EvaluateDifficultyOf(o, false));
                timeAll("Reading: ReadingEvaluator (HD)", list, o => osu.Game.Rulesets.Osu.Difficulty.Evaluators.ReadingEvaluator.EvaluateDifficultyOf(o, true));
                var flashlight = new Mod[] { new OsuModFlashlight() };
                timeAll("Flashlight: FlashlightEvaluator", list, o => osu.Game.Rulesets.Osu.Difficulty.Evaluators.FlashlightEvaluator.EvaluateDifficultyOf(o, flashlight));

                // whole skills over the same objects, including strain bookkeeping and the final difficulty value.
                foreach (var skill in calculator.Skills(playable))
                {
                    string name = "Skill total: " + skill.GetType().Name;
                    long start = Stopwatch.GetTimestamp();
                    foreach (var obj in list)
                        skill.Process(obj);
                    skill.DifficultyValue();
                    timings[name] = timings.GetValueOrDefault(name) + Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                }
            }

            var text = new StringBuilder();
            text.AppendLine($"{maps} difficulties, {objects} difficulty objects, 1.0x, one thread");
            text.AppendLine("| Evaluator | Total ms | ns per object |");
            text.AppendLine("|---|---:|---:|");
            foreach (var (name, ms) in timings.OrderBy(t => t.Key, StringComparer.Ordinal))
                text.AppendLine($"| {name} | {ms:N0} | {ms * 1e6 / Math.Max(1, objects):N0} |");

            TestContext.Progress.WriteLine(text.ToString());
            string? output = Environment.GetEnvironmentVariable("RITSU_PP_STEP_OUT");
            if (!string.IsNullOrEmpty(output))
                File.WriteAllText(output, text.ToString());
        }

    }
}
