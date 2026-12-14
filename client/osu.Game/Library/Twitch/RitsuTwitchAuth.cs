// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using osu.Framework.Logging;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// How a sign-in attempt ended.
    /// </summary>
    internal enum RitsuTwitchSignInResult
    {
        Authorised,
        Denied,
        Expired,
        Cancelled,
        Failed
    }

    /// <summary>
    /// The code the player enters at the verification address. <see cref="DeviceCode"/> is a secret: it is hidden from <see cref="ToString"/>.
    /// </summary>
    internal sealed record RitsuTwitchDeviceCode(string UserCode, Uri VerificationUri, string DeviceCode, TimeSpan Interval, DateTimeOffset ExpiresAt)
    {
        public override string ToString() => $"RitsuTwitchDeviceCode({UserCode})";
    }

    /// <summary>
    /// A sign-in or token failure that can be shown to the player. Its message never contains a token or a response body.
    /// </summary>
    internal sealed class RitsuTwitchAuthException : Exception
    {
        public RitsuTwitchAuthException(string message)
            : base(message)
        {
        }
    }

    /// <summary>
    /// Signs the player in to Twitch with the device code flow, as a public client (no secret), and keeps the access token fresh.
    /// Only user:read:chat and user:write:chat are requested. An empty client id disables sign-in: no request is ever sent.
    /// </summary>
    internal sealed class RitsuTwitchAuth : IDisposable
    {
        /// <summary>
        /// The access token is refreshed this long before it expires.
        /// </summary>
        internal static readonly TimeSpan REFRESH_MARGIN = TimeSpan.FromMinutes(5);

        private static readonly TimeSpan default_interval = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan min_interval = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan max_interval = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan slow_down_step = TimeSpan.FromSeconds(5);

        private readonly string clientId;
        private readonly HttpClient http;
        private readonly IRitsuTwitchTokenStore store;
        private readonly Func<TimeSpan, CancellationToken, Task> delay;
        private readonly Func<DateTimeOffset> clock;
        private readonly SemaphoreSlim refreshLock = new SemaphoreSlim(1, 1);
        private readonly object sync = new object();

        private RitsuTwitchSession? session;

        /// <summary>
        /// Raised when Twitch refuses the refresh token, so the session has been removed. May be raised off the update thread.
        /// </summary>
        public event Action? SessionEnded;

        /// <param name="clientId">The Twitch application's client id. Empty means sign-in is unavailable.</param>
        /// <param name="handler">The HTTP handler. Defaults to the system handler; tests pass a fake.</param>
        /// <param name="store">Where the session is kept between runs.</param>
        /// <param name="delay">Waits between polls. Defaults to <see cref="Task.Delay(TimeSpan, CancellationToken)"/>; tests pass a no-op.</param>
        /// <param name="clock">The current time. Defaults to UTC now; tests pass a fixed clock.</param>
        public RitsuTwitchAuth(string clientId, HttpMessageHandler? handler, IRitsuTwitchTokenStore store, Func<TimeSpan, CancellationToken, Task>? delay = null, Func<DateTimeOffset>? clock = null)
        {
            this.clientId = clientId ?? string.Empty;
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.delay = delay ?? ((duration, token) => Task.Delay(duration, token));
            this.clock = clock ?? (() => DateTimeOffset.UtcNow);

            http = new HttpClient(handler ?? new SocketsHttpHandler()) { Timeout = TimeSpan.FromSeconds(20) };

            if (IsAvailable)
                session = store.Load();
        }

        /// <summary>
        /// Whether a client id is configured. When false, every method that would reach Twitch throws or returns null without sending a request.
        /// </summary>
        public bool IsAvailable => clientId.Length > 0;

        /// <summary>
        /// The client id sent with each request.
        /// </summary>
        internal string ClientId => clientId;

        /// <summary>
        /// The login of the signed-in account, or null when signed out.
        /// </summary>
        public string? Login
        {
            get
            {
                lock (sync)
                    return session?.Login;
            }
        }

        /// <summary>
        /// The user id of the signed-in account, or null when signed out.
        /// </summary>
        public string? UserId
        {
            get
            {
                lock (sync)
                    return session?.UserId;
            }
        }

        /// <summary>
        /// Requests a device code. The player enters <see cref="RitsuTwitchDeviceCode.UserCode"/> at <see cref="RitsuTwitchDeviceCode.VerificationUri"/>.
        /// </summary>
        /// <exception cref="RitsuTwitchAuthException">Sign-in is unavailable, Twitch refused, or the answer is incomplete or not on Twitch's domain.</exception>
        public async Task<RitsuTwitchDeviceCode> StartAsync(CancellationToken ct = default)
        {
            ensureAvailable();

            var (status, body) = await postFormAsync(RitsuTwitchEndpoints.DeviceUri, ct, ("client_id", clientId), ("scopes", RitsuTwitchEndpoints.SCOPES)).ConfigureAwait(false);

            if (!isSuccess(status))
                throw new RitsuTwitchAuthException($"Twitch did not start the sign-in (HTTP {(int)status}).");

            var device = parse<DeviceResponse>(body, "Twitch returned an unreadable sign-in response.");

            if (device == null || device.DeviceCode.Length == 0 || device.UserCode.Length == 0 || device.ExpiresIn <= 0)
                throw new RitsuTwitchAuthException("Twitch returned an incomplete sign-in response.");

            if (!Uri.TryCreate(device.VerificationUri, UriKind.Absolute, out Uri? verification) || !RitsuTwitchEndpoints.IsAllowedVerification(verification))
                throw new RitsuTwitchAuthException("Twitch returned a sign-in address that is not on Twitch.");

            TimeSpan interval = device.Interval > 0 ? TimeSpan.FromSeconds(device.Interval) : default_interval;

            return new RitsuTwitchDeviceCode(device.UserCode, verification, device.DeviceCode, clampInterval(interval), clock().AddSeconds(device.ExpiresIn));
        }

        /// <summary>
        /// Polls until the player authorises, refuses, the code expires or <paramref name="ct"/> is cancelled.
        /// On success the session is stored and <see cref="Login"/> and <see cref="UserId"/> are set.
        /// </summary>
        public async Task<RitsuTwitchSignInResult> WaitAsync(RitsuTwitchDeviceCode code, CancellationToken ct = default)
        {
            ensureAvailable();

            TimeSpan interval = clampInterval(code.Interval);

            try
            {
                while (true)
                {
                    await delay(interval, ct).ConfigureAwait(false);

                    if (clock() >= code.ExpiresAt)
                        return RitsuTwitchSignInResult.Expired;

                    var (status, body) = await postFormAsync(RitsuTwitchEndpoints.TokenUri, ct,
                        ("client_id", clientId),
                        ("scopes", RitsuTwitchEndpoints.SCOPES),
                        ("device_code", code.DeviceCode),
                        ("grant_type", "urn:ietf:params:oauth:grant-type:device_code")).ConfigureAwait(false);

                    if (isSuccess(status))
                    {
                        await storeSignInAsync(body, ct).ConfigureAwait(false);
                        return RitsuTwitchSignInResult.Authorised;
                    }

                    switch (errorCode(body))
                    {
                        case "authorization_pending":
                            break;

                        case "slow_down":
                            interval = clampInterval(interval + slow_down_step);
                            break;

                        case "access_denied":
                            return RitsuTwitchSignInResult.Denied;

                        case "expired_token":
                            return RitsuTwitchSignInResult.Expired;

                        default:
                            Logger.Log($"Twitch sign-in stopped (HTTP {(int)status}).", LoggingTarget.Network);
                            return RitsuTwitchSignInResult.Failed;
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return RitsuTwitchSignInResult.Cancelled;
            }
            catch (Exception)
            {
                Logger.Log("Twitch sign-in failed.", LoggingTarget.Network);
                return RitsuTwitchSignInResult.Failed;
            }
        }

        /// <summary>
        /// Returns an access token that is valid for at least <see cref="REFRESH_MARGIN"/>, refreshing it when needed.
        /// Only one refresh runs at a time. Returns null when signed out, or when Twitch no longer accepts the refresh token (the session is then removed).
        /// </summary>
        /// <param name="ct">Cancels the wait for a refresh.</param>
        /// <param name="rejectedToken">An access token Twitch just rejected. When it is still the current one, it is refreshed even if not yet expired.</param>
        /// <exception cref="RitsuTwitchAuthException">A refresh failed for a reason other than an invalid refresh token. The session is kept.</exception>
        public async Task<string?> GetAccessTokenAsync(CancellationToken ct = default, string? rejectedToken = null)
        {
            if (!IsAvailable)
                return null;

            RitsuTwitchSession? current = currentSession();

            if (current == null)
                return null;

            if (!needsRefresh(current, rejectedToken))
                return current.AccessToken;

            await refreshLock.WaitAsync(ct).ConfigureAwait(false);

            try
            {
                // Another caller may have refreshed while this one waited for the lock.
                current = currentSession();

                if (current == null)
                    return null;

                if (!needsRefresh(current, rejectedToken))
                    return current.AccessToken;

                return await refreshAsync(current, ct).ConfigureAwait(false);
            }
            finally
            {
                refreshLock.Release();
            }
        }

        /// <summary>
        /// Revokes the access token at Twitch and removes the session from this device.
        /// The session is removed even when Twitch cannot be reached.
        /// </summary>
        public async Task SignOutAsync(CancellationToken ct = default)
        {
            RitsuTwitchSession? current;

            lock (sync)
            {
                current = session;
                session = null;
            }

            try
            {
                if (current != null && IsAvailable)
                {
                    var (status, _) = await postFormAsync(RitsuTwitchEndpoints.RevokeUri, ct, ("client_id", clientId), ("token", current.AccessToken)).ConfigureAwait(false);

                    // 400 means Twitch no longer knows the token, so there is nothing left to revoke.
                    if (!isSuccess(status) && status != HttpStatusCode.BadRequest)
                        Logger.Log($"Twitch did not confirm the sign-out (HTTP {(int)status}).", LoggingTarget.Network);
                }
            }
            catch (RitsuTwitchAuthException)
            {
                Logger.Log("Could not reach Twitch to revoke the sign-in; it was removed from this device.", LoggingTarget.Network);
            }
            finally
            {
                store.Delete();
            }
        }

        /// <summary>
        /// Checks with Twitch that the signed-in token is still accepted. A rejected token is refreshed once; when that refresh is refused, the session is removed.
        /// Sends nothing when signed out or when no client id is set.
        /// </summary>
        /// <returns>False when signed out or when the session was removed; true when the sign-in is still valid.</returns>
        /// <exception cref="RitsuTwitchAuthException">Twitch could not be reached or answered unexpectedly. The session is kept.</exception>
        public async Task<bool> ValidateAsync(CancellationToken ct = default)
        {
            if (!IsAvailable)
                return false;

            RitsuTwitchSession? current = currentSession();

            if (current == null)
                return false;

            HttpStatusCode status = await validateStatusAsync(current.AccessToken, ct).ConfigureAwait(false);

            if (isSuccess(status))
                return true;

            if (status != HttpStatusCode.Unauthorized)
                throw new RitsuTwitchAuthException($"Twitch did not confirm the sign-in (HTTP {(int)status}).");

            return (await GetAccessTokenAsync(ct, current.AccessToken).ConfigureAwait(false)) != null;
        }

        public void Dispose()
        {
            http.Dispose();
            refreshLock.Dispose();
        }

        private async Task<string?> refreshAsync(RitsuTwitchSession current, CancellationToken ct)
        {
            var (status, body) = await postFormAsync(RitsuTwitchEndpoints.TokenUri, ct,
                ("grant_type", "refresh_token"),
                ("refresh_token", current.RefreshToken),
                ("client_id", clientId)).ConfigureAwait(false);

            if (status == HttpStatusCode.BadRequest || status == HttpStatusCode.Unauthorized)
            {
                // The refresh token is no longer valid (revoked, expired, or already used): the player has to sign in again.
                Logger.Log("Twitch sign-in is no longer valid; sign in again to use chat.", LoggingTarget.Network);

                lock (sync)
                {
                    if (session == current)
                        session = null;
                }

                store.Delete();
                SessionEnded?.Invoke();
                return null;
            }

            if (!isSuccess(status))
                throw new RitsuTwitchAuthException($"Twitch could not refresh the sign-in (HTTP {(int)status}).");

            TokenResponse token = parseToken(body);

            var refreshed = new RitsuTwitchSession(token.AccessToken, token.RefreshToken, clock().AddSeconds(token.ExpiresIn), current.Login, current.UserId);

            // The refresh token rotates. It is stored before the new access token is used.
            try
            {
                store.Save(refreshed);
            }
            catch (Exception)
            {
                Logger.Log("Could not save the refreshed Twitch sign-in; it is kept for this session only.", LoggingTarget.Network);
            }

            lock (sync)
                session = refreshed;

            return refreshed.AccessToken;
        }

        private async Task<HttpStatusCode> validateStatusAsync(string accessToken, CancellationToken ct)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, RitsuTwitchEndpoints.ValidateUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("OAuth", accessToken);

            try
            {
                using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
                return response.StatusCode;
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                throw new RitsuTwitchAuthException("Could not reach Twitch to confirm the sign-in.");
            }
        }

        private async Task storeSignInAsync(string tokenBody, CancellationToken ct)
        {
            TokenResponse token = parseToken(tokenBody);
            var (login, userId) = await validateAsync(token.AccessToken, ct).ConfigureAwait(false);

            var newSession = new RitsuTwitchSession(token.AccessToken, token.RefreshToken, clock().AddSeconds(token.ExpiresIn), login, userId);

            store.Save(newSession);

            lock (sync)
                session = newSession;
        }

        private async Task<(string Login, string UserId)> validateAsync(string accessToken, CancellationToken ct)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, RitsuTwitchEndpoints.ValidateUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("OAuth", accessToken);

            HttpStatusCode status;
            string body;

            try
            {
                using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
                status = response.StatusCode;
                body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                throw new RitsuTwitchAuthException("Could not reach Twitch to confirm the sign-in.");
            }

            if (!isSuccess(status))
                throw new RitsuTwitchAuthException("Twitch did not confirm the sign-in.");

            var validate = parse<ValidateResponse>(body, "Twitch returned an unreadable sign-in confirmation.");

            if (validate == null || validate.ClientId != clientId || validate.Login.Length == 0 || validate.UserId.Length == 0)
                throw new RitsuTwitchAuthException("Twitch confirmed a sign-in for another application or without a user.");

            return (validate.Login, validate.UserId);
        }

        private async Task<(HttpStatusCode Status, string Body)> postFormAsync(Uri uri, CancellationToken ct, params (string Key, string Value)[] pairs)
        {
            using var content = form(pairs);

            try
            {
                using var response = await http.PostAsync(uri, content, ct).ConfigureAwait(false);
                string body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

                return (response.StatusCode, body);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                throw new RitsuTwitchAuthException("Could not reach Twitch.");
            }
        }

        private RitsuTwitchSession? currentSession()
        {
            lock (sync)
                return session;
        }

        private bool needsRefresh(RitsuTwitchSession current, string? rejectedToken)
            => current.AccessToken == rejectedToken || current.ExpiresAt - REFRESH_MARGIN <= clock();

        private void ensureAvailable()
        {
            if (!IsAvailable)
                throw new RitsuTwitchAuthException("Twitch sign-in is not configured.");
        }

        private static TimeSpan clampInterval(TimeSpan interval)
            => interval < min_interval ? min_interval : interval > max_interval ? max_interval : interval;

        private static bool isSuccess(HttpStatusCode status) => (int)status >= 200 && (int)status < 300;

        private static FormUrlEncodedContent form(params (string Key, string Value)[] pairs)
            => new FormUrlEncodedContent(pairs.Select(p => new KeyValuePair<string, string>(p.Key, p.Value)));

        private static T parse<T>(string body, string failure)
            where T : class
        {
            try
            {
                return JsonConvert.DeserializeObject<T>(body) ?? throw new RitsuTwitchAuthException(failure);
            }
            catch (JsonException)
            {
                throw new RitsuTwitchAuthException(failure);
            }
        }

        private static TokenResponse parseToken(string body)
        {
            var token = parse<TokenResponse>(body, "Twitch returned an unreadable token response.");

            if (token.AccessToken.Length == 0 || token.RefreshToken.Length == 0 || token.ExpiresIn <= 0)
                throw new RitsuTwitchAuthException("Twitch returned an incomplete token response.");

            return token;
        }

        private static string errorCode(string body)
        {
            try
            {
                var error = JsonConvert.DeserializeObject<ErrorResponse>(body);

                if (error == null)
                    return string.Empty;

                return error.Error.Length > 0 ? error.Error : error.Message;
            }
            catch (JsonException)
            {
                return string.Empty;
            }
        }

        // The DTOs use empty strings for missing fields, so a short answer is rejected by the checks above rather than by null handling.
        private sealed class DeviceResponse
        {
            [JsonProperty("device_code")]
            public string DeviceCode { get; set; } = string.Empty;

            [JsonProperty("user_code")]
            public string UserCode { get; set; } = string.Empty;

            [JsonProperty("verification_uri")]
            public string VerificationUri { get; set; } = string.Empty;

            [JsonProperty("expires_in")]
            public int ExpiresIn { get; set; }

            [JsonProperty("interval")]
            public int Interval { get; set; }
        }

        private sealed class TokenResponse
        {
            [JsonProperty("access_token")]
            public string AccessToken { get; set; } = string.Empty;

            [JsonProperty("refresh_token")]
            public string RefreshToken { get; set; } = string.Empty;

            [JsonProperty("expires_in")]
            public int ExpiresIn { get; set; }
        }

        private sealed class ValidateResponse
        {
            [JsonProperty("client_id")]
            public string ClientId { get; set; } = string.Empty;

            [JsonProperty("login")]
            public string Login { get; set; } = string.Empty;

            [JsonProperty("user_id")]
            public string UserId { get; set; } = string.Empty;
        }

        private sealed class ErrorResponse
        {
            [JsonProperty("error")]
            public string Error { get; set; } = string.Empty;

            [JsonProperty("message")]
            public string Message { get; set; } = string.Empty;
        }
    }
}
