// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Bindables;

namespace osu.Game.Library.Twitch
{
    internal readonly record struct RitsuChatMessage(string User, string Text);

    internal enum RitsuChatState
    {
        Off,
        Connecting,
        Connected,
        Retrying
    }

    /// <summary>
    /// A read-only source of chat messages. Implementations never send chat messages.
    /// </summary>
    internal interface IRitsuChatSource : IDisposable
    {
        /// <summary>
        /// Raised for each chat message. May be raised off the update thread.
        /// </summary>
        event Action<RitsuChatMessage>? MessageReceived;

        /// <summary>
        /// The connection state. Changes may be raised off the update thread.
        /// </summary>
        IBindable<RitsuChatState> State { get; }

        /// <summary>
        /// Connects to a normalised channel name, replacing any current connection.
        /// </summary>
        void Connect(string channel);

        void Disconnect();
    }
}
