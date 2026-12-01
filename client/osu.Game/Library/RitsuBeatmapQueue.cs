// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Beatmaps;

namespace osu.Game.Library
{
    internal sealed record RitsuQueueItem(string Hash, string Title);

    // Accessed on the update thread, including after navigation to Song Select.
    internal sealed class RitsuBeatmapQueue
    {
        private readonly List<RitsuQueueItem> items = new List<RitsuQueueItem>();

        public event Action? Changed;

        /// <summary>
        /// Whether the queue is being played: after a play of <see cref="Current"/>, Song Select selects the next difficulty.
        /// </summary>
        public bool Running { get; private set; }

        /// <summary>
        /// The hash of the difficulty taken from the queue while it runs, until the next one is taken.
        /// </summary>
        public string? Current { get; private set; }

        public int Count => items.Count;

        public RitsuQueueItem[] Snapshot() => items.ToArray();

        public bool Contains(BeatmapInfo? beatmap) => beatmap != null && items.Any(item => item.Hash == beatmap.MD5Hash);

        public bool CanAdd(BeatmapInfo? beatmap) => IsAvailable(beatmap) && !Contains(beatmap);

        public bool Add(BeatmapInfo beatmap)
        {
            if (!CanAdd(beatmap))
                return false;

            items.Add(createItem(beatmap));
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Puts the difficulty first in the queue, moving it there if it is already queued.
        /// </summary>
        public bool AddNext(BeatmapInfo beatmap)
        {
            if (!IsAvailable(beatmap))
                return false;

            int index = items.FindIndex(item => item.Hash == beatmap.MD5Hash);
            if (index == 0)
                return false;

            if (index > 0)
                items.RemoveAt(index);

            items.Insert(0, createItem(beatmap));
            Changed?.Invoke();
            return true;
        }

        public bool Remove(string hash)
        {
            if (items.RemoveAll(item => item.Hash == hash) == 0)
                return false;

            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Takes a difficulty out of the queue to play it now. While the queue runs, it becomes <see cref="Current"/>.
        /// </summary>
        public bool Take(string hash)
        {
            int index = items.FindIndex(item => item.Hash == hash);
            if (index < 0)
                return false;

            items.RemoveAt(index);
            if (Running)
                Current = hash;
            Changed?.Invoke();
            return true;
        }

        public bool Move(string hash, int direction)
        {
            int from = items.FindIndex(item => item.Hash == hash);
            return from >= 0 && MoveTo(hash, from + direction);
        }

        public bool MoveTo(string hash, int index)
        {
            int from = items.FindIndex(item => item.Hash == hash);
            if (from < 0 || index < 0 || index >= items.Count || index == from)
                return false;

            var item = items[from];
            items.RemoveAt(from);
            items.Insert(index, item);
            Changed?.Invoke();
            return true;
        }

        public bool Shuffle(Random random)
        {
            if (items.Count < 2)
                return false;

            var previous = items.ToArray();
            do
            {
                for (int i = items.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (items[i], items[j]) = (items[j], items[i]);
                }
            } while (items.SequenceEqual(previous));

            Changed?.Invoke();
            return true;
        }

        public bool Clear()
        {
            if (items.Count == 0 && !Running)
                return false;

            items.Clear();
            stop();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Starts playing the queue from its first available difficulty.
        /// </summary>
        public bool Start(Func<string, BeatmapInfo?> resolve, Action<BeatmapInfo> select)
        {
            Running = true;
            if (SelectNext(resolve, select))
                return true;

            Stop();
            return false;
        }

        public void Stop()
        {
            if (!Running)
                return;

            stop();
            Changed?.Invoke();
        }

        private void stop()
        {
            Running = false;
            Current = null;
        }

        /// <summary>
        /// Whether a play of the given difficulty should advance the running queue.
        /// </summary>
        public bool ShouldAdvanceAfterPlaying(BeatmapInfo? played) => Running && played != null && played.MD5Hash == Current;

        public bool SelectNext(Func<string, BeatmapInfo?> resolve, Action<BeatmapInfo> select)
        {
            while (items.Count > 0)
            {
                var item = items[0];
                var beatmap = resolve(item.Hash);

                if (IsAvailable(beatmap))
                {
                    // the difficulty leaves the queue only once it is selected.
                    select(beatmap!);
                    items.Remove(item);
                    if (Running)
                        Current = item.Hash;
                    Changed?.Invoke();
                    return true;
                }

                items.RemoveAt(0);
            }

            // the queue is finished.
            stop();
            Changed?.Invoke();
            return false;
        }

        private static RitsuQueueItem createItem(BeatmapInfo beatmap) => new RitsuQueueItem(beatmap.MD5Hash, $"{beatmap.Metadata.Title} [{beatmap.DifficultyName}]");

        internal static bool IsAvailable(BeatmapInfo? beatmap) =>
            beatmap is { Hidden: false, BeatmapSet: { DeletePending: false, Protected: false } }
            && !string.IsNullOrEmpty(beatmap.MD5Hash);
    }
}
