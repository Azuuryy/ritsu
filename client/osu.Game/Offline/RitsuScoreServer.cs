// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Logging;
using osu.Game.Offline.Ranked;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Scoring;
using osu.Game.Screens.Play.Leaderboards;

namespace osu.Game.Offline
{
    internal static class RitsuScoreServer
    {
        private static readonly Uri? endpoint = RitsuRankedEndpoint.Origin is { } origin ? new Uri(origin, "api/v1/ranked/") : null;
        private static readonly HttpClient default_transport = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
        })
        {
            Timeout = TimeSpan.FromSeconds(5),
        };

        private static volatile RitsuRankedSession? session;

        private static HttpMessageInvoker transport => Transport ?? default_transport;

        /// <summary>
        /// Replaces the HTTP transport; tests pass a fake. Null uses the default one.
        /// </summary>
        internal static HttpMessageInvoker? Transport { get; set; }

        /// <summary>
        /// The build the server checks against its allowlist: the informational version and its commit. Null when this build carries no commit.
        /// </summary>
        internal static (string BuildId, string CommitSha)? BuildIdentity { get; set; } = getBuildIdentity();

        /// <summary>
        /// The signed-in Ranked session, set by the sign-in. Scores are submitted only while it is set.
        /// </summary>
        internal static RitsuRankedSession? Session
        {
            get => session;
            set => session = value;
        }

        /// <summary>
        /// Whether a Ranked server is configured. Nothing is sent to it until the player opens Ranked or signs in.
        /// </summary>
        public static bool Enabled => endpoint != null;

        public static BeatmapLeaderboardScope[] Scopes => Enabled
            ? new[] { BeatmapLeaderboardScope.Local, BeatmapLeaderboardScope.LocalAll, BeatmapLeaderboardScope.Global }
            : new[] { BeatmapLeaderboardScope.Local, BeatmapLeaderboardScope.LocalAll };

        internal static bool IsBeatmapHash(string? hash) => hash is { Length: 32 } && hash.All(Uri.IsHexDigit);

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
                using var message = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint!, request.RitsuServerTarget));
                using var response = await transport.SendAsync(message, CancellationToken.None).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                var result = JsonConvert.DeserializeObject<APIScoresCollection>(json) ?? throw new JsonSerializationException("Missing leaderboard response.");
                request.TriggerSuccess(result);
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException)
            {
                request.TriggerFailure(error is OperationCanceledException ? new TimeoutException("The ranked Ritsu server did not respond.", error) : error);
            }
        }

        /// <summary>
        /// Sends a passed score of the Ranked profile of <paramref name="osuId"/>, and says what happened to it.
        /// Nothing is sent without a session for that account, a beatmap hash and a build the server can check.
        /// When the server asks for the replay of an accepted score, the same <c>.osr</c> the game keeps locally is sent as well;
        /// a replay that cannot be sent never affects the score.
        /// </summary>
        internal static async Task<RitsuRankedSubmitResult> SubmitAsync(ScoreInfo score, long osuId, byte[]? replay = null)
        {
            string? hash = score.BeatmapInfo?.MD5Hash;
            if (endpoint == null || session is not { } current || current.OsuId != osuId || !IsBeatmapHash(hash) || BuildIdentity is not { } identity)
                return RitsuRankedSubmitResult.Skipped;

            try
            {
                var payload = JObject.FromObject(SoloScoreInfo.ForSubmission(score));
                payload["ended_at"] = score.Date;
                payload.Remove("pp");

                var submission = new JObject
                {
                    ["build_id"] = identity.BuildId,
                    ["client_commit_sha"] = identity.CommitSha,
                    ["score"] = payload,
                };
                using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(endpoint, $"beatmaps/{hash}/solo/scores/{score.ID}"))
                {
                    Content = new StringContent(submission.ToString(Formatting.None), Encoding.UTF8, "application/json"),
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", current.Token.ToString());
                using var response = await transport.SendAsync(request, CancellationToken.None).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    if (replay != null && response.Headers.TryGetValues("X-Ritsu-Replay-Wanted", out var wanted) && wanted.Contains("true"))
                        await uploadReplayAsync(current, score.ID, replay).ConfigureAwait(false);

                    return RitsuRankedSubmitResult.Accepted;
                }

                switch (response.StatusCode)
                {
                    case HttpStatusCode.Unauthorized:
                        return RitsuRankedSubmitResult.Expired;

                    case HttpStatusCode.Forbidden:
                        return RitsuRankedSubmitResult.Refused;
                }

                if ((int)response.StatusCode >= 500)
                    return RitsuRankedSubmitResult.Offline;

                // The server could not accept this score (for example an unsupported mod); nothing the player can act on.
                Logger.Log($"The ranked Ritsu server did not accept the score ({(int)response.StatusCode}).", LoggingTarget.Network);
                return RitsuRankedSubmitResult.Skipped;
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
            {
                Logger.Log($"Could not submit the score to the ranked Ritsu server: {error.Message}", LoggingTarget.Network);
                return RitsuRankedSubmitResult.Offline;
            }
        }

        private static async Task uploadReplayAsync(RitsuRankedSession current, Guid scoreId, byte[] replay)
        {
            if (endpoint == null)
                return;

            try
            {
                using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(endpoint, $"scores/{scoreId}/replay"))
                {
                    Content = new ByteArrayContent(replay),
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", current.Token.ToString());
                using var response = await transport.SendAsync(request, cancellation.Token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
            {
                Logger.Log($"Could not send the replay to the ranked Ritsu server: {error.Message}", LoggingTarget.Network);
            }
        }
    }
}
