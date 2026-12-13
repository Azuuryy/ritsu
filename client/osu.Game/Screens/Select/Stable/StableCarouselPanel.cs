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
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Pooling;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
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

        /// <summary>From one panel's top to the next's, as measured on stable.</summary>
        public const float PITCH = 93;

        // Stable sets the open beatmap set apart: its panels stay on the list's arc and every other one rests to the right of it.
        // The panel under the cursor slides left from where it rests; the selected one does not.
        public const float CLOSED_OFFSET = 80;
        public const float HOVERED_OFFSET = -80;
        public const float KEYBOARD_OFFSET = -25;

        public static readonly Color4 NOT_PLAYED = new Color4(235, 73, 153, 255);
        public static readonly Color4 PLAYED = new Color4(240, 144, 0, 255);
        public static readonly Color4 OF_OPEN_SET = new Color4(0, 150, 236, 255);
        public static readonly Color4 GROUP = new Color4(0, 66, 120, 255);

        private readonly List<OsuSpriteText> texts = new List<OsuSpriteText>();

        private Container body = null!;
        private Container background = null!;
        private Container flashArea = null!;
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

        /// <summary>How long the panel takes to move left or back.</summary>
        internal double MoveDuration { get; set; } = 400;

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
                    flashArea = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = flash = new Box { RelativeSizeAxes = Axes.Both, Blending = BlendingParameters.Additive, Alpha = 0 },
                    },
                    new HoverSounds(),
                }
            });
        }

        protected abstract Drawable CreateContent();

        protected override void Update()
        {
            base.Update();

            // The panel's right end stays in place while it slides left, so no gap opens at the screen's edge.
            float right = Math.Min(0, body.X);

            if (background.Padding.Right != right)
                background.Padding = flashArea.Padding = new MarginPadding { Right = right };
        }

        /// <summary>The tint while the panel is not selected.</summary>
        protected abstract Color4 RestingColour { get; }

        /// <summary>Whether the panel heads something open below it, or belongs to the open set.</summary>
        protected virtual bool IsOpen => Expanded.Value;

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
                return createSlicedImage(texture);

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

        // How much of the image's width each end keeps: the thumbnail's place on the left, the skin's ornament on the right.
        private const float left_end = 0.25f;
        private const float right_end = 0.15f;

        // Stable draws the image at its own height, over the panel's edges, around its middle. The panel widens as it slides,
        // so only the image's middle is stretched: the thumbnail's place painted on the left must stay where the thumbnail is.
        private static Drawable createSlicedImage(Texture texture)
        {
            float leftWidth = texture.DisplayWidth * left_end;
            float rightWidth = texture.DisplayWidth * right_end;

            return new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.X,
                Height = texture.DisplayHeight,
                Children = new Drawable[]
                {
                    slice(texture, 0, left_end).With(s => s.Width = leftWidth),
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = leftWidth, Right = rightWidth },
                        Child = slice(texture, left_end, 1 - left_end - right_end).With(s => s.RelativeSizeAxes = Axes.Both),
                    },
                    slice(texture, 1 - right_end, right_end).With(s =>
                    {
                        s.Anchor = Anchor.TopRight;
                        s.Origin = Anchor.TopRight;
                        s.Width = rightWidth;
                    }),
                }
            };
        }

        /// <summary>The part of the image from <paramref name="x"/> over <paramref name="width"/>, both as shares of its width.</summary>
        private static Sprite slice(Texture texture, float x, float width) => new Sprite
        {
            RelativeSizeAxes = Axes.Y,
            Texture = texture,
            TextureRelativeSizeAxes = Axes.Both,
            TextureRectangle = new RectangleF(x, 0, width, 1),
        };

        /// <summary>Follows the panel's state once its texts have their colour.</summary>
        protected virtual void UpdateTexts()
        {
        }

        /// <summary>Takes the textures the content draws from the skin.</summary>
        protected virtual void ApplySkin()
        {
        }

        private void updateState(bool animated)
        {
            if (body == null || item == null)
                return;

            background.Colour = Selected.Value ? Color4.White : RestingColour;

            Color4 textColour = Selected.Value ? StableCarouselSkin.ActiveText(skin) : StableCarouselSkin.InactiveText(skin);

            foreach (var text in texts)
                text.Colour = textColour;

            UpdateTexts();

            float x = (IsOpen ? 0 : CLOSED_OFFSET) + (IsHovered ? HOVERED_OFFSET : KeyboardSelected.Value && !Selected.Value ? KEYBOARD_OFFSET : 0);
            body.MoveToX(x, animated ? MoveDuration : 0, Easing.OutQuint);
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
