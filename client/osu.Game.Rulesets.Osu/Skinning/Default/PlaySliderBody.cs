// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Shaders;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Osu.Skinning.Default
{
    public abstract partial class PlaySliderBody : SnakingSliderBody
    {
        protected IBindable<float> ScaleBindable { get; private set; } = null!;

        /// <summary>Ritsu: multiplies the body radius, from the Skin Workshop retouches.</summary>
        protected float RetouchRadiusScale { get; private set; } = 1;

        /// <summary>Ritsu: the Skin Workshop border width, a multiplier of the style's own border.</summary>
        protected float RetouchBorderScale { get; private set; } = 1;

        protected IBindable<Color4> AccentColourBindable { get; private set; } = null!;

        private IBindable<int> pathVersion = null!;

        [Resolved(CanBeNull = true)]
        private OsuRulesetConfigManager? config { get; set; }

        [Resolved]
        private ShaderManager shaders { get; set; } = null!;

        private ISkinSource skin = null!;
        private readonly IBindable<RitsuColour> comboGradient = new Bindable<RitsuColour>();

        private readonly Bindable<bool> configSnakingOut = new Bindable<bool>();

        [BackgroundDependencyLoader]
        private void load(ISkinSource skin, DrawableHitObject drawableObject)
        {
            var drawableSlider = (DrawableSlider)drawableObject;

            // Ritsu: the Skin Workshop slider size and body thickness widen or narrow the drawn body only.
            RetouchRadiusScale = RitsuObjectScale.SliderBody(skin);
            RetouchBorderScale = RitsuObjectScale.SliderBorder(skin);
            BorderSize = RetouchBorderScale;

            ScaleBindable = drawableSlider.ScaleBindable.GetBoundCopy();
            ScaleBindable.BindValueChanged(scale => PathRadius = OsuHitObject.OBJECT_RADIUS * scale.NewValue * RetouchRadiusScale, true);

            pathVersion = drawableSlider.PathVersion.GetBoundCopy();
            pathVersion.BindValueChanged(_ => Scheduler.AddOnce(Refresh));

            this.skin = skin;

            // Ritsu: the track and border draw their gradients (Skin Workshop colours, part 3); pooled sliders change combo colour.
            comboGradient.BindTo(drawableObject.ComboGradient);
            comboGradient.BindValueChanged(_ => updateColours());

            AccentColourBindable = drawableObject.AccentColour.GetBoundCopy();
            AccentColourBindable.BindValueChanged(_ => updateColours(), true);

            config?.BindWith(OsuRulesetSetting.SnakingInSliders, SnakingIn);
            config?.BindWith(OsuRulesetSetting.SnakingOutSliders, configSnakingOut);

            SnakingOut.BindTo(configSnakingOut);
        }

        private void updateColours()
        {
            var track = GetTrackGradient(skin, comboGradient.Value);
            var border = GetBorderGradient(skin);

            // With a gradient, the style's profile is drawn in white and the shader gives it the gradient's colours.
            AccentColour = track != null ? GetRetouchedTrackColour(Color4.White) : GetBodyAccentColour(skin, AccentColourBindable.Value);
            BorderColour = border != null ? Color4.White : GetBorderColour(skin);

            DrawsGradient = track != null || border != null;

            if (!DrawsGradient)
                PathEffect = null;
            else if (!(PathEffect is RitsuPathGradientEffect current && same(current.Track, track) && same(current.Border, border)))
                PathEffect = CreatePathEffect(shaders, track, border);
        }

        private static bool same(RitsuColour? a, RitsuColour? b) => a == null ? b == null : a.Equals(b);

        /// <summary>Ritsu: the gradient this style's track draws, or null (Skin Workshop colours, part 3).</summary>
        protected virtual RitsuColour? GetTrackGradient(ISkinSource skin, RitsuColour? comboGradient) => null;

        /// <summary>Ritsu: the gradient this style's border draws, or null.</summary>
        protected virtual RitsuColour? GetBorderGradient(ISkinSource skin) => null;

        /// <summary>Ritsu: the effect drawing this style's gradients, from where its shadow and border end.</summary>
        protected virtual RitsuPathGradientEffect? CreatePathEffect(ShaderManager shaders, RitsuColour? track, RitsuColour? border) => null;

        /// <summary>Ritsu: how this style draws a retouched track colour.</summary>
        protected virtual Color4 GetRetouchedTrackColour(Color4 colour) => colour;

        protected virtual Color4 GetBorderColour(ISkinSource skin) => Color4.White;

        protected virtual Color4 GetBodyAccentColour(ISkinSource skin, Color4 hitObjectAccentColour) => hitObjectAccentColour;
    }
}
