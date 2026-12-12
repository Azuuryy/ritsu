// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Logging;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// Sends messages to the signed-in account's own chat, one at a time and at most one every 1.5 seconds.
    /// The queue holds a few messages; when it is full the oldest queued message is dropped. Failures are logged without any secret.
    /// </summary>
    internal sealed class RitsuTwitchChatSender : IDisposable
    {
        /// <summary>
        /// Messages are cut to this many characters before they are sent.
        /// </summary>
        internal const int MAX_MESSAGE_CHARS = 500;

        /// <summary>
        /// The most messages waiting to be sent. The oldest is dropped when a newer one arrives.
        /// </summary>
        internal const int MAX_QUEUED = 8;

        internal static readonly TimeSpan MIN_INTERVAL = TimeSpan.FromSeconds(1.5);

        private readonly RitsuTwitchAuth auth;
        private readonly HttpClient http;
        private readonly Func<TimeSpan, CancellationToken, Task> delay;
        private readonly Func<DateTimeOffset> clock;
        private readonly Channel<string> queue;
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();

        /// <param name="auth">The signed-in account. Messages are dropped while signed out.</param>
        /// <param name="handler">The HTTP handler. Defaults to the system handler; tests pass a fake.</param>
        /// <param name="delay">Waits between messages. Defaults to <see cref="Task.Delay(TimeSpan, CancellationToken)"/>; tests pass a fake.</param>
        /// <param name="clock">The current time. Defaults to UTC now; tests pass a fixed clock.</param>
        public RitsuTwitchChatSender(RitsuTwitchAuth auth, HttpMessageHandler? handler = null, Func<TimeSpan, CancellationToken, Task>? delay = null, Func<DateTimeOffset>? clock = null)
        {
            this.auth = auth ?? throw new ArgumentNullException(nameof(auth));
            this.delay = delay ?? ((duration, token) => Task.Delay(duration, token));
            this.clock = clock ?? (() => DateTimeOffset.UtcNow);

            http = new HttpClient(handler ?? new SocketsHttpHandler()) { Timeout = TimeSpan.FromSeconds(20) };

            queue = Channel.CreateBounded<string>(new BoundedChannelOptions(MAX_QUEUED)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
            });

            _ = Task.Run(() => pumpAsync(queue.Reader, cancellation.Token));
        }

        /// <summary>
        /// Queues a message. Blank text is ignored. The text is trimmed and cut to <see cref="MAX_MESSAGE_CHARS"/> characters.
        /// </summary>
        public void Send(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;

            queue.Writer.TryWrite(truncate(text.Trim()));
        }

        public void Dispose()
        {
            queue.Writer.TryComplete();
            cancellation.Cancel();
            http.Dispose();
        }

        private static string truncate(string text)
        {
            if (text.Length <= MAX_MESSAGE_CHARS)
                return text;

            int length = MAX_MESSAGE_CHARS;

            // Do not leave half of a surrogate pair at the end.
            if (char.IsHighSurrogate(text[length - 1]))
                length--;

            return text[..length];
        }

        private async Task pumpAsync(ChannelReader<string> reader, CancellationToken ct)
        {
            DateTimeOffset? last = null;

            try
            {
                while (await reader.WaitToReadAsync(ct).ConfigureAwait(false))
                {
                    while (reader.TryRead(out string text))
                    {
                        if (last.HasValue)
                        {
                            TimeSpan wait = last.Value + MIN_INTERVAL - clock();

                            if (wait > TimeSpan.Zero)
                                await delay(wait, ct).ConfigureAwait(false);
                        }

                        last = clock();

                        await sendAsync(text, ct).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception) when (ct.IsCancellationRequested)
            {
                // Disposed: stop quietly.
            }
        }

        private async Task sendAsync(string text, CancellationToken ct)
        {
            string? broadcaster = auth.UserId;

            if (!auth.IsAvailable || broadcaster == null)
            {
                Logger.Log("Twitch chat message dropped: not signed in.", LoggingTarget.Network);
                return;
            }

            try
            {
                string? rejected = null;

                for (int attempt = 0; attempt < 2; attempt++)
                {
                    string? token = await auth.GetAccessTokenAsync(ct, rejected).ConfigureAwait(false);

                    if (token == null)
                    {
                        Logger.Log("Twitch chat message dropped: not signed in.", LoggingTarget.Network);
                        return;
                    }

                    var body = new { broadcaster_id = broadcaster, sender_id = broadcaster, message = text };

                    using var request = new HttpRequestMessage(HttpMethod.Post, RitsuTwitchEndpoints.ChatMessagesUri);
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    request.Headers.Add("Client-Id", auth.ClientId);
                    request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");

                    using var response = await http.SendAsync(request, ct).ConfigureAwait(false);

                    if (response.StatusCode == HttpStatusCode.Unauthorized)
                    {
                        rejected = token;
                        continue;
                    }

                    if (!response.IsSuccessStatusCode)
                    {
                        Logger.Log($"Twitch chat message not sent (HTTP {(int)response.StatusCode}).", LoggingTarget.Network);
                        return;
                    }

                    logDropReason(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                    return;
                }

                Logger.Log("Twitch chat message not sent: sign-in was rejected.", LoggingTarget.Network);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                Logger.Log("Twitch chat message not sent: the request failed.", LoggingTarget.Network);
            }
        }

        /// <summary>
        /// Twitch can accept a request and still not send the message (for example when held by AutoMod). Only the reason code is logged.
        /// </summary>
        private static void logDropReason(string body)
        {
            try
            {
                JToken? result = JObject.Parse(body)["data"]?[0];

                if ((bool?)result?["is_sent"] == true)
                    return;

                string code = (string?)result?["drop_reason"]?["code"] ?? "unknown";
                Logger.Log($"Twitch did not send the chat message ({code}).", LoggingTarget.Network);
            }
            catch (JsonException)
            {
                Logger.Log("Twitch chat message: unreadable response.", LoggingTarget.Network);
            }
        }
    }
}
