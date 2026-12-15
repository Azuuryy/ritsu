// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Logging;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Scoring;
using osu.Game.Screens.Play.Leaderboards;

namespace osu.Game.Offline
{
    internal static class RitsuScoreServer
    {
        private static readonly Uri? endpoint = getEndpoint();
        private static readonly (string BuildId, string CommitSha)? buildIdentity = getBuildIdentity();
        private static readonly HttpClient transport = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
        })
        {
            Timeout = TimeSpan.FromSeconds(3),
        };

        public static bool Enabled => endpoint != null;

        public static BeatmapLeaderboardScope[] Scopes => Enabled
            ? new[] { BeatmapLeaderboardScope.Local, BeatmapLeaderboardScope.LocalAll, BeatmapLeaderboardScope.Global }
            : new[] { BeatmapLeaderboardScope.Local, BeatmapLeaderboardScope.LocalAll };

        internal static bool IsBeatmapHash(string? hash) => hash is { Length: 32 } && hash.All(Uri.IsHexDigit);

        private static Uri? getEndpoint()
        {
            string? configuredUrl = Environment.GetEnvironmentVariable("RITSU_SCORE_SERVER_URL");
            if (!Uri.TryCreate(configuredUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttp
                || uri.Host is not ("localhost" or "127.0.0.1") || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0
                || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                return null;

            return new UriBuilder(Uri.UriSchemeHttp, "127.0.0.1", uri.Port, "/api/v1/").Uri;
        }

        private static (string BuildId, string CommitSha)? getBuildIdentity()
        {
            string? version = typeof(RitsuScoreServer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            int metadataStart = version?.IndexOf('+') ?? -1;
            if (version == null || metadataStart < 0)
                return null;

            string sha = version[(Math.Max(metadataStart, version.LastIndexOf('.')) + 1)..];
            return sha.Length == 40 && sha.All(Uri.IsHexDigit) ? (version, sha) : null;
        }

        internal static async Task FetchAsync(GetScoresRequest request)
        {
            try
            {
                string json = await transport.GetStringAsync(new Uri(endpoint!, request.LocalServerTarget)).ConfigureAwait(false);
                var result = JsonConvert.DeserializeObject<APIScoresCollection>(json) ?? throw new JsonSerializationException("Missing leaderboard response.");
                request.TriggerSuccess(result);
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException)
            {
                request.TriggerFailure(error is OperationCanceledException ? new TimeoutException("The local score server did not respond.", error) : error);
            }
        }

        internal static async Task<bool> SubmitAsync(ScoreInfo score, Guid profileId, string hash)
        {
            if (buildIdentity is not { } identity)
            {
                Logger.Log("Could not submit the score to the local Ritsu server: the client has no Git build identity.", LoggingTarget.Network);
                return false;
            }

            try
            {
                var payload = JObject.FromObject(SoloScoreInfo.ForSubmission(score));
                payload["ended_at"] = score.Date;
                payload["pp"] = score.PP is { } pp && double.IsFinite(pp) ? new JValue(pp) : JValue.CreateNull();

                var submission = new JObject
                {
                    ["profile_id"] = profileId,
                    ["username"] = score.User.Username,
                    ["build_id"] = identity.BuildId,
                    ["client_commit_sha"] = identity.CommitSha,
                    ["score"] = payload,
                };
                using var content = new StringContent(submission.ToString(Formatting.None), Encoding.UTF8, "application/json");
                using var response = await transport.PutAsync(new Uri(endpoint!, $"beatmaps/{hash}/solo/scores/{score.ID}"), content).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                return true;
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException)
            {
                Logger.Log($"Could not submit the score to the local Ritsu server: {error.Message}", LoggingTarget.Network);
                return false;
            }
        }
    }
}
