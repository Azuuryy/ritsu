// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Screens;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Utils;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>A replaceable image or sound in the Skin Workshop draft.</summary>
    public partial class WorkshopFileRow : CompositeDrawable, IHasPopover
    {
        private static readonly string[] image_extensions = getExtensionVariants(SupportedExtensions.IMAGE_EXTENSIONS);
        private static readonly string[] audio_extensions = getExtensionVariants(SupportedExtensions.AUDIO_EXTENSIONS);

        private readonly string key;
        private readonly string elementName;
        private readonly bool image;
        private readonly Action<Action<SkinRetouches>> edit;
        private readonly Func<SkinRetouches, string?> getPath;
        private readonly Action<SkinRetouches, string?> setPath;

        private OsuSpriteText sourceText = null!;

        public RoundedButton ImportButton { get; private set; } = null!;
        public RoundedButton ClearButton { get; private set; } = null!;

        public string SettingName => key;
        public string SourceText => sourceText.Text.ToString();
        public bool IsSet { get; private set; }
        public Drawable Marker { get; private set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public WorkshopFileRow(string key, string elementName, bool image, Action<Action<SkinRetouches>> edit,
                               Func<SkinRetouches, string?> getPath, Action<SkinRetouches, string?> setPath)
        {
            this.key = key;
            this.elementName = elementName;
            this.image = image;
            this.edit = edit;
            this.getPath = getPath;
            this.setPath = setPath;

            RelativeSizeAxes = Axes.X;
            Height = 48;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            InternalChildren = new Drawable[]
            {
                Marker = new Box { Width = 4, RelativeSizeAxes = Axes.Y, Colour = colours.Pink1, Alpha = 0 },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Left = 10, Right = 2 },
                    ColumnDimensions = new[]
                    {
                        new Dimension(),
                        new Dimension(GridSizeMode.Absolute, 72),
                        new Dimension(GridSizeMode.Absolute, 60),
                    },
                    RowDimensions = new[] { new Dimension(GridSizeMode.Absolute, 36) },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            new FillFlowContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                Direction = FillDirection.Vertical,
                                Children = new Drawable[]
                                {
                                    new OsuSpriteText { Text = elementName, Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold) },
                                    sourceText = new TruncatingSpriteText
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Text = "From the skin",
                                        Colour = RitsuCollectionStyle.SecondaryText,
                                        Font = OsuFont.GetFont(size: 12),
                                    },
                                },
                            },
                            ImportButton = new RoundedButton
                            {
                                Width = 68,
                                Height = 30,
                                Text = "Import",
                                Enabled = { Value = false },
                                Action = () => this.ShowPopover(),
                            },
                            ClearButton = new RoundedButton { Width = 56, Height = 30, Text = "Clear", Action = () => edit(d => setPath(d, null)) },
                        }
                    },
                },
            };
        }

        public void Refresh(SkinRetouches draft, bool importing)
        {
            string? path = getPath(draft);
            IsSet = !string.IsNullOrEmpty(path);
            sourceText.Text = importing ? "Importing…" : IsSet ? Path.GetFileName(path!) : "From the skin";
            Marker.FadeTo(IsSet ? 1 : 0, 150, Easing.OutQuint);
            ImportButton.Enabled.Value = !importing && this.FindClosestParent<SkinWorkshopScreen>() != null;
            ClearButton.Enabled.Value = IsSet && !importing;
        }

        internal void ShowImportError() => sourceText.Text = "Could not import file";

        /// <summary>Imports at the time of selection, resolving the skin ID from the currently loaded workshop screen.</summary>
        public void ImportFromPath(string sourcePath)
        {
            var screen = this.FindClosestParent<SkinWorkshopScreen>();
            var panel = this.FindClosestParent<WorkshopSettingsPanel>();

            if (screen == null || panel == null)
            {
                ImportButton.Enabled.Value = false;
                return;
            }

            var skinId = screen.EditedSkin.Value.ID;
            var store = skins.RetouchStore;
            if (!panel.TryStartFileImport(skinId, key))
                return;

            _ = Task.Run(() =>
            {
                string? imported = null;
                try
                {
                    imported = store.ImportFile(skinId, sourcePath, image ? "images" : "samples", key);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    // Report failure on the update thread.
                }

                panel.ScheduleImportCompletion(() =>
                {
                    panel.FinishFileImport(skinId, key);
                    if (!screen.IsCurrentScreen() || screen.EditedSkin.Value.ID != skinId)
                        return;

                    if (imported != null)
                        edit(d => setPath(d, imported));
                    else
                        panel.FileRows.FirstOrDefault(row => row.key == key)?.ShowImportError();
                });
            });
        }

        private void onFileSelected(string sourcePath)
        {
            ImportFromPath(sourcePath);
            this.HidePopover();
        }

        public Popover GetPopover() => new WorkshopFileChooserPopover(image ? image_extensions : audio_extensions, colourProvider, onFileSelected);

        private static string[] getExtensionVariants(string[] extensions)
        {
            return extensions.SelectMany(extension =>
            {
                string[] variants = { "." };
                foreach (char letter in extension.AsSpan(1))
                    variants = variants.SelectMany(prefix => new[] { prefix + letter, prefix + char.ToUpperInvariant(letter) }).ToArray();

                return variants;
            }).ToArray();
        }

        private partial class WorkshopFileChooserPopover : OsuPopover
        {
            protected override string PopInSampleName => "UI/overlay-big-pop-in";
            protected override string PopOutSampleName => "UI/overlay-big-pop-out";

            [Cached]
            private readonly OverlayColourProvider colourProvider;

            public WorkshopFileChooserPopover(string[] extensions, OverlayColourProvider colourProvider, Action<string> imported)
                : base(false)
            {
                this.colourProvider = colourProvider;
                var selector = new OsuFileSelector(validFileExtensions: extensions)
                {
                    Size = new Vector2(600, 400),
                };
                selector.CurrentFile.BindValueChanged(change =>
                {
                    if (change.NewValue != null)
                        imported(change.NewValue.FullName);
                });
                Child = selector;
            }
        }
    }
}
