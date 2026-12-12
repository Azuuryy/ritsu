// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Bindables;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// Reads the chat through one of two sources: the anonymous reader of the typed channel while signed out, or the signed-in
    /// account's own chat (EventSub) while signed in. Only the active source's messages and state are passed on.
    /// The router owns both sources and disposes them.
    /// </summary>
    internal sealed class RitsuTwitchChatRouter : IRitsuChatSource
    {
        private readonly IRitsuChatSource anonymous;
        private readonly IRitsuChatSource account;
        private readonly IBindable<bool> signedIn;
        private readonly Bindable<RitsuChatState> state = new Bindable<RitsuChatState>(RitsuChatState.Off);
        private readonly object sync = new object();

        private IRitsuChatSource? active;

        /// <param name="anonymous">The anonymous reader of the typed channel, used while signed out.</param>
        /// <param name="account">The signed-in account's chat, used while signed in. The channel argument is ignored by this source.</param>
        /// <param name="signedIn">Whether the player is signed in. Read on each connection.</param>
        public RitsuTwitchChatRouter(IRitsuChatSource anonymous, IRitsuChatSource account, IBindable<bool> signedIn)
        {
            this.anonymous = anonymous ?? throw new ArgumentNullException(nameof(anonymous));
            this.account = account ?? throw new ArgumentNullException(nameof(account));
            this.signedIn = signedIn ?? throw new ArgumentNullException(nameof(signedIn));

            anonymous.MessageReceived += message => forward(anonymous, message);
            account.MessageReceived += message => forward(account, message);

            anonymous.State.BindValueChanged(e => follow(anonymous, e.NewValue));
            account.State.BindValueChanged(e => follow(account, e.NewValue));
        }

        /// <summary>
        /// Raised for each chat message of the active source. May be raised off the update thread.
        /// </summary>
        public event Action<RitsuChatMessage>? MessageReceived;

        /// <summary>
        /// The state of the active source. Changes may be raised off the update thread.
        /// </summary>
        public IBindable<RitsuChatState> State => state;

        /// <summary>
        /// Stops both sources, then connects the one that matches the sign-in state.
        /// </summary>
        public void Connect(string channel)
        {
            IRitsuChatSource next = signedIn.Value ? account : anonymous;

            lock (sync)
                active = next;

            anonymous.Disconnect();
            account.Disconnect();
            state.Value = RitsuChatState.Off;

            next.Connect(channel);
        }

        public void Disconnect()
        {
            lock (sync)
                active = null;

            anonymous.Disconnect();
            account.Disconnect();
            state.Value = RitsuChatState.Off;
        }

        public void Dispose()
        {
            anonymous.Dispose();
            account.Dispose();
        }

        private void forward(IRitsuChatSource source, RitsuChatMessage message)
        {
            bool isActive;

            lock (sync)
                isActive = source == active;

            if (isActive)
                MessageReceived?.Invoke(message);
        }

        private void follow(IRitsuChatSource source, RitsuChatState value)
        {
            bool isActive;

            lock (sync)
                isActive = source == active;

            if (isActive)
                state.Value = value;
        }
    }
}
