// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Overlays.Toolbar;
using osu.Game.Screens.Footer;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Input;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Retouches any installed skin without changing its files: the player edits a draft by category,
    /// compares it with the skin and saves it to the retouch store. The selector never changes the current skin.
    /// </summary>
    public partial class SkinWorkshopScreen : OsuScreen
    {
        private const float category_width = 220;
        private const float settings_width = 320;
        private const float gap = 10;

        /// <summary>The skin being retouched. Changing it with unsaved changes asks first, and is undone if the player cancels.</summary>
        public readonly Bindable<Live<SkinInfo>> EditedSkin = new Bindable<Live<SkinInfo>>();

        /// <summary>The retouches being edited. Edits assign a new instance so bindings fire; never mutate the current value.</summary>
        public readonly Bindable<SkinRetouches> Draft = new Bindable<SkinRetouches>(new SkinRetouches());

        public readonly BindableBool HasUnsavedChanges = new BindableBool();

        /// <summary>While true, the preview shows the skin without retouches.</summary>
        public readonly BindableBool ComparingOriginal = new BindableBool();

        /// <summary>The category whose settings are shown.</summary>
        public readonly Bindable<WorkshopCategory> SelectedCategory = new Bindable<WorkshopCategory>(WorkshopCategory.Cursor);

        /// <summary>The style of <see cref="EditedSkin"/>, which decides the categories and controls shown.</summary>
        public readonly Bindable<WorkshopSkinStyle> Style = new Bindable<WorkshopSkinStyle>();

        /// <summary>The centre region, between the categories and the settings.</summary>
        public Container PreviewArea { get; private set; } = null!;

        public WorkshopCategoryList CategoryList { get; private set; } = null!;

        public WorkshopSettingsPanel SettingsPanel { get; private set; } = null!;

        public override string Title => "Skin Workshop";

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Purple);

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        private readonly SkinInfo? initialSkin;

        private SkinSelector selector = null!;
        private OsuSpriteText previewName = null!;
        private OsuSpriteText previewState = null!;
        private OsuSpriteText saveState = null!;

        private ScreenFooterButton? resetButton;
        private ScreenFooterButton? compareButton;
        private ScreenFooterButton? saveButton;

        private SkinRetouches lastSaved = new SkinRetouches();

        // Set while an unconfirmed skin change is undone, and while a confirmed one is applied.
        private bool revertingSkin;
        private bool switchConfirmed;
        private bool exitConfirmed;

        // Skin to return to and skin requested while an unconfirmed change waits for its rollback.
        private Live<SkinInfo>? rollbackSkin;
        private Live<SkinInfo>? pendingSwitchTarget;

        public SkinWorkshopScreen(SkinInfo? initialSkin = null)
        {
            this.initialSkin = initialSkin;
            FooterContent.Value = ScreenFooterContent.Argon(leftButtons: createFooterButtons);
        }

        private IReadOnlyList<ScreenFooterButton> createFooterButtons()
        {
            resetButton = new ScreenFooterButton
            {
                Text = "Reset",
                Icon = FontAwesome.Solid.Undo,
                AccentColour = colours.Blue1,
                TooltipText = "Return this category to the skin's values (F2)",
                Action = ResetCategory,
            };
            compareButton = new ScreenFooterButton
            {
                Text = "Compare",
                Icon = FontAwesome.Solid.Adjust,
                AccentColour = colours.Purple1,
                TooltipText = "Show the skin without retouches (F3)",
                Action = ComparingOriginal.Toggle,
            };
            saveButton = new ScreenFooterButton
            {
                Text = "Save",
                Icon = FontAwesome.Solid.Save,
                AccentColour = colours.Pink1,
                TooltipText = "Save the retouches of this skin (Ctrl+S)",
                Action = Save,
            };

            updateFooterState();
            return new[] { resetButton, compareButton, saveButton };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var available = skins.GetAllUsableSkins().Where(s => s.ID != SkinInfo.RANDOM_SKIN).ToList();
            Guid wanted = initialSkin?.ID ?? skins.CurrentSkinInfo.Value.ID;
            EditedSkin.Value = available.FirstOrDefault(s => s.ID == wanted) ?? skins.CurrentSkinInfo.Value;

            selector = new SkinSelector
            {
                RelativeSizeAxes = Axes.X,
                Items = available,
            };

            AddInternal(new OsuContextMenuContainer
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = Toolbar.HEIGHT, Bottom = ScreenFooter.HEIGHT },
                Child = new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = new Vector2(1280, 620),
                    Strategy = DrawSizePreservationStrategy.Minimum,
                    Child = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Horizontal = 30, Vertical = 16 },
                        Children = new Drawable[]
                        {
                            new GridContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                Padding = new MarginPadding { Top = 36 + gap },
                                ColumnDimensions = new[]
                                {
                                    new Dimension(GridSizeMode.Absolute, category_width),
                                    new Dimension(GridSizeMode.Absolute, gap),
                                    new Dimension(),
                                    new Dimension(GridSizeMode.Absolute, gap),
                                    new Dimension(GridSizeMode.Absolute, settings_width),
                                },
                                Content = new[]
                                {
                                    new Drawable[]
                                    {
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Masking = true,
                                            CornerRadius = 8,
                                            Child = CategoryList = new WorkshopCategoryList { RelativeSizeAxes = Axes.Both },
                                        },
                                        Empty(),
                                        PreviewArea = new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Masking = true,
                                            CornerRadius = 8,
                                            Children = new Drawable[]
                                            {
                                                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                                                new FillFlowContainer
                                                {
                                                    Anchor = Anchor.Centre,
                                                    Origin = Anchor.Centre,
                                                    AutoSizeAxes = Axes.Both,
                                                    Direction = FillDirection.Vertical,
                                                    Spacing = new Vector2(0, 6),
                                                    Children = new Drawable[]
                                                    {
                                                        previewName = new OsuSpriteText
                                                        {
                                                            Anchor = Anchor.TopCentre,
                                                            Origin = Anchor.TopCentre,
                                                            Font = OsuFont.GetFont(size: 22, weight: FontWeight.SemiBold),
                                                        },
                                                        previewState = new OsuSpriteText
                                                        {
                                                            Anchor = Anchor.TopCentre,
                                                            Origin = Anchor.TopCentre,
                                                            Font = OsuFont.GetFont(size: 14),
                                                            Colour = RitsuCollectionStyle.SecondaryText,
                                                        },
                                                    },
                                                },
                                            },
                                        },
                                        Empty(),
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Masking = true,
                                            CornerRadius = 8,
                                            Child = SettingsPanel = new WorkshopSettingsPanel { RelativeSizeAxes = Axes.Both },
                                        },
                                    },
                                },
                            },
                            // The header is drawn last so the selector's menu opens above the panels.
                            new GridContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 36,
                                ColumnDimensions = new[]
                                {
                                    new Dimension(GridSizeMode.Absolute, category_width),
                                    new Dimension(GridSizeMode.Absolute, gap),
                                    new Dimension(),
                                    new Dimension(GridSizeMode.Absolute, gap),
                                    new Dimension(GridSizeMode.Absolute, settings_width),
                                },
                                Content = new[]
                                {
                                    new[]
                                    {
                                        WorkshopCategoryList.CreateHeader(out _, out var headerTitle, out _, colours, FontAwesome.Solid.PaintBrush),
                                        Empty(),
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Child = selector,
                                        },
                                        Empty(),
                                        saveState = new OsuSpriteText
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                        },
                                    },
                                },
                            },
                        },
                    },
                },
            });

            headerTitle.Text = "Skin Workshop";
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            CategoryList.Current.BindTo(SelectedCategory);
            CategoryList.Style.BindTo(Style);
            CategoryList.Draft.BindTo(Draft);
            SettingsPanel.Category.BindTo(SelectedCategory);
            SettingsPanel.Style.BindTo(Style);
            SettingsPanel.Draft.BindTo(Draft);
            selector.Current.BindTo(EditedSkin);

            Draft.BindValueChanged(_ => updateUnsaved());
            HasUnsavedChanges.BindValueChanged(_ => updateFooterState());
            SelectedCategory.BindValueChanged(_ => updateFooterState());
            ComparingOriginal.BindValueChanged(_ => updatePreviewText());
            EditedSkin.BindValueChanged(onEditedSkinChanged);

            loadSkin();
        }

        private void onEditedSkinChanged(ValueChangedEvent<Live<SkinInfo>> change)
        {
            if (revertingSkin)
                return;

            var dialogs = dialogOverlay;

            if (!HasUnsavedChanges.Value || switchConfirmed || dialogs == null)
            {
                loadSkin();
                return;
            }

            // Several changes can arrive before the rollback runs: always return to the skin whose draft is
            // unsaved (the first old value), and remember only the latest requested skin.
            pendingSwitchTarget = change.NewValue;

            if (rollbackSkin != null)
                return;

            rollbackSkin = change.OldValue;

            // Undo the change until the player decides. Scheduled, because setting a bindable from its own
            // change callback would leave the bound selector showing the wrong skin.
            Schedule(() =>
            {
                Live<SkinInfo> previous = rollbackSkin;
                Live<SkinInfo> target = pendingSwitchTarget!;
                rollbackSkin = null;
                pendingSwitchTarget = null;

                revertingSkin = true;
                EditedSkin.Value = previous;
                revertingSkin = false;

                if (dialogs.CurrentDialog is WorkshopUnsavedChangesDialog existing)
                {
                    existing.Flash();
                    return;
                }

                dialogs.Push(new WorkshopUnsavedChangesDialog(skinName(previous),
                    save: () =>
                    {
                        // Save under the skin the draft belongs to, whatever the selection shows by then.
                        saveTo(previous);
                        switchTo(target);
                    },
                    discard: () => switchTo(target),
                    cancel: () => { }));
            });
        }

        private void switchTo(Live<SkinInfo> target)
        {
            switchConfirmed = true;

            try
            {
                EditedSkin.Value = target;
            }
            finally
            {
                switchConfirmed = false;
            }
        }

        private void loadSkin()
        {
            Style.Value = EditedSkin.Value.PerformRead(WorkshopSkinStyles.StyleOf);
            lastSaved = skins.RetouchStore.Load(EditedSkin.Value.ID);
            Draft.Value = lastSaved.Clone();
            updateUnsaved();
            updatePreviewText();
        }

        /// <summary>Saves the draft as the retouches of <see cref="EditedSkin"/>.</summary>
        public void Save() => saveTo(EditedSkin.Value);

        private void saveTo(Live<SkinInfo> skin)
        {
            var saved = Draft.Value.Clone();
            skins.RetouchStore.Save(skin.ID, saved);
            lastSaved = saved.Clone();
            updateUnsaved();
        }

        /// <summary>Returns every value of the selected category to the skin's own.</summary>
        public void ResetCategory()
        {
            var copy = Draft.Value.Clone();
            WorkshopSettingsPanel.Clear(copy, SelectedCategory.Value);
            Draft.Value = copy;
        }

        private void updateUnsaved()
        {
            HasUnsavedChanges.Value = JsonConvert.SerializeObject(Draft.Value) != JsonConvert.SerializeObject(lastSaved);
            updateFooterState();
        }

        private void updateFooterState()
        {
            if (saveState != null)
            {
                saveState.Text = HasUnsavedChanges.Value ? "Unsaved changes" : Draft.Value.IsEmpty ? "No retouches" : "Saved";
                saveState.Colour = HasUnsavedChanges.Value ? colours.Pink1 : RitsuCollectionStyle.SecondaryText;
            }

            if (resetButton != null)
                resetButton.Enabled.Value = WorkshopSettingsPanel.HasValues(Draft.Value, SelectedCategory.Value);
            if (saveButton != null)
                saveButton.Enabled.Value = HasUnsavedChanges.Value;
            if (compareButton != null)
                compareButton.OverlayState.Value = ComparingOriginal.Value ? Visibility.Visible : Visibility.Hidden;
        }

        private void updatePreviewText()
        {
            previewName.Text = skinName(EditedSkin.Value);
            previewState.Text = ComparingOriginal.Value ? "Showing the skin without retouches" : "Preview";
            updateFooterState();
        }

        private static string skinName(Live<SkinInfo> skin) => skin.PerformRead(s => s.ToString());

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (!e.Repeat && !e.AltPressed && !e.ShiftPressed && !e.SuperPressed)
            {
                if (!e.ControlPressed && e.Key == Key.F2)
                {
                    press(resetButton, ResetCategory);
                    return true;
                }

                if (!e.ControlPressed && e.Key == Key.F3)
                {
                    press(compareButton, ComparingOriginal.Toggle);
                    return true;
                }

                if (e.ControlPressed && e.Key == Key.S)
                {
                    press(saveButton, Save);
                    return true;
                }
            }

            if (e.Key == Key.Escape && !e.Repeat)
            {
                if (selector.MenuOpen)
                    selector.CloseMenu();
                else
                    this.Exit();
                return true;
            }

            return base.OnKeyDown(e);
        }

        // Shortcuts press the footer module so they play the same click sound as a mouse click.
        private static void press(ScreenFooterButton? button, Action fallback)
        {
            if (button is { IsLoaded: true, IsPresent: true })
            {
                if (button.Enabled.Value)
                    button.TriggerClickWithSound();
            }
            else
                fallback();
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            if (!exitConfirmed && HasUnsavedChanges.Value && dialogOverlay != null)
            {
                if (dialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog existing)
                {
                    existing.Flash();
                    return true;
                }

                dialogOverlay.Push(new WorkshopUnsavedChangesDialog(skinName(EditedSkin.Value),
                    save: () =>
                    {
                        Save();
                        confirmExit();
                    },
                    discard: confirmExit,
                    cancel: () => { }));
                return true;
            }

            return base.OnExiting(e);
        }

        private void confirmExit()
        {
            exitConfirmed = true;
            if (this.IsCurrentScreen())
                this.Exit();
        }

        private partial class SkinSelector : ShearedDropdown<Live<SkinInfo>>
        {
            public SkinSelector()
                : base("Skin")
            {
            }

            public bool MenuOpen => Menu.State == MenuState.Open;

            public void CloseMenu() => Menu.Close();

            protected override LocalisableString GenerateItemText(Live<SkinInfo> item) => item.PerformRead(s => s.ToString());
        }
    }
}
