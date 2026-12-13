// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Pooling;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Carousel;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.Stable
{
    /// <summary>
    /// Ritsu: a panel of the stable beatmap list (part 2e): the skin's menu-button-background, tinted by state, in the stable screen's
    /// 1366x768 space. It overlaps its neighbours and sticks out to the left under the cursor.
    /// </summary>
    public abstract partial class StableCarouselPanel : PoolableDrawable, ICarouselPanel, IHasContextMenu
    {
        public const float WIDTH = 690;
        public const float HEIGHT = 93;

        /// <summary>From one panel's top to the next's, as measured on stable: they overlap.</summary>
        public const float PITCH = 77;

        /// <summary>The same below an open group's heading, which stands clear of its first panel.</summary>
        public const float OPEN_GROUP_PITCH = 93;

        // Panels rest to the right of their place, their image running off the screen, so one can slide left whole without
        // showing a gap at the screen's edge. Stable sets the open beatmap set apart: every other panel rests further right.
        // The panel under the cursor slides until its right end meets the list's, so the whole image shows; the selected one does not.
        public const float REST_OFFSET = 80;
        public const float CLOSED_OFFSET = 80;
        public const float KEYBOARD_OFFSET = -25;

        /// <summary>How far past the list's right end the hovered panel's own end comes, so the whole of its image's edge shows.</summary>
        public const float HOVERED_MARGIN = 3;

        public static readonly Color4 NOT_PLAYED = new Color4(235, 73, 153, 255);
        public static readonly Color4 PLAYED = new Color4(240, 144, 0, 255);
        public static readonly Color4 OF_OPEN_SET = new Color4(0, 150, 236, 255);
        public static readonly Color4 GROUP = new Color4(25, 80, 185, 255);
        public static readonly Color4 OPEN_GROUP = new Color4(163, 235, 44, 255);

        private readonly List<OsuSpriteText> texts = new List<OsuSpriteText>();

        private Container body = null!;
        private Container background = null!;
        private Box flash = null!;

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private BeatmapCarousel? carousel { get; set; }

        internal Container Background => background;

        internal Container Body => body;

        internal float BodyX => body.X;

        /// <summary>How long the panel takes to slide left or back: fast at first, then ever slower, as stable.</summary>
        internal const double SLIDE_DURATION = 1400;

        protected ISkinSource Skin => skin;

        protected SkinManager Skins => skins;

        [BackgroundDependencyLoader]
        private void load()
        {
            Size = new Vector2(WIDTH, HEIGHT);

            // Added, not set: a panel may already hold its menu.
            AddInternal(body = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    background = new Container { RelativeSizeAxes = Axes.Both },
                    CreateContent(),
                    flash = new Box { RelativeSizeAxes = Axes.Both, Blending = BlendingParameters.Additive, Alpha = 0 },
                    new HoverSounds(),
                }
            });
        }

        protected abstract Drawable CreateContent();

        /// <summary>The tint while the panel is not selected.</summary>
        protected abstract Color4 RestingColour { get; }

        /// <summary>Whether the panel heads something open below it, or belongs to the open set.</summary>
        protected virtual bool IsOpen => Expanded.Value;

        /// <summary>Whether the texts take the skin's colour for the selected panel.</summary>
        protected virtual bool HasActiveText => Selected.Value;

        /// <summary>A text following the skin's song select text colours, centred <paramref name="y"/> below the panel's top.</summary>
        protected OsuSpriteText Text(float size, float x, float y, bool bold = false)
        {
            var text = new OsuSpriteText
            {
                // In a flow the position is the flow's; on its own, the text sits where asked.
                Origin = y == 0 ? Anchor.TopLeft : Anchor.CentreLeft,
                Position = new Vector2(x, y),
                Font = LegacyFonts.Get(size, bold ? FontWeight.Bold : FontWeight.Regular),
            };
            texts.Add(text);
            return text;
        }

        protected static bool Played(BeatmapSetInfo set) => set.Beatmaps.Any(b => b.LastPlayed != null);

        protected override void LoadComplete()
        {
            base.LoadComplete();

            skin.SourceChanged += onSkinChanged;
            applySkin();

            Selected.BindValueChanged(_ => updateState(true));
            Expanded.BindValueChanged(_ => updateState(true));
            KeyboardSelected.BindValueChanged(_ => updateState(true));
        }

        private void onSkinChanged() => Scheduler.AddOnce(applySkin);

        private void applySkin()
        {
            background.Child = createBackground();
            ApplySkin();
            updateState(false);
        }

        // The game's classic skin has no menu-button-background: without one in the chosen skin, a plain panel stands in.
        private Drawable createBackground()
        {
            var texture = StableCarouselSkin.Texture(skin, skins, "menu-button-background");

            if (texture != null)
                // Stable draws the image at its own height, over the panel's edges, around its middle.
                return new Sprite
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.X,
                    Height = texture.DisplayHeight,
                    Texture = texture,
                };

            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 6,
                BorderThickness = 2,
                BorderColour = Color4.White.Opacity(0.6f),
                Child = new Box { RelativeSizeAxes = Axes.Both, Alpha = 0.8f },
            };
        }

        /// <summary>Follows the panel's state once its texts have their colour.</summary>
        protected virtual void UpdateTexts()
        {
        }

        /// <summary>Takes the textures the content draws from the skin.</summary>
        protected virtual void ApplySkin()
        {
        }

        private float slideTarget;

        private float targetX()
        {
            float rest = REST_OFFSET + (IsOpen ? 0 : CLOSED_OFFSET);

            if (IsHovered)
            {
                // The list is narrower than its panels, and its curve pushes them further right: both are taken back.
                return Math.Min(rest, (carousel == null ? 0 : carousel.DrawWidth - WIDTH) - X - HOVERED_MARGIN);
            }

            return rest + (KeyboardSelected.Value && !Selected.Value ? KEYBOARD_OFFSET : 0);
        }

        protected override void Update()
        {
            base.Update();

            // The list scrolling under a still cursor moves the hovered panel along its curve.
            if (IsHovered && item != null && Math.Abs(targetX() - slideTarget) > 0.5f)
                updateState(true);
        }

        private void updateState(bool animated)
        {
            if (body == null || item == null)
                return;

            background.Colour = Selected.Value ? Color4.White : RestingColour;

            Color4 textColour = HasActiveText ? StableCarouselSkin.ActiveText(skin) : StableCarouselSkin.InactiveText(skin);

            foreach (var text in texts)
                text.Colour = textColour;

            UpdateTexts();

            slideTarget = targetX();
            body.MoveToX(slideTarget, animated ? SLIDE_DURATION : 0, Easing.OutExpo);
        }

        protected override void PrepareForUse()
        {
            base.PrepareForUse();

            updateState(false);
            this.FadeIn(400, Easing.OutQuint);
        }

        /// <summary>For tests of a panel which is not taken from a pool.</summary>
        internal void Prepare() => PrepareForUse();

        protected override void FreeAfterUse()
        {
            base.FreeAfterUse();

            Hide();
            item = null;
        }

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => body.ReceivePositionalInputAt(screenSpacePos);

        protected override bool OnClick(ClickEvent e)
        {
            if (item != null)
                carousel?.Activate(item);

            return true;
        }

        protected override bool OnHover(HoverEvent e)
        {
            updateState(true);
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            updateState(true);
            base.OnHoverLost(e);
        }

        public virtual MenuItem[]? ContextMenuItems => null;

        #region ICarouselPanel

        private CarouselItem? item;

        public CarouselItem? Item
        {
            get => item;
            set
            {
                if (ReferenceEquals(item, value))
                    return;

                // Reuse without being freed in between: refresh, as the lazer panels do.
                if (item != null && value != null)
                {
                    item = value;
                    PrepareForUse();
                }
                else
                    item = value;
            }
        }

        public BindableBool Selected { get; } = new BindableBool();
        public BindableBool Expanded { get; } = new BindableBool();
        public BindableBool KeyboardSelected { get; } = new BindableBool();

        public double DrawYPosition { get; set; }

        public virtual void Activated() => flash.FadeTo(0.5f).FadeOut(600, Easing.OutQuint);

        #endregion

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && skin != null)
                skin.SourceChanged -= onSkinChanged;

            base.Dispose(isDisposing);
        }
    }
}
