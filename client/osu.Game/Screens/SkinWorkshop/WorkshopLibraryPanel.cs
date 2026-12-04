// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Input.Bindings;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Skinning;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osu.Game.Utils;
using osuTK;
using osuTK.Input;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the personal component library, opened from the footer (F1) over the right of the preview, like the play queue.
    /// It lists the components of the selected category (or all of them), grouped by type, as thumbnails to place on the skin
    /// with a click, with <b>Copy to library</b> (from the skin being retouched) and <b>Import</b> (from files named like skin
    /// files, also by dropping them on the panel). Placing copies the files into the skin's retouches; the library is never a dependency.
    /// </summary>
    public partial class WorkshopLibraryPanel : VisibilityContainer, IHasPopover, IKeyBindingHandler<GlobalAction>
    {
        public const float WIDTH = 330;

        private const float padding = 12;
        private const float slide = 30;

        private static readonly string[] image_extensions = { ".png", ".jpg" };
        private static readonly string[] sample_extensions = { ".wav", ".ogg", ".mp3" };

        /// <summary>The category whose types are shown while <see cref="ShowAll"/> is off.</summary>
        public readonly Bindable<WorkshopCategory> Category = new Bindable<WorkshopCategory>();

        /// <summary>The style of the skin being retouched: images only reach Legacy skins, sound sets every style.</summary>
        public readonly Bindable<WorkshopSkinStyle> Style = new Bindable<WorkshopSkinStyle>();

        /// <summary>Whether every type is listed instead of the category's.</summary>
        public readonly BindableBool ShowAll = new BindableBool();

        [Resolved]
        private ComponentLibraryStore library { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private Storage storage { get; set; } = null!;

        [Resolved]
        private GameHost host { get; set; } = null!;

        [Resolved]
        private IRenderer renderer { get; set; } = null!;

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private TextureStore textures = null!;
        private Container content = null!;
        private OsuSpriteText summary = null!;
        private FillFlowContainer actions = null!;
        private FillFlowContainer copyChoices = null!;
        private FillFlowContainer sections = null!;
        private OsuTextFlowContainer emptyText = null!;
        private FilterChip categoryChip = null!;
        private FilterChip allChip = null!;
        private readonly List<WorkshopComponentThumbnail> thumbnails = new List<WorkshopComponentThumbnail>();

        /// <summary>What the last copy or import left out, or why it did nothing.</summary>
        internal TruncatingSpriteText SkippedText { get; private set; } = null!;

        public IEnumerable<WorkshopComponentThumbnail> Thumbnails => thumbnails;

        /// <summary>The types listed now: the category's (or all), those the skin's style can take.</summary>
        public IReadOnlyList<LibraryComponentType> ShownTypes =>
            (ShowAll.Value ? AllTypes : TypesFor(Category.Value)).Where(type => Accepts(Style.Value, type)).ToArray();

        public WorkshopLibraryPanel()
        {
            Anchor = Anchor.TopRight;
            Origin = Anchor.TopRight;
            RelativeSizeAxes = Axes.Y;
            Width = WIDTH;
        }

        /// <summary>The component types a category's library shows.</summary>
        public static IReadOnlyList<LibraryComponentType> TypesFor(WorkshopCategory category) => category switch
        {
            WorkshopCategory.Circles => new[] { LibraryComponentType.HitCircle, LibraryComponentType.ApproachCircle, LibraryComponentType.HitCircleNumbers },
            WorkshopCategory.Sliders => new[] { LibraryComponentType.SliderBall },
            WorkshopCategory.Spinners => new[] { LibraryComponentType.Spinner },
            WorkshopCategory.Cursor => new[] { LibraryComponentType.Cursor },
            WorkshopCategory.Hud => new[] { LibraryComponentType.HealthBar, LibraryComponentType.ScoreFont, LibraryComponentType.ComboFont },
            WorkshopCategory.Elements => new[] { LibraryComponentType.HitJudgements, LibraryComponentType.FollowPoint },
            WorkshopCategory.Sounds => new[] { LibraryComponentType.SoundSet },
            _ => Array.Empty<LibraryComponentType>(),
        };

        /// <summary>Every type, in the order of the categories.</summary>
        public static IReadOnlyList<LibraryComponentType> AllTypes { get; } = Enum.GetValues<WorkshopCategory>().SelectMany(TypesFor).Distinct().ToArray();

        /// <summary>Whether a skin style can take a type: images only reach Legacy skins; sound sets reach every style.</summary>
        public static bool Accepts(WorkshopSkinStyle style, LibraryComponentType type) =>
            style == WorkshopSkinStyle.Legacy || type == LibraryComponentType.SoundSet;

        [BackgroundDependencyLoader]
        private void load()
        {
            textures = new TextureStore(renderer, new MaxDimensionLimitedTextureLoaderStore(new TextureLoaderStore(library.CreateResourceStore())), scaleAdjust: 1);

            InternalChild = content = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 8,
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Colour = Colour4.Black.Opacity(0.4f),
                    Radius = 12,
                },
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding(padding),
                        RowDimensions = new[]
                        {
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                        },
                        Content = new[]
                        {
                            new Drawable[] { createHeader() },
                            new Drawable[] { createActions() },
                            new Drawable[]
                            {
                                new OsuScrollContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    ScrollbarOverlapsContent = false,
                                    Child = new FillFlowContainer
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Direction = FillDirection.Vertical,
                                        Children = new Drawable[]
                                        {
                                            sections = new FillFlowContainer
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                AutoSizeAxes = Axes.Y,
                                                Direction = FillDirection.Vertical,
                                                Spacing = new Vector2(0, 10),
                                            },
                                            emptyText = new OsuTextFlowContainer(t =>
                                            {
                                                t.Font = OsuFont.GetFont(size: 13);
                                                t.Colour = RitsuCollectionStyle.SecondaryText;
                                            })
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                AutoSizeAxes = Axes.Y,
                                            },
                                        },
                                    },
                                },
                            },
                            new Drawable[]
                            {
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 2),
                                    Margin = new MarginPadding { Top = 8 },
                                    Children = new Drawable[]
                                    {
                                        SkippedText = new TruncatingSpriteText
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Font = OsuFont.GetFont(size: 12),
                                            Colour = colours.Pink1,
                                            ShowTooltip = true,
                                        },
                                        new TruncatingSpriteText
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Text = "Click to place on this skin · right-click for more · drop files here to import",
                                            Font = OsuFont.GetFont(size: 12),
                                            Colour = RitsuCollectionStyle.SecondaryText,
                                            ShowTooltip = true,
                                        },
                                    },
                                },
                            },
                        },
                    },
                },
            };
        }

        private Drawable createHeader() => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = 36,
            Masking = true,
            CornerRadius = 6,
            Shear = OsuGame.SHEAR,
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Shear = -OsuGame.SHEAR,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8, 0),
                    Padding = new MarginPadding { Left = 12 },
                    Children = new Drawable[]
                    {
                        new SpriteIcon { Icon = FontAwesome.Solid.Book, Size = new Vector2(14), Colour = colours.Pink1, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        new OsuSpriteText { Text = "Library", Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        summary = new OsuSpriteText { Colour = RitsuCollectionStyle.SecondaryText, Font = OsuFont.GetFont(size: 14), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                    },
                },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Shear = -OsuGame.SHEAR,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(4, 0),
                    Padding = new MarginPadding { Right = 6 },
                    Children = new Drawable[]
                    {
                        keyHint("F1"),
                        new IconButton
                        {
                            Icon = FontAwesome.Solid.Times,
                            Size = new Vector2(28),
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            TooltipText = "Close",
                            Action = Hide,
                        },
                    },
                },
            },
        };

        private Drawable createActions() => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0, 6),
            Margin = new MarginPadding { Vertical = 10 },
            Children = new Drawable[]
            {
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 22,
                    Children = new Drawable[]
                    {
                        actions = new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(14, 0),
                            Children = new Drawable[]
                            {
                                new TextAction("Copy to library", FontAwesome.Solid.Copy, colours.Pink1, copyPressed)
                                {
                                    TooltipText = "Copy an element of this skin, as it is drawn now, into your library",
                                },
                                new TextAction("Import", FontAwesome.Solid.FileImport, RitsuCollectionStyle.SecondaryText, chooseFiles)
                                {
                                    TooltipText = "Build a component from files named like skin files, or drop them here",
                                },
                            },
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Masking = true,
                            CornerRadius = 4,
                            Children = new Drawable[]
                            {
                                categoryChip = new FilterChip(() => ShowAll.Value = false),
                                allChip = new FilterChip(() => ShowAll.Value = true) { Text = "All", TooltipText = "Show every component of your library" },
                            },
                        },
                    },
                },
                // When several types are shown, Copy to library asks which one to copy.
                copyChoices = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Full,
                    Spacing = new Vector2(14, 4),
                    Alpha = 0,
                },
            },
        };

        protected override void LoadComplete()
        {
            base.LoadComplete();

            library.Changed += onLibraryChanged;
            Category.BindValueChanged(_ => scheduleReload());
            Style.BindValueChanged(_ => scheduleReload());
            ShowAll.BindValueChanged(_ => scheduleReload());
            reload();
        }

        private void onLibraryChanged() => scheduleReload();

        private void scheduleReload() => Scheduler.AddOnce(reload);

        private void reload()
        {
            var types = ShownTypes;
            var components = library.All();

            categoryChip.Text = Category.Value.GetLocalisableDescription();
            categoryChip.TooltipText = "Show the components of this category";
            categoryChip.Active = !ShowAll.Value;
            allChip.Active = ShowAll.Value;
            summary.Text = components.Count == 1 ? "1 component" : $"{components.Count} components";

            thumbnails.Clear();
            sections.Clear();

            foreach (var type in types)
            {
                var ofType = components.Where(c => c.Type == type).Select(c => new WorkshopComponentThumbnail(c, textures, Place, rename, confirmDelete)).ToArray();
                if (ofType.Length == 0)
                    continue;

                thumbnails.AddRange(ofType);
                sections.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 6),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Text = LibraryFileMatcher.TitleOf(type),
                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                            Colour = RitsuCollectionStyle.SecondaryText,
                        },
                        new FillFlowContainer<WorkshopComponentThumbnail>
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Full,
                            Spacing = new Vector2(8),
                            Children = ofType,
                        },
                    },
                });
            }

            copyChoices.FadeOut();
            copyChoices.ChildrenEnumerable = types.Select(type => new TextAction(LibraryFileMatcher.TitleOf(type), FontAwesome.Solid.Plus, colours.Pink1, () =>
            {
                copyChoices.FadeOut(150, Easing.OutQuint);
                CopyToLibrary(type);
            }));

            actions.Alpha = types.Count == 0 ? 0.4f : 1;
            foreach (var action in actions.OfType<TextAction>())
                action.Enabled.Value = types.Count > 0;

            string empty = types.Count == 0
                ? "This skin only takes sound sets from the library: the other components are images for legacy skins."
                : thumbnails.Count == 0
                    ? ShowAll.Value ? "Your library is empty: copy an element from a skin, or import files." : "Nothing here yet for this category: copy it from this skin, or import files."
                    : string.Empty;
            emptyText.Text = empty;
            emptyText.Alpha = empty.Length == 0 ? 0 : 1;
        }

        private void copyPressed()
        {
            var types = ShownTypes;

            if (types.Count == 1)
                CopyToLibrary(types[0]);
            else if (types.Count > 1)
                copyChoices.FadeTo(copyChoices.Alpha > 0 ? 0 : 1, 150, Easing.OutQuint);
        }

        /// <summary>Copies a component of <paramref name="type"/> from the skin being retouched, as it is drawn with the draft.</summary>
        public void CopyToLibrary(LibraryComponentType type)
        {
            var screen = this.FindClosestParent<SkinWorkshopScreen>();
            if (screen == null)
                return;

            var info = screen.EditedSkin.Value.PerformRead(s => s.Detach());
            string title = LibraryFileMatcher.TitleOf(type);

            try
            {
                var (files, config) = new SkinComponentReader(info, screen.Draft.Value, skins, storage).Read(type);

                if (files.Count == 0)
                {
                    SkippedText.Text = $"{info.Name} has no {title.ToLowerInvariant()} to copy.";
                    return;
                }

                library.Add($"{info.Name} – {title}", type, info.Name, files, config);
                SkippedText.Text = string.Empty;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Logger.Error(e, $"Ritsu: could not copy the {title} of {info.Name} to the library.");
                SkippedText.Text = $"The {title.ToLowerInvariant()} could not be copied.";
            }
        }

        /// <summary>Places a component on the draft: its files are copied into the skin's retouches.</summary>
        public void Place(LibraryComponent component)
        {
            var screen = this.FindClosestParent<SkinWorkshopScreen>();
            if (screen == null)
                return;

            var skinLive = screen.EditedSkin.Value;

            try
            {
                using var target = skinLive.PerformRead(info => skins.GetSkin(info, new SkinRetouches()));
                var copy = screen.Draft.Value.Clone();
                LibraryPlacement.Place(component, library, skins.RetouchStore, skinLive.ID, target, copy);
                screen.Draft.Value = copy;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Logger.Error(e, $"Ritsu: could not place {component.Name}.");
                SkippedText.Text = $"{component.Name} could not be placed.";
            }
        }

        /// <summary>Builds a component from files named like skin files, among the types shown. Files that match no layer are listed as skipped.</summary>
        public void Import(IReadOnlyList<string> paths)
        {
            var result = LibraryFileMatcher.Match(ShownTypes, paths);

            if (result.Type is not LibraryComponentType type)
            {
                SkippedText.Text = $"No file is named like an element shown here ({string.Join(", ", result.Skipped)}).";
                return;
            }

            try
            {
                var files = result.Files.ToDictionary(pair => pair.Key, pair => File.ReadAllBytes(pair.Value));
                library.Add($"Imported {LibraryFileMatcher.TitleOf(type).ToLowerInvariant()}", type, null, files, new Dictionary<string, string>());
                SkippedText.Text = result.Skipped.Count == 0 ? string.Empty : $"Skipped: {string.Join(", ", result.Skipped)}";
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Logger.Error(e, "Ritsu: could not import files into the component library.");
                SkippedText.Text = "The files could not be imported.";
            }
        }

        private void rename(LibraryComponent component, string name) => library.Rename(component.ID, name);

        private void confirmDelete(LibraryComponent component) =>
            dialogOverlay?.Push(new DeleteComponentDialog(component.Name, () => library.Delete(component.ID)));

        private bool imagesShown => ShownTypes.Any(type => type != LibraryComponentType.SoundSet);
        private bool soundsShown => ShownTypes.Contains(LibraryComponentType.SoundSet);

        private string[] extensions => (imagesShown ? image_extensions : Array.Empty<string>()).Concat(soundsShown ? sample_extensions : Array.Empty<string>()).ToArray();

        private string filterName => imagesShown && soundsShown ? "Images and sounds" : soundsShown ? "Sounds" : "Images";

        // Ritsu: the system's own file window first, where several files can be chosen; the in-game browser otherwise.
        private void chooseFiles() => RitsuNativeFileDialog.ChooseFiles(host, filterName, extensions,
            paths =>
            {
                if (!IsDisposed)
                    Import(paths);
            },
            () =>
            {
                if (!IsDisposed)
                    this.ShowPopover();
            });

        public Popover GetPopover() => new FileChooserPopover(extensions, colourProvider, path =>
        {
            Import(new[] { path });
            this.HidePopover();
        });

        protected override void PopIn()
        {
            this.FadeIn(200, Easing.OutQuint);
            content.MoveToX(0, 300, Easing.OutQuint);
        }

        protected override void PopOut()
        {
            this.FadeOut(200, Easing.OutQuint);
            content.MoveToX(slide, 300, Easing.OutQuint);
            copyChoices.FadeOut();
        }

        // The preview below the panel takes no input through it. The right button is left to the context menus.
        protected override bool OnHover(HoverEvent e) => true;
        protected override bool OnMouseDown(MouseDownEvent e) => e.Button == MouseButton.Left;
        protected override bool OnScroll(ScrollEvent e) => true;

        // Escape arrives as the game's Back action, before the screen sees it.
        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Repeat || State.Value != Visibility.Visible || e.Action != GlobalAction.Back)
                return false;

            Hide();
            return true;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        protected override void Dispose(bool isDisposing)
        {
            if (library.IsNotNull())
                library.Changed -= onLibraryChanged;

            textures?.Dispose();
            base.Dispose(isDisposing);
        }

        private static Container keyHint(string key) => new Container
        {
            AutoSizeAxes = Axes.Both,
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Masking = true,
            CornerRadius = 4,
            BorderThickness = 1,
            BorderColour = RitsuCollectionStyle.Control,
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background, AlwaysPresent = true },
                new OsuSpriteText { Text = key, Font = OsuFont.GetFont(size: 12), Colour = RitsuCollectionStyle.SecondaryText, Margin = new MarginPadding { Horizontal = 5, Vertical = 1 } },
            },
        };

        /// <summary>One half of the This category / All filter.</summary>
        private partial class FilterChip : OsuClickableContainer
        {
            private readonly Box background;
            private readonly OsuSpriteText text;
            private bool active;

            public FilterChip(Action action)
            {
                AutoSizeAxes = Axes.Both;
                Action = action;
                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                    text = new OsuSpriteText
                    {
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                        Margin = new MarginPadding { Horizontal = 8, Vertical = 3 },
                    },
                };
            }

            public LocalisableString Text
            {
                set => text.Text = value;
            }

            public bool Active
            {
                get => active;
                set
                {
                    active = value;
                    background.Colour = value ? RitsuCollectionStyle.Control : RitsuCollectionStyle.Raised;
                    text.Colour = value ? Colour4.White : RitsuCollectionStyle.SecondaryText;
                }
            }
        }

        /// <summary>An icon-and-text action, as in the list panels.</summary>
        private partial class TextAction : OsuClickableContainer
        {
            public TextAction(string text, IconUsage icon, Colour4 colour, Action action)
            {
                AutoSizeAxes = Axes.Both;
                Action = action;
                Colour = colour;
                Child = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(5, 0),
                    Children = new Drawable[]
                    {
                        new SpriteIcon { Size = new Vector2(11), Icon = icon, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        new OsuSpriteText { Text = text, Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                    },
                };
            }
        }

        private partial class DeleteComponentDialog : DeletionDialog
        {
            public DeleteComponentDialog(string name, Action delete)
            {
                BodyText = $"Delete \"{name}\" from your library? Skins it was placed on keep their own copy.";
                DangerousAction = delete;
            }
        }

        private partial class FileChooserPopover : OsuPopover
        {
            [Cached]
            private readonly OverlayColourProvider colourProvider;

            public FileChooserPopover(string[] extensions, OverlayColourProvider colourProvider, Action<string> chosen)
                : base(false)
            {
                this.colourProvider = colourProvider;
                var selector = new OsuFileSelector(validFileExtensions: extensions) { Size = new Vector2(600, 400) };
                selector.CurrentFile.BindValueChanged(change =>
                {
                    if (change.NewValue != null)
                        chosen(change.NewValue.FullName);
                });
                Child = selector;
            }
        }
    }
}
