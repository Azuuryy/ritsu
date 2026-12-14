// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// A main menu button whose icon is the Ritsu logo.
    /// </summary>
    public partial class RitsuLogoMainMenuButton : MainMenuButton
    {
        public RitsuLogoMainMenuButton(LocalisableString text, string sampleName, Color4 colour, Action<MainMenuButton, UIEvent>? clickAction = null, params Key[] triggerKeys)
            : base(text, sampleName, default, colour, clickAction, triggerKeys)
        {
        }

        protected override Drawable CreateIcon(IconUsage symbol) => new LogoSprite
        {
            // The texture has a transparent border, so it is drawn larger than the font icons.
            Size = new Vector2(58),
        };

        private partial class LogoSprite : Sprite
        {
            [BackgroundDependencyLoader]
            private void load(TextureStore textures) => Texture = textures.Get(@"Ritsu/logo");
        }
    }
}
