// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Collections;
using osu.Game.Extensions;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Screens.InterfaceWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Library;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the Gameplay category's library. One tab per kind of interface element; each lists the generic components (drawn by the active skin),
    /// then the code-drawn skins' own, then every legacy skin's version, placed as a copied <see cref="RitsuSkinPiece"/>.
    /// </summary>
    public partial class WorkshopComponentLibrary : CompositeDrawable
    {
        public event Action<WorkshopInterfaceEntry>? Picked;

        /// <summary>The tab shown. The editor keeps it while the workshop is open.</summary>
        public readonly Bindable<WorkshopInterfaceTab> SelectedTab = new Bindable<WorkshopInterfaceTab>();

        /// <summary>The selected element's key (<see cref="KeyOf(Drawable, RitsuInterfacePieceStore?)"/>): the tile with the same key is marked.</summary>
        public readonly Bindable<string?> MarkedKey = new Bindable<string?>();

        /// <summary>Filters the tiles by name, ignoring case.</summary>
        public readonly Bindable<string> Search = new Bindable<string>(string.Empty);

        /// <summary>The tiles shown, in order (those the search hides are left out).</summary>
        public IEnumerable<EntryTile> Tiles => grid.Where(tile => tile.Alpha > 0);

        public IEnumerable<string> TabTitles => tabs.Select(tab => tab.Title);

        /// <summary>The tab buttons, in order (tests).</summary>
        internal IReadOnlyList<Drawable> TabButtons => tabs;

        internal Drawable SearchBox => searchBox;

        private const float search_width = 160;

        /// <summary>Whether the selected tab's entries are listed.</summary>
        public bool Listed { get; private set; }

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private readonly SkinnableContainer dependencySource;
        private readonly IReadOnlyList<MainComponentEntry>? mainComponents;
        private readonly WorkshopInterfaceTab[] shownTabs;
        private readonly List<Type> available = new List<Type>();
        private readonly List<WorkshopLibrary.TabButton<WorkshopInterfaceTab>> tabs = new List<WorkshopLibrary.TabButton<WorkshopInterfaceTab>>();
        private SearchTextBox searchBox = null!;
        private FillFlowContainer<EntryTile> grid = null!;
        private int listVersion;

        /// <param name="mainComponents">Ritsu: the screen's own components, listed in a Components tab instead of the gameplay tabs (Interface Workshop, part 1a).</param>
        public WorkshopComponentLibrary(SkinnableContainer dependencySource, IReadOnlyList<MainComponentEntry>? mainComponents = null)
        {
            this.dependencySource = dependencySource;
            this.mainComponents = mainComponents;
            shownTabs = mainComponents != null
                ? new[] { WorkshopInterfaceTab.Components }
                : Enum.GetValues<WorkshopInterfaceTab>().Where(t => t != WorkshopInterfaceTab.Components).ToArray();
            RelativeSizeAxes = Axes.Both;
        }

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
                    RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize), new Dimension() },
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
                                    // All the tabs share the row left of the search, equally, so none slides under it.
                                    new GridContainer
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Padding = new MarginPadding { Right = search_width + 10 },
                                        ColumnDimensions = shownTabs.Select(_ => new Dimension()).ToArray(),
                                        Content = new[] { shownTabs.Select(createTab).ToArray() },
                                    },
                                    searchBox = new SearchTextBox
                                    {
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight,
                                        Width = search_width,
                                        HoldFocus = false,
                                        PlaceholderText = "Search",
                                        Current = Search,
                                    },
                                },
                            },
                        },
                        new Drawable[]
                        {
                            new OsuScrollContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                ScrollbarOverlapsContent = false,
                                Child = grid = new FillFlowContainer<EntryTile>
                                {
                                    Anchor = Anchor.TopCentre,
                                    Origin = Anchor.TopCentre,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Full,
                                    Spacing = new Vector2(10),
                                },
                            },
                        },
                    },
                },
            };

            // The same components the in-game toolbox offers for this screen.
            var ruleset = dependencySource.Lookup.Ruleset;
            IEnumerable<Type> types = SerialisedDrawableInfo.GetAllToriiSkinComponents(ruleset);

            if (ruleset != null)
                types = types.Concat(SerialisedDrawableInfo.GetAllAvailableDrawables(ruleset));

            foreach (var type in types.Concat(SerialisedDrawableInfo.GetAllAvailableDrawables()).Distinct())
                SkinComponentToolbox.TryAddComponent(type, component => available.Add(component.GetType()));
        }

        private Drawable createTab(WorkshopInterfaceTab tab)
        {
            var button = new WorkshopLibrary.TabButton<WorkshopInterfaceTab>(tab, WorkshopInterfaceCatalogue.Title(tab), compact: true)
            {
                Action = () => SelectedTab.Value = tab,
            };
            tabs.Add(button);

            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Right = 4 },
                Child = button,
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            SelectedTab.BindValueChanged(t =>
            {
                if (!shownTabs.Contains(t.NewValue))
                    SelectedTab.Value = shownTabs[0];
                else
                    reloadList();
            }, true);
            MarkedKey.BindValueChanged(_ => applyMarks());
            Search.BindValueChanged(_ => applySearch());
        }

        /// <summary>Lists the tab's entries off the update thread (code-drawn skins build their default HUD to read it), then shows them.</summary>
        private void reloadList()
        {
            foreach (var button in tabs)
                button.Active = button.Key == SelectedTab.Value;

            int version = ++listVersion;
            var tab = SelectedTab.Value;
            var types = available.ToArray();

            Listed = false;
            grid.Clear();

            if (tab == WorkshopInterfaceTab.Components)
            {
                grid.ChildrenEnumerable = (mainComponents ?? Array.Empty<MainComponentEntry>()).Select(entry => new EntryTile(entry, dependencySource, pick));
                Listed = true;
                applyMarks();
                applySearch();
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    return WorkshopInterfaceCatalogue.EntriesFor(tab, types, skins);
                }
                catch (Exception e)
                {
                    Logger.Error(e, "Ritsu: could not list the interface library.");
                    return Array.Empty<WorkshopInterfaceEntry>();
                }
            }).ContinueWith(task => Schedule(() =>
            {
                if (version != listVersion)
                    return;

                grid.ChildrenEnumerable = task.GetResultSafely().Select(entry => new EntryTile(entry, dependencySource, pick));
                Listed = true;
                applyMarks();
                applySearch();
            }));
        }

        private void pick(WorkshopInterfaceEntry entry) => Picked?.Invoke(entry);

        private void applyMarks()
        {
            foreach (var tile in grid)
                tile.Marked = MarkedKey.Value != null && tile.Key == MarkedKey.Value;
        }

        private void applySearch()
        {
            string query = Search.Value.Trim();

            foreach (var tile in grid)
                tile.Alpha = tile.Entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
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

        #region Keys

        /// <summary>
        /// What marks a placed element's tile: the source skin and image set of a piece, else the type and settings.
        /// </summary>
        public static string KeyOf(Drawable element, RitsuInterfacePieceStore? pieces)
        {
            if (element is RitsuMainComponent frame)
                return mainKey(frame.ComponentID.Value, frame.Version.Value);

            if (element is RitsuSkinPiece piece)
            {
                var record = pieces?.Get(piece.PieceID.Value);
                return record == null ? $"piece:{piece.PieceID.Value}" : pieceKey(record.SourceSkinID, record.ImageSet);
            }

            return typeKey(element.GetType(), element.CreateSerialisedInfo().Settings);
        }

        public static string KeyOf(WorkshopInterfaceEntry entry)
        {
            switch (entry)
            {
                case LegacyEntry legacy:
                    return pieceKey(legacy.Skin.Skin.ID, legacy.ImageSet);

                case MainComponentEntry main:
                    return mainKey(main.ComponentID, main.Version);

                case CodeEntry code:
                    return typeKey(code.Info.Type, code.Info.Settings);

                case GenericEntry generic:
                    try
                    {
                        return typeKey(generic.Component, ((Drawable)Activator.CreateInstance(generic.Component)!).CreateSerialisedInfo().Settings);
                    }
                    catch
                    {
                        return typeKey(generic.Component, new Dictionary<string, object>());
                    }

                default:
                    return string.Empty;
            }
        }

        private static string pieceKey(Guid skin, LibraryComponentType imageSet) => $"piece:{skin}:{imageSet}";

        private static string mainKey(string componentID, RitsuComponentVersion version) => $"main:{componentID}:{version}";

        private static string typeKey(Type type, Dictionary<string, object> settings) => $"type:{type.FullName}:{JsonConvert.SerializeObject(settings)}";

        #endregion

        /// <summary>A tile: the entry's picture and name. Pictures are made when the tile scrolls into view.</summary>
        public partial class EntryTile : OsuClickableContainer
        {
            private const float padding = 6;
            private const float name_height = 20;

            public readonly WorkshopInterfaceEntry Entry;

            /// <summary>What the tile places: the component type.</summary>
            public Type ComponentType { get; }

            public string Key { get; }

            private bool marked;

            /// <summary>Drawn as a pink border: the selected element is this tile's.</summary>
            public bool Marked
            {
                get => marked;
                set
                {
                    marked = value;
                    BorderThickness = value ? 2 : 0;
                }
            }

            private readonly Box background;

            private KeptPicture? kept;

            /// <summary>Ritsu: whether the tile shows a picture taken earlier (part 2c, tests).</summary>
            internal bool ShowsKeptPicture => kept?.Shown == true;

            internal EntryTile(WorkshopInterfaceEntry entry, SkinnableContainer dependencySource, Action<WorkshopInterfaceEntry> pick)
            {
                Entry = entry;
                ComponentType = entry switch
                {
                    GenericEntry generic => generic.Component,
                    CodeEntry code => code.Info.Type,
                    LegacyEntry legacy => legacy.Component,
                    MainComponentEntry => typeof(RitsuMainComponent),
                    _ => typeof(Drawable),
                };
                Key = KeyOf(entry);

                Size = new Vector2(WorkshopSkinTile.WIDTH, WorkshopSkinTile.PICTURE_SIZE + padding * 2 + name_height);
                Masking = true;
                CornerRadius = 6;
                TooltipText = entry.Name;
                Action = () => pick(entry);

                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                    new Container
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Y = padding,
                        Size = new Vector2(WorkshopSkinTile.PICTURE_SIZE),
                        Masking = true,
                        Child = entry is MainComponentEntry main
                            ? kept = new KeptPicture(main)
                            : new DelayedLoadWrapper(() => new Picture(entry, dependencySource), 50) { RelativeSizeAxes = Axes.Both },
                    },
                    new TruncatingSpriteText
                    {
                        Anchor = Anchor.BottomCentre,
                        Origin = Anchor.BottomCentre,
                        RelativeSizeAxes = Axes.X,
                        Padding = new MarginPadding { Horizontal = padding },
                        Y = -4,
                        Text = entry.Name,
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                        Colour = RitsuCollectionStyle.SecondaryText,
                    },
                };
            }

            [BackgroundDependencyLoader]
            private void load(OsuColour colours)
            {
                BorderColour = colours.Pink1;
            }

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

        /// <summary>Ritsu: the kept picture of a screen's own component, replaced when a new one is taken (part 2c).</summary>
        private partial class KeptPicture : CompositeDrawable
        {
            private readonly MainComponentEntry entry;

            [Resolved(CanBeNull = true)]
            private RitsuLibraryPictures? pictures { get; set; }

            [Resolved]
            private SkinManager skins { get; set; } = null!;

            [Resolved]
            private IRenderer renderer { get; set; } = null!;

            private Texture? texture;

            public bool Shown => texture != null;

            public KeptPicture(MainComponentEntry entry)
            {
                this.entry = entry;
                RelativeSizeAxes = Axes.Both;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                if (pictures != null)
                    pictures.Saved += onSaved;

                show();
            }

            private void onSaved(string componentID, RitsuComponentVersion version)
            {
                if (componentID == entry.ComponentID && version == entry.Version)
                    Schedule(show);
            }

            private void show()
            {
                Guid? skin = entry.Version == RitsuComponentVersion.Stable ? skins.CurrentSkinInfo.Value.ID : null;

                if (pictures?.Read(entry.ComponentID, entry.Version, skin) is not byte[] bytes)
                    return;

                using var stream = new MemoryStream(bytes);
                var taken = Texture.FromStream(renderer, stream);

                if (taken == null)
                    return;

                ClearInternal();
                texture?.Dispose();

                InternalChild = new Sprite
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both,
                    FillMode = FillMode.Fit,
                    Texture = texture = taken,
                };
            }

            protected override void Dispose(bool isDisposing)
            {
                if (pictures != null)
                    pictures.Saved -= onSaved;

                base.Dispose(isDisposing);
                texture?.Dispose();
            }
        }

        /// <summary>The entry drawn with the screen HUD's dependencies; a legacy entry inside a skin of its own files.</summary>
        private partial class Picture : CompositeDrawable
        {
            private readonly WorkshopInterfaceEntry entry;
            private readonly SkinnableContainer dependencySource;
            private SkinComponentToolbox.ComponentPreview? preview;
            private RitsuPieceSkin? pieceSkin;

            public Picture(WorkshopInterfaceEntry entry, SkinnableContainer dependencySource)
            {
                this.entry = entry;
                this.dependencySource = dependencySource;
                RelativeSizeAxes = Axes.Both;
            }

            [BackgroundDependencyLoader]
            private void load(SkinManager skins, Storage storage)
            {
                // A component this screen cannot provide for (a code-drawn skin's player name needs the online API) leaves the picture empty.
                try
                {
                    if (createComponent(skins, storage) is Drawable component)
                        InternalChild = preview = new SkinComponentToolbox.ComponentPreview(component, dependencySource, cacheSkinEditor: false);
                }
                catch (Exception e)
                {
                    Logger.Log($"Ritsu: the library could not draw {entry.Name} ({e.Message}).");
                    preview = null;
                }
            }

            private Drawable? createComponent(SkinManager skins, Storage storage)
            {
                switch (entry)
                {
                    case GenericEntry generic:
                        return (Drawable)Activator.CreateInstance(generic.Component)!;

                    case CodeEntry code:
                        return WorkshopGameplayEditor.CreateFromInfo(code.Info);

                    case LegacyEntry legacy:
                        var (files, config) = WorkshopGameplayEditor.ReadPiece(legacy, skins, storage);

                        var store = new Dictionary<string, byte[]>(RitsuPieceSkin.Normalise(legacy.ImageSet, files))
                        {
                            ["skin.ini"] = RitsuInterfacePieceStore.SkinIni(legacy.Skin.Name, config),
                        };

                        pieceSkin = new RitsuPieceSkin(legacy.Skin.Name, new WorkshopSkinTile.MemoryByteStore(store), skins);
                        return new SkinProvidingContainer(pieceSkin)
                        {
                            RelativeSizeAxes = Axes.None,
                            AutoSizeAxes = Axes.Both,
                            Child = (Drawable)Activator.CreateInstance(legacy.Component)!,
                        };

                    default:
                        return null;
                }
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                preview?.CentreComponent();
            }

            protected override void UpdateAfterChildren()
            {
                base.UpdateAfterChildren();
                preview?.FitComponent();
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                pieceSkin?.Dispose();
            }
        }
    }
}
