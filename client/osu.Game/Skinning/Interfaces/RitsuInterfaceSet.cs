// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using osu.Game.Configuration;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>
    /// Ritsu: the interface of every screen of the client, chosen as one (interface sets, part 2a). Ritsu ships read-only sets
    /// (<see cref="RitsuBuiltInSets"/>); the player's own sets are stored in <c>ritsu/interfaces/sets/</c>.
    /// </summary>
    public class RitsuInterfaceSet
    {
        public const int CURRENT_FORMAT = 1;

        public int FormatVersion { get; set; } = CURRENT_FORMAT;

        public string ID { get; set; } = Guid.NewGuid().ToString();

        public string Name { get; set; } = string.Empty;

        /// <summary>The gameplay interface, or none: the skin's own layout, as with no active version before sets.</summary>
        public RitsuInterfaceVersion? Gameplay { get; set; }

        /// <summary>
        /// Where the Play menu starts from: the version of each main component it has no layout for, whether its bottom bar uses the skin's
        /// images and, without a layout, the stable screen's 1366×768 shape. It plays the part of the old "stable-style song select" option.
        /// </summary>
        public RitsuComponentVersion PlayMenuStart { get; set; } = RitsuComponentVersion.Lazer;

        /// <summary>The Play menu (Song Select) layout, or none: the starting point's defaults.</summary>
        public RitsuInterfaceVersion? PlayMenu { get; set; }

        /// <summary>The results screen's style.</summary>
        public ResultsScreenStyle Results { get; set; } = ResultsScreenStyle.Default;

        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public RitsuInterfaceVersion? ResultsLayout { get; set; }

        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public RitsuResultsComponent[]? DefaultResultsOrder { get; set; }

        [JsonIgnore]
        public bool IsBuiltIn { get; init; }

        /// <summary>A player's copy, with a new ID and its own copies of the screens.</summary>
        public RitsuInterfaceSet Copy(string name) => new RitsuInterfaceSet
        {
            Name = name,
            Gameplay = Gameplay?.Duplicate(name),
            PlayMenuStart = PlayMenuStart,
            PlayMenu = PlayMenu?.Duplicate(name),
            Results = Results,
            ResultsLayout = ResultsLayout?.Duplicate(name),
            DefaultResultsOrder = DefaultResultsOrder?.ToArray(),
        };

        public RitsuInterfaceVersion? EntryFor(RitsuInterfaceScreen screen) => screen switch
        {
            RitsuInterfaceScreen.Gameplay => Gameplay,
            RitsuInterfaceScreen.SongSelect => PlayMenu,
            RitsuInterfaceScreen.Results => ResultsLayout,
            _ => throw new ArgumentOutOfRangeException(nameof(screen)),
        };

        /// <summary>Stores <paramref name="version"/> as the entry of <paramref name="screen"/>; a Play menu draft's starting point becomes the set's.</summary>
        public void SetEntry(RitsuInterfaceScreen screen, RitsuInterfaceVersion? version)
        {
            switch (screen)
            {
                case RitsuInterfaceScreen.Gameplay:
                    Gameplay = version;
                    break;

                case RitsuInterfaceScreen.SongSelect:
                    PlayMenu = version;

                    if (version?.StartingPoint is RitsuComponentVersion start)
                        PlayMenuStart = start;

                    break;

                case RitsuInterfaceScreen.Results:
                    ResultsLayout = version;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(screen));
            }
        }
    }

    /// <summary>Ritsu: the sets Ritsu ships, read only. Each reproduces today's screens with the matching display options.</summary>
    public static class RitsuBuiltInSets
    {
        public const string LAZER = "ritsu.lazer";
        public const string STABLE = "ritsu.stable";
        public const string G0V0 = "ritsu.g0v0";

        /// <summary>Fresh instances on every call, so a caller can never change a built-in set.</summary>
        public static IReadOnlyList<RitsuInterfaceSet> All => new[]
        {
            new RitsuInterfaceSet { ID = LAZER, Name = "Lazer", IsBuiltIn = true },
            new RitsuInterfaceSet { ID = STABLE, Name = "Stable", PlayMenuStart = RitsuComponentVersion.Stable, Results = ResultsScreenStyle.Legacy, IsBuiltIn = true },
            new RitsuInterfaceSet { ID = G0V0, Name = "g0v0", Results = ResultsScreenStyle.V2, IsBuiltIn = true },
        };

        public static bool IsBuiltIn(string? id) => id == LAZER || id == STABLE || id == G0V0;
    }
}
