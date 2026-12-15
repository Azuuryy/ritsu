// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Game.Online.Chat;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuExternalLinkTest
    {
        [TestCase("/users/2")]
        [TestCase("https://osu.ppy.sh/b/75")]
        [TestCase("https://assets.ppy.sh/x.png")]
        [TestCase("http://PPY.SH./home")]
        [TestCase("https://toriinova.com/u/1")]
        [TestCase("https://api.toriinova.com/api/v2/me")]
        [TestCase("http://torii.local:8080/")]
        public void ServerLinksStayClosed(string url) => Assert.That(ExternalLinkOpener.IsServerLink(url, "http://torii.local:8080"), Is.True);

        [TestCase("https://github.com/ppy/osu")]
        [TestCase("https://www.twitch.tv/activate")]
        [TestCase("https://ppy.sh.example.com/")]
        [TestCase("https://nottoriinova.com/")]
        [TestCase("https://mirror.hinamizawa.ai/docs")]
        public void OtherLinksOpen(string url) => Assert.That(ExternalLinkOpener.IsServerLink(url, "https://toriinova.com"), Is.False);

        [TestCase("https://toriinova.com/beatmapsets/1")]
        [TestCase("https://toriinova.com/beatmapsets/1#osu/75")]
        [TestCase("https://toriinova.com/beatmaps/75")]
        [TestCase("https://toriinova.com/b/75")]
        [TestCase("https://toriinova.com/s/1/")]
        public void ToriiBeatmapPagesOpen(string url) => Assert.That(ExternalLinkOpener.IsToriiBeatmapPage(url), Is.True);

        [TestCase("https://toriinova.com/u/1")]
        [TestCase("https://toriinova.com/beatmapsets")]
        [TestCase("https://toriinova.com/beatmapsets/1/discussion/75")]
        [TestCase("https://toriinova.com/beatmapsets/../u/1")]
        [TestCase("http://toriinova.com/beatmapsets/1")]
        [TestCase("https://toriinova.com:8443/beatmapsets/1")]
        [TestCase("https://hub.toriinova.com/beatmapsets/1")]
        [TestCase("https://api.toriinova.com/beatmapsets/1")]
        [TestCase("https://osu.ppy.sh/beatmapsets/1")]
        [TestCase("/beatmapsets/1")]
        public void OtherServerPagesStayClosed(string url) => Assert.That(ExternalLinkOpener.IsToriiBeatmapPage(url), Is.False);

        [TestCase("https://play.ritsu-dev.eu/api/v1/auth/osu/browser/0f8fad5b-d9cb-469f-a165-70867728950e")]
        [TestCase("http://127.0.0.1:5123/api/v1/auth/osu/browser/0f8fad5b-d9cb-469f-a165-70867728950e")]
        public void RankedSignInPageOpens(string url)
            => Assert.That(ExternalLinkOpener.IsRankedSignInPage(new System.Uri(url), new System.Uri(new System.Uri(url).GetLeftPart(System.UriPartial.Authority) + "/")), Is.True);

        [TestCase("https://play.ritsu-dev.eu/api/v1/auth/osu/callback")]
        [TestCase("https://play.ritsu-dev.eu/api/v1/auth/osu/browser/not-a-guid")]
        [TestCase("https://play.ritsu-dev.eu/api/v1/auth/osu/browser/0f8fad5b-d9cb-469f-a165-70867728950e/../x")]
        [TestCase("https://evil.example/api/v1/auth/osu/browser/0f8fad5b-d9cb-469f-a165-70867728950e")]
        [TestCase("https://play.ritsu-dev.eu:8443/api/v1/auth/osu/browser/0f8fad5b-d9cb-469f-a165-70867728950e")]
        [TestCase("https://osu.ppy.sh/oauth/authorize")]
        public void OtherRankedPagesStayClosed(string url)
            => Assert.That(ExternalLinkOpener.IsRankedSignInPage(new System.Uri(url), new System.Uri("https://play.ritsu-dev.eu/")), Is.False);
    }
}
