// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;

namespace osu.Game.Offline.Ranked
{
    /// <summary>
    /// Where the Ranked server lives. Ritsu's own server by default; <c>RITSU_SCORE_SERVER_URL</c> may point a test build elsewhere.
    /// Only HTTPS origins are accepted, plus plain HTTP on this computer for local tests.
    /// </summary>
    internal static class RitsuRankedEndpoint
    {
        public const string DEFAULT_ORIGIN = "https://play.ritsu-dev.eu";

        /// <summary>
        /// The configured origin, or null when the setting is invalid: Ranked is then unavailable rather than sent somewhere unexpected.
        /// </summary>
        public static Uri? Origin { get; } = Parse(Environment.GetEnvironmentVariable("RITSU_SCORE_SERVER_URL"));

        public static Uri? Parse(string? configured)
        {
            if (string.IsNullOrWhiteSpace(configured))
                configured = DEFAULT_ORIGIN;

            if (!Uri.TryCreate(configured, UriKind.Absolute, out var uri))
                return null;

            bool secure = uri.Scheme == Uri.UriSchemeHttps;
            bool local = uri.Scheme == Uri.UriSchemeHttp && uri.Host is "127.0.0.1" or "localhost";

            if (!(secure || local) || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                return null;

            return new Uri(uri.GetLeftPart(UriPartial.Authority) + "/");
        }
    }
}
