// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Platform;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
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

        private readonly WorkshopFileTarget target;
        private readonly Action<Action<SkinRetouches>> edit;

        private string key => target.Key;
        private string elementName => target.Name;
        private bool image => target.Image;

        private OsuSpriteText sourceText = null!;

        public RoundedButton ImportButton { get; private set; } = null!;
        public RoundedButton ClearButton { get; private set; } = null!;

        public string SettingName => key;
        public string SourceText => sourceText.Text.ToString();
        public bool IsSet { get; private set; }
        public Drawable Marker { get; private set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private GameHost host { get; set; } = null!;

        // Ritsu: a square cell of the sound grid (Sounds), instead of a full row.
        private readonly bool cell;
        private SpriteIcon cellIcon = null!;

        public WorkshopFileRow(WorkshopFileTarget target, Action<Action<SkinRetouches>> edit, bool cell = false)
        {
            this.target = target;
            this.edit = edit;
            this.cell = cell;

            RelativeSizeAxes = Axes.X;
            Height = cell ? 44 : 48;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            if (cell)
            {
                loadCell(colours);
                return;
            }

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
                                Action = chooseFile,
                            },
                            ClearButton = new RoundedButton { Width = 56, Height = 30, Text = "Clear", Action = () => edit(d => target.SetPath(d, null)) },
                        }
                    },
                },
            };
        }

        // The whole cell imports; a set file shows a note, and a small cross clears it. The file name is in the tooltip.
        private void loadCell(OsuColour colours)
        {
            sourceText = new OsuSpriteText { Text = "From the skin", Alpha = 0 };

            InternalChildren = new Drawable[]
            {
                sourceText,
                ImportButton = new RoundedButton
                {
                    RelativeSizeAxes = Axes.Both,
                    // A button is built 40 px high; once relative, that 40 would be 40 times the cell.
                    Size = Vector2.One,
                    Text = string.Empty,
                    Enabled = { Value = false },
                    Action = chooseFile,
                },
                cellIcon = new SpriteIcon
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(16),
                    Icon = FontAwesome.Solid.Plus,
                },
                Marker = new Box
                {
                    Anchor = Anchor.BottomCentre,
                    Origin = Anchor.BottomCentre,
                    RelativeSizeAxes = Axes.X,
                    Width = 0.6f,
                    Height = 3,
                    Y = -4,
                    Colour = colours.Pink1,
                    Alpha = 0,
                },
                ClearButton = new RoundedButton
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Size = new Vector2(18),
                    Margin = new MarginPadding(2),
                    Text = "×",
                    TooltipText = "Clear",
                    Alpha = 0,
                    Action = () => edit(d => target.SetPath(d, null)),
                },
            };
        }

        public void Refresh(SkinRetouches draft, bool importing)
        {
            string? path = target.GetPath(draft);
            IsSet = !string.IsNullOrEmpty(path);
            sourceText.Text = importing ? "Importing…" : IsSet ? Path.GetFileName(path!) : "From the skin";
            Marker.FadeTo(IsSet ? 1 : 0, 150, Easing.OutQuint);
            ImportButton.Enabled.Value = !importing && this.FindClosestParent<SkinWorkshopScreen>() != null;
            ClearButton.Enabled.Value = IsSet && !importing;

            if (cell)
                refreshCell();
        }

        private void refreshCell()
        {
            cellIcon.Icon = IsSet ? FontAwesome.Solid.Music : FontAwesome.Solid.Plus;
            cellIcon.Colour = IsSet ? Colour4.White : RitsuCollectionStyle.SecondaryText;
            ClearButton.Alpha = IsSet ? 1 : 0;
            ImportButton.TooltipText = $"{elementName}: {sourceText.Text}";
        }

        internal void ShowImportError()
        {
            sourceText.Text = "Could not import file";

            if (cell)
                refreshCell();
        }

        /// <summary>Imports at the time of selection, into the skin edited by the workshop screen this row is on.</summary>
        public void ImportFromPath(string sourcePath)
        {
            var panel = this.FindClosestParent<WorkshopSettingsPanel>();

            if (panel == null || this.FindClosestParent<SkinWorkshopScreen>() == null)
            {
                ImportButton.Enabled.Value = false;
                return;
            }

            panel.ImportFile(target, sourcePath);
        }

        // Ritsu: the system's own file window first; the in-game browser when the system cannot show one.
        private void chooseFile() => RitsuNativeFileDialog.ChooseFile(host, image ? "Images" : "Sounds",
            image ? SupportedExtensions.IMAGE_EXTENSIONS : SupportedExtensions.AUDIO_EXTENSIONS,
            path =>
            {
                if (!IsDisposed)
                    ImportFromPath(path);
            },
            () =>
            {
                if (!IsDisposed)
                    this.ShowPopover();
            });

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
