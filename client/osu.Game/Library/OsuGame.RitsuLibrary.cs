// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Game.Beatmaps;
using osu.Game.Library;
using osu.Game.Offline;
using osu.Game.Screens;
using osu.Game.Screens.Select;

namespace osu.Game
{
    public partial class OsuGame
    {
        private readonly RitsuBeatmapQueue ritsuQueue = new RitsuBeatmapQueue();

        internal void QueueRitsuBeatmap(BeatmapInfo beatmap) => ritsuQueue.Add(beatmap);

        internal RitsuBeatmapQueue RitsuQueue => ritsuQueue;

        internal BeatmapInfo? ResolveRitsuQueueBeatmap(string hash)
        {
            var map = BeatmapManager.QueryBeatmap(b => b.MD5Hash == hash && !b.Hidden);
            return RitsuBeatmapQueue.IsAvailable(map) ? map : null;
        }

        internal WorkingBeatmap GetRitsuQueueWorkingBeatmap(BeatmapInfo map) => BeatmapManager.GetWorkingBeatmap(map);

        /// <summary>
        /// Selects a queued difficulty in Song Select. It stays in the queue.
        /// </summary>
        internal void SelectRitsuQueueItem(SongSelect select, string hash)
        {
            var map = ResolveRitsuQueueBeatmap(hash);
            if (map != null)
                select.SelectQueuedBeatmap(map);
            else
                postRitsuNotice("This queued difficulty is unavailable.");
        }

        /// <summary>
        /// Takes a queued difficulty out of the queue and plays it now.
        /// </summary>
        internal void PlayRitsuQueueItemNow(SongSelect select, string hash)
        {
            var map = ResolveRitsuQueueBeatmap(hash);
            if (map == null)
            {
                postRitsuNotice("This queued difficulty is unavailable.");
                return;
            }

            ritsuQueue.Take(hash);
            select.StartQueuedBeatmap(map);
        }

        internal void SelectNextRitsuQueueItem(SongSelect select)
        {
            if (!ritsuQueue.SelectNext(ResolveRitsuQueueBeatmap, select.SelectQueuedBeatmap))
                postRitsuNotice("No queued difficulties are available in this library.");
        }

        internal void QueueRitsuBeatmapNext(BeatmapInfo beatmap) => ritsuQueue.AddNext(beatmap);

        /// <summary>
        /// Adds the selected difficulty to the play queue from a shortcut, and says what happened.
        /// </summary>
        internal void AddSelectionToRitsuQueue(BeatmapInfo beatmap, bool next)
        {
            string name = $"{beatmap.Metadata.Title} [{beatmap.DifficultyName}]";

            if (!RitsuBeatmapQueue.IsAvailable(beatmap))
                postRitsuNotice("This difficulty can't be queued.");
            else if (next)
                postRitsuNotice(ritsuQueue.AddNext(beatmap) ? $"{name} plays next." : $"{name} already plays next.");
            else
                postRitsuNotice(ritsuQueue.Add(beatmap) ? $"Added {name} to the play queue." : $"{name} is already in the play queue.");
        }

        /// <summary>
        /// Plays the queue: the first difficulty starts now, and each play of a queued difficulty selects the next one.
        /// </summary>
        internal void StartRitsuQueue(SongSelect select)
        {
            if (!ritsuQueue.Start(ResolveRitsuQueueBeatmap, select.StartQueuedBeatmap))
                postRitsuNotice("No queued difficulties are available in this library.");
        }

        /// <summary>
        /// Called when Song Select is shown again after a play: selects the next difficulty of a running queue.
        /// </summary>
        internal void AdvanceRitsuQueueAfterPlay(SongSelect select, BeatmapInfo? played)
        {
            if (!ritsuQueue.ShouldAdvanceAfterPlaying(played))
                return;

            if (ritsuQueue.SelectNext(ResolveRitsuQueueBeatmap, select.SelectQueuedBeatmap))
                postRitsuNotice($"Up next from the queue: {select.BeatmapForQueue.Value.BeatmapInfo.Metadata.Title} [{select.BeatmapForQueue.Value.BeatmapInfo.DifficultyName}]. Press Enter to play.");
            else
                postRitsuNotice("Play queue finished.");
        }

        private void nextRitsuQueueItem()
        {
            withRitsuSongSelect(SelectNextRitsuQueueItem);
        }
    }
}
