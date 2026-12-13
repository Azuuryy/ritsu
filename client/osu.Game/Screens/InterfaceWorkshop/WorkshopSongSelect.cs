// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Input.Bindings;
using osu.Game.Overlays.Toolbar;
using osu.Game.Screens.Select;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: Song Select as the Interface Workshop shows it (part 1a). It reads the installed beatmaps and shows them; it never starts a
    /// play, opens another screen, deletes, edits, downloads or changes data, and leaves the game's window alone.
    /// </summary>
    public partial class WorkshopSongSelect : SoloSongSelect
    {
        protected override bool LocksScreenAspect => false;

        private readonly Toolbar topBar;

        // Ritsu: the preview's own top bar, never the game's (Interface Workshop, part 2b).
        protected override Toolbar? TopBarOwner => topBar;

        protected override bool ShowsHints => false;

        // Ritsu: nothing done on the preview is kept, and no screen is opened from it (part 2b).
        protected internal override bool WritesData => false;

        public override void ManageCollections()
        {
        }

        // The game's music stays as the player left it: the preview neither resumes, loops nor adjusts it.
        public override bool? ApplyModTrackAdjustments => null;

        /// <param name="topBar">The preview's own top bar, which this screen lends its slots to.</param>
        public WorkshopSongSelect(Toolbar topBar)
        {
            this.topBar = topBar;
            ControlGlobalMusic = false;
        }

        protected override void OnStart()
        {
        }

        public override bool OnPressed(KeyBindingPressEvent<GlobalAction> e) => false;
    }
}
