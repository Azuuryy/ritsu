// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: one library component in the workshop's library grid: its layers drawn from the library files, stacked in drawing order
    /// (fonts show <c>0123</c>, sound sets a speaker), and its name below. Click places it; double-click the name renames it;
    /// right-click repeats the actions.
    /// </summary>
    public partial class WorkshopComponentThumbnail : OsuClickableContainer, IHasContextMenu
    {
        public const float SIZE = 90;

        private const float picture_size = 64;
        private const float name_height = 18;

        public readonly LibraryComponent Component;

        /// <summary>The name, which turns into a text box on double-click.</summary>
        internal RitsuRenameText NameText { get; private set; } = null!;

        private readonly TextureStore textures;
        private readonly Action<LibraryComponent> place;
        private readonly Action<LibraryComponent, string> rename;
        private readonly Action<LibraryComponent> delete;

        private Box background = null!;

        public WorkshopComponentThumbnail(LibraryComponent component, TextureStore textures, Action<LibraryComponent> place, Action<LibraryComponent, string> rename,
                                          Action<LibraryComponent> delete)
        {
            Component = component;
            this.textures = textures;
            this.place = place;
            this.rename = rename;
            this.delete = delete;

            Size = new Vector2(SIZE, SIZE + name_height);
            Action = () => place(Component);
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            Masking = true;
            CornerRadius = 6;

            Children = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                new Container
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Y = (SIZE - picture_size) / 2,
                    Size = new Vector2(picture_size),
                    Child = createPicture(),
                },
                new Container
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Horizontal = 6, Bottom = 4 },
                    Child = NameText = new RitsuRenameText(OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold), name_height)
                    {
                        Text = Component.Name,
                        Committed = name => rename(Component, name),
                    },
                },
            };

            TooltipText = Component.SourceSkin is string source
                ? $"{LibraryFileMatcher.TitleOf(Component.Type)} from {source}. Click to place it on this skin"
                : $"{LibraryFileMatcher.TitleOf(Component.Type)}. Click to place it on this skin";
        }

        private Drawable createPicture()
        {
            switch (Component.Type)
            {
                case LibraryComponentType.SoundSet:
                    return new SpriteIcon
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(32),
                        Icon = FontAwesome.Solid.VolumeUp,
                        Colour = RitsuCollectionStyle.SecondaryText,
                    };

                case LibraryComponentType.ScoreFont:
                case LibraryComponentType.ComboFont:
                case LibraryComponentType.HitCircleNumbers:
                    return new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Children = new[] { "0", "1", "2", "3" }.Select(glyph => new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Width = 0.25f,
                            Child = layerSprite(glyph),
                        }).ToArray(),
                    };

                default:
                    return new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children = LibraryComponentLayers.For(Component.Type).Select(layerSprite).ToArray(),
                    };
            }
        }

        /// <summary>A layer's image (its first frame for an animation), fitted to the picture. Empty when the component lacks it.</summary>
        private Drawable layerSprite(string layer)
        {
            string? framePrefix = SkinRetouchResolver.AnimationPrefix(layer);
            string[] candidates = framePrefix == null
                ? new[] { layer, layer + "@2x" }
                : new[] { framePrefix + "0", framePrefix + "0@2x", layer, layer + "@2x" };

            string? file = candidates.Select(name => Component.Files.GetValueOrDefault(name)).FirstOrDefault(f => f != null);

            if (file == null || textures.Get($"{Component.ID}/{file}") is not Texture texture)
                return Empty();

            return new Sprite
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both,
                FillMode = FillMode.Fit,
                Texture = texture,
            };
        }

        protected override bool OnDoubleClick(DoubleClickEvent e)
        {
            if (!NameText.ReceivePositionalInputAt(e.ScreenSpaceMousePosition))
                return base.OnDoubleClick(e);

            NameText.BeginEdit();
            return true;
        }

        protected override bool OnClick(ClickEvent e)
        {
            // A click on the name starts nothing: it may be the first half of a rename.
            if (NameText.Editing || NameText.ReceivePositionalInputAt(e.ScreenSpaceMousePosition))
                return true;

            return base.OnClick(e);
        }

        public MenuItem[] ContextMenuItems => new MenuItem[]
        {
            new OsuMenuItem("Place", MenuItemType.Highlighted, () => place(Component)),
            new OsuMenuItem("Rename", MenuItemType.Standard, () => NameText.BeginEdit()),
            new OsuMenuItem("Delete", MenuItemType.Destructive, () => delete(Component)),
        };

        protected override bool OnHover(HoverEvent e)
        {
            background.FadeColour(RitsuCollectionStyle.Control, 150, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.FadeColour(RitsuCollectionStyle.Raised, 150, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }
}
