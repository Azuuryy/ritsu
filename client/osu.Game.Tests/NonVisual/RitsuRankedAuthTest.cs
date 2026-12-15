// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Offline.Ranked;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuRankedAuthTest
    {
        private const string origin = "https://ranked.test/";
        private const string start = origin + "api/v1/auth/osu/start";
        private const string claim = origin + "api/v1/auth/osu/claim";
        private const string session_url = origin + "api/v1/auth/session";
        private const string logout = origin + "api/v1/auth/session/logout";

        private static readonly Guid token = Guid.Parse("11111111-2222-3333-4444-555555555555");

        private TemporaryNativeStorage storage = null!;
        private RitsuTwitchFakeHandler handler = null!;
        private List<string> opened = null!;

        [SetUp]
        public void SetUp()
        {
            storage = new TemporaryNativeStorage($"ritsu-ranked-auth-{Guid.NewGuid():N}");
            handler = new RitsuTwitchFakeHandler();
            opened = new List<string>();
        }

        [TearDown]
        public void TearDown() => storage.Dispose();

        private RitsuRankedSessionStore store => new RitsuRankedSessionStore(storage);

        private RitsuRankedAuth create(Func<TimeSpan, CancellationToken, Task>? delay = null)
            => new RitsuRankedAuth(new Uri(origin), handler, store, opened.Add, delay ?? ((_, _) => Task.CompletedTask));

        private void respondStart(string browserUrl = origin + "api/v1/auth/osu/browser/s1")
            => handler.Respond(start, HttpStatusCode.OK, $@"{{""browser_url"":""{browserUrl}"",""state"":""{Guid.NewGuid()}"",""verifier"":""{Guid.NewGuid()}""}}");

        private void respondClaimed()
            => handler.Respond(claim, HttpStatusCode.OK, $@"{{""token"":""{token}"",""account"":{{""osu_id"":42,""username"":""osu handle"",""country_code"":""FR""}}}}");

        [Test]
        public async Task SignInPollsUntilTheClaimSucceedsAndSavesTheSession()
        {
            respondStart();
            handler.Respond(claim, HttpStatusCode.Accepted, string.Empty);
            handler.Respond(claim, HttpStatusCode.Accepted, string.Empty);
            respondClaimed();
            using var auth = create();

            await auth.SignInAsync(CancellationToken.None);

            Assert.That(auth.State.Value, Is.EqualTo(RitsuRankedState.SignedIn));
            Assert.That(auth.Session.Value, Is.EqualTo(new RitsuRankedSession(token, 42, "osu handle", "FR")));
            Assert.That(store.Load(), Is.EqualTo(auth.Session.Value));
            Assert.That(opened, Is.EqualTo(new[] { origin + "api/v1/auth/osu/browser/s1" }));
            Assert.That(handler.Requests.Count(r => r.Url == claim), Is.EqualTo(3));
        }

        [Test]
        public async Task ForeignBrowserUrlIsNeverOpened()
        {
            respondStart("https://elsewhere.test/api/v1/auth/osu/browser/s1");
            using var auth = create();

            await auth.SignInAsync(CancellationToken.None);

            Assert.That(opened, Is.Empty);
            Assert.That(auth.State.Value, Is.EqualTo(RitsuRankedState.SignedOut));
            Assert.That(handler.Requests.Any(r => r.Url == claim), Is.False);
        }

        [Test]
        public async Task CancelStopsPolling()
        {
            respondStart();
            for (int i = 0; i < 200; i++)
                handler.Respond(claim, HttpStatusCode.Accepted, string.Empty);

            var waiting = new TaskCompletionSource();
            using var auth = create(async (_, ct) =>
            {
                waiting.TrySetResult();
                await Task.Delay(Timeout.Infinite, ct);
            });

            var signIn = auth.SignInAsync(CancellationToken.None);
            await waiting.Task;
            Assert.That(auth.State.Value, Is.EqualTo(RitsuRankedState.Waiting));

            auth.CancelSignIn();
            await signIn;

            Assert.That(auth.State.Value, Is.EqualTo(RitsuRankedState.SignedOut));
            Assert.That(handler.Requests.Count(r => r.Url == claim), Is.Zero);
        }

        [Test]
        public async Task ExpiryReturnsToSignedOut()
        {
            respondStart();
            for (int i = 0; i < 200; i++)
                handler.Respond(claim, HttpStatusCode.Accepted, string.Empty);
            using var auth = create();

            await auth.SignInAsync(CancellationToken.None);

            Assert.That(auth.State.Value, Is.EqualTo(RitsuRankedState.SignedOut));
            Assert.That(handler.Requests.Count(r => r.Url == claim), Is.EqualTo(150));
            Assert.That(store.Load(), Is.Null);
        }

        [Test]
        public async Task SecondSignInWhileWaitingDoesNothing()
        {
            respondStart();
            handler.Respond(claim, HttpStatusCode.Accepted, string.Empty);
            respondClaimed();
            var release = new TaskCompletionSource();
            using var auth = create((_, ct) => release.Task.WaitAsync(ct));

            var first = auth.SignInAsync(CancellationToken.None);
            await auth.SignInAsync(CancellationToken.None);
            release.SetResult();
            await first;

            Assert.That(handler.Requests.Count(r => r.Url == start), Is.EqualTo(1));
            Assert.That(auth.State.Value, Is.EqualTo(RitsuRankedState.SignedIn));
        }

        [TestCase(HttpStatusCode.Unauthorized, RitsuRankedState.Expired)]
        [TestCase(HttpStatusCode.ServiceUnavailable, RitsuRankedState.Unreachable)]
        [TestCase(HttpStatusCode.OK, RitsuRankedState.SignedIn)]
        public async Task CheckMapsTheServerAnswer(HttpStatusCode status, RitsuRankedState expected)
        {
            store.Save(new RitsuRankedSession(token, 42, "old name", "FR"));
            handler.Respond(session_url, status, status == HttpStatusCode.OK ? @"{""osu_id"":42,""username"":""new name"",""country_code"":""JP""}" : string.Empty);
            using var auth = create();
            Assert.That(auth.Session.Value, Is.Not.Null);

            await auth.CheckAsync();

            Assert.That(auth.State.Value, Is.EqualTo(expected));
            Assert.That(handler.Requests.Single().Authorization, Is.EqualTo($"Bearer {token}"));
            Assert.That(store.Load(), Is.Not.Null, "an expired or unreachable session stays saved");
            if (expected == RitsuRankedState.SignedIn)
                Assert.That(auth.Session.Value!.Username, Is.EqualTo("new name"));
        }

        [Test]
        public async Task CheckWithoutASavedSessionStaysSignedOutAndSendsNothing()
        {
            using var auth = create();

            await auth.CheckAsync();

            Assert.That(auth.State.Value, Is.EqualTo(RitsuRankedState.SignedOut));
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public async Task SignOutClearsTheStoreEvenIfTheServerFails()
        {
            store.Save(new RitsuRankedSession(token, 42, "osu handle", "FR"));
            handler.Respond(logout, HttpStatusCode.InternalServerError, string.Empty);
            using var auth = create();

            await auth.SignOutAsync();

            Assert.That(auth.State.Value, Is.EqualTo(RitsuRankedState.SignedOut));
            Assert.That(auth.Session.Value, Is.Null);
            Assert.That(store.Load(), Is.Null);
            Assert.That(handler.Requests.Single().Authorization, Is.EqualTo($"Bearer {token}"));
        }
    }
}
