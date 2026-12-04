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
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: one skin in the Skin Workshop library: the element as that skin draws it, and the skin's name. Its files are read only when
    /// the tile scrolls into view. A click places the element on the skin being retouched.
    /// </summary>
    public partial class WorkshopSkinTile : OsuClickableContainer, IHasContextMenu
    {
        public const float PICTURE_SIZE = 96;

        private const float name_height = 20;
        private const float padding = 6;

        public readonly WorkshopSkinEntry Entry;

        /// <summary>Whether this is the skin being retouched.</summary>
        public readonly bool IsEditedSkin;

        /// <summary>Whether the tile has read its skin's files.</summary>
        public bool Loaded { get; private set; }

        /// <summary>Whether the skin had anything to draw for the element.</summary>
        public bool HasPicture { get; private set; }

        private readonly LibraryComponentType type;
        private readonly Func<WorkshopSkinEntry, LibraryComponentType, WorkshopElementRead> read;
        private readonly Action<WorkshopSkinEntry> place;

        private Box background = null!;

        public WorkshopSkinTile(WorkshopSkinEntry entry, LibraryComponentType type, bool isEditedSkin,
                                Func<WorkshopSkinEntry, LibraryComponentType, WorkshopElementRead> read, Action<WorkshopSkinEntry> place)
        {
            Entry = entry;
            IsEditedSkin = isEditedSkin;
            this.type = type;
            this.read = read;
            this.place = place;

            Size = new Vector2(PICTURE_SIZE + padding * 2, PICTURE_SIZE + padding * 2 + name_height);
            Action = () => place(Entry);
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            Masking = true;
            CornerRadius = 6;

            if (IsEditedSkin)
            {
                BorderThickness = 2;
                BorderColour = colours.Pink1;
            }

            DelayedLoadWrapper picture;

            Children = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                new Container
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Y = padding,
                    Size = new Vector2(PICTURE_SIZE),
                    Child = picture = new DelayedLoadWrapper(() => new Picture(type, () => read(Entry, type)), 50)
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                },
                new TruncatingSpriteText
                {
                    Anchor = Anchor.BottomCentre,
                    Origin = Anchor.BottomCentre,
                    RelativeSizeAxes = Axes.X,
                    Padding = new MarginPadding { Horizontal = padding },
                    Y = -4,
                    Text = Entry.Name,
                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                    Colour = IsEditedSkin ? colours.Pink1 : RitsuCollectionStyle.SecondaryText,
                },
            };

            picture.DelayedLoadComplete += content =>
            {
                HasPicture = ((Picture)content).HasContent;
                Loaded = true;
                content.FadeInFromZero(200, Easing.OutQuint);
            };

            TooltipText = IsEditedSkin
                ? $"{Entry.Name} (the skin you are retouching, as saved). Click to place its {LibraryComponentLayers.TitleOf(type).ToLowerInvariant()}"
                : $"{Entry.Name}. Click to place its {LibraryComponentLayers.TitleOf(type).ToLowerInvariant()} on this skin";
        }

        public virtual MenuItem[] ContextMenuItems => new MenuItem[]
        {
            new OsuMenuItem("Place", MenuItemType.Highlighted, () => place(Entry)),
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

        /// <summary>The element's layers stacked in drawing order; fonts show <c>0123</c>, sound sets a speaker. Reads off the update thread.</summary>
        private partial class Picture : CompositeDrawable
        {
            public bool HasContent { get; private set; }

            private readonly LibraryComponentType type;
            private readonly Func<WorkshopElementRead> read;

            public Picture(LibraryComponentType type, Func<WorkshopElementRead> read)
            {
                this.type = type;
                this.read = read;
                RelativeSizeAxes = Axes.Both;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                var element = read();

                switch (type)
                {
                    case LibraryComponentType.SoundSet:
                        HasContent = element.Files.Count > 0;
                        InternalChild = new SpriteIcon
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Size = new Vector2(36),
                            Icon = FontAwesome.Solid.VolumeUp,
                            Colour = RitsuCollectionStyle.SecondaryText,
                            Alpha = HasContent ? 1 : 0.3f,
                        };
                        return;

                    case LibraryComponentType.ScoreFont:
                    case LibraryComponentType.ComboFont:
                    case LibraryComponentType.HitCircleNumbers:
                        var glyphs = new[] { "0", "1", "2", "3" }.Select(glyph => layerSprite(element, glyph)).ToArray();
                        HasContent = glyphs.Any(g => g != null);
                        InternalChild = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Children = glyphs.Select(sprite => new Container
                            {
                                RelativeSizeAxes = Axes.Both,
                                Width = 0.25f,
                                Child = sprite ?? Empty(),
                            }).ToArray(),
                        };
                        return;

                    default:
                        var layers = LibraryComponentLayers.For(type).Select(layer => layerSprite(element, layer)).Where(s => s != null).ToArray();
                        HasContent = layers.Length > 0;
                        InternalChildren = layers!;
                        return;
                }
            }

            /// <summary>A layer's image (its first frame for an animation), fitted to the picture, or null when the skin lacks it.</summary>
            private static Sprite? layerSprite(WorkshopElementRead element, string layer)
            {
                string? framePrefix = SkinRetouchResolver.AnimationPrefix(layer);
                string[] candidates = framePrefix == null
                    ? new[] { layer, layer + "@2x" }
                    : new[] { framePrefix + "0", framePrefix + "0@2x", layer, layer + "@2x" };

                Texture? texture = candidates.Select(name => element.Textures.GetValueOrDefault(name)).FirstOrDefault(t => t != null);

                if (texture == null)
                    return null;

                return new Sprite
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both,
                    FillMode = FillMode.Fit,
                    Texture = texture,
                };
            }
        }
    }
}
