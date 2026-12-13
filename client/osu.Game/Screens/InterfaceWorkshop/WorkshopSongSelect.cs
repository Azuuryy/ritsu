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

        // The preview never borrows the game's top bar.
        protected override Toolbar? TopBarOwner => null;

        protected override bool ShowsHints => false;

        // The game's music stays as the player left it: the preview neither resumes, loops nor adjusts it.
        public override bool? ApplyModTrackAdjustments => null;

        public WorkshopSongSelect()
        {
            ControlGlobalMusic = false;
        }

        protected override void OnStart()
        {
        }

        public override bool OnPressed(KeyBindingPressEvent<GlobalAction> e) => false;
    }
}
