// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using Newtonsoft.Json.Linq;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: one element of an interface layer, and what it follows (Skin Workshop interfaces, part 1).</summary>
    public class RitsuInterfaceElement
    {
        /// <summary>Whether it is drawn inside the playfield, scaling and moving with it, rather than over the screen.</summary>
        public bool FollowsPlayfield { get; set; }

        /// <summary>
        /// The element in the skin layout format (<see cref="SerialisedDrawableInfo"/>). Kept as raw JSON so an element whose type no longer
        /// exists stays in the file.
        /// </summary>
        public JObject Info { get; set; } = new JObject();

        public RitsuInterfaceElement Copy() => new RitsuInterfaceElement { FollowsPlayfield = FollowsPlayfield, Info = (JObject)Info.DeepClone() };
    }
}
