// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays.Settings;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu.Beatmaps;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Osu.Mods
{
    public class OsuModHalfStream : OsuModBeatmapVariant, IBeatmapVariant
    {
        private static readonly int[] stream_divisors = { 4, 6, 8 };

        public int DefaultTransformationVersion => 2;
        public int LatestTransformationVersion => 2;

        public override string Name => "Streamline";
        public override ModType Type => ModType.DifficultyReduction;
        public override IconUsage? Icon => OsuIcon.ModStreamline;
        public override string Acronym => "HST";
        public override LocalisableString Description => "Thin out long streams.";

        [SettingSource("Minimum stream length", "Auto sets the threshold one note above the map's most common burst length.",
            SettingControlType = typeof(SettingsSlider<int, StreamLengthSlider>))]
        public BindableInt MinimumStreamLength { get; } = new BindableInt
        {
            MinValue = 0,
            MaxValue = 64,
        };

        public override void ResetSettingsToDefaults()
        {
            int version = TransformationVersion.Value;
            base.ResetSettingsToDefaults();
            TransformationVersion.Value = version;
        }

        protected override void ApplyVariant(OsuBeatmap beatmap)
        {
            if (TransformationVersion.Value < 2)
            {
                applyLegacyVariant(beatmap);
                return;
            }

            var objects = beatmap.HitObjects;
            var kept = new List<OsuHitObject>(objects.Count);
            int minimum = MinimumStreamLength.Value > 0 ? MinimumStreamLength.Value : GetAutoMinimum(beatmap);

            for (int start = 0; start < objects.Count;)
            {
                int end = findRunEnd(beatmap, start);
                int? pendingComboOffset = null;

                for (int i = start; i < end; i++)
                {
                    var hitObject = objects[i];
                    if (end - start < minimum || i == end - 1 || (i - start) % 2 == 0)
                    {
                        if (pendingComboOffset.HasValue && !hitObject.NewCombo)
                        {
                            hitObject.NewCombo = true;
                            hitObject.ComboOffset = pendingComboOffset.Value;
                        }

                        pendingComboOffset = null;
                        kept.Add(hitObject);
                    }
                    else if (hitObject.NewCombo)
                        pendingComboOffset = hitObject.ComboOffset;
                }

                start = end;
            }

            beatmap.HitObjects = kept;
        }

        private static void applyLegacyVariant(OsuBeatmap beatmap)
        {
            var objects = beatmap.HitObjects;
            var kept = new List<OsuHitObject>(objects.Count);
            for (int start = 0; start < objects.Count;)
            {
                int end = start + 1;
                if (objects[start] is HitCircle)
                {
                    var timing = beatmap.ControlPointInfo.TimingPointAt(objects[start].StartTime);
                    while (end < objects.Count && objects[end] is HitCircle && beatmap.ControlPointInfo.TimingPointAt(objects[end].StartTime) == timing &&
                           Math.Abs(objects[end].StartTime - objects[end - 1].StartTime - timing.BeatLength / 4) <= 1)
                        end++;
                }

                for (int i = start; i < end; i++)
                {
                    if (end - start < 7 || i == end - 1 || objects[i].NewCombo || (i - start) % 2 == 0)
                        kept.Add(objects[i]);
                }

                start = end;
            }

            beatmap.HitObjects = kept;
        }

        internal static int GetAutoMinimum(IBeatmap beatmap)
        {
            const int min_burst_length = 3;
            const int max_burst_length = 6;
            Span<int> counts = stackalloc int[max_burst_length + 1];
            counts.Clear();

            for (int start = 0; start < beatmap.HitObjects.Count;)
            {
                int end = findRunEnd(beatmap, start);
                int length = end - start;
                if (length >= min_burst_length && length <= max_burst_length)
                    counts[length]++;

                start = end;
            }

            int mostCommon = min_burst_length;
            for (int length = min_burst_length + 1; length <= max_burst_length; length++)
            {
                if (counts[length] > counts[mostCommon])
                    mostCommon = length;
            }

            return mostCommon + 1;
        }

        private static int findRunEnd(IBeatmap beatmap, int start)
        {
            var objects = beatmap.HitObjects;
            int end = start + 1;
            if (end >= objects.Count || !isCircle(objects[start]) || !isCircle(objects[end]))
                return end;

            var controlPoints = beatmap.ControlPointInfo;
            double firstGap = objects[end].StartTime - objects[start].StartTime;
            var previousTiming = controlPoints.TimingPointAt(objects[start].StartTime + firstGap / 2);
            int divisor = findDivisor(firstGap, previousTiming.BeatLength);
            if (divisor == 0)
                return end;

            double previousStep = previousTiming.BeatLength / divisor;
            end++;

            while (end < objects.Count && isCircle(objects[end]))
            {
                double gap = objects[end].StartTime - objects[end - 1].StartTime;
                var timing = controlPoints.TimingPointAt(objects[end - 1].StartTime + gap / 2);
                double step = timing.BeatLength / divisor;
                if (!matchesStep(gap, step))
                {
                    if (ReferenceEquals(timing, previousTiming) || !matchesStep(gap, previousStep))
                        break;

                    divisor = findDivisor(gap, timing.BeatLength);
                    if (divisor == 0)
                        break;

                    step = timing.BeatLength / divisor;
                }

                previousTiming = timing;
                previousStep = step;
                end++;
            }

            return end;
        }

        private static bool isCircle(HitObject hitObject) =>
            hitObject is OsuHitObject ? hitObject is HitCircle : hitObject is not IHasPathWithRepeats and not IHasDuration;

        private static int findDivisor(double gap, double beatLength)
        {
            foreach (int divisor in stream_divisors)
            {
                if (matchesStep(gap, beatLength / divisor))
                    return divisor;
            }

            return 0;
        }

        private static bool matchesStep(double gap, double step) =>
            step > 0 && Math.Abs(gap - step) <= Math.Min(step * 0.12, Math.Clamp(step * 0.1, 3, 10));

        public partial class StreamLengthSlider : RoundedSliderBar<int>
        {
            [Resolved(canBeNull: true)]
            private IBindable<WorkingBeatmap>? beatmap { get; set; }

            private WorkingBeatmap? lastPreview;
            private int? autoMinimum;

            public override LocalisableString TooltipText
            {
                get
                {
                    if (Current.Value != 0)
                        return base.TooltipText;

                    if (beatmap?.Value != lastPreview)
                        refreshAutoMinimum(beatmap?.Value);

                    return autoMinimum is int minimum ? $"Auto ({minimum})" : "Auto";
                }
            }

            private async void refreshAutoMinimum(WorkingBeatmap? working)
            {
                lastPreview = working;
                autoMinimum = null;
                if (working == null || working is DummyWorkingBeatmap)
                    return;

                try
                {
                    int minimum = await Task.Run(() => GetAutoMinimum(working.Beatmap)).ConfigureAwait(false);
                    Schedule(() =>
                    {
                        if (lastPreview == working)
                            autoMinimum = minimum;
                    });
                }
                catch (Exception error)
                {
                    Logger.Error(error, "Streamline could not detect the minimum stream length.");
                }
            }
        }
    }
}
