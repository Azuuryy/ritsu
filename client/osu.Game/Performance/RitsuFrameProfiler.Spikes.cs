// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using osu.Framework.Platform;
using osu.Framework.Statistics;

namespace osu.Game.Performance
{
    internal sealed partial class RitsuFrameProfiler
    {
        private const int spike_context_ms = 10;

        private static void writeSpikeSegment(Storage dir, ContinuousSession session, FrameProfileSegment segment, List<MemorySample> memory, long segmentEnd, int index)
        {
            session.DroppedFrames += segment.DroppedFrames;
            session.DroppedOperations += segment.DroppedOperations;
            using var selected = SelectDrawSpikes(segment, out int spikeCount);
            if (selected == null)
                return;

            string file = $"spikes-{index:0000}.json.gz";
            using (var stream = dir.GetStream(file, FileAccess.Write, FileMode.CreateNew))
                encodeSegment(stream, session, selected, memory, segmentEnd, index);

            session.DrawSpikes += spikeCount;
            session.BytesWritten += new FileInfo(dir.GetFullPath(file)).Length;
        }

        private static void writeSpikeSummary(Storage dir, ContinuousSession session) => replaceFile(dir, "summary.json", JsonSerializer.Serialize(new
        {
            Mode = "DrawSpikes",
            session.Metadata,
            ProcessId = Environment.ProcessId,
            CaptureStartTimestamp = session.StartTimestamp,
            Frequency = Stopwatch.Frequency,
            DurationMs = Stopwatch.GetElapsedTime(session.StartTimestamp).TotalMilliseconds,
            ThresholdMs = FrameProfileCapture.SLOW_DRAW_THRESHOLD_MS,
            ContextMs = spike_context_ms,
            session.DrawSpikes,
            session.DroppedFrames,
            session.DroppedOperations,
            session.BytesWritten,
            session.StopReason,
        }));

        internal static FrameProfileSegment? SelectDrawSpikes(FrameProfileSegment segment, out int spikeCount)
        {
            spikeCount = 0;
            long context = segment.Frequency * spike_context_ms / 1000;
            var windows = new List<(long Start, long End)>();
            foreach (var frame in segment.Frames)
            {
                if (frame.Thread != "Draw" || (frame.End - frame.Start) * 1000.0 / segment.Frequency < FrameProfileCapture.SLOW_DRAW_THRESHOLD_MS)
                    continue;

                spikeCount++;
                long start = frame.Start - context;
                long end = frame.End + context;
                if (windows.Count > 0 && windows[^1].End >= start)
                    windows[^1] = (windows[^1].Start, Math.Max(windows[^1].End, end));
                else
                    windows.Add((start, end));
            }

            if (windows.Count == 0)
                return null;

            var frames = new List<FrameProfileFrame>();
            foreach (var frame in segment.Frames)
            {
                if (overlaps(frame.Start, frame.End))
                    frames.Add(frame);
            }

            var operations = new List<FrameProfileOperation>();
            foreach (var operation in segment.Operations)
            {
                if (overlaps(operation.Start, operation.Start + operation.Duration))
                    operations.Add(operation);
            }

            return new FrameProfileSegment(segment.StartTimestamp, segment.Frequency, frames.ToArray(), operations.ToArray(),
                segment.DroppedFrames, segment.DroppedOperations);

            bool overlaps(long start, long end)
            {
                int lo = 0, hi = windows.Count;
                while (lo < hi)
                {
                    int mid = lo + (hi - lo) / 2;
                    if (windows[mid].End < start)
                        lo = mid + 1;
                    else
                        hi = mid;
                }

                return lo < windows.Count && windows[lo].Start <= end;
            }
        }
    }
}
