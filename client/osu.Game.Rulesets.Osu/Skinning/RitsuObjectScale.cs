// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;

namespace osu.Game.Rulesets.Osu.Skinning
{
    /// <summary>
    /// Ritsu: the visual size retouches of the Skin Workshop. They only scale what is drawn: hit areas, slider tracking
    /// and spinner input keep the sizes given by the beatmap.
    /// </summary>
    public static class RitsuObjectScale
    {
        public static float Circle(ISkin skin) => get(skin, RitsuSkinSetting.CircleScale, SkinRetouches.OBJECT_SCALE);

        public static float Slider(ISkin skin) => get(skin, RitsuSkinSetting.SliderScale, SkinRetouches.OBJECT_SCALE);

        /// <summary>The slider body's radius multiplier: the slider size times the body thickness.</summary>
        public static float SliderBody(ISkin skin) => Slider(skin) * get(skin, RitsuSkinSetting.SliderThickness, SkinRetouches.SLIDER_THICKNESS);

        /// <summary>The slider body's border multiplier.</summary>
        public static float SliderBorder(ISkin skin) => get(skin, RitsuSkinSetting.SliderBorderWidth, SkinRetouches.SLIDER_BORDER_WIDTH);

        /// <summary>The approach circle's size, on top of the circle's.</summary>
        public static float ApproachCircle(ISkin skin) => get(skin, RitsuSkinSetting.ApproachCircleScale, SkinRetouches.OBJECT_SCALE);

        public static float Spinner(ISkin skin) => get(skin, RitsuSkinSetting.SpinnerScale, SkinRetouches.OBJECT_SCALE);

        private static float get(ISkin skin, RitsuSkinSetting setting, (float Min, float Max) range)
            => SkinRetouches.Clamp(skin.GetConfig<RitsuSkinSetting, float>(setting)?.Value ?? 1, range);
    }
}
