// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: a gameplay part an interface version lays out (Skin Workshop interfaces, part 1).</summary>
    public enum RitsuInterfaceZone
    {
        /// <summary>The HUD shared by every ruleset.</summary>
        SharedHud,

        /// <summary>The osu!standard HUD.</summary>
        RulesetHud,

        /// <summary>The osu!standard playfield.</summary>
        Playfield,
    }

    public static class RitsuInterfaceZones
    {
        private const string osu_ruleset = "osu";

        /// <summary>The zone a container lookup belongs to, or null when interfaces leave it to the skin.</summary>
        public static RitsuInterfaceZone? For(GlobalSkinnableContainerLookup lookup)
        {
            switch (lookup.Lookup)
            {
                case GlobalSkinnableContainers.MainHUDComponents when lookup.Ruleset == null:
                    return RitsuInterfaceZone.SharedHud;

                case GlobalSkinnableContainers.MainHUDComponents when lookup.Ruleset.ShortName == osu_ruleset:
                    return RitsuInterfaceZone.RulesetHud;

                case GlobalSkinnableContainers.Playfield when lookup.Ruleset?.ShortName == osu_ruleset:
                    return RitsuInterfaceZone.Playfield;

                default:
                    return null;
            }
        }
    }
}
