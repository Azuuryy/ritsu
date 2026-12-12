// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Bindables;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// Reads a Twitch channel's chat over IRC, anonymously (justinfan) and read-only.
    /// Only NICK, JOIN and PONG are ever sent. No token or account is used.
    /// </summary>
    internal sealed class RitsuTwitchIrcSource : IRitsuChatSource
    {
        internal const int MAX_LINE_LENGTH = 4096;

        private const string host = "irc.chat.twitch.tv";
        private const int port = 6697;

        private static readonly TimeSpan min_delay = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan max_delay = TimeSpan.FromSeconds(60);

        private static readonly Regex channel_url_regex = new Regex(@"^(?:https?://)?(?:www\.)?twitch\.tv/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly char[] url_terminators = { '/', '?', '#' };

        private static readonly Regex login_regex = new Regex(@"^[a-z0-9_]{4,25}\z", RegexOptions.CultureInvariant);

        // Twitch pings about every five minutes: a longer silence means the connection was lost without being closed.
        private static readonly TimeSpan default_idle_timeout = TimeSpan.FromMinutes(6);

        private readonly TimeSpan idleTimeout;
        private readonly Func<CancellationToken, Task<Stream>> open;
        private readonly Func<TimeSpan, CancellationToken, Task> delay;
        private readonly Bindable<RitsuChatState> state = new Bindable<RitsuChatState>(RitsuChatState.Off);
        private readonly object sync = new object();

        private CancellationTokenSource? cancellation;
        private Task? loop;
        private Stream? connection;

        /// <summary>
        /// Raised for each chat message. May be raised off the update thread.
        /// </summary>
        public event Action<RitsuChatMessage>? MessageReceived;

        /// <summary>
        /// Changes may be raised off the update thread.
        /// </summary>
        public IBindable<RitsuChatState> State => state;

        /// <param name="open">Opens the connection. Defaults to TLS to irc.chat.twitch.tv:6697; tests pass a fake.</param>
        /// <param name="delay">Waits between reconnection attempts. Defaults to <see cref="Task.Delay(TimeSpan, CancellationToken)"/>; tests pass a no-op.</param>
        /// <param name="idleTimeout">How long without any data before reconnecting.</param>
        public RitsuTwitchIrcSource(Func<CancellationToken, Task<Stream>>? open = null, Func<TimeSpan, CancellationToken, Task>? delay = null, TimeSpan? idleTimeout = null)
        {
            this.idleTimeout = idleTimeout ?? default_idle_timeout;
            this.open = open ?? openTwitchAsync;
            this.delay = delay ?? ((duration, token) => Task.Delay(duration, token));
        }

        /// <summary>
        /// Returns the lower-case login for a channel typed as a name, "#name" or a twitch.tv URL,
        /// or null when the input is not a valid Twitch login (4 to 25 characters of a-z, 0-9 and _).
        /// </summary>
        public static string? NormaliseChannel(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return null;

            string value = input.Trim();

            var url = channel_url_regex.Match(value);

            if (url.Success)
            {
                value = value[url.Length..];

                int end = value.IndexOfAny(url_terminators);

                if (end >= 0)
                    value = value[..end];
            }

            value = value.TrimStart('#').ToLowerInvariant();

            return login_regex.IsMatch(value) ? value : null;
        }

        /// <summary>
        /// Parses a PRIVMSG line. The text is returned as plain data.
        /// </summary>
        internal static bool TryParse(string line, out RitsuChatMessage message)
        {
            message = default;

            string rest = line;

            // IRC tags are not requested, but skip them if a server sends them.
            if (rest.StartsWith('@'))
            {
                int tagsEnd = rest.IndexOf(' ');

                if (tagsEnd < 0)
                    return false;

                rest = rest[(tagsEnd + 1)..];
            }

            if (!rest.StartsWith(':'))
                return false;

            int prefixEnd = rest.IndexOf(' ');

            if (prefixEnd < 0)
                return false;

            string prefix = rest[1..prefixEnd];
            int bang = prefix.IndexOf('!');

            if (bang <= 0)
                return false;

            string user = prefix[..bang];

            rest = rest[(prefixEnd + 1)..];

            if (!rest.StartsWith("PRIVMSG ", StringComparison.Ordinal))
                return false;

            int textStart = rest.IndexOf(" :", StringComparison.Ordinal);

            if (textStart < 0)
                return false;

            message = new RitsuChatMessage(user, rest[(textStart + 2)..]);
            return true;
        }

        public void Connect(string channel)
        {
            Disconnect();

            string? login = NormaliseChannel(channel);

            if (login == null)
                return;

            var cts = new CancellationTokenSource();

            lock (sync)
            {
                cancellation = cts;
                loop = Task.Run(() => runAsync(login, cts.Token));
            }
        }

        /// <summary>
        /// Stops the background task and closes the connection. Returns without waiting for the task:
        /// closing the connection unblocks any pending read.
        /// </summary>
        public void Disconnect()
        {
            CancellationTokenSource? cts;
            Stream? current;

            lock (sync)
            {
                cts = cancellation;
                current = connection;

                cancellation = null;
                loop = null;
                connection = null;

                // cancelled and set to Off under the lock, so the background task cannot report a later state.
                cts?.Cancel();
                state.Value = RitsuChatState.Off;
            }

            closeQuietly(current);
        }

        public void Dispose()
        {
            Disconnect();
        }

        private static async Task<Stream> openTwitchAsync(CancellationToken ct)
        {
            var tcp = new TcpClient();
            SslStream? ssl = null;

            try
            {
                await tcp.ConnectAsync(host, port, ct).ConfigureAwait(false);

                ssl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false);
                await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, ct).ConfigureAwait(false);

                return ssl;
            }
            catch
            {
                closeQuietly(ssl);
                tcp.Dispose();
                throw;
            }
        }

        private async Task runAsync(string login, CancellationToken ct)
        {
            string nick = $"justinfan{Random.Shared.Next(10000, 100000)}";
            TimeSpan backoff = min_delay;

            while (!ct.IsCancellationRequested)
            {
                bool joined = false;

                try
                {
                    setState(ct, RitsuChatState.Connecting);

                    Stream stream = await open(ct).ConfigureAwait(false);

                    bool keep;

                    lock (sync)
                    {
                        keep = !ct.IsCancellationRequested;

                        if (keep)
                            connection = stream;
                    }

                    if (!keep)
                    {
                        closeQuietly(stream);
                        return;
                    }

                    try
                    {
                        await writeLineAsync(stream, $"NICK {nick}", ct).ConfigureAwait(false);
                        await writeLineAsync(stream, $"JOIN #{login}", ct).ConfigureAwait(false);

                        await readLoopAsync(stream, login, () =>
                        {
                            joined = true;
                            setState(ct, RitsuChatState.Connected);
                        }, ct).ConfigureAwait(false);
                    }
                    finally
                    {
                        lock (sync)
                        {
                            if (connection == stream)
                                connection = null;
                        }

                        closeQuietly(stream);
                    }
                }
                catch (Exception)
                {
                    // The connection failed or was closed. Retry below, unless stopped.
                }

                if (ct.IsCancellationRequested)
                    return;

                if (joined)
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

        private async Task readLoopAsync(Stream stream, string login, Action onJoined, CancellationToken ct)
        {
            byte[] chunk = new byte[1024];
            byte[] line = new byte[MAX_LINE_LENGTH];
            int length = 0;
            bool overflow = false;

            while (true)
            {
                int read;

                using (var idle = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    idle.CancelAfter(idleTimeout);
                    read = await stream.ReadAsync(chunk, idle.Token).ConfigureAwait(false);
                }

                if (read == 0)
                    return;

                for (int i = 0; i < read; i++)
                {
                    byte b = chunk[i];

                    if (b != (byte)'\n')
                    {
                        // Bytes beyond the limit are dropped until the end of the line, so memory stays bounded.
                        if (length < MAX_LINE_LENGTH)
                            line[length++] = b;
                        else
                            overflow = true;

                        continue;
                    }

                    if (!overflow)
                    {
                        string text = Encoding.UTF8.GetString(line, 0, length).TrimEnd('\r');
                        await handleLineAsync(stream, login, text, onJoined, ct).ConfigureAwait(false);
                    }

                    length = 0;
                    overflow = false;
                }
            }
        }

        private async Task handleLineAsync(Stream stream, string login, string text, Action onJoined, CancellationToken ct)
        {
            if (text == "PING" || text.StartsWith("PING ", StringComparison.Ordinal))
            {
                await writeLineAsync(stream, "PONG" + text[4..], ct).ConfigureAwait(false);
                return;
            }

            if (TryParse(text, out var message))
            {
                MessageReceived?.Invoke(message);
                return;
            }

            if (isJoinReply(text, login))
                onJoined();
        }

        private static bool isJoinReply(string text, string login)
        {
            string[] tokens = text.Split(' ');

            if (tokens.Length < 3 || !tokens[0].StartsWith(':'))
                return false;

            return (tokens[1] == "JOIN" && tokens[2] == "#" + login) || tokens[1] == "366";
        }

        private static async Task writeLineAsync(Stream stream, string line, CancellationToken ct)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(line + "\r\n");

            await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }

        private void setState(CancellationToken ct, RitsuChatState value)
        {
            lock (sync)
            {
                if (!ct.IsCancellationRequested)
                    state.Value = value;
            }
        }

        private static void closeQuietly(Stream? stream)
        {
            if (stream == null)
                return;

            try
            {
                stream.Dispose();
            }
            catch (Exception)
            {
                // Already closed or broken: nothing more to release.
            }
        }
    }
}
