// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Game.Library.Twitch;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTwitchAuthTest
    {
        private const string device_url = "https://id.twitch.tv/oauth2/device";
        private const string token_url = "https://id.twitch.tv/oauth2/token";
        private const string validate_url = "https://id.twitch.tv/oauth2/validate";
        private const string revoke_url = "https://id.twitch.tv/oauth2/revoke";

        private const string device_body = "{\"device_code\":\"device-secret\",\"user_code\":\"ABCD-EFGH\",\"verification_uri\":\"https://www.twitch.tv/activate\",\"expires_in\":1800,\"interval\":5}";
        private const string token_body = "{\"access_token\":\"access-1\",\"refresh_token\":\"refresh-1\",\"expires_in\":14400,\"token_type\":\"bearer\"}";
        private const string validate_body = "{\"client_id\":\"test-client\",\"login\":\"nomi\",\"user_id\":\"123\",\"expires_in\":14000}";

        private static readonly DateTimeOffset start = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

        private RitsuTwitchFakeHandler handler = null!;
        private RitsuTwitchMemoryTokenStore store = null!;
        private DateTimeOffset now;
        private ConcurrentQueue<TimeSpan> delays = null!;

        [SetUp]
        public void SetUp()
        {
            handler = new RitsuTwitchFakeHandler();
            store = new RitsuTwitchMemoryTokenStore();
            now = start;
            delays = new ConcurrentQueue<TimeSpan>();
        }

        [Test]
        public async Task EmptyClientIdSendsNoRequest()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));

            using var auth = createAuth(string.Empty);

            Assert.That(auth.IsAvailable, Is.False);
            Assert.That(auth.Login, Is.Null);
            Assert.ThrowsAsync<RitsuTwitchAuthException>(() => auth.StartAsync());
            Assert.ThrowsAsync<RitsuTwitchAuthException>(() => auth.WaitAsync(sampleCode()));
            Assert.That(await auth.GetAccessTokenAsync(), Is.Null);

            await auth.SignOutAsync();

            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public async Task StartReturnsCodeAndVerificationAddress()
        {
            handler.Respond(device_url, HttpStatusCode.OK, device_body);

            using var auth = createAuth("test-client");

            var code = await auth.StartAsync();

            Assert.That(code.UserCode, Is.EqualTo("ABCD-EFGH"));
            Assert.That(code.VerificationUri, Is.EqualTo(new Uri("https://www.twitch.tv/activate")));
            Assert.That(code.Interval, Is.EqualTo(TimeSpan.FromSeconds(5)));
            Assert.That(code.ExpiresAt, Is.EqualTo(start.AddSeconds(1800)));

            var request = handler.Requests.Single();
            Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(request.Url, Is.EqualTo(device_url));
            Assert.That(decodeForm(request.Body), Does.Contain("client_id=test-client"));
            Assert.That(decodeForm(request.Body), Does.Contain("scopes=user:read:chat user:write:chat"));

            // The device code is a secret and must not appear in logs.
            Assert.That(code.ToString(), Does.Not.Contain("device-secret"));
        }

        [Test]
        public async Task RejectsVerificationAddressOnAnotherHost()
        {
            handler.Respond(device_url, HttpStatusCode.OK, device_body.Replace("https://www.twitch.tv/activate", "https://evil.example/activate"));

            using var auth = createAuth("test-client");

            Assert.ThrowsAsync<RitsuTwitchAuthException>(() => auth.StartAsync());
        }

        [Test]
        public async Task WaitPollsThroughPendingAndSlowDown()
        {
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"status\":400,\"message\":\"authorization_pending\"}");
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"status\":400,\"message\":\"slow_down\"}");
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"status\":400,\"message\":\"authorization_pending\"}");
            handler.Respond(token_url, HttpStatusCode.OK, token_body);
            handler.Respond(validate_url, HttpStatusCode.OK, validate_body);

            using var auth = createAuth("test-client");

            var result = await auth.WaitAsync(sampleCode());

            Assert.That(result, Is.EqualTo(RitsuTwitchSignInResult.Authorised));
            Assert.That(delays.Select(d => d.TotalSeconds).ToArray(), Is.EqualTo(new double[] { 5, 5, 10, 10 }));
            Assert.That(auth.Login, Is.EqualTo("nomi"));
            Assert.That(auth.UserId, Is.EqualTo("123"));
            Assert.That(store.Session?.RefreshToken, Is.EqualTo("refresh-1"));

            var poll = handler.Requests.First(r => r.Url == token_url);
            Assert.That(decodeForm(poll.Body), Does.Contain("grant_type=urn:ietf:params:oauth:grant-type:device_code"));
            Assert.That(decodeForm(poll.Body), Does.Contain("device_code=device-secret"));

            var validate = handler.Requests.Single(r => r.Url == validate_url);
            Assert.That(validate.Authorization, Is.EqualTo("OAuth access-1"));
        }

        [Test]
        public async Task RefusalReturnsDenied()
        {
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"status\":400,\"message\":\"access_denied\"}");

            using var auth = createAuth("test-client");

            Assert.That(await auth.WaitAsync(sampleCode()), Is.EqualTo(RitsuTwitchSignInResult.Denied));
            Assert.That(store.Session, Is.Null);
            Assert.That(auth.Login, Is.Null);
        }

        [Test]
        public async Task ExpiredTokenErrorReturnsExpired()
        {
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"status\":400,\"message\":\"expired_token\"}");

            using var auth = createAuth("test-client");

            Assert.That(await auth.WaitAsync(sampleCode()), Is.EqualTo(RitsuTwitchSignInResult.Expired));
        }

        [Test]
        public async Task CodeRunningOutOfTimeReturnsExpiredWithoutPolling()
        {
            using var auth = createAuth("test-client");

            var code = sampleCode() with { ExpiresAt = start.AddSeconds(1) };

            // The first wait (5 s) passes the code's expiry.
            Assert.That(await auth.WaitAsync(code), Is.EqualTo(RitsuTwitchSignInResult.Expired));
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public async Task CancellationReturnsCancelled()
        {
            using var auth = new RitsuTwitchAuth("test-client", handler, store, (duration, token) => Task.FromCanceled(token), () => now);

            using var cancel = new CancellationTokenSource();
            cancel.Cancel();

            Assert.That(await auth.WaitAsync(sampleCode(), cancel.Token), Is.EqualTo(RitsuTwitchSignInResult.Cancelled));
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public async Task ValidationForAnotherApplicationFailsTheSignIn()
        {
            handler.Respond(token_url, HttpStatusCode.OK, token_body);
            handler.Respond(validate_url, HttpStatusCode.OK, validate_body.Replace("test-client", "someone-else"));

            using var auth = createAuth("test-client");

            Assert.That(await auth.WaitAsync(sampleCode()), Is.EqualTo(RitsuTwitchSignInResult.Failed));
            Assert.That(store.Session, Is.Null);
        }

        [Test]
        public async Task ExpiredAccessTokenIsRefreshedAndRotatedRefreshTokenIsStored()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddMinutes(-1));
            handler.Respond(token_url, HttpStatusCode.OK, "{\"access_token\":\"access-2\",\"refresh_token\":\"refresh-2\",\"expires_in\":14400}");

            using var auth = createAuth("test-client");

            Assert.That(await auth.GetAccessTokenAsync(), Is.EqualTo("access-2"));
            Assert.That(store.Session?.RefreshToken, Is.EqualTo("refresh-2"));

            var request = handler.Requests.Single();
            Assert.That(decodeForm(request.Body), Does.Contain("refresh_token=refresh-1"));
            Assert.That(decodeForm(request.Body), Does.Contain("grant_type=refresh_token"));
            Assert.That(decodeForm(request.Body), Does.Not.Contain("client_secret"));
        }

        [Test]
        public async Task FreshAccessTokenIsReturnedWithoutRequest()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));

            using var auth = createAuth("test-client");

            Assert.That(await auth.GetAccessTokenAsync(), Is.EqualTo("access-1"));
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public async Task RejectedAccessTokenIsRefreshedEvenBeforeExpiry()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(token_url, HttpStatusCode.OK, "{\"access_token\":\"access-2\",\"refresh_token\":\"refresh-2\",\"expires_in\":14400}");

            using var auth = createAuth("test-client");

            Assert.That(await auth.GetAccessTokenAsync(default, "access-1"), Is.EqualTo("access-2"));
            Assert.That(handler.Requests, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task RejectedRefreshTokenEndsTheSignIn()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddMinutes(-1));
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"status\":400,\"message\":\"Invalid refresh token\"}");

            using var auth = createAuth("test-client");

            Assert.That(await auth.GetAccessTokenAsync(), Is.Null);
            Assert.That(store.Session, Is.Null);
            Assert.That(auth.Login, Is.Null);
        }

        [Test]
        public async Task TransientRefreshFailureKeepsTheSignIn()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddMinutes(-1));
            handler.Respond(token_url, HttpStatusCode.InternalServerError, "{\"message\":\"oops\"}");

            using var auth = createAuth("test-client");

            var exception = Assert.ThrowsAsync<RitsuTwitchAuthException>(() => auth.GetAccessTokenAsync());

            Assert.That(store.Session, Is.Not.Null);
            Assert.That(exception!.Message, Does.Not.Contain("refresh-1"));
            Assert.That(exception.Message, Does.Not.Contain("access-1"));
        }

        [Test]
        public async Task ConcurrentCallsRefreshOnlyOnce()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddMinutes(-1));
            handler.Respond(token_url, HttpStatusCode.OK, "{\"access_token\":\"access-2\",\"refresh_token\":\"refresh-2\",\"expires_in\":14400}");

            using var auth = createAuth("test-client");

            string?[] tokens = await Task.WhenAll(auth.GetAccessTokenAsync(), auth.GetAccessTokenAsync(), auth.GetAccessTokenAsync());

            Assert.That(tokens, Is.All.EqualTo("access-2"));
            Assert.That(handler.Requests.Count(r => r.Url == token_url), Is.EqualTo(1));
        }

        [Test]
        public async Task SignOutRevokesAndDeletes()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(revoke_url, HttpStatusCode.OK, string.Empty);

            using var auth = createAuth("test-client");

            await auth.SignOutAsync();

            var request = handler.Requests.Single();
            Assert.That(request.Url, Is.EqualTo(revoke_url));
            Assert.That(decodeForm(request.Body), Does.Contain("token=access-1"));
            Assert.That(decodeForm(request.Body), Does.Contain("client_id=test-client"));

            Assert.That(store.Session, Is.Null);
            Assert.That(store.Deletes, Is.GreaterThanOrEqualTo(1));
            Assert.That(auth.Login, Is.Null);
        }

        [Test]
        public async Task SignOutRemovesSessionWhenRevokeFails()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(revoke_url, HttpStatusCode.InternalServerError, string.Empty);

            using var auth = createAuth("test-client");

            await auth.SignOutAsync();

            Assert.That(store.Session, Is.Null);
        }

        [Test]
        public void SavedSessionRestoresLoginOnStart()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));

            using var auth = createAuth("test-client");

            Assert.That(auth.Login, Is.EqualTo("nomi"));
            Assert.That(auth.UserId, Is.EqualTo("123"));
        }

        [TestCase("https://www.twitch.tv/activate", "https", true)]
        [TestCase("https://twitch.tv/activate", "https", true)]
        [TestCase("https://id.twitch.tv/activate", "https", true)]
        [TestCase("http://www.twitch.tv/activate", "https", false)]
        [TestCase("https://evil.example/activate", "https", false)]
        [TestCase("https://eviltwitch.tv/activate", "https", false)]
        [TestCase("https://twitch.tv.evil.example/activate", "https", false)]
        [TestCase("https://user@www.twitch.tv/activate", "https", false)]
        [TestCase("https://www.twitch.tv:8443/activate", "https", false)]
        [TestCase("wss://eventsub.wss.twitch.tv/ws", "wss", true)]
        [TestCase("wss://eventsub.wss.evil.example/ws", "wss", false)]
        [TestCase("https://eventsub.wss.twitch.tv/ws", "wss", false)]
        public void AddressesAnnouncedByTwitchMustBeOnItsDomain(string address, string scheme, bool allowed)
        {
            var uri = new Uri(address);

            bool result = scheme == "wss"
                ? RitsuTwitchEndpoints.IsAllowedReconnect(uri)
                : RitsuTwitchEndpoints.IsAllowedVerification(uri);

            Assert.That(result, Is.EqualTo(allowed));
        }

        [Test]
        public async Task ValidateKeepsSessionWhenTwitchConfirmsIt()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(validate_url, HttpStatusCode.OK, validate_body);

            using var auth = createAuth("test-client");

            Assert.That(await auth.ValidateAsync(), Is.True);

            var request = handler.Requests.Single();
            Assert.That(request.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(request.Url, Is.EqualTo(validate_url));
            Assert.That(request.Authorization, Is.EqualTo("OAuth access-1"));
            Assert.That(store.Session, Is.Not.Null);
            Assert.That(store.Deletes, Is.EqualTo(0));
        }

        [Test]
        public async Task ValidateRefreshesOnceWhenRejectedAndKeepsTheSessionWhenRefreshed()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(validate_url, HttpStatusCode.Unauthorized, "{}");
            handler.Respond(token_url, HttpStatusCode.OK, token_body);

            using var auth = createAuth("test-client");

            Assert.That(await auth.ValidateAsync(), Is.True);
            Assert.That(handler.Requests.Select(r => r.Url), Is.EqualTo(new[] { validate_url, token_url }));
            Assert.That(decodeForm(handler.Requests[1].Body), Does.Contain("grant_type=refresh_token"));
            Assert.That(store.Session, Is.Not.Null);
            Assert.That(store.Deletes, Is.EqualTo(0));
        }

        [Test]
        public async Task ValidateDropsTheSessionWhenTheRefreshIsRefused()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(validate_url, HttpStatusCode.Unauthorized, "{}");
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"error\":\"invalid_grant\"}");

            using var auth = createAuth("test-client");
            int ended = 0;
            auth.SessionEnded += () => ended++;

            Assert.That(await auth.ValidateAsync(), Is.False);
            Assert.That(store.Session, Is.Null);
            Assert.That(auth.Login, Is.Null);
            Assert.That(ended, Is.EqualTo(1));
        }

        [Test]
        public void ValidateKeepsTheSessionWhenTwitchCannotBeReached()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));

            // No response is queued, so the fake handler fails the request as a network error would.
            using var auth = createAuth("test-client");

            Assert.ThrowsAsync<RitsuTwitchAuthException>(() => auth.ValidateAsync());
            Assert.That(store.Session, Is.Not.Null);
            Assert.That(auth.Login, Is.EqualTo("nomi"));
        }

        [Test]
        public async Task ValidateSendsNothingWithoutASessionOrClientId()
        {
            using (var signedOut = createAuth("test-client"))
                Assert.That(await signedOut.ValidateAsync(), Is.False);

            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));

            using (var noClientId = createAuth(string.Empty))
                Assert.That(await noClientId.ValidateAsync(), Is.False);

            Assert.That(handler.Requests, Is.Empty);
        }

        private RitsuTwitchAuth createAuth(string clientId)
            => new RitsuTwitchAuth(clientId, handler, store, (duration, token) =>
            {
                delays.Enqueue(duration);
                now += duration;
                return Task.CompletedTask;
            }, () => now);

        private RitsuTwitchDeviceCode sampleCode()
            => new RitsuTwitchDeviceCode("ABCD-EFGH", new Uri("https://www.twitch.tv/activate"), "device-secret", TimeSpan.FromSeconds(5), start.AddMinutes(30));

        internal static string decodeForm(string body) => Uri.UnescapeDataString(body.Replace('+', ' '));
    }

    /// <summary>
    /// Answers HTTP requests from queued responses, one queue per address. Records every request. Never touches the network.
    /// </summary>
    internal sealed class RitsuTwitchFakeHandler : HttpMessageHandler
    {
        private readonly object sync = new object();
        private readonly Dictionary<string, Queue<(HttpStatusCode Status, string Body)>> responses = new Dictionary<string, Queue<(HttpStatusCode Status, string Body)>>();
        private readonly List<RitsuTwitchFakeRequest> requests = new List<RitsuTwitchFakeRequest>();

        /// <summary>
        /// When set, every request waits on this task after it is recorded. Used to hold a request in flight.
        /// </summary>
        public Task? Gate { get; set; }

        public IReadOnlyList<RitsuTwitchFakeRequest> Requests
        {
            get
            {
                lock (sync)
                    return requests.ToArray();
            }
        }

        public void Respond(string url, HttpStatusCode status, string body)
        {
            lock (sync)
            {
                if (!responses.TryGetValue(url, out var queue))
                    responses[url] = queue = new Queue<(HttpStatusCode, string)>();

                queue.Enqueue((status, body));
            }
        }

        public static RitsuTwitchSession SignedIn(DateTimeOffset expires)
            => new RitsuTwitchSession("access-1", "refresh-1", expires, "nomi", "123");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.GetLeftPart(UriPartial.Path);
            string body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            string? authorization = request.Headers.Authorization?.ToString();
            string? clientId = request.Headers.TryGetValues("Client-Id", out var values) ? values.FirstOrDefault() : null;

            (HttpStatusCode Status, string Body) response;

            lock (sync)
            {
                requests.Add(new RitsuTwitchFakeRequest(request.Method, url, body, authorization, clientId));

                if (!responses.TryGetValue(url, out var queue) || queue.Count == 0)
                    throw new InvalidOperationException($"No response queued for {url}.");

                response = queue.Dequeue();
            }

            if (Gate != null)
                await Gate.WaitAsync(cancellationToken);

            return new HttpResponseMessage(response.Status) { Content = new StringContent(response.Body) };
        }
    }

    internal sealed record RitsuTwitchFakeRequest(HttpMethod Method, string Url, string Body, string? Authorization, string? ClientId);

    /// <summary>
    /// Keeps the session in memory and counts writes.
    /// </summary>
    internal sealed class RitsuTwitchMemoryTokenStore : IRitsuTwitchTokenStore
    {
        public RitsuTwitchSession? Session { get; set; }

        public int Deletes { get; private set; }

        public RitsuTwitchSession? Load() => Session;

        public void Save(RitsuTwitchSession session) => Session = session;

        public void Delete()
        {
            Session = null;
            Deletes++;
        }
    }
}
