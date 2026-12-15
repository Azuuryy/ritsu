// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.Screens;
using osu.Game.Screens.InterfaceWorkshop;
using osu.Game.Screens.SkinWorkshop;

namespace osu.Game.Overlays.Settings.Sections.Appearance
{
    /// <summary>
    /// The two editors of how the game looks.
    /// </summary>
    public partial class WorkshopSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Workshops";

        [BackgroundDependencyLoader]
        private void load(IPerformFromScreenRunner? performer)
        {
            const float gap = 3;

            Add(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Padding = new MarginPadding { Left = SettingsPanel.CONTENT_PADDING.Left - gap, Right = SettingsPanel.CONTENT_PADDING.Right - gap },
                Children = new Drawable[]
                {
                    card(gap, new SettingsWorkshopCard(@"Skin Workshop", @"Colours, cursor, sounds and the gameplay layout of your skin", FontAwesome.Solid.PaintBrush)
                    {
                        Keywords = new[] { "skin", "layout", "editor", "cursor", "hitsounds" },
                        Action = () => performer?.PerformFromScreen(screen => screen.Push(new SkinWorkshopScreen())),
                    }),
                    card(gap, new SettingsWorkshopCard(@"Interface Workshop", @"Arrange the Play menu, Song Select and results screen", FontAwesome.Solid.Columns)
                    {
                        Keywords = new[] { "interface", "layout", "editor", "menu", "results" },
                        Action = () => performer?.PerformFromScreen(screen => screen.Push(new InterfaceWorkshopScreen())),
                    }),
                },
            });
        }

        private static Drawable card(float gap, SettingsWorkshopCard card)
        {
            card.RelativeSizeAxes = Axes.X;
            card.Width = 0.5f;
            card.Padding = new MarginPadding { Horizontal = gap };
            return card;
        }
    }
}
