// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Game.Rulesets;
using osuTK;

namespace osu.Game.Skinning.Select
{
    public partial class LegacyRulesetFooterButton : LegacyFooterButton
    {
        private Sprite modeIcon = null!;
        private Container iconArea = null!;

        internal Sprite ModeIcon => modeIcon;

        /// <summary>Ritsu: where the mode icon sits, from the button's bottom left.</summary>
        internal const float ICON_X = 57.6f / 2 * 1.6f;

        // Ritsu: the band reaches past both edges of the screen, wherever the button sits.
        private const float band_left = 1000;
        private const float band_width = 4000;

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        public LegacyRulesetFooterButton()
            : base("mode")
        {
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            AddInternal(iconArea = new Container
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.Centre,
                BypassAutoSizeAxes = Axes.Both,
                Position = new Vector2(ICON_X, -35 * 1.6f),
                Size = new Vector2(74, 90),
                // stable lo dibuja aditivo (s_modeSprite.Additive = true); los skins con iconos de
                // mode sobre fondo negro dependen de que el negro quede invisible.
                Child = modeIcon = new Sprite
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Blending = BlendingParameters.Additive,
                },
            });
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            ISkin source = TextureSource ?? skin;

            ruleset.BindValueChanged(r =>
            {
                string name = $@"mode-{r.NewValue.ShortName}-small";
                var tex = source.GetTexture(name) ?? skins.DefaultClassicSkin.GetTexture(name);

                // Ritsu: some skins paint the icon in the middle of a huge image which also decorates the screen's header.
                // Stable draws it whole around the button; only the part over the button is shown here, the header draws the rest.
                bool huge = tex != null && Math.Max(tex.DisplayWidth, tex.DisplayHeight) > 250;
                iconArea.Masking = huge;

                // Ritsu: where the footer draws the bottom of selection-mode, it covers the header's copy of the icon down there:
                // the whole of that band is shown here, not the button alone, or the art around the button is cut off.
                if (huge && SuppressBaseGlyph)
                {
                    iconArea.Origin = Anchor.BottomLeft;
                    iconArea.Position = new Vector2(-band_left, 0);
                    iconArea.Size = new Vector2(band_width, LegacyFooter.MODE_IMAGE_HEIGHT);
                    modeIcon.Anchor = Anchor.BottomLeft;
                    modeIcon.Position = new Vector2(band_left + ICON_X, -35 * 1.6f);
                }
                modeIcon.Texture = tex;

                if (tex != null)
                    modeIcon.Size = new Vector2(tex.DisplayWidth, tex.DisplayHeight);
            }, true);
        }
    }
}
