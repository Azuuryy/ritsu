// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Graphics.Containers;
using osu.Game.Overlays;
using osu.Game.Overlays.BeatmapListing;
using osu.Game.Overlays.BeatmapSet;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// "Details..." in Ritsu loads the set from the unauthenticated Torii catalogue instead of the (disabled) API.
    /// </summary>
    public partial class TestSceneRitsuBeatmapSetOverlayCatalogue : OsuTestScene
    {
        private const string set_json = @"{""id"":1,""artist"":""Kenji Ninuma"",""title"":""DISCO PRINCE"",""status"":""ranked"",""user_id"":2,""creator"":""peppy"",
            ""beatmaps"":[
                {""id"":75,""beatmapset_id"":1,""mode"":""osu"",""mode_int"":0,""version"":""Normal"",""difficulty_rating"":2.4,""status"":""ranked""},
                {""id"":76,""beatmapset_id"":1,""mode"":""osu"",""mode_int"":0,""version"":""Hard"",""difficulty_rating"":3.6,""status"":""ranked""}
            ]}";

        private TestBeatmapSetOverlay overlay = null!;
        private CatalogueHandler handler = null!;

        private void createOverlay(HttpStatusCode status)
        {
            AddStep("create overlay", () =>
            {
                handler = new CatalogueHandler(status);
                Child = overlay = new TestBeatmapSetOverlay(handler);
            });
        }

        [Test]
        public void TestDetailsForSetLoadFromCatalogue()
        {
            createOverlay(HttpStatusCode.OK);
            AddStep("fetch set", () => overlay.FetchAndShowBeatmapSet(1));
            AddUntilStep("set shown", () => overlay.Header.BeatmapSet.Value?.OnlineID == 1);
            AddAssert("requested the set by id", () => handler.LastUri?.AbsolutePath, () => Is.EqualTo("/api/v2/beatmapsets/1"));
            AddAssert("no authentication sent", () => handler.SentAuthorization, () => Is.False);
            AddAssert("overlay visible", () => overlay.State.Value, () => Is.EqualTo(Visibility.Visible));
        }

        [Test]
        public void TestDetailsForDifficultySelectIt()
        {
            createOverlay(HttpStatusCode.OK);
            AddStep("fetch difficulty", () => overlay.FetchAndShowBeatmap(76));
            AddUntilStep("set shown", () => overlay.Header.BeatmapSet.Value?.OnlineID == 1);
            AddAssert("looked the set up by difficulty", () => handler.LastUri?.PathAndQuery, () => Is.EqualTo("/api/v2/beatmapsets/lookup?beatmap_id=76"));
            AddUntilStep("requested difficulty selected", () => overlay.Header.HeaderContent.Picker.Beatmap.Value?.OnlineID == 76);
        }

        [Test]
        public void TestFailedFetchClosesOverlay()
        {
            createOverlay(HttpStatusCode.InternalServerError);
            AddStep("fetch set", () => overlay.FetchAndShowBeatmapSet(1));
            AddUntilStep("request made", () => handler.LastUri != null);
            AddUntilStep("overlay hidden", () => overlay.State.Value == Visibility.Hidden);
            AddAssert("nothing shown", () => overlay.Header.BeatmapSet.Value, () => Is.Null);
        }

        private partial class TestBeatmapSetOverlay : BeatmapSetOverlay
        {
            private readonly HttpMessageHandler handler;

            public TestBeatmapSetOverlay(HttpMessageHandler handler)
            {
                this.handler = handler;
            }

            public new BeatmapSetHeader Header => base.Header;

            protected override RitsuCatalogueClient CreateCatalogueClient() => new RitsuCatalogueClient(handler);
        }

        private sealed class CatalogueHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode status;

            public CatalogueHandler(HttpStatusCode status)
            {
                this.status = status;
            }

            public System.Uri? LastUri { get; private set; }
            public bool SentAuthorization { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                LastUri = request.RequestUri;
                SentAuthorization |= request.Headers.Authorization != null;
                return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(status == HttpStatusCode.OK ? set_json : "{}") });
            }
        }
    }
}
