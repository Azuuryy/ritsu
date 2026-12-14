// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// The default socket: a <see cref="ClientWebSocket"/> to an EventSub address on Twitch's domain.
    /// </summary>
    internal sealed class RitsuTwitchWebSocket : IRitsuTwitchSocket
    {
        /// <summary>
        /// The largest EventSub message accepted, in bytes. Chat notifications are far smaller.
        /// </summary>
        internal const int MAX_MESSAGE_BYTES = 64 * 1024;

        private const int chunk_size = 4096;

        private readonly ClientWebSocket socket;
        private readonly byte[] buffer = new byte[chunk_size];

        private RitsuTwitchWebSocket(ClientWebSocket socket)
        {
            this.socket = socket;
        }

        /// <summary>
        /// Opens a WebSocket to <paramref name="address"/>. Only wss to Twitch's domain is accepted.
        /// </summary>
        public static async Task<IRitsuTwitchSocket> ConnectAsync(Uri address, CancellationToken ct)
        {
            if (!RitsuTwitchEndpoints.IsAllowedReconnect(address))
                throw new InvalidOperationException("EventSub address is not on Twitch.");

            var client = new ClientWebSocket();

            try
            {
                await client.ConnectAsync(address, ct).ConfigureAwait(false);
                return new RitsuTwitchWebSocket(client);
            }
            catch (Exception)
            {
                client.Dispose();
                throw;
            }
        }

        public async Task<string?> ReceiveAsync(CancellationToken ct)
        {
            using var message = new MemoryStream();

            while (true)
            {
                var result = await socket.ReceiveAsync(buffer, ct).ConfigureAwait(false);

                if (result.MessageType == WebSocketMessageType.Close)
                    return null;

                if (result.MessageType != WebSocketMessageType.Text)
                    throw new InvalidDataException("EventSub sent a frame that is not text.");

                if (message.Length + result.Count > MAX_MESSAGE_BYTES)
                    throw new InvalidDataException("EventSub message is too large.");

                message.Write(buffer, 0, result.Count);

                if (result.EndOfMessage)
                    return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
            }
        }

        public void Dispose()
        {
            socket.Dispose();
        }
    }
}
