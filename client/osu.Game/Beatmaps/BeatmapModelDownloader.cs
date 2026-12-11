// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Game.Database;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapListing;

namespace osu.Game.Beatmaps
{
    public class BeatmapModelDownloader : ModelDownloader<BeatmapSetInfo, IBeatmapSetInfo>
    {
        private readonly Dictionary<(int OnlineID, RitsuCatalogueProvider Provider), Task<APIBeatmapSet>> catalogueChecks = new Dictionary<(int, RitsuCatalogueProvider), Task<APIBeatmapSet>>();

        // ritsu: the result of the last catalogue check of each set during this session,
        // so Song Select checks a set once instead of on every selection.
        private readonly Dictionary<(int OnlineID, string Hash, RitsuCatalogueProvider Provider), CatalogueUpdate> checkedRevisions = new Dictionary<(int, string, RitsuCatalogueProvider), CatalogueUpdate>();
        private readonly Dictionary<int, (APIBeatmapSet Advertised, APIBeatmapSet Verified)> verifiedArchiveRevisions = new Dictionary<int, (APIBeatmapSet, APIBeatmapSet)>();
        protected override ArchiveDownloadRequest<IBeatmapSetInfo> CreateDownloadRequest(IBeatmapSetInfo set, bool minimiseDownloadSize) =>
            new DownloadBeatmapSetRequest(set, minimiseDownloadSize);

        public override ArchiveDownloadRequest<IBeatmapSetInfo>? GetExistingDownload(IBeatmapSetInfo model)
            => CurrentDownloads.Find(r => r.Model.OnlineID == model.OnlineID);

        public bool Download(IBeatmapSetInfo model, bool withoutVideo) => Download(model, withoutVideo, null);

        public void DownloadAsUpdate(BeatmapSetInfo originalModel, bool withoutVideo) => Download(originalModel, withoutVideo, originalModel);

        internal async Task<CatalogueUpdate> CheckCatalogueUpdateAsync(BeatmapSetInfo local, APIBeatmapSet? knownRevision)
        {
            var preference = RitsuCatalogueSources.Preference.Value;
            try
            {
                var remote = knownRevision ?? await getCatalogueSet(local.OnlineID, preference).ConfigureAwait(false);
                lock (checkedRevisions)
                {
                    if (verifiedArchiveRevisions.TryGetValue(local.OnlineID, out var verified)
                        && (sameRevision(remote, verified.Advertised) || sameRevision(remote, verified.Verified)))
                        remote = verified.Verified;
                }

                var result = CompareCatalogueRevision(local, remote);
                if (result.Revision != null && remote.LastUpdated.HasValue)
                {
                    foreach (var source in RitsuCatalogueSources.OrderForUpdate(preference))
                    {
                        var alternate = await fetchVerificationRevisionAsync(local.OnlineID, source.Provider, CancellationToken.None).ConfigureAwait(false);
                        if (alternate != null && CatalogueConfirmsLocalRevision(local, remote, alternate))
                        {
                            result = CompareCatalogueRevision(local, alternate);
                            break;
                        }
                    }
                }

                lock (checkedRevisions)
                    checkedRevisions[(local.OnlineID, local.Hash, preference)] = result;

                return result;
            }
            catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound)
            {
                return new CatalogueUpdate("Beatmap not found in the available catalogues.");
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException or Newtonsoft.Json.JsonException or InvalidOperationException)
            {
                return new CatalogueUpdate("The beatmap catalogues are unavailable. Try again later.");
            }
        }

        /// <summary>
        /// The result of an earlier catalogue check of this exact local set during this session, if any.
        /// </summary>
        internal CatalogueUpdate? GetCheckedRevision(BeatmapSetInfo local)
        {
            lock (checkedRevisions)
                return checkedRevisions.GetValueOrDefault((local.OnlineID, local.Hash, RitsuCatalogueSources.Preference.Value));
        }

        /// <summary>
        /// Whether a difficulty of the set is a local edit of a published difficulty. A copy made in the editor gets no online ID,
        /// so it is a separate local difficulty and does not count.
        /// </summary>
        internal static bool HasEditedOnlineDifficulty(BeatmapSetInfo set) => set.Beatmaps.Any(isEditedOnlineDifficulty);

        private static bool isEditedOnlineDifficulty(BeatmapInfo difficulty)
            => difficulty.OnlineID > 0 && (string.IsNullOrEmpty(difficulty.OnlineMD5Hash)
                ? difficulty.Status == BeatmapOnlineStatus.LocallyModified
                : !sameHash(difficulty.OnlineMD5Hash, difficulty.MD5Hash));

        internal static CatalogueUpdate CompareCatalogueRevision(BeatmapSetInfo local, APIBeatmapSet remote)
        {
            if (local.Protected)
                return new CatalogueUpdate("This built-in beatmap cannot be updated from the catalogue.");

            if (remote.OnlineID != local.OnlineID || remote.Beatmaps is not { Length: > 0 }
                || remote.Beatmaps.Any(beatmap => string.IsNullOrEmpty(beatmap.MD5Hash)))
                return new CatalogueUpdate("The catalogue did not provide a verifiable revision.");

            // difficulties without an online ID (copies made in the editor) are local additions: they do not make the set outdated,
            // but updating replaces the set, so they require a confirmation.
            var published = local.Beatmaps.Where(difficulty => difficulty.OnlineID > 0).ToArray();
            bool confirm = local.Status == BeatmapOnlineStatus.LocallyModified || published.Length != local.Beatmaps.Count;
            bool changed = published.Length != remote.Beatmaps.Length;
            foreach (var difficulty in published)
            {
                var candidate = remote.Beatmaps.FirstOrDefault(beatmap => beatmap.OnlineID == difficulty.OnlineID);
                if (candidate != null && sameHash(candidate.MD5Hash, difficulty.MD5Hash))
                    continue;

                if (candidate != null && candidate.LastUpdated != default && difficulty.LastOnlineUpdate > candidate.LastUpdated)
                    return new CatalogueUpdate("The catalogue revision is older than the local map.");

                changed = true;
                confirm |= difficulty.Status == BeatmapOnlineStatus.LocallyModified
                           || !sameHash(difficulty.OnlineMD5Hash, difficulty.MD5Hash)
                           || string.IsNullOrEmpty(difficulty.OnlineMD5Hash)
                           || candidate == null || difficulty.LastOnlineUpdate == null || candidate.LastUpdated <= difficulty.LastOnlineUpdate;
            }

            if (changed && remote.Availability.DownloadDisabled)
                return new CatalogueUpdate("The new revision is unavailable for download.");

            return changed ? new CatalogueUpdate("Beatmap update available.", remote, confirm) : new CatalogueUpdate("Beatmap is up to date.", IsUpToDate: true);
        }

        internal bool DownloadCatalogueUpdate(BeatmapSetInfo original, CatalogueUpdate update, bool withoutVideo, BeatmapManager manager, Action onCompleted)
        {
            if (update.Revision is not { } revision)
                return false;

            Guid id = original.ID;
            int onlineId = original.OnlineID;
            string hash = original.Hash;
            var preference = RitsuCatalogueSources.Preference.Value;
            bool matchesCurrent() => manager.QueryBeatmapSet(set => set.ID == id && !set.DeletePending && set.OnlineID == onlineId && set.Hash == hash) != null;
            if (!matchesCurrent())
                return false;

            var sources = RitsuCatalogueSources.OrderForUpdate(preference);
            var providers = sources.Select(source => source.Provider).ToArray();
            APIBeatmapSet? verified = null;
            var request = new DownloadBeatmapSetRequest(original, withoutVideo)
            {
                CatalogueSources = sources,
                ValidateCatalogueArchive = async (filename, token) =>
                {
                    if (!matchesCurrent())
                        throw new UpdateValidationException("The local beatmap changed during the download. Check for an update again.");

                    verified = await VerifyArchiveRevisionAsync(original, revision, ReadArchiveChecksums(filename), providers,
                        provider => fetchVerificationRevisionAsync(onlineId, provider, token)).ConfigureAwait(false);
                    return verified != null;
                },
            };

            return Download(original, withoutVideo, original, _ =>
            {
                if (!matchesCurrent())
                    throw new UpdateValidationException("The local beatmap changed during the download. Check for an update again.");

                if (verified == null)
                    throw new UpdateValidationException("The archive does not match the catalogue's beatmap checksums. Check for an update again later.");

                if (ReferenceEquals(verified, revision))
                    return Task.FromResult<string?>(null);

                var verifiedUpdate = CompareCatalogueRevision(original, verified);
                lock (checkedRevisions)
                {
                    verifiedArchiveRevisions[onlineId] = (revision, verified);
                    checkedRevisions[(onlineId, hash, preference)] = verifiedUpdate;
                }

                if (verifiedUpdate.IsUpToDate)
                    return Task.FromResult<string?>(verifiedUpdate.Message);

                if (verifiedUpdate.RequiresConfirmation && !update.RequiresConfirmation)
                    throw new UpdateValidationException("The verified update would replace local difficulties. Check for an update again to confirm.");

                return Task.FromResult<string?>(null);
            }, onCompleted, request);
        }

        internal static HashSet<string> ReadArchiveChecksums(string filename)
        {
            using var archive = ZipFile.OpenRead(filename);
            var actual = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in archive.Entries.Where(entry => entry.Name.EndsWith(".osu", StringComparison.OrdinalIgnoreCase)))
            {
                using var stream = entry.Open();
                actual.Add(Convert.ToHexString(MD5.HashData(stream)));
            }

            return actual;
        }

        internal static async Task<APIBeatmapSet?> VerifyArchiveRevisionAsync(BeatmapSetInfo local, APIBeatmapSet advertised, HashSet<string> actual,
                                                                               IEnumerable<RitsuCatalogueProvider> providers, Func<RitsuCatalogueProvider, Task<APIBeatmapSet?>> fetch)
        {
            bool matches(APIBeatmapSet candidate) => actual.Count > 0 && candidate.Beatmaps is { Length: > 0 }
                                                     && actual.SetEquals(candidate.Beatmaps.Select(beatmap => beatmap.MD5Hash));

            if (matches(advertised))
                return advertised;

            foreach (var provider in providers)
            {
                var candidate = await fetch(provider).ConfigureAwait(false);
                if (candidate?.LastUpdated is not { } updated || advertised.LastUpdated is not { } originallyUpdated
                                                              || updated < originallyUpdated || !matches(candidate))
                    continue;

                var result = CompareCatalogueRevision(local, candidate);
                if (result.Revision != null || result.IsUpToDate)
                    return candidate;
            }

            return null;
        }

        internal static bool CatalogueConfirmsLocalRevision(BeatmapSetInfo local, APIBeatmapSet advertised, APIBeatmapSet alternate)
        {
            if (advertised.LastUpdated is not { } updated || alternate.LastUpdated != updated
                || !CompareCatalogueRevision(local, alternate).IsUpToDate)
                return false;

            return advertised.Beatmaps.All(beatmap =>
            {
                var other = alternate.Beatmaps.FirstOrDefault(b => b.OnlineID == beatmap.OnlineID);
                if (other != null && sameHash(beatmap.MD5Hash, other.MD5Hash))
                    return true;

                DateTimeOffset latest = other?.LastUpdated ?? updated;
                return beatmap.LastUpdated != default && latest != default && beatmap.LastUpdated <= latest;
            });
        }

        private static async Task<APIBeatmapSet?> fetchVerificationRevisionAsync(int onlineId, RitsuCatalogueProvider provider, CancellationToken token)
        {
            try
            {
                using var catalogue = new RitsuCatalogueClient(preference: provider);
                return await catalogue.GetBeatmapSetAsync(onlineId, token).ConfigureAwait(false);
            }
            catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException
                                          || error is OperationCanceledException && !token.IsCancellationRequested)
            {
                Logger.Log($"Could not verify the revision of beatmap set {onlineId} with {provider}: {error.Message}", LoggingTarget.Database);
                return null;
            }
        }

        private static bool sameRevision(APIBeatmapSet left, APIBeatmapSet right) =>
            left.LastUpdated == right.LastUpdated && left.Beatmaps != null && right.Beatmaps != null
            && left.Beatmaps.Select(beatmap => beatmap.MD5Hash).ToHashSet(StringComparer.OrdinalIgnoreCase)
                   .SetEquals(right.Beatmaps.Select(beatmap => beatmap.MD5Hash));

        private static bool sameHash(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

        private Task<APIBeatmapSet> getCatalogueSet(int id, RitsuCatalogueProvider preference)
        {
            var key = (id, preference);
            lock (catalogueChecks)
            {
                if (catalogueChecks.TryGetValue(key, out var active))
                    return active;

                var pending = fetchCatalogueSet(id, preference);
                catalogueChecks.Add(key, pending);
                _ = pending.ContinueWith(_ =>
                {
                    lock (catalogueChecks)
                        catalogueChecks.Remove(key);
                }, TaskScheduler.Default);
                return pending;
            }
        }

        private static async Task<APIBeatmapSet> fetchCatalogueSet(int id, RitsuCatalogueProvider preference)
        {
            using var catalogue = new RitsuCatalogueClient();
            return await catalogue.GetBeatmapSetForUpdateAsync(id, preference, CancellationToken.None).ConfigureAwait(false);
        }

        internal sealed record CatalogueUpdate(string Message, APIBeatmapSet? Revision = null, bool RequiresConfirmation = false, bool IsUpToDate = false);

        public BeatmapModelDownloader(IModelImporter<BeatmapSetInfo> beatmapImporter, IAPIProvider api)
            : base(beatmapImporter, api)
        {
        }
    }
}
