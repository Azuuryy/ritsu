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

        /// <summary>Song Select's skinnable container (Interface Workshop, part 1a).</summary>
        SongSelect,
    }

    public static class RitsuInterfaceZones
    {
        public const string OSU_RULESET = "osu";

        /// <summary>The zone of any screen a container lookup belongs to, or null when interfaces leave it to the skin.</summary>
        public static RitsuInterfaceZone? Of(GlobalSkinnableContainerLookup lookup)
            => For(lookup) ?? (lookup.Lookup == GlobalSkinnableContainers.SongSelect ? RitsuInterfaceZone.SongSelect : null);

        public static RitsuInterfaceScreen ScreenOf(RitsuInterfaceZone zone) => zone == RitsuInterfaceZone.SongSelect ? RitsuInterfaceScreen.SongSelect : RitsuInterfaceScreen.Gameplay;

        /// <summary>The gameplay zone a container lookup belongs to, or null when interfaces leave it to the skin or it is another screen's.</summary>
        public static RitsuInterfaceZone? For(GlobalSkinnableContainerLookup lookup)
        {
            switch (lookup.Lookup)
            {
                case GlobalSkinnableContainers.MainHUDComponents when lookup.Ruleset == null:
                    return RitsuInterfaceZone.SharedHud;

                case GlobalSkinnableContainers.MainHUDComponents when lookup.Ruleset.ShortName == OSU_RULESET:
                    return RitsuInterfaceZone.RulesetHud;

                case GlobalSkinnableContainers.Playfield when lookup.Ruleset?.ShortName == OSU_RULESET:
                    return RitsuInterfaceZone.Playfield;

                default:
                    return null;
            }
        }
    }
}
