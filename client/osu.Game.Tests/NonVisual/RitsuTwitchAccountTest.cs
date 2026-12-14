// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Game.Library.Twitch;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTwitchAccountTest
    {
        private const string device_url = "https://id.twitch.tv/oauth2/device";
        private const string token_url = "https://id.twitch.tv/oauth2/token";
        private const string validate_url = "https://id.twitch.tv/oauth2/validate";
        private const string revoke_url = "https://id.twitch.tv/oauth2/revoke";

        private const string device_body = "{\"device_code\":\"device-secret\",\"user_code\":\"ABCD-EFGH\",\"verification_uri\":\"https://www.twitch.tv/activate\",\"expires_in\":1800,\"interval\":5}";
        private const string token_body = "{\"access_token\":\"access-2\",\"refresh_token\":\"refresh-2\",\"expires_in\":14400,\"token_type\":\"bearer\"}";
        private const string validate_body = "{\"client_id\":\"test-client\",\"login\":\"nomi\",\"user_id\":\"123\",\"expires_in\":14000}";

        private static readonly DateTimeOffset start = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

        private RitsuTwitchFakeHandler handler = null!;
        private RitsuTwitchMemoryTokenStore store = null!;
        private Bindable<bool> readChat = null!;
        private RitsuTwitchAuth auth = null!;
        private RitsuTwitchAccount account = null!;
        private DateTimeOffset now;

        [SetUp]
        public void SetUp()
        {
            handler = new RitsuTwitchFakeHandler();
            store = new RitsuTwitchMemoryTokenStore();
            readChat = new Bindable<bool>(false);
            now = start;
        }

        [TearDown]
        public void TearDown() => account?.Dispose();

        [Test]
        public void ClientIdIsTheRitsuApplication()
        {
            Assert.That(RitsuTwitchEndpoints.CLIENT_ID, Is.EqualTo("b2ql8h7e82crw4atx081p4swajzj76"));
        }

        [Test]
        public void SignedOutByDefaultSendsNothing()
        {
            create();

            Assert.That(account.State.Value.Status, Is.EqualTo(RitsuTwitchAccountStatus.SignedOut));
            Assert.That(account.SignedIn.Value, Is.False);
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public void SavedSessionIsSignedInWithoutValidationWhileReadChatIsOff()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));

            create();

            Assert.That(account.State.Value.Status, Is.EqualTo(RitsuTwitchAccountStatus.SignedIn));
            Assert.That(account.State.Value.Login, Is.EqualTo("nomi"));
            Assert.That(account.SignedIn.Value, Is.True);
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public async Task SavedSessionIsValidatedAtStartupWhileReadChatIsOn()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(validate_url, HttpStatusCode.OK, validate_body);
            readChat.Value = true;

            create();

            await waitFor(() => handler.Requests.Count == 1);

            var request = handler.Requests.Single();
            Assert.That(request.Url, Is.EqualTo(validate_url));
            Assert.That(request.Authorization, Is.EqualTo("OAuth access-1"));
            Assert.That(account.SignedIn.Value, Is.True);
        }

        [Test]
        public async Task ValidationRunsOnlyWhileReadChatIsOn()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(validate_url, HttpStatusCode.OK, validate_body);
            handler.Respond(validate_url, HttpStatusCode.OK, validate_body);

            create();

            readChat.Value = true;
            await waitFor(() => handler.Requests.Count == 1);

            readChat.Value = false;
            await Task.Delay(50);
            Assert.That(handler.Requests.Count, Is.EqualTo(1));

            readChat.Value = true;
            await waitFor(() => handler.Requests.Count == 2);
        }

        [Test]
        public async Task ConnectAuthorisesAndStoresTheSession()
        {
            handler.Respond(device_url, HttpStatusCode.OK, device_body);
            handler.Respond(token_url, HttpStatusCode.OK, token_body);
            handler.Respond(validate_url, HttpStatusCode.OK, validate_body);

            create();

            account.Connect();

            await waitFor(() => account.State.Value.Status == RitsuTwitchAccountStatus.SignedIn);

            Assert.That(account.State.Value.Login, Is.EqualTo("nomi"));
            Assert.That(account.SignedIn.Value, Is.True);
            Assert.That(store.Session?.RefreshToken, Is.EqualTo("refresh-2"));
            Assert.That(handler.Requests.Select(r => r.Url), Is.EqualTo(new[] { device_url, token_url, validate_url }));
        }

        [Test]
        public async Task WaitingShowsTheCodeUntilCancelled()
        {
            handler.Respond(device_url, HttpStatusCode.OK, device_body);
            create(blockPolling: true);

            account.Connect();

            await waitFor(() => account.State.Value.Status == RitsuTwitchAccountStatus.Waiting);

            Assert.That(account.State.Value.Code?.UserCode, Is.EqualTo("ABCD-EFGH"));
            Assert.That(account.State.Value.Code?.VerificationUri, Is.EqualTo(new Uri("https://www.twitch.tv/activate")));

            account.CancelSignIn();

            await waitFor(() => account.State.Value.Status == RitsuTwitchAccountStatus.SignedOut);
            Assert.That(account.State.Value.Message, Is.Null);
            Assert.That(store.Session, Is.Null);
            Assert.That(account.SignedIn.Value, Is.False);
        }

        [Test]
        public async Task SecondConnectWhileAnAttemptRunsStartsNothing()
        {
            handler.Respond(device_url, HttpStatusCode.OK, device_body);
            create(blockPolling: true);

            account.Connect();
            await waitFor(() => handler.Requests.Count == 1);

            account.Connect();
            await Task.Delay(50);

            Assert.That(handler.Requests.Count, Is.EqualTo(1));

            account.CancelSignIn();
            await waitFor(() => account.State.Value.Status == RitsuTwitchAccountStatus.SignedOut);
        }

        [Test]
        public async Task RefusedSignInShowsAShortMessageAndKeepsNoSession()
        {
            handler.Respond(device_url, HttpStatusCode.OK, device_body);
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"error\":\"access_denied\"}");

            create();

            account.Connect();

            await waitFor(() => account.State.Value.Message != null);

            Assert.That(account.State.Value.Status, Is.EqualTo(RitsuTwitchAccountStatus.SignedOut));
            Assert.That(account.State.Value.Message, Is.EqualTo("Sign-in was refused on Twitch."));
            Assert.That(account.State.Value.Message, Does.Not.Contain("device-secret"));
            Assert.That(store.Session, Is.Null);
            Assert.That(account.SignedIn.Value, Is.False);
        }

        [Test]
        public void ConnectWithoutClientIdSendsNothing()
        {
            create(string.Empty);

            account.Connect();

            Assert.That(account.State.Value.Status, Is.EqualTo(RitsuTwitchAccountStatus.SignedOut));
            Assert.That(account.State.Value.Message, Is.Not.Null);
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public async Task DisconnectRevokesAndForgetsTheSession()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(revoke_url, HttpStatusCode.OK, string.Empty);

            create();

            account.Disconnect();

            await waitFor(() => account.State.Value.Status == RitsuTwitchAccountStatus.SignedOut);

            Assert.That(handler.Requests.Select(r => r.Url), Is.EqualTo(new[] { revoke_url }));
            Assert.That(store.Session, Is.Null);
            Assert.That(account.SignedIn.Value, Is.False);
        }

        [Test]
        public async Task ValidationThatFindsAnExpiredSessionSignsOutWithAMessage()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(validate_url, HttpStatusCode.Unauthorized, "{}");
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"error\":\"invalid_grant\"}");
            readChat.Value = true;

            create();

            await waitFor(() => account.State.Value.Status == RitsuTwitchAccountStatus.SignedOut);

            Assert.That(account.State.Value.Message, Is.Not.Null);
            Assert.That(account.SignedIn.Value, Is.False);
            Assert.That(store.Session, Is.Null);
        }

        [Test]
        public async Task SessionLostDuringUseSignsOut()
        {
            store.Session = RitsuTwitchFakeHandler.SignedIn(start.AddHours(4));
            handler.Respond(token_url, HttpStatusCode.BadRequest, "{\"error\":\"invalid_grant\"}");

            create();

            await auth.GetAccessTokenAsync(default, "access-1");

            await waitFor(() => account.State.Value.Status == RitsuTwitchAccountStatus.SignedOut);

            Assert.That(account.State.Value.Message, Is.Not.Null);
            Assert.That(account.SignedIn.Value, Is.False);
        }

        private void create(string clientId = "test-client", bool blockPolling = false)
        {
            auth = new RitsuTwitchAuth(clientId, handler, store,
                (duration, ct) => blockPolling ? Task.Delay(Timeout.Infinite, ct) : Task.CompletedTask,
                () => now);

            // The hourly validation never fires during a test: it waits until the account stops it.
            account = new RitsuTwitchAccount(auth, readChat, action => action(), (duration, ct) => Task.Delay(Timeout.Infinite, ct));
        }

        private static async Task waitFor(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);

            while (!condition())
            {
                if (DateTime.UtcNow > deadline)
                    Assert.Fail("Timed out waiting for the condition.");

                await Task.Delay(10);
            }
        }
    }
}
