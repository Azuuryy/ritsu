// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Game.Skinning;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// The family of a skin, which decides which retouches apply to it.
    /// </summary>
    public enum WorkshopSkinStyle
    {
        /// <summary><see cref="LegacySkin"/> and <see cref="DefaultLegacySkin"/>.</summary>
        Legacy,

        /// <summary><see cref="ArgonSkin"/> and <see cref="ArgonProSkin"/>.</summary>
        Argon,

        /// <summary><see cref="TrianglesSkin"/>.</summary>
        Triangles,
    }

    public static class WorkshopSkinStyles
    {
        /// <summary>
        /// Determines the style of a skin from its instantiation type, without creating the skin or loading its files.
        /// Mirrors <see cref="SkinInfo.CreateInstance"/>: an empty type is a legacy skin, an unknown type becomes Triangles.
        /// </summary>
        public static WorkshopSkinStyle StyleOf(SkinInfo skin)
        {
            if (string.IsNullOrEmpty(skin.InstantiationInfo))
                return WorkshopSkinStyle.Legacy;

            var type = Type.GetType(skin.InstantiationInfo);

            if (type == null)
                return WorkshopSkinStyle.Triangles;

            if (typeof(ArgonSkin).IsAssignableFrom(type))
                return WorkshopSkinStyle.Argon;

            if (typeof(LegacySkin).IsAssignableFrom(type))
                return WorkshopSkinStyle.Legacy;

            return WorkshopSkinStyle.Triangles;
        }
    }
}
