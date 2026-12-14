// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using osu.Game.Configuration;

namespace osu.Game.Skinning.Interfaces
{
    public static class RitsuResultsBlocks
    {
        public const string TITLE = "results.title";
        public const string SCORE = "results.score";
        public const string RANK = "results.rank";
        public const string GRAPH = "results.graph";
        public const string PERFECT = "results.perfect";
        public const string MODS = "results.mods";
        public const string BUTTONS = "results.buttons";
        public const string BACK = "results.back";
        public const string OTHER_SCORES = "results.other-scores";

        public static readonly IReadOnlyList<string> All = new[] { TITLE, SCORE, RANK, GRAPH, PERFECT, MODS, BUTTONS, BACK, OTHER_SCORES };

        private static readonly IReadOnlyList<RitsuComponentVersion> both = new[] { RitsuComponentVersion.Lazer, RitsuComponentVersion.Stable };
        private static readonly IReadOnlyList<RitsuComponentVersion> lazer = new[] { RitsuComponentVersion.Lazer };
        private static readonly IReadOnlyList<RitsuComponentVersion> stable = new[] { RitsuComponentVersion.Stable };

        public static IReadOnlyList<RitsuComponentVersion> VersionsOf(string id) => id switch
        {
            PERFECT => stable,
            OTHER_SCORES => lazer,
            _ => both,
        };

        /// <summary>Whether a block stays out of a screen started from <paramref name="start"/> until the player places it.</summary>
        internal static bool HiddenByDefault(string id, RitsuComponentVersion start)
            => start == RitsuComponentVersion.Lazer ? id is GRAPH or PERFECT : id == OTHER_SCORES;

        internal static RitsuComponentVersion? StartingPointFor(ResultsScreenStyle style) => style switch
        {
            ResultsScreenStyle.Default => RitsuComponentVersion.Lazer,
            ResultsScreenStyle.Legacy => RitsuComponentVersion.Stable,
            _ => null,
        };

        public static string NameOf(string id) => id switch
        {
            TITLE => "Map and player",
            SCORE => "Score and judgments",
            RANK => "Rank",
            GRAPH => "Graph",
            PERFECT => "Perfect",
            MODS => "Mods",
            BUTTONS => "Buttons",
            BACK => "Back",
            OTHER_SCORES => "Other scores",
            _ => id,
        };
    }
}
