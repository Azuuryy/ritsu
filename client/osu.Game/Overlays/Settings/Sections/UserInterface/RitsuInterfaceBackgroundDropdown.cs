// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Extensions;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.UserInterface
{
    /// <summary>
    /// Ritsu: the background of the interfaces: the menu's, or one style whatever the menu shows.
    /// </summary>
    public partial class RitsuInterfaceBackgroundDropdown : FormEnumDropdown<RitsuBackgroundStyle>
    {
        protected override LocalisableString GenerateItemText(RitsuBackgroundStyle item)
            => item == RitsuBackgroundStyle.Rotation ? "Same as the menu" : item.GetLocalisableDescription();
    }
}
