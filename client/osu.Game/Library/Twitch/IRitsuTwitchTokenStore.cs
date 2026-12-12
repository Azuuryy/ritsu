// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// The signed-in Twitch session. The tokens are secrets: never log them or put them in an exception message.
    /// </summary>
    internal sealed record RitsuTwitchSession(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt, string Login, string UserId)
    {
        /// <summary>
        /// Hides the tokens, so that logging a session cannot leak them.
        /// </summary>
        public override string ToString() => $"RitsuTwitchSession({Login})";
    }

    /// <summary>
    /// Keeps the signed-in session between runs.
    /// </summary>
    internal interface IRitsuTwitchTokenStore
    {
        /// <summary>
        /// Returns the stored session, or null when signed out or when the stored data cannot be read.
        /// </summary>
        RitsuTwitchSession? Load();

        /// <summary>
        /// Replaces the stored session. Called with the rotated refresh token before that token is used.
        /// </summary>
        void Save(RitsuTwitchSession session);

        /// <summary>
        /// Removes the stored session. Does nothing when there is none.
        /// </summary>
        void Delete();
    }
}
