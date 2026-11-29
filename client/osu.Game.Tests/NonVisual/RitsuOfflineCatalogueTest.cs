// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System.Net;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Online;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapListing;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuOfflineCatalogueTest
    {
        [TestCase("old", "old", "new", true, false)]
        [TestCase("edited", "old", "new", true, true)]
        [TestCase("local", "", "new", true, true)]
        [TestCase("same", "old", "same", false, false)]
        public void CompareLocalAndCatalogueRevisions(string localHash, string previousHash, string remoteHash, bool available, bool requiresConfirmation)
        {
            var previous = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            var local = new BeatmapSetInfo(new[] { new BeatmapInfo { OnlineID = 75, MD5Hash = localHash, OnlineMD5Hash = previousHash, LastOnlineUpdate = previous } }) { OnlineID = 10 };
            var remote = new APIBeatmapSet { OnlineID = 10, Beatmaps = new[] { new APIBeatmap { OnlineID = 75, Checksum = remoteHash, LastUpdated = previous.AddDays(1) } } };
            var result = BeatmapModelDownloader.CompareCatalogueRevision(local, remote);
            Assert.That(result.Revision != null, Is.EqualTo(available));
            Assert.That(result.RequiresConfirmation, Is.EqualTo(requiresConfirmation));
        }

        [Test]
        public void LocalCopyOfDifficultyDoesNotMakeSetOutdated()
        {
            var previous = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            var local = new BeatmapSetInfo(new[]
            {
                new BeatmapInfo { OnlineID = 75, MD5Hash = "same", OnlineMD5Hash = "same", LastOnlineUpdate = previous },
                // a copy made in the editor: no online ID, edited and renamed.
                new BeatmapInfo { OnlineID = -1, MD5Hash = "copy", Status = BeatmapOnlineStatus.LocallyModified },
            }) { OnlineID = 10 };
            var remote = new APIBeatmapSet { OnlineID = 10, Beatmaps = new[] { new APIBeatmap { OnlineID = 75, Checksum = "same", LastUpdated = previous } } };

            Assert.That(BeatmapModelDownloader.CompareCatalogueRevision(local, remote).Revision, Is.Null);
            Assert.That(BeatmapModelDownloader.HasEditedOnlineDifficulty(local), Is.False);

            remote.Beatmaps[0].Checksum = "new";
            var update = BeatmapModelDownloader.CompareCatalogueRevision(local, remote);
            Assert.That(update.Revision, Is.Not.Null);
            Assert.That(update.RequiresConfirmation, Is.True, "updating replaces the set, including the local copy");
        }

        [TestCase(75, "edited", "old", BeatmapOnlineStatus.LocallyModified, true)]
        [TestCase(75, "old", "old", BeatmapOnlineStatus.LocallyModified, false)]
        [TestCase(75, "edited", "", BeatmapOnlineStatus.LocallyModified, true)]
        [TestCase(75, "any", "", BeatmapOnlineStatus.Ranked, false)]
        [TestCase(-1, "edited", "", BeatmapOnlineStatus.LocallyModified, false)]
        public void DetectsLocalEditsOfPublishedDifficulties(int onlineId, string hash, string onlineHash, BeatmapOnlineStatus status, bool edited)
        {
            var local = new BeatmapSetInfo(new[] { new BeatmapInfo { OnlineID = onlineId, MD5Hash = hash, OnlineMD5Hash = onlineHash, Status = status } }) { OnlineID = 10 };
            Assert.That(BeatmapModelDownloader.HasEditedOnlineDifficulty(local), Is.EqualTo(edited));
        }

        [Test]
        public async Task CataloguePassesCursorWithoutAuthentication()
        {
            using var handler = new RecordingHandler();
            using var catalogue = new RitsuCatalogueClient(handler);
            var result = await catalogue.SearchAsync("test", "next page", CancellationToken.None);
            Assert.That(result.Cursor, Is.EqualTo("second"));
            Assert.That(handler.LastRequest!.RequestUri!.Query, Does.Contain("cursor_string=next%20page"));
            Assert.That(handler.LastRequest.Headers.Authorization, Is.Null);
        }

        [Test]
        public async Task DifficultyLookupUsesBeatmapIdWithoutAuthentication()
        {
            using var handler = new RecordingHandler();
            using var catalogue = new RitsuCatalogueClient(handler);
            await catalogue.GetBeatmapSetByBeatmapIdAsync(75, CancellationToken.None);
            Assert.That(handler.LastRequest!.RequestUri!.PathAndQuery, Is.EqualTo("/api/v2/beatmapsets/lookup?beatmap_id=75"));
            Assert.That(handler.LastRequest.Headers.Authorization, Is.Null);
        }

        [TestCase("https://assets.ppy.sh/beatmaps/1/covers/card.jpg", true)]
        [TestCase("https://lazer-api.shikkesora.com/file/beatmapsets/468904/card.jpg", true)]
        [TestCase("https://lazer-api.shikkesora.com/api/v2/beatmapsets/468904/covers/list@2x.jpg?1650644166", true)]
        [TestCase("https://lazer-api.shikkesora.com/api/v2/beatmapsets/468904/covers/cover.jpg?1650644166", true)]
        [TestCase("https://lazer-api.shikkesora.com/api/v2/beatmapsets/468904", false)]
        [TestCase("https://lazer-api.shikkesora.com/api/v2/beatmapsets/468904/covers/other.jpg", false)]
        [TestCase("http://lazer-api.shikkesora.com/api/v2/beatmapsets/468904/covers/cover.jpg", false)]
        [TestCase("https://example.com/api/v2/beatmapsets/468904/covers/cover.jpg", false)]
        public async Task OnlyTrustedCatalogueMediaReachesTransport(string url, bool allowed)
        {
            using var handler = new RecordingHandler();
            using var client = new HttpClient(handler);
            using var store = new TrustedDomainOnlineStore(client);
            using var stream = store.GetStream(url);
            Assert.That(stream != null, Is.EqualTo(allowed));
            Assert.That(await store.GetAsync(url) != null, Is.EqualTo(allowed));
            Assert.That(handler.Count, Is.EqualTo(allowed ? 2 : 0));
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public int Count { get; private set; }
            public HttpRequestMessage? LastRequest { get; private set; }
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                LastRequest = request;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"beatmapsets\":[],\"cursor_string\":\"second\"}") });
            }
        }
    }
}
