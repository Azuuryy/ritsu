// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Game.Offline.Ranked;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuRankedEndpointTest
    {
        [Test]
        public void NoSettingUsesTheRitsuServer()
            => Assert.That(RitsuRankedEndpoint.Parse(null)?.AbsoluteUri, Is.EqualTo("https://play.ritsu-dev.eu/"));

        [TestCase("https://example.org/", "https://example.org/")]
        [TestCase("https://example.org", "https://example.org/")]
        [TestCase("http://127.0.0.1:5123/", "http://127.0.0.1:5123/")]
        [TestCase("http://localhost:5123", "http://localhost:5123/")]
        public void AcceptedOrigins(string configured, string expected)
            => Assert.That(RitsuRankedEndpoint.Parse(configured)?.AbsoluteUri, Is.EqualTo(expected));

        [TestCase("http://example.org/")]
        [TestCase("https://example.org/api")]
        [TestCase("https://user@example.org/")]
        [TestCase("https://example.org/?x=1")]
        [TestCase("https://example.org/#top")]
        [TestCase("ftp://example.org/")]
        [TestCase("not a url")]
        public void RejectedOrigins(string configured)
            => Assert.That(RitsuRankedEndpoint.Parse(configured), Is.Null);
    }
}
