// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using osu.Framework.Platform;
using osu.Framework.Statistics;

namespace osu.Game.Performance
{
    internal sealed partial class RitsuFrameProfiler
    {
        public static readonly TimeSpan DefaultSegmentLength = TimeSpan.FromSeconds(60);
        public static readonly TimeSpan DefaultMaximumDuration = TimeSpan.FromHours(2);
        public const long DEFAULT_MAXIMUM_BYTES = 2L * 1024 * 1024 * 1024;

        // Two buffers of this size are kept while recording (roughly 40 MiB in total).
        private const int continuous_capacity = 100_000;
        private const double flush_fill = 0.75;
        private const int spikes_per_segment = 50;
        private const int kept_spikes = 200;
        private const int kept_gc_pauses = 100;
        private const int kept_operations = 100;
        private const int memory_points = 4000;

        /// <summary>
        /// Records until <see cref="Stop"/> is called or a safety cap is reached. Frames are written to compressed segment files,
        /// and <c>report.html</c> is rewritten after every segment so an interrupted session still has a report.
        /// </summary>
        public Task<string> StartContinuous(Action<Action> schedule, TimeSpan? segmentLength = null, TimeSpan? maximumDuration = null,
                                            long? maximumBytes = null, int capacity = continuous_capacity, bool spikesOnly = false,
                                            Action<FrameProfileSegment>? inspectSegment = null)
        {
            if (!CanStart)
                return Task.FromResult("A frame capture or export is already running.");

            IsContinuous = true;
            var task = runContinuous(schedule, segmentLength ?? DefaultSegmentLength, maximumDuration ?? DefaultMaximumDuration,
                maximumBytes ?? DEFAULT_MAXIMUM_BYTES, capacity, spikesOnly, inspectSegment);
            running = task;
            return task;
        }

        private async Task<string> runContinuous(Action<Action> schedule, TimeSpan segmentLength, TimeSpan maximumDuration, long maximumBytes, int capacity,
                                                 bool spikesOnly, Action<FrameProfileSegment>? inspectSegment)
        {
            screenMarks.Clear();
            var current = capture = new FrameProfileCapture(capacity, capacity);
            var session = new ContinuousSession(current.StartTimestamp, createMetadata(), segmentLength, maximumDuration, maximumBytes);
            session.Screens.Add(new ScreenMark(current.StartTimestamp, label));
            string name = $"{(spikesOnly ? "spikes" : "continuous")}-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}";
            using var process = Process.GetCurrentProcess();

            try
            {
                var dir = storage.GetStorageForDirectory(name);
                var memory = new List<MemorySample>();
                long segmentStart = current.StartTimestamp;
                int segmentIndex = 0;
                int flushThreshold = (int)(capacity * flush_fill);

                await Task.Delay(1).ConfigureAwait(false);

                while (true)
                {
                    bool active = current.IsActive;
                    memory.Add(sampleMemory(process));
                    while (screenMarks.TryDequeue(out var mark))
                        session.Screens.Add(mark);

                    if (Stopwatch.GetElapsedTime(current.StartTimestamp) >= maximumDuration)
                        session.StopReason = $"Stopped at the {maximumDuration.TotalMinutes:0}-minute safety cap.";
                    else if (session.BytesWritten >= maximumBytes)
                        session.StopReason = $"Stopped at the {maximumBytes / (1024 * 1024)} MiB safety cap.";

                    bool last = !active || session.StopReason != null;

                    if (last || current.PendingFrames >= flushThreshold || current.PendingOperations >= flushThreshold
                        || Stopwatch.GetElapsedTime(segmentStart) >= segmentLength)
                    {
                        var phases = spikesOnly ? null : new List<SegmentWritePhase>(5);
                        var checkpoint = spikesOnly ? default : ExportCheckpoint.Take();
                        // the frames are read in place and their storage is reused for the next segment, so writing a segment
                        // does not allocate large arrays that would themselves cause collections (and stay around during gameplay).
                        using var segment = last ? FrameProfileSegment.FromSnapshot(current.Snapshot()) : current.DrainSegment();
                        long segmentEnd = Stopwatch.GetTimestamp();
                        inspectSegment?.Invoke(segment);
                        int index = ++segmentIndex;
                        if (phases == null)
                        {
                            writeSpikeSegment(dir, session, segment, memory, segmentEnd, index);
                        }
                        else
                        {
                            recordWritePhase(session, phases, "Drain", ref checkpoint);
                            string file = $"segment-{index:0000}.json.gz";
                            using (var stream = dir.GetStream(file, FileAccess.Write, FileMode.CreateNew))
                            {
                                encodeSegment(stream, session, segment, memory, segmentEnd, index);
                                recordWritePhase(session, phases, "EncodeAndWriteGzip", ref checkpoint);
                            }
                            recordWritePhase(session, phases, "CloseFile", ref checkpoint);
                            long bytes = new FileInfo(dir.GetFullPath(file)).Length;
                            session.BytesWritten += bytes;
                            session.Memory.AddRange(memory);
                            session.Segments.Add(summariseSegment(session, index, file, bytes, segment, segmentEnd));
                            recordWritePhase(session, phases, "Summarise", ref checkpoint);
                            session.Finished = last;
                            writeContinuousReport(dir, session, segmentEnd);
                            recordWritePhase(session, phases, "PublishReport", ref checkpoint);
                            File.AppendAllText(dir.GetFullPath("segment-writes.jsonl"),
                                JsonSerializer.Serialize(new { Segment = index, Final = last, Phases = phases }) + "\n");
                        }
                        segmentStart = segmentEnd;
                        memory.Clear();

                        if (last)
                            break;
                    }

                    await Task.Delay(500).ConfigureAwait(false);
                }

                string message;
                if (spikesOnly)
                {
                    writeSpikeSummary(dir, session);
                    message = $"Draw spike profile saved to {dir.GetFullPath("summary.json")} ({session.DrawSpikes} spikes).";
                }
                else
                    message = $"Continuous frame profile saved to {dir.GetFullPath("report.html")} ({session.Segments.Count} segments).";
                return session.StopReason == null ? message : $"{session.StopReason} {message}";
            }
            finally
            {
                current.Dispose();
                schedule(() => capture = null);
            }
        }

        private static void recordWritePhase(ContinuousSession session, List<SegmentWritePhase> phases, string name, ref ExportCheckpoint start)
        {
            var end = ExportCheckpoint.Take();
            double at(long ticks) => (ticks - session.StartTimestamp) * 1000.0 / Stopwatch.Frequency;
            phases.Add(new SegmentWritePhase(name, at(start.Timestamp), at(end.Timestamp), end.AllocatedBytes - start.AllocatedBytes,
                end.Gen0 - start.Gen0, end.Gen1 - start.Gen1, end.Gen2 - start.Gen2, end.GcPauseMs - start.GcPauseMs));
            start = end;
        }

        private static void encodeSegment(Stream stream, ContinuousSession session, FrameProfileSegment snapshot, List<MemorySample> memory,
                                          long segmentEnd, int index)
        {
            var screens = session.ScreensBetween(snapshot.StartTimestamp, segmentEnd);

            using var gzip = new GZipStream(stream, CompressionLevel.Fastest, leaveOpen: true);
            JsonSerializer.Serialize(gzip, new
            {
                SchemaVersion = 2,
                Segment = index,
                CaptureStartTimestamp = session.StartTimestamp,
                Screens = screens,
                Trace = new
                {
                    snapshot.StartTimestamp,
                    snapshot.Frequency,
                    snapshot.Frames,
                    snapshot.Operations,
                    snapshot.DroppedFrames,
                    snapshot.DroppedOperations,
                },
                Memory = memory,
            });
        }

        private static SegmentSummary summariseSegment(ContinuousSession session, int index, string file, long bytes, FrameProfileSegment snapshot, long segmentEnd)
        {
            double frequency = snapshot.Frequency;
            double ms(long ticks) => ticks * 1000 / frequency;
            double at(long timestamp) => ms(timestamp - session.StartTimestamp);
            double elapsed(in FrameProfileFrame f) => ms(f.End - f.Start);

            var frames = snapshot.Frames.AsSpan();
            var operations = snapshot.Operations.AsSpan();

            // per thread: frame times in a pooled array (the frames are read in place, without grouping copies).
            var counts = new Dictionary<string, int>();
            foreach (ref readonly var f in frames)
                counts[f.Thread] = counts.GetValueOrDefault(f.Thread) + 1;

            var threads = new List<ThreadSummary>(counts.Count);
            foreach (var (thread, count) in counts.OrderBy(c => c.Key, StringComparer.Ordinal))
            {
                double[] times = ArrayPool<double>.Shared.Rent(count);
                int n = 0, overBudget = 0;
                double gc = 0;
                long allocated = 0;

                foreach (ref readonly var f in frames)
                {
                    if (f.Thread != thread)
                        continue;

                    double time = elapsed(f);
                    times[n++] = time;
                    if (f.BudgetMs > 0 && time > f.BudgetMs)
                        overBudget++;
                    gc += f.GcMs;
                    allocated += f.AllocatedBytes;
                }

                var sorted = times.AsSpan(0, n);
                sorted.Sort();
                threads.Add(new ThreadSummary(thread, n, percentile(sorted, 0.5), percentile(sorted, 0.95), percentile(sorted, 0.99), sorted[^1], overBudget, gc, allocated));
                ArrayPool<double>.Shared.Return(times);
            }

            string describe(ReadOnlySpan<FrameProfileOperation> all, in FrameProfileFrame frame, bool sameThread)
            {
                // the three longest timed operations overlapping the frame, on its thread or on the others.
                var longest = new List<FrameProfileOperation>(3);

                foreach (ref readonly var o in all)
                {
                    if (o.Value != null || o.Start >= frame.End || o.Start + o.Duration <= frame.Start || (o.ManagedThreadId == frame.ManagedThreadId) != sameThread)
                        continue;

                    int position = -1;
                    for (int j = 0; j < longest.Count; j++)
                    {
                        if (longest[j].Duration < o.Duration)
                        {
                            position = j;
                            break;
                        }
                    }

                    if (position < 0 && longest.Count < 3)
                        longest.Add(o);
                    else if (position >= 0)
                    {
                        longest.Insert(position, o);
                        if (longest.Count > 3)
                            longest.RemoveAt(3);
                    }
                }

                return string.Join(", ", longest.Select(o => $"{o.Name} {ms(o.Duration):0.##} ms"));
            }

            // the frames furthest over budget, kept in a small list instead of sorting every frame.
            var worst = new List<int>(spikes_per_segment + 1);
            double excess(in FrameProfileFrame f) => elapsed(f) - f.BudgetMs;

            for (int i = 0; i < frames.Length; i++)
            {
                ref readonly var f = ref frames[i];
                if (f.BudgetMs <= 0 || elapsed(f) <= f.BudgetMs)
                    continue;

                if (worst.Count == spikes_per_segment && excess(frames[worst[^1]]) >= excess(f))
                    continue;

                int position = 0;
                while (position < worst.Count && excess(frames[worst[position]]) >= excess(f))
                    position++;

                worst.Insert(position, i);
                if (worst.Count > spikes_per_segment)
                    worst.RemoveAt(worst.Count - 1);
            }

            foreach (int i in worst)
            {
                ref readonly var f = ref frames[i];
                session.Spikes.Add(new Spike(at(f.Start), index, f.Thread, f.FrameIndex, elapsed(f), f.BudgetMs, f.WorkMs, f.SchedulerMs, f.SleepMs,
                    f.SwapMs, f.GcMs, f.AllocatedBytes, session.ScreenAt(f.Start), describe(operations, f, true), describe(operations, f, false)));
            }

            session.Spikes.Sort((a, b) => (b.ElapsedMs - b.BudgetMs).CompareTo(a.ElapsedMs - a.BudgetMs));
            if (session.Spikes.Count > kept_spikes)
                session.Spikes.RemoveRange(kept_spikes, session.Spikes.Count - kept_spikes);

            foreach (ref readonly var operation in operations)
            {
                if (operation.Value is long value)
                {
                    session.Counters.TryGetValue(operation.Name, out var counter);
                    session.Counters[operation.Name] = new CounterStat(counter.Samples + 1, counter.Sum + value, value);
                    continue;
                }

                session.Operations.TryGetValue(operation.Name, out var stat);
                bool longest = operation.Duration > stat.MaxTicks;
                session.Operations[operation.Name] = new OperationStat(stat.Calls + 1, stat.TotalTicks + operation.Duration,
                    longest ? operation.Duration : stat.MaxTicks, longest ? at(operation.Start) : stat.MaxAtMs,
                    longest ? session.ScreenAt(operation.Start) : stat.MaxScreen);
            }

            var screens = session.ScreensBetween(snapshot.StartTimestamp, segmentEnd);
            var screenTimes = screens.Select((s, i) => (s.Screen, Ms: ms((i + 1 < screens.Count ? screens[i + 1].Timestamp : segmentEnd) - s.Timestamp)))
                                     .GroupBy(s => s.Screen).Select(g => new ScreenTime(g.Key, g.Sum(s => s.Ms))).OrderByDescending(s => s.Ms).ToArray();

            return new SegmentSummary(index, file, bytes, at(snapshot.StartTimestamp), at(segmentEnd), screenTimes.FirstOrDefault()?.Screen ?? "none",
                screenTimes, frames.Length, operations.Length, snapshot.DroppedFrames, snapshot.DroppedOperations, threads.ToArray());
        }

        private static double percentile(ReadOnlySpan<double> sorted, double p) => sorted.Length == 0 ? 0 : sorted[Math.Max(0, (int)Math.Ceiling(p * sorted.Length) - 1)];

        private void writeContinuousReport(Storage dir, ContinuousSession session, long now)
        {
            double ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

            var gcPauses = session.Memory.Zip(session.Memory.Skip(1), (a, b) => new GcPause(ms(b.Timestamp - session.StartTimestamp),
                                      b.TotalGcPauseMs - a.TotalGcPauseMs, b.Gen0 - a.Gen0, b.Gen1 - a.Gen1, b.Gen2 - a.Gen2, session.ScreenAt(b.Timestamp)))
                                  .Where(p => p.PauseMs > 0).ToList();

            int step = Math.Max(1, session.Memory.Count / memory_points);
            var summary = new
            {
                SchemaVersion = 2,
                Metadata = session.Metadata,
                InProgress = !session.Finished,
                session.StopReason,
                DurationMs = ms(now - session.StartTimestamp),
                Limits = new
                {
                    SegmentSeconds = session.SegmentLength.TotalSeconds,
                    MaximumMinutes = session.MaximumDuration.TotalMinutes,
                    MaximumBytes = session.MaximumBytes,
                },
                session.BytesWritten,
                session.Segments,
                session.Spikes,
                GcPauseTotalMs = gcPauses.Sum(p => p.PauseMs),
                GcPauses = gcPauses.OrderByDescending(p => p.PauseMs).Take(kept_gc_pauses),
                Operations = session.Operations.Select(o => new
                {
                    Name = o.Key,
                    o.Value.Calls,
                    TotalMs = ms(o.Value.TotalTicks),
                    MaxMs = ms(o.Value.MaxTicks),
                    o.Value.MaxAtMs,
                    o.Value.MaxScreen,
                }).OrderByDescending(o => o.TotalMs).Take(kept_operations),
                Counters = session.Counters.Select(c => new { Name = c.Key, c.Value.Samples, c.Value.Sum, c.Value.Last }).OrderBy(c => c.Name),
                Memory = session.Memory.Where((_, i) => i % step == 0).Select(m => new
                {
                    TimeMs = ms(m.Timestamp - session.StartTimestamp),
                    ManagedMiB = m.ManagedBytes / 1048576.0,
                    WorkingSetMiB = m.WorkingSetBytes / 1048576.0,
                }),
            };

            string json = JsonSerializer.Serialize(summary);
            replaceFile(dir, "summary.json", json);
            replaceFile(dir, "report.html", continuous_report_header + json + continuous_report_footer);
        }

        private static void replaceFile(Storage dir, string file, string contents)
        {
            string path = dir.GetFullPath(file);
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, contents);
            File.Move(temporary, path, true);
        }

        private sealed class ContinuousSession
        {
            public readonly long StartTimestamp;
            public readonly object Metadata;
            public readonly TimeSpan SegmentLength;
            public readonly TimeSpan MaximumDuration;
            public readonly long MaximumBytes;
            public readonly List<ScreenMark> Screens = new List<ScreenMark>();
            public readonly List<SegmentSummary> Segments = new List<SegmentSummary>();
            public readonly List<Spike> Spikes = new List<Spike>();
            public readonly List<MemorySample> Memory = new List<MemorySample>();
            public readonly Dictionary<string, OperationStat> Operations = new Dictionary<string, OperationStat>();
            public readonly Dictionary<string, CounterStat> Counters = new Dictionary<string, CounterStat>();
            public long BytesWritten;
            public int DrawSpikes;
            public long DroppedFrames;
            public long DroppedOperations;
            public string? StopReason;
            public bool Finished;

            public ContinuousSession(long startTimestamp, object metadata, TimeSpan segmentLength, TimeSpan maximumDuration, long maximumBytes)
            {
                StartTimestamp = startTimestamp;
                Metadata = metadata;
                SegmentLength = segmentLength;
                MaximumDuration = maximumDuration;
                MaximumBytes = maximumBytes;
            }

            public string ScreenAt(long timestamp)
            {
                string result = Screens[0].Screen;

                foreach (var mark in Screens)
                {
                    if (mark.Timestamp > timestamp)
                        break;

                    result = mark.Screen;
                }

                return result;
            }

            public List<ScreenMark> ScreensBetween(long start, long end)
            {
                var result = new List<ScreenMark> { new ScreenMark(start, ScreenAt(start)) };
                result.AddRange(Screens.Where(s => s.Timestamp > start && s.Timestamp < end));
                return result;
            }
        }

        private sealed record SegmentSummary(int Index, string File, long Bytes, double StartMs, double EndMs, string Screen, ScreenTime[] Screens,
                                             int Frames, int Operations, int DroppedFrames, int DroppedOperations, ThreadSummary[] Threads);

        private readonly record struct SegmentWritePhase(string Name, double StartMs, double EndMs, long AllocatedBytes, int Gen0, int Gen1, int Gen2, double GcPauseMs);

        private readonly record struct ExportCheckpoint(long Timestamp, long AllocatedBytes, int Gen0, int Gen1, int Gen2, double GcPauseMs)
        {
            public static ExportCheckpoint Take() => new ExportCheckpoint(Stopwatch.GetTimestamp(), GC.GetAllocatedBytesForCurrentThread(),
                GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), GC.GetTotalPauseDuration().TotalMilliseconds);
        }

        private sealed record ScreenTime(string Screen, double Ms);

        private sealed record ThreadSummary(string Thread, int Frames, double P50Ms, double P95Ms, double P99Ms, double MaxMs, int OverBudget,
                                            double GcMs, long AllocatedBytes);

        private sealed record Spike(double TimeMs, int Segment, string Thread, ulong FrameIndex, double ElapsedMs, double BudgetMs, double WorkMs,
                                    double SchedulerMs, double SleepMs, double SwapMs, double GcMs, long AllocatedBytes, string Screen,
                                    string Operations, string OtherThreads);

        private sealed record GcPause(double TimeMs, double PauseMs, int Gen0, int Gen1, int Gen2, string Screen);

        private readonly record struct OperationStat(int Calls, long TotalTicks, long MaxTicks, double MaxAtMs, string? MaxScreen);

        private readonly record struct CounterStat(int Samples, long Sum, long Last);

        private const string continuous_report_header = """
            <!doctype html><html lang="en"><meta charset="utf-8"><title>Ritsu continuous frame profile</title>
            <style>
              body{font:15px system-ui;max-width:1200px;margin:2rem auto;padding:0 1rem;background:#15141c;color:#eee}
              table{width:100%;border-collapse:collapse;margin-bottom:1rem}td,th{padding:.3rem .5rem;text-align:left;border-bottom:1px solid #444;vertical-align:top}
              canvas{width:100%;height:220px;background:#201f2b}select{font:inherit}.warn{color:#f8b26c}
            </style>
            <h1>Ritsu continuous frame profile</h1><p id="meta"></p><p id="state"></p>
            <h2>Segments</h2><p>Each segment is a compressed trace file in this folder. Screen is where the segment spent most of its time.</p>
            <table id="segments"></table>
            <h2>Spikes</h2><p>The worst frames over budget across the whole session, by time over budget. Operations are instrumented calls overlapping the frame.</p>
            <label>Thread <select id="thread"><option value="">All</option></select></label>
            <canvas id="spikechart" width="1200" height="220"></canvas><table id="spikes"></table>
            <h2>GC pauses</h2><p id="gc"></p><table id="gcs"></table>
            <h2>Operations</h2><p>Instrumented operations across all segments, by total time.</p><table id="ops"></table>
            <h2>Memory</h2><p>Managed heap (violet) and process working set (cyan), MiB.</p><canvas id="memory" width="1200" height="220"></canvas>
            <h2>Counters</h2><table id="counters"></table>
            <script type="application/json" id="data">
            """;

        private const string continuous_report_footer = """
            </script><script>
            const d=JSON.parse(document.getElementById('data').textContent),$=id=>document.getElementById(id);
            const fmt=n=>Number(n).toFixed(2),clock=ms=>{const s=Math.floor(ms/1000);return Math.floor(s/60)+':'+String(s%60).padStart(2,'0');};
            function table(id,heads,rows){
              const el=$(id);el.replaceChildren();
              for(const [i,r] of [heads,...rows].entries()){const tr=el.insertRow();for(const cell of r){const c=document.createElement(i?'td':'th');c.textContent=cell;tr.append(c);}}
            }
            const m=d.Metadata;
            $('meta').textContent=`Build ${m.Build??'unknown'} · ${m.OS} · ${m.LogicalProcessors} logical processors · ${m.Renderer} renderer · update limit ${m.UpdateLimitHz??'unlimited'} Hz`;
            $('state').textContent=`${d.InProgress?'Recording in progress (report updated after each segment). ':''}${d.StopReason??''} Duration ${clock(d.DurationMs)}, ${d.Segments.length} segments, ${(d.BytesWritten/1048576).toFixed(1)} MiB written.`;
            if(d.InProgress||d.StopReason)$('state').className='warn';
            table('segments',['#','Start','Length','Screen','Frames','Over budget','Worst p99 ms','Max ms','GC ms','Dropped'],d.Segments.map(s=>{
              const worst=s.Threads.reduce((a,t)=>t.P99Ms>a.P99Ms?t:a,{P99Ms:0,Thread:'—'});
              return [s.Index,clock(s.StartMs),clock(s.EndMs-s.StartMs),s.Screens.map(x=>x.Screen+' '+clock(x.Ms)).join(', '),s.Frames,
                s.Threads.reduce((a,t)=>a+t.OverBudget,0),fmt(worst.P99Ms)+' ('+worst.Thread+')',fmt(Math.max(0,...s.Threads.map(t=>t.MaxMs))),
                fmt(s.Threads.reduce((a,t)=>a+t.GcMs,0)),s.DroppedFrames+s.DroppedOperations];
            }));
            for(const t of new Set(d.Spikes.map(s=>s.Thread)))$('thread').add(new Option(t,t));
            function plot(id,series){
              const canvas=$(id),ctx=canvas.getContext('2d'),w=canvas.width,h=canvas.height,end=Math.max(1,d.DurationMs);
              ctx.clearRect(0,0,w,h);let max=1;for(const [,p] of series)for(const [,v] of p)max=Math.max(max,v);
              for(const [color,points,dots] of series){
                ctx.strokeStyle=ctx.fillStyle=color;ctx.beginPath();let first=true;
                for(const [x,y] of points){const a=x/end*w,b=h-15-y/max*(h-30);if(dots)ctx.fillRect(a-2,b-2,4,4);else if(first)ctx.moveTo(a,b);else ctx.lineTo(a,b);first=false;}
                if(!dots)ctx.stroke();
              }
              ctx.fillStyle='#ddd';ctx.fillText(fmt(max),6,12);ctx.fillText(clock(end),w-40,h-4);
            }
            function showSpikes(){
              const thread=$('thread').value,s=d.Spikes.filter(x=>!thread||x.Thread===thread);
              plot('spikechart',[['#ad90ff',s.map(x=>[x.TimeMs,x.ElapsedMs]),true]]);
              table('spikes',['Time','Seg','Screen','Thread','Elapsed ms','Budget ms','Work','Scheduler','Wait','Swap','GC','Operations','Other threads'],
                s.map(x=>[clock(x.TimeMs),x.Segment,x.Screen,x.Thread,...[x.ElapsedMs,x.BudgetMs,x.WorkMs,x.SchedulerMs,x.SleepMs,x.SwapMs,x.GcMs].map(fmt),x.Operations||'—',x.OtherThreads||'—']));
            }
            $('thread').onchange=showSpikes;showSpikes();
            $('gc').textContent=`Total GC pause ${fmt(d.GcPauseTotalMs)} ms, sampled every 500 ms. Largest intervals:`;
            table('gcs',['Time','Pause ms','Gen0','Gen1','Gen2','Screen'],d.GcPauses.map(p=>[clock(p.TimeMs),fmt(p.PauseMs),p.Gen0,p.Gen1,p.Gen2,p.Screen]));
            table('ops',['Operation','Calls','Total ms','Max ms','Longest at','Screen'],d.Operations.map(o=>[o.Name,o.Calls,fmt(o.TotalMs),fmt(o.MaxMs),clock(o.MaxAtMs),o.MaxScreen??'—']));
            plot('memory',[['#ad90ff',d.Memory.map(x=>[x.TimeMs,x.ManagedMiB])],['#75d6e3',d.Memory.map(x=>[x.TimeMs,x.WorkingSetMiB])]]);
            table('counters',['Counter','Samples','Sum','Latest'],d.Counters.map(c=>[c.Name,c.Samples,c.Sum,c.Last]));
            </script></html>
            """;
    }
}
