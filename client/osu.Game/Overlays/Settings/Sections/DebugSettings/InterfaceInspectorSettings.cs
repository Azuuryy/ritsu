// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Framework.Input.States;
using osu.Framework.Localisation;

namespace osu.Game.Overlays.Settings.Sections.DebugSettings
{
    /// <summary>
    /// Ritsu: opens the framework's draw visualiser, which is also toggled with Ctrl+F1.
    /// </summary>
    public partial class InterfaceInspectorSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Interface inspector";

        [BackgroundDependencyLoader]
        private void load(OsuGameBase game)
        {
            Add(new SettingsButtonV2
            {
                Text = @"Open interface inspector (Ctrl+F1)",
                Keywords = new[] { "draw visualiser", "inspector", "drawables", "hierarchy", "bounds", "hidden" },
                Action = () => game.OnPressed(new KeyBindingPressEvent<FrameworkAction>(new InputState(), FrameworkAction.ToggleDrawVisualiser)),
            });
            Add(new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = SettingsPanel.CONTENT_PADDING,
                Child = new SettingsNote
                {
                    RelativeSizeAxes = Axes.X,
                    Margin = new MarginPadding { Top = -SettingsSection.ITEM_SPACING_V2 },
                    Current =
                    {
                        Value = new SettingsNote.Data(@"Shows every element of the interface as a tree, including hidden ones, like a browser's inspector. "
                                                      + @"Hover an entry to outline it on screen, use ""choose target"" to pick the element under the cursor, "
                                                      + @"and ""toggle inspector"" to see its size, position, alpha and other values.", SettingsNote.Type.Informational)
                    }
                },
            });
        }
    }
}
