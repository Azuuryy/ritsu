// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Offline.Ranked
{
    /// <summary>
    /// A player on the Ranked board. <see cref="Position"/> is null while they have no ranked score in the mode.
    /// </summary>
    internal sealed record RitsuRankedPlayer(int? Position, long OsuId, string Username, string CountryCode, long RankedScore, double Accuracy, int PlayCount, RitsuRankedGrades Grades);

    internal sealed record RitsuRankedGrades(int Ss, int S, int A);

    /// <summary>
    /// A player's best score on one beatmap (identified by its MD5 hash), with their place on that beatmap.
    /// </summary>
    internal sealed record RitsuRankedBest(string Beatmap, int Position, SoloScoreInfo Score);

    /// <summary>
    /// One score the signed-in player sent, and whether it became their best.
    /// </summary>
    internal sealed record RitsuRankedSubmission(string Beatmap, int RulesetId, long TotalScore, double Accuracy, string Rank, string[] Mods, bool NewBest, DateTimeOffset SubmittedAt);

    /// <summary>
    /// A beatmap with ranked scores. <see cref="MyPosition"/> is the signed-in player's place on it, if they have one.
    /// </summary>
    internal sealed record RitsuRankedBeatmap(string Beatmap, int Players, DateTimeOffset? LastPlayedAt, int? MyPosition);

    /// <summary>
    /// The Ranked server could not be reached or failed. Local play is unaffected.
    /// </summary>
    internal sealed class RitsuRankedUnavailableException : Exception
    {
        public RitsuRankedUnavailableException(Exception? inner = null)
            : base("The Ranked server can't be reached.", inner)
        {
        }
    }

    /// <summary>
    /// The request needs a session and there is none, or the server refused it.
    /// </summary>
    internal sealed class RitsuRankedExpiredException : Exception
    {
        public RitsuRankedExpiredException()
            : base("The Ranked session expired.")
        {
        }
    }
}
