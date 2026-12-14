// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using osu.Framework.Bindables;

namespace osu.Game.Overlays.BeatmapListing
{
    /// <summary>
    /// Which beatmap catalogue Ritsu uses for searches, beatmap details and downloads.
    /// </summary>
    public enum RitsuCatalogueProvider
    {
        [Description("Automatic")]
        Automatic,

        [Description("Torii")]
        Torii,

        [Description("Hinai (hinamizawa.ai)")]
        Hinai,
    }

    public enum RitsuCatalogueHealth
    {
        Unknown,
        Checking,
        Available,
        Unavailable,
    }

    /// <summary>
    /// A beatmap catalogue reachable without an account. Both answer with osu!'s own beatmap set format.
    /// </summary>
    public abstract class RitsuCatalogueSource
    {
        public abstract RitsuCatalogueProvider Provider { get; }

        public abstract string Name { get; }

        /// <summary>
        /// The prefix of the cursors this source returns, so a following page is asked from the same source.
        /// </summary>
        internal string CursorPrefix => Name.ToLowerInvariant() + ":";

        public readonly Bindable<RitsuCatalogueHealth> Health = new Bindable<RitsuCatalogueHealth>();

        /// <summary>
        /// Why the last request failed, shown in the status tooltip.
        /// </summary>
        public readonly Bindable<string> Detail = new Bindable<string>(string.Empty);

        internal DateTimeOffset LastFailure { get; set; } = DateTimeOffset.MinValue;

        /// <param name="query">The search text.</param>
        /// <param name="cursor">The cursor of this source without its prefix, or null for the first page.</param>
        /// <param name="filters">Filters in osu!'s web format (s, sort, m, g, l, e, nsfw, ...), or null for the default listing.</param>
        public abstract string SearchUrl(string query, string? cursor, IReadOnlyDictionary<string, string>? filters);

        /// <summary>
        /// The cursor of the following page, without prefix, from the response.
        /// </summary>
        internal abstract string? NextCursor(RitsuCatalogueResponse response, string? cursor);

        public abstract string SetUrl(int setId);

        public abstract string SetByBeatmapUrl(int beatmapId);

        public abstract string DownloadUrl(int setId, bool noVideo);

        /// <summary>
        /// A cheap request whose success means the catalogue can be used.
        /// </summary>
        public abstract string StatusUrl { get; }
    }

    public sealed class ToriiCatalogueSource : RitsuCatalogueSource
    {
        private const string host = "https://api.toriinova.com";

        public override RitsuCatalogueProvider Provider => RitsuCatalogueProvider.Torii;

        public override string Name => "Torii";

        public override string SearchUrl(string query, string? cursor, IReadOnlyDictionary<string, string>? filters)
        {
            string url = $"{host}/api/v2/beatmapsets/search?q={Uri.EscapeDataString(query)}";
            if (filters == null) url += "&s=any&sort=updated_desc";
            else foreach (var filter in filters) url += $"&{Uri.EscapeDataString(filter.Key)}={Uri.EscapeDataString(filter.Value)}";
            if (!string.IsNullOrEmpty(cursor))
                url += $"&cursor_string={Uri.EscapeDataString(cursor)}";
            return url;
        }

        internal override string? NextCursor(RitsuCatalogueResponse response, string? cursor) => response.Cursor;

        public override string SetUrl(int setId) => $"{host}/api/v2/beatmapsets/{setId}";

        public override string SetByBeatmapUrl(int beatmapId) => $"{host}/api/v2/beatmapsets/lookup?beatmap_id={beatmapId}";

        public override string DownloadUrl(int setId, bool noVideo) => $"{host}/api/v2/beatmapsets/{setId}/download?noVideo={(noVideo ? "1" : "0")}";

        public override string StatusUrl => $"{host}/api/v2/beatmapsets/search?q=&s=any&sort=updated_desc";
    }

    /// <summary>
    /// The hinai mirror of hinamizawa.ai (https://mirror.hinamizawa.ai/docs). It pages by number from 0 instead of by cursor.
    /// </summary>
    public sealed class HinaiCatalogueSource : RitsuCatalogueSource
    {
        private const string host = "https://mirror.hinamizawa.ai";
        internal const int PAGE_SIZE = 50;

        public override RitsuCatalogueProvider Provider => RitsuCatalogueProvider.Hinai;

        public override string Name => "Hinai";

        public override string SearchUrl(string query, string? cursor, IReadOnlyDictionary<string, string>? filters)
        {
            var parameters = new List<string> { $"query={Uri.EscapeDataString(query)}", $"limit={PAGE_SIZE}" };

            if (filters == null)
                parameters.Add("sort=updated_desc");
            else
            {
                foreach (var (key, value) in filters)
                {
                    switch (key)
                    {
                        case "s":
                            // "any" and "leaderboard" have no single equivalent: no status filter.
                            if (value is "ranked" or "qualified" or "loved" or "pending" or "graveyard")
                                parameters.Add($"status={value}");
                            else if (value == "wip")
                                parameters.Add("status=pending");
                            break;

                        case "sort":
                            parameters.Add($"sort={Uri.EscapeDataString(value)}");
                            break;

                        case "m":
                            parameters.Add($"mode={Uri.EscapeDataString(value)}");
                            break;

                        case "g":
                            parameters.Add($"genre={Uri.EscapeDataString(value)}");
                            break;

                        case "l":
                            parameters.Add($"language={Uri.EscapeDataString(value)}");
                            break;

                        case "e":
                            parameters.Add($"extra={Uri.EscapeDataString(value.Replace('.', ','))}");
                            break;

                        case "nsfw":
                            parameters.Add($"explicit={(value == "true" ? "show" : "hide")}");
                            break;
                    }
                }
            }

            // pages are numbered from 0, the first page being the default.
            if (int.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out int page) && page > 0)
                parameters.Add($"page={page}");

            return $"{host}/v3/osu/beatmaps/search/v2?{string.Join('&', parameters)}";
        }

        internal override string? NextCursor(RitsuCatalogueResponse response, string? cursor)
        {
            // hinai filters a page after reading it (explicit maps, for example), so a page often holds a few less than
            // PAGE_SIZE sets without being the last one. Only an empty page ends the listing.
            if (response.BeatmapSets.Count == 0)
                return null;

            int page = int.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out int current) ? current : 0;
            return (page + 1).ToString(CultureInfo.InvariantCulture);
        }

        public override string SetUrl(int setId) => $"{host}/api/v2/s/{setId}";

        public override string SetByBeatmapUrl(int beatmapId) => $"{host}/api/v2/b/{beatmapId}/set";

        public override string DownloadUrl(int setId, bool noVideo) => $"{host}/api/d/{setId}{(noVideo ? "?noVideo=1" : string.Empty)}";

        public override string StatusUrl => $"{host}/api/status";
    }

    /// <summary>
    /// The catalogues Ritsu knows, the user's choice and the order in which they are tried.
    /// </summary>
    public static class RitsuCatalogueSources
    {
        /// <summary>
        /// How long a catalogue which failed is tried after the others in automatic mode.
        /// </summary>
        private static readonly TimeSpan failure_penalty = TimeSpan.FromMinutes(2);

        public static readonly ToriiCatalogueSource TORII = new ToriiCatalogueSource();
        public static readonly HinaiCatalogueSource HINAI = new HinaiCatalogueSource();

        public static IReadOnlyList<RitsuCatalogueSource> All { get; } = new RitsuCatalogueSource[] { TORII, HINAI };

        /// <summary>
        /// The user's choice. Bound to the game setting at startup.
        /// </summary>
        public static readonly Bindable<RitsuCatalogueProvider> Preference = new Bindable<RitsuCatalogueProvider>();

        /// <summary>
        /// The catalogues to try, in order. A chosen catalogue is used alone; in automatic mode Torii comes first,
        /// unless it failed recently.
        /// </summary>
        public static IReadOnlyList<RitsuCatalogueSource> Order(RitsuCatalogueProvider? preference = null, DateTimeOffset? now = null)
        {
            var chosen = preference ?? Preference.Value;
            if (chosen != RitsuCatalogueProvider.Automatic)
                return All.Where(source => source.Provider == chosen).ToArray();

            var time = now ?? DateTimeOffset.UtcNow;
            return All.OrderBy(source => time - source.LastFailure < failure_penalty ? 1 : 0).ToArray();
        }

        internal static IReadOnlyList<RitsuCatalogueSource> OrderForUpdate(RitsuCatalogueProvider preference)
            => preference == RitsuCatalogueProvider.Automatic
                ? Order(preference)
                : All.OrderBy(source => source.Provider == preference ? 0 : 1).ToArray();

        /// <summary>
        /// The catalogue that returned a cursor, and the cursor for it.
        /// </summary>
        internal static (RitsuCatalogueSource? source, string? cursor) ParseCursor(string? cursor)
        {
            if (string.IsNullOrEmpty(cursor))
                return (null, null);

            foreach (var source in All)
            {
                if (cursor.StartsWith(source.CursorPrefix, StringComparison.Ordinal))
                    return (source, cursor[source.CursorPrefix.Length..]);
            }

            return (null, cursor);
        }

        internal static void ReportSuccess(RitsuCatalogueSource source)
        {
            source.LastFailure = DateTimeOffset.MinValue;
            source.Detail.Value = string.Empty;
            source.Health.Value = RitsuCatalogueHealth.Available;
        }

        internal static void ReportFailure(RitsuCatalogueSource source, string detail)
        {
            source.LastFailure = DateTimeOffset.UtcNow;
            source.Detail.Value = detail;
            source.Health.Value = RitsuCatalogueHealth.Unavailable;
        }
    }
}
