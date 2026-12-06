// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: the interface layouts of every screen, so a container finds the ones of its own screen (Interface Workshop, part 1a).</summary>
    public class RitsuInterfaceLayoutSet
    {
        public readonly RitsuInterfaceLayouts Gameplay;

        public readonly RitsuInterfaceLayouts SongSelect;

        public RitsuInterfaceLayoutSet(RitsuInterfaceLayouts gameplay, RitsuInterfaceLayouts songSelect)
        {
            Gameplay = gameplay;
            SongSelect = songSelect;
        }

        public RitsuInterfaceLayouts For(RitsuInterfaceZone zone) => RitsuInterfaceZones.ScreenOf(zone) == RitsuInterfaceScreen.SongSelect ? SongSelect : Gameplay;
    }
}
