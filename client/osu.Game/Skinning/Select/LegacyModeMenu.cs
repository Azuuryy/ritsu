// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Input.Bindings;
using osu.Game.Rulesets;
using osu.Game.Screens.Select;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Skinning.Select
{
    /// <summary>
    /// Ritsu: the modes stable offers above its mode button, each drawn with the skin's mode-*-med image.
    /// A click elsewhere closes it.
    /// </summary>
    public partial class LegacyModeMenu : VisibilityContainer, IKeyBindingHandler<GlobalAction>
    {
        // The first entry's middle above the screen's bottom, then from one entry to the next.
        private const float first_entry = 153;
        private const float entry_height = 122;
        private const float entry_width = 340;

        /// <summary>Where the images come from; null is the current skin.</summary>
        public ISkin? TextureSource { get; init; }

        /// <summary>The middle of the mode button's icon, which the list stands on.</summary>
        public float ButtonX
        {
            set
            {
                if (list != null)
                    list.X = value;
            }
        }

        private Container list = null!;

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        [Resolved]
        private Bindable<RulesetInfo> ruleset { get; set; } = null!;

        /// <summary>The entry which picks the ruleset of this short name.</summary>
        internal Drawable Entry(string shortName) => list.Children.OfType<ModeEntry>().Single(e => e.Ruleset.ShortName == shortName);

        [BackgroundDependencyLoader]
        private void load()
        {
            RelativeSizeAxes = Axes.Both;

            var available = rulesets.AvailableRulesets.ToArray();
            ISkin source = TextureSource ?? skin;

            // Sized: a list of no size on the screen's edge would be masked away, entries and all.
            InternalChild = list = new Container { RelativeSizeAxes = Axes.Both };

            list.Add(new Box
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Position = new Vector2(-30, -(first_entry - entry_height / 2)),
                Size = new Vector2(entry_width + 30, available.Length * entry_height),
                Colour = Color4.Black.Opacity(0.5f),
            });

            for (int i = 0; i < available.Length; i++)
            {
                var info = available[i];
                string name = $@"mode-{info.ShortName}-med";

                list.Add(new ModeEntry(info, source.GetTexture(name) ?? skins.DefaultClassicSkin.GetTexture(name))
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.CentreLeft,
                    Position = new Vector2(-20, -(first_entry + i * entry_height)),
                    Size = new Vector2(entry_width, entry_height),
                    Action = () =>
                    {
                        if (!ruleset.Disabled)
                            ruleset.Value = info;

                        Hide();
                    },
                });
            }
        }

        protected override void PopIn() => this.FadeIn(100);

        protected override void PopOut() => this.FadeOut(100);

        protected override bool OnClick(ClickEvent e)
        {
            Hide();
            return true;
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Action != GlobalAction.Back || State.Value != Visibility.Visible)
                return false;

            Hide();
            return true;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        private partial class ModeEntry : ClickableContainer
        {
            public readonly RulesetInfo Ruleset;

            private readonly Container picture;

            public ModeEntry(RulesetInfo ruleset, Framework.Graphics.Textures.Texture? texture)
            {
                Ruleset = ruleset;
                Enabled.Value = true;

                picture = new Container { RelativeSizeAxes = Axes.Both };

                // The image's middle stands over the button, 20 to the right of the entry's left edge.
                if (texture != null)
                {
                    picture.Add(new Sprite
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.Centre,
                        X = 20,
                        Size = new Vector2(texture.DisplayWidth, texture.DisplayHeight),
                        Texture = texture,
                    });
                }

                // Stable writes the mode's name on the image, past the circle which holds its icon.
                picture.Add(new OsuSpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    X = 103,
                    Font = LegacyFonts.Get(32, FontWeight.Bold),
                    Text = ruleset.Name,
                    Shadow = true,
                });

                Add(picture);
            }

            protected override bool OnHover(HoverEvent e)
            {
                picture.MoveToX(12, 150, Easing.OutQuint);
                return true;
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                picture.MoveToX(0, 150, Easing.OutQuint);
                base.OnHoverLost(e);
            }
        }
    }
}
