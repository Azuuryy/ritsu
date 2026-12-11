// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System.Net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Online;
using osu.Game.Online.API.Requests;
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

        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(-1, false)]
        public async Task ArchiveCanBeVerifiedAgainstAnotherCatalogueWithoutDowngrading(int daysFromAdvertised, bool matches)
        {
            var date = new DateTimeOffset(2026, 11, 26, 18, 10, 46, TimeSpan.Zero);
            var local = new BeatmapSetInfo(new[]
            {
                new BeatmapInfo { OnlineID = 75, MD5Hash = "old", OnlineMD5Hash = "old", LastOnlineUpdate = date.AddDays(-2) },
            }) { OnlineID = 10 };
            var advertised = revision("aabb", date);
            var alternate = revision("ccdd", date.AddDays(daysFromAdvertised));
            var actual = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CCDD" };

            var verified = await BeatmapModelDownloader.VerifyArchiveRevisionAsync(local, advertised, actual,
                new[] { RitsuCatalogueProvider.Hinai }, _ => Task.FromResult<APIBeatmapSet?>(alternate));

            Assert.That(verified, Is.SameAs(matches ? alternate : null));
        }

        [Test]
        public async Task ArchiveVerificationKeepsAnExistingRevisionWhenTheOtherCatalogueMatchesIt()
        {
            var date = new DateTimeOffset(2026, 11, 26, 18, 10, 46, TimeSpan.Zero);
            var local = new BeatmapSetInfo(new[]
            {
                new BeatmapInfo { OnlineID = 75, MD5Hash = "ccdd", OnlineMD5Hash = "ccdd", LastOnlineUpdate = date },
            }) { OnlineID = 10 };
            var advertised = revision("aabb", date);
            var alternate = revision("ccdd", date);
            var actual = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CCDD" };

            var verified = await BeatmapModelDownloader.VerifyArchiveRevisionAsync(local, advertised, actual,
                new[] { RitsuCatalogueProvider.Hinai }, _ => Task.FromResult<APIBeatmapSet?>(alternate));
            Assert.That(verified, Is.SameAs(alternate));
            Assert.That(BeatmapModelDownloader.CompareCatalogueRevision(local, verified!).IsUpToDate, Is.True);

            actual.Add("extra difficulty");
            verified = await BeatmapModelDownloader.VerifyArchiveRevisionAsync(local, advertised, actual,
                new[] { RitsuCatalogueProvider.Hinai }, _ => Task.FromResult<APIBeatmapSet?>(alternate));
            Assert.That(verified, Is.Null);
        }

        [TestCase(0, true)]
        [TestCase(1, false)]
        public void SecondCatalogueCanConfirmLocalRevisionUnlessAdvertisedDifficultyIsNewer(int advertisedDays, bool current)
        {
            var date = new DateTimeOffset(2026, 11, 26, 18, 10, 46, TimeSpan.Zero);
            var local = new BeatmapSetInfo(new[]
            {
                new BeatmapInfo { OnlineID = 75, MD5Hash = "ccdd", OnlineMD5Hash = "ccdd" },
            }) { OnlineID = 10 };
            var advertised = revision("aabb", date);
            advertised.Beatmaps = advertised.Beatmaps.Append(new APIBeatmap
            {
                OnlineID = 76,
                Checksum = "eeff",
                LastUpdated = date.AddDays(advertisedDays),
            }).ToArray();

            var alternate = revision("ccdd", date);
            Assert.That(BeatmapModelDownloader.CatalogueConfirmsLocalRevision(local, advertised, alternate), Is.EqualTo(current));
        }

        [TestCase(RitsuCatalogueProvider.Torii, "api.toriinova.com", "mirror.hinamizawa.ai")]
        [TestCase(RitsuCatalogueProvider.Hinai, "mirror.hinamizawa.ai", "api.toriinova.com")]
        public async Task BeatmapDownloadRetriesAnotherMirrorWhenHttpSucceedsButArchiveIsRejected(RitsuCatalogueProvider preference, string preferredHost, string fallbackHost)
        {
            using var handler = new RoutingHandler(request => ok(request.RequestUri!.Host == preferredHost ? "stale" : "verified"));
            using var client = new HttpClient(handler);
            string? rejectedPath = null;
            var download = new DownloadBeatmapSetRequest(new BeatmapSetInfo { OnlineID = 10 }, false)
            {
                ValidateCatalogueArchive = async (path, token) =>
                {
                    if (await File.ReadAllTextAsync(path, token).ConfigureAwait(false) == "verified")
                        return true;

                    rejectedPath = path;
                    return false;
                },
            };

            var sources = RitsuCatalogueSources.OrderForUpdate(preference);
            string result = await download.DownloadFromCataloguesAsync(client, sources, _ => { }, CancellationToken.None);
            try
            {
                Assert.That(handler.Requests.Select(uri => uri.Host), Is.EqualTo(new[] { preferredHost, fallbackHost }));
                Assert.That(await File.ReadAllTextAsync(result), Is.EqualTo("verified"));
                Assert.That(rejectedPath, Is.Not.Null);
                Assert.That(File.Exists(rejectedPath), Is.False);
            }
            finally
            {
                File.Delete(result);
            }
        }

        [Test]
        public void RejectedArchiveReportsChecksumMismatchAfterBothMirrors()
        {
            using var handler = new RoutingHandler(_ => ok("stale"));
            using var client = new HttpClient(handler);
            var download = new DownloadBeatmapSetRequest(new BeatmapSetInfo { OnlineID = 10 }, false)
            {
                ValidateCatalogueArchive = (_, _) => Task.FromResult(false),
            };

            var sources = RitsuCatalogueSources.OrderForUpdate(RitsuCatalogueProvider.Torii);
            var error = Assert.ThrowsAsync<InvalidDataException>(() =>
                download.DownloadFromCataloguesAsync(client, sources, _ => { }, CancellationToken.None));

            Assert.That(error!.Message, Does.Contain("catalogue checksums"));
            Assert.That(handler.Requests.Select(uri => uri.Host), Is.EqualTo(new[] { "api.toriinova.com", "mirror.hinamizawa.ai" }));
        }

        private static APIBeatmapSet revision(string checksum, DateTimeOffset timestamp) => new APIBeatmapSet
        {
            OnlineID = 10,
            LastUpdated = timestamp,
            Beatmaps = new[] { new APIBeatmap { OnlineID = 75, Checksum = checksum, LastUpdated = timestamp } },
        };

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
            Assert.That(result.Cursor, Is.EqualTo("torii:second"), "cursors name the catalogue which returned them");
            Assert.That(handler.LastRequest!.RequestUri!.Query, Does.Contain("cursor_string=next%20page"));
            Assert.That(handler.LastRequest.Headers.Authorization, Is.Null);
        }

        [SetUp]
        public void ResetCatalogueState()
        {
            foreach (var source in RitsuCatalogueSources.All)
                source.LastFailure = DateTimeOffset.MinValue;
        }

        [Test]
        public async Task AutomaticCatalogueFallsBackToHinaiWhenToriiFails()
        {
            using var handler = new RoutingHandler(request => request.RequestUri!.Host == "api.toriinova.com"
                ? new HttpResponseMessage(HttpStatusCode.BadGateway)
                : ok(hinaiPage(HinaiCatalogueSource.PAGE_SIZE)));
            using var catalogue = new RitsuCatalogueClient(handler, RitsuCatalogueProvider.Automatic);

            var first = await catalogue.SearchAsync("test", null, CancellationToken.None);
            Assert.That(first.Source, Is.SameAs(RitsuCatalogueSources.HINAI));
            Assert.That(first.Cursor, Is.EqualTo("hinai:1"));
            Assert.That(RitsuCatalogueSources.TORII.Health.Value, Is.EqualTo(RitsuCatalogueHealth.Unavailable));
            Assert.That(RitsuCatalogueSources.TORII.Detail.Value, Does.Contain("502"));
            Assert.That(RitsuCatalogueSources.Order(RitsuCatalogueProvider.Automatic)[0], Is.SameAs(RitsuCatalogueSources.HINAI), "a catalogue which failed is tried last for a while");

            // the next page comes from the catalogue which returned the first one.
            handler.Requests.Clear();
            await catalogue.SearchAsync("test", first.Cursor, CancellationToken.None);
            Assert.That(handler.Requests, Has.Count.EqualTo(1));
            Assert.That(handler.Requests[0].Host, Is.EqualTo("mirror.hinamizawa.ai"));
            Assert.That(handler.Requests[0].Query, Does.Contain("page=1"));
            Assert.That(handler.Requests[0].Query, Does.Not.Contain("cursor"));
        }

        [Test]
        public async Task HinaiPagesUntilAnEmptyPage()
        {
            int pageSize = HinaiCatalogueSource.PAGE_SIZE - 2;
            using var handler = new RoutingHandler(request => ok(hinaiPage(pageSize)));
            using var catalogue = new RitsuCatalogueClient(handler, RitsuCatalogueProvider.Hinai);

            // hinai filters its pages after reading them, so a short page is not the last one.
            var first = await catalogue.SearchAsync("test", null, CancellationToken.None);
            Assert.That(first.Cursor, Is.EqualTo("hinai:1"));

            pageSize = 0;
            var last = await catalogue.SearchAsync("test", first.Cursor, CancellationToken.None);
            Assert.That(last.Cursor, Is.Null);
        }

        [Test]
        public void ChosenCatalogueIsUsedAlone()
        {
            using var handler = new RoutingHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway));
            using var catalogue = new RitsuCatalogueClient(handler, RitsuCatalogueProvider.Torii);
            Assert.ThrowsAsync<HttpRequestException>(() => catalogue.SearchAsync("test", null, CancellationToken.None));
            Assert.That(handler.Requests.Select(uri => uri.Host).Distinct(), Is.EqualTo(new[] { "api.toriinova.com" }));
        }

        [Test]
        public async Task MissingSetIsLookedUpInTheNextCatalogue()
        {
            using var handler = new RoutingHandler(request => request.RequestUri!.Host == "api.toriinova.com"
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : ok("{\"id\":10,\"title\":\"From Hinai\"}"));
            using var catalogue = new RitsuCatalogueClient(handler, RitsuCatalogueProvider.Automatic);
            var set = await catalogue.GetBeatmapSetByBeatmapIdAsync(75, CancellationToken.None);
            Assert.That(set.Title, Is.EqualTo("From Hinai"));
            Assert.That(handler.Requests[^1].PathAndQuery, Is.EqualTo("/api/v2/b/75/set"));
            Assert.That(RitsuCatalogueSources.TORII.Health.Value, Is.EqualTo(RitsuCatalogueHealth.Available), "a missing set does not mean the catalogue is down");
        }

        [Test]
        public void HinaiSearchTranslatesTheListingFilters()
        {
            var filters = new Dictionary<string, string>
            {
                ["s"] = "loved", ["sort"] = "plays_desc", ["nsfw"] = "true", ["m"] = "3", ["g"] = "3", ["l"] = "2", ["e"] = "video.storyboard", ["hide_ai"] = "true",
            };
            var uri = new Uri(RitsuCatalogueSources.HINAI.SearchUrl("blue zenith", "4", filters));
            Assert.That(uri.AbsolutePath, Is.EqualTo("/v3/osu/beatmaps/search/v2"));
            Assert.That(uri.Query, Does.Contain("query=blue%20zenith").And.Contain("status=loved").And.Contain("sort=plays_desc").And.Contain("explicit=show")
                                       .And.Contain("mode=3").And.Contain("genre=3").And.Contain("language=2").And.Contain("extra=video%2Cstoryboard").And.Contain("page=4"));
            Assert.That(uri.Query, Does.Not.Contain("hide_ai"));
            Assert.That(new Uri(RitsuCatalogueSources.HINAI.SearchUrl("", null, new Dictionary<string, string> { ["s"] = "any" })).Query, Does.Not.Contain("status").And.Not.Contain("page"));
            Assert.That(RitsuCatalogueSources.HINAI.DownloadUrl(468904, true), Is.EqualTo("https://mirror.hinamizawa.ai/api/d/468904?noVideo=1"));
        }

        private static string hinaiPage(int count)
            => "{\"beatmapsets\":[" + string.Join(",", Enumerable.Range(1, count).Select(id => $"{{\"id\":{id}}}")) + "]}";

        private static HttpResponseMessage ok(string json) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };

        private sealed class RoutingHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> respond;
            public readonly List<Uri> Requests = new List<Uri>();

            public RoutingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => this.respond = respond;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                lock (Requests)
                    Requests.Add(request.RequestUri!);
                return Task.FromResult(respond(request));
            }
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

        [TestCase("0.6.0", "Ritsu/0.6.0 (+https://github.com/Azuuryy/ritsu)")]
        [TestCase("0.7.0-beta.1", "Ritsu/0.7.0-beta.1 (+https://github.com/Azuuryy/ritsu)")]
        [TestCase(null, "Ritsu/local (+https://github.com/Azuuryy/ritsu)")]
        public void UserAgentNamesRitsuItsVersionAndProject(string? version, string expected)
            => Assert.That(RitsuUserAgent.Create(version), Is.EqualTo(expected));

        [Test]
        public async Task CatalogueSendsTheRitsuUserAgent()
        {
            using var handler = new RecordingHandler();
            using var catalogue = new RitsuCatalogueClient(handler);
            await catalogue.GetBeatmapSetByBeatmapIdAsync(75, CancellationToken.None);
            Assert.That(handler.LastRequest!.Headers.UserAgent.ToString(), Is.EqualTo(RitsuUserAgent.Value));
        }

        [Test]
        public async Task MediaSendsTheRitsuUserAgent()
        {
            using var handler = new RecordingHandler();
            using var client = new HttpClient(handler);
            using var store = new TrustedDomainOnlineStore(client);
            await store.GetAsync("https://assets.ppy.sh/beatmaps/1/covers/card.jpg");
            Assert.That(handler.LastRequest!.Headers.UserAgent.ToString(), Is.EqualTo(RitsuUserAgent.Value));
        }

        [TestCase("https://assets.ppy.sh/beatmaps/1/covers/card.jpg", true)]
        [TestCase("https://api.toriinova.com/file/beatmapsets/468904/card.jpg", true)]
        [TestCase("https://api.toriinova.com/api/v2/beatmapsets/468904/covers/list@2x.jpg?1650644166", true)]
        [TestCase("https://api.toriinova.com/api/v2/beatmapsets/468904/covers/cover.jpg?1650644166", true)]
        [TestCase("https://api.toriinova.com/api/v2/beatmapsets/468904", false)]
        [TestCase("https://api.toriinova.com/api/v2/beatmapsets/468904/covers/other.jpg", false)]
        [TestCase("http://api.toriinova.com/api/v2/beatmapsets/468904/covers/cover.jpg", false)]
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
