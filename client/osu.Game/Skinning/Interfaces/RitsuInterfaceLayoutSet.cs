// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Bindables;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: the interface layouts of every screen, so a container finds the ones of its own screen (Interface Workshop, part 1a).</summary>
    public class RitsuInterfaceLayoutSet
    {
        public readonly RitsuInterfaceLayouts Gameplay;

        public readonly RitsuInterfaceLayouts SongSelect;

        public readonly RitsuInterfaceLayouts Results;

        public RitsuInterfaceLayoutSet(RitsuInterfaceLayouts gameplay, RitsuInterfaceLayouts songSelect)
            : this(gameplay, songSelect, new RitsuInterfaceLayouts(new RitsuInterfaceStore(songSelect.Store.Sets, RitsuInterfaceScreen.Results), new BindableBool()))
        {
        }

        public RitsuInterfaceLayoutSet(RitsuInterfaceLayouts gameplay, RitsuInterfaceLayouts songSelect, RitsuInterfaceLayouts results)
        {
            Gameplay = gameplay;
            SongSelect = songSelect;
            Results = results;
        }

        public RitsuInterfaceLayouts For(RitsuInterfaceZone zone) => RitsuInterfaceZones.ScreenOf(zone) switch
        {
            RitsuInterfaceScreen.SongSelect => SongSelect,
            RitsuInterfaceScreen.Results => Results,
            _ => Gameplay,
        };
    }
}
