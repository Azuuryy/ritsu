// Copyright (c) 2026 Ritsu contributors. Licensed under the GNU General Public License, version 3.
// See LICENCE-Modosu.txt in the repository root.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays.Settings;
using osu.Game.Rulesets.Modosu.Utils;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Beatmaps;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.UI;
using osuTK;

namespace osu.Game.Rulesets.Osu.Mods
{
    public partial class OsuModRandomV2
    {
        [SettingSource("Auto-Randomize", "Choose patterns automatically when all note types share the same selection.", 22, SettingControlType = typeof(SharedPatternToggle))]
        public BindableBool AutoRandomizePatterns { get; } = new BindableBool();

        [SettingSource("Auto-Randomize jumps", "Choose jump patterns automatically.", 24, SettingControlType = typeof(SeparatePatternToggle))]
        public BindableBool AutoRandomizeJumps { get; } = new BindableBool();

        [SettingSource("Auto-Randomize streams", "Choose stream patterns automatically.", 26, SettingControlType = typeof(SeparatePatternToggle))]
        public BindableBool AutoRandomizeStreams { get; } = new BindableBool();

        [SettingSource("Auto-Randomize bursts", "Choose burst patterns automatically.", 28, SettingControlType = typeof(SeparatePatternToggle))]
        public BindableBool AutoRandomizeBursts { get; } = new BindableBool();

        [SettingSource("Burst spacing", "Scale the distance between notes in bursts.", 5)]
        public BindableFloat BurstDistanceMultiplier { get; } = new BindableFloat(1) { MinValue = 0.1f, MaxValue = 10, Precision = 0.1f };

        [SettingSource("Equalize bursts", "Bring burst distances closer to the map's average.", 6)]
        public BindableBool EqualizeBursts { get; } = new BindableBool();

        [SettingSource("Pattern seed", HideInSettings = true)]
        public Bindable<int?> PatternSeed { get; } = new Bindable<int?>();

        [SettingSource("Keep seed on early retry", "Keep the layout on a quick restart within ten seconds of the first note.")]
        public BindableBool EarlyRetrySameSeed { get; } = new BindableBool(true);

        public bool? KeepSeedOnEarlyRetry => TransformationVersion.Value >= 3 ? EarlyRetrySameSeed.Value : null;

        public partial class RandomizeSectionToggle : SettingsCheckbox
        {
            protected virtual string SectionTitle => "Randomize";

            protected override void LoadComplete()
            {
                base.LoadComplete();
                Margin = new MarginPadding { Top = 26 };
                AddInternal(new OsuSpriteText
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.BottomCentre,
                    Y = -4,
                    Font = OsuFont.Torus.With(size: 20, weight: FontWeight.Bold),
                    Text = SectionTitle,
                });
            }
        }

        public partial class PatternizeSectionToggle : RandomizeSectionToggle
        {
            protected override string SectionTitle => "Patternize";
        }

        private enum PhraseKind
        {
            Jump,
            Stream,
            Burst,
        }

        private readonly record struct Phrase(int Start, int End, PhraseKind Kind);

        private static int seedFromBeatmap(OsuBeatmap beatmap, string purpose) =>
            BinaryPrimitives.ReadInt32LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(purpose + beatmap.BeatmapInfo.MD5Hash))) & int.MaxValue;

        private static List<Phrase> findPhrases(OsuBeatmap beatmap)
        {
            var objects = beatmap.HitObjects;
            var result = new List<Phrase>();

            for (int start = 0; start < objects.Count;)
            {
                int end = start + 1;
                var kind = PhraseKind.Jump;

                if (startsReworkedRapidRun(beatmap, start))
                {
                    while (end < objects.Count && isReworkedRapidPair(beatmap, end - 1, end))
                        end++;

                    kind = end - start >= 6 ? PhraseKind.Stream : PhraseKind.Burst;
                }
                else if (objects[start] is HitCircle)
                {
                    while (end < objects.Count && objects[end] is HitCircle && !isPatternBoundary(beatmap, start, end) && !startsReworkedRapidRun(beatmap, end))
                        end++;
                }

                result.Add(new Phrase(start, end, kind));
                start = end;
            }

            return result;
        }

        private static bool startsReworkedRapidRun(OsuBeatmap beatmap, int start) =>
            start + 2 < beatmap.HitObjects.Count && isReworkedRapidPair(beatmap, start, start + 1) && isReworkedRapidPair(beatmap, start + 1, start + 2);

        private static bool isReworkedRapidPair(OsuBeatmap beatmap, int left, int right)
        {
            if (beatmap.HitObjects[left] is not HitCircle || beatmap.HitObjects[right] is not (HitCircle or Slider))
                return false;

            double gap = beatmap.HitObjects[right].StartTime - beatmap.HitObjects[left].StartTime;
            var timing = beatmap.ControlPointInfo.TimingPointAt(beatmap.HitObjects[left].StartTime + gap / 2);
            return gap > 0 && gap <= timing.BeatLength / 3 + 1;
        }

        private static float[] calculateAverageSpacing(IReadOnlyList<ModosuHitObjectGenerationUtils.ObjectPositionInfo> positions, List<Phrase> phrases)
        {
            var counts = new int[3];
            var distances = new float[3];

            foreach (var phrase in phrases)
            {
                int kind = (int)phrase.Kind;
                for (int i = phrase.Kind == PhraseKind.Jump ? Math.Max(1, phrase.Start) : phrase.Start + 1; i < phrase.End; i++)
                {
                    distances[kind] += positions[i].DistanceFromPrevious;
                    counts[kind]++;
                }
            }

            for (int i = 0; i < distances.Length; i++)
                distances[i] /= Math.Max(1, counts[i]);

            return distances;
        }

        private float adjustSpacing(float distance, float average, PhraseKind kind)
        {
            var (multiplier, equalize) = kind switch
            {
                PhraseKind.Stream => (StreamDistanceMultiplier.Value, ExpoStreams.Value),
                PhraseKind.Burst => (BurstDistanceMultiplier.Value, EqualizeBursts.Value),
                _ => (AimDistanceMultiplier.Value, ExpoJumps.Value),
            };
            return (equalize && average > 0 ? (distance + average) / 2 : distance) * multiplier;
        }

        private void applyReworkedPatterns(OsuBeatmap beatmap, List<ModosuHitObjectGenerationUtils.ObjectPositionInfo> positionInfos, List<Phrase> phrases)
        {
            bool separate = SeparatePatterns.Value;
            bool auto = separate ? AutoRandomizeJumps.Value || AutoRandomizeStreams.Value || AutoRandomizeBursts.Value : AutoRandomizePatterns.Value;
            if (auto)
                PatternSeed.Value ??= seedFromBeatmap(beatmap, "patterns");

            var patternRandom = new Random(PatternSeed.Value ?? 0);
            int sharedMask = AutoRandomizePatterns.Value && !separate ? rollPatternMask(patternRandom) : PatternMask.Value;
            int resolveMask(bool autoCategory, int selectedMask)
            {
                if (!separate)
                    return sharedMask;

                return autoCategory ? rollPatternMask(patternRandom) : selectedMask;
            }

            var jumps = new PatternCycle(resolveMask(AutoRandomizeJumps.Value, JumpPatterns.Value), true);
            var streams = new PatternCycle(resolveMask(AutoRandomizeStreams.Value, StreamPatterns.Value), true);
            var bursts = new PatternCycle(resolveMask(AutoRandomizeBursts.Value, BurstPatterns.Value), true);

            foreach (var phrase in phrases)
            {
                var cycle = phrase.Kind switch
                {
                    PhraseKind.Stream => streams,
                    PhraseKind.Burst => bursts,
                    _ => jumps,
                };
                if (cycle.Patterns.Length == 0 || phrase.End - phrase.Start < (phrase.Kind == PhraseKind.Jump ? 4 : 3))
                    continue;

                var response = cycle.Response;
                cycle.Response = null;
                var pattern = response?.Pattern ?? cycle.Take(auto ? patternRandom : random);
                int repetitions = cycle.Repetitions.GetValueOrDefault(pattern);
                float spacing = ProgressiveSpacing.Value ? 1 + 0.04f * Math.Min(3, repetitions) : 1;
                if (fitReworkedPattern(beatmap, positionInfos, phrase, pattern, response?.Side, spacing) is int side)
                {
                    cycle.Repetitions[pattern] = Math.Min(3, repetitions + 1);
                    if (MirrorResponses.Value && response == null)
                        cycle.Response = (pattern, -side);
                }
            }
        }

        private static int rollPatternMask(Random rng)
        {
            var available = patterns.ToArray();
            rng.Shuffle(available.AsSpan());
            int mask = 0;
            for (int i = rng.Next(1, 4) - 1; i >= 0; i--)
                mask |= available[i].Mask;
            return mask;
        }

        private int? fitReworkedPattern(OsuBeatmap beatmap, List<ModosuHitObjectGenerationUtils.ObjectPositionInfo> positionInfos,
                                        Phrase phrase, Pattern pattern, int? requiredSide, float spacing)
        {
            var objects = beatmap.HitObjects;
            var entry = objects[phrase.Start].Position;
            var originalExit = objects[phrase.End - 1].EndPosition;
            var incoming = phrase.Start > 0 ? entry - objects[phrase.Start - 1].EndPosition : Vector2.Zero;
            var next = phrase.End < objects.Count && objects[phrase.End] is not Spinner ? objects[phrase.End].Position : originalExit;
            var lastObjectOffset = originalExit - objects[phrase.End - 1].Position;
            int count = phrase.End - phrase.Start - 1;
            var steps = new Vector2[count];
            var candidate = new Vector2[count];
            var best = new Vector2[count];
            float mean = 0;
            for (int i = phrase.Start + 1; i < phrase.End; i++)
                mean += positionInfos[i].DistanceFromPrevious;
            mean /= count;

            for (int i = 0; i < count; i++)
                steps[i] = pattern.Steps[i % pattern.Steps.Length] * (Math.Max(1, mean) * spacing / pattern.AverageStep);

            var bounds = OsuPlayfield.BASE_SIZE + (ExtendPlayArea.Value ? new Vector2(40, 30) : Vector2.Zero);
            bool constrain = !InfinitePlayArea.Value || ExtendPlayArea.Value;
            int angleOffset = random.Next(24);
            float bestCost = float.PositiveInfinity;
            int bestSide = 1;

            for (int scaleIndex = 0; scaleIndex < 7; scaleIndex++)
            {
                float scale = 1 - scaleIndex * 0.1f;
                for (int rotation = 0; rotation < 24; rotation++)
                {
                    float angle = (rotation + angleOffset) * MathF.Tau / 24;
                    float cos = MathF.Cos(angle) * scale;
                    float sin = MathF.Sin(angle) * scale;
                    for (int side = 1; side >= -1; side -= 2)
                    {
                        if (requiredSide.HasValue && requiredSide.Value != side)
                            continue;

                        var position = entry;
                        int i = 0;
                        for (; i < count; i++)
                        {
                            var step = steps[i];
                            position += new Vector2(step.X * cos - step.Y * side * sin, step.X * sin + step.Y * side * cos);
                            if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || (constrain && !insidePlayfield(position, bounds)))
                                break;

                            candidate[i] = position;
                        }

                        if (i != count || (constrain && !insidePlayfield(position + lastObjectOffset, bounds)))
                            continue;

                        float exitChange = MathF.Abs(Vector2.Distance(next, position + lastObjectOffset) - Vector2.Distance(next, originalExit));
                        float cost = scaleIndex * 0.35f + 0.25f * turnCost(incoming, candidate[0] - entry) + 0.20f * exitChange / MathF.Max(8, mean);
                        if (cost >= bestCost)
                            continue;

                        bestCost = cost;
                        bestSide = side;
                        candidate.CopyTo(best, 0);
                    }
                }
            }

            if (float.IsPositiveInfinity(bestCost))
                return null;

            for (int i = 0; i < count; i++)
                objects[phrase.Start + i + 1].Position = best[i];

            return bestSide;
        }

        private static bool insidePlayfield(Vector2 position, Vector2 bounds) =>
            position.X >= 0 && position.Y >= 0 && position.X <= bounds.X && position.Y <= bounds.Y;
    }
}
