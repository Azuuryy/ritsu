// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.ComponentModel;

namespace osu.Game.Configuration
{
    /// <summary>
    /// Ritsu: the look of pop-up dialogs and other panels, from the approved pop-up mockup.
    /// </summary>
    public enum RitsuInterfaceStyle
    {
        /// <summary>The Ritsu menu background under a translucent tint.</summary>
        [Description("Ritsu background")]
        Background,

        /// <summary>A solid panel with waves along its bottom edge.</summary>
        [Description("Calm panel")]
        Calm,

        /// <summary>A blurred, tinted panel with a thin light border.</summary>
        [Description("Frosted glass")]
        Glass,
    }
}
