// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Bindables;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// A difficulty found in the library for a beatmap online ID.
    /// </summary>
    internal readonly record struct RitsuTwitchInstalled(string Hash, int SetId, string Title, double StarRating = 0);

    /// <summary>
    /// Connects the Twitch chat of the channel the player entered to the play queue. Chat, catalogue and library calls are
    /// injected so the controller can run without the game. Chat messages and state changes arrive off the update thread
    /// and are moved onto it with <c>schedule</c>; notifications posted during gameplay wait for <see cref="FlushNotices"/>.
    /// </summary>
    internal sealed class RitsuTwitchController : IDisposable
    {
        private readonly IRitsuChatSource chat;
        private readonly Func<int, RitsuTwitchInstalled?> findInstalled;
        private readonly Func<int, CancellationToken, Task<APIBeatmapSet>> lookupBeatmap;
        private readonly Func<int, CancellationToken, Task<APIBeatmapSet>> lookupSet;
        private readonly Func<string, bool> isQueued;
        private readonly Func<string, string, bool> addToQueue;
        private readonly Action<APIBeatmapSet> download;
        private readonly Func<int> currentRulesetId;
        private readonly Action<string> post;
        private readonly Func<bool> inGameplay;
        private readonly Action<Action> schedule;
        private readonly Bindable<bool> enabled;
        private readonly Bindable<string> channel;
        private readonly Bindable<bool> autoAdd;
        private readonly Bindable<string> blockedUsers;
        private readonly Bindable<bool> signedIn;
        private readonly RitsuTwitchRules rules;
        private readonly Bindable<RitsuChatState> state = new Bindable<RitsuChatState>(RitsuChatState.Off);
        private readonly RitsuTwitchRequests requests;
        private readonly List<string> deferredNotices = new List<string>();
        private readonly List<Action> unsubscribers = new List<Action>();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();

        // The connection target: a channel, or the signed-in account's own chat.
        private const string account_target = "signed-in";

        private string? connectedTarget;

        // Incremented on each connection change. A message raised before a change is dropped after it.
        private int generation;
        private bool disposed;

        /// <param name="chat">The chat source. The controller owns it and disposes it.</param>
        /// <param name="findInstalled">Finds an installed difficulty by beatmap online ID. Called on the update thread.</param>
        /// <param name="lookupBeatmap">Catalogue lookup of the set containing a beatmap ID.</param>
        /// <param name="lookupSet">Catalogue lookup of a beatmap set ID.</param>
        /// <param name="isQueued">Whether a difficulty, by hash, is in the play queue.</param>
        /// <param name="addToQueue">Adds an installed difficulty, by hash, and the viewer who requested it, to the play queue. Returns whether it was added.</param>
        /// <param name="download">Starts the download of a set the player chose.</param>
        /// <param name="currentRulesetId">The online ID of the selected ruleset.</param>
        /// <param name="post">Shows a notification.</param>
        /// <param name="inGameplay">Whether a play is running. Notifications wait until it ends.</param>
        /// <param name="schedule">Runs an action on the update thread.</param>
        /// <param name="enabled">Whether Twitch requests are enabled. Off connects nothing.</param>
        /// <param name="channel">The channel typed by the player. Applied when it changes, not on each keystroke.</param>
        /// <param name="autoAdd">Whether installed requests join the play queue without a click.</param>
        /// <param name="blockedUsers">Comma-separated viewer names whose links are ignored.</param>
        /// <param name="rules">The queue open or closed, the queue and per-viewer limits, and the star rating range.</param>
        /// <param name="now">The current time, for the viewer cooldown.</param>
        /// <param name="signedIn">Whether the player is signed in to Twitch. Signed in, the account's own chat is read and the typed channel is ignored. Changing it reconnects.</param>
        public RitsuTwitchController(
            IRitsuChatSource chat,
            Func<int, RitsuTwitchInstalled?> findInstalled,
            Func<int, CancellationToken, Task<APIBeatmapSet>> lookupBeatmap,
            Func<int, CancellationToken, Task<APIBeatmapSet>> lookupSet,
            Func<string, bool> isQueued,
            Func<string, string, bool> addToQueue,
            Action<APIBeatmapSet> download,
            Func<int> currentRulesetId,
            Action<string> post,
            Func<bool> inGameplay,
            Action<Action> schedule,
            Bindable<bool> enabled,
            Bindable<string> channel,
            Bindable<bool> autoAdd,
            Bindable<string> blockedUsers,
            RitsuTwitchRules rules,
            Func<DateTimeOffset>? now = null,
            Bindable<bool>? signedIn = null)
        {
            this.chat = chat;
            this.findInstalled = findInstalled;
            this.lookupBeatmap = lookupBeatmap;
            this.lookupSet = lookupSet;
            this.isQueued = isQueued;
            this.addToQueue = addToQueue;
            this.download = download;
            this.currentRulesetId = currentRulesetId;
            this.post = post;
            this.inGameplay = inGameplay;
            this.schedule = schedule;
            this.enabled = enabled;
            this.channel = channel;
            this.autoAdd = autoAdd;
            this.blockedUsers = blockedUsers;
            this.rules = rules;

            this.signedIn = new Bindable<bool>();

            if (signedIn != null)
                this.signedIn.BindTo(signedIn);

            requests = new RitsuTwitchRequests(resolveAsync, isQueued, now ?? (() => DateTimeOffset.UtcNow), rules);
            requests.Added += onRequestAdded;

            state.Value = chat.State.Value;

            // The chat source is owned by this controller, so its state binding ends with it.
            chat.State.BindValueChanged(e => schedule(() =>
            {
                if (!disposed)
                    state.Value = e.NewValue;
            }));

            chat.MessageReceived += onChatMessage;

            subscribe(enabled, _ => applyConnection());
            subscribe(channel, _ => applyConnection());
            subscribe(autoAdd, e =>
            {
                if (e.NewValue)
                    queueInstalled();
            });
            subscribe(blockedUsers, e => requests.Blocked = parseBlocked(e.NewValue));
            subscribe(this.signedIn, _ => applyConnection());

            requests.Blocked = parseBlocked(blockedUsers.Value);
            applyConnection();
        }

        /// <summary>
        /// The pending requests. Used on the update thread.
        /// </summary>
        public RitsuTwitchRequests Requests => requests;

        /// <summary>
        /// The connection state, moved onto the update thread.
        /// </summary>
        public IBindable<RitsuChatState> State => state;

        /// <summary>
        /// Adds a pending request to the play queue if its difficulty is installed, or downloads nothing.
        /// </summary>
        public void Accept(int beatmapId)
        {
            var request = findPending(beatmapId);
            if (request == null)
                return;

            string? hash = findInstalled(beatmapId)?.Hash ?? request.Hash;

            if (hash == null)
            {
                notify($"{request.Title} is not installed. Download it first.");
                return;
            }

            if (isQueued(hash))
            {
                requests.Remove(beatmapId);
                notify($"{request.Title} is already in the play queue.");
                return;
            }

            if (addToQueue(hash, request.Viewer))
            {
                requests.Queued(beatmapId, hash);
                notify($"Added {request.Title} to the play queue.");
                return;
            }

            notify($"{request.Title} can't be added to the play queue.");
        }

        /// <summary>
        /// Starts downloading the set of a pending request, from the catalogues, when it is not installed.
        /// </summary>
        public void Download(int beatmapId)
        {
            var request = findPending(beatmapId);
            if (request == null)
                return;

            if (findInstalled(beatmapId) != null)
            {
                notify($"{request.Title} is already installed. Accept it to add it to the play queue.");
                return;
            }

            _ = downloadAsync(request);
        }

        /// <summary>
        /// Removes a pending request without queueing it.
        /// </summary>
        public void Dismiss(int beatmapId) => requests.Remove(beatmapId);

        /// <summary>
        /// Called when beatmaps are added to the library: fills the hashes of pending requests, and queues them when auto add is on.
        /// </summary>
        public void BeatmapsInstalled()
        {
            if (disposed)
                return;

            requests.Installed(id => findInstalled(id)?.Hash);

            if (autoAdd.Value)
                queueInstalled();
        }

        /// <summary>
        /// Shows the notifications held back during gameplay, once no play is running.
        /// </summary>
        public void FlushNotices()
        {
            if (inGameplay() || deferredNotices.Count == 0)
                return;

            string[] notices = deferredNotices.ToArray();
            deferredNotices.Clear();

            foreach (string notice in notices)
                post(notice);
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            chat.MessageReceived -= onChatMessage;
            requests.Added -= onRequestAdded;

            foreach (var unsubscribe in unsubscribers)
                unsubscribe();

            unsubscribers.Clear();

            signedIn.UnbindAll();

            lifetime.Cancel();
            lifetime.Dispose();

            requests.Clear();
            chat.Dispose();
        }

        // Runs on the chat thread, so only the generation is read here; the message is handled on the update thread.
        private void onChatMessage(RitsuChatMessage message)
        {
            int seen = Volatile.Read(ref generation);

            schedule(() =>
            {
                if (disposed || seen != Volatile.Read(ref generation) || !enabled.Value)
                    return;

                _ = requests.ReceiveAsync(message);
            });
        }

        // Connects for an enabled, valid channel, or for the signed-in account's own chat. Changing the target clears the requests of the previous one.
        private void applyConnection()
        {
            if (disposed)
                return;

            bool account = signedIn.Value;
            string? login = enabled.Value && !account ? RitsuTwitchIrcSource.NormaliseChannel(channel.Value) : null;
            string? target = !enabled.Value ? null : account ? account_target : login == null ? null : "channel:" + login;

            if (target == connectedTarget)
                return;

            Interlocked.Increment(ref generation);

            chat.Disconnect();
            requests.Clear();
            connectedTarget = target;

            if (target != null)
                chat.Connect(account ? string.Empty : login!);
        }

        private void subscribe<T>(Bindable<T> bindable, Action<ValueChangedEvent<T>> handler)
        {
            bindable.ValueChanged += handler;
            unsubscribers.Add(() => bindable.ValueChanged -= handler);
        }

        private void onRequestAdded(RitsuTwitchRequest request)
        {
            if (autoAdd.Value && request.Hash != null && tryQueue(request))
            {
                notify($"Twitch request from {request.Viewer} added to the play queue: {request.Title}.");
                return;
            }

            notify($"Twitch request from {request.Viewer}: {request.Title}. Accept it or download it from the play queue.");
        }

        private void queueInstalled()
        {
            foreach (var request in requests.Pending)
            {
                if (request.Hash != null && tryQueue(request))
                    notify($"Added to the play queue from Twitch: {request.Title} (requested by {request.Viewer}).");
            }
        }

        // Removes the request when its difficulty is queued, or was already queued.
        private bool tryQueue(RitsuTwitchRequest request)
        {
            string hash = request.Hash!;

            if (isQueued(hash))
            {
                requests.Remove(request.BeatmapId);
                return false;
            }

            if (!addToQueue(hash, request.Viewer))
                return false;

            requests.Queued(request.BeatmapId, hash);
            return true;
        }

        private async Task downloadAsync(RitsuTwitchRequest request)
        {
            string title = request.Title;

            try
            {
                APIBeatmapSet set = await lookupSet(request.SetId, lifetime.Token).ConfigureAwait(true);

                schedule(() =>
                {
                    if (disposed)
                        return;

                    download(set);
                    notify($"Downloading {title}.");
                });
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
            {
            }
            catch (Exception)
            {
                schedule(() => notify($"{title} could not be found in the catalogues."));
            }
        }

        // Runs on the update thread: the requests resume on it, so the library lookups below are safe here.
        private async Task<RitsuTwitchRequest?> resolveAsync(RitsuTwitchLink link, CancellationToken token)
        {
            if (link.BeatmapId is int beatmapId)
            {
                var installed = findInstalled(beatmapId);

                if (installed is { } local)
                    return new RitsuTwitchRequest(string.Empty, local.SetId, beatmapId, local.Title, local.Hash, local.StarRating);

                APIBeatmapSet set = await lookupBeatmap(beatmapId, token).ConfigureAwait(true);

                if (set.Beatmaps.All(b => b.OnlineID != beatmapId))
                    return null;

                // a difficulty installed while the catalogue was answering is queued at once.
                var found = set.Beatmaps.First(b => b.OnlineID == beatmapId);
                return new RitsuTwitchRequest(string.Empty, set.OnlineID, beatmapId, $"{set.Title} [{found.DifficultyName}]", findInstalled(beatmapId)?.Hash, found.StarRating);
            }

            if (link.SetId is int setId)
            {
                APIBeatmapSet set = await lookupSet(setId, token).ConfigureAwait(true);
                APIBeatmap? difficulty = chooseDifficulty(set.Beatmaps);

                if (difficulty == null)
                    return null;

                return new RitsuTwitchRequest(string.Empty, set.OnlineID, difficulty.OnlineID, $"{set.Title} [{difficulty.DifficultyName}]", findInstalled(difficulty.OnlineID)?.Hash, difficulty.StarRating);
            }

            return null;
        }

        // The highest star rating of the selected ruleset (or of any ruleset when it has none) that is inside the star range.
        // When none is inside the range, the highest one is returned and the request is then rejected for its star rating.
        private APIBeatmap? chooseDifficulty(IEnumerable<APIBeatmap> difficulties)
        {
            var all = difficulties.ToList();
            int ruleset = currentRulesetId();

            var ofRuleset = all.Where(b => b.RulesetID == ruleset).ToList();
            var candidates = ofRuleset.Count > 0 ? ofRuleset : all;

            return candidates.Where(b => rules.IsInsideStarRange(b.StarRating)).OrderByDescending(b => b.StarRating).FirstOrDefault()
                   ?? candidates.OrderByDescending(b => b.StarRating).FirstOrDefault();
        }

        private RitsuTwitchRequest? findPending(int beatmapId) => requests.Pending.FirstOrDefault(r => r.BeatmapId == beatmapId);

        private void notify(string text)
        {
            if (inGameplay())
            {
                deferredNotices.Add(text);
                return;
            }

            post(text);
        }

        private static string[] parseBlocked(string value) => value
                                                              .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                                                              .Select(name => name.TrimStart('@'))
                                                              .Where(name => name.Length > 0)
                                                              .ToArray();
    }
}
