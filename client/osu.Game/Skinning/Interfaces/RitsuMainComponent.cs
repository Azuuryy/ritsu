// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Configuration;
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

        public string DisplayName => RitsuSongSelectComponents.NameOf(ComponentID.Value);

        /// <summary>The slot this frame drives, once loaded on a screen that has its component.</summary>
        public RitsuMainComponentSlot? Slot => slot;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            var found = host?.SlotFor(ComponentID.Value);

            if (found == null || !found.Claim(this))
                return;

            slot = found;
            followsDefault.Value ??= Size == Vector2.Zero;
            Version.BindValueChanged(v => found.Version.Value = found.Offered(v.NewValue), true);
        }

        protected override void Update()
        {
            base.Update();

            updatePlacement();
        }

        private void updatePlacement()
        {
            if (slot == null || Parent == null)
                return;

            var bounds = slot.DefaultScreenBounds;
            Size = Parent.ToLocalSpace(bounds.BottomRight) - Parent.ToLocalSpace(bounds.TopLeft);

            if (FollowsDefault.Value == true)
                Position = (placed = Parent.ToLocalSpace(bounds.TopLeft)).Value;

            slot.Drive(ScreenSpaceDrawQuad.AABBFloat.TopLeft - bounds.TopLeft, Scale);
        }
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

            var found = host?.SlotFor(componentID);
            if (found?.Claim(this) == true)
            {
                slot = found;
                hideParts();
            }
        }

        protected override void Update()
        {
            base.Update();
            hideParts();
        }

        private void hideParts()
        {
            if (slot == null)
                return;

            foreach (var version in slot.Versions)
            {
                if (slot.PartOf(version) is { IsPresent: true } part)
                    part.Hide();
            }
        }
    }
}
