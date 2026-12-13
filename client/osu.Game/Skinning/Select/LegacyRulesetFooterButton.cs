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
                iconArea.Masking = tex != null && Math.Max(tex.DisplayWidth, tex.DisplayHeight) > 250;
                modeIcon.Texture = tex;

                if (tex != null)
                    modeIcon.Size = new Vector2(tex.DisplayWidth, tex.DisplayHeight);
            }, true);
        }
    }
}
