// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Rulesets;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>
    /// Ritsu: answers gameplay containers from the active interface version before the skin does (Skin Workshop interfaces, part 1).
    /// With "Skin interfaces override the current interface" on, a zone the skin lays out itself keeps the skin's layout.
    /// </summary>
    public class RitsuInterfaceLayouts
    {
        private static readonly ConditionalWeakTable<Drawable, string> layer_of = new ConditionalWeakTable<Drawable, string>();

        public readonly RitsuInterfaceStore Store;

        private readonly IBindable<bool> skinOverride;
        private readonly BindableInt revision = new BindableInt();
        private RitsuInterfaceVersion? draft;

        /// <summary>Bumped whenever the layouts it gives may have changed: the active version, its content, the draft or the setting.</summary>
        public IBindable<int> Revision => revision;

        public RitsuInterfaceLayouts(RitsuInterfaceStore store, IBindable<bool> skinOverride)
        {
            Store = store;
            this.skinOverride = skinOverride.GetBoundCopy();
            this.skinOverride.BindValueChanged(_ => Invalidate());
            store.Changed += Invalidate;
        }

        /// <summary>A version being edited, shown in place of the active one while set.</summary>
        public RitsuInterfaceVersion? Draft
        {
            get => draft;
            set
            {
                draft = value;
                Invalidate();
            }
        }

        public RitsuInterfaceVersion? Shown => draft ?? Store.Active;

        /// <summary>Makes <paramref name="value"/> the draft without rebuilding anything: for a draft that holds exactly what is already shown.</summary>
        public void Adopt(RitsuInterfaceVersion value) => draft = value;

        public void Invalidate() => revision.Value++;

        /// <summary>The ID of the interface layer an element was built from, if any.</summary>
        public static string? LayerOf(Drawable drawable) => layer_of.TryGetValue(drawable, out string? id) ? id : null;

        public static void SetLayer(Drawable drawable, string layerID) => layer_of.AddOrUpdate(drawable, layerID);

        /// <summary>
        /// The layout for <paramref name="lookup"/>, or null to leave it to the skin. Elements that follow the screen all go to the osu!standard
        /// HUD, so the layer order holds between them; the shared HUD then shows nothing, and other rulesets keep the skin's HUD.
        /// </summary>
        /// <param name="playing">The ruleset of the run the container belongs to, if known.</param>
        public Container? CreateLayout(GlobalSkinnableContainerLookup lookup, ISkinSource skin, RulesetInfo? playing)
        {
            if (RitsuInterfaceZones.Of(lookup) is not RitsuInterfaceZone zone || RitsuInterfaceZones.ScreenOf(zone) != Store.Screen)
                return null;

            // Ritsu: Song Select lays out its container from its own versions; the skin override does not apply to it yet (Interface Workshop, part 1a).
            if (zone is RitsuInterfaceZone.SongSelect or RitsuInterfaceZone.Results)
            {
                if (Shown is not { Layers.Count: > 0 } shown)
                    return null;

                if (zone == RitsuInterfaceZone.Results)
                {
                    if (!shown.HasValidStructure || shown.StartingPoint is not RitsuComponentVersion start
                        || draft == null && start != RitsuResultsBlocks.StartingPointFor(Store.Sets.Active.Results))
                        return null;

                    return new Container { RelativeSizeAxes = Axes.Both, ChildrenEnumerable = build(shown.Layers, false, isResultsFrame) };
                }

                return new Container { RelativeSizeAxes = Axes.Both, ChildrenEnumerable = Build(shown.Layers, false) };
            }

            // The shared HUD also shows in other rulesets, which keep the skin's HUD.
            if (zone == RitsuInterfaceZone.SharedHud && playing?.ShortName != RitsuInterfaceZones.OSU_RULESET)
                return null;

            // A version emptied by Revert to Default leaves the screen to the skin.
            if (Shown is not RitsuInterfaceVersion version || version.Layers.Count == 0)
                return null;

            bool playfield = zone == RitsuInterfaceZone.Playfield;
            bool screenFromSkin = version.ScreenFromSkin || (version.LegacyScreenZone is { } legacyZone && legacyZone != zone);

            if (playfield ? version.PlayfieldFromSkin : screenFromSkin)
                return null;

            if (skinOverride.Value && skinLaysOut(zone, skin))
                return null;

            bool emptySharedHud = zone == RitsuInterfaceZone.SharedHud && version.LegacyScreenZone == null;
            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                ChildrenEnumerable = emptySharedHud ? Enumerable.Empty<Drawable>() : Build(version.Layers, playfield),
            };
        }

        /// <summary>Whether the skin lays out this zone itself. Both HUD containers count as one zone.</summary>
        private static bool skinLaysOut(RitsuInterfaceZone zone, ISkinSource skin)
        {
            if (zone == RitsuInterfaceZone.Playfield)
                return hasLayout(skin, GlobalSkinnableContainers.Playfield, osuRuleset());

            return hasLayout(skin, GlobalSkinnableContainers.MainHUDComponents, null)
                   || hasLayout(skin, GlobalSkinnableContainers.MainHUDComponents, osuRuleset());
        }

        private static bool hasLayout(ISkinSource skin, GlobalSkinnableContainers target, RulesetInfo? ruleset)
            => skin.GetDrawableComponent(new UserSkinComponentLookup(new GlobalSkinnableContainerLookup(target, ruleset))) != null;

        private static RulesetInfo osuRuleset() => new RulesetInfo { ShortName = RitsuInterfaceZones.OSU_RULESET, OnlineID = 0 };

        /// <summary>The drawables of the visible layers' elements that follow (or not) the playfield. A screen's own component is built once.</summary>
        public static IEnumerable<Drawable> Build(List<RitsuInterfaceLayer> layers, bool playfield) => build(layers, playfield, null);

        // A block shows the first version it has when its frame asks for another, so only what is no block is left out.
        private static bool isResultsFrame(SerialisedDrawableInfo info) =>
            info.Settings != null
            && RitsuMainComponent.StoredComponentID(info) is string id
            && RitsuResultsBlocks.All.Contains(id)
            && float.IsFinite(info.Position.X) && float.IsFinite(info.Position.Y)
            && float.IsFinite(info.Scale.X) && float.IsFinite(info.Scale.Y)
            && float.IsFinite(info.Rotation);

        private static IEnumerable<Drawable> build(List<RitsuInterfaceLayer> layers, bool playfield, Func<SerialisedDrawableInfo, bool>? include)
        {
            // The first layer is drawn at the back.
            float depth = 0;
            var mainComponents = new HashSet<string>();

            foreach (var layer in layers)
            {
                foreach (var (info, followsPlayfield) in layer.Readable())
                {
                    if (followsPlayfield != playfield || include?.Invoke(info) == false)
                        continue;

                    // Ritsu: the first frame owns the component, even when its layer is hidden (Interface Workshop, part 1a).
                    string? componentID = RitsuMainComponent.StoredComponentID(info);
                    if (componentID != null && !mainComponents.Add(componentID))
                        continue;

                    if (layer.Hidden)
                    {
                        if (componentID != null)
                            yield return new RitsuHiddenMainComponent(componentID);

                        continue;
                    }

                    var drawable = info.CreateInstance();
                    drawable.Depth = depth--;
                    SetLayer(drawable, layer.ID);
                    yield return drawable;
                }
            }
        }
    }
}
