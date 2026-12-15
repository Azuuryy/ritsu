// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Game.Offline.Ranked;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuRankedApiTest
    {
        private const string origin = "https://ranked.test/";
        private const string ranked = origin + "api/v1/ranked/";
        private static readonly Guid token = Guid.Parse("11111111-2222-3333-4444-555555555555");

        private RitsuTwitchFakeHandler handler = null!;
        private RitsuRankedSession? session;

        [SetUp]
        public void SetUp()
        {
            handler = new RitsuTwitchFakeHandler();
            session = null;
        }

        private RitsuRankedApi create() => new RitsuRankedApi(new Uri(origin), handler, () => session);

        private const string player_json =
            @"{""position"":3,""osu_id"":42,""username"":""osu handle"",""country_code"":""FR"",""ranked_score"":2200,""accuracy"":0.98,""play_count"":7,""grades"":{""ss"":1,""s"":2,""a"":3}}";

        [Test]
        public async Task PlayersAreParsed()
        {
            handler.Respond(ranked + "players", HttpStatusCode.OK, $@"{{""players"":[{player_json}],""total"":61}}");

            var (players, total) = await create().GetPlayersAsync("osu", 50, CancellationToken.None);

            Assert.That(total, Is.EqualTo(61));
            Assert.That(players.Single(), Is.EqualTo(new RitsuRankedPlayer(3, 42, "osu handle", "FR", 2200, 0.98, 7, new RitsuRankedGrades(1, 2, 3))));
            Assert.That(handler.Requests.Single().Authorization, Is.Null);
        }

        [Test]
        public async Task PlayerWithoutScoresHasNoPosition()
        {
            handler.Respond(ranked + "players/42", HttpStatusCode.OK,
                @"{""position"":null,""osu_id"":42,""username"":""osu handle"",""country_code"":""FR"",""ranked_score"":0,""accuracy"":0.0,""play_count"":0,""grades"":{""ss"":0,""s"":0,""a"":0}}");

            var player = await create().GetPlayerAsync(42, "osu", CancellationToken.None);

            Assert.That(player!.Position, Is.Null);
            Assert.That(player.RankedScore, Is.Zero);
        }

        [Test]
        public async Task UnknownPlayerIsNull()
        {
            handler.Respond(ranked + "players/9", HttpStatusCode.NotFound, string.Empty);

            Assert.That(await create().GetPlayerAsync(9, "osu", CancellationToken.None), Is.Null);
        }

        [Test]
        public async Task BestScoresKeepTheirBeatmapAndPosition()
        {
            handler.Respond(ranked + "players/42/best", HttpStatusCode.OK,
                @"{""scores"":[{""id"":5,""beatmap_hash"":""aaaaaaaabbbbbbbbccccccccdddddddd"",""position"":2,""ruleset_id"":0,""total_score"":1500,""accuracy"":0.96,""rank"":""S"",""max_combo"":300,""passed"":true,""mods"":[{""acronym"":""HD""}],""user_id"":1,""user"":{""id"":1,""username"":""osu handle""}}]}");

            var best = (await create().GetBestAsync(42, "osu", CancellationToken.None)).Single();

            Assert.That(best.Beatmap, Is.EqualTo("aaaaaaaabbbbbbbbccccccccdddddddd"));
            Assert.That(best.Position, Is.EqualTo(2));
            Assert.That(best.Score.TotalScore, Is.EqualTo(1500));
            Assert.That(best.Score.Mods.Single().Acronym, Is.EqualTo("HD"));
        }

        [Test]
        public async Task RecentSendsTheSessionAndParsesSubmissions()
        {
            session = new RitsuRankedSession(token, 42, "osu handle", "FR");
            handler.Respond(ranked + "me/recent", HttpStatusCode.OK,
                @"{""submissions"":[{""beatmap"":""aaaaaaaabbbbbbbbccccccccdddddddd"",""ruleset_id"":0,""total_score"":1200,""accuracy"":0.95,""rank"":""S"",""mods"":[""HD""],""new_best"":true,""submitted_at"":1765800000}]}");

            var submission = (await create().GetRecentAsync(CancellationToken.None)).Single();

            Assert.That(handler.Requests.Single().Authorization, Is.EqualTo($"Bearer {token}"));
            Assert.That(submission.NewBest, Is.True);
            Assert.That(submission.Mods, Is.EqualTo(new[] { "HD" }));
            Assert.That(submission.SubmittedAt, Is.EqualTo(DateTimeOffset.FromUnixTimeSeconds(1765800000)));
        }

        [Test]
        public void RecentWithoutASessionIsExpired()
            => Assert.ThrowsAsync<RitsuRankedExpiredException>(() => create().GetRecentAsync(CancellationToken.None));

        [Test]
        public void UnauthorizedIsExpired()
        {
            session = new RitsuRankedSession(token, 42, "osu handle", "FR");
            handler.Respond(ranked + "me/recent", HttpStatusCode.Unauthorized, string.Empty);

            Assert.ThrowsAsync<RitsuRankedExpiredException>(() => create().GetRecentAsync(CancellationToken.None));
        }

        [Test]
        public void ServerErrorsAreUnavailable()
        {
            handler.Respond(ranked + "players", HttpStatusCode.InternalServerError, string.Empty);

            Assert.ThrowsAsync<RitsuRankedUnavailableException>(() => create().GetPlayersAsync("osu", 0, CancellationToken.None));
        }

        [TestCase(@"{""players"":null,""total"":0}")]
        [TestCase(@"{""players"":[{""position"":""first""}],""total"":1}")]
        [TestCase(@"[]")]
        public void MalformedAnswersAreUnavailable(string body)
        {
            handler.Respond(ranked + "players", HttpStatusCode.OK, body);

            Assert.ThrowsAsync<RitsuRankedUnavailableException>(() => create().GetPlayersAsync("osu", 0, CancellationToken.None));
        }

        [Test]
        public async Task BeatmapsSendTheSessionWhenThereIsOne()
        {
            const string body = @"{""beatmaps"":[{""beatmap"":""aaaaaaaabbbbbbbbccccccccdddddddd"",""players"":31,""last_played_at"":null,""my_position"":5}]}";
            handler.Respond(ranked + "beatmaps", HttpStatusCode.OK, body);
            handler.Respond(ranked + "beatmaps", HttpStatusCode.OK, body);

            var anonymous = (await create().GetBeatmapsAsync("osu", CancellationToken.None)).Single();
            session = new RitsuRankedSession(token, 42, "osu handle", "FR");
            await create().GetBeatmapsAsync("osu", CancellationToken.None);

            Assert.That(anonymous, Is.EqualTo(new RitsuRankedBeatmap("aaaaaaaabbbbbbbbccccccccdddddddd", 31, null, 5)));
            Assert.That(handler.Requests[0].Authorization, Is.Null);
            Assert.That(handler.Requests[1].Authorization, Is.EqualTo($"Bearer {token}"));
        }
    }
}
