// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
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

        private readonly Bindable<bool> configSnakingOut = new Bindable<bool>();

        // Ritsu: dynamic track and border colours (Skin Workshop colours); null unless the retouched colour is dynamic.
        [Resolved(CanBeNull = true)]
        private IRitsuColourSources? colourSources { get; set; }

        private RitsuColourTracker? trackTracker;
        private RitsuColourTracker? borderTracker;
        private Color4? dynamicTrack;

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

            trackTracker = createTracker(GetTrackRetouch(skin));
            borderTracker = createTracker(GetBorderRetouch(skin));

            AccentColourBindable = drawableObject.AccentColour.GetBoundCopy();
            AccentColourBindable.BindValueChanged(accent => AccentColour = dynamicTrack is Color4 track ? GetRetouchedTrackColour(track) : GetBodyAccentColour(skin, accent.NewValue), true);

            config?.BindWith(OsuRulesetSetting.SnakingInSliders, SnakingIn);
            config?.BindWith(OsuRulesetSetting.SnakingOutSliders, configSnakingOut);

            SnakingOut.BindTo(configSnakingOut);

            BorderColour = GetBorderColour(skin);

            advanceColours();
        }

        protected override void Update()
        {
            base.Update();
            advanceColours();
        }

        // Ritsu: the path rebuilds its small colour ramp when a colour is set, so colours are only set when their 8-bit value changed.
        private void advanceColours()
        {
            if (trackTracker?.TryAdvance(out var track) == true)
                AccentColour = GetRetouchedTrackColour((dynamicTrack = track).Value);

            if (borderTracker?.TryAdvance(out var border) == true)
                BorderColour = border;
        }

        private RitsuColourTracker? createTracker(RitsuColour? colour) => colour?.Kind == RitsuColourKind.Dynamic ? new RitsuColourTracker(colour, colourSources) : null;

        /// <summary>Ritsu: the retouched track colour of this style, or null when the style has none.</summary>
        protected virtual RitsuColour? GetTrackRetouch(ISkinSource skin) => null;

        /// <summary>Ritsu: the retouched border colour of this style, or null when the style has none.</summary>
        protected virtual RitsuColour? GetBorderRetouch(ISkinSource skin) => null;

        /// <summary>Ritsu: how this style draws a retouched track colour.</summary>
        protected virtual Color4 GetRetouchedTrackColour(Color4 colour) => colour;

        protected virtual Color4 GetBorderColour(ISkinSource skin) => Color4.White;

        protected virtual Color4 GetBodyAccentColour(ISkinSource skin, Color4 hitObjectAccentColour) => hitObjectAccentColour;
    }
}
