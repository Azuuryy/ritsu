// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System.Collections.Generic;
using osu.Game.Rulesets.Scoring;

namespace osu.Game.LocalPriority
{
    /// <summary>
    /// Local profiles: whether the network may be used at all. (Which requests may be sent is decided by the online patch,
    /// in <see cref="Online.API.APIRequest"/>.)
    /// </summary>
    public static partial class LocalPriorityPolicy
    {
        /// <summary>
        /// The name of the local profiles feature (its settings tab).
        /// </summary>
        public const string GAME_NAME = @"Ritsu";

        /// <summary>
        /// Whether online resources (avatars, beatmap covers, audio previews, the beatmap metadata cache) may be fetched.
        /// </summary>
        public static bool AllowOnlineResources => NetworkAllowed;

        /// <summary>
        /// Ritsu: whether an attempt counts as a local play. It counts once at least one basic result (hit or miss) has been judged;
        /// ticks, ignored hits, combo breaks and bonuses alone do not count.
        /// </summary>
        /// <param name="hits">The judged results of the attempt, keyed by result.</param>
        public static bool CountsAsAttempt(IReadOnlyDictionary<HitResult, int> hits)
        {
            foreach (var (result, count) in hits)
            {
                if (result.IsBasic() && count > 0)
                    return true;
            }

            return false;
        }
    }
}
