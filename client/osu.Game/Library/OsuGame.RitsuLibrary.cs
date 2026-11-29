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

        internal void SelectRitsuQueueItem(SongSelect select, string hash)
        {
            var map = ResolveRitsuQueueBeatmap(hash);
            if (map != null)
                select.SelectQueuedBeatmap(map);
            else
                postRitsuNotice("This queued difficulty is unavailable.");

            ritsuQueue.Remove(hash);
        }

        internal void SelectNextRitsuQueueItem(SongSelect select)
        {
            if (!ritsuQueue.SelectNext(ResolveRitsuQueueBeatmap, select.SelectQueuedBeatmap))
                postRitsuNotice("No queued difficulties are available in this library.");
        }

        private void nextRitsuQueueItem()
        {
            withRitsuSongSelect(SelectNextRitsuQueueItem);
        }
    }
}
