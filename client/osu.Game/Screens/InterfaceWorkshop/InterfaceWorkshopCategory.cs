// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.ComponentModel;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>Ritsu: the screens the Interface Workshop lays out (part 1a: Song Select, shown as the Play menu; part 2a: Results).</summary>
    public enum InterfaceWorkshopCategory
    {
        [Description("Play menu")]
        SongSelect,

        [Description("Results")]
        Results,
    }
}
