// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using System.Net.Http;
using System.Reflection;

namespace osu.Game.Online
{
    /// <summary>
    /// Ritsu: the User-Agent sent to beatmap catalogues, downloads and catalogue media, in the form hinai asks of long-term clients
    /// (<c>tool-name/version (+contact-url)</c>), so the services can recognise Ritsu and reach the project before throttling it.
    /// It names only the client and the project, never the player.
    /// </summary>
    public static class RitsuUserAgent
    {
        public const string PROJECT_URL = @"https://github.com/Azuuryy/ritsu";

        public static string Value { get; } = Create(deployedVersion());

        /// <param name="version">The released version, or null for a local build.</param>
        public static string Create(string? version)
        {
            string token = string.IsNullOrWhiteSpace(version) ? @"local" : new string(version.Where(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_').ToArray());
            return $@"Ritsu/{(token.Length > 0 ? token : @"local")} (+{PROJECT_URL})";
        }

        public static void Apply(HttpClient client) => client.DefaultRequestHeaders.UserAgent.ParseAdd(Value);

        public static void Apply(HttpRequestMessage request) => request.Headers.UserAgent.ParseAdd(Value);

        // Same rule as OsuGameBase.Version: local builds have an assembly version of 0.
        private static string? deployedVersion()
        {
            var entry = Assembly.GetEntryAssembly();
            if (entry == null || entry.GetName().Version?.Major is not > 0)
                return null;

            string? informational = entry.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrEmpty(informational))
                return informational.Split('+').First();

            var version = entry.GetName().Version!;
            return $@"{version.Major}.{version.Minor}.{version.Build}";
        }
    }
}
