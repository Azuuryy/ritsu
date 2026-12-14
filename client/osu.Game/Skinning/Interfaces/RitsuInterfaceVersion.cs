// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: one saved arrangement of the gameplay interface, chosen apart from the skin (Skin Workshop interfaces, part 1).</summary>
    public class RitsuInterfaceVersion
    {
        /// <summary>2: one list of layers whose elements say what they follow. 1 (the first build): layers per zone, read and converted.</summary>
        public const int CURRENT_FORMAT = 2;

        public int FormatVersion { get; set; } = CURRENT_FORMAT;

        public string ID { get; set; } = Guid.NewGuid().ToString();

        public string Name { get; set; } = string.Empty;

        /// <summary>A format 1 file without screen zones: the screen still shows the skin's layout, until the screen is edited.</summary>
        public bool ScreenFromSkin { get; set; }

        /// <summary>A format 1 file without the playfield zone: the playfield still shows the skin's layout, until it is edited.</summary>
        public bool PlayfieldFromSkin { get; set; }

        /// <summary>A format 1 file with only one of the two HUD zones: its screen elements stay in that zone, the other shows the skin.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public RitsuInterfaceZone? LegacyScreenZone { get; set; }

        /// <summary>
        /// The Play menu's starting point chosen in the workshop's draft, or none: the set's own. Saving the draft into a set moves it to
        /// <see cref="RitsuInterfaceSet.PlayMenuStart"/> (interface sets, part 2a).
        /// </summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public RitsuComponentVersion? StartingPoint { get; set; }

        public bool ShouldSerializeScreenFromSkin() => ScreenFromSkin;
        public bool ShouldSerializePlayfieldFromSkin() => PlayfieldFromSkin;

        /// <summary>The version now holds what the skin showed in the screen (or the playfield).</summary>
        public void TakeOverFromSkin(bool playfield)
        {
            if (playfield)
                PlayfieldFromSkin = false;
            else
            {
                ScreenFromSkin = false;
                LegacyScreenZone = null;
            }
        }

        /// <summary>The layers, back to front.</summary>
        public List<RitsuInterfaceLayer> Layers { get; set; } = new List<RitsuInterfaceLayer>();

        internal bool HasValidStructure => FormatVersion <= CURRENT_FORMAT && Layers != null
                                           && Layers.All(l => l?.Elements != null && l.Elements.All(e => e?.Info != null));

        public const string FIRST_LAYER_NAME = "Layer 1";

        /// <summary>The order format 1's zones are drawn in, back to front: the playfield, then the shared HUD, then the osu! HUD above it.</summary>
        // Ritsu: Song Select's zone is a screen of its own; it follows the gameplay zones (Interface Workshop, part 1a).
        private static readonly RitsuInterfaceZone[] drawing_order = { RitsuInterfaceZone.Playfield, RitsuInterfaceZone.SharedHud, RitsuInterfaceZone.RulesetHud, RitsuInterfaceZone.SongSelect };

        /// <summary>Format 1's layers per zone, converted to one list when read. Never written.</summary>
        [JsonProperty("Zones")]
        private Dictionary<RitsuInterfaceZone, List<FormatOneLayer>>? formatOneZones
        {
            get => null;
            set
            {
                if (value == null)
                    return;

                bool hasSharedHud = value.ContainsKey(RitsuInterfaceZone.SharedHud);
                bool hasRulesetHud = value.ContainsKey(RitsuInterfaceZone.RulesetHud);
                ScreenFromSkin = !hasSharedHud && !hasRulesetHud;
                PlayfieldFromSkin = !value.ContainsKey(RitsuInterfaceZone.Playfield);

                if (hasSharedHud != hasRulesetHud)
                    LegacyScreenZone = hasSharedHud ? RitsuInterfaceZone.SharedHud : RitsuInterfaceZone.RulesetHud;

                foreach (var zone in drawing_order)
                {
                    if (!value.TryGetValue(zone, out var layers))
                        continue;

                    foreach (var old in layers)
                    {
                        // Each zone had its own "Layer 1": in one list, a name shared across zones says which zone it came from.
                        bool shared = value.Where(z => z.Key != zone).Any(z => z.Value.Any(l => l.Name == old.Name));

                        Layers.Add(new RitsuInterfaceLayer
                        {
                            ID = old.ID,
                            Name = shared ? $"{old.Name} ({zoneLabel(zone)})" : old.Name,
                            Hidden = old.Hidden,
                            Locked = old.Locked,
                            Elements = old.Elements.ConvertAll(e => new RitsuInterfaceElement { FollowsPlayfield = zone == RitsuInterfaceZone.Playfield, Info = e }),
                        });
                    }
                }

                if (Layers.Count == 0 && (!ScreenFromSkin || !PlayfieldFromSkin))
                    Layers.Add(new RitsuInterfaceLayer { Name = FIRST_LAYER_NAME });
            }
        }

        public bool ShouldSerializeformatOneZones() => false;

        private static string zoneLabel(RitsuInterfaceZone zone)
        {
            switch (zone)
            {
                case RitsuInterfaceZone.Playfield:
                    return "playfield";

                case RitsuInterfaceZone.SharedHud:
                    return "screen, all modes";

                default:
                    return "screen";
            }
        }

        /// <summary>A version holding what each zone shows, in one layer.</summary>
        public static RitsuInterfaceVersion CreateFrom(string name, IReadOnlyDictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]> shown)
        {
            var layer = new RitsuInterfaceLayer { Name = FIRST_LAYER_NAME };

            foreach (var zone in drawing_order)
            {
                if (!shown.TryGetValue(zone, out var elements))
                    continue;

                foreach (var element in elements)
                    layer.Add(element, zone == RitsuInterfaceZone.Playfield);
            }

            return new RitsuInterfaceVersion { Name = name, Layers = { layer } };
        }

        /// <summary>A copy with new IDs for the version and its layers.</summary>
        public RitsuInterfaceVersion Duplicate(string name) => new RitsuInterfaceVersion
        {
            Name = name,
            ScreenFromSkin = ScreenFromSkin,
            PlayfieldFromSkin = PlayfieldFromSkin,
            LegacyScreenZone = LegacyScreenZone,
            StartingPoint = StartingPoint,
            Layers = Layers.ConvertAll(l => l.Copy()),
        };

        /// <summary>Elements of every layer, with their layer, back to front.</summary>
        public IEnumerable<(RitsuInterfaceLayer layer, RitsuInterfaceElement element)> AllElements()
            => Layers.SelectMany(l => l.Elements.Select(e => (l, e)));

        private class FormatOneLayer
        {
            public string ID { get; set; } = Guid.NewGuid().ToString();
            public string Name { get; set; } = string.Empty;
            public bool Hidden { get; set; }
            public bool Locked { get; set; }
            public List<JObject> Elements { get; set; } = new List<JObject>();
        }
    }
}
