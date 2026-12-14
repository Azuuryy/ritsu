// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: a screen that lends its own components to the frames of its interface (Interface Workshop, part 1a).</summary>
    public interface IRitsuMainComponentHost
    {
        RitsuMainComponentSlot? SlotFor(string id);
    }
}
