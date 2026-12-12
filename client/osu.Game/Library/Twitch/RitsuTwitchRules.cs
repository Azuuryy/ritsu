// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Bindables;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// The player's rules for accepting Twitch requests: whether the queue is open, the queue and per-viewer limits, and the
    /// star rating range. The bindables are the configuration, so Settings and the play queue always agree.
    /// </summary>
    internal sealed record RitsuTwitchRules(IBindable<bool> Open, IBindable<int> QueueLimit, IBindable<int> ViewerLimit, IBindable<double> StarMinimum, IBindable<double> StarMaximum)
    {
        internal const int DEFAULT_QUEUE_LIMIT = 10;
        internal const int DEFAULT_VIEWER_LIMIT = 3;
        internal const int MAX_VIEWER_LIMIT = 10;

        /// <summary>
        /// A maximum at or above this value means there is no maximum.
        /// </summary>
        internal const double NO_MAXIMUM_STARS = 10;

        public static RitsuTwitchRules CreateDefault() => new RitsuTwitchRules(
            new Bindable<bool>(true),
            new Bindable<int>(DEFAULT_QUEUE_LIMIT),
            new Bindable<int>(DEFAULT_VIEWER_LIMIT),
            new Bindable<double>(0),
            new Bindable<double>(NO_MAXIMUM_STARS));

        /// <summary>
        /// The queue limit, kept between 1 and the hard cap of pending requests.
        /// </summary>
        public int EffectiveQueueLimit => Math.Clamp(QueueLimit.Value, 1, RitsuTwitchRequests.MAX_PENDING);

        /// <summary>
        /// The per-viewer limit, kept between 1 and <see cref="MAX_VIEWER_LIMIT"/>.
        /// </summary>
        public int EffectiveViewerLimit => Math.Clamp(ViewerLimit.Value, 1, MAX_VIEWER_LIMIT);

        public bool IsOutsideStarRange(double stars) => stars < StarMinimum.Value || (StarMaximum.Value < NO_MAXIMUM_STARS && stars > StarMaximum.Value);

        public bool IsInsideStarRange(double stars) => !IsOutsideStarRange(stars);
    }
}
