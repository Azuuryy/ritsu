// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Framework.Threading;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Overlays.Toolbar;
using osu.Game.Screens.Footer;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Input;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Retouches any installed skin without changing its files: the player edits a draft by category,
    /// compares it with the skin and saves it to the retouch store. The selector never changes the current skin.
    /// </summary>
    public partial class SkinWorkshopScreen : OsuScreen, IHandleDroppedFile
    {
        private const float category_width = 220;
        private const float settings_width = 320;
        private const float gap = 10;
        private const float simulation_height = 180;

        /// <summary>The skin being retouched. Changing it with unsaved changes asks first, and is undone if the player cancels.</summary>
        public readonly Bindable<Live<SkinInfo>> EditedSkin = new Bindable<Live<SkinInfo>>();

        /// <summary>The retouches being edited. Edits assign a new instance so bindings fire; never mutate the current value.</summary>
        public readonly Bindable<SkinRetouches> Draft = new Bindable<SkinRetouches>(new SkinRetouches());

        public readonly BindableBool HasUnsavedChanges = new BindableBool();

        /// <summary>While true, the centre shows the gameplay preview instead of the library (Tab).</summary>
        public readonly BindableBool ShowingGameplay = new BindableBool();

        /// <summary>While true, the preview shows the skin without retouches.</summary>
        public readonly BindableBool ComparingOriginal = new BindableBool();

        /// <summary>The category whose settings are shown.</summary>
        public readonly Bindable<WorkshopCategory> SelectedCategory = new Bindable<WorkshopCategory>(WorkshopCategory.Cursor);

        /// <summary>The style of <see cref="EditedSkin"/>, which decides the categories and controls shown.</summary>
        public readonly Bindable<WorkshopSkinStyle> Style = new Bindable<WorkshopSkinStyle>();

        /// <summary>
        /// Ritsu: the Gameplay category's editor, while that category is selected (Skin Workshop interfaces, part 1).
        /// Selecting another category drops it and keeps its draft for the next visit.
        /// </summary>
        public WorkshopGameplayEditor? GameplayEditor { get; private set; }

        /// <summary>Ritsu: the right column of the Gameplay category.</summary>
        public WorkshopGameplayPanel GameplayPanel { get; private set; } = null!;

        [Resolved(CanBeNull = true)]
        private RitsuInterfaceStore? interfaceStore { get; set; }

        private Container gameplayCentre = null!;
        private Container retouchCentre = null!;
        private Drawable retouchRight = null!;
        private Container gameplayRight = null!;

        // Ritsu: the interface draft kept while another category is selected.
        private RitsuInterfaceVersion? keptInterfaceDraft;
        private bool keptInterfaceEdited;
        private bool retouchesUnsaved;
        private bool lastInterfaceUnsaved;

        // Ritsu: the centre region renders the selected skin in gameplay.
        public WorkshopPreview PreviewArea { get; private set; } = null!;

        public WorkshopSimulation Simulation { get; private set; } = null!;

        /// <summary>The library of every installed skin's elements, shown in the centre by default.</summary>
        public WorkshopLibrary Library { get; private set; } = null!;

        private GridContainer simulationColumn = null!;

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

        // Ritsu: capture the selected skin ID before crossing to the screen load thread.
        private readonly Guid? initialSkinId;

        private SkinSelector selector = null!;

        // Ritsu: files dropped on the window, gathered for a moment so one drop of many files opens one dialog.
        private readonly List<string> droppedFiles = new List<string>();
        private ScheduledDelegate? showDroppedFiles;

        public WorkshopDropDialog DropDialog { get; private set; } = null!;
        private Container selectorRow = null!;
        private OsuSpriteText saveState = null!;

        private ScreenFooterButton? resetButton;
        private ScreenFooterButton? compareButton;
        private ScreenFooterButton? saveButton;
        private ScreenFooterButton? libraryButton;

        /// <summary>Shows the library in the centre: the retouch library, or the component library on Gameplay.</summary>
        internal ScreenFooterButton LibraryButton => libraryButton!;
        private ScreenFooterButton? fullPreviewButton;

        /// <summary>Gameplay fills the screen, without the workshop or the editing tools, until the player returns (Esc, F4).</summary>
        public readonly BindableBool FullPreview = new BindableBool();

        /// <summary>Returns from the full preview.</summary>
        public OsuClickableContainer FullPreviewExitButton { get; private set; } = null!;

        /// <summary>Shows the library over the full preview.</summary>
        public OsuClickableContainer FullPreviewLibraryButton { get; private set; } = null!;

        private FillFlowContainer fullPreviewButtons = null!;

        // Whether the retouch library was shown when the full preview began, to show it again after.
        private bool libraryBeforeFullPreview;

        private Container fullPreviewLayer = null!;
        private Container fullPreviewHolder = null!;
        private OverlayActivation activationBeforeFullPreview;

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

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
            // Ritsu: the supplied skin may be a thread-bound Realm object.
            initialSkinId = initialSkin?.ID;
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
                Action = resetShown,
            };
            compareButton = new ScreenFooterButton
            {
                Text = "Compare",
                Icon = FontAwesome.Solid.Adjust,
                AccentColour = colours.Purple1,
                TooltipText = "Show the skin without retouches (F3)",
                Action = compareShown,
            };
            saveButton = new ScreenFooterButton
            {
                Text = "Save",
                Icon = FontAwesome.Solid.Save,
                AccentColour = colours.Pink1,
                TooltipText = "Save the retouches of this skin (Ctrl+S)",
                Action = saveShown,
            };

            libraryButton = new ScreenFooterButton
            {
                Text = "Library",
                Icon = FontAwesome.Solid.ThLarge,
                AccentColour = colours.Lime1,
                TooltipText = "Show the library instead of the gameplay preview (Tab)",
                Action = toggleLibrary,
            };

            fullPreviewButton = new ScreenFooterButton
            {
                Text = "Full preview",
                Icon = FontAwesome.Solid.Expand,
                AccentColour = colours.Orange1,
                TooltipText = "Show gameplay on the whole screen, as in game (F4; Esc to return)",
                Action = FullPreview.Toggle,
            };

            updateFooterState();
            return new[] { resetButton, compareButton, saveButton, libraryButton, fullPreviewButton };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var available = skins.GetAllUsableSkins().Where(s => s.ID != SkinInfo.RANDOM_SKIN).ToList();
            // Ritsu: only the ID is needed to resolve the initial preview skin.
            Guid wanted = initialSkinId ?? skins.CurrentSkinInfo.Value.ID;
            EditedSkin.Value = available.FirstOrDefault(s => s.ID == wanted) ?? skins.CurrentSkinInfo.Value;

            CategoryList = new WorkshopCategoryList { RelativeSizeAxes = Axes.Both, GameplayAvailable = interfaceStore != null };

            selector = new SkinSelector
            {
                RelativeSizeAxes = Axes.X,
                Items = available,
            };

            AddInternal(new OsuContextMenuContainer
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = Toolbar.HEIGHT, Bottom = ScreenFooter.HEIGHT },
                // Ritsu: colour pickers and the import file chooser open as popovers, which need a container on the screen.
                Child = new PopoverContainer
                {
                    RelativeSizeAxes = Axes.Both,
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
                                            Child = CategoryList,
                                        },
                                        Empty(),
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Children = new Drawable[]
                                            {
                                                // Ritsu: the centre shows the library; the gameplay preview stays loaded behind it, so it is ready when shown.
                                                retouchCentre = new Container
                                                {
                                                    RelativeSizeAxes = Axes.Both,
                                                    Children = new Drawable[]
                                                    {
                                                        // Behind the library, also once it returns from the full preview.
                                                        PreviewArea = new WorkshopPreview { Alpha = 0, AlwaysPresent = true, Depth = 1 },
                                                        Library = new WorkshopLibrary { RelativeSizeAxes = Axes.Both },
                                                    },
                                                },
                                                // Ritsu: the Gameplay category's editable preview, while it is selected.
                                                gameplayCentre = new Container
                                                {
                                                    RelativeSizeAxes = Axes.Both,
                                                    Masking = true,
                                                    CornerRadius = 8,
                                                    Alpha = 0,
                                                },
                                            },
                                        },
                                        Empty(),
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Children = new[]
                                            {
                                                // Ritsu: the simulation sits above the settings it shows.
                                                retouchRight = simulationColumn = new GridContainer
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Content = new[]
                                            {
                                                // Kept running while hidden, so its views are ready when a category shows them again.
                                                new Drawable[] { Simulation = new WorkshopSimulation { RelativeSizeAxes = Axes.Both, AlwaysPresent = true } },
                                                new[] { Empty() },
                                                new Drawable[]
                                                {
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
                                                // Ritsu: the Gameplay category's versions, layers and element settings.
                                                gameplayRight = new Container
                                                {
                                                    RelativeSizeAxes = Axes.Both,
                                                    Masking = true,
                                                    CornerRadius = 8,
                                                    Alpha = 0,
                                                    Child = GameplayPanel = new WorkshopGameplayPanel { RelativeSizeAxes = Axes.Both },
                                                },
                                            },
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
                                        createHeader(),
                                        Empty(),
                                        // Ritsu: the row keeps a fixed height, so the selector stays in place and its menu only grows downwards.
                                        selectorRow = new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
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
                },
            });

            // Ritsu: above the panels and the selector, scaled like them.
            AddInternal(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = Toolbar.HEIGHT, Bottom = ScreenFooter.HEIGHT },
                Child = new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = new Vector2(1280, 620),
                    Strategy = DrawSizePreservationStrategy.Minimum,
                    Child = DropDialog = new WorkshopDropDialog(importDropped),
                },
            });

            // Ritsu: the full preview, above everything the workshop shows.
            AddInternal(fullPreviewLayer = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Alpha = 0,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.Black },
                    // Elements are edited in the full preview too: their menus need a container of their own here.
                    new OsuContextMenuContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = fullPreviewHolder = new Container { RelativeSizeAxes = Axes.Both },
                    },
                    fullPreviewButtons = new FillFlowContainer
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        Margin = new MarginPadding(16),
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(8, 0),
                        Children = new Drawable[]
                        {
                            FullPreviewLibraryButton = createFullPreviewButton(FontAwesome.Solid.ThLarge, "Library (Tab)", "Show the library", toggleLibrary),
                            FullPreviewExitButton = createFullPreviewButton(FontAwesome.Solid.Compress, "Back (Esc)", "Back to the workshop", () => FullPreview.Value = false),
                        },
                    },
                },
            });

        }

        private Drawable createHeader()
        {
            var header = WorkshopCategoryList.CreateHeader(out _, out var title, out _, colours, FontAwesome.Solid.PaintBrush);
            title.Text = "Skin Workshop";
            return header;
        }

        private bool onGameplay => SelectedCategory.Value == WorkshopCategory.Gameplay && interfaceStore != null;

        // Ritsu: the interface has unsaved changes, in the editor or kept from an earlier visit to Gameplay.
        private bool interfaceUnsaved => GameplayEditor?.HasUnsavedChanges ?? keptInterfaceEdited;

        private string interfaceName => GameplayEditor?.EditedName ?? keptInterfaceDraft?.Name ?? interfaceStore?.Active?.Name ?? "Gameplay";

        private void onCategoryChanged(ValueChangedEvent<WorkshopCategory> change)
        {
            FullPreview.Value = false;

            bool gameplay = onGameplay;

            if (gameplay && GameplayEditor == null)
            {
                gameplayCentre.Add(GameplayEditor = new WorkshopGameplayEditor(keptInterfaceDraft, keptInterfaceEdited) { RelativeSizeAxes = Axes.Both });
                GameplayEditor.EditedSkin.BindTo(EditedSkin);
                GameplayEditor.Draft.BindTo(Draft);
                GameplayEditor.Comparing.BindValueChanged(_ => updateFooterState());
                GameplayEditor.ShowLibrary.BindValueChanged(_ => updateFooterState());
                GameplayPanel.Attach(GameplayEditor);
                keptInterfaceDraft = null;
                keptInterfaceEdited = false;
            }
            else if (!gameplay && GameplayEditor != null)
                dropGameplayEditor();

            retouchCentre.FadeTo(gameplay ? 0 : 1, 150, Easing.OutQuint);
            retouchRight.FadeTo(gameplay ? 0 : 1, 150, Easing.OutQuint);
            gameplayCentre.FadeTo(gameplay ? 1 : 0, 150, Easing.OutQuint);
            gameplayRight.FadeTo(gameplay ? 1 : 0, 150, Easing.OutQuint);
            updateFooterState();
        }

        private static OsuClickableContainer createFullPreviewButton(IconUsage icon, string text, string tooltip, Action action) => new OsuClickableContainer
        {
            AutoSizeAxes = Axes.Both,
            Masking = true,
            CornerRadius = 8,
            Action = action,
            TooltipText = tooltip,
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface, Alpha = 0.85f },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8, 0),
                    Padding = new MarginPadding { Horizontal = 14, Vertical = 8 },
                    Children = new Drawable[]
                    {
                        new SpriteIcon { Icon = icon, Size = new Vector2(14), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        new OsuSpriteText
                        {
                            Text = text,
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                        },
                    },
                },
            },
        };

        // The centre's Library module: the component library on Gameplay, the retouch library elsewhere.
        private void toggleLibrary()
        {
            if (onGameplay)
                GameplayEditor?.ShowLibrary.Toggle();
            else
                ShowingGameplay.Toggle();
        }

        // Moves the gameplay preview to the whole screen and back: the Gameplay editor (still editable), or the
        // retouch categories' preview. The toolbar and the footer hide meanwhile.
        private void updateFullPreview(ValueChangedEvent<bool> change)
        {
            if (change.NewValue && onGameplay && GameplayEditor == null)
            {
                FullPreview.Value = false;
                return;
            }

            var editor = GameplayEditor;

            if (change.NewValue)
            {
                if (onGameplay)
                {
                    gameplayCentre.Remove(editor!, false);
                    fullPreviewHolder.Add(editor!);
                    editor!.Previewing.Value = true;
                }
                else
                {
                    // The library comes along, hidden: Tab shows it over the gameplay.
                    libraryBeforeFullPreview = !ShowingGameplay.Value;
                    retouchCentre.Remove(PreviewArea, false);
                    retouchCentre.Remove(Library, false);
                    fullPreviewHolder.Add(PreviewArea);
                    fullPreviewHolder.Add(Library);
                    PreviewArea.FinishTransforms();
                    PreviewArea.Alpha = 1;
                    // The full preview shows gameplay as in game, with the HUD and the interface.
                    PreviewArea.ShowingHud.Value = true;
                    ShowingGameplay.Value = true;
                }

                activationBeforeFullPreview = OverlayActivationMode.Value;
                OverlayActivationMode.Value = OverlayActivation.Disabled;
                game?.Toolbar.Hide();
                Footer?.Hide();
                fullPreviewLayer.FadeIn(150, Easing.OutQuint);
                fullPreviewButtons.FadeIn().Delay(2500).FadeTo(0.35f, 500);
            }
            else
            {
                if (editor != null && editor.Parent == fullPreviewHolder)
                {
                    fullPreviewHolder.Remove(editor, false);
                    gameplayCentre.Add(editor);
                    editor.Previewing.Value = false;
                }

                if (PreviewArea.Parent == fullPreviewHolder)
                {
                    fullPreviewHolder.Remove(PreviewArea, false);
                    fullPreviewHolder.Remove(Library, false);
                    retouchCentre.Add(PreviewArea);
                    retouchCentre.Add(Library);
                    PreviewArea.ShowingHud.Value = false;
                    ShowingGameplay.Value = !libraryBeforeFullPreview;
                    PreviewArea.FinishTransforms();
                    Library.FinishTransforms();
                    PreviewArea.Alpha = ShowingGameplay.Value ? 1 : 0;
                    Library.Alpha = ShowingGameplay.Value ? 0 : 1;
                }

                if (fullPreviewLayer.Alpha > 0)
                {
                    OverlayActivationMode.Value = activationBeforeFullPreview;
                    game?.Toolbar.Show();
                    Footer?.Show();
                }

                fullPreviewLayer.FadeOut(150, Easing.OutQuint);
            }
        }

        // Drops the editor and its preview; its draft is kept, unsaved changes included, for the next visit.
        private void dropGameplayEditor()
        {
            if (GameplayEditor == null)
                return;

            (keptInterfaceDraft, keptInterfaceEdited) = GameplayEditor.Kept;
            GameplayPanel.Attach(null);
            GameplayEditor.Stop();
            gameplayCentre.Remove(GameplayEditor, true);
            GameplayEditor = null;
        }

        private void saveInterface()
        {
            if (GameplayEditor != null)
                GameplayEditor.Save();
            else if (keptInterfaceEdited && keptInterfaceDraft != null && interfaceStore != null)
            {
                interfaceStore.Save(Overlays.SkinEditor.RitsuInterfaceEditSession.Clone(keptInterfaceDraft));
                interfaceStore.ActiveID = keptInterfaceDraft.ID;
            }

            keptInterfaceEdited = false;
            updateUnsaved();
        }

        private void discardInterface()
        {
            GameplayEditor?.Discard();
            keptInterfaceDraft = null;
            keptInterfaceEdited = false;
            updateUnsaved();
        }

        // Ritsu: Save writes the retouches and the interface.
        private void saveShown()
        {
            if (retouchesUnsaved)
                Save();
            if (interfaceUnsaved)
                saveInterface();
        }

        /// <summary>Ritsu: the one prompt about unsaved retouches and interface; its Save and Discard act on both.</summary>
        private void confirmUnsaved(Live<SkinInfo> skin, Action save, Action discard)
        {
            if (dialogOverlay == null)
                return;

            if (dialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog existing)
            {
                existing.Flash();
                return;
            }

            bool retouches = retouchesUnsaved;
            bool interfaceChanges = interfaceUnsaved;

            Action saveBoth = () =>
            {
                if (interfaceChanges)
                    saveInterface();
                save();
            };
            Action discardBoth = () =>
            {
                if (interfaceChanges)
                    discardInterface();
                discard();
            };

            dialogOverlay.Push(retouches && interfaceChanges
                ? WorkshopUnsavedChangesDialog.ForBoth(skinName(skin), interfaceName, saveBoth, discardBoth, () => { })
                : interfaceChanges
                    ? WorkshopUnsavedChangesDialog.ForInterface(interfaceName, saveBoth, discardBoth, () => { })
                    : new WorkshopUnsavedChangesDialog(skinName(skin), saveBoth, discardBoth, () => { }));
        }

        protected override void Update()
        {
            base.Update();

            // Centre the header in its row; the open menu hangs below it and never moves it.
            selector.Y = (selectorRow.DrawHeight - selector.HeaderHeight) / 2;

            // Ritsu: the interface draft has no bindable; follow it here for the unsaved state.
            if (interfaceUnsaved != lastInterfaceUnsaved)
            {
                lastInterfaceUnsaved = interfaceUnsaved;
                updateUnsaved();
            }

            // Ritsu: on Gameplay, Reset applies while the draft has layers; the draft has no bindable either.
            if (onGameplay && resetButton != null)
                resetButton.Enabled.Value = GameplayEditor?.Session?.Draft?.Layers.Count > 0;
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
            Library.Category.BindTo(SelectedCategory);
            Library.Style.BindTo(Style);
            Library.EditedSkin.BindTo(EditedSkin);
            Library.Draft.BindTo(Draft);

            Draft.BindValueChanged(_ => updateUnsaved());
            HasUnsavedChanges.BindValueChanged(_ => updateFooterState());
            SelectedCategory.BindValueChanged(_ => updateFooterState());
            // Ritsu: keep the compare button in sync with the preview.
            ComparingOriginal.BindValueChanged(_ => updateFooterState());
            ShowingGameplay.BindValueChanged(showing =>
            {
                // The full preview always shows gameplay, under the library when it is shown.
                PreviewArea.FadeTo(showing.NewValue || PreviewArea.Parent == fullPreviewHolder ? 1 : 0, 150, Easing.OutQuint);
                Library.FadeTo(showing.NewValue ? 0 : 1, 150, Easing.OutQuint);
                updateFooterState();
            });
            EditedSkin.BindValueChanged(onEditedSkinChanged);

            SelectedCategory.BindValueChanged(onCategoryChanged, true);
            FullPreview.BindValueChanged(updateFullPreview);

            loadSkin();

            // Ritsu: only the workshop preview consumes the unsaved draft.
            PreviewArea.EditedSkin.BindTo(EditedSkin);
            PreviewArea.Draft.BindTo(Draft);
            PreviewArea.ComparingOriginal.BindTo(ComparingOriginal);
            Simulation.EditedSkin.BindTo(EditedSkin);
            Simulation.Draft.BindTo(Draft);
            Simulation.ComparingOriginal.BindTo(ComparingOriginal);
            Simulation.Category.BindTo(SelectedCategory);

            // Ritsu: Sounds and Elements use the full settings column.
            SelectedCategory.BindValueChanged(category =>
            {
                bool shows = WorkshopSimulation.Shows(category.NewValue);
                Simulation.Alpha = shows ? 1 : 0;
                simulationColumn.RowDimensions = new[]
                {
                    new Dimension(GridSizeMode.Absolute, shows ? simulation_height : 0),
                    new Dimension(GridSizeMode.Absolute, shows ? gap : 0),
                    new Dimension(),
                };
            }, true);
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

                confirmUnsaved(previous,
                    save: () =>
                    {
                        // Save under the skin the draft belongs to, whatever the selection shows by then.
                        if (retouchesUnsaved)
                            saveTo(previous);
                        switchTo(target);
                    },
                    discard: () => switchTo(target));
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
            var style = EditedSkin.Value.PerformRead(WorkshopSkinStyles.StyleOf);

            // Ritsu: controls the draft does not set show the skin's own values, read from an instance without retouches.
            using (var baseSkin = EditedSkin.Value.PerformRead(info => skins.GetSkin(info, new SkinRetouches())))
                SettingsPanel.Defaults.Value = WorkshopSkinDefaults.From(baseSkin, style == WorkshopSkinStyle.Legacy);

            Style.Value = style;
            lastSaved = skins.RetouchStore.Load(EditedSkin.Value.ID);
            Draft.Value = lastSaved.Clone();
            updateUnsaved();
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

        // Ritsu: on Gameplay, Reset empties the interface version (until saved) and Compare shows the screen without it.
        private void resetShown()
        {
            if (onGameplay)
                GameplayEditor?.RevertToDefault();
            else
                ResetCategory();
        }

        private void compareShown()
        {
            if (onGameplay)
                GameplayEditor?.Comparing.Toggle();
            else
                ComparingOriginal.Toggle();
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
            retouchesUnsaved = JsonConvert.SerializeObject(Draft.Value) != JsonConvert.SerializeObject(lastSaved);
            // Ritsu: one unsaved state for the retouches and the interface.
            HasUnsavedChanges.Value = retouchesUnsaved || interfaceUnsaved;
            updateFooterState();
        }

        private void updateFooterState()
        {
            // Ritsu: on Gameplay, Reset empties the version and Compare shows the screen without it.
            if (onGameplay)
            {
                if (saveState != null)
                {
                    saveState.Text = HasUnsavedChanges.Value ? "Unsaved changes" : interfaceStore!.Active == null ? "No interface" : "Saved";
                    saveState.Colour = HasUnsavedChanges.Value ? colours.Pink1 : RitsuCollectionStyle.SecondaryText;
                }

                if (saveButton != null)
                    saveButton.Enabled.Value = HasUnsavedChanges.Value;
                if (resetButton != null)
                    resetButton.Enabled.Value = GameplayEditor?.Session?.Draft?.Layers.Count > 0;
                if (compareButton != null)
                {
                    compareButton.Enabled.Value = true;
                    compareButton.OverlayState.Value = GameplayEditor?.Comparing.Value == true ? Visibility.Visible : Visibility.Hidden;
                }

                if (libraryButton != null)
                {
                    libraryButton.Enabled.Value = true;
                    libraryButton.OverlayState.Value = GameplayEditor?.ShowLibrary.Value == true ? Visibility.Visible : Visibility.Hidden;
                }

                if (fullPreviewButton != null)
                    fullPreviewButton.Enabled.Value = true;
                return;
            }

            if (fullPreviewButton != null)
                fullPreviewButton.Enabled.Value = true;

            if (compareButton != null)
                compareButton.Enabled.Value = true;
            if (libraryButton != null)
                libraryButton.Enabled.Value = true;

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
            // Lit while the library is shown, as on Gameplay.
            if (libraryButton != null)
                libraryButton.OverlayState.Value = ShowingGameplay.Value ? Visibility.Hidden : Visibility.Visible;
        }

        /// <summary>
        /// Takes image and sound files dropped on the window while the workshop is open, when the edited skin has an element
        /// they can replace. Other files (skins, beatmaps) keep the game's usual import.
        /// </summary>
        public bool HandleDroppedFile(string path)
        {
            // Called from the window's thread: the style read here may be a frame old, which only decides whether to take the file.
            var style = Style.Value;
            if (!WorkshopFileTargets.All(style).Any(t => t.Accepts(path)))
                return false;

            lock (droppedFiles)
                droppedFiles.Add(path);

            Schedule(() =>
            {
                showDroppedFiles?.Cancel();
                showDroppedFiles = Scheduler.AddDelayed(showDropDialog, 100);
            });

            return true;
        }

        private void showDropDialog()
        {
            string[] paths;

            lock (droppedFiles)
            {
                paths = droppedFiles.ToArray();
                droppedFiles.Clear();
            }

            if (!this.IsCurrentScreen() || paths.Length == 0)
                return;

            DropDialog.AddFiles(paths, Style.Value);
            if (DropDialog.Rows.Any())
                DropDialog.Show();
        }

        private void importDropped(IReadOnlyList<(string Path, WorkshopFileTarget Target)> files)
        {
            foreach (var (path, target) in files)
                SettingsPanel.ImportFile(target, path);
        }

        private static string skinName(Live<SkinInfo> skin) => skin.PerformRead(s => s.ToString());

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (!e.Repeat && !e.AltPressed && !e.ShiftPressed && !e.SuperPressed)
            {
                if (!e.ControlPressed && e.Key == Key.F2)
                {
                    press(resetButton, resetShown);
                    return true;
                }

                if (!e.ControlPressed && e.Key == Key.F4)
                {
                    press(fullPreviewButton, FullPreview.Toggle);
                    return true;
                }

                if (!e.ControlPressed && e.Key == Key.F3)
                {
                    press(compareButton, compareShown);
                    return true;
                }

                if (!e.ControlPressed && e.Key == Key.Tab)
                {
                    // Tab switches the view from the search field too.
                    GetContainingFocusManager()?.ChangeFocus(null);

                    // Ritsu: on Gameplay, Tab shows the component library instead of the preview.
                    press(libraryButton, toggleLibrary);
                    return true;
                }

                if (e.ControlPressed && e.Key == Key.S)
                {
                    press(saveButton, saveShown);
                    return true;
                }
            }

            if (e.Key == Key.Escape && !e.Repeat)
            {
                if (FullPreview.Value)
                    FullPreview.Value = false;
                else if (DropDialog.State.Value == Visibility.Visible)
                    DropDialog.Hide();
                else if (selector.MenuOpen)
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

        // Ritsu: Back (Esc, the back button) returns from the full preview rather than leaving the workshop.
        public override bool OnBackButton()
        {
            if (!FullPreview.Value)
                return base.OnBackButton();

            FullPreview.Value = false;
            return true;
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            // Ritsu: leaving (or closing the game) returns from the full preview first, so its prompt and the toolbar show.
            FullPreview.Value = false;

            // Ritsu: one prompt for unsaved retouches and interface.
            // Read now: the bindable follows the interface on the next frame only.
            if (!exitConfirmed && (retouchesUnsaved || interfaceUnsaved) && dialogOverlay != null)
            {
                confirmUnsaved(EditedSkin.Value,
                    save: () =>
                    {
                        if (retouchesUnsaved)
                            Save();
                        confirmExit();
                    },
                    discard: confirmExit);
                return true;
            }

            // Ritsu: retire the preview and its owned skin once the exit is accepted.
            if (base.OnExiting(e))
                return true;

            PreviewArea.Stop();
            Simulation.Stop();
            GameplayEditor?.Stop();
            return false;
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

            public float HeaderHeight => Header.DrawHeight;

            public void CloseMenu() => Menu.Close();

            protected override LocalisableString GenerateItemText(Live<SkinInfo> item) => item.PerformRead(s => s.ToString());

            // Ritsu: a straight, scrollable list; a sheared menu drifts sideways over a long skin list.
            protected override DropdownMenu CreateMenu() => new OsuDropdown<Live<SkinInfo>>.OsuDropdownMenu
            {
                Margin = new MarginPadding { Top = 5f },
                MaxHeight = 420,
            };
        }
    }
}
