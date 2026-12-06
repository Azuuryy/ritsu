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

        public bool UsesFixedAnchor { get; set; }

        public bool IsEditable => true;

        [Resolved(CanBeNull = true)]
        private IRitsuMainComponentHost? host { get; set; }

        private RitsuMainComponentSlot? slot;

        // A frame never sized yet (new, or saved before it reached its screen) sits on its component, where the screen puts it (which moves
        // while the screen animates), until something else moves the frame.
        private bool followsDefault;
        private Vector2? placed;

        public static RitsuMainComponent For(string id, RitsuComponentVersion version)
        {
            var frame = new RitsuMainComponent();
            frame.ComponentID.Value = id;
            frame.Version.Value = version;
            return frame;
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
            followsDefault = Size == Vector2.Zero;
            Version.BindValueChanged(v => found.Version.Value = found.Offered(v.NewValue), true);
        }

        protected override void Update()
        {
            base.Update();

            if (slot == null || Parent == null)
                return;

            var bounds = slot.DefaultScreenBounds;
            Size = Parent.ToLocalSpace(bounds.BottomRight) - Parent.ToLocalSpace(bounds.TopLeft);

            if (followsDefault && placed is Vector2 last && Position != last)
                followsDefault = false;

            if (followsDefault)
            {
                Anchor = Anchor.TopLeft;
                Origin = Anchor.TopLeft;
                Position = (placed = Parent.ToLocalSpace(bounds.TopLeft)).Value;
            }

            slot.Drive(ScreenSpaceDrawQuad.AABBFloat.TopLeft - bounds.TopLeft, Scale);
        }
    }
}
