"""Summarise a Ritsu continuous frame recording per screen.

Usage: python tools/Analyze-FrameCapture.py <continuous-... folder> [--json out.json]

For every screen label (the screen, plus background work such as the Max PP worker) and every thread
(Update, Draw, Input, Audio), reports the frame count, average FPS, p50/p95/p99 frame time in ms,
the "1% low" and "0.1% low" FPS (1000 / the average frame time of the slowest 1% and 0.1% of frames), the "p95 FPS" (1000 / p95 frame time), the maximum FPS (1000 / the frame time of the fastest 5% of frames), the share of frames over budget,
the managed allocations per frame, and, per screen, the managed heap, working set and GC pauses sampled while it was shown.
"""
import glob
import gzip
import json
import math
import os
import statistics
import sys
from bisect import bisect_left, bisect_right
from collections import Counter, defaultdict


def load(folder):
    frames, screens, memory, frequency = [], [], [], None

    # a 30-second capture (schema 1) has one trace.json and no screen marks.
    single = os.path.join(folder, 'trace.json')
    if os.path.exists(single):
        with open(single, encoding='utf-8') as f:
            data = json.load(f)
        trace = data['Trace']
        memory = [dict(m, Gen0=m.get('Gen0', 0), Gen2=m.get('Gen2', 0)) for m in data.get('Memory') or []]
        return trace['Frames'], [(trace['StartTimestamp'], 'capture')], memory, trace['Frequency'], trace['StartTimestamp']

    for path in sorted(glob.glob(os.path.join(folder, 'segment-*.json.gz'))):
        with gzip.open(path, 'rt', encoding='utf-8') as f:
            data = json.load(f)
        trace = data['Trace']
        if frequency is None:
            origin = data.get('CaptureStartTimestamp', trace['StartTimestamp'])
        frequency = trace['Frequency']
        frames.extend(trace['Frames'])
        screens.extend(data.get('Screens') or [])
        memory.extend(data.get('Memory') or [])
    if frequency is None:
        sys.exit(f'No segment-*.json.gz in {folder}')
    marks = sorted({(s['Timestamp'], s['Screen']) for s in screens})
    return frames, marks, memory, frequency, origin


def screen_at(marks, timestamp):
    # marks are sorted; binary search for the last mark at or before timestamp.
    lo, hi, result = 0, len(marks) - 1, marks[0][1] if marks else 'none'
    while lo <= hi:
        mid = (lo + hi) // 2
        if marks[mid][0] <= timestamp:
            result = marks[mid][1]
            lo = mid + 1
        else:
            hi = mid - 1
    return result


def percentile(sorted_values, fraction):
    if not sorted_values:
        return 0.0
    index = min(len(sorted_values) - 1, max(0, int(round(fraction * (len(sorted_values) - 1)))))
    return sorted_values[index]


def delivery_metrics(delivery, ms):
    result = {'publication_to_draw_ms': ms(delivery['Read'] - delivery['Published']),
              'draw_to_present_return_ms': ms(delivery['Presented'] - delivery['Read']),
              'skipped_publications_total': delivery['TotalSkippedPublications']}
    batch = delivery['Input']
    result.update(applied_inputs=batch['Applied'], filtered_inputs=batch['Filtered'], sampled_inputs=batch['Sampled'])
    if batch['SampleId']:
        result['sample_id'] = batch['SampleId']
        result['receipt_to_update_ms'] = ms(batch['Consumed'] - batch['Received'])
        result['receipt_to_present_return_ms'] = ms(delivery['Presented'] - batch['Received'])
    return result


def report_writes(folder, frames, marks, origin, ms):
    path = os.path.join(folder, 'segment-writes.jsonl')
    if not os.path.exists(path):
        return None

    with open(path, encoding='utf-8') as stream:
        exports = [json.loads(line) for line in stream if line.endswith('\n')]
    phases = [phase for export in exports if not export['Final'] for phase in export['Phases']]
    phases.sort(key=lambda phase: phase['StartMs'])
    ends = [phase['EndMs'] for phase in phases]
    for frame in frames:
        thread = frame['Thread']
        if thread not in ('Draw', 'Update') or screen_at(marks, frame['Start']) != 'SoloPlayer':
            continue
        start, end = ms(frame['Start'] - origin), ms(frame['End'] - origin)
        index = bisect_right(ends, start)
        while index < len(phases) and phases[index]['StartMs'] < end:
            peaks = phases[index].setdefault('GameplayFrameMaxMs', {})
            peaks[thread] = max(peaks.get(thread, 0), end - start)
            index += 1

    if phases:
        print('\n| Export phase | Runs | Median ms | Median writer MiB allocated | GC pause total ms | Worst overlapping gameplay Draw / Update ms |')
        print('|---|---:|---:|---:|---:|---:|')
        groups = {}
        for phase in phases:
            groups.setdefault(phase['Name'], []).append(phase)
        for name, entries in groups.items():
            duration = statistics.median(p['EndMs'] - p['StartMs'] for p in entries)
            allocated = statistics.median(p['AllocatedBytes'] for p in entries) / 1048576
            pauses = sum(p['GcPauseMs'] for p in entries)
            peaks = [max(p.get('GameplayFrameMaxMs', {}).get(thread, 0) for p in entries) for thread in ('Draw', 'Update')]
            draw, update = (f'{peak:.2f}' if peak else 'n/a' for peak in peaks)
            print(f'| {name} | {len(entries)} | {duration:.2f} | {allocated:.2f} | {pauses:.2f} | {draw} / {update} |')

    return exports


def report_spike_capture(folder, output):
    files = sorted(glob.glob(os.path.join(folder, 'spikes-*.json.gz')))
    summary_path = os.path.join(folder, 'summary.json')
    summary = {}
    if os.path.isfile(summary_path):
        with open(summary_path, encoding='utf-8') as stream:
            summary = json.load(stream)
    if not files and summary.get('Mode') != 'DrawSpikes':
        return False

    threshold = summary.get('ThresholdMs', 8)
    spikes = []
    for file in files:
        with gzip.open(file, 'rt', encoding='utf-8') as stream:
            segment = json.load(stream)
        trace = segment['Trace']
        ms = lambda ticks: ticks * 1000.0 / trace['Frequency']
        marks = [(mark['Timestamp'], mark['Screen']) for mark in segment['Screens']]
        update_frames = [frame for frame in trace['Frames'] if frame['Thread'] == 'Update']
        update_starts = [frame['Start'] for frame in update_frames]
        update_ends = [frame['End'] for frame in update_frames]
        for frame in trace['Frames']:
            duration = ms(frame['End'] - frame['Start'])
            if frame['Thread'] != 'Draw' or duration < threshold:
                continue
            spike = dict(time_s=ms(frame['Start'] - segment['CaptureStartTimestamp']) / 1000,
                         screen=screen_at(marks, frame['Start']), frame_ms=duration, swap_ms=frame['SwapMs'],
                         gc_ms=frame['GcMs'], phases={p['Name']: ms(p['End'] - p['Start']) for p in frame.get('DrawPhases', [])})
            spike['unfocused'] = frame.get('Unfocused', False)
            if frame.get('Delivery'):
                spike['delivery'] = delivery_metrics(frame['Delivery'], ms)
            first = bisect_right(update_ends, frame['Start'])
            last = bisect_left(update_starts, frame['End'], lo=first)
            update = max(update_frames[first:last], key=lambda f: f['End'] - f['Start'], default=None)
            if update:
                operations = [o for o in trace.get('Operations', []) if o['ManagedThreadId'] == update['ManagedThreadId']
                              and o['Start'] < update['End'] and o['Start'] + o['Duration'] >= update['Start']]
                slowest = sorted((o for o in operations if o['Duration'] > 0), key=lambda o: o['Duration'], reverse=True)[:3]
                spike['update'] = dict(frame_ms=ms(update['End'] - update['Start']), gc_ms=update['GcMs'],
                                       operations=[dict(name=o['Name'], ms=ms(o['Duration'])) for o in slowest],
                                       phases={p['Name']: {'ms': ms(p['End'] - p['Start']), 'allocated_bytes': p.get('AllocatedBytes', 0)}
                                               for p in update.get('UpdatePhases', [])})
                catch_up = [o['Value'] for o in operations if o['Name'] == 'Gameplay.CatchUpUpdates' and o.get('Value') is not None]
                if catch_up:
                    spike['update']['catch_up_steps'] = max(catch_up)
            spikes.append(spike)

    print(f"{len(spikes)} Draw spikes >= {threshold:g} ms. Showing up to 30, longest first.")
    if spikes:
        print('| Time s | Screen | Draw ms | Swap ms | GC ms | Draw phases (ms) | Overlapping Update |')
        print('|---:|---|---:|---:|---:|---|---|')
        for spike in sorted(spikes, key=lambda s: s['frame_ms'], reverse=True)[:30]:
            phases = ', '.join(f'{name} {value:.2f}' for name, value in spike['phases'].items())
            update = spike.get('update')
            context = ''
            if update:
                notes = [f"{update['frame_ms']:.2f} ms (GC {update['gc_ms']:.2f} ms)"]
                if 'catch_up_steps' in update:
                    notes.append(f"{update['catch_up_steps']} gameplay steps")
                notes.extend(f"{name} {phase['ms']:.2f} ms" for name, phase in update['phases'].items())
                notes.extend(f"{o['name']} {o['ms']:.2f} ms" for o in update['operations'])
                context = ', '.join(notes)
            print(f"| {spike['time_s']:.3f} | {spike['screen']} | {spike['frame_ms']:.2f} | {spike['swap_ms']:.2f} | {spike['gc_ms']:.2f} | {phases} | {context} |")
    if output:
        with open(output, 'w', encoding='utf-8') as stream:
            json.dump({'summary': summary, 'draw_spikes': spikes}, stream, indent=2)
    return True


def histogram_percentiles(histogram):
    count = histogram.total()
    if not count:
        return {}
    targets = [(name, math.ceil(fraction * count)) for name, fraction in (('p95_ms', .95), ('p99_ms', .99), ('p999_ms', .999))]
    result, seen = {}, 0
    for value, occurrences in sorted(histogram.items()):
        seen += occurrences
        while targets and seen >= targets[0][1]:
            name, _ = targets.pop(0)
            result[name] = value / 1000
        if not targets:
            break
    return result


def report_gameplay(folder, output):
    paths = sorted(glob.glob(os.path.join(folder, 'segment-*.json.gz')))
    if not paths:
        sys.exit('Gameplay statistics require complete continuous segments.')

    metadata = {}
    summary_path = os.path.join(folder, 'summary.json')
    if os.path.isfile(summary_path):
        with open(summary_path, encoding='utf-8-sig') as stream:
            metadata = json.load(stream).get('Metadata', {})
    focused = 'Focused' if 'Focused' in metadata else 'Focused or unreported'

    groups = defaultdict(lambda: {'times': Counter(), 'seconds': 0., 'over8': 0, 'over167': 0, 'allocated': 0, 'pause_ms': 0.})
    latency = defaultdict(Counter)
    input_batches = Counter()
    last_complete_gc = None
    private_peak = working_peak = skipped = 0
    first_memory = previous_memory = None
    live_after_last_gen2 = None
    marks = []
    dropped_frames = dropped_operations = 0
    for path in paths:
        with gzip.open(path, 'rt', encoding='utf-8') as stream:
            segment = json.load(stream)
        trace = segment['Trace']
        frequency = trace['Frequency']
        ms = lambda ticks: ticks * 1000 / frequency
        dropped_frames += trace.get('DroppedFrames', 0)
        dropped_operations += trace.get('DroppedOperations', 0)
        for mark in segment.get('Screens', []):
            label = mark['Screen'].split(' + ')[0]
            if not marks or marks[-1][1] != label:
                marks.append((mark['Timestamp'], label))
        times = [timestamp for timestamp, _ in marks]
        for frame in trace['Frames']:
            i = bisect_right(times, frame['Start']) - 1
            if i < 0:
                continue
            start, screen = marks[i]
            if screen.endswith('PlayerLoader'):
                phase = 'Loading'
            elif screen in ('SoloPlayer', 'ReplayPlayer'):
                phase = 'Entry' if frame['Start'] - start < 2 * frequency else 'Gameplay'
            else:
                continue
            focus = 'Unfocused' if frame.get('Unfocused') else focused
            stats = groups[phase, focus, frame['Thread']]
            duration = ms(frame['End'] - frame['Start'])
            stats['times'][round(duration * 1000)] += 1
            stats['seconds'] += duration / 1000
            stats['over8'] += duration > 8
            stats['over167'] += duration > 16.7
            stats['allocated'] += frame['AllocatedBytes']
            stats['pause_ms'] += frame['GcMs']
            if phase == 'Gameplay' and not frame.get('Unfocused') and frame.get('Delivery'):
                delivery = delivery_metrics(frame['Delivery'], ms)
                skipped = max(skipped, delivery['skipped_publications_total'])
                if delivery['applied_inputs'] or delivery['filtered_inputs']:
                    input_batches['observed_batches'] += 1
                    input_batches['grouped_batches'] += delivery['applied_inputs'] > 1
                    for key in ('applied_inputs', 'filtered_inputs', 'sampled_inputs'):
                        input_batches[key] += delivery[key]
                for key, value in delivery.items():
                    if key.endswith('_ms'):
                        latency[key][round(value * 1000)] += 1
        for point in segment.get('Memory', []):
            first_memory = first_memory or point
            private_peak = max(private_peak, point.get('PrivateBytes', 0))
            working_peak = max(working_peak, point.get('WorkingSetBytes', 0))
            if previous_memory and point.get('Gen2', 0) > previous_memory.get('Gen2', 0):
                live_after_last_gen2 = point.get('LiveAfterGcBytes')
                last_complete_gc = point['Timestamp']
            previous_memory = point

    rows = []
    print('| Phase | Focus | Thread | Frames | Frame coverage (s) | p95 / p99 / p99.9 (ms) | >8 / >16.7 per min | Max ms |')
    print('|---|---|---|---:|---:|---:|---:|---:|')
    for (phase, focus, thread), stats in sorted(groups.items()):
        timings = stats.pop('times')
        minutes = stats['seconds'] / 60
        if minutes <= 0:
            continue
        row = dict(phase=phase, focus=focus, thread=thread, frames=timings.total(), max_ms=max(timings) / 1000,
                   over8_per_minute=stats['over8'] / minutes, over167_per_minute=stats['over167'] / minutes,
                   **histogram_percentiles(timings), **stats)
        rows.append(row)
        print(f"| {phase} | {focus} | {thread} | {row['frames']} | {row['seconds']:.2f} | {row['p95_ms']:.2f} / {row['p99_ms']:.2f} / {row['p999_ms']:.2f} | "
              f"{row['over8_per_minute']:.2f} / {row['over167_per_minute']:.2f} | {row['max_ms']:.2f} |")
    delivery = {key: dict(samples=values.total(), **histogram_percentiles(values)) for key, values in latency.items()}
    for key, values in delivery.items():
        print(f"{key}: p95 {values['p95_ms']:.2f} ms ({values['samples']} samples)")
    if input_batches:
        print(f"Observed input batches: {input_batches['observed_batches']} ({input_batches['grouped_batches']} grouped, "
              f"{input_batches['filtered_inputs']} inputs filtered)")
    memory = dict(private_peak_bytes=private_peak or None, working_set_peak_bytes=working_peak or None,
                  live_bytes_after_last_gen2=live_after_last_gen2, last_gen2_observed_timestamp=last_complete_gc)
    collections = {f'gen{n}': previous_memory[f'Gen{n}'] - first_memory[f'Gen{n}'] for n in range(3)
                   if first_memory and f'Gen{n}' in first_memory and f'Gen{n}' in previous_memory}
    print(f'Dropped frames/operations: {dropped_frames}/{dropped_operations}')
    if output:
        with open(output, 'w', encoding='utf-8') as stream:
            json.dump(dict(metadata=metadata, phases=rows, delivery=delivery, observed_input_batches=input_batches, skipped_publications_sampled_total=skipped,
                           memory=memory, gc_collections_session=collections, dropped_frames=dropped_frames,
                           dropped_operations=dropped_operations), stream, indent=2)


def main():
    folder = sys.argv[1]
    out = sys.argv[sys.argv.index('--json') + 1] if '--json' in sys.argv else None
    if '--gameplay' in sys.argv:
        report_gameplay(folder, out)
        return
    if report_spike_capture(folder, out):
        return
    frames, marks, memory, frequency, origin = load(folder)
    ms = lambda ticks: ticks * 1000.0 / frequency

    # time spent under each label, from consecutive marks, so a screen shown several times is not credited with the time in between.
    end = max(f['End'] for f in frames)
    time_on = {}
    for (start, label), (next_start, _) in zip(marks, marks[1:] + [(end, None)]):
        time_on[label] = time_on.get(label, 0.0) + ms(max(0, next_start - start))

    groups = {}
    for f in frames:
        key = (screen_at(marks, f['Start']), f['Thread'])
        groups.setdefault(key, []).append(f)

    rows = []
    for (screen, thread), items in sorted(groups.items()):
        durations = sorted(ms(f['End'] - f['Start']) for f in items)
        span = time_on.get(screen) or ms(max(f['End'] for f in items) - min(f['Start'] for f in items)) or 1
        over = sum(1 for f in items if f['BudgetMs'] > 0 and ms(f['End'] - f['Start']) > f['BudgetMs'])
        p95 = percentile(durations, 0.95)

        # "1% low" and "0.1% low" FPS: the frame rate over the slowest 1% and 0.1% of frames (1000 / their average frame time).
        def low(fraction):
            count = max(1, int(len(durations) * fraction))
            return 1000.0 / statistics.fmean(durations[-count:])
        # the fastest 5% of frames, so that a few near-empty frames do not dominate.
        fastest = percentile(durations, 0.05)
        rows.append({
            'screen': screen, 'thread': thread, 'frames': len(items),
            'avg_fps': len(items) * 1000.0 / span,
            'p50_ms': percentile(durations, 0.50), 'p95_ms': p95, 'p99_ms': percentile(durations, 0.99), 'max_ms': durations[-1],
            'p95_fps': 1000.0 / p95 if p95 > 0 else 0, 'max_fps': 1000.0 / fastest if fastest > 0 else 0,
            'low_1_fps': low(0.01), 'low_01_fps': low(0.001),
            'over_budget': over / len(items),
            'alloc_kb_per_frame': statistics.fmean(f['AllocatedBytes'] for f in items) / 1024,
            'gc_ms': sum(f['GcMs'] for f in items),
        })

    memory_rows = {}
    mark_times = [timestamp for timestamp, _ in marks]
    for a, b in zip(memory, memory[1:]):
        screen = screen_at(marks, b['Timestamp'])
        m = memory_rows.setdefault(screen, {'managed': [], 'live': [], 'working': [], 'private': [], 'cpu': [], 'pause': 0.0, 'gen0': 0, 'gen2': 0})
        m['managed'].append(b['ManagedBytes'] / 1048576)
        if 'LiveAfterGcBytes' in b:
            m['live'].append(b['LiveAfterGcBytes'] / 1048576)
        m['working'].append(b['WorkingSetBytes'] / 1048576)
        if 'PrivateBytes' in b:
            m['private'].append(b['PrivateBytes'] / 1048576)
        elapsed = (b['Timestamp'] - a['Timestamp']) / frequency
        if (elapsed > 0 and 'ProcessCpuTicks' in a and 'ProcessCpuTicks' in b
                and bisect_right(mark_times, a['Timestamp']) == bisect_right(mark_times, b['Timestamp'])):
            cpu_seconds = (b['ProcessCpuTicks'] - a['ProcessCpuTicks']) / 10_000_000
            m['cpu'].append((cpu_seconds, elapsed))
        m['pause'] += b['TotalGcPauseMs'] - a['TotalGcPauseMs']
        m['gen0'] += b['Gen0'] - a['Gen0']
        m['gen2'] += b['Gen2'] - a['Gen2']

    print('| Screen | Thread | Frames | Avg FPS | 1% low | 0.1% low | p50 ms | p95 ms | p99 ms | Max ms | p95 FPS | Max FPS | Over budget | KB alloc/frame |')
    print('|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|')
    for r in rows:
        if r['thread'] not in ('Update', 'Draw') and r['frames'] < 50:
            continue
        print(f"| {r['screen']} | {r['thread']} | {r['frames']} | {r['avg_fps']:.0f} | {r['low_1_fps']:.0f} | {r['low_01_fps']:.0f} | {r['p50_ms']:.2f} | {r['p95_ms']:.2f} | {r['p99_ms']:.2f} | {r['max_ms']:.1f} | "
              f"{r['p95_fps']:.0f} | {r['max_fps']:.0f} | {r['over_budget']:.1%} | {r['alloc_kb_per_frame']:.1f} |")

    print()
    print('| Screen | Managed MiB (avg / max) | Live after GC MiB (avg / max) | Working set MiB (avg / max) | Private MiB (avg / max) | CPU cores (avg / max) | GC pause ms | Gen0 / Gen2 |')
    print('|---|---:|---:|---:|---:|---:|---:|---:|')
    memory_summary = {}
    for screen, m in sorted(memory_rows.items()):
        summary = {'gc_pause_ms': m['pause'], 'gen0': m['gen0'], 'gen2': m['gen2']}
        columns = []
        for metric in ('managed', 'live', 'working', 'private'):
            samples = m[metric]
            average, peak = (statistics.fmean(samples), max(samples)) if samples else (None, None)
            summary[f'{metric}_avg'], summary[f'{metric}_max'] = average, peak
            columns.append(f'{average:.0f} / {peak:.0f}' if samples else 'n/a')
        cpu = m['cpu']
        average, peak = (sum(used for used, _ in cpu) / sum(elapsed for _, elapsed in cpu),
                         max(used / elapsed for used, elapsed in cpu)) if cpu else (None, None)
        summary['cpu_cores_avg'], summary['cpu_cores_max'] = average, peak
        columns.append(f'{average:.2f} / {peak:.2f}' if cpu else 'n/a')
        print(f"| {screen} | {' | '.join(columns)} | {m['pause']:.0f} | {m['gen0']} / {m['gen2']} |")
        memory_summary[screen] = summary

    exports = report_writes(folder, frames, marks, origin, ms)
    if out:
        result = {'frames': rows, 'memory': memory_summary}
        if exports is not None:
            result['segment_writes'] = exports
        with open(out, 'w', encoding='utf-8') as f:
            json.dump(result, f, indent=2)


if __name__ == '__main__':
    main()
