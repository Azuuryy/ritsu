// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Sample;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.IO.Stores;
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
    /// <summary>Ritsu: how a library tile relates to the skin being retouched.</summary>
    public enum WorkshopTileMark
    {
        None,

        /// <summary>The skin draws this tile's element now, with the unsaved changes.</summary>
        Current,

        /// <summary>The saved retouches draw this tile's element, but the unsaved changes draw another.</summary>
        Saved,
    }

    /// <summary>
    /// Ritsu: one skin in the Skin Workshop library: the element as that skin draws it, and the skin's name. Its files are read only when
    /// the tile scrolls into view. A click places the element on the skin being retouched; a sound set plays its hit sound on hover.
    /// </summary>
    public partial class WorkshopSkinTile : OsuClickableContainer, IHasContextMenu
    {
        public const float PICTURE_SIZE = 96;

        private const float name_height = 20;
        private const float padding = 6;

        /// <summary>The tile's width.</summary>
        public const float WIDTH = PICTURE_SIZE + padding * 2;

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
        private readonly Action<WorkshopSkinTile>? loaded;
        private WorkshopTileMark mark;
        private OsuColour colours = null!;

        /// <summary>Ritsu: drawn as a pink border when current, a blue one when saved.</summary>
        public WorkshopTileMark Mark
        {
            get => mark;
            set
            {
                if (mark == value)
                    return;

                mark = value;
                updateMark();
            }
        }

        /// <summary>The sound played to preview a sound set.</summary>
        private const string preview_sample = "normal-hitnormal";

        [Resolved]
        private AudioManager audio { get; set; } = null!;

        private Box background = null!;
        private ISampleStore? previewSamples;

        public WorkshopSkinTile(WorkshopSkinEntry entry, LibraryComponentType type, bool isEditedSkin,
                                Func<WorkshopSkinEntry, LibraryComponentType, WorkshopElementRead> read, Action<WorkshopSkinEntry> place,
                                Action<WorkshopSkinTile>? loaded = null)
        {
            this.loaded = loaded;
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
            this.colours = colours;
            Masking = true;
            CornerRadius = 6;
            updateMark();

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
                loaded?.Invoke(this);
            };

            TooltipText = IsEditedSkin
                ? $"{Entry.Name} (the skin you are retouching, as saved). Click to place its {LibraryComponentLayers.TitleOf(type).ToLowerInvariant()}"
                : $"{Entry.Name}. Click to place its {LibraryComponentLayers.TitleOf(type).ToLowerInvariant()} on this skin";
        }

        private void updateMark()
        {
            if (colours == null)
                return;

            BorderThickness = mark == WorkshopTileMark.None ? 0 : 2;
            BorderColour = mark == WorkshopTileMark.Saved ? colours.Blue1 : colours.Pink1;
        }

        public virtual MenuItem[] ContextMenuItems => type == LibraryComponentType.SoundSet
            ? new MenuItem[]
            {
                new OsuMenuItem("Place", MenuItemType.Highlighted, () => place(Entry)),
                new OsuMenuItem("Play", MenuItemType.Standard, PlayPreview),
            }
            : new MenuItem[]
            {
                new OsuMenuItem("Place", MenuItemType.Highlighted, () => place(Entry)),
            };

        /// <summary>
        /// Plays the sound set's <c>normal-hitnormal</c>, as read for this tile (the skin's own, else the default one), from memory.
        /// Does nothing for other elements or when the set has no such sound.
        /// </summary>
        public void PlayPreview()
        {
            if (type != LibraryComponentType.SoundSet)
                return;

            var element = read(Entry, type);
            string? file = element.Files.Keys.FirstOrDefault(name => Path.GetFileNameWithoutExtension(name).Equals(preview_sample, StringComparison.OrdinalIgnoreCase));

            if (file == null)
                return;

            previewSamples ??= audio.GetSampleStore(new MemoryByteStore(element.Files));
            previewSamples.Get(file)?.Play();
        }

        protected override bool OnHover(HoverEvent e)
        {
            background.FadeColour(RitsuCollectionStyle.Control, 150, Easing.OutQuint);

            // The files are read once the tile is on screen; until then hovering stays silent rather than reading on the update thread.
            if (type == LibraryComponentType.SoundSet && Loaded)
                PlayPreview();

            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.FadeColour(RitsuCollectionStyle.Raised, 150, Easing.OutQuint);
            base.OnHoverLost(e);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            previewSamples?.Dispose();
        }

        /// <summary>A sound set's read files, served to a sample store by file name. Never touches the disk.</summary>
        internal class MemoryByteStore : IResourceStore<byte[]>
        {
            private readonly IReadOnlyDictionary<string, byte[]> files;

            public MemoryByteStore(IReadOnlyDictionary<string, byte[]> files)
            {
                this.files = files;
            }

            public byte[] Get(string name) => files.GetValueOrDefault(name)!;

            public Task<byte[]> GetAsync(string name, CancellationToken cancellationToken = default) => Task.FromResult(Get(name));

            public Stream? GetStream(string name) => files.TryGetValue(name, out byte[]? content) ? new MemoryStream(content, false) : null;

            public IEnumerable<string> GetAvailableResources() => files.Keys;

            public void Dispose()
            {
            }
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
                        var glyphs = new[] { "0", "1", "2", "3" }.Select(glyph => framed(element, new[] { glyph })).ToArray();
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
                        var picture = framed(element, LibraryComponentLayers.For(type), LibraryComponentLayers.FramedAsCursor(type));
                        HasContent = picture != null;
                        InternalChild = picture ?? Empty();
                        return;
                }
            }

            /// <summary>
            /// Ritsu: the layers' images (the first frame of an animation), drawn centred on each other at their own sizes and framed on their
            /// visible parts, so transparent margins neither shrink nor shift the picture; null when the skin lacks them or they draw nothing.
            /// </summary>
            private static Drawable? framed(WorkshopElementRead element, IEnumerable<string> layers, bool asCursor = false)
            {
                var parts = new List<(Texture Texture, Vector2 Size, RectangleF Visible)>();

                foreach (string layer in layers)
                {
                    string? framePrefix = SkinRetouchResolver.AnimationPrefix(layer);
                    string[] candidates = framePrefix == null
                        ? new[] { layer, layer + "@2x" }
                        : new[] { framePrefix + "0", framePrefix + "0@2x", layer, layer + "@2x" };

                    string? name = candidates.FirstOrDefault(element.Textures.ContainsKey);

                    if (name == null)
                        continue;

                    var texture = element.Textures[name];

                    // A fully transparent image (often a skin's way to hide an element) draws nothing.
                    if (element.VisibleAreas.TryGetValue(name, out var visible) && visible == null)
                        continue;

                    // @2x images are drawn at half their pixel size in game.
                    float scale = name.EndsWith(@"@2x", StringComparison.Ordinal) ? 0.5f : 1;
                    parts.Add((texture, new Vector2(texture.Width, texture.Height) * scale, visible ?? new RectangleF(0, 0, 1, 1)));
                }

                if (LibraryPictureFrame.Frame(parts.Select(p => (p.Size, p.Visible))) is not RectangleF frame || frame.Width <= 0 || frame.Height <= 0)
                    return null;

                var container = new Container
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both,
                    FillMode = FillMode.Fit,
                    FillAspectRatio = frame.Width / frame.Height,
                    Children = parts.Select(part => new Sprite
                    {
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        RelativePositionAxes = Axes.Both,
                        Size = Vector2.Divide(part.Size, frame.Size),
                        // The layers' shared centre, within the frame.
                        Position = Vector2.Divide(-frame.TopLeft, frame.Size),
                        Texture = part.Texture,
                    }).ToArray(),
                };

                if (asCursor)
                {
                    // A cursor keeps an absolute size: framed to 64 px, never past what its least detailed layer's pixels allow.
                    float pixelsPerUnit = parts.Min(part => part.Texture.Width / part.Size.X);
                    container.RelativeSizeAxes = Axes.None;
                    container.FillMode = FillMode.Stretch;
                    container.Size = frame.Size * LibraryPictureFrame.CursorScale(frame, pixelsPerUnit);
                }

                return container;
            }
        }
    }
}
