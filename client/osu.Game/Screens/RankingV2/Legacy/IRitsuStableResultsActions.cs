// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Bindables;

namespace osu.Game.Screens.RankingV2.Legacy
{
    /// <summary>
    /// Ritsu: what lazer's stable retry and watch replay buttons need from the results screen. lazer's own <c>IResultsScreenV2</c>
    /// belongs to its unfinished results screen, which Ritsu does not take; these are the same four members.
    /// </summary>
    [Cached]
    public interface IRitsuStableResultsActions
    {
        bool CanRetry { get; }

        void PerformRetry();

        IBindable<bool> CanWatchReplay { get; }

        void WatchReplay();
    }
}
