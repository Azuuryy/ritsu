// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Bindables;
using osu.Framework.Logging;

namespace osu.Game.Offline.Ranked
{
    public enum RitsuRankedState
    {
        SignedOut,
        Waiting,
        SignedIn,
        Expired,
        Unreachable,
    }

    /// <summary>
    /// Connects an osu! account to the Ranked server. The server runs the osu! authorisation in the browser;
    /// Ritsu only opens the server's page, waits for the result and keeps the session token it receives.
    /// Ritsu never sees the osu! password.
    /// </summary>
    internal sealed class RitsuRankedAuth : IDisposable
    {
        /// <summary>
        /// How long the server keeps a sign-in open, and how often Ritsu asks whether it finished.
        /// </summary>
        public static readonly TimeSpan SIGN_IN_TIMEOUT = TimeSpan.FromMinutes(5);

        public static readonly TimeSpan POLL_INTERVAL = TimeSpan.FromSeconds(2);

        private static int pollCount => (int)(SIGN_IN_TIMEOUT / POLL_INTERVAL);

        public IBindable<RitsuRankedState> State => state;
        public IBindable<RitsuRankedSession?> Session => session;

        /// <summary>
        /// While waiting, how long the browser sign-in stays valid.
        /// </summary>
        public TimeSpan WaitRemaining => TimeSpan.FromTicks(Math.Max(0, (pollCount - polls) * POLL_INTERVAL.Ticks));

        private readonly Bindable<RitsuRankedState> state = new Bindable<RitsuRankedState>();
        private readonly Bindable<RitsuRankedSession?> session = new Bindable<RitsuRankedSession?>();

        private readonly Uri origin;
        private readonly HttpClient http;
        private readonly RitsuRankedSessionStore store;
        private readonly Action<string> openUrl;
        private readonly Func<TimeSpan, CancellationToken, Task> delay;
        private readonly Action<Action> schedule;
        private readonly object sync = new object();

        private CancellationTokenSource? attempt;
        private string? browserUrl;
        private volatile int polls;

        /// <param name="origin">The Ranked server, from <see cref="RitsuRankedEndpoint"/>.</param>
        /// <param name="handler">The HTTP handler; tests pass a fake. Null uses a handler without redirects or cookies.</param>
        /// <param name="store">Where the session is kept: Ritsu's own data.</param>
        /// <param name="openUrl">Opens the server's sign-in page in the browser.</param>
        /// <param name="delay">Waits between checks; tests pass an instant one.</param>
        /// <param name="schedule">Runs a state change on the update thread. Defaults to running it at once.</param>
        public RitsuRankedAuth(Uri origin, HttpMessageHandler? handler, RitsuRankedSessionStore store, Action<string> openUrl,
                               Func<TimeSpan, CancellationToken, Task>? delay = null, Action<Action>? schedule = null)
        {
            this.origin = origin ?? throw new ArgumentNullException(nameof(origin));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.openUrl = openUrl ?? throw new ArgumentNullException(nameof(openUrl));
            this.delay = delay ?? ((duration, ct) => Task.Delay(duration, ct));
            this.schedule = schedule ?? (action => action());

            http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false })
            {
                Timeout = TimeSpan.FromSeconds(10),
            };

            // A saved session counts as signed in until a check says otherwise.
            var saved = store.Load();
            session.Value = saved;
            state.Value = saved == null ? RitsuRankedState.SignedOut : RitsuRankedState.SignedIn;
        }

        /// <summary>
        /// Opens the osu! authorisation in the browser and waits for it. Does nothing while a sign-in is already waiting.
        /// </summary>
        public async Task SignInAsync(CancellationToken cancellationToken)
        {
            CancellationTokenSource current;
            RitsuRankedState previous;

            lock (sync)
            {
                if (attempt != null)
                    return;

                current = attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                previous = session.Value == null ? RitsuRankedState.SignedOut : state.Value;
                polls = 0;
            }

            set(RitsuRankedState.Waiting);

            try
            {
                var started = JObject.Parse(await send("api/v1/auth/osu/start", new JObject(), current.Token).ConfigureAwait(false) ?? "{}");
                string? url = started.Value<string>("browser_url");

                if (url == null || !url.StartsWith(origin.AbsoluteUri, StringComparison.Ordinal))
                {
                    Logger.Log("The Ranked server returned a sign-in page on another address; it was not opened.", LoggingTarget.Network);
                    set(previous);
                    return;
                }

                browserUrl = url;
                openUrl(url);

                var claim = new JObject { ["state"] = started["state"], ["verifier"] = started["verifier"] };

                for (polls = 0; polls < pollCount; polls++)
                {
                    await delay(POLL_INTERVAL, current.Token).ConfigureAwait(false);

                    using var response = await post("api/v1/auth/osu/claim", claim, current.Token).ConfigureAwait(false);

                    if (response.StatusCode == HttpStatusCode.Accepted)
                        continue;

                    if (!response.IsSuccessStatusCode)
                    {
                        // Refused (restricted account, cancelled in the browser) or expired on the server.
                        set(previous);
                        return;
                    }

                    var body = JObject.Parse(await response.Content.ReadAsStringAsync(current.Token).ConfigureAwait(false));
                    var signedIn = readSession(body.Value<string>("token"), body["account"] as JObject);

                    if (signedIn == null)
                    {
                        set(previous);
                        return;
                    }

                    store.Save(signedIn);
                    set(RitsuRankedState.SignedIn, signedIn);
                    return;
                }

                set(previous);
            }
            catch (OperationCanceledException) when (current.IsCancellationRequested)
            {
                set(previous);
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
            {
                set(RitsuRankedState.Unreachable);
            }
            finally
            {
                lock (sync)
                {
                    attempt = null;
                    browserUrl = null;
                }

                current.Dispose();
            }
        }

        public void CancelSignIn()
        {
            lock (sync)
                attempt?.Cancel();
        }

        /// <summary>
        /// Opens the waiting sign-in page again, for a closed browser tab.
        /// </summary>
        public void ReopenBrowser()
        {
            string? url = browserUrl;
            if (url != null)
                openUrl(url);
        }

        /// <summary>
        /// Asks the server whether the saved session is still valid. Sends nothing without a saved session.
        /// </summary>
        public async Task CheckAsync()
        {
            var saved = session.Value;

            if (saved == null)
            {
                set(RitsuRankedState.SignedOut);
                return;
            }

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(origin, "api/v1/auth/session"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saved.Token.ToString());
                using var response = await http.SendAsync(request).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    set(RitsuRankedState.Expired, saved);
                    return;
                }

                if (!response.IsSuccessStatusCode)
                {
                    set(RitsuRankedState.Unreachable, saved);
                    return;
                }

                var refreshed = readSession(saved.Token.ToString(), JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false)));

                if (refreshed == null || refreshed.OsuId != saved.OsuId)
                {
                    set(RitsuRankedState.Unreachable, saved);
                    return;
                }

                store.Save(refreshed);
                set(RitsuRankedState.SignedIn, refreshed);
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
            {
                set(RitsuRankedState.Unreachable, saved);
            }
        }

        /// <summary>
        /// Tells the server to end the session, then forgets it. The session is forgotten even if the server does not answer.
        /// </summary>
        public async Task SignOutAsync()
        {
            var saved = session.Value;
            CancelSignIn();
            store.Clear();
            set(RitsuRankedState.SignedOut, null);

            if (saved == null)
                return;

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(origin, "api/v1/auth/session/logout"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saved.Token.ToString());
                using var _ = await http.SendAsync(request).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
            {
                Logger.Log("The Ranked server did not confirm the sign-out.", LoggingTarget.Network);
            }
        }

        /// <summary>
        /// Called when the server refuses the session during use (a score submission answered 401).
        /// </summary>
        public void MarkExpired()
        {
            if (session.Value is { } saved)
                set(RitsuRankedState.Expired, saved);
        }

        private static RitsuRankedSession? readSession(string? token, JObject? account)
        {
            if (!Guid.TryParse(token, out var parsed) || account == null)
                return null;

            long osuId = account.Value<long?>("osu_id") ?? 0;
            string? username = account.Value<string>("username");

            if (osuId <= 0 || string.IsNullOrWhiteSpace(username))
                return null;

            return new RitsuRankedSession(parsed, osuId, username, account.Value<string>("country_code") ?? string.Empty);
        }

        private Task<HttpResponseMessage> post(string path, JObject body, CancellationToken cancellationToken)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, new Uri(origin, path))
            {
                Content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json"),
            };
            return http.SendAsync(request, cancellationToken);
        }

        private async Task<string?> send(string path, JObject body, CancellationToken cancellationToken)
        {
            using var response = await post(path, body, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }

        private void set(RitsuRankedState newState) => set(newState, session.Value);

        private void set(RitsuRankedState newState, RitsuRankedSession? newSession) => schedule(() =>
        {
            session.Value = newSession;
            state.Value = newState;
        });

        public void Dispose()
        {
            CancelSignIn();
            http.Dispose();
        }
    }
}
