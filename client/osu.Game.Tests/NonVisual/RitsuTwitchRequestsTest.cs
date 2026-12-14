// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Game.Library.Twitch;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTwitchRequestsTest
    {
        private static readonly DateTimeOffset start = new DateTimeOffset(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);

        [Test]
        public async Task LinkAddsRequestOnce()
        {
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start);
            int added = 0;
            requests.Added += _ => added++;

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));
            await requests.ReceiveAsync(Message("bob", "https://osu.ppy.sh/b/75"));

            Assert.That(requests.Pending, Has.Count.EqualTo(1));
            Assert.That(added, Is.EqualTo(1));
            Assert.That(requests.Pending[0].Viewer, Is.EqualTo("alice"));
            Assert.That(requests.Pending[0].BeatmapId, Is.EqualTo(75));
        }

        [Test]
        public async Task RepeatedLinkInMessageAddsOnce()
        {
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start);

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75 https://osu.ppy.sh/b/75 https://osu.ppy.sh/b/76"));

            Assert.That(requests.Pending, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task QueuedDifficultyIsIgnored()
        {
            var requests = new RitsuTwitchRequests(ResolveBeatmap, hash => hash == "hash75", () => start);

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(requests.Pending, Is.Empty);
        }

        [Test]
        public async Task ViewerCooldownIsOneSecond()
        {
            var clock = start;
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => clock);

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            clock = start.AddMilliseconds(900);
            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/76"));
            Assert.That(requests.Pending, Has.Count.EqualTo(1));

            clock = start.AddSeconds(1);
            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/76"));
            Assert.That(requests.Pending, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task ViewerHoldsAtMostThreeRequests()
        {
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start);

            await requests.ReceiveAsync(Message("alice", "osu.ppy.sh/b/1 osu.ppy.sh/b/2 osu.ppy.sh/b/3 osu.ppy.sh/b/4"));
            Assert.That(requests.Pending, Has.Count.EqualTo(3));

            await requests.ReceiveAsync(Message("bob", "osu.ppy.sh/b/5"));
            Assert.That(requests.Pending, Has.Count.EqualTo(4));
        }

        [Test]
        public async Task QueuedRequestsCountUntilTheyLeaveTheQueue()
        {
            var queue = new HashSet<string>();
            var clock = start;
            var requests = new RitsuTwitchRequests(ResolveBeatmap, queue.Contains, () => clock);

            await requests.ReceiveAsync(Message("alice", "osu.ppy.sh/b/1 osu.ppy.sh/b/2 osu.ppy.sh/b/3"));

            foreach (int id in new[] { 1, 2, 3 })
            {
                queue.Add($"hash{id}");
                requests.Queued(id, $"hash{id}");
            }

            Assert.That(requests.Pending, Is.Empty);

            clock = start.AddSeconds(5);
            await requests.ReceiveAsync(Message("alice", "osu.ppy.sh/b/4"));
            Assert.That(requests.Pending, Is.Empty);

            // played or removed: the viewer has a free slot again.
            queue.Remove("hash1");
            clock = start.AddSeconds(10);
            await requests.ReceiveAsync(Message("alice", "osu.ppy.sh/b/4"));
            Assert.That(requests.Pending, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task DismissedRequestFreesASlot()
        {
            var clock = start;
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => clock);

            await requests.ReceiveAsync(Message("alice", "osu.ppy.sh/b/1 osu.ppy.sh/b/2 osu.ppy.sh/b/3"));
            requests.Remove(2);

            clock = start.AddSeconds(5);
            await requests.ReceiveAsync(Message("alice", "osu.ppy.sh/b/4"));
            Assert.That(requests.Pending, Has.Count.EqualTo(3));
        }

        [Test]
        public async Task BlockedViewerIsIgnored()
        {
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start)
            {
                Blocked = new[] { "Troll" }
            };

            await requests.ReceiveAsync(Message("troll", "https://osu.ppy.sh/b/75"));
            Assert.That(requests.Pending, Is.Empty);

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/76"));
            Assert.That(requests.Pending, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task HoldsAtMost50Requests()
        {
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start, Rules(queue: 100));

            for (int i = 1; i <= 60; i++)
                await requests.ReceiveAsync(Message($"viewer{i}", $"https://osu.ppy.sh/b/{i}"));

            Assert.That(requests.Pending, Has.Count.EqualTo(50));
        }

        [Test]
        public async Task UnresolvedLinkAddsNothing()
        {
            var requests = new RitsuTwitchRequests((_, _) => Task.FromResult<RitsuTwitchRequest?>(null), _ => false, () => start);
            int added = 0;
            requests.Added += _ => added++;

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(requests.Pending, Is.Empty);
            Assert.That(added, Is.EqualTo(0));
        }

        [Test]
        public async Task ClearDropsRunningResolutions()
        {
            var completion = new TaskCompletionSource<RitsuTwitchRequest?>(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken seen = default;

            var requests = new RitsuTwitchRequests((_, ct) =>
            {
                seen = ct;
                return completion.Task;
            }, _ => false, () => start);

            var running = requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            requests.Clear();

            Assert.That(seen.IsCancellationRequested, Is.True);

            completion.SetResult(new RitsuTwitchRequest(string.Empty, 1, 75, "Title", "hash75"));
            await running;

            Assert.That(requests.Pending, Is.Empty);
        }

        [Test]
        public async Task SameLinkWhileResolvingIsSkipped()
        {
            int calls = 0;
            var completion = new TaskCompletionSource<RitsuTwitchRequest?>(TaskCreationOptions.RunContinuationsAsynchronously);

            var requests = new RitsuTwitchRequests((_, _) =>
            {
                calls++;
                return completion.Task;
            }, _ => false, () => start);

            var first = requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));
            var second = requests.ReceiveAsync(Message("bob", "https://osu.ppy.sh/b/75"));

            Assert.That(calls, Is.EqualTo(1));

            completion.SetResult(new RitsuTwitchRequest(string.Empty, 1, 75, "Title", "hash75"));
            await Task.WhenAll(first, second);

            Assert.That(requests.Pending, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task InstalledFillsHash()
        {
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start);

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(requests.Pending[0].Hash, Is.EqualTo("hash75"));

            var notInstalled = new RitsuTwitchRequests((_, _) => Task.FromResult<RitsuTwitchRequest?>(new RitsuTwitchRequest(string.Empty, 1, 75, "Title", null)), _ => false, () => start);

            await notInstalled.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));
            Assert.That(notInstalled.Pending[0].Hash, Is.Null);

            notInstalled.Installed(id => id == 75 ? "hash75" : null);
            Assert.That(notInstalled.Pending[0].Hash, Is.EqualTo("hash75"));
        }

        [Test]
        public async Task RemoveDropsBeatmap()
        {
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start);

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));
            requests.Remove(75);

            Assert.That(requests.Pending, Is.Empty);
        }

        [Test]
        public async Task QueueLimitIsConfigurable()
        {
            var rejected = new List<(string Viewer, RitsuTwitchRejection Reason)>();
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start, Rules(queue: 2));
            requests.Rejected += (viewer, reason) => rejected.Add((viewer, reason));

            await requests.ReceiveAsync(Message("alice", "osu.ppy.sh/b/1"));
            await requests.ReceiveAsync(Message("bob", "osu.ppy.sh/b/2"));
            await requests.ReceiveAsync(Message("carol", "osu.ppy.sh/b/3"));

            Assert.That(requests.Pending, Has.Count.EqualTo(2));
            Assert.That(rejected, Is.EqualTo(new[] { ("carol", RitsuTwitchRejection.QueueFull) }));
        }

        [Test]
        public async Task QueueLimitCountsTwitchRequestsStillInThePlayQueue()
        {
            var queue = new HashSet<string>();
            var clock = start;
            var requests = new RitsuTwitchRequests(ResolveBeatmap, queue.Contains, () => clock, Rules(queue: 2));
            var rejected = new List<RitsuTwitchRejection>();
            requests.Rejected += (_, reason) => rejected.Add(reason);

            await requests.ReceiveAsync(Message("alice", "osu.ppy.sh/b/1"));

            queue.Add("hash1");
            requests.Queued(1, "hash1");

            // the queued request still takes one of the two places.
            await requests.ReceiveAsync(Message("bob", "osu.ppy.sh/b/2"));
            Assert.That(requests.Pending, Has.Count.EqualTo(1));
            Assert.That(rejected, Is.Empty);

            await requests.ReceiveAsync(Message("carol", "osu.ppy.sh/b/3"));
            Assert.That(rejected, Is.EqualTo(new[] { RitsuTwitchRejection.QueueFull }));

            // played: the slot is free again (a second later, past the viewer cooldown).
            queue.Remove("hash1");
            clock = start.AddSeconds(2);
            await requests.ReceiveAsync(Message("carol", "osu.ppy.sh/b/3"));
            Assert.That(requests.Pending, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task ViewerLimitIsConfigurable()
        {
            var rejected = new List<(string Viewer, RitsuTwitchRejection Reason)>();
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start, Rules(viewer: 1));
            requests.Rejected += (viewer, reason) => rejected.Add((viewer, reason));

            await requests.ReceiveAsync(Message("alice", "osu.ppy.sh/b/1 osu.ppy.sh/b/2"));

            Assert.That(requests.Pending, Has.Count.EqualTo(1));
            Assert.That(rejected, Is.EqualTo(new[] { ("alice", RitsuTwitchRejection.ViewerLimit) }));
        }

        [Test]
        public async Task ViewerLimitIsCappedAtTen()
        {
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start, Rules(queue: 50, viewer: 50));

            await requests.ReceiveAsync(Message("alice", string.Join(' ', Enumerable.Range(1, 12).Select(i => $"osu.ppy.sh/b/{i}"))));

            Assert.That(requests.Pending, Has.Count.EqualTo(10));
        }

        [Test]
        public async Task ClosedQueueIgnoresLinksUntilOpened()
        {
            var open = new Bindable<bool>(false);
            var rejected = new List<(string Viewer, RitsuTwitchRejection Reason)>();
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start, Rules(open: open));
            requests.Rejected += (viewer, reason) => rejected.Add((viewer, reason));

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(requests.Pending, Is.Empty);
            Assert.That(rejected, Is.EqualTo(new[] { ("alice", RitsuTwitchRejection.Closed) }));

            open.Value = true;
            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(requests.Pending, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task StarMinimumRejectsLowerDifficulties()
        {
            var rejected = new List<RitsuTwitchRejection>();
            var requests = new RitsuTwitchRequests(ResolveWithStars(2.5), _ => false, () => start, Rules(min: 3));
            requests.Rejected += (_, reason) => rejected.Add(reason);

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(requests.Pending, Is.Empty);
            Assert.That(rejected, Is.EqualTo(new[] { RitsuTwitchRejection.StarRating }));
        }

        [Test]
        public async Task StarMaximumRejectsHigherDifficulties()
        {
            var rejected = new List<RitsuTwitchRejection>();
            var requests = new RitsuTwitchRequests(ResolveWithStars(8), _ => false, () => start, Rules(max: 7));
            requests.Rejected += (_, reason) => rejected.Add(reason);

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(requests.Pending, Is.Empty);
            Assert.That(rejected, Is.EqualTo(new[] { RitsuTwitchRejection.StarRating }));
        }

        [Test]
        public async Task StarMaximumOfTenMeansNoMaximum()
        {
            var requests = new RitsuTwitchRequests(ResolveWithStars(12), _ => false, () => start, Rules(max: 10));

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(requests.Pending, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task AlreadyQueuedIsReported()
        {
            var rejected = new List<(string Viewer, RitsuTwitchRejection Reason)>();
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start);
            requests.Rejected += (viewer, reason) => rejected.Add((viewer, reason));

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));
            await requests.ReceiveAsync(Message("bob", "https://osu.ppy.sh/b/75"));

            Assert.That(requests.Pending, Has.Count.EqualTo(1));
            Assert.That(rejected, Is.EqualTo(new[] { ("bob", RitsuTwitchRejection.AlreadyQueued) }));
        }

        [Test]
        public async Task UnresolvedLinkIsReportedAsNotFound()
        {
            var rejected = new List<RitsuTwitchRejection>();
            var requests = new RitsuTwitchRequests((_, _) => Task.FromResult<RitsuTwitchRequest?>(null), _ => false, () => start);
            requests.Rejected += (_, reason) => rejected.Add(reason);

            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/75"));

            Assert.That(rejected, Is.EqualTo(new[] { RitsuTwitchRejection.NotFound }));
        }

        [Test]
        public async Task CooldownAndBlockedViewersAreNotReported()
        {
            var rejected = new List<RitsuTwitchRejection>();
            var requests = new RitsuTwitchRequests(ResolveBeatmap, _ => false, () => start, Rules(queue: 1))
            {
                Blocked = new[] { "troll" }
            };
            requests.Rejected += (_, reason) => rejected.Add(reason);

            await requests.ReceiveAsync(Message("troll", "https://osu.ppy.sh/b/75"));
            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/76"));
            await requests.ReceiveAsync(Message("alice", "https://osu.ppy.sh/b/77"));

            Assert.That(rejected, Is.Empty);
        }

        private static RitsuChatMessage Message(string user, string text) => new RitsuChatMessage(user, text);

        private static RitsuTwitchRules Rules(Bindable<bool>? open = null, int queue = 10, int viewer = 3, double min = 0, double max = 10) =>
            new RitsuTwitchRules(open ?? new Bindable<bool>(true), new Bindable<int>(queue), new Bindable<int>(viewer), new Bindable<double>(min), new Bindable<double>(max));

        private static Func<RitsuTwitchLink, CancellationToken, Task<RitsuTwitchRequest?>> ResolveWithStars(double stars) =>
            (link, _) => Task.FromResult<RitsuTwitchRequest?>(new RitsuTwitchRequest(string.Empty, 1, link.BeatmapId ?? 0, "Title", $"hash{link.BeatmapId}", stars));

        private static Task<RitsuTwitchRequest?> ResolveBeatmap(RitsuTwitchLink link, CancellationToken _) =>
            Task.FromResult<RitsuTwitchRequest?>(new RitsuTwitchRequest(string.Empty, 1, link.BeatmapId ?? 0, "Title", $"hash{link.BeatmapId}"));
    }
}
