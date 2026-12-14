// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Screens.Select;

namespace osu.Game.Skinning.Interfaces
{
    public static class RitsuSongSelectFrames
    {
        // Each component the screen shows gets a frame where the screen puts it, so it can be selected and moved; the version keeps it once saved.
        public static void AddMissing(SkinnableContainer target, SongSelect songSelect, RitsuInterfaceEditSession session)
        {
            var framed = target.Components.OfType<RitsuMainComponent>().Select(f => f.ComponentID.Value).ToHashSet();

            var missing = songSelect.Slots.Where(kv => kv.Value.ShownByDefault.Value && kv.Value.Driver is not RitsuHiddenMainComponent
                                                      && !framed.Contains(kv.Key)).ToArray();
            if (missing.Length == 0)
                return;

            framed.UnionWith(StoredFrameIDs(session));

            foreach (var (id, slot) in missing)
            {
                if (!framed.Contains(id))
                    target.Add(RitsuMainComponent.For(id, slot.Version.Value));
            }
        }

        internal static IEnumerable<string> StoredFrameIDs(RitsuInterfaceEditSession? session)
            => session?.Draft?.Layers.SelectMany(l => l.Readable()).Where(e => !e.followsPlayfield)
                      .Select(e => RitsuMainComponent.StoredComponentID(e.info)).OfType<string>() ?? Enumerable.Empty<string>();
    }
}
