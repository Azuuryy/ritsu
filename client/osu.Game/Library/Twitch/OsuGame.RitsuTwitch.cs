// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.IO;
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
        private RitsuTwitchAccount? ritsuTwitchAccount;
        private RitsuTwitchChatSender? ritsuTwitchSender;
        private RitsuTwitchReplier? ritsuTwitchReplier;

        /// <summary>
        /// Connects the opt-in Twitch chat requests to the library, the catalogues and the play queue.
        /// Nothing connects unless the player enabled them in settings.
        /// </summary>
        private void loadRitsuTwitch()
        {
            var catalogue = ritsuTwitchCatalogue = new RitsuCatalogueClient();

            // The sign-in is kept in Ritsu's own data, like the library: never in a linked osu!lazer folder.
            var dataStorage = Storage is OsuStorage osuStorage ? Host.GetStorage(osuStorage.DefaultStoragePath) : Storage;
            var auth = new RitsuTwitchAuth(RitsuTwitchEndpoints.CLIENT_ID, null, new RitsuTwitchFileTokenStore(dataStorage));
            var account = ritsuTwitchAccount = new RitsuTwitchAccount(auth, LocalConfig.GetBindable<bool>(OsuSetting.RitsuTwitchEnabled), action => Schedule(action));

            // Signed out, the typed channel is read anonymously; signed in, the account's own chat is read over EventSub.
            var anonymous = new RitsuTwitchIrcSource();
            var accountChat = new RitsuTwitchEventSubSource(auth);
            var sender = ritsuTwitchSender = new RitsuTwitchChatSender(auth);

            ritsuTwitch = new RitsuTwitchController(
                new RitsuTwitchChatRouter(anonymous, accountChat, account.SignedIn),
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
                    LocalConfig.GetBindable<double>(OsuSetting.RitsuTwitchStarMaximum)),
                signedIn: account.SignedIn);

            // Replies in the signed-in account's chat, only when the player turns them on.
            ritsuTwitchReplier = new RitsuTwitchReplier(ritsuTwitch.Requests, LocalConfig.GetBindable<bool>(OsuSetting.RitsuTwitchReplies), account.SignedIn, sender.Send);

            Dependencies.CacheAs(ritsuTwitch);
            Dependencies.CacheAs(account);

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
            ritsuTwitchReplier?.Dispose();
            ritsuTwitch?.Dispose();
            ritsuTwitchSender?.Dispose();
            ritsuTwitchAccount?.Dispose();
            ritsuTwitchCatalogue?.Dispose();
        }
    }
}
