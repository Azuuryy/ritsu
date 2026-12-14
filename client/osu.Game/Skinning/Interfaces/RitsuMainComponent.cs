// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Configuration;
using osu.Game.Overlays.Settings;
using osuTK;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>
    /// Ritsu: the frame of one of a screen's own components in an interface (Interface Workshop, part 1a). It draws nothing itself: it
    /// outlines the component, chooses its version, and moves and scales it to its own place. Outside a screen that has the component,
    /// it does nothing.
    /// </summary>
    public partial class RitsuMainComponent : CompositeDrawable, ISerialisableDrawable
    {
        [SettingSource("Component", HideInSettings = true)]
        public Bindable<string> ComponentID { get; } = new Bindable<string>(string.Empty);

        [SettingSource("Version", HideInSettings = true)]
        public Bindable<RitsuComponentVersion> Version { get; } = new Bindable<RitsuComponentVersion>();

        [SettingSource("Follows default", HideInSettings = true)]
        public Bindable<bool?> FollowsDefault
        {
            get
            {
                if (followsDefault.Value == true && (UsesFixedAnchor || Anchor != Anchor.TopLeft || Origin != Anchor.TopLeft
                    || placed is Vector2 last && Position != last))
                    followsDefault.Value = false;

                return followsDefault;
            }
        }

        /// <summary>Part 1b: how opaque the component is drawn. At 0 it is not seen but keeps working.</summary>
        [SettingSource("Opacity", "How opaque the component is drawn. At 0% it is not seen but still works.", SettingControlType = typeof(SettingsPercentageSlider<float>))]
        public BindableFloat Opacity { get; } = new BindableFloat(1)
        {
            MinValue = 0,
            MaxValue = 1,
            Precision = 0.05f,
        };

        /// <summary>Part 1b: a colour multiplied over the whole component. White leaves it as it is.</summary>
        [SettingSource("Tint", "A colour multiplied over the whole component. White leaves it as it is.")]
        public BindableColour4 Tint { get; } = new BindableColour4(Colour4.White);

        public bool UsesFixedAnchor { get; set; }

        public bool IsEditable => true;

        [Resolved(CanBeNull = true)]
        private IRitsuMainComponentHost? host { get; set; }

        private RitsuMainComponentSlot? slot;

        // Ritsu: null keeps the size-based placement of older interface files.
        private readonly Bindable<bool?> followsDefault = new Bindable<bool?>();
        private Vector2? placed;

        public static RitsuMainComponent For(string id, RitsuComponentVersion version)
        {
            var frame = new RitsuMainComponent();
            frame.ComponentID.Value = id;
            frame.Version.Value = version;
            frame.followsDefault.Value = true;
            return frame;
        }

        internal static string? StoredComponentID(SerialisedDrawableInfo info)
            => info.Type == typeof(RitsuMainComponent) && info.Settings.TryGetValue("component_id", out var value) ? value?.ToString() : null;

        internal void ResetToDefaultPlace()
        {
            UsesFixedAnchor = false;
            Anchor = Anchor.TopLeft;
            Origin = Anchor.TopLeft;
            followsDefault.Value = true;
            placed = null;
            updatePlacement();
        }

        public string DisplayName => RitsuResultsBlocks.All.Contains(ComponentID.Value)
            ? RitsuResultsBlocks.NameOf(ComponentID.Value)
            : RitsuSongSelectComponents.NameOf(ComponentID.Value);

        /// <summary>The slot this frame drives, once loaded on a screen that has its component, while it drives it.</summary>
        public RitsuMainComponentSlot? Slot => slot?.Driver == this ? slot : null;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            claim();
            Version.BindValueChanged(v =>
            {
                if (Slot is RitsuMainComponentSlot driven)
                    driven.Version.Value = driven.Offered(v.NewValue);
            });
        }

        /// <summary>
        /// Takes the slot when the screen lends it. The game's footer lends its slots only while Song Select leads and no overlay holds the
        /// footer, and takes them back otherwise (part 1b), so this is tried again until the frame drives its slot.
        /// </summary>
        private void claim()
        {
            if (Slot != null || host?.SlotFor(ComponentID.Value) is not RitsuMainComponentSlot found || !found.Claim(this))
                return;

            // The first claim decides how an older file is placed.
            if (slot == null)
                followsDefault.Value ??= Size == Vector2.Zero;

            slot = found;
            found.Version.Value = found.Offered(Version.Value);
        }

        protected override void Update()
        {
            base.Update();

            claim();
            updatePlacement();
        }

        private void updatePlacement()
        {
            if (Slot is not RitsuMainComponentSlot driven || driven.Photographing || Parent == null)
                return;

            var bounds = driven.DefaultScreenBounds;
            Size = Parent.ToLocalSpace(bounds.BottomRight) - Parent.ToLocalSpace(bounds.TopLeft);

            if (FollowsDefault.Value == true)
                Position = (placed = Parent.ToLocalSpace(bounds.TopLeft)).Value;

            driven.Drive(ScreenSpaceDrawQuad.AABBFloat.TopLeft - bounds.TopLeft, Scale);
            driven.Style(Opacity.Value, Tint.Value);
        }
    }

    /// <summary>Ritsu: what the editors call an element: a screen's component or a copied piece by its own name, anything else by its type.</summary>
    internal static class RitsuElementNames
    {
        public static string Of(object element) => element switch
        {
            RitsuMainComponent frame => frame.DisplayName,
            RitsuSkinPiece piece => piece.DisplayName,
            _ => element.GetType().Name,
        };
    }

    /// <summary>Ritsu: keeps a hidden layer's component out of the screen and its frame out of the editor.</summary>
    internal partial class RitsuHiddenMainComponent : Component
    {
        private readonly string componentID;

        [Resolved(CanBeNull = true)]
        private IRitsuMainComponentHost? host { get; set; }

        private RitsuMainComponentSlot? slot;

        public RitsuHiddenMainComponent(string componentID)
        {
            this.componentID = componentID;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            claim();
            hideParts();
        }

        protected override void Update()
        {
            base.Update();
            claim();
            hideParts();
        }

        // Like a frame, it takes its slot again whenever the screen lends it (the game's footer lends its slots only while Song Select leads).
        private void claim()
        {
            if (slot?.Driver == this)
                return;

            if (host?.SlotFor(componentID) is RitsuMainComponentSlot found && found.Claim(this))
                slot = found;
        }

        private void hideParts()
        {
            // A slot taken back (an overlay holds the footer, another screen leads) is no longer this one's to hide.
            if (slot == null || slot.Driver != this || slot.Photographing)
                return;

            foreach (var version in slot.Versions)
            {
                if (slot.PartOf(version) is { IsPresent: true } part)
                    part.Hide();
            }
        }
    }
}
