// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Skinning;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osu.Game.Utils;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the Library section at the top of a category's settings: the personal component library's pieces of the category's types,
    /// as thumbnails to place on the skin with a click, with <b>Copy to library</b> (from the skin being retouched) and <b>Import</b>
    /// (from files named like skin files). Placing copies the files into the skin's retouches; the library is never a dependency.
    /// </summary>
    public partial class WorkshopLibraryGrid : CompositeDrawable, IHasPopover
    {
        private static readonly string[] image_extensions = { ".png", ".jpg" };
        private static readonly string[] sample_extensions = { ".wav", ".ogg", ".mp3" };

        private readonly WorkshopCategory category;
        private readonly Action<Action<SkinRetouches>> edit;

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

        private TextureStore textures = null!;
        private FillFlowContainer<WorkshopComponentThumbnail> grid = null!;
        private FillFlowContainer copyChoices = null!;
        private OsuSpriteText emptyText = null!;

        /// <summary>What the last copy or import left out, or why it did nothing.</summary>
        internal TruncatingSpriteText SkippedText { get; private set; } = null!;

        public IEnumerable<WorkshopComponentThumbnail> Thumbnails => grid;

        public WorkshopLibraryGrid(WorkshopCategory category, Action<Action<SkinRetouches>> edit)
        {
            this.category = category;
            this.edit = edit;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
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

        /// <summary>
        /// Whether a category shows the library for a skin style. Images only reach Legacy skins; sound sets reach every style.
        /// </summary>
        public static bool IsShown(WorkshopCategory category, WorkshopSkinStyle style) =>
            TypesFor(category).Count > 0 && WorkshopSettingsPanel.HasContent(category, style)
                                         && (style == WorkshopSkinStyle.Legacy || category == WorkshopCategory.Sounds);

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            textures = new TextureStore(renderer, new MaxDimensionLimitedTextureLoaderStore(new TextureLoaderStore(library.CreateResourceStore())), scaleAdjust: 1);

            var types = TypesFor(category);

            InternalChild = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
                Padding = new MarginPadding { Bottom = 6 },
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 22,
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = "Library",
                                Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold),
                            },
                            new FillFlowContainer
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(14, 0),
                                Children = new Drawable[]
                                {
                                    new TextAction("Copy to library", FontAwesome.Solid.Copy, colours.Pink1, () =>
                                    {
                                        if (types.Count == 1)
                                            CopyToLibrary(types[0]);
                                        else
                                            copyChoices.FadeTo(copyChoices.Alpha > 0 ? 0 : 1, 150, Easing.OutQuint);
                                    })
                                    {
                                        TooltipText = "Copy this element of the skin, as it is drawn now, into your library",
                                    },
                                    new TextAction("Import", FontAwesome.Solid.FileImport, RitsuCollectionStyle.SecondaryText, chooseFiles)
                                    {
                                        TooltipText = "Build a component from files named like skin files, or drop them here",
                                    },
                                },
                            },
                        },
                    },
                    // A category holding several types asks which one to copy.
                    copyChoices = new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Full,
                        Spacing = new Vector2(14, 4),
                        Alpha = 0,
                        ChildrenEnumerable = types.Select(type => new TextAction(LibraryFileMatcher.TitleOf(type), FontAwesome.Solid.Plus, colours.Pink1, () =>
                        {
                            copyChoices.FadeOut(150, Easing.OutQuint);
                            CopyToLibrary(type);
                        })),
                    },
                    grid = new FillFlowContainer<WorkshopComponentThumbnail>
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Full,
                        Spacing = new Vector2(8),
                    },
                    emptyText = new OsuSpriteText
                    {
                        Text = "Nothing here yet: copy this element from a skin, or import files.",
                        Font = OsuFont.GetFont(size: 12),
                        Colour = RitsuCollectionStyle.SecondaryText,
                    },
                    SkippedText = new TruncatingSpriteText
                    {
                        RelativeSizeAxes = Axes.X,
                        Font = OsuFont.GetFont(size: 12),
                        Colour = RitsuCollectionStyle.SecondaryText,
                        ShowTooltip = true,
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            library.Changed += onLibraryChanged;
            reload();
        }

        private void onLibraryChanged() => Scheduler.AddOnce(reload);

        private void reload()
        {
            var types = TypesFor(category);
            grid.Clear();
            grid.AddRange(library.All().Where(c => types.Contains(c.Type)).Select(c => new WorkshopComponentThumbnail(c, textures, Place, rename, confirmDelete)));
            emptyText.Alpha = grid.Count == 0 ? 1 : 0;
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
                edit(draft => LibraryPlacement.Place(component, library, skins.RetouchStore, skinLive.ID, target, draft));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Logger.Error(e, $"Ritsu: could not place {component.Name}.");
                SkippedText.Text = $"{component.Name} could not be placed.";
            }
        }

        /// <summary>Builds a component from files named like skin files. Files that match no layer are listed as skipped.</summary>
        public void Import(IReadOnlyList<string> paths)
        {
            var result = LibraryFileMatcher.Match(TypesFor(category), paths);

            if (result.Type is not LibraryComponentType type)
            {
                SkippedText.Text = $"No file is named like an element of this category ({string.Join(", ", result.Skipped)}).";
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

        private string[] extensions => category == WorkshopCategory.Sounds ? sample_extensions : image_extensions;

        // Ritsu: the system's own file window first, where several files can be chosen; the in-game browser otherwise.
        private void chooseFiles() => RitsuNativeFileDialog.ChooseFiles(host, category == WorkshopCategory.Sounds ? "Sounds" : "Images", extensions,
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

        protected override void Dispose(bool isDisposing)
        {
            if (library.IsNotNull())
                library.Changed -= onLibraryChanged;

            textures?.Dispose();
            base.Dispose(isDisposing);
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
