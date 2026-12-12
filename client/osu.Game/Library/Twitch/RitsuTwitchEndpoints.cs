// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// The Twitch addresses Ritsu uses for sign-in, EventSub and chat. Addresses that Twitch announces during a session
    /// (a verification address or an EventSub reconnect address) are only used when they are on Twitch's own domain.
    /// </summary>
    internal static class RitsuTwitchEndpoints
    {
        /// <summary>The public client id of Ritsu's Twitch application (no secret: the device code flow needs none).</summary>
        internal const string CLIENT_ID = "b2ql8h7e82crw4atx081p4swajzj76";

        /// <summary>The only scopes requested: reading and writing chat.</summary>
        internal const string SCOPES = "user:read:chat user:write:chat";

        internal static readonly Uri DeviceUri = new Uri("https://id.twitch.tv/oauth2/device");
        internal static readonly Uri TokenUri = new Uri("https://id.twitch.tv/oauth2/token");
        internal static readonly Uri ValidateUri = new Uri("https://id.twitch.tv/oauth2/validate");
        internal static readonly Uri RevokeUri = new Uri("https://id.twitch.tv/oauth2/revoke");
        internal static readonly Uri EventSubUri = new Uri("wss://eventsub.wss.twitch.tv/ws");
        internal static readonly Uri SubscriptionsUri = new Uri("https://api.twitch.tv/helix/eventsub/subscriptions");
        internal static readonly Uri ChatMessagesUri = new Uri("https://api.twitch.tv/helix/chat/messages");

        /// <summary>
        /// Whether a verification address announced by Twitch is https on twitch.tv or one of its subdomains.
        /// </summary>
        internal static bool IsAllowedVerification(Uri? address) => isTwitchAddress(address, "https");

        /// <summary>
        /// Whether an EventSub reconnect address announced by Twitch is wss on twitch.tv or one of its subdomains.
        /// </summary>
        internal static bool IsAllowedReconnect(Uri? address) => isTwitchAddress(address, "wss");

        private static bool isTwitchAddress(Uri? address, string scheme)
        {
            if (address == null || !address.IsAbsoluteUri)
                return false;

            if (!string.Equals(address.Scheme, scheme, StringComparison.Ordinal) || !address.IsDefaultPort || address.UserInfo.Length > 0)
                return false;

            string host = address.Host;

            return string.Equals(host, "twitch.tv", StringComparison.OrdinalIgnoreCase)
                   || host.EndsWith(".twitch.tv", StringComparison.OrdinalIgnoreCase);
        }
    }
}
