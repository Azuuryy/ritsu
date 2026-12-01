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
using osu.Game.Database;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapListing;

namespace osu.Game.Beatmaps
{
    public class BeatmapModelDownloader : ModelDownloader<BeatmapSetInfo, IBeatmapSetInfo>
    {
        private readonly Dictionary<int, Task<APIBeatmapSet>> catalogueChecks = new Dictionary<int, Task<APIBeatmapSet>>();

        // ritsu: the result of the last catalogue check of each set during this session, keyed by the set's online ID and local hash,
        // so Song Select checks a set once instead of on every selection.
        private readonly Dictionary<(int OnlineID, string Hash), CatalogueUpdate> checkedRevisions = new Dictionary<(int, string), CatalogueUpdate>();
        protected override ArchiveDownloadRequest<IBeatmapSetInfo> CreateDownloadRequest(IBeatmapSetInfo set, bool minimiseDownloadSize) =>
            new DownloadBeatmapSetRequest(set, minimiseDownloadSize);

        public override ArchiveDownloadRequest<IBeatmapSetInfo>? GetExistingDownload(IBeatmapSetInfo model)
            => CurrentDownloads.Find(r => r.Model.OnlineID == model.OnlineID);

        public bool Download(IBeatmapSetInfo model, bool withoutVideo) => Download(model, withoutVideo, null);

        public void DownloadAsUpdate(BeatmapSetInfo originalModel, bool withoutVideo) => Download(originalModel, withoutVideo, originalModel);

        internal async Task<CatalogueUpdate> CheckCatalogueUpdateAsync(BeatmapSetInfo local, APIBeatmapSet? knownRevision)
        {
            try
            {
                var remote = knownRevision ?? await getCatalogueSet(local.OnlineID).ConfigureAwait(false);
                var result = CompareCatalogueRevision(local, remote);
                lock (checkedRevisions)
                    checkedRevisions[(local.OnlineID, local.Hash)] = result;
                return result;
            }
            catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound)
            {
                return new CatalogueUpdate("Beatmap not found in the Torii catalogue.");
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException or Newtonsoft.Json.JsonException or InvalidOperationException)
            {
                return new CatalogueUpdate("The Torii catalogue is unavailable. Try again later.");
            }
        }

        /// <summary>
        /// The result of an earlier catalogue check of this exact local set during this session, if any.
        /// </summary>
        internal CatalogueUpdate? GetCheckedRevision(BeatmapSetInfo local)
        {
            lock (checkedRevisions)
                return checkedRevisions.GetValueOrDefault((local.OnlineID, local.Hash));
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

            return changed ? new CatalogueUpdate("Beatmap update available.", remote, confirm) : new CatalogueUpdate("Beatmap is up to date.");
        }

        internal bool DownloadCatalogueUpdate(BeatmapSetInfo original, APIBeatmapSet revision, bool withoutVideo, BeatmapManager manager, Action onCompleted)
        {
            Guid id = original.ID;
            int onlineId = original.OnlineID;
            string hash = original.Hash;
            var expected = revision.Beatmaps.Select(beatmap => beatmap.MD5Hash).ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool matchesCurrent() => manager.QueryBeatmapSet(set => set.ID == id && !set.DeletePending && set.OnlineID == onlineId && set.Hash == hash) != null;
            if (!matchesCurrent())
                return false;

            return Download(original, withoutVideo, original, filename =>
            {
                using var archive = ZipFile.OpenRead(filename);
                var actual = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in archive.Entries.Where(entry => entry.Name.EndsWith(".osu", StringComparison.OrdinalIgnoreCase)))
                {
                    using var stream = entry.Open();
                    actual.Add(Convert.ToHexString(MD5.HashData(stream)));
                }

                return expected.Count > 0 && expected.SetEquals(actual) && matchesCurrent();
            }, onCompleted);
        }

        private static bool sameHash(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

        private Task<APIBeatmapSet> getCatalogueSet(int id)
        {
            lock (catalogueChecks)
            {
                if (catalogueChecks.TryGetValue(id, out var active))
                    return active;

                var pending = fetchCatalogueSet(id);
                catalogueChecks.Add(id, pending);
                _ = pending.ContinueWith(_ =>
                {
                    lock (catalogueChecks)
                        catalogueChecks.Remove(id);
                }, TaskScheduler.Default);
                return pending;
            }
        }

        private static async Task<APIBeatmapSet> fetchCatalogueSet(int id)
        {
            using var catalogue = new RitsuCatalogueClient();
            return await catalogue.GetBeatmapSetAsync(id, CancellationToken.None).ConfigureAwait(false);
        }

        internal sealed record CatalogueUpdate(string Message, APIBeatmapSet? Revision = null, bool RequiresConfirmation = false);

        public BeatmapModelDownloader(IModelImporter<BeatmapSetInfo> beatmapImporter, IAPIProvider api)
            : base(beatmapImporter, api)
        {
        }
    }
}
