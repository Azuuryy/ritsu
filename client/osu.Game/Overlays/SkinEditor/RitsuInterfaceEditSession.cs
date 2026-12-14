// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Primitives;
using osu.Game.Configuration;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Overlays.SkinEditor
{
    /// <summary>
    /// Ritsu: the interface version being edited in the skin editor, for the zones of the current screen.
    /// Edits go into <see cref="Draft"/>, which is shown in place of the active version and saved to the interface store, never to the skin.
    /// </summary>
    public class RitsuInterfaceEditSession
    {
        private readonly RitsuInterfaceLayouts layouts;
        private readonly Func<IEnumerable<SkinnableContainer>> targets;
        private string? currentLayer;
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

        private bool isGameplay => Store.Screen == RitsuInterfaceScreen.Gameplay;

        internal RitsuInterfaceZone? ZoneFor(SkinnableContainer container)
            => RitsuInterfaceZones.Of(container.Lookup) is RitsuInterfaceZone zone && RitsuInterfaceZones.ScreenOf(zone) == Store.Screen ? zone : null;

        private IEnumerable<(SkinnableContainer container, RitsuInterfaceZone zone)> zones()
        {
            foreach (var container in targets())
            {
                if (ZoneFor(container) is RitsuInterfaceZone zone)
                    yield return (container, zone);
            }
        }

        /// <summary>Read-only component lists for the zones, in front-to-back drawing order.</summary>
        public IEnumerable<(osu.Framework.Bindables.IBindableList<ISerialisableDrawable> Components, bool FollowsPlayfield)> ShownComponents()
            => zones().OrderByDescending(z => Array.IndexOf(drawing_order, z.zone))
                      .Select(z => (z.container.Components, z.zone == RitsuInterfaceZone.Playfield));

        /// <summary>Shows <paramref name="draft"/> in the zones, rebuilding them.</summary>
        public void Show(RitsuInterfaceVersion? draft)
        {
            Draft = draft;
            Comparing = false;
            ReloadPending = true;
            watchZones();

            layouts.Draft = draft;
            DraftChanged?.Invoke();
        }

        /// <summary>
        /// Follows the zones the targets give now, after the preview they belong to was replaced.
        /// Zones that were built after a pending change already show it.
        /// </summary>
        public void Attach()
        {
            var current = zones().Select(z => z.container).ToHashSet();

            foreach (var old in watched.Where(c => !current.Contains(c)).ToArray())
            {
                old.OnComponentsLoaded -= onComponentsLoaded;
                watched.Remove(old);
            }

            // Only zones not followed before were built after the pending change; followed ones report their own rebuild.
            bool replaced = current.Any(c => !watched.Contains(c));

            watchZones();

            if (replaced)
                onComponentsLoaded(null!);
        }

        private void watchZones()
        {
            foreach (var (container, _) in zones())
            {
                if (watched.Add(container))
                    container.OnComponentsLoaded += onComponentsLoaded;
            }
        }

        private void onComponentsLoaded(Drawable _)
        {
            if (!ReloadPending || !zones().All(z => z.container.ComponentsLoaded))
                return;

            ReloadPending = false;
            Reloaded?.Invoke();
        }

        /// <summary>Whether the zones show the screen without any version, for comparison. Nothing is captured meanwhile.</summary>
        public bool Comparing { get; private set; }

        /// <summary>Shows the screen without any version while <paramref name="comparing"/>, then the draft again.</summary>
        public void SetComparing(bool comparing)
        {
            if (Comparing == comparing)
                return;

            if (comparing)
                Capture();

            Comparing = comparing;
            ReloadPending = true;
            watchZones();
            // An empty version leaves every zone to the skin.
            layouts.Draft = comparing ? new RitsuInterfaceVersion() : Draft;
        }

        /// <summary>Stops showing the draft: the active version (or the skin) shows again.</summary>
        public void End()
        {
            foreach (var container in watched)
                container.OnComponentsLoaded -= onComponentsLoaded;
            watched.Clear();

            // Another session may already show its own draft: only take back this one's (or its comparison).
            if (Comparing || (Draft != null && ReferenceEquals(layouts.Draft, Draft)))
                layouts.Draft = null;

            Comparing = false;
        }

        /// <summary>The layer new elements go to: the one chosen, else the front one.</summary>
        public string? CurrentLayer
        {
            get
            {
                if (Draft == null || Draft.Layers.Count == 0)
                    return null;

                if (currentLayer != null && Draft.Layers.Any(l => l.ID == currentLayer))
                    return currentLayer;

                return Draft.Layers[^1].ID;
            }
        }

        public void SetCurrentLayer(string layerID)
        {
            currentLayer = layerID;
            DraftChanged?.Invoke();
        }

        /// <summary>
        /// Writes what the zones show into <see cref="Draft"/>, each element into its layer, noting whether it follows the playfield.
        /// Hidden layers and elements this build cannot read are kept as they are. Does nothing while the zones are rebuilding.
        /// </summary>
        public void Capture()
        {
            // A zone still loading shows nothing yet, and while a skin change rebuilds the screen the editor may see no zone at all:
            // capturing then would empty the draft.
            var shown = zones().ToArray();
            if (ReloadPending || Comparing || capturing || shown.Length == 0 || !shown.All(z => z.container.ComponentsLoaded))
                return;

            capturing = true;

            try
            {
                capture();
            }
            finally
            {
                capturing = false;
            }
        }

        // Set while capturing: a change raised by the capture itself must not start a second one over a half-written draft.
        private bool capturing;

        private void capture()
        {
            var loaded = zones().Where(z => z.container.ComponentsLoaded).ToList();
            if (loaded.Count == 0)
                return;

            Draft ??= new RitsuInterfaceVersion { Name = nextName() };
            if (Store.Screen == RitsuInterfaceScreen.SongSelect)
                Draft.StartingPoint ??= Store.Sets.Active.PlayMenuStart;

            if (Store.Screen == RitsuInterfaceScreen.Results)
                Draft.StartingPoint ??= Store.Sets.Active.Results == ResultsScreenStyle.Legacy ? RitsuComponentVersion.Stable : RitsuComponentVersion.Lazer;

            if (Draft.Layers.Count == 0)
                Draft.Layers.Add(new RitsuInterfaceLayer { Name = RitsuInterfaceVersion.FIRST_LAYER_NAME });

            var layers = Draft.Layers;
            var visible = layers.Where(l => !l.Hidden).ToDictionary(l => l.ID);
            var fallback = CurrentLayer is string current && visible.TryGetValue(current, out var chosen)
                ? chosen
                : layers.LastOrDefault(l => !l.Hidden) ?? layers[^1];

            bool screenCaptured = loaded.Any(z => z.zone != RitsuInterfaceZone.Playfield);
            bool playfieldCaptured = loaded.Any(z => z.zone == RitsuInterfaceZone.Playfield);

            // Only what a loaded container shows is replaced; the rest stays as stored.
            foreach (var layer in visible.Values)
                layer.Elements.RemoveAll(e => (e.FollowsPlayfield ? playfieldCaptured : screenCaptured) && RitsuInterfaceLayer.Read(e) != null);

            var captured = new ConditionalWeakTable<Drawable, RitsuInterfaceElement>();

            // Back to front, in drawing order.
            foreach (var (container, zone) in loaded.OrderBy(z => Array.IndexOf(drawing_order, z.zone)))
            {
                var drawables = container.Components.OfType<Drawable>()
                                         .Select((d, i) => (d, i))
                                         .OrderByDescending(x => x.d.Depth)
                                         .ThenBy(x => x.i)
                                         .Select(x => x.d);

                foreach (var drawable in drawables)
                {
                    // A drawable is written once, even if a list reports it twice while it changes.
                    if (captured.TryGetValue(drawable, out _))
                        continue;

                    var layer = RitsuInterfaceLayouts.LayerOf(drawable) is string id && visible.TryGetValue(id, out var own) ? own : fallback;
                    layer.Add(drawable.CreateSerialisedInfo(), zone == RitsuInterfaceZone.Playfield);
                    captured.Add(drawable, layer.Elements[^1]);
                    RitsuInterfaceLayouts.SetLayer(drawable, layer.ID);
                }
            }

            elementOf = captured;

            // Once edited, a first draft (no version was shown) becomes the shown one without rebuilding the zones, which already show it,
            // so a later rebuild (a retouch, another map) shows it rather than the skin.
            if (Edited && layouts.Draft == null)
                layouts.Adopt(Draft);

            // What the skin showed in a captured zone is now held by the draft.
            if (isGameplay)
            {
                if (screenCaptured)
                    Draft.TakeOverFromSkin(false);
                if (playfieldCaptured)
                    Draft.TakeOverFromSkin(true);
            }
        }

        private static readonly RitsuInterfaceZone[] drawing_order = { RitsuInterfaceZone.Playfield, RitsuInterfaceZone.SharedHud, RitsuInterfaceZone.RulesetHud, RitsuInterfaceZone.SongSelect, RitsuInterfaceZone.Results };

        /// <summary>The stored element of each drawable, from the last capture.</summary>
        private ConditionalWeakTable<Drawable, RitsuInterfaceElement> elementOf = new ConditionalWeakTable<Drawable, RitsuInterfaceElement>();

        private RitsuInterfaceLayer? layerHolding(RitsuInterfaceElement element) => Draft?.Layers.FirstOrDefault(l => l.Elements.Contains(element));

        private string nextName()
        {
            var names = Store.Versions.Select(v => v.Name).ToHashSet();
            string defaultName = Store.Screen switch
            {
                RitsuInterfaceScreen.SongSelect => "Song Select",
                RitsuInterfaceScreen.Results => "Results",
                _ => "Gameplay",
            };

            if (!isGameplay && !names.Contains(defaultName))
                return defaultName;

            for (int i = 1;; i++)
            {
                string name = $"{defaultName} {i}";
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

            Store.ActiveID = Draft.ID = Store.Save(Clone(Draft));
            Edited = false;
            return Draft;
        }

        /// <summary>Empties the draft, so the skin's layout or the default shows. Saved only by <see cref="SaveToStore"/>.</summary>
        public void RevertToDefault()
        {
            if (Draft == null)
                return;

            Draft.Layers.Clear();
            Edited = true;
            Show(Draft);
        }

        private List<RitsuInterfaceLayer>? layers()
        {
            Edited = true;
            Capture();
            return Draft?.Layers;
        }

        /// <summary>Adds a layer above the current one and makes it current.</summary>
        public RitsuInterfaceLayer? AddLayer()
        {
            if (layers() is not List<RitsuInterfaceLayer> list)
                return null;

            int index = list.FindIndex(l => l.ID == CurrentLayer);
            int number = list.Count + 1;
            while (list.Any(l => l.Name == $"Layer {number}"))
                number++;

            var layer = new RitsuInterfaceLayer { Name = $"Layer {number}" };
            list.Insert(index < 0 ? list.Count : index + 1, layer);
            currentLayer = layer.ID;
            Show(Draft);
            return layer;
        }

        public void RenameLayer(string layerID, string name)
        {
            if (layers()?.Find(l => l.ID == layerID) is not RitsuInterfaceLayer layer || string.IsNullOrWhiteSpace(name))
                return;

            layer.Name = name.Trim();
            DraftChanged?.Invoke();
        }

        /// <summary>Deletes a layer; its elements go to the layer below it (above it for the bottom layer). The last layer stays.</summary>
        public bool DeleteLayer(string layerID)
        {
            if (layers() is not List<RitsuInterfaceLayer> list || list.Count < 2)
                return false;

            int index = list.FindIndex(l => l.ID == layerID);
            if (index < 0)
                return false;

            var deleted = list[index];
            var receiver = list[index == 0 ? 1 : index - 1];

            if (index == 0)
                receiver.Elements.InsertRange(0, deleted.Elements);
            else
                receiver.Elements.AddRange(deleted.Elements);

            list.RemoveAt(index);
            Show(Draft);
            return true;
        }

        /// <summary>Moves a layer; index 0 is the back.</summary>
        public void MoveLayer(int from, int to)
        {
            if (layers() is not List<RitsuInterfaceLayer> list || from == to || from < 0 || from >= list.Count || to < 0 || to >= list.Count)
                return;

            var layer = list[from];
            list.RemoveAt(from);
            list.Insert(to, layer);
            Show(Draft);
        }

        public void SetHidden(string layerID, bool hidden)
        {
            if (layers()?.Find(l => l.ID == layerID) is not RitsuInterfaceLayer layer || layer.Hidden == hidden)
                return;

            layer.Hidden = hidden;
            Show(Draft);
        }

        public void SetLocked(string layerID, bool locked)
        {
            if (layers()?.Find(l => l.ID == layerID) is not RitsuInterfaceLayer layer || layer.Locked == locked)
                return;

            layer.Locked = locked;
            DraftChanged?.Invoke();
        }

        /// <summary>Whether <paramref name="drawable"/> belongs to a locked layer.</summary>
        /// <summary>Whether the layer new elements go to is locked: nothing may be added to it.</summary>
        public bool CurrentLayerLocked => CurrentLayer is string id && Draft?.Layers.Any(l => l.ID == id && l.Locked) == true;

        public bool IsLocked(Drawable drawable)
        {
            if (Draft == null || RitsuInterfaceLayouts.LayerOf(drawable) is not string id)
                return false;

            return Draft.Layers.Any(l => l.ID == id && l.Locked);
        }

        /// <summary>Moves elements to another layer.</summary>
        public void MoveToLayer(IEnumerable<Drawable> drawables, string layerID)
        {
            Edited = true;
            Capture();

            if (Draft == null || Draft.Layers.All(l => l.ID != layerID))
                return;

            foreach (var drawable in drawables)
                RitsuInterfaceLayouts.SetLayer(drawable, layerID);

            Capture();
            Show(Draft);
        }

        /// <summary>Whether <paramref name="drawable"/> is drawn inside the playfield.</summary>
        public bool FollowsPlayfield(Drawable drawable) => isGameplay && containerOf(drawable)?.zone == RitsuInterfaceZone.Playfield;

        private (SkinnableContainer container, RitsuInterfaceZone zone)? containerOf(Drawable drawable)
        {
            foreach (var z in zones())
            {
                if (z.container.Components.Contains((ISerialisableDrawable)drawable))
                    return z;
            }

            return null;
        }

        /// <summary>
        /// Moves elements between the screen and the playfield. Each keeps its anchor and the screen point of its centre; its size follows
        /// the container it moves to.
        /// </summary>
        public void SetFollowsPlayfield(IEnumerable<Drawable> drawables, bool follows)
        {
            if (!isGameplay)
                return;

            var moving = drawables.Where(d => containerOf(d) is { } z && (z.zone == RitsuInterfaceZone.Playfield) != follows).ToList();
            if (moving.Count == 0)
                return;

            var target = zones().FirstOrDefault(z => follows ? z.zone == RitsuInterfaceZone.Playfield : z.zone == RitsuInterfaceZone.RulesetHud).container;
            if (target == null)
                return;

            Edited = true;
            Capture();

            foreach (var drawable in moving)
            {
                if (!elementOf.TryGetValue(drawable, out var element) || RitsuInterfaceLayer.Read(element) is not SerialisedDrawableInfo info)
                    continue;

                // The element's centre keeps its place on screen. Its own scale and rotation are kept, so the centre sits at the same
                // offset from its origin in either container; the container's own rotation and scale then apply around it.
                Vector2 centre = drawable.ScreenSpaceDrawQuad.Centre;
                Vector2 originToCentre = drawable.ToParentSpace(drawable.DrawSize / 2) - drawable.ToParentSpace(drawable.OriginPosition);
                Vector2 anchor = info.Anchor.PositionOnQuad(new Quad(0, 0, target.ChildSize.X, target.ChildSize.Y));
                info.Position = target.ToLocalSpace(centre) - originToCentre - anchor;

                element.FollowsPlayfield = follows;
                element.Info = JObject.FromObject(info, RitsuInterfaceLayer.Serializer);
            }

            Show(Draft);
        }

        /// <summary>
        /// Moves <paramref name="moved"/> to <paramref name="target"/>'s place, as in a list drawn front first: moving back in its
        /// own layer puts it just behind the target, anything else just in front of it, in the target's layer.
        /// </summary>
        public void MoveElement(Drawable moved, Drawable target)
        {
            if (moved == target || IsLocked(moved) || IsLocked(target) || RitsuInterfaceLayouts.LayerOf(target) is not string targetLayer)
                return;

            Edited = true;
            Capture();

            if (Draft == null || !elementOf.TryGetValue(moved, out var element) || !elementOf.TryGetValue(target, out var targetElement)
                || layerHolding(element) is not RitsuInterfaceLayer from || layerHolding(targetElement) is not RitsuInterfaceLayer)
                return;

            bool backwards = from.ID == targetLayer && from.Elements.IndexOf(element) > from.Elements.IndexOf(targetElement);

            if (from.ID != targetLayer)
            {
                RitsuInterfaceLayouts.SetLayer(moved, targetLayer);
                Capture();

                if (!elementOf.TryGetValue(moved, out element) || !elementOf.TryGetValue(target, out targetElement))
                    return;
            }

            if (layerHolding(targetElement) is not RitsuInterfaceLayer to)
                return;

            to.Elements.Remove(element);
            int index = to.Elements.IndexOf(targetElement);
            to.Elements.Insert(backwards ? index : index + 1, element);

            Show(Draft);
        }

        /// <summary>Draws elements last in their layer.</summary>
        public void BringToFront(IEnumerable<Drawable> drawables) => reorder(drawables, toFront: true);

        /// <summary>Draws elements first in their layer.</summary>
        public void SendToBack(IEnumerable<Drawable> drawables) => reorder(drawables, toFront: false);

        private void reorder(IEnumerable<Drawable> drawables, bool toFront)
        {
            var list = drawables.ToList();
            if (list.Count == 0)
                return;

            Edited = true;
            Capture();

            var elements = list.Select(d => elementOf.TryGetValue(d, out var e) ? e : null).OfType<RitsuInterfaceElement>().ToList();

            foreach (var group in elements.GroupBy(layerHolding))
            {
                if (group.Key is not RitsuInterfaceLayer layer)
                    continue;

                // In their order in the layer, whatever order they were selected in, as the skin editor does.
                var moved = group.OrderBy(layer.Elements.IndexOf).ToList();
                layer.Elements.RemoveAll(moved.Contains);

                if (toFront)
                    layer.Elements.AddRange(moved);
                else
                    layer.Elements.InsertRange(0, moved);
            }

            Show(Draft);
        }
    }
}
