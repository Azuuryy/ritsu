// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Game.Library.Twitch;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTwitchControllerTest
    {
        private static readonly DateTimeOffset start = new DateTimeOffset(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);

        [Test]
        public void NoConnectionWhenDisabled()
        {
            var h = new Harness();

            h.Create(enabled: false, channel: "streamer");

            Assert.That(h.Chat.Connected, Is.Empty);
        }

        [Test]
        public void NoConnectionWithoutValidChannel()
        {
            var h = new Harness();

            h.Create(enabled: true, channel: "x");
            h.Channel.Value = string.Empty;
            h.Channel.Value = "bad name!";

            Assert.That(h.Chat.Connected, Is.Empty);
        }

        [Test]
        public void ConnectsToNormalisedChannelWhenEnabled()
        {
            var h = new Harness();

            h.Create(enabled: true, channel: "#Streamer");

            Assert.That(h.Chat.Connected, Is.EqualTo(new[] { "streamer" }));
        }

        [Test]
        public void ChangingChannelClearsRequestsAndReconnects()
        {
            var h = new Harness();
            h.Installed[75] = new RitsuTwitchInstalled("hash75", 1, "Song");
            h.Create(enabled: true, channel: "first");

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/b/75"));
            Assert.That(h.Controller.Requests.Pending, Has.Count.EqualTo(1));

            h.Channel.Value = "second";

            Assert.That(h.Controller.Requests.Pending, Is.Empty);
            Assert.That(h.Chat.Connected, Is.EqualTo(new[] { "first", "second" }));
        }

        [Test]
        public void DisablingDisconnectsAndClears()
        {
            var h = new Harness();
            h.Installed[75] = new RitsuTwitchInstalled("hash75", 1, "Song");
            h.Create(enabled: true, channel: "streamer");

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/b/75"));
            Assert.That(h.Controller.Requests.Pending, Has.Count.EqualTo(1));

            h.Enabled.Value = false;

            Assert.That(h.Chat.Disconnects, Is.GreaterThan(0));
            Assert.That(h.Controller.Requests.Pending, Is.Empty);
            Assert.That(h.Chat.Connected, Has.Count.EqualTo(1));
        }

        [Test]
        public void AutoAddQueuesInstalledOnly()
        {
            var h = new Harness();
            h.Installed[75] = new RitsuTwitchInstalled("hash75", 1, "Installed song");
            h.Sets.Add(SetWith(2, "Missing song", 76));
            h.Create(enabled: true, channel: "streamer", autoAdd: true);

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/b/75"));
            h.Chat.Raise(Message("bob", "https://osu.ppy.sh/b/76"));

            Assert.That(h.Added, Is.EqualTo(new[] { "hash75" }));
            Assert.That(h.Downloads, Is.Empty);
            Assert.That(h.Controller.Requests.Pending.Select(r => r.BeatmapId), Is.EqualTo(new[] { 76 }));

            // the missing difficulty is installed later: it is queued and removed, with no download started.
            h.Installed[76] = new RitsuTwitchInstalled("hash76", 2, "Missing song");
            h.Controller.BeatmapsInstalled();

            Assert.That(h.Added, Is.EqualTo(new[] { "hash75", "hash76" }));
            Assert.That(h.Controller.Requests.Pending, Is.Empty);
            Assert.That(h.Downloads, Is.Empty);
        }

        [Test]
        public void AcceptQueuesAndRemovesRequest()
        {
            var h = new Harness();
            h.Sets.Add(SetWith(2, "Missing song", 76));
            h.Create(enabled: true, channel: "streamer");

            h.Chat.Raise(Message("bob", "https://osu.ppy.sh/b/76"));
            h.Installed[76] = new RitsuTwitchInstalled("hash76", 2, "Missing song");
            h.Controller.BeatmapsInstalled();

            Assert.That(h.Added, Is.Empty, "auto add is off: the request waits for Accept");
            Assert.That(h.Controller.Requests.Pending, Has.Count.EqualTo(1));

            h.Controller.Accept(76);

            Assert.That(h.Added, Is.EqualTo(new[] { "hash76" }));
            Assert.That(h.Controller.Requests.Pending, Is.Empty);
        }

        [Test]
        public void DownloadFetchesSetFromCatalogueAndNeverQueues()
        {
            var h = new Harness();
            var set = SetWith(2, "Missing song", 76);
            h.Sets.Add(set);
            h.Create(enabled: true, channel: "streamer");

            h.Chat.Raise(Message("bob", "https://osu.ppy.sh/b/76"));
            h.Controller.Download(76);

            Assert.That(h.Downloads, Is.EqualTo(new[] { set }));
            Assert.That(h.Added, Is.Empty);
            Assert.That(h.Controller.Requests.Pending, Has.Count.EqualTo(1));
        }

        [Test]
        public void SetLinkPicksHighestStarOfCurrentRuleset()
        {
            var h = new Harness { Ruleset = 0 };
            h.Sets.Add(new APIBeatmapSet
            {
                OnlineID = 500,
                Title = "Set",
                Beatmaps = new[]
                {
                    Difficulty(201, 0, 3.5),
                    Difficulty(202, 0, 5.1),
                    Difficulty(203, 1, 9.0),
                }
            });
            h.Create(enabled: true, channel: "streamer");

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/s/500"));

            Assert.That(h.Controller.Requests.Pending.Select(r => r.BeatmapId), Is.EqualTo(new[] { 202 }));
        }

        [Test]
        public void NotificationsWaitForGameplay()
        {
            var h = new Harness();
            h.Installed[75] = new RitsuTwitchInstalled("hash75", 1, "Song");
            h.Create(enabled: true, channel: "streamer");
            h.InGameplay = true;

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/b/75"));
            Assert.That(h.Posts, Is.Empty);

            h.InGameplay = false;
            h.Controller.FlushNotices();

            Assert.That(h.Posts, Has.Count.EqualTo(1));
        }

        [Test]
        public void SetLinkPicksHighestStarInRange()
        {
            var h = new Harness { Ruleset = 0 };
            h.StarMaximum.Value = 6;
            h.Sets.Add(new APIBeatmapSet
            {
                OnlineID = 500,
                Title = "Set",
                Beatmaps = new[]
                {
                    Difficulty(201, 0, 3.5),
                    Difficulty(202, 0, 5.1),
                    Difficulty(203, 0, 7.0),
                }
            });
            h.Create(enabled: true, channel: "streamer");

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/s/500"));

            Assert.That(h.Controller.Requests.Pending.Select(r => r.BeatmapId), Is.EqualTo(new[] { 202 }));
        }

        [Test]
        public void SetWithNoDifficultyInRangeIsRejected()
        {
            var h = new Harness { Ruleset = 0 };
            h.StarMinimum.Value = 4;
            h.StarMaximum.Value = 8;
            h.Sets.Add(new APIBeatmapSet
            {
                OnlineID = 500,
                Title = "Set",
                Beatmaps = new[] { Difficulty(201, 0, 3.5), Difficulty(202, 0, 9.0) }
            });
            h.Create(enabled: true, channel: "streamer");

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/s/500"));

            Assert.That(h.Controller.Requests.Pending, Is.Empty);
            Assert.That(h.Rejections, Is.EqualTo(new[] { ("alice", RitsuTwitchRejection.StarRating) }));
        }

        [Test]
        public void InstalledDifficultyOutsideStarRangeIsRejected()
        {
            var h = new Harness();
            h.StarMinimum.Value = 3;
            h.Installed[75] = new RitsuTwitchInstalled("hash75", 1, "Song", 2.0);
            h.Create(enabled: true, channel: "streamer", autoAdd: true);

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(h.Added, Is.Empty);
            Assert.That(h.Controller.Requests.Pending, Is.Empty);
            Assert.That(h.Rejections, Is.EqualTo(new[] { ("alice", RitsuTwitchRejection.StarRating) }));
        }

        [Test]
        public void ClosedQueueAddsNothing()
        {
            var h = new Harness();
            h.Open.Value = false;
            h.Installed[75] = new RitsuTwitchInstalled("hash75", 1, "Song", 4.0);
            h.Create(enabled: true, channel: "streamer", autoAdd: true);

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(h.Added, Is.Empty);
            Assert.That(h.Controller.Requests.Pending, Is.Empty);
            Assert.That(h.Rejections, Is.EqualTo(new[] { ("alice", RitsuTwitchRejection.Closed) }));
        }

        [Test]
        public void QueueLimitFromSettingsIsApplied()
        {
            var h = new Harness();
            h.QueueLimit.Value = 1;
            h.Installed[75] = new RitsuTwitchInstalled("hash75", 1, "Song", 4.0);
            h.Installed[76] = new RitsuTwitchInstalled("hash76", 2, "Other", 4.0);
            h.Create(enabled: true, channel: "streamer");

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/b/75"));
            h.Chat.Raise(Message("bob", "https://osu.ppy.sh/b/76"));

            Assert.That(h.Controller.Requests.Pending.Select(r => r.Viewer), Is.EqualTo(new[] { "alice" }));
            Assert.That(h.Rejections, Is.EqualTo(new[] { ("bob", RitsuTwitchRejection.QueueFull) }));
        }

        [Test]
        public void AutoAddedRequestKeepsItsViewer()
        {
            var h = new Harness();
            h.Installed[75] = new RitsuTwitchInstalled("hash75", 1, "Song", 4.0);
            h.Create(enabled: true, channel: "streamer", autoAdd: true);

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(h.Added, Is.EqualTo(new[] { "hash75" }));
            Assert.That(h.Viewers, Is.EqualTo(new[] { "alice" }));
        }

        [Test]
        public void AcceptedRequestKeepsItsViewer()
        {
            var h = new Harness();
            h.Sets.Add(SetWith(2, "Missing song", 76));
            h.Create(enabled: true, channel: "streamer");

            h.Chat.Raise(Message("bob", "https://osu.ppy.sh/b/76"));
            h.Installed[76] = new RitsuTwitchInstalled("hash76", 2, "Missing song", 4.0);
            h.Controller.BeatmapsInstalled();
            h.Controller.Accept(76);

            Assert.That(h.Viewers, Is.EqualTo(new[] { "bob" }));
        }

        [Test]
        public void SignedInReadsTheAccountChannelAndIgnoresTheTypedOne()
        {
            var h = new Harness();

            h.Create(enabled: true, channel: "typed");
            h.SignedIn.Value = true;

            Assert.That(h.Chat.Connected, Is.EqualTo(new[] { "typed", string.Empty }));

            h.Channel.Value = "other";

            Assert.That(h.Chat.Connected, Is.EqualTo(new[] { "typed", string.Empty }));
        }

        [Test]
        public void SigningInAndOutClearsPendingRequestsAndReconnects()
        {
            var h = new Harness();
            h.Installed[75] = new RitsuTwitchInstalled("hash75", 1, "Song");
            h.Create(enabled: true, channel: "streamer");

            h.Chat.Raise(Message("alice", "https://osu.ppy.sh/b/75"));
            Assert.That(h.Controller.Requests.Pending, Has.Count.EqualTo(1));

            h.SignedIn.Value = true;
            Assert.That(h.Controller.Requests.Pending, Is.Empty);

            h.SignedIn.Value = false;
            Assert.That(h.Chat.Connected, Is.EqualTo(new[] { "streamer", string.Empty, "streamer" }));
        }

        [Test]
        public void NothingConnectsWhileReadChatIsOffEvenWhenSignedIn()
        {
            var h = new Harness();

            h.Create(enabled: false, channel: "streamer");
            h.SignedIn.Value = true;

            Assert.That(h.Chat.Connected, Is.Empty);
        }

        private static RitsuChatMessage Message(string user, string text) => new RitsuChatMessage(user, text);

        private static APIBeatmap Difficulty(int id, int ruleset, double stars) => new APIBeatmap
        {
            OnlineID = id,
            RulesetID = ruleset,
            StarRating = stars,
        };

        private static APIBeatmapSet SetWith(int setId, string title, int beatmapId) => new APIBeatmapSet
        {
            OnlineID = setId,
            Title = title,
            Beatmaps = new[] { Difficulty(beatmapId, 0, 4.0) },
        };

        private sealed class FakeChat : IRitsuChatSource
        {
            public readonly List<string> Connected = new List<string>();
            public int Disconnects;

            private readonly Bindable<RitsuChatState> state = new Bindable<RitsuChatState>(RitsuChatState.Off);

            public event Action<RitsuChatMessage>? MessageReceived;

            public IBindable<RitsuChatState> State => state;

            public void Connect(string channel)
            {
                Connected.Add(channel);
                state.Value = RitsuChatState.Connected;
            }

            public void Disconnect()
            {
                Disconnects++;
                state.Value = RitsuChatState.Off;
            }

            public void Raise(RitsuChatMessage message) => MessageReceived?.Invoke(message);

            public void Dispose()
            {
            }
        }

        private sealed class Harness
        {
            public readonly FakeChat Chat = new FakeChat();
            public readonly Dictionary<int, RitsuTwitchInstalled> Installed = new Dictionary<int, RitsuTwitchInstalled>();
            public readonly List<APIBeatmapSet> Sets = new List<APIBeatmapSet>();
            public readonly List<string> Added = new List<string>();
            public readonly List<string> Viewers = new List<string>();
            public readonly List<(string Viewer, RitsuTwitchRejection Reason)> Rejections = new List<(string, RitsuTwitchRejection)>();
            public readonly List<APIBeatmapSet> Downloads = new List<APIBeatmapSet>();
            public readonly List<string> Posts = new List<string>();
            public int Ruleset;
            public bool InGameplay;

            public Bindable<bool> Enabled = new Bindable<bool>();
            public Bindable<string> Channel = new Bindable<string>(string.Empty);
            public Bindable<bool> AutoAdd = new Bindable<bool>();
            public Bindable<string> Blocked = new Bindable<string>(string.Empty);
            public Bindable<bool> Open = new Bindable<bool>(true);
            public Bindable<int> QueueLimit = new Bindable<int>(10);
            public Bindable<int> ViewerLimit = new Bindable<int>(3);
            public Bindable<double> StarMinimum = new Bindable<double>(0);
            public Bindable<double> StarMaximum = new Bindable<double>(10);
            public Bindable<bool> SignedIn = new Bindable<bool>(false);

            public RitsuTwitchController Controller = null!;

            public void Create(bool enabled, string channel, bool autoAdd = false)
            {
                Enabled.Value = enabled;
                Channel.Value = channel;
                AutoAdd.Value = autoAdd;

                Controller = new RitsuTwitchController(
                    Chat,
                    id => Installed.TryGetValue(id, out var installed) ? installed : null,
                    (id, _) => Task.FromResult(Sets.First(set => set.Beatmaps.Any(b => b.OnlineID == id))),
                    (id, _) => Task.FromResult(Sets.First(set => set.OnlineID == id)),
                    _ => false,
                    (hash, viewer) =>
                    {
                        Added.Add(hash);
                        Viewers.Add(viewer);
                        return true;
                    },
                    set => Downloads.Add(set),
                    () => Ruleset,
                    Posts.Add,
                    () => InGameplay,
                    action => action(),
                    Enabled,
                    Channel,
                    AutoAdd,
                    Blocked,
                    new RitsuTwitchRules(Open, QueueLimit, ViewerLimit, StarMinimum, StarMaximum),
                    () => start,
                    SignedIn);

                Controller.Requests.Rejected += (viewer, reason) => Rejections.Add((viewer, reason));
            }
        }
    }
}
