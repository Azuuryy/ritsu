// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Game.Rulesets.Osu.UI.Cursor;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Osu.Skinning.Legacy
{
    public partial class LegacyCursor : SkinnableCursor
    {
        public static readonly int REVOLUTION_DURATION = 10000;

        private const float pressed_scale = 1.3f;
        private const float released_scale = 1f;

        private readonly ISkin skin;
        private bool spin;

        public LegacyCursor(ISkin skin)
        {
            this.skin = skin;
            Size = new Vector2(50);

            Anchor = Anchor.Centre;
            Origin = Anchor.Centre;
        }

        [BackgroundDependencyLoader]
        private void load(ISkinSource skinSource)
        {
            bool centre = skin.GetConfig<OsuSkinConfiguration, bool>(OsuSkinConfiguration.CursorCentre)?.Value ?? true;
            spin = skin.GetConfig<OsuSkinConfiguration, bool>(OsuSkinConfiguration.CursorRotate)?.Value ?? true;

            // Ritsu: retouched cursor colours (Skin Workshop). Read from the provider chain rather than `skin`:
            // when the user's skin has no cursor image, `skin` is the classic fallback, which never holds the user's retouches.
            TintColour = skinSource.GetConfig<RitsuSkinSetting, Color4>(RitsuSkinSetting.CursorTint)?.Value;
            PressedColour = skinSource.GetConfig<RitsuSkinSetting, Color4>(RitsuSkinSetting.CursorPressedColour)?.Value;
            TintSource = skinSource.GetRitsuColour(RitsuColourElement.CursorTint);
            PressedSource = skinSource.GetRitsuColour(RitsuColourElement.CursorPressed);

            InternalChildren = new[]
            {
                ExpandTarget = new NonPlayfieldSprite
                {
                    Texture = skin.GetTexture("cursor"),
                    Anchor = Anchor.Centre,
                    Origin = centre ? Anchor.Centre : Anchor.TopLeft,
                },
                new NonPlayfieldSprite
                {
                    Texture = skin.GetTexture("cursormiddle"),
                    Anchor = Anchor.Centre,
                    Origin = centre ? Anchor.Centre : Anchor.TopLeft,
                },
            };
        }

        protected override void LoadComplete()
        {
            // Ritsu: the base applies the retouched resting tint.
            base.LoadComplete();

            if (spin)
                ExpandTarget.Spin(REVOLUTION_DURATION, RotationDirection.Clockwise);
        }

        public override void Expand()
        {
            ExpandTarget?.ScaleTo(released_scale)
                        .ScaleTo(pressed_scale * PressedScaleMultiplier, 100, Easing.Out);

            // Ritsu: retouched pressed colour.
            FadeToPressedColour();
        }

        public override void Contract()
        {
            ExpandTarget?.ScaleTo(released_scale, 100, Easing.Out);

            // Ritsu: back to the retouched resting colour.
            FadeToRestingColour();
        }
    }
}
