// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Bindables;
using osu.Game.Configuration;

namespace osu.Game.Graphics.Backgrounds
{
    /// <summary>
    /// Ritsu: what the main menu background shows where the settings alone do not say, so that the interfaces can show the same.
    /// </summary>
    public class RitsuMenuBackground
    {
        /// <summary>The style the rotation shows.</summary>
        public readonly Bindable<RitsuBackgroundStyle> RotationStyle = new Bindable<RitsuBackgroundStyle>(RitsuBackgroundStyle.PaintedClouds);

        /// <summary>The bundled picture shown for a skin without a menu background.</summary>
        public readonly Bindable<string> Texture = new Bindable<string>(@"Menu/menu-background-1");
    }
}
