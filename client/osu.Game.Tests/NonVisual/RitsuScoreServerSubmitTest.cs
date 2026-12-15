// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Game.Offline;
using osu.Game.Offline.Ranked;
using osu.Game.Rulesets.Osu;
using osu.Game.Scoring;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    [NonParallelizable]
    public class RitsuScoreServerSubmitTest
    {
        private static readonly Guid token = Guid.Parse("11111111-2222-3333-4444-555555555555");

        private RitsuTwitchFakeHandler handler = null!;
        private ScoreInfo score = null!;
        private string url = null!;

        [SetUp]
        public void SetUp()
        {
            handler = new RitsuTwitchFakeHandler();
            RitsuScoreServer.Transport = new HttpClient(handler);
            RitsuScoreServer.BuildIdentity = ("0.7.0+" + new string('a', 40), new string('a', 40));
            RitsuScoreServer.Session = new RitsuRankedSession(token, 42, "Player", "FR");

            score = TestResources.CreateTestScoreInfo(new OsuRuleset().RulesetInfo);
            score.ID = Guid.NewGuid();
            score.BeatmapInfo!.MD5Hash = new string('b', 32);
            url = $"{RitsuRankedEndpoint.Origin}api/v1/ranked/beatmaps/{score.BeatmapInfo.MD5Hash}/solo/scores/{score.ID}";
        }

        [TearDown]
        public void TearDown()
        {
            RitsuScoreServer.Session = null;
            RitsuScoreServer.Transport = null;
            RitsuScoreServer.BuildIdentity = null;
        }

        [TestCase(HttpStatusCode.NoContent, RitsuRankedSubmitResult.Accepted)]
        [TestCase(HttpStatusCode.OK, RitsuRankedSubmitResult.Accepted)]
        [TestCase(HttpStatusCode.Forbidden, RitsuRankedSubmitResult.Refused)]
        [TestCase(HttpStatusCode.Unauthorized, RitsuRankedSubmitResult.Expired)]
        [TestCase(HttpStatusCode.InternalServerError, RitsuRankedSubmitResult.Offline)]
        [TestCase(HttpStatusCode.BadGateway, RitsuRankedSubmitResult.Offline)]
        [TestCase(HttpStatusCode.BadRequest, RitsuRankedSubmitResult.Skipped)]
        public async Task StatusMapsToAResult(HttpStatusCode status, RitsuRankedSubmitResult expected)
        {
            handler.Respond(url, status, string.Empty);

            Assert.That(await RitsuScoreServer.SubmitAsync(score, 42), Is.EqualTo(expected));
            Assert.That(handler.Requests.Single().Authorization, Is.EqualTo($"Bearer {token}"));
        }

        [Test]
        public async Task NetworkErrorIsOffline()
        {
            // No response queued: the fake handler throws, as a failed connection would.
            Assert.That(await RitsuScoreServer.SubmitAsync(score, 42), Is.EqualTo(RitsuRankedSubmitResult.Offline));
        }

        [Test]
        public async Task WithoutASessionNothingIsSent()
        {
            RitsuScoreServer.Session = null;

            Assert.That(await RitsuScoreServer.SubmitAsync(score, 42), Is.EqualTo(RitsuRankedSubmitResult.Skipped));
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public async Task AnotherAccountsProfileIsSkipped()
        {
            Assert.That(await RitsuScoreServer.SubmitAsync(score, 7), Is.EqualTo(RitsuRankedSubmitResult.Skipped));
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public async Task AnUnidentifiedBuildIsSkipped()
        {
            RitsuScoreServer.BuildIdentity = null;

            Assert.That(await RitsuScoreServer.SubmitAsync(score, 42), Is.EqualTo(RitsuRankedSubmitResult.Skipped));
            Assert.That(handler.Requests, Is.Empty);
        }

        [TestCase(RitsuRankedSubmitResult.Accepted, null)]
        [TestCase(RitsuRankedSubmitResult.Skipped, null)]
        [TestCase(RitsuRankedSubmitResult.Refused, "This version of Ritsu can't submit ranked scores. Update Ritsu to keep playing ranked.")]
        [TestCase(RitsuRankedSubmitResult.Expired, "Your Ranked session expired. Sign in again from the Ranked button.")]
        [TestCase(RitsuRankedSubmitResult.Offline, "The Ranked server can't be reached. This play is kept locally.")]
        public void ResultsTellThePlayer(RitsuRankedSubmitResult result, string? message)
            => Assert.That(RitsuRankedSubmitFeedback.Message(result), Is.EqualTo(message));
    }
}
