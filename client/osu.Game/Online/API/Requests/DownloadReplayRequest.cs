// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using osu.Game.Offline;
using osu.Game.Scoring;

namespace osu.Game.Online.API.Requests
{
    public class DownloadReplayRequest : ArchiveDownloadRequest<IScoreInfo>
    {
        public DownloadReplayRequest(IScoreInfo score)
            : base(score)
        {
        }

        /// <summary>
        /// Downloads the replay of a Ranked score from the Ritsu server instead of osu!. Only scores the server announced a replay for.
        /// </summary>
        public async Task PerformRankedAsync(IAPIProvider api)
        {
            AttachAPI(api);
            if (CompletionState != APIRequestCompletionState.Waiting) return;

            string? path = null;
            bool handedOff = false;

            try
            {
                using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                path = await RitsuScoreServer.DownloadReplayAsync(Model.OnlineID, cancellation.Token).ConfigureAwait(false);
                api.Schedule(() =>
                {
                    if (CompletionState == APIRequestCompletionState.Waiting)
                        SetProgress(1);
                });
                TriggerSuccess(path);
                handedOff = true;
            }
            catch (Exception e)
            {
                Fail(e);
            }
            finally
            {
                if (!handedOff && path != null)
                    File.Delete(path);
            }
        }

        protected override string FileExtension => ".osr";

        protected override string Target => $@"scores/{Model.OnlineID}/download";
    }
}
