// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;

namespace osu.Game.Overlays.Settings
{
    /// <summary>
    /// Short related actions side by side. A search filters each button on its own.
    /// </summary>
    public partial class SettingsButtonRow : FillFlowContainer
    {
        private const float gap = 2;

        public SettingsButtonRow(params SettingsButtonV2[] buttons)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Direction = FillDirection.Horizontal;
            Padding = new MarginPadding { Left = SettingsPanel.CONTENT_PADDING.Left - gap, Right = SettingsPanel.CONTENT_PADDING.Right - gap };

            foreach (var button in buttons)
            {
                button.Width = 1f / buttons.Length;
                button.Padding = new MarginPadding { Horizontal = gap };
                Add(button);
            }
        }
    }
}
