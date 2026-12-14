// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Game.Online;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Overlays.BeatmapListing
{
    /// <summary>
    /// Searches the beatmap catalogues and reads beatmap sets without an account. In automatic mode a catalogue which fails
    /// (no answer, server error) is replaced by the next one (see <see cref="RitsuCatalogueSources.Order"/>).
    /// </summary>
    public sealed class RitsuCatalogueClient : IDisposable
    {
        private readonly HttpClient client;
        private readonly RitsuCatalogueProvider? preference;

        /// <param name="handler">A handler for tests.</param>
        /// <param name="preference">A fixed choice of catalogue, instead of the user's setting.</param>
        public RitsuCatalogueClient(HttpMessageHandler? handler = null, RitsuCatalogueProvider? preference = null)
        {
            client = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) };
            RitsuUserAgent.Apply(client);
            this.preference = preference;
        }

        public async Task<RitsuCatalogueResponse> SearchAsync(string query, string? cursor, CancellationToken cancellationToken, IReadOnlyDictionary<string, string>? filters = null)
        {
            // a following page comes from the catalogue which returned the first one.
            var (pinned, sourceCursor) = RitsuCatalogueSources.ParseCursor(cursor);
            // a cursor without a catalogue prefix comes from Torii, the only catalogue before the others were added.
            if (pinned == null && sourceCursor != null)
                pinned = RitsuCatalogueSources.TORII;
            var sources = pinned != null ? new[] { pinned } : RitsuCatalogueSources.Order(preference);

            return await firstAvailable(sources, async source =>
            {
                string? current = pinned != null ? sourceCursor : null;
                var response = await getAsync<RitsuCatalogueResponse>(source.SearchUrl(query, current, filters), cancellationToken).ConfigureAwait(false);
                string? next = source.NextCursor(response, current);
                response.Cursor = string.IsNullOrEmpty(next) ? null : source.CursorPrefix + next;
                response.Source = source;
                return response;
            }, cancellationToken).ConfigureAwait(false);
        }

        public Task<APIBeatmapSet> GetBeatmapSetAsync(int id, CancellationToken cancellationToken)
            => firstAvailable(RitsuCatalogueSources.Order(preference), source => getAsync<APIBeatmapSet>(source.SetUrl(id), cancellationToken), cancellationToken);

        internal Task<APIBeatmapSet> GetBeatmapSetForUpdateAsync(int id, RitsuCatalogueProvider provider, CancellationToken cancellationToken)
            => firstAvailable(RitsuCatalogueSources.OrderForUpdate(provider), source => getAsync<APIBeatmapSet>(source.SetUrl(id), cancellationToken), cancellationToken);

        /// <summary>
        /// Fetches the beatmap set containing the given difficulty (beatmap) ID.
        /// </summary>
        public Task<APIBeatmapSet> GetBeatmapSetByBeatmapIdAsync(int beatmapId, CancellationToken cancellationToken)
            => firstAvailable(RitsuCatalogueSources.Order(preference), source => getAsync<APIBeatmapSet>(source.SetByBeatmapUrl(beatmapId), cancellationToken), cancellationToken);

        /// <summary>
        /// Checks whether a catalogue answers, and records the result in its <see cref="RitsuCatalogueSource.Health"/>.
        /// </summary>
        public async Task<bool> CheckAsync(RitsuCatalogueSource source, CancellationToken cancellationToken)
        {
            source.Health.Value = RitsuCatalogueHealth.Checking;
            try
            {
                using var response = await client.GetAsync(source.StatusUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    RitsuCatalogueSources.ReportFailure(source, describe(response));
                    return false;
                }

                RitsuCatalogueSources.ReportSuccess(source);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
            {
                RitsuCatalogueSources.ReportFailure(source, e is OperationCanceledException ? "No answer" : e.Message);
                return false;
            }
        }

        private static async Task<T> firstAvailable<T>(IReadOnlyList<RitsuCatalogueSource> sources, Func<RitsuCatalogueSource, Task<T>> request, CancellationToken cancellationToken)
        {
            Exception? last = null;

            foreach (var source in sources)
            {
                try
                {
                    var result = await request(source).ConfigureAwait(false);
                    RitsuCatalogueSources.ReportSuccess(source);
                    return result;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (CatalogueNotFoundException e)
                {
                    // the catalogue works but does not have this set: another catalogue may have it.
                    last = e;
                    RitsuCatalogueSources.ReportSuccess(source);
                }
                catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
                {
                    last = e;
                    RitsuCatalogueSources.ReportFailure(source, e is OperationCanceledException ? "No answer" : e.Message);
                    Logger.Log($"Ritsu catalogue {source.Name} failed: {e.Message}");
                }
            }

            throw last ?? new InvalidOperationException("No beatmap catalogue is available.");
        }

        private async Task<T> getAsync<T>(string url, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                throw new CatalogueNotFoundException();

            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(describe(response), null, response.StatusCode);

            return JsonConvert.DeserializeObject<T>(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false))
                   ?? throw new InvalidOperationException("Invalid catalogue response.");
        }

        private static string describe(HttpResponseMessage response) => $"{(int)response.StatusCode} {response.ReasonPhrase}";

        public void Dispose() => client.Dispose();

        private sealed class CatalogueNotFoundException : HttpRequestException
        {
            public CatalogueNotFoundException()
                : base("Not found in the catalogue.", null, System.Net.HttpStatusCode.NotFound)
            {
            }
        }
    }

    public sealed class RitsuCatalogueResponse
    {
        [JsonProperty("beatmapsets")]
        public List<APIBeatmapSet> BeatmapSets { get; set; } = new List<APIBeatmapSet>();

        [JsonProperty("total")]
        public int Total { get; set; }

        /// <summary>
        /// The cursor of the following page, prefixed with the catalogue which returned it.
        /// </summary>
        [JsonProperty("cursor_string")]
        public string? Cursor { get; set; }

        /// <summary>
        /// The catalogue which answered.
        /// </summary>
        [JsonIgnore]
        public RitsuCatalogueSource? Source { get; set; }
    }
}
