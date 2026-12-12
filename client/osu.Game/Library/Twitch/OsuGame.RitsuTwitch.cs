// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Library;
using osu.Game.Library.Twitch;
using osu.Game.Overlays.BeatmapListing;
using osu.Game.Screens.Play;

namespace osu.Game
{
    public partial class OsuGame
    {
        private RitsuTwitchController? ritsuTwitch;
        private RitsuCatalogueClient? ritsuTwitchCatalogue;
        private IDisposable? ritsuTwitchBeatmaps;

        /// <summary>
        /// Connects the opt-in Twitch chat requests to the library, the catalogues and the play queue.
        /// Nothing connects unless the player enabled them in settings.
        /// </summary>
        private void loadRitsuTwitch()
        {
            var catalogue = ritsuTwitchCatalogue = new RitsuCatalogueClient();

            ritsuTwitch = new RitsuTwitchController(
                new RitsuTwitchIrcSource(),
                findRitsuTwitchInstalled,
                (id, token) => catalogue.GetBeatmapSetByBeatmapIdAsync(id, token),
                (id, token) => catalogue.GetBeatmapSetAsync(id, token),
                hash => RitsuQueue.Snapshot().Any(item => item.Hash == hash),
                (hash, viewer) => ResolveRitsuQueueBeatmap(hash) is { } map && RitsuQueue.Add(map, viewer),
                set => BeatmapDownloader.Download(set, LocalConfig.GetBindable<bool>(OsuSetting.PreferNoVideo).Value),
                () => Ruleset.Value.OnlineID,
                text => postRitsuNotice(text),
                () => ScreenStack.CurrentScreen is Player,
                action => Schedule(action),
                LocalConfig.GetBindable<bool>(OsuSetting.RitsuTwitchEnabled),
                LocalConfig.GetBindable<string>(OsuSetting.RitsuTwitchChannel),
                LocalConfig.GetBindable<bool>(OsuSetting.RitsuTwitchAutoAdd),
                LocalConfig.GetBindable<string>(OsuSetting.RitsuTwitchBlockedUsers),
                new RitsuTwitchRules(
                    LocalConfig.GetBindable<bool>(OsuSetting.RitsuTwitchQueueOpen),
                    LocalConfig.GetBindable<int>(OsuSetting.RitsuTwitchQueueLimit),
                    LocalConfig.GetBindable<int>(OsuSetting.RitsuTwitchViewerLimit),
                    LocalConfig.GetBindable<double>(OsuSetting.RitsuTwitchStarMinimum),
                    LocalConfig.GetBindable<double>(OsuSetting.RitsuTwitchStarMaximum)));

            Dependencies.CacheAs(ritsuTwitch);

            // A new beatmap set fills the hashes of pending requests, and may be queued (auto add).
            ritsuTwitchBeatmaps = Dependencies.Get<RealmAccess>().RegisterForNotifications(
                realm => realm.All<BeatmapSetInfo>().Where(s => !s.DeletePending),
                (_, changes) =>
                {
                    if (changes != null)
                        Schedule(() => ritsuTwitch?.BeatmapsInstalled());
                });
        }

        private RitsuTwitchInstalled? findRitsuTwitchInstalled(int beatmapId)
        {
            var map = BeatmapManager.QueryBeatmap(b => b.OnlineID == beatmapId && !b.Hidden);

            if (map == null || !RitsuBeatmapQueue.IsAvailable(map) || map.BeatmapSet == null)
                return null;

            return new RitsuTwitchInstalled(map.MD5Hash, map.BeatmapSet.OnlineID, $"{map.Metadata.Title} [{map.DifficultyName}]", map.StarRating);
        }

        // Notices held back during gameplay are shown once the play is over (see screenPushed and screenExited).
        private void flushRitsuTwitchNotices() => ritsuTwitch?.FlushNotices();

        private void disposeRitsuTwitch()
        {
            ritsuTwitchBeatmaps?.Dispose();
            ritsuTwitch?.Dispose();
            ritsuTwitchCatalogue?.Dispose();
        }
    }
}
