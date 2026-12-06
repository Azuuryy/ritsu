// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;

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

        public void Invalidate() => revision.Value++;

        /// <summary>The ID of the interface layer an element was built from, if any.</summary>
        public static string? LayerOf(Drawable drawable) => layer_of.TryGetValue(drawable, out string? id) ? id : null;

        public static void SetLayer(Drawable drawable, string layerID) => layer_of.AddOrUpdate(drawable, layerID);

        /// <summary>The layout for <paramref name="lookup"/>, or null to leave it to the skin.</summary>
        public Container? CreateLayout(GlobalSkinnableContainerLookup lookup, ISkinSource skin)
        {
            if (RitsuInterfaceZones.For(lookup) is not RitsuInterfaceZone zone)
                return null;

            if (Shown is not RitsuInterfaceVersion version || !version.Zones.TryGetValue(zone, out var layers))
                return null;

            if (skinOverride.Value && skin.GetDrawableComponent(new UserSkinComponentLookup(lookup)) != null)
                return null;

            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                ChildrenEnumerable = build(layers),
            };
        }

        private static IEnumerable<Drawable> build(List<RitsuInterfaceLayer> layers)
        {
            // The first layer is drawn at the back.
            float depth = 0;

            foreach (var layer in layers)
            {
                if (layer.Hidden)
                    continue;

                foreach (var info in layer.Readable())
                {
                    var drawable = info.CreateInstance();
                    drawable.Depth = depth--;
                    SetLayer(drawable, layer.ID);
                    yield return drawable;
                }
            }
        }
    }
}
