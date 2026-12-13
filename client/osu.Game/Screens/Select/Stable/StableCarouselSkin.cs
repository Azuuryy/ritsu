// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Graphics.Textures;
using osu.Game.Skinning;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.Stable
{
    /// <summary>Ritsu: what the stable beatmap panels take from the skin, the classic skin filling in for what it lacks (part 2e).</summary>
    internal static class StableCarouselSkin
    {
        public static Texture? Texture(ISkinSource skin, SkinManager skins, string name) => skin.GetTexture(name) ?? skins.DefaultClassicSkin.GetTexture(name);

        /// <summary>The text colour of the selected panel, black in stable unless the skin says otherwise.</summary>
        public static Color4 ActiveText(ISkinSource skin) => colour(skin, "SongSelectActiveText") ?? Color4.Black;

        public static Color4 InactiveText(ISkinSource skin) => colour(skin, "SongSelectInactiveText") ?? Color4.White;

        private static Color4? colour(ISkinSource skin, string name) => skin.GetConfig<SkinCustomColourLookup, Color4>(new SkinCustomColourLookup(name))?.Value;
    }
}
