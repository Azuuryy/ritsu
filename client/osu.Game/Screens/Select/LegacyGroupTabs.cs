// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Screens.Select.Filter;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// torii: la tira de tabs de grouping del osu!stable (Collections / Recently Played / By Artist /
    /// By Difficulty / No Grouping). cada tab es la textura skinnable "selection-tab" (rectangulo
    /// redondeado) pintada crimson cuando no esta seleccionada, blanca cuando si. los fondos se pisan
    /// (textura de 228.8 de ancho, step 118.4, o sea 143/74 del stable x1.6) asi se ven como una banda
    /// continua, y los labels van en una capa de arriba para que el solape del vecino no tape el texto.
    /// maneja el <see cref="GroupMode"/> compartido.
    /// </summary>
    public partial class LegacyGroupTabs : CompositeDrawable
    {
        public Bindable<GroupMode> Current { get; } = new Bindable<GroupMode>();

        // Ritsu: stable draws the skin's whole selection-tab at its own size, the tabs 74 of its units apart (x1.6) and overlapping. Skins that paint the
        // tabs in an image above leave holes where it shows, so its size and place matter.
        private const float step = 118.4f;
        private const float tab_height = 38.4f;

        // The classic selection-tab's height: its middle is the strip's.
        private const float classic_tab_height = 24;

        // Where the tabs answer, as measured on stable: the header's right part, split in five, down to where the list starts.
        private const float slot_left = 730;
        private const float slot_width = (1366 - slot_left) / 5;
        private const float slot_height = 104;

        private readonly OsuClickableContainer[] slots = new OsuClickableContainer[5];

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => slots.Any(s => s?.ReceivePositionalInputAt(screenSpacePos) == true);

        /// <summary>Where the strip sits in the 1366x768 space.</summary>
        public static readonly Vector2 POSITION = new Vector2(733.8f, 46.8f);

        private static readonly Color4 crimson = Color4.Crimson;

        private static readonly (GroupMode mode, string text)[] tab_definitions =
        {
            (GroupMode.Collections, @"Collections"),
            (GroupMode.LastPlayed, @"Recently Played"),
            (GroupMode.Artist, @"By Artist"),
            (GroupMode.Difficulty, @"By Difficulty"),
            (GroupMode.None, @"No Grouping"),
        };

        private Container backgroundLayer = null!;
        private Sprite[] backgrounds = null!;
        private OsuSpriteText[] labels = null!;

        [BackgroundDependencyLoader]
        private void load(ISkinSource skin, SkinManager skins)
        {
            Height = tab_height;
            Width = tab_definitions.Length * step;

            Texture? tabTexture = skin.GetTexture(@"selection-tab") ?? skins.DefaultClassicSkin.GetTexture(@"selection-tab");

            backgroundLayer = new Container { RelativeSizeAxes = Axes.Both };
            var foregroundLayer = new Container { RelativeSizeAxes = Axes.Both };

            backgrounds = new Sprite[tab_definitions.Length];
            labels = new OsuSpriteText[tab_definitions.Length];

            for (int i = 0; i < tab_definitions.Length; i++)
            {
                var def = tab_definitions[i];

                backgroundLayer.Add(backgrounds[i] = new Sprite
                {
                    Anchor = Anchor.CentreLeft,
                    // Ritsu: placed by its top left corner, as stable: a skin's taller tab paints its band there, under the holes its
                    // image above leaves for the tab names, and none sticks out to the left of the skin's header.
                    Origin = Anchor.TopLeft,
                    X = i * step,
                    Y = -classic_tab_height / 2,
                    Size = tabTexture == null ? Vector2.Zero : new Vector2(tabTexture.DisplayWidth, tabTexture.DisplayHeight),
                    Texture = tabTexture,
                    Colour = crimson,
                });

                // Ritsu: as on stable, the tabs share the header's right part from the screen's top: a skin's small names are easy to hit.
                var slot = new OsuClickableContainer
                {
                    X = slot_left - POSITION.X + i * slot_width,
                    Y = -POSITION.Y,
                    Size = new Vector2(slot_width, slot_height),
                    Action = () => Current.Value = def.mode,
                };
                slots[i] = slot;

                // The name is in the middle of its tab.
                foregroundLayer.Add(labels[i] = new OsuSpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.Centre,
                    X = i * step + (tabTexture?.DisplayWidth ?? step) / 2,
                    Text = def.text,
                    Font = LegacyFonts.Get(14, FontWeight.Bold),
                    Shadow = true,
                });
                foregroundLayer.Add(slot);
            }

            InternalChildren = new Drawable[] { backgroundLayer, foregroundLayer };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Current.BindValueChanged(_ => updateSelection(), true);
        }

        private void updateSelection()
        {
            for (int i = 0; i < tab_definitions.Length; i++)
            {
                bool selected = tab_definitions[i].mode == Current.Value;

                backgrounds[i].FadeColour(selected ? Color4.White : crimson, 40, Easing.OutQuint);
                labels[i].FadeColour(selected ? Color4.Black : Color4.White, 40, Easing.OutQuint);
                labels[i].Shadow = !selected;

                // la tab seleccionada va arriba de las vecinas que la pisan; el resto queda en orden de izq a der.
                backgroundLayer.ChangeChildDepth(backgrounds[i], selected ? -1 : 0);
            }
        }
    }
}
