// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Textures;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Skinning;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>An element read from a skin for the library: its files and skin.ini values, and textures for its picture.</summary>
    public class WorkshopElementRead
    {
        public static readonly WorkshopElementRead EMPTY = new WorkshopElementRead(new Dictionary<string, byte[]>(), new Dictionary<string, string>(),
            new Dictionary<string, Texture>());

        /// <summary><c>&lt;layer&gt;[@2x].&lt;extension&gt;</c> → content, as <see cref="SkinComponentReader.Read"/> gives them.</summary>
        public readonly IReadOnlyDictionary<string, byte[]> Files;

        public readonly IReadOnlyDictionary<string, string> Config;

        /// <summary>Image files by name without extension (<c>hitcircle@2x</c>, <c>sliderb0</c>, <c>0</c> for a glyph).</summary>
        public readonly IReadOnlyDictionary<string, Texture> Textures;

        /// <summary>
        /// Ritsu: the visible part of each texture (<see cref="LibraryPictureFrame.VisibleArea"/>), null for a fully transparent one.
        /// A texture missing here is taken as fully visible.
        /// </summary>
        public readonly IReadOnlyDictionary<string, RectangleF?> VisibleAreas;

        private IReadOnlyDictionary<string, string>? layers;

        /// <summary>Ritsu: each layer (its name without resolution or extension) and a hash of the file drawn for it, the high resolution one first.</summary>
        public IReadOnlyDictionary<string, string> Layers => layers ??= LayersOf(Files);

        public static IReadOnlyDictionary<string, string> LayersOf(IReadOnlyDictionary<string, byte[]> files)
            => files.Select(f => (Name: Path.GetFileNameWithoutExtension(f.Key), f.Value))
                    .GroupBy(f => f.Name.EndsWith("@2x", StringComparison.Ordinal) ? f.Name[..^3] : f.Name)
                    .ToDictionary(g => g.Key, g => Convert.ToHexString(SHA256.HashData(g.OrderByDescending(f => f.Name.EndsWith("@2x", StringComparison.Ordinal)).First().Value)));

        public WorkshopElementRead(IReadOnlyDictionary<string, byte[]> files, IReadOnlyDictionary<string, string> config, IReadOnlyDictionary<string, Texture> textures,
                                   IReadOnlyDictionary<string, RectangleF?>? visibleAreas = null)
        {
            Files = files;
            Config = config;
            Textures = textures;
            VisibleAreas = visibleAreas ?? new Dictionary<string, RectangleF?>();
        }
    }

    /// <summary>
    /// Ritsu: the centre of the Skin Workshop: for the selected category, one tab per element, and every installed skin that has its own
    /// version of the selected element (<see cref="WorkshopSkinCatalogue"/>), as tiles to place on the skin being retouched with a click.
    /// Tiles read their skin's files when they scroll into view; what was read stays in memory until the workshop closes. Nothing is written
    /// to any skin: placing copies the files into the retouches of the skin being retouched.
    /// </summary>
    public partial class WorkshopLibrary : CompositeDrawable
    {
        public readonly Bindable<WorkshopCategory> Category = new Bindable<WorkshopCategory>();
        public readonly Bindable<WorkshopSkinStyle> Style = new Bindable<WorkshopSkinStyle>();
        public readonly Bindable<Live<SkinInfo>> EditedSkin = new Bindable<Live<SkinInfo>>();
        public readonly Bindable<SkinRetouches> Draft = new Bindable<SkinRetouches>(new SkinRetouches());

        /// <summary>The element shown; one of <see cref="TypesFor"/> the category.</summary>
        public readonly Bindable<LibraryComponentType?> SelectedType = new Bindable<LibraryComponentType?>();

        /// <summary>Filters the skins by name, ignoring case.</summary>
        public readonly Bindable<string> Search = new Bindable<string>(string.Empty);

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private Storage storage { get; set; } = null!;

        [Resolved]
        private IRenderer renderer { get; set; } = null!;

        // What was read, by skin and element, kept until the workshop closes. Evicted entries keep their textures until then too,
        // since a tile may still draw them.
        private readonly Dictionary<(Guid, LibraryComponentType), WorkshopElementRead> cache = new Dictionary<(Guid, LibraryComponentType), WorkshopElementRead>();
        private readonly List<WorkshopElementRead> evicted = new List<WorkshopElementRead>();
        private bool disposed;

        private readonly Dictionary<WorkshopCategory, LibraryComponentType> lastTab = new Dictionary<WorkshopCategory, LibraryComponentType>();

        private FillFlowContainer<TabButton<LibraryComponentType>> tabs = null!;
        private FillFlowContainer<WorkshopSkinTile> grid = null!;
        private OsuTextFlowContainer explanation = null!;
        private int listVersion;

        // What the skin being retouched draws for the selected element, with the draft and as saved: tiles drawing the same are marked.
        private IReadOnlyDictionary<string, string>? currentLayers;
        private IReadOnlyDictionary<string, string>? savedLayers;
        private int markVersion;

        /// <summary>The tiles shown, in order (those the search hides are left out).</summary>
        public IEnumerable<WorkshopSkinTile> Tiles => grid.Where(tile => tile.Alpha > 0);

        internal Drawable Grid => grid;

        public IEnumerable<string> TabTitles => tabs.Select(tab => tab.Title);

        /// <summary>Whether the grid is replaced by the explanation that a skin drawn in code only takes sound sets.</summary>
        public bool ExplanationShown => explanation.Alpha > 0;

        /// <summary>The elements a category's library offers.</summary>
        public static IReadOnlyList<LibraryComponentType> TypesFor(WorkshopCategory category) => category switch
        {
            WorkshopCategory.Circles => new[] { LibraryComponentType.HitCircle, LibraryComponentType.ApproachCircle, LibraryComponentType.HitCircleNumbers },
            WorkshopCategory.Sliders => new[] { LibraryComponentType.SliderBall },
            WorkshopCategory.Spinners => new[] { LibraryComponentType.Spinner },
            WorkshopCategory.Cursor => new[] { LibraryComponentType.Cursor, LibraryComponentType.CursorTrail },
            WorkshopCategory.Elements => new[] { LibraryComponentType.HitJudgements, LibraryComponentType.FollowPoint },
            WorkshopCategory.Sounds => new[] { LibraryComponentType.SoundSet },
            _ => Array.Empty<LibraryComponentType>(),
        };

        [BackgroundDependencyLoader]
        private void load()
        {
            Masking = true;
            CornerRadius = 8;

            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding(12),
                    RowDimensions = new[]
                    {
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(),
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 36,
                                Margin = new MarginPadding { Bottom = 12 },
                                Children = new Drawable[]
                                {
                                    tabs = new FillFlowContainer<TabButton<LibraryComponentType>>
                                    {
                                        AutoSizeAxes = Axes.X,
                                        RelativeSizeAxes = Axes.Y,
                                        Direction = FillDirection.Horizontal,
                                        Spacing = new Vector2(6, 0),
                                    },
                                    new SearchTextBox
                                    {
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight,
                                        Width = 220,
                                        HoldFocus = false,
                                        PlaceholderText = "Search skins",
                                        Current = Search,
                                    },
                                },
                            },
                        },
                        new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.Both,
                                Children = new Drawable[]
                                {
                                    new OsuScrollContainer
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        ScrollbarOverlapsContent = false,
                                        Child = grid = new FillFlowContainer<WorkshopSkinTile>
                                        {
                                            // Ritsu: as wide as the columns that fit, centred, so the space left over is shared by both sides.
                                            Anchor = Anchor.TopCentre,
                                            Origin = Anchor.TopCentre,
                                            AutoSizeAxes = Axes.Y,
                                            Direction = FillDirection.Full,
                                            Spacing = new Vector2(10),
                                        },
                                    },
                                    explanation = new OsuTextFlowContainer(t =>
                                    {
                                        t.Font = OsuFont.GetFont(size: 15);
                                        t.Colour = RitsuCollectionStyle.SecondaryText;
                                    })
                                    {
                                        Anchor = Anchor.Centre,
                                        Origin = Anchor.Centre,
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Padding = new MarginPadding { Horizontal = 40 },
                                        TextAnchor = Anchor.TopCentre,
                                        Text = "This skin draws these elements itself: only sound sets can be placed on it.",
                                        Alpha = 0,
                                    },
                                },
                            },
                        },
                    },
                },
            };
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            if (grid.Parent is not Drawable content)
                return;

            float spacing = grid.Spacing.X;
            int columns = Math.Max(1, (int)((content.DrawWidth + spacing) / (WorkshopSkinTile.WIDTH + spacing)));
            grid.Width = columns * (WorkshopSkinTile.WIDTH + spacing) - spacing;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            skins.RetouchStore.Saved += onRetouchesSaved;

            Category.BindValueChanged(_ => updateTabs(), true);
            SelectedType.BindValueChanged(type =>
            {
                if (type.NewValue is LibraryComponentType chosen && TypesFor(Category.Value).Contains(chosen))
                    lastTab[Category.Value] = chosen;

                foreach (var tab in tabs)
                    tab.Active = tab.Key == type.NewValue;

                reloadList();
            });
            Style.BindValueChanged(_ => reloadList());
            EditedSkin.BindValueChanged(_ => reloadList());
            Draft.BindValueChanged(_ => queueMarks());
            Search.BindValueChanged(_ => applySearch());
            reloadList();
        }

        private void updateTabs()
        {
            var types = TypesFor(Category.Value);
            tabs.ChildrenEnumerable = types.Select(type => new TabButton<LibraryComponentType>(type, LibraryComponentLayers.TitleOf(type)) { Action = () => SelectedType.Value = type });
            SelectedType.Value = lastTab.TryGetValue(Category.Value, out var remembered) ? remembered : types.FirstOrDefault();

            foreach (var tab in tabs)
                tab.Active = tab.Key == SelectedType.Value;
        }

        /// <summary>Lists the skins for the selected element, off the update thread, then shows them.</summary>
        private void reloadList()
        {
            if (!IsLoaded)
                return;

            queueMarks();

            int version = ++listVersion;
            grid.Clear();

            bool codeDrawn = Style.Value != WorkshopSkinStyle.Legacy && SelectedType.Value != LibraryComponentType.SoundSet;
            explanation.Alpha = codeDrawn ? 1 : 0;

            if (codeDrawn || SelectedType.Value is not LibraryComponentType type)
                return;

            Guid? edited = EditedSkin.Value?.ID;

            Task.Run(() => WorkshopSkinCatalogue.For(type, skins)).ContinueWith(task => Schedule(() =>
            {
                if (version != listVersion || disposed)
                    return;

                if (task.Exception != null)
                {
                    Logger.Error(task.Exception, "Ritsu: could not list the skins for the workshop library.");
                    return;
                }

                grid.ChildrenEnumerable = task.GetResultSafely().Select(entry => new WorkshopSkinTile(entry, type, entry.Skin.ID == edited, Read, Place, markTile));
                applySearch();
            }));
        }

        private void queueMarks() => Scheduler.AddOnce(updateMarks);

        // Reads what the skin being retouched draws now (with the draft) and as saved, off the update thread, then marks the tiles.
        private void updateMarks()
        {
            int version = ++markVersion;

            if (SelectedType.Value is not LibraryComponentType type || EditedSkin.Value is not Live<SkinInfo> target)
            {
                currentLayers = savedLayers = null;
                applyMarks();
                return;
            }

            var draft = Draft.Value.Clone();

            Task.Run(() =>
            {
                var info = target.PerformRead(s => s.Detach());
                var current = WorkshopElementRead.LayersOf(new SkinComponentReader(info, draft, skins, storage).Read(type).Files);
                var saved = WorkshopElementRead.LayersOf(new SkinComponentReader(info, skins.RetouchStore.Load(info.ID), skins, storage).Read(type).Files);
                return (current, saved);
            }).ContinueWith(task => Schedule(() =>
            {
                if (version != markVersion || disposed)
                    return;

                if (task.Exception != null)
                {
                    Logger.Error(task.Exception, "Ritsu: could not read the element of the skin being retouched for the workshop library.");
                    return;
                }

                (currentLayers, savedLayers) = task.GetResultSafely();
                applyMarks();
            }));
        }

        private void applyMarks()
        {
            foreach (var tile in grid)
                markTile(tile);
        }

        // A tile is current when every layer it brings is what the skin draws now; saved, when it is what the saved retouches draw instead.
        private void markTile(WorkshopSkinTile tile)
        {
            if (!tile.Loaded || SelectedType.Value is not LibraryComponentType type)
            {
                tile.Mark = WorkshopTileMark.None;
                return;
            }

            var layers = Read(tile.Entry, type).Layers;
            tile.Mark = drawsAll(currentLayers, layers) ? WorkshopTileMark.Current
                : drawsAll(savedLayers, layers) ? WorkshopTileMark.Saved
                : WorkshopTileMark.None;
        }

        private static bool drawsAll(IReadOnlyDictionary<string, string>? drawn, IReadOnlyDictionary<string, string> layers)
            => drawn != null && layers.Count > 0 && layers.All(layer => drawn.TryGetValue(layer.Key, out string? hash) && hash == layer.Value);

        private void applySearch()
        {
            string search = Search.Value.Trim();

            foreach (var tile in grid)
                tile.Alpha = search.Length == 0 || tile.Entry.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        private void onRetouchesSaved(Guid skinId) => Schedule(() =>
        {
            // The saved state is what a tile shows: read that skin again.
            lock (cache)
            {
                foreach (var key in cache.Keys.Where(k => k.Item1 == skinId).ToList())
                {
                    evicted.Add(cache[key]);
                    cache.Remove(key);
                }
            }

            reloadList();
        });

        /// <summary>
        /// The element as <paramref name="entry"/>'s skin draws it with its saved retouches. Safe off the update thread; an unreadable skin gives an
        /// empty read.
        /// </summary>
        public WorkshopElementRead Read(WorkshopSkinEntry entry, LibraryComponentType type)
        {
            lock (cache)
            {
                if (cache.TryGetValue((entry.Skin.ID, type), out var cached))
                    return cached;
            }

            WorkshopElementRead result;

            try
            {
                var info = entry.Skin.PerformRead(s => s.Detach());
                var (files, config) = new SkinComponentReader(info, skins.RetouchStore.Load(info.ID), skins, storage).Read(type);
                var visibleAreas = new Dictionary<string, RectangleF?>();
                result = new WorkshopElementRead(files, config, createTextures(files, visibleAreas, LibraryComponentLayers.FramedAsCursor(type)), visibleAreas);
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Ritsu: could not read the {LibraryComponentLayers.TitleOf(type).ToLowerInvariant()} of {entry.Name}.");
                result = WorkshopElementRead.EMPTY;
            }

            lock (cache)
            {
                if (disposed)
                {
                    disposeTextures(result);
                    return WorkshopElementRead.EMPTY;
                }

                // Another tile may have read it meanwhile: keep the first.
                if (cache.TryGetValue((entry.Skin.ID, type), out var raced))
                {
                    disposeTextures(result);
                    return raced;
                }

                cache[(entry.Skin.ID, type)] = result;
                return result;
            }
        }

        /// <summary>Places the selected element of <paramref name="entry"/>'s skin on the draft.</summary>
        public void Place(WorkshopSkinEntry entry)
        {
            if (SelectedType.Value is not LibraryComponentType type || EditedSkin.Value is not Live<SkinInfo> target)
                return;

            var element = Read(entry, type);

            if (element.Files.Count == 0)
                return;

            try
            {
                using var targetSkin = target.PerformRead(info => skins.GetSkin(info, new SkinRetouches()));
                var copy = Draft.Value.Clone();
                LibraryPlacement.Place(type, element.Files, element.Config, skins.RetouchStore, target.ID, targetSkin, copy);
                Draft.Value = copy;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Logger.Error(e, $"Ritsu: could not place the {LibraryComponentLayers.TitleOf(type).ToLowerInvariant()} of {entry.Name}.");
            }
        }

        private IReadOnlyDictionary<string, Texture> createTextures(IReadOnlyDictionary<string, byte[]> files, Dictionary<string, RectangleF?> visibleAreas, bool opaque)
        {
            var textures = new Dictionary<string, Texture>();

            foreach (var (file, content) in files)
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                if (extension != ".png" && extension != ".jpg")
                    continue;

                try
                {
                    var upload = new TextureUpload(new MemoryStream(content));
                    // Read before the upload hands its pixels to the texture.
                    var visible = LibraryPictureFrame.VisibleArea(upload.Data, upload.Width, upload.Height, opaque);
                    var texture = renderer.CreateTexture(upload.Width, upload.Height);
                    texture.SetData(upload);
                    textures[Path.GetFileNameWithoutExtension(file)] = texture;
                    visibleAreas[Path.GetFileNameWithoutExtension(file)] = visible;
                }
                catch (Exception e)
                {
                    // A broken image draws nothing; the others still do.
                    Logger.Log($"Ritsu: could not decode {file} for the workshop library: {e.Message}");
                }
            }

            return textures;
        }

        private static void disposeTextures(WorkshopElementRead element)
        {
            foreach (var texture in element.Textures.Values)
                texture.Dispose();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (skins.IsNotNull())
                skins.RetouchStore.Saved -= onRetouchesSaved;

            lock (cache)
            {
                disposed = true;

                foreach (var element in cache.Values.Concat(evicted))
                    disposeTextures(element);

                cache.Clear();
                evicted.Clear();
            }

            base.Dispose(isDisposing);
        }

        /// <summary>One tab, sheared like the workshop headers (also the interface library's).</summary>
        internal partial class TabButton<T> : OsuClickableContainer
            where T : struct
        {
            public readonly T Key;
            public readonly string Title;

            private Box background = null!;
            private Box underline = null!;
            private OsuSpriteText text = null!;
            private bool active;

            private readonly bool compact;

            /// <param name="compact">Fills the width it is given (tabs sharing a row), with a smaller title cut with "…" when too narrow.</param>
            public TabButton(T key, string title, bool compact = false)
            {
                Key = key;
                Title = title;
                this.compact = compact;

                if (compact)
                    RelativeSizeAxes = Axes.Both;
                else
                {
                    AutoSizeAxes = Axes.X;
                    RelativeSizeAxes = Axes.Y;
                }
            }

            protected override void Update()
            {
                base.Update();

                if (compact)
                    text.MaxWidth = Math.Max(0, DrawWidth - 16);
            }

            [BackgroundDependencyLoader]
            private void load(OsuColour colours)
            {
                Masking = true;
                CornerRadius = 6;
                Shear = OsuGame.SHEAR;

                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                    underline = new Box
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        RelativeSizeAxes = Axes.X,
                        Height = 3,
                        Colour = colours.Pink1,
                        Alpha = 0,
                    },
                    text = (compact ? new TruncatingSpriteText() : new OsuSpriteText()).With(t =>
                    {
                        t.Anchor = Anchor.Centre;
                        t.Origin = Anchor.Centre;
                        t.Shear = -OsuGame.SHEAR;
                        t.Text = Title;
                        t.Font = OsuFont.GetFont(size: compact ? 13 : 14, weight: FontWeight.SemiBold);
                        t.Margin = new MarginPadding { Horizontal = compact ? 0 : 18 };
                    }),
                };

                updateState();
            }

            public bool Active
            {
                get => active;
                set
                {
                    active = value;
                    if (IsLoaded)
                        updateState();
                }
            }

            private void updateState()
            {
                background.Colour = active ? RitsuCollectionStyle.Control : RitsuCollectionStyle.Raised;
                underline.Alpha = active ? 1 : 0;
                text.Colour = active ? Colour4.White : RitsuCollectionStyle.SecondaryText;
            }
        }
    }
}
