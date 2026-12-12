// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using osu.Game.Library.Twitch;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTwitchChatSenderTest
    {
        private const string chat_url = "https://api.twitch.tv/helix/chat/messages";
        private const string token_url = "https://id.twitch.tv/oauth2/token";
        private const string sent_body = "{\"data\":[{\"message_id\":\"m\",\"is_sent\":true,\"drop_reason\":null}]}";

        private RitsuTwitchFakeHandler handler = null!;
        private RitsuTwitchMemoryTokenStore store = null!;
        private RitsuTwitchAuth auth = null!;
        private RitsuTwitchChatSender sender = null!;
        private DateTimeOffset now;
        private ConcurrentQueue<TimeSpan> delays = null!;

        [SetUp]
        public void SetUp()
        {
            handler = new RitsuTwitchFakeHandler();
            store = new RitsuTwitchMemoryTokenStore { Session = RitsuTwitchFakeHandler.SignedIn(DateTimeOffset.UtcNow.AddHours(4)) };
            auth = new RitsuTwitchAuth("test-client", handler, store);

            now = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
            delays = new ConcurrentQueue<TimeSpan>();

            sender = createSender(auth);
        }

        [TearDown]
        public void TearDown()
        {
            sender.Dispose();
            auth.Dispose();
        }

        [Test]
        public async Task MessageIsTruncatedToFiveHundredCharacters()
        {
            handler.Respond(chat_url, HttpStatusCode.OK, sent_body);

            sender.Send(new string('a', 600));

            await waitFor(() => handler.Requests.Count == 1);

            Assert.That(messageOf(handler.Requests.Single().Body), Has.Length.EqualTo(500));
        }

        [Test]
        public async Task TruncationDoesNotSplitASurrogatePair()
        {
            handler.Respond(chat_url, HttpStatusCode.OK, sent_body);

            // 499 letters, then one emoji (two UTF-16 units), then more text: the cut would fall between the pair's halves.
            sender.Send(new string('a', 499) + "😀" + "tail");

            await waitFor(() => handler.Requests.Count == 1);

            string message = messageOf(handler.Requests.Single().Body);

            Assert.That(message, Has.Length.EqualTo(499));
            Assert.That(char.IsHighSurrogate(message[^1]), Is.False);
        }

        [Test]
        public async Task MessagesAreSpacedOneAndAHalfSecondsApart()
        {
            handler.Respond(chat_url, HttpStatusCode.OK, sent_body);
            handler.Respond(chat_url, HttpStatusCode.OK, sent_body);
            handler.Respond(chat_url, HttpStatusCode.OK, sent_body);

            sender.Send("one");
            sender.Send("two");
            sender.Send("three");

            await waitFor(() => handler.Requests.Count == 3);

            Assert.That(delays.Select(d => d.TotalSeconds).ToArray(), Is.EqualTo(new double[] { 1.5, 1.5 }));
        }

        [Test]
        public async Task FullQueueDropsTheOldestMessages()
        {
            // The first request is held in flight, so the queue fills up behind it.
            var release = new TaskCompletionSource();
            handler.Gate = release.Task;

            for (int i = 0; i < 9; i++)
                handler.Respond(chat_url, HttpStatusCode.OK, sent_body);

            sender.Send("m1");
            await waitFor(() => handler.Requests.Count == 1);

            for (int i = 2; i <= 12; i++)
                sender.Send($"m{i}");

            release.SetResult();

            // Only the newest eight queued messages are sent after the one in flight.
            await waitFor(() => handler.Requests.Count == 9);
            await Task.Delay(50);

            var sent = handler.Requests.Select(r => messageOf(r.Body)).ToArray();

            Assert.That(sent, Is.EqualTo(new[] { "m1", "m5", "m6", "m7", "m8", "m9", "m10", "m11", "m12" }));
        }

        [Test]
        public async Task FailedSendDoesNotStopLaterMessages()
        {
            handler.Respond(chat_url, HttpStatusCode.InternalServerError, string.Empty);
            handler.Respond(chat_url, HttpStatusCode.OK, sent_body);

            sender.Send("first");
            sender.Send("second");

            await waitFor(() => handler.Requests.Count == 2);

            Assert.That(messageOf(handler.Requests[1].Body), Is.EqualTo("second"));
        }

        [Test]
        public async Task HeldMessageIsNotRetried()
        {
            handler.Respond(chat_url, HttpStatusCode.OK, "{\"data\":[{\"message_id\":\"\",\"is_sent\":false,\"drop_reason\":{\"code\":\"automod_held\",\"message\":\"held\"}}]}");

            sender.Send("held");

            await waitFor(() => handler.Requests.Count == 1);
            await Task.Delay(50);

            Assert.That(handler.Requests, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task UnauthorizedRefreshesOnceAndRetries()
        {
            handler.Respond(chat_url, HttpStatusCode.Unauthorized, "{}");
            handler.Respond(token_url, HttpStatusCode.OK, "{\"access_token\":\"access-2\",\"refresh_token\":\"refresh-2\",\"expires_in\":14400}");
            handler.Respond(chat_url, HttpStatusCode.OK, sent_body);

            sender.Send("hello");

            await waitFor(() => handler.Requests.Count == 3);

            var retry = handler.Requests.Last();
            Assert.That(retry.Authorization, Is.EqualTo("Bearer access-2"));
            Assert.That(retry.ClientId, Is.EqualTo("test-client"));
            Assert.That(messageOf(retry.Body), Is.EqualTo("hello"));
        }

        [Test]
        public async Task RequestUsesSignedInChannelAsBroadcasterAndSender()
        {
            handler.Respond(chat_url, HttpStatusCode.OK, sent_body);

            sender.Send("hi");

            await waitFor(() => handler.Requests.Count == 1);

            var body = JObject.Parse(handler.Requests.Single().Body);
            Assert.That((string?)body["broadcaster_id"], Is.EqualTo("123"));
            Assert.That((string?)body["sender_id"], Is.EqualTo("123"));
            Assert.That(handler.Requests.Single().Authorization, Is.EqualTo("Bearer access-1"));
        }

        [Test]
        public async Task NotSignedInSendsNothing()
        {
            using var signedOut = new RitsuTwitchAuth("test-client", handler, new RitsuTwitchMemoryTokenStore());
            using var quiet = createSender(signedOut);

            quiet.Send("hello");
            await Task.Delay(50);

            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public void BlankMessagesAreIgnored()
        {
            sender.Send("   ");
            sender.Send(string.Empty);

            Assert.That(handler.Requests, Is.Empty);
        }

        private RitsuTwitchChatSender createSender(RitsuTwitchAuth source)
            => new RitsuTwitchChatSender(source, handler, (duration, token) =>
            {
                delays.Enqueue(duration);
                now += duration;
                return Task.CompletedTask;
            }, () => now);

        private static string messageOf(string body) => JObject.Parse(body)["message"]?.ToString() ?? string.Empty;

        private static async Task waitFor(Func<bool> condition)
        {
            for (int i = 0; i < 500 && !condition(); i++)
                await Task.Delay(10);

            Assert.That(condition(), Is.True, "The expected state was not reached in time.");
        }
    }
}
