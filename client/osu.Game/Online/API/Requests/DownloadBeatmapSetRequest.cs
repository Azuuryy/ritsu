// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.IO.Network;
using osu.Framework.Logging;
using osu.Game.Overlays.BeatmapListing;
using osu.Game.Beatmaps;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace osu.Game.Online.API.Requests
{
    public class DownloadBeatmapSetRequest : ArchiveDownloadRequest<IBeatmapSetInfo>
    {
        private readonly bool noVideo;
        internal IReadOnlyList<RitsuCatalogueSource>? CatalogueSources { get; init; }
        internal Func<string, CancellationToken, Task<bool>>? ValidateCatalogueArchive { get; init; }

        public DownloadBeatmapSetRequest(IBeatmapSetInfo set, bool noVideo)
            : base(set)
        {
            this.noVideo = noVideo;
        }

        public async Task PerformCatalogueAsync(IAPIProvider api)
        {
            AttachAPI(api);
            if (CompletionState != APIRequestCompletionState.Waiting) return;
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            void cancel(Exception _) => cancellation.Cancel();
            Failure += cancel;
            string? filename = null;
            bool handedOff = false;
            try
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
                RitsuUserAgent.Apply(client);
                filename = await DownloadFromCataloguesAsync(client, CatalogueSources ?? RitsuCatalogueSources.Order(), progress => api.Schedule(() =>
                {
                    if (CompletionState == APIRequestCompletionState.Waiting)
                        SetProgress(progress);
                }), cancellation.Token).ConfigureAwait(false);

                if (CompletionState != APIRequestCompletionState.Waiting) throw new OperationCanceledException();
                api.Schedule(() =>
                {
                    if (CompletionState == APIRequestCompletionState.Completed)
                        SetProgress(1);
                });
                TriggerSuccess(filename);
                handedOff = true;
            }
            catch (Exception e) { Fail(e); }
            finally
            {
                Failure -= cancel;
                if (!handedOff && filename != null) File.Delete(filename);
            }
        }

        internal async Task<string> DownloadFromCataloguesAsync(HttpClient client, IReadOnlyList<RitsuCatalogueSource> sources,
                                                                Action<float> progress, CancellationToken cancellation)
        {
            Exception? last = null;
            InvalidDataException? mismatch = null;
            var buffer = new byte[65536];

            foreach (var source in sources)
            {
                cancellation.ThrowIfCancellationRequested();
                string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".osz");
                bool accepted = false;

                try
                {
                    using var response = await client.GetAsync(source.DownloadUrl(Model.OnlineID, noVideo), HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
                    response.EnsureSuccessStatusCode();
                    progress(0);
                    await using (var input = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false))
                    await using (var output = File.Create(path))
                    {
                        long received = 0;
                        int count;
                        while ((count = await input.ReadAsync(buffer, cancellation).ConfigureAwait(false)) > 0)
                        {
                            if (CompletionState != APIRequestCompletionState.Waiting)
                                throw new OperationCanceledException();

                            await output.WriteAsync(buffer.AsMemory(0, count), cancellation).ConfigureAwait(false);
                            received += count;
                            if (response.Content.Headers.ContentLength is long total && total > 0)
                                progress(Math.Min(0.99f, (float)received / total));
                        }
                    }

                    if (ValidateCatalogueArchive != null && !await ValidateCatalogueArchive(path, cancellation).ConfigureAwait(false))
                        throw new InvalidDataException("The archive does not match the available catalogue checksums. Check for an update again later.");

                    cancellation.ThrowIfCancellationRequested();
                    RitsuCatalogueSources.ReportSuccess(source);
                    accepted = true;
                    return path;
                }
                catch (InvalidDataException error)
                {
                    mismatch = error;
                    Logger.Log($"Rejected the archive for beatmap set {Model.OnlineID} from {source.Name}: {error.Message}", LoggingTarget.Database);
                }
                catch (Exception error) when (error is HttpRequestException or HttpIOException)
                {
                    last = error;
                    RitsuCatalogueSources.ReportFailure(source, error.Message);
                    Logger.Log($"Ritsu download of beatmap set {Model.OnlineID} from {source.Name} failed: {error.Message}");
                }
                finally
                {
                    if (!accepted)
                        File.Delete(path);
                }
            }

            throw mismatch ?? last ?? new InvalidOperationException("No beatmap catalogue is available.");
        }

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Timeout = 60000;
            return req;
        }

        protected override string FileExtension => ".osz";

        protected override string Target => $@"beatmapsets/{Model.OnlineID}/download{(noVideo ? "?noVideo=1" : "")}";
    }
}
