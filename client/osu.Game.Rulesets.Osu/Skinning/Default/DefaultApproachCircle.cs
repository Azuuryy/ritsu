// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Osu.Skinning.Default
{
    public partial class DefaultApproachCircle : Sprite
    {
        [Resolved]
        private DrawableHitObject drawableObject { get; set; } = null!;

        private IBindable<Color4> accentColour = null!;

        /// <summary>Ritsu: the Skin Workshop approach circle colour, replacing the combo colour when set.</summary>
        private Color4? retouchColour;

        // Ritsu: follows a dynamic approach circle colour; null otherwise.
        private RitsuColourTracker? retouchTracker;

        // Ritsu: gradients on the approach circle image (Skin Workshop colours).
        private RitsuColour? retouchGradient;
        private readonly Bindable<RitsuColour?> comboGradient = new Bindable<RitsuColour?>();

        [Resolved]
        private ShaderManager shaders { get; set; } = null!;

        [Resolved(CanBeNull = true)]
        private IRitsuColourSources? colourSources { get; set; }

        [BackgroundDependencyLoader]
        private void load(TextureStore textures, ISkinSource skin)
        {
            retouchColour = skin.GetConfig<RitsuSkinSetting, Color4>(RitsuSkinSetting.ApproachCircleColour)?.Value;

            var retouched = skin.GetRitsuColour(RitsuColourElement.ApproachCircle);
            retouchTracker = retouched?.Kind == RitsuColourKind.Dynamic ? new RitsuColourTracker(retouched, colourSources) : null;
            retouchGradient = retouched?.Kind == RitsuColourKind.Gradient ? retouched : null;

            Texture = textures.Get(@"Gameplay/osu/approachcircle").WithMaximumSize(OsuHitObject.OBJECT_DIMENSIONS * 2);

            // In triangles and argon skins, we expanded hitcircles to take up the full 128 px which are clickable,
            // but still use the old approach circle sprite. To make it feel correct (ie. disappear as it collides
            // with the hitcircle, *not when it overlaps the border*) we need to expand it slightly.
            Scale = new Vector2(128 / 118f);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            accentColour = drawableObject.AccentColour.GetBoundCopy();
            accentColour.BindValueChanged(_ => updateColour());
            comboGradient.BindTo(drawableObject.ComboGradient);
            comboGradient.BindValueChanged(_ => updateColour(), true);
        }

        // Ritsu: a gradient retouch, or a gradient combo colour when the approach circle follows the combo colour, is drawn by the shader.
        private void updateColour()
        {
            var gradient = retouchGradient ?? (retouchColour == null ? comboGradient.Value : null);

            Colour = gradient != null ? Color4.White : retouchColour ?? LegacyColourCompatibility.DisallowZeroAlpha(accentColour.Value);
            RitsuGradientEffect.Show(this, gradient, shaders, colourSources);
        }

        protected override void Update()
        {
            base.Update();

            if (retouchTracker?.TryAdvance(out var colour) == true)
                Colour = (retouchColour = colour).Value;
        }
    }
}
