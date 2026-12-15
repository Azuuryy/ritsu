// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Game.Graphics;
using osu.Game.Overlays.RitsuRanked;

namespace osu.Game.Overlays.Toolbar
{
    /// <summary>
    /// Opens Ritsu's private ranking. Shown only when a Ranked server is configured.
    /// </summary>
    public partial class ToolbarRitsuRankedButton : ToolbarOverlayToggleButton
    {
        protected override Anchor TooltipAnchor => Anchor.TopRight;

        [BackgroundDependencyLoader(true)]
        private void load(RitsuRankedOverlay? ranked, OsuGame? game)
        {
            if (ranked != null)
            {
                StateContainer = ranked;
                return;
            }

            // The top bar can load before the board has been cached.
            SetIcon(OsuIcon.Ranking);
            TooltipMain = "ranked";
            TooltipSub = "Ritsu's private ranking";
            game?.WhenRitsuRankedReady(overlay => StateContainer = overlay);
        }
    }
}
