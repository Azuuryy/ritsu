// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Graphics;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Overlays.SkinEditor
{
    /// <summary>
    /// Ritsu: the interface version being edited in the skin editor, for gameplay zones (Skin Workshop interfaces, part 1).
    /// Edits go into <see cref="Draft"/>, which is shown in place of the active version and saved to the interface store, never to the skin.
    /// </summary>
    public class RitsuInterfaceEditSession
    {
        private readonly RitsuInterfaceLayouts layouts;
        private readonly Func<IEnumerable<SkinnableContainer>> targets;
        private readonly Dictionary<RitsuInterfaceZone, string> currentLayers = new Dictionary<RitsuInterfaceZone, string>();
        private readonly HashSet<SkinnableContainer> watched = new HashSet<SkinnableContainer>();

        /// <summary>The version being edited; null until the first edit when the player has none.</summary>
        public RitsuInterfaceVersion? Draft { get; private set; }

        /// <summary>Whether the player edited something since the last save. Reloads on a skin change are not edits.</summary>
        public bool Edited { get; private set; }

        public void MarkEdited() => Edited = true;

        /// <summary>True from a change of <see cref="Draft"/> until the containers have rebuilt from it.</summary>
        public bool ReloadPending { get; private set; }

        /// <summary>Raised when the draft's layers change (not when elements move).</summary>
        public event Action? DraftChanged;

        /// <summary>Raised once the containers have rebuilt from a changed draft.</summary>
        public event Action? Reloaded;

        public RitsuInterfaceStore Store => layouts.Store;

        public RitsuInterfaceEditSession(RitsuInterfaceLayouts layouts, Func<IEnumerable<SkinnableContainer>> targets)
        {
            this.layouts = layouts;
            this.targets = targets;

            if (layouts.Store.Active is RitsuInterfaceVersion active)
                Show(Clone(active));
        }

        public static RitsuInterfaceVersion Clone(RitsuInterfaceVersion version) => Deserialise(Serialise(version));

        public static string Serialise(RitsuInterfaceVersion version) => JsonConvert.SerializeObject(version);

        public static RitsuInterfaceVersion Deserialise(string json) => JsonConvert.DeserializeObject<RitsuInterfaceVersion>(json)!;

        private IEnumerable<(SkinnableContainer container, RitsuInterfaceZone zone)> zones()
        {
            foreach (var container in targets())
            {
                if (RitsuInterfaceZones.For(container.Lookup) is RitsuInterfaceZone zone)
                    yield return (container, zone);
            }
        }

        /// <summary>Shows <paramref name="draft"/> in the gameplay zones, rebuilding them.</summary>
        public void Show(RitsuInterfaceVersion? draft)
        {
            Draft = draft;
            ReloadPending = true;

            foreach (var (container, _) in zones())
            {
                if (watched.Add(container))
                    container.OnComponentsLoaded += onComponentsLoaded;
            }

            layouts.Draft = draft;
            DraftChanged?.Invoke();
        }

        private void onComponentsLoaded(Drawable _)
        {
            if (!ReloadPending || !zones().All(z => z.container.ComponentsLoaded))
                return;

            ReloadPending = false;
            Reloaded?.Invoke();
        }

        /// <summary>Stops showing the draft: the active version (or the skin) shows again.</summary>
        public void End()
        {
            foreach (var container in watched)
                container.OnComponentsLoaded -= onComponentsLoaded;
            watched.Clear();

            // Another session may already show its own draft: only take back this one's.
            if (Draft != null && ReferenceEquals(layouts.Draft, Draft))
                layouts.Draft = null;
        }

        /// <summary>The layer new elements of <paramref name="zone"/> go to: the one chosen, else the front one.</summary>
        public string? CurrentLayer(RitsuInterfaceZone zone)
        {
            if (Draft?.Zones.TryGetValue(zone, out var layers) != true || layers!.Count == 0)
                return null;

            if (currentLayers.TryGetValue(zone, out string? id) && layers.Any(l => l.ID == id))
                return id;

            return layers[^1].ID;
        }

        public void SetCurrentLayer(RitsuInterfaceZone zone, string layerID)
        {
            currentLayers[zone] = layerID;
            DraftChanged?.Invoke();
        }

        /// <summary>
        /// Writes what the gameplay zones show into <see cref="Draft"/>, each element into its layer. Hidden layers and elements this build
        /// cannot read are kept as they are. Does nothing while the zones are rebuilding.
        /// </summary>
        public void Capture()
        {
            if (ReloadPending)
                return;

            foreach (var (container, zone) in zones())
            {
                if (!container.ComponentsLoaded)
                    continue;

                Draft ??= new RitsuInterfaceVersion { Name = nextName() };

                if (!Draft.Zones.TryGetValue(zone, out var layers) || layers.Count == 0)
                    Draft.Zones[zone] = layers = new List<RitsuInterfaceLayer> { new RitsuInterfaceLayer { Name = RitsuInterfaceVersion.FIRST_LAYER_NAME } };

                var visible = layers.Where(l => !l.Hidden).ToDictionary(l => l.ID);
                var fallback = CurrentLayer(zone) is string current && visible.TryGetValue(current, out var chosen)
                    ? chosen
                    : layers.LastOrDefault(l => !l.Hidden) ?? layers[^1];

                foreach (var layer in visible.Values)
                    layer.Elements.RemoveAll(readable);

                var drawables = container.Components.OfType<Drawable>()
                                         .Select((d, i) => (d, i))
                                         .OrderByDescending(x => x.d.Depth)
                                         .ThenBy(x => x.i)
                                         .Select(x => x.d);

                foreach (var drawable in drawables)
                {
                    var layer = RitsuInterfaceLayouts.LayerOf(drawable) is string id && visible.TryGetValue(id, out var own) ? own : fallback;
                    layer.Add(drawable.CreateSerialisedInfo());
                    RitsuInterfaceLayouts.SetLayer(drawable, layer.ID);
                }
            }
        }

        private static bool readable(JObject element)
        {
            try
            {
                return element.ToObject<SerialisedDrawableInfo>(RitsuInterfaceLayer.Serializer)?.Type != null;
            }
            catch
            {
                return false;
            }
        }

        private string nextName()
        {
            var names = Store.Versions.Select(v => v.Name).ToHashSet();

            for (int i = 1;; i++)
            {
                string name = $"Gameplay {i}";
                if (!names.Contains(name))
                    return name;
            }
        }

        /// <summary>Captures the zones and saves the draft as the active version. Returns the saved version, or null if nothing to save.</summary>
        public RitsuInterfaceVersion? SaveToStore()
        {
            Capture();

            if (Draft == null)
                return null;

            Store.Save(Clone(Draft));
            Store.ActiveID = Draft.ID;
            Edited = false;
            return Draft;
        }

        /// <summary>Removes the gameplay zones from the draft, so the skin's layout or the default shows. Saved only by <see cref="SaveToStore"/>.</summary>
        public void RevertToDefault()
        {
            if (Draft == null)
                return;

            Draft.Zones.Clear();
            Edited = true;
            Show(Draft);
        }

        private List<RitsuInterfaceLayer>? layersOf(RitsuInterfaceZone zone)
        {
            Edited = true;
            Capture();
            return Draft?.Zones.GetValueOrDefault(zone);
        }

        public RitsuInterfaceLayer? AddLayer(RitsuInterfaceZone zone)
        {
            if (layersOf(zone) is not List<RitsuInterfaceLayer> layers)
                return null;

            var layer = new RitsuInterfaceLayer { Name = $"Layer {layers.Count + 1}" };
            layers.Add(layer);
            currentLayers[zone] = layer.ID;
            Show(Draft);
            return layer;
        }

        public void RenameLayer(RitsuInterfaceZone zone, string layerID, string name)
        {
            if (layersOf(zone)?.Find(l => l.ID == layerID) is not RitsuInterfaceLayer layer || string.IsNullOrWhiteSpace(name))
                return;

            layer.Name = name.Trim();
            DraftChanged?.Invoke();
        }

        /// <summary>Deletes a layer; its elements go to the layer below it (above it for the bottom layer). The last layer of a zone stays.</summary>
        public bool DeleteLayer(RitsuInterfaceZone zone, string layerID)
        {
            if (layersOf(zone) is not List<RitsuInterfaceLayer> layers || layers.Count < 2)
                return false;

            int index = layers.FindIndex(l => l.ID == layerID);
            if (index < 0)
                return false;

            var deleted = layers[index];
            var receiver = layers[index == 0 ? 1 : index - 1];

            if (index == 0)
                receiver.Elements.InsertRange(0, deleted.Elements);
            else
                receiver.Elements.AddRange(deleted.Elements);

            layers.RemoveAt(index);
            Show(Draft);
            return true;
        }

        /// <summary>Moves a layer; index 0 is the back.</summary>
        public void MoveLayer(RitsuInterfaceZone zone, int from, int to)
        {
            if (layersOf(zone) is not List<RitsuInterfaceLayer> layers || from == to
                || from < 0 || from >= layers.Count || to < 0 || to >= layers.Count)
                return;

            var layer = layers[from];
            layers.RemoveAt(from);
            layers.Insert(to, layer);
            Show(Draft);
        }

        public void SetHidden(RitsuInterfaceZone zone, string layerID, bool hidden)
        {
            if (layersOf(zone)?.Find(l => l.ID == layerID) is not RitsuInterfaceLayer layer || layer.Hidden == hidden)
                return;

            layer.Hidden = hidden;
            Show(Draft);
        }

        public void SetLocked(RitsuInterfaceZone zone, string layerID, bool locked)
        {
            if (layersOf(zone)?.Find(l => l.ID == layerID) is not RitsuInterfaceLayer layer || layer.Locked == locked)
                return;

            layer.Locked = locked;
            DraftChanged?.Invoke();
        }

        /// <summary>Whether <paramref name="drawable"/> belongs to a locked layer.</summary>
        public bool IsLocked(Drawable drawable)
        {
            if (Draft == null || RitsuInterfaceLayouts.LayerOf(drawable) is not string id)
                return false;

            return Draft.Zones.Values.Any(layers => layers.Any(l => l.ID == id && l.Locked));
        }

        /// <summary>Moves elements to another layer of their zone.</summary>
        public void MoveToLayer(IEnumerable<Drawable> drawables, string layerID)
        {
            Edited = true;
            Capture();

            if (Draft == null || !Draft.Zones.Values.Any(layers => layers.Any(l => l.ID == layerID)))
                return;

            foreach (var drawable in drawables)
                RitsuInterfaceLayouts.SetLayer(drawable, layerID);

            Capture();
            Show(Draft);
        }
    }
}
