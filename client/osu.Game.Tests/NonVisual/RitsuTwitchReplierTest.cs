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
    public class RitsuTwitchReplierTest
    {
        private static readonly DateTimeOffset start = new DateTimeOffset(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);

        private Bindable<bool> replies = null!;
        private Bindable<bool> signedIn = null!;
        private Bindable<bool> open = null!;
        private List<string> sent = null!;
        private RitsuTwitchRequests requests = null!;
        private RitsuTwitchReplier replier = null!;

        [SetUp]
        public void SetUp()
        {
            replies = new Bindable<bool>(true);
            signedIn = new Bindable<bool>(true);
            open = new Bindable<bool>(true);
            sent = new List<string>();

            var rules = new RitsuTwitchRules(open, new Bindable<int>(10), new Bindable<int>(3), new Bindable<double>(0), new Bindable<double>(10));

            requests = new RitsuTwitchRequests(
                (link, ct) => Task.FromResult<RitsuTwitchRequest?>(new RitsuTwitchRequest(string.Empty, 1, 2, "Song", "hash", 4.0)),
                _ => false,
                () => start,
                rules);

            replier = new RitsuTwitchReplier(requests, replies, signedIn, sent.Add);
        }

        [TearDown]
        public void TearDown() => replier.Dispose();

        [Test]
        public async Task AddedRequestIsAnnouncedWhenRepliesAreOnAndSignedIn()
        {
            await requests.ReceiveAsync(new RitsuChatMessage("viewer", "https://osu.ppy.sh/b/2"));

            Assert.That(sent, Is.EqualTo(new[] { "@viewer added: Song" }));
        }

        [Test]
        public async Task NothingIsSentWhenRepliesAreOff()
        {
            replies.Value = false;

            await requests.ReceiveAsync(new RitsuChatMessage("viewer", "https://osu.ppy.sh/b/2"));

            Assert.That(sent, Is.Empty);
        }

        [Test]
        public async Task NothingIsSentWhenSignedOut()
        {
            signedIn.Value = false;

            await requests.ReceiveAsync(new RitsuChatMessage("viewer", "https://osu.ppy.sh/b/2"));

            Assert.That(sent, Is.Empty);
        }

        [Test]
        public async Task ClosedQueueIsAnnounced()
        {
            open.Value = false;

            await requests.ReceiveAsync(new RitsuChatMessage("viewer", "https://osu.ppy.sh/b/2"));

            Assert.That(sent, Is.EqualTo(new[] { "@viewer, requests are closed right now." }));
        }

        [Test]
        public void EveryRejectionHasItsOwnShortReason()
        {
            var texts = Enum.GetValues<RitsuTwitchRejection>().Select(RitsuTwitchReplier.Describe).ToArray();

            Assert.That(texts, Has.All.Not.Empty);
            Assert.That(texts.Distinct().Count(), Is.EqualTo(texts.Length));
        }

        [Test]
        public void TitlesCannotStartACommandOrCarryALink()
        {
            Assert.That(RitsuTwitchReplier.CleanTitle("/ban someone\r\n.timeout x"), Is.EqualTo("ban someone .timeout x"));
            Assert.That(RitsuTwitchReplier.CleanTitle("Song https://osu.ppy.sh/b/1 Title"), Is.EqualTo("Song Title"));
            Assert.That(RitsuTwitchReplier.CleanTitle("Song www.example.com Title"), Is.EqualTo("Song Title"));
            Assert.That(RitsuTwitchReplier.CleanTitle("/./"), Is.EqualTo("a beatmap"));
        }
    }
}
