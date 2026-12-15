// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Offline.Ranked
{
    /// <summary>
    /// Reads the Ranked board from the server. Every read is started by the player (opening Ranked, changing tab or mode).
    /// </summary>
    internal class RitsuRankedApi : IDisposable
    {
        private readonly Uri ranked;
        private readonly Func<RitsuRankedSession?> session;
        private readonly HttpClient http;

        /// <param name="origin">The Ranked server, from <see cref="RitsuRankedEndpoint"/>.</param>
        /// <param name="handler">The HTTP handler; tests pass a fake. Null uses a handler without redirects or cookies.</param>
        /// <param name="session">The current session, sent with the reads that need it.</param>
        public RitsuRankedApi(Uri origin, HttpMessageHandler? handler, Func<RitsuRankedSession?> session)
        {
            ranked = new Uri(origin ?? throw new ArgumentNullException(nameof(origin)), "api/v1/ranked/");
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false })
            {
                Timeout = TimeSpan.FromSeconds(10),
            };
        }

        public virtual async Task<(IReadOnlyList<RitsuRankedPlayer> Players, int Total)> GetPlayersAsync(string mode, int offset, CancellationToken cancellationToken)
        {
            var body = await get($"players?mode={mode}&offset={offset}&limit=50", false, cancellationToken).ConfigureAwait(false);
            return parse(() => ((IReadOnlyList<RitsuRankedPlayer>)array(body, "players").Select(p => readPlayer((JObject)p)).ToArray(), body.Value<int>("total")));
        }

        public virtual async Task<RitsuRankedPlayer?> GetPlayerAsync(long osuId, string mode, CancellationToken cancellationToken)
        {
            var body = await get($"players/{osuId}?mode={mode}", false, cancellationToken, allowNotFound: true).ConfigureAwait(false);
            return body == null ? null : parse(() => readPlayer(body));
        }

        public virtual async Task<IReadOnlyList<RitsuRankedBest>> GetBestAsync(long osuId, string mode, CancellationToken cancellationToken)
        {
            var body = await get($"players/{osuId}/best?mode={mode}&limit=50", false, cancellationToken).ConfigureAwait(false);
            // The hash has its own field: `beatmap` is an object in osu! scores.
            return parse(() => array(body, "scores").Select(s => new RitsuRankedBest(
                s.Value<string>("beatmap_hash")!,
                s.Value<int>("position"),
                s.ToObject<SoloScoreInfo>()!)).ToArray());
        }

        public virtual async Task<IReadOnlyList<RitsuRankedSubmission>> GetRecentAsync(CancellationToken cancellationToken)
        {
            if (session() == null)
                throw new RitsuRankedExpiredException();

            var body = await get("me/recent?limit=20", true, cancellationToken).ConfigureAwait(false);
            return parse(() => array(body, "submissions").Select(s => new RitsuRankedSubmission(
                s.Value<string>("beatmap")!,
                s.Value<int>("ruleset_id"),
                s.Value<long>("total_score"),
                s.Value<double>("accuracy"),
                s.Value<string>("rank") ?? string.Empty,
                s["mods"]?.Values<string>().OfType<string>().ToArray() ?? Array.Empty<string>(),
                s.Value<bool>("new_best"),
                DateTimeOffset.FromUnixTimeSeconds(s.Value<long>("submitted_at")))).ToArray());
        }

        public virtual async Task<IReadOnlyList<RitsuRankedBeatmap>> GetBeatmapsAsync(string mode, CancellationToken cancellationToken)
        {
            var body = await get($"beatmaps?mode={mode}&limit=50", session() != null, cancellationToken).ConfigureAwait(false);
            return parse(() => array(body, "beatmaps").Select(b => new RitsuRankedBeatmap(
                b.Value<string>("beatmap")!,
                b.Value<int>("players"),
                b.Value<long?>("last_played_at") is long seconds ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null,
                b.Value<int?>("my_position"))).ToArray());
        }

        /// <summary>
        /// Reads an answer; one that does not have the expected shape counts as a server failure.
        /// </summary>
        private static T parse<T>(Func<T> read)
        {
            try
            {
                return read();
            }
            catch (Exception ex) when (ex is JsonException or NullReferenceException or InvalidCastException or ArgumentException or FormatException or OverflowException)
            {
                throw new RitsuRankedUnavailableException(ex);
            }
        }

        private static JArray array(JObject? body, string key) => body?[key] as JArray ?? throw new JsonSerializationException($"The answer has no {key} list.");

        private static RitsuRankedPlayer readPlayer(JObject p)
        {
            var grades = p["grades"] as JObject;
            return new RitsuRankedPlayer(
                p.Value<int?>("position"),
                p.Value<long>("osu_id"),
                p.Value<string>("username") ?? string.Empty,
                p.Value<string>("country_code") ?? string.Empty,
                p.Value<long>("ranked_score"),
                p.Value<double>("accuracy"),
                p.Value<int>("play_count"),
                new RitsuRankedGrades(grades?.Value<int>("ss") ?? 0, grades?.Value<int>("s") ?? 0, grades?.Value<int>("a") ?? 0));
        }

        private async Task<JObject?> get(string path, bool authenticated, CancellationToken cancellationToken, bool allowNotFound = false)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(ranked, path));

                if (authenticated && session() is { } current)
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", current.Token.ToString());

                using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                    throw new RitsuRankedExpiredException();

                if (allowNotFound && response.StatusCode == HttpStatusCode.NotFound)
                    return null;

                response.EnsureSuccessStatusCode();
                return JObject.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidCastException)
            {
                throw new RitsuRankedUnavailableException(ex);
            }
        }

        public void Dispose() => http.Dispose();
    }
}
