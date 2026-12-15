// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Graphics.Sprites;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;

namespace osu.Game.Offline.Ranked
{
    /// <summary>
    /// What happened to a score sent to the Ranked server.
    /// </summary>
    public enum RitsuRankedSubmitResult
    {
        /// <summary>The server kept the score.</summary>
        Accepted,

        /// <summary>The server does not accept scores from this build.</summary>
        Refused,

        /// <summary>The server no longer knows the session.</summary>
        Expired,

        /// <summary>The server could not be reached or failed.</summary>
        Offline,

        /// <summary>Nothing was sent (no session, another account, no beatmap hash or no build identity), or the server set the score aside.</summary>
        Skipped,
    }

    internal static class RitsuRankedSubmitFeedback
    {
        /// <summary>
        /// What the player is told, or null when there is nothing to say. The play itself is always kept locally.
        /// </summary>
        public static string? Message(RitsuRankedSubmitResult result) => result switch
        {
            RitsuRankedSubmitResult.Refused => "This version of Ritsu can't submit ranked scores. Update Ritsu to keep playing ranked.",
            RitsuRankedSubmitResult.Expired => "Your Ranked session expired. Sign in again from the Ranked button.",
            RitsuRankedSubmitResult.Offline => "The Ranked server can't be reached. This play is kept locally.",
            _ => null,
        };

        /// <summary>
        /// Tells the player what happened, and marks the session expired when the server refused it. Safe from any thread.
        /// </summary>
        public static void Report(RitsuRankedSubmitResult result, INotificationOverlay? notifications, RitsuRankedAuth? auth)
        {
            if (result == RitsuRankedSubmitResult.Expired)
                auth?.MarkExpired();

            if (Message(result) is string text)
                notifications?.Post(new SimpleNotification { Text = text, Icon = FontAwesome.Solid.ExclamationTriangle });
        }
    }
}
