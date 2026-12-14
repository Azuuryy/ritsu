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
        public const string PLAYER = "results.player";

        public static readonly IReadOnlyList<string> All = new[] { TITLE, SCORE, RANK, GRAPH, PERFECT, MODS, BUTTONS, BACK, OTHER_SCORES, PLAYER };

        private static readonly IReadOnlyList<RitsuComponentVersion> every = new[] { RitsuComponentVersion.Lazer, RitsuComponentVersion.Stable, RitsuComponentVersion.G0v0 };
        private static readonly IReadOnlyList<RitsuComponentVersion> lazer = new[] { RitsuComponentVersion.Lazer };
        private static readonly IReadOnlyList<RitsuComponentVersion> not_lazer = new[] { RitsuComponentVersion.Stable, RitsuComponentVersion.G0v0 };
        private static readonly IReadOnlyList<RitsuComponentVersion> g0v0 = new[] { RitsuComponentVersion.G0v0 };

        public static IReadOnlyList<RitsuComponentVersion> VersionsOf(string id) => id switch
        {
            PERFECT => not_lazer,
            OTHER_SCORES => lazer,
            // g0v0 keeps the player apart from the map, and picks another score there.
            PLAYER => g0v0,
            _ => every,
        };

        /// <summary>Whether a block stays out of a screen started from <paramref name="start"/> until the player places it.</summary>
        internal static bool HiddenByDefault(string id, RitsuComponentVersion start) => start switch
        {
            RitsuComponentVersion.Lazer => id is GRAPH or PERFECT or PLAYER,
            RitsuComponentVersion.Stable => id is OTHER_SCORES or PLAYER,
            _ => id is GRAPH or OTHER_SCORES,
        };

        internal static RitsuComponentVersion StartingPointFor(ResultsScreenStyle style) => style switch
        {
            ResultsScreenStyle.Legacy => RitsuComponentVersion.Stable,
            ResultsScreenStyle.V2 => RitsuComponentVersion.G0v0,
            _ => RitsuComponentVersion.Lazer,
        };

        internal static ResultsScreenStyle StyleFor(RitsuComponentVersion start) => start switch
        {
            RitsuComponentVersion.Stable => ResultsScreenStyle.Legacy,
            RitsuComponentVersion.G0v0 => ResultsScreenStyle.V2,
            _ => ResultsScreenStyle.Default,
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
            PLAYER => "Player",
            _ => id,
        };
    }
}
