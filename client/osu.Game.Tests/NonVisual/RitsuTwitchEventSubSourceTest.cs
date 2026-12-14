// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using osu.Game.Library.Twitch;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTwitchEventSubSourceTest
    {
        private const string subscriptions_url = "https://api.twitch.tv/helix/eventsub/subscriptions";
        private const string token_url = "https://id.twitch.tv/oauth2/token";
        private const string event_url = "wss://eventsub.wss.twitch.tv/ws";

        private RitsuTwitchFakeHandler handler = null!;
        private RitsuTwitchMemoryTokenStore store = null!;
        private RitsuTwitchAuth auth = null!;
        private RitsuTwitchEventSubSource source = null!;
        private ConcurrentQueue<Uri> connections = null!;
        private ConcurrentQueue<RitsuChatMessage> received = null!;
        private ConcurrentQueue<TimeSpan> delays = null!;
        private ConcurrentQueue<RitsuTwitchFakeSocket> sockets = null!;
        private int notificationCounter;

        [SetUp]
        public void SetUp()
        {
            handler = new RitsuTwitchFakeHandler();
            store = new RitsuTwitchMemoryTokenStore { Session = RitsuTwitchFakeHandler.SignedIn(DateTimeOffset.UtcNow.AddHours(4)) };
            auth = new RitsuTwitchAuth("test-client", handler, store);

            connections = new ConcurrentQueue<Uri>();
            received = new ConcurrentQueue<RitsuChatMessage>();
            delays = new ConcurrentQueue<TimeSpan>();
            sockets = new ConcurrentQueue<RitsuTwitchFakeSocket>();

            source = createSource(auth);
            source.MessageReceived += m => received.Enqueue(m);
        }

        [TearDown]
        public void TearDown()
        {
            source.Dispose();
            auth.Dispose();
        }

        [Test]
        public async Task SubscribesToSignedInChannelAndIgnoresChannelArgument()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var socket = addSocket();

            source.Connect("someone-else");

            await waitFor(() => connections.Count == 1);
            Assert.That(connections.Single().ToString(), Is.EqualTo(event_url));

            socket.Push(welcome("sess-1"));

            await waitFor(() => handler.Requests.Count == 1);
            await waitFor(() => source.State.Value == RitsuChatState.Connected);

            var request = handler.Requests.Single();
            var body = JObject.Parse(request.Body);

            Assert.That(request.Url, Is.EqualTo(subscriptions_url));
            Assert.That(request.Authorization, Is.EqualTo("Bearer access-1"));
            Assert.That(request.ClientId, Is.EqualTo("test-client"));
            Assert.That((string?)body["type"], Is.EqualTo("channel.chat.message"));
            Assert.That((string?)body["version"], Is.EqualTo("1"));
            Assert.That((string?)body["condition"]?["broadcaster_user_id"], Is.EqualTo("123"));
            Assert.That((string?)body["condition"]?["user_id"], Is.EqualTo("123"));
            Assert.That((string?)body["transport"]?["method"], Is.EqualTo("websocket"));
            Assert.That((string?)body["transport"]?["session_id"], Is.EqualTo("sess-1"));
        }

        [Test]
        public async Task NotificationDeliversViewerLoginAsUser()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var socket = addSocket();
            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            socket.Push(welcome("sess-1"));
            await waitFor(() => handler.Requests.Count == 1);

            socket.Push(notification("viewer1", "!req 75"));

            await waitFor(() => !received.IsEmpty);

            Assert.That(received.TryDequeue(out var message), Is.True);
            Assert.That(message, Is.EqualTo(new RitsuChatMessage("viewer1", "!req 75")));
        }

        [Test]
        public async Task DuplicateMessageIdIsDeliveredOnce()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var socket = addSocket();
            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            socket.Push(welcome("sess-1"));
            await waitFor(() => handler.Requests.Count == 1);

            socket.Push(notification("viewer1", "once", "dup-id"));
            socket.Push(notification("viewer1", "once", "dup-id"));
            socket.Push(notification("viewer2", "sentinel"));

            await waitFor(() => received.Count == 2);
            await Task.Delay(50);

            Assert.That(received.Select(m => m.Text).ToArray(), Is.EqualTo(new[] { "once", "sentinel" }));
        }

        [Test]
        public async Task OtherSubscriptionTypesAreIgnored()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var socket = addSocket();
            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            socket.Push(welcome("sess-1"));
            await waitFor(() => handler.Requests.Count == 1);

            socket.Push(json(new
            {
                metadata = new { message_id = "f1", message_type = "notification", subscription_type = "channel.follow", subscription_version = "2" },
                payload = new { @event = new { user_login = "viewer1" } }
            }));
            socket.Push(notification("viewer2", "sentinel"));

            await waitFor(() => received.Count == 1);

            Assert.That(received.Single().User, Is.EqualTo("viewer2"));
        }

        [Test]
        public async Task ReconnectAddressOnAnotherHostIsRejected()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var first = addSocket();
            var second = addSocket();

            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            first.Push(welcome("sess-1"));
            await waitFor(() => handler.Requests.Count == 1);

            first.Push(reconnect("wss://eventsub.evil.example/ws"));

            // The bad address is never opened; the source falls back to its own address after the retry delay.
            await waitFor(() => connections.Count == 2);

            Assert.That(connections.All(u => u.ToString() == event_url), Is.True);
            await waitFor(() => first.Disposed);
        }

        [Test]
        public async Task ValidReconnectAddressHandsOffWithoutResubscribing()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var first = addSocket();
            var second = addSocket();

            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            first.Push(welcome("sess-1"));
            await waitFor(() => handler.Requests.Count == 1);

            first.Push(reconnect("wss://eventsub.wss.twitch.tv/ws?reconnect=1"));

            await waitFor(() => connections.Count == 2);
            Assert.That(connections.Last().ToString(), Is.EqualTo("wss://eventsub.wss.twitch.tv/ws?reconnect=1"));

            // The old connection is still open until the new one has welcomed.
            Assert.That(first.Disposed, Is.False);

            second.Push(welcome("sess-2"));
            await waitFor(() => first.Disposed);

            second.Push(notification("viewer1", "after handoff"));
            await waitFor(() => !received.IsEmpty);

            Assert.That(received.Single().Text, Is.EqualTo("after handoff"));
            Assert.That(handler.Requests, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task RevocationStopsWithoutReconnecting()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var socket = addSocket();
            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            socket.Push(welcome("sess-1"));
            await waitFor(() => handler.Requests.Count == 1);

            socket.Push(json(new
            {
                metadata = new { message_id = "v1", message_type = "revocation" },
                payload = new { subscription = new { type = "channel.chat.message", status = "authorization_revoked" } }
            }));

            await waitFor(() => source.State.Value == RitsuChatState.Off);
            await Task.Delay(50);

            Assert.That(connections.Count, Is.EqualTo(1));
            Assert.That(delays, Is.Empty);
            Assert.That(socket.Disposed, Is.True);
        }

        [Test]
        public async Task UnauthorizedSubscriptionRefreshesOnceAndRetries()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(DateTimeOffset.UtcNow.AddHours(4));
            handler.Respond(subscriptions_url, HttpStatusCode.Unauthorized, "{}");
            handler.Respond(token_url, HttpStatusCode.OK, "{\"access_token\":\"access-2\",\"refresh_token\":\"refresh-2\",\"expires_in\":14400}");
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var socket = addSocket();
            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            socket.Push(welcome("sess-1"));

            await waitFor(() => handler.Requests.Count(r => r.Url == subscriptions_url) == 2);
            await waitFor(() => source.State.Value == RitsuChatState.Connected);

            Assert.That(handler.Requests.Last(r => r.Url == subscriptions_url).Authorization, Is.EqualTo("Bearer access-2"));
            Assert.That(store.Session?.RefreshToken, Is.EqualTo("refresh-2"));
        }

        [Test]
        public async Task StopsWhenTheRefreshedTokenIsRejectedAgain()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Unauthorized, "{}");
            handler.Respond(token_url, HttpStatusCode.OK, "{\"access_token\":\"access-2\",\"refresh_token\":\"refresh-2\",\"expires_in\":14400}");
            handler.Respond(subscriptions_url, HttpStatusCode.Unauthorized, "{}");

            var socket = addSocket();
            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            socket.Push(welcome("sess-1"));

            await waitFor(() => source.State.Value == RitsuChatState.Off);
            await Task.Delay(50);

            Assert.That(handler.Requests.Count(r => r.Url == subscriptions_url), Is.EqualTo(2));
            Assert.That(connections.Count, Is.EqualTo(1));
        }

        [Test]
        public async Task StopsWhenTheRefreshTokenIsRejected()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Unauthorized, "{}");
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"status\":400,\"message\":\"Invalid refresh token\"}");

            var socket = addSocket();
            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            socket.Push(welcome("sess-1"));

            await waitFor(() => source.State.Value == RitsuChatState.Off);

            Assert.That(store.Session, Is.Null);
            Assert.That(connections.Count, Is.EqualTo(1));
        }

        [Test]
        public async Task OversizedMessageDropsConnectionAndRetries()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var first = addSocket();
            addSocket();

            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            first.Push(welcome("sess-1"));
            await waitFor(() => handler.Requests.Count == 1);

            first.Push(new string('x', RitsuTwitchEventSubSource.MAX_MESSAGE_CHARS + 1));

            await waitFor(() => connections.Count == 2);
            await waitFor(() => first.Disposed);

            Assert.That(received, Is.Empty);
        }

        [Test]
        public async Task SignedOutAccountDoesNotConnect()
        {
            using var signedOut = new RitsuTwitchAuth("test-client", handler, new RitsuTwitchMemoryTokenStore());
            using var quiet = createSource(signedOut);

            quiet.Connect(string.Empty);
            await Task.Delay(50);

            Assert.That(connections, Is.Empty);
            Assert.That(quiet.State.Value, Is.EqualTo(RitsuChatState.Off));
        }

        [Test]
        public async Task DisconnectClosesTheSocketAndTurnsOff()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var socket = addSocket();
            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            socket.Push(welcome("sess-1"));
            await waitFor(() => source.State.Value == RitsuChatState.Connected);

            source.Disconnect();

            Assert.That(source.State.Value, Is.EqualTo(RitsuChatState.Off));
            Assert.That(socket.Disposed, Is.True);
        }

        private RitsuTwitchEventSubSource createSource(RitsuTwitchAuth source)
            => new RitsuTwitchEventSubSource(source, handler,
                (uri, ct) =>
                {
                    connections.Enqueue(uri);
                    return Task.FromResult<IRitsuTwitchSocket>(sockets.TryDequeue(out var socket) ? socket : throw new InvalidOperationException("No socket left."));
                },
                (duration, ct) =>
                {
                    delays.Enqueue(duration);
                    return Task.CompletedTask;
                });

        private RitsuTwitchFakeSocket addSocket()
        {
            var socket = new RitsuTwitchFakeSocket();
            sockets.Enqueue(socket);
            return socket;
        }

        [Test]
        public async Task MessagesOfTheSignedInAccountAreNotDelivered()
        {
            handler.Respond(subscriptions_url, HttpStatusCode.Accepted, "{}");

            var socket = addSocket();
            source.Connect(string.Empty);

            await waitFor(() => connections.Count == 1);
            socket.Push(welcome("sess-1"));
            await waitFor(() => handler.Requests.Count == 1);

            // The replies this client posts under the streamer's name must not be read as requests. The streamer's own links are.
            socket.Push(notificationFrom("nomi", "123", "@viewer1 added: Title"));
            socket.Push(notificationFrom("nomi", "123", "https://osu.ppy.sh/b/1"));
            socket.Push(notificationFrom("viewer1", "456", "sentinel"));

            await waitFor(() => received.Count == 2);
            await Task.Delay(50);

            Assert.That(received.Select(m => m.Text).ToArray(), Is.EqualTo(new[] { "https://osu.ppy.sh/b/1", "sentinel" }));
        }

        private string notificationFrom(string login, string userId, string text)
        {
            string id = $"n-{Interlocked.Increment(ref notificationCounter)}";

            return json(new
            {
                metadata = new { message_id = id, message_type = "notification", subscription_type = "channel.chat.message", subscription_version = "1" },
                payload = new { @event = new { chatter_user_id = userId, chatter_user_login = login, message = new { text } } }
            });
        }

        private string notification(string login, string text, string? messageId = null)
        {
            string id = messageId ?? $"n-{Interlocked.Increment(ref notificationCounter)}";

            return json(new
            {
                metadata = new { message_id = id, message_type = "notification", subscription_type = "channel.chat.message", subscription_version = "1" },
                payload = new { @event = new { chatter_user_login = login, message = new { text } } }
            });
        }

        private static string welcome(string id) => json(new
        {
            metadata = new { message_id = $"w-{id}", message_type = "session_welcome" },
            payload = new { session = new { id, keepalive_timeout_seconds = 10, reconnect_url = (string?)null } }
        });

        private static string reconnect(string url) => json(new
        {
            metadata = new { message_id = "r-" + Guid.NewGuid().ToString("N"), message_type = "session_reconnect" },
            payload = new { session = new { id = "sess-1", reconnect_url = url } }
        });

        private static string json(object value) => JsonConvert.SerializeObject(value);

        private static async Task waitFor(Func<bool> condition)
        {
            for (int i = 0; i < 500 && !condition(); i++)
                await Task.Delay(10);

            Assert.That(condition(), Is.True, "The expected state was not reached in time.");
        }
    }

    /// <summary>
    /// A socket that delivers messages pushed by the test. Null closes it.
    /// </summary>
    internal sealed class RitsuTwitchFakeSocket : IRitsuTwitchSocket
    {
        private readonly Channel<string?> incoming = Channel.CreateUnbounded<string?>();

        public bool Disposed { get; private set; }

        public void Push(string? text) => incoming.Writer.TryWrite(text);

        public async Task<string?> ReceiveAsync(CancellationToken ct) => await incoming.Reader.ReadAsync(ct);

        public void Dispose()
        {
            Disposed = true;
            incoming.Writer.TryComplete();
        }
    }
}
