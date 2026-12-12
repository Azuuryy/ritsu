// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Bindables;
using osu.Framework.Logging;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// Reads the signed-in account's own channel chat over EventSub WebSocket (channel.chat.message).
    /// The channel argument of <see cref="Connect"/> is ignored: the source always reads the channel of the signed-in account.
    /// Only the chat messages of that subscription are used. Nothing is sent to Twitch except the subscription request.
    /// </summary>
    internal sealed class RitsuTwitchEventSubSource : IRitsuChatSource
    {
        /// <summary>
        /// The largest EventSub message accepted, in characters.
        /// </summary>
        internal const int MAX_MESSAGE_CHARS = 16 * 1024;

        internal const string SUBSCRIPTION_TYPE = "channel.chat.message";
        internal const string SUBSCRIPTION_VERSION = "1";

        private const int max_remembered_ids = 256;
        private const int min_keepalive_seconds = 10;
        private const int max_keepalive_seconds = 600;
        private const int default_keepalive_seconds = 10;

        private static readonly TimeSpan keepalive_grace = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan welcome_timeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan min_delay = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan max_delay = TimeSpan.FromSeconds(60);

        private readonly RitsuTwitchAuth auth;
        private readonly HttpClient http;
        private readonly Func<Uri, CancellationToken, Task<IRitsuTwitchSocket>> connect;
        private readonly Func<TimeSpan, CancellationToken, Task> delay;
        private readonly Bindable<RitsuChatState> state = new Bindable<RitsuChatState>(RitsuChatState.Off);
        private readonly object sync = new object();

        private CancellationTokenSource? cancellation;
        private IRitsuTwitchSocket? socket;
        private Task? loop;

        /// <summary>
        /// Raised for each chat message. May be raised off the update thread.
        /// </summary>
        public event Action<RitsuChatMessage>? MessageReceived;

        /// <summary>
        /// Changes may be raised off the update thread.
        /// </summary>
        public IBindable<RitsuChatState> State => state;

        /// <param name="auth">The signed-in account. <see cref="Connect"/> does nothing while it is signed out.</param>
        /// <param name="handler">The HTTP handler for subscription requests. Defaults to the system handler; tests pass a fake.</param>
        /// <param name="connect">Opens a socket to an EventSub address. Defaults to <see cref="RitsuTwitchWebSocket.ConnectAsync"/>; tests pass a fake.</param>
        /// <param name="delay">Waits between reconnection attempts. Defaults to <see cref="Task.Delay(TimeSpan, CancellationToken)"/>; tests pass a no-op.</param>
        public RitsuTwitchEventSubSource(RitsuTwitchAuth auth, HttpMessageHandler? handler = null, Func<Uri, CancellationToken, Task<IRitsuTwitchSocket>>? connect = null, Func<TimeSpan, CancellationToken, Task>? delay = null)
        {
            this.auth = auth ?? throw new ArgumentNullException(nameof(auth));
            http = new HttpClient(handler ?? new SocketsHttpHandler()) { Timeout = TimeSpan.FromSeconds(20) };
            this.connect = connect ?? RitsuTwitchWebSocket.ConnectAsync;
            this.delay = delay ?? ((duration, token) => Task.Delay(duration, token));
        }

        /// <summary>
        /// Starts reading the signed-in account's chat. The <paramref name="channel"/> argument is ignored.
        /// </summary>
        public void Connect(string channel)
        {
            Disconnect();

            if (!auth.IsAvailable || auth.UserId == null)
                return;

            var cts = new CancellationTokenSource();

            lock (sync)
            {
                cancellation = cts;
                loop = Task.Run(() => runAsync(cts.Token));
            }
        }

        /// <summary>
        /// Stops the background task and closes the socket. Returns without waiting for the task.
        /// </summary>
        public void Disconnect()
        {
            CancellationTokenSource? cts;
            IRitsuTwitchSocket? current;

            lock (sync)
            {
                cts = cancellation;
                current = socket;

                cancellation = null;
                loop = null;
                socket = null;

                // Cancelled and set to Off under the lock, so the background task cannot report a later state.
                cts?.Cancel();
                state.Value = RitsuChatState.Off;
            }

            disposeQuietly(current);
        }

        public void Dispose()
        {
            Disconnect();
            http.Dispose();
        }

        private async Task runAsync(CancellationToken ct)
        {
            TimeSpan backoff = min_delay;

            while (!ct.IsCancellationRequested)
            {
                bool subscribed = false;

                try
                {
                    setState(ct, RitsuChatState.Connecting);

                    bool revoked = await runConnectionAsync(ct, () =>
                    {
                        subscribed = true;
                        setState(ct, RitsuChatState.Connected);
                    }).ConfigureAwait(false);

                    if (revoked)
                    {
                        // Revoked, or signed out: no retry until the player connects again.
                        setState(ct, RitsuChatState.Off);
                        return;
                    }
                }
                catch (Exception)
                {
                    // The connection failed, timed out or was closed. Retry below, unless stopped.
                }

                if (ct.IsCancellationRequested)
                    return;

                if (subscribed)
                    backoff = min_delay;

                setState(ct, RitsuChatState.Retrying);

                try
                {
                    await delay(backoff, ct).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    return;
                }

                backoff = TimeSpan.FromTicks(Math.Min(backoff.Ticks * 2, max_delay.Ticks));
            }
        }

        /// <summary>
        /// Runs one connection until it drops (returns false) or is revoked (returns true). Follows a valid reconnect address with a handoff.
        /// </summary>
        private async Task<bool> runConnectionAsync(CancellationToken ct, Action onSubscribed)
        {
            var seen = new RecentIds();

            IRitsuTwitchSocket current = await connect(RitsuTwitchEndpoints.EventSubUri, ct).ConfigureAwait(false);

            try
            {
                adopt(current, ct);

                Welcome welcome = await awaitWelcomeAsync(current, ct).ConfigureAwait(false);

                if (!await subscribeAsync(welcome.SessionId, ct).ConfigureAwait(false))
                    return true;

                onSubscribed();

                while (true)
                {
                    string? text = await receiveAsync(current, welcome.KeepaliveSeconds, ct).ConfigureAwait(false);

                    if (text == null)
                        return false;

                    Step step = handleMessage(text, seen, out Uri? reconnect);

                    if (step == Step.Revoked)
                        return true;

                    if (step == Step.Reconnect)
                    {
                        // The old connection stays open until the new one has sent its welcome, so no event is lost.
                        // Subscriptions carry over, so nothing is subscribed again.
                        IRitsuTwitchSocket next = await connect(reconnect!, ct).ConfigureAwait(false);
                        Welcome handoff;

                        try
                        {
                            handoff = await awaitWelcomeAsync(next, ct).ConfigureAwait(false);
                            adopt(next, ct);
                        }
                        catch (Exception)
                        {
                            next.Dispose();
                            throw;
                        }

                        current.Dispose();
                        current = next;
                        welcome = handoff;
                    }
                }
            }
            finally
            {
                untrackSocket(current);
                current.Dispose();
            }
        }

        private async Task<Welcome> awaitWelcomeAsync(IRitsuTwitchSocket target, CancellationToken ct)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(welcome_timeout);

            string? text = await target.ReceiveAsync(timeout.Token).ConfigureAwait(false);

            if (text == null)
                throw new InvalidDataException("EventSub closed before the welcome.");

            checkSize(text);

            JObject root = parseEnvelope(text);

            if ((string?)root["metadata"]?["message_type"] != "session_welcome")
                throw new InvalidDataException("EventSub did not send a welcome first.");

            JToken? session = root["payload"]?["session"];
            string id = (string?)session?["id"] ?? string.Empty;

            if (id.Length == 0)
                throw new InvalidDataException("EventSub welcome has no session id.");

            int keepalive = (int?)session?["keepalive_timeout_seconds"] ?? default_keepalive_seconds;

            return new Welcome(id, Math.Clamp(keepalive, min_keepalive_seconds, max_keepalive_seconds));
        }

        /// <summary>
        /// Creates the chat subscription for the signed-in account. A 401 refreshes the token once and tries again.
        /// Returns false when the sign-in is revoked or no longer valid.
        /// </summary>
        private async Task<bool> subscribeAsync(string sessionId, CancellationToken ct)
        {
            string? rejected = null;

            for (int attempt = 0; attempt < 2; attempt++)
            {
                string? token = await auth.GetAccessTokenAsync(ct, rejected).ConfigureAwait(false);
                string? userId = auth.UserId;

                if (token == null || userId == null)
                    return false;

                var body = new
                {
                    type = SUBSCRIPTION_TYPE,
                    version = SUBSCRIPTION_VERSION,
                    condition = new { broadcaster_user_id = userId, user_id = userId },
                    transport = new { method = "websocket", session_id = sessionId }
                };

                using var request = new HttpRequestMessage(HttpMethod.Post, RitsuTwitchEndpoints.SubscriptionsUri);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                request.Headers.Add("Client-Id", auth.ClientId);
                request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");

                using var response = await http.SendAsync(request, ct).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                    return true;

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    rejected = token;
                    continue;
                }

                throw new RitsuTwitchAuthException($"Twitch did not subscribe to chat (HTTP {(int)response.StatusCode}).");
            }

            return false;
        }

        private Step handleMessage(string text, RecentIds seen, out Uri? reconnect)
        {
            reconnect = null;

            checkSize(text);

            JObject root = parseEnvelope(text);
            string type = (string?)root["metadata"]?["message_type"] ?? string.Empty;

            switch (type)
            {
                case "notification":
                    if (!seen.Add((string?)root["metadata"]?["message_id"]))
                        return Step.Continue;

                    deliver(root);
                    return Step.Continue;

                case "session_reconnect":
                    string? url = (string?)root["payload"]?["session"]?["reconnect_url"];

                    if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? address) || !RitsuTwitchEndpoints.IsAllowedReconnect(address))
                        throw new InvalidDataException("EventSub reconnect address is not on Twitch.");

                    reconnect = address;
                    return Step.Reconnect;

                case "revocation":
                    string status = (string?)root["payload"]?["subscription"]?["status"] ?? "unknown";
                    Logger.Log($"Twitch chat access was revoked ({status}).", LoggingTarget.Network);
                    return Step.Revoked;

                default:
                    // session_keepalive and anything else only reset the keepalive timer.
                    return Step.Continue;
            }
        }

        private void deliver(JObject root)
        {
            string subscription = (string?)root["metadata"]?["subscription_type"] ?? string.Empty;

            if (subscription != SUBSCRIPTION_TYPE)
                return;

            JToken? ev = root["payload"]?["event"];

            if (isOwnReply(ev))
                return;
            string login = (string?)ev?["chatter_user_login"] ?? string.Empty;
            string? text = (string?)ev?["message"]?["text"];

            if (login.Length == 0 || text == null)
                return;

            MessageReceived?.Invoke(new RitsuChatMessage(login, text));
        }

        // The replies this client posts come back as the streamer's own messages; they all start with "@" and are never read as
        // requests. The streamer's other messages are, so they can post a link themselves.
        private bool isOwnReply(JToken? ev)
        {
            if (ev == null || ((string?)ev["message"]?["text"])?.StartsWith('@') != true)
                return false;

            string? userId = auth.UserId;
            string? login = auth.Login;
            string chatterId = (string?)ev["chatter_user_id"] ?? string.Empty;
            string chatter = (string?)ev["chatter_user_login"] ?? string.Empty;

            return (userId != null && chatterId.Length > 0 && chatterId == userId)
                   || (login != null && chatter.Length > 0 && string.Equals(chatter, login, StringComparison.OrdinalIgnoreCase));
        }

        private static async Task<string?> receiveAsync(IRitsuTwitchSocket target, int keepaliveSeconds, CancellationToken ct)
        {
            // Twitch sends a keepalive or a notification within this window. A longer silence means the connection was lost.
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
            idle.CancelAfter(TimeSpan.FromSeconds(keepaliveSeconds) + keepalive_grace);

            string? text = await target.ReceiveAsync(idle.Token).ConfigureAwait(false);

            if (text != null)
                checkSize(text);

            return text;
        }

        private static void checkSize(string text)
        {
            if (text.Length > MAX_MESSAGE_CHARS)
                throw new InvalidDataException("EventSub message is too large.");
        }

        private static JObject parseEnvelope(string text)
        {
            try
            {
                return JObject.Parse(text);
            }
            catch (JsonException)
            {
                throw new InvalidDataException("EventSub message is not valid JSON.");
            }
        }

        /// <summary>
        /// Makes <paramref name="value"/> the socket that <see cref="Disconnect"/> closes. Throws when already stopped; the caller then closes it.
        /// </summary>
        private void adopt(IRitsuTwitchSocket value, CancellationToken ct)
        {
            lock (sync)
            {
                if (ct.IsCancellationRequested)
                    throw new OperationCanceledException(ct);

                socket = value;
            }
        }

        private void untrackSocket(IRitsuTwitchSocket value)
        {
            lock (sync)
            {
                if (socket == value)
                    socket = null;
            }
        }

        private void setState(CancellationToken ct, RitsuChatState value)
        {
            lock (sync)
            {
                if (!ct.IsCancellationRequested)
                    state.Value = value;
            }
        }

        private static void disposeQuietly(IRitsuTwitchSocket? target)
        {
            if (target == null)
                return;

            try
            {
                target.Dispose();
            }
            catch (Exception)
            {
                // Already closed or broken: nothing more to release.
            }
        }

        private enum Step
        {
            Continue,
            Reconnect,
            Revoked
        }

        private readonly record struct Welcome(string SessionId, int KeepaliveSeconds);

        /// <summary>
        /// The message ids already delivered on this connection. Twitch can deliver a message twice, so a repeat is skipped.
        /// </summary>
        private sealed class RecentIds
        {
            private readonly HashSet<string> ids = new HashSet<string>();
            private readonly Queue<string> order = new Queue<string>();

            /// <returns>False when <paramref name="id"/> was already seen.</returns>
            public bool Add(string? id)
            {
                if (string.IsNullOrEmpty(id))
                    return true;

                if (!ids.Add(id))
                    return false;

                order.Enqueue(id);

                if (order.Count > max_remembered_ids)
                    ids.Remove(order.Dequeue());

                return true;
            }
        }
    }
}
