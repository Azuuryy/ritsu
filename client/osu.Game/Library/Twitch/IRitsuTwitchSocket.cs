// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// A text-message connection to EventSub. Tests pass a fake, so no network is used.
    /// </summary>
    internal interface IRitsuTwitchSocket : IDisposable
    {
        /// <summary>
        /// Returns the next text message, or null when the server closed the connection.
        /// Throws when the connection fails, or when a message is larger than the bound.
        /// </summary>
        Task<string?> ReceiveAsync(CancellationToken ct);
    }
}
