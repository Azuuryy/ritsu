// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: which version of a screen's own component is drawn (Interface Workshop, part 1a).</summary>
    public enum RitsuComponentVersion
    {
        Lazer,

        /// <summary>osu!stable's layout, drawn with the skin's images.</summary>
        Stable,

        /// <summary>g0v0's Modern V2 layout; only the results have it.</summary>
        G0v0,
    }

    /// <summary>Ritsu: Song Select's own components, which an interface can move and switch between versions (Interface Workshop, part 1a).</summary>
    public static class RitsuSongSelectComponents
    {
        public const string BEATMAP_LIST = "song-select.beatmap-list";
        public const string BEATMAP_INFO = "song-select.beatmap-info";
        public const string SEARCH = "song-select.search";
        public const string LEADERBOARD = "song-select.leaderboard";
        public const string ACTIVE_MODS = "song-select.active-mods";

        // Part 1b: drawn by the game's footer, which lends them to Song Select while it leads.
        public const string FOOTER = "song-select.footer";
        public const string BACK_BUTTON = "song-select.back-button";

        // Part 2b: drawn by the game's top bar, which lends it to Song Select while it leads.
        public const string TOP_BAR = "song-select.top-bar";

        // Part 2b: the osu! Play button, the logo's lazer version and the skin's button in the stable version. The footer lends it, as the logo follows the footer.
        public const string PLAY_BUTTON = "song-select.play-button";

        /// <summary>The components Song Select draws itself.</summary>
        public static readonly IReadOnlyList<string> OnScreen = new[] { BEATMAP_LIST, BEATMAP_INFO, SEARCH, LEADERBOARD, ACTIVE_MODS };

        /// <summary>The components the game's footer draws for Song Select.</summary>
        public static readonly IReadOnlyList<string> InFooter = new[] { FOOTER, BACK_BUTTON };

        /// <summary>The components the game's chrome (outside the footer's buttons) draws for Song Select: the top bar, and the Play button.</summary>
        public static readonly IReadOnlyList<string> Chrome = new[] { TOP_BAR, PLAY_BUTTON };

        public static readonly IReadOnlyList<string> All = OnScreen.Concat(InFooter).Concat(Chrome).ToArray();

        private static readonly RitsuComponentVersion[] both = { RitsuComponentVersion.Lazer, RitsuComponentVersion.Stable };

        /// <summary>The versions a component has. Lazer has no separate active mods.</summary>
        public static IReadOnlyList<RitsuComponentVersion> VersionsOf(string id)
        {
            switch (id)
            {
                case ACTIVE_MODS:
                    return new[] { RitsuComponentVersion.Stable };

                default:
                    return RitsuResultsBlocks.All.Contains(id) ? RitsuResultsBlocks.VersionsOf(id) : both;
            }
        }

        public static string NameOf(string id)
        {
            switch (id)
            {
                case BEATMAP_LIST:
                    return "Beatmap list";

                case BEATMAP_INFO:
                    return "Beatmap info";

                case SEARCH:
                    return "Search";

                case LEADERBOARD:
                    return "Leaderboard";

                case ACTIVE_MODS:
                    return "Active mods";

                case FOOTER:
                    return "Footer";

                case BACK_BUTTON:
                    return "Back button";

                case TOP_BAR:
                    return "Top bar";

                case PLAY_BUTTON:
                    return "Play button";

                default:
                    return RitsuResultsBlocks.NameOf(id);
            }
        }
    }
}
