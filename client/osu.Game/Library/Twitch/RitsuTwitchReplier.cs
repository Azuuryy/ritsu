// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using System.Text.RegularExpressions;
using osu.Framework.Bindables;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// Replies in the signed-in account's chat to requests: that a request was added, or why it was not. Off by default, and only
    /// while signed in. Each reply is one short English line without a link. The streamer's own messages are never read as requests
    /// (see the EventSub source), so a reply cannot start a request or a loop.
    /// </summary>
    internal sealed class RitsuTwitchReplier : IDisposable
    {
        private static readonly Regex link_regex = new Regex(@"(?i)(://|^www\.|\.(com|net|org|io|tv|gg|sh|ly|me)(/|$))", RegexOptions.CultureInvariant);

        private readonly RitsuTwitchRequests requests;
        private readonly IBindable<bool> replies;
        private readonly IBindable<bool> signedIn;
        private readonly Action<string> send;

        /// <param name="requests">The requests whose results are announced.</param>
        /// <param name="replies">Whether replies are on (the player's choice).</param>
        /// <param name="signedIn">Whether the player is signed in. Replies are only sent while signed in.</param>
        /// <param name="send">Queues a chat message to the signed-in account.</param>
        public RitsuTwitchReplier(RitsuTwitchRequests requests, IBindable<bool> replies, IBindable<bool> signedIn, Action<string> send)
        {
            this.requests = requests ?? throw new ArgumentNullException(nameof(requests));
            this.replies = replies ?? throw new ArgumentNullException(nameof(replies));
            this.signedIn = signedIn ?? throw new ArgumentNullException(nameof(signedIn));
            this.send = send ?? throw new ArgumentNullException(nameof(send));

            requests.Added += onAdded;
            requests.Rejected += onRejected;
        }

        public void Dispose()
        {
            requests.Added -= onAdded;
            requests.Rejected -= onRejected;
        }

        private bool active => replies.Value && signedIn.Value;

        private void onAdded(RitsuTwitchRequest request)
        {
            if (active)
                send($"@{request.Viewer} added: {CleanTitle(request.Title)}");
        }

        private void onRejected(string viewer, RitsuTwitchRejection reason)
        {
            if (active)
                send($"@{viewer}, {Describe(reason)}.");
        }

        /// <summary>
        /// The short reason posted for a rejected request, without the final full stop.
        /// </summary>
        internal static string Describe(RitsuTwitchRejection reason) => reason switch
        {
            RitsuTwitchRejection.Closed => "requests are closed right now",
            RitsuTwitchRejection.QueueFull => "the queue is full",
            RitsuTwitchRejection.ViewerLimit => "you have reached your request limit",
            RitsuTwitchRejection.StarRating => "that star rating is outside the range",
            RitsuTwitchRejection.AlreadyQueued => "that map is already queued",
            RitsuTwitchRejection.NotFound => "that beatmap was not found",
            _ => "the request was not added",
        };

        /// <summary>
        /// Makes a beatmap title safe to post: no line breaks, no link, and no leading '/' or '.' that Twitch could read as a command.
        /// </summary>
        internal static string CleanTitle(string title)
        {
            string[] words = title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                                  .Where(word => !link_regex.IsMatch(word))
                                  .ToArray();

            string text = string.Join(' ', words).TrimStart(' ', '/', '.');

            return text.Length == 0 ? "a beatmap" : text;
        }
    }
}
