// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace osu.Game.Library.Twitch
{
    // Hash is null while the difficulty is not installed. StarRating is the installed or catalogue rating, checked against the star range.
    internal sealed record RitsuTwitchRequest(string Viewer, int SetId, int BeatmapId, string Title, string? Hash, double StarRating = 0);

    /// <summary>
    /// Why a viewer's link was not added. Cooldowns and blocked viewers are never reported.
    /// </summary>
    internal enum RitsuTwitchRejection
    {
        Closed,
        QueueFull,
        ViewerLimit,
        StarRating,
        AlreadyQueued,
        NotFound
    }

    /// <summary>
    /// The pending Twitch requests for this session. Calls come from the update thread, and resolutions resume on it
    /// (the game thread has its own synchronisation context), so the events and the queue check run there too.
    /// </summary>
    internal sealed class RitsuTwitchRequests
    {
        /// <summary>
        /// The hard cap on pending requests, whatever the queue limit setting.
        /// </summary>
        internal const int MAX_PENDING = 50;

        internal static readonly TimeSpan VIEWER_COOLDOWN = TimeSpan.FromSeconds(1);

        private const int max_tracked_viewers = 256;

        private readonly Func<RitsuTwitchLink, CancellationToken, Task<RitsuTwitchRequest?>> resolve;
        private readonly Func<string, bool> isQueued;
        private readonly Func<DateTimeOffset> now;
        private readonly RitsuTwitchRules rules;
        private readonly object sync = new object();
        private readonly List<RitsuTwitchRequest> pending = new List<RitsuTwitchRequest>();
        // each link being resolved, with the viewer who posted it.
        private readonly Dictionary<RitsuTwitchLink, string> inFlight = new Dictionary<RitsuTwitchLink, string>();

        // the viewer of each request moved to the play queue, by difficulty hash.
        private readonly Dictionary<string, string> queuedViewers = new Dictionary<string, string>();
        private readonly Dictionary<string, DateTimeOffset> lastRequestByViewer = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

        private HashSet<string> blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private CancellationTokenSource cancellation = new CancellationTokenSource();
        private int generation;

        /// <param name="resolve">Finds the request for a link. The Viewer it returns is replaced by the chatting viewer.</param>
        /// <param name="isQueued">Whether a difficulty, by hash, is already in the play queue.</param>
        /// <param name="now">The current time, used for the viewer cooldown.</param>
        /// <param name="rules">The queue state and limits. Defaults to the default settings.</param>
        public RitsuTwitchRequests(Func<RitsuTwitchLink, CancellationToken, Task<RitsuTwitchRequest?>> resolve,
                                   Func<string, bool> isQueued, Func<DateTimeOffset> now, RitsuTwitchRules? rules = null)
        {
            this.resolve = resolve;
            this.isQueued = isQueued;
            this.now = now;
            this.rules = rules ?? RitsuTwitchRules.CreateDefault();
        }

        /// <summary>
        /// Viewer names, case-insensitive, whose links are ignored. Setting it also removes their pending requests.
        /// </summary>
        public IReadOnlyCollection<string> Blocked
        {
            get
            {
                lock (sync)
                    return blocked;
            }
            set
            {
                bool removed;

                lock (sync)
                {
                    blocked = new HashSet<string>(value, StringComparer.OrdinalIgnoreCase);
                    removed = pending.RemoveAll(r => blocked.Contains(r.Viewer)) > 0;
                }

                if (removed)
                    Changed?.Invoke();
            }
        }

        public IReadOnlyList<RitsuTwitchRequest> Pending
        {
            get
            {
                lock (sync)
                    return pending.ToArray();
            }
        }

        public event Action<RitsuTwitchRequest>? Added;

        public event Action? Changed;

        /// <summary>
        /// Raised when a viewer's link is not added, with the reason. Nothing listens yet.
        /// </summary>
        public event Action<string, RitsuTwitchRejection>? Rejected;

        /// <summary>
        /// Reads the links in a chat message and resolves each new one. One cooldown applies per message.
        /// </summary>
        public async Task ReceiveAsync(RitsuChatMessage message)
        {
            IReadOnlyList<RitsuTwitchLink> links = RitsuTwitchLinks.Parse(message.Text);

            if (links.Count == 0)
                return;

            var started = new List<(RitsuTwitchLink Link, int Generation, CancellationToken Token)>();
            var rejections = new List<RitsuTwitchRejection>();

            lock (sync)
            {
                if (blocked.Contains(message.User))
                    return;

                if (!rules.Open.Value)
                {
                    rejections.Add(RitsuTwitchRejection.Closed);
                }
                else
                {
                    DateTimeOffset time = now();

                    if (lastRequestByViewer.TryGetValue(message.User, out var last) && time - last < VIEWER_COOLDOWN)
                        return;

                    lastRequestByViewer[message.User] = time;
                    pruneViewers(time);

                    foreach (var link in links)
                    {
                        if (inFlight.ContainsKey(link))
                            continue;

                        if (requestsOf(message.User) >= rules.EffectiveViewerLimit)
                        {
                            rejections.Add(RitsuTwitchRejection.ViewerLimit);
                            break;
                        }

                        // Resolutions in flight count towards the limit, so late results cannot overflow it.
                        if (requestCount() >= rules.EffectiveQueueLimit)
                        {
                            rejections.Add(RitsuTwitchRejection.QueueFull);
                            break;
                        }

                        inFlight.Add(link, message.User);
                        started.Add((link, generation, cancellation.Token));
                    }
                }
            }

            foreach (var reason in rejections)
                Rejected?.Invoke(message.User, reason);

            if (started.Count == 0)
                return;

            await Task.WhenAll(started.Select(s => resolveOneAsync(s.Link, message.User, s.Generation, s.Token))).ConfigureAwait(true);
        }

        /// <summary>
        /// Removes the pending request for a beatmap.
        /// </summary>
        public void Remove(int beatmapId)
        {
            bool removed;

            lock (sync)
                removed = pending.RemoveAll(r => r.BeatmapId == beatmapId) > 0;

            if (removed)
                Changed?.Invoke();
        }

        /// <summary>
        /// Removes the pending request for a beatmap which went to the play queue. It counts for its viewer until it leaves the queue.
        /// </summary>
        public void Queued(int beatmapId, string hash)
        {
            lock (sync)
            {
                var request = pending.FirstOrDefault(r => r.BeatmapId == beatmapId);
                if (request != null)
                    queuedViewers[hash] = request.Viewer;
            }

            Remove(beatmapId);
        }

        /// <summary>
        /// Fills the hash of pending requests whose difficulty is now installed.
        /// </summary>
        public void Installed(Func<int, string?> hashOfBeatmap)
        {
            bool changed = false;

            lock (sync)
            {
                for (int i = 0; i < pending.Count; i++)
                {
                    var request = pending[i];

                    if (request.Hash != null)
                        continue;

                    string? hash = hashOfBeatmap(request.BeatmapId);

                    if (hash == null)
                        continue;

                    pending[i] = request with { Hash = hash };
                    changed = true;
                }
            }

            if (changed)
                Changed?.Invoke();
        }

        /// <summary>
        /// Drops all pending requests and cooldowns, and cancels resolutions still running.
        /// </summary>
        public void Clear()
        {
            CancellationTokenSource previous;

            lock (sync)
            {
                generation++;
                inFlight.Clear();
                pending.Clear();
                queuedViewers.Clear();
                lastRequestByViewer.Clear();

                previous = cancellation;
                cancellation = new CancellationTokenSource();
            }

            previous.Cancel();
            Changed?.Invoke();
        }

        private async Task resolveOneAsync(RitsuTwitchLink link, string viewer, int resolveGeneration, CancellationToken token)
        {
            RitsuTwitchRequest? resolved;

            try
            {
                resolved = await resolve(link, token).ConfigureAwait(true);
            }
            catch (Exception)
            {
                // A failed lookup adds nothing; the link can be posted again later.
                resolved = null;
            }

            RitsuTwitchRequest? added = null;
            RitsuTwitchRejection? rejection = null;

            lock (sync)
            {
                // Clear ran while this resolution was in flight: its result is dropped.
                if (resolveGeneration != generation)
                    return;

                inFlight.Remove(link);

                if (resolved == null)
                    rejection = RitsuTwitchRejection.NotFound;
                else if (rules.IsOutsideStarRange(resolved.StarRating))
                    rejection = RitsuTwitchRejection.StarRating;
                else if (pending.Any(r => r.BeatmapId == resolved.BeatmapId) || (resolved.Hash != null && isQueued(resolved.Hash)))
                    rejection = RitsuTwitchRejection.AlreadyQueued;
                else if (requestCount() >= rules.EffectiveQueueLimit)
                    rejection = RitsuTwitchRejection.QueueFull;
                else
                {
                    added = resolved with { Viewer = viewer };
                    pending.Add(added);
                }
            }

            if (rejection is { } reason)
                Rejected?.Invoke(viewer, reason);

            if (added == null)
                return;

            Added?.Invoke(added);
            Changed?.Invoke();
        }

        // Called under the lock. Forgets the queued requests which were played or removed since.
        private void forgetPlayed()
        {
            foreach (string hash in queuedViewers.Keys.Where(hash => !isQueued(hash)).ToList())
                queuedViewers.Remove(hash);
        }

        // Called under the lock. Every request holding a place: pending, being resolved, or still in the play queue.
        private int requestCount()
        {
            forgetPlayed();
            return pending.Count + inFlight.Count + queuedViewers.Count;
        }

        // Called under the lock.
        private int requestsOf(string viewer)
        {
            forgetPlayed();

            return pending.Count(r => isViewer(r.Viewer)) + inFlight.Values.Count(isViewer) + queuedViewers.Values.Count(isViewer);

            bool isViewer(string name) => string.Equals(name, viewer, StringComparison.OrdinalIgnoreCase);
        }

        // Called under the lock. Forgets cooldowns that have expired once there are too many viewers.
        private void pruneViewers(DateTimeOffset time)
        {
            if (lastRequestByViewer.Count <= max_tracked_viewers)
                return;

            var expired = lastRequestByViewer.Where(kv => time - kv.Value >= VIEWER_COOLDOWN).Select(kv => kv.Key).ToList();

            foreach (string viewer in expired)
                lastRequestByViewer.Remove(viewer);
        }
    }
}
