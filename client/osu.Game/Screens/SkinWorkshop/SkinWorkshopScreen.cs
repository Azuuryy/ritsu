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

        /// <summary>Ritsu: the tab shown. Leaving Gameplay with unsaved interface changes asks first, and stays if the player cancels.</summary>
        public readonly Bindable<WorkshopTab> Tab = new Bindable<WorkshopTab>();

        /// <summary>Ritsu: the Gameplay tab, editing interface versions (Skin Workshop interfaces, part 1). Null without the interface store.</summary>
        public WorkshopGameplayTab GameplayTab { get; private set; } = null!;

        [Resolved(CanBeNull = true)]
        private RitsuInterfaceStore? interfaceStore { get; set; }

        private Container body = null!;
        private Drawable retouchesBody = null!;
        private bool tabReverting;
        private bool tabConfirmed;
        private bool interfaceExitConfirmed;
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
        private ScreenFooterButton? gameplayButton;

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
                Action = saveShown,
            };

            gameplayButton = new ScreenFooterButton
            {
                Text = "Gameplay",
                Icon = FontAwesome.Solid.Play,
                AccentColour = colours.Lime1,
                TooltipText = "Show the gameplay preview instead of the library (Tab)",
                Action = ShowingGameplay.Toggle,
            };

            updateFooterState();
            return new[] { resetButton, compareButton, saveButton, gameplayButton };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var available = skins.GetAllUsableSkins().Where(s => s.ID != SkinInfo.RANDOM_SKIN).ToList();
            // Ritsu: only the ID is needed to resolve the initial preview skin.
            Guid wanted = initialSkinId ?? skins.CurrentSkinInfo.Value.ID;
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
                // Ritsu: colour pickers and the import file chooser open as popovers, which need a container on the screen.
                Child = new PopoverContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = new Vector2(1280, 620),
                    Strategy = DrawSizePreservationStrategy.Minimum,
                    Child = body = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Horizontal = 30, Vertical = 16 },
                        Children = new Drawable[]
                        {
                            retouchesBody = new GridContainer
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
                                        // Ritsu: the centre shows the library; the gameplay preview stays loaded behind it, so it is ready when shown.
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Children = new Drawable[]
                                            {
                                                PreviewArea = new WorkshopPreview { Alpha = 0, AlwaysPresent = true },
                                                Library = new WorkshopLibrary { RelativeSizeAxes = Axes.Both },
                                            },
                                        },
                                        Empty(),
                                        // Ritsu: the simulation sits above the settings it shows.
                                        simulationColumn = new GridContainer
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
                                        createHeader(out var headerTitle),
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

            headerTitle.Text = interfaceStore == null ? "Skin Workshop" : string.Empty;

            // Ritsu: behind the header, whose selector menu opens above it.
            if (interfaceStore != null)
                body.Add(new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Top = 36 + gap },
                    Depth = 1,
                    Child = GameplayTab = new WorkshopGameplayTab { RelativeSizeAxes = Axes.Both, Alpha = 0 },
                });
        }

        // Ritsu: the header names the workshop, or holds its tabs when interfaces are available.
        private Drawable createHeader(out OsuSpriteText headerTitle)
        {
            var header = WorkshopCategoryList.CreateHeader(out _, out headerTitle, out _, colours, FontAwesome.Solid.PaintBrush);

            if (interfaceStore == null)
                return header;

            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    header,
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.Y,
                        AutoSizeAxes = Axes.X,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(14, 0),
                        X = 44,
                        Children = new Drawable[]
                        {
                            new TabButton(WorkshopTab.Retouches, "Retouches", Tab),
                            new TabButton(WorkshopTab.Gameplay, "Gameplay", Tab),
                        },
                    },
                },
            };
        }

        private void onTabChanged(ValueChangedEvent<WorkshopTab> change)
        {
            if (tabReverting)
                return;

            if (change.OldValue == WorkshopTab.Gameplay && !tabConfirmed && GameplayTab.HasUnsavedChanges)
            {
                var target = change.NewValue;

                // Undo the change until the player decides; scheduled, like the skin selector.
                Schedule(() =>
                {
                    tabReverting = true;
                    Tab.Value = WorkshopTab.Gameplay;
                    tabReverting = false;

                    GameplayTab.ConfirmLeave(() => switchTab(target));
                });
                return;
            }

            bool gameplay = change.NewValue == WorkshopTab.Gameplay;
            retouchesBody.FadeTo(gameplay ? 0 : 1, 150, Easing.OutQuint);
            GameplayTab.FadeTo(gameplay ? 1 : 0, 150, Easing.OutQuint);
            GameplayTab.SetShown(gameplay);
            updateFooterState();
        }

        private void switchTab(WorkshopTab target)
        {
            tabConfirmed = true;

            try
            {
                Tab.Value = target;
            }
            finally
            {
                tabConfirmed = false;
            }
        }

        private bool onGameplayTab => Tab.Value == WorkshopTab.Gameplay && interfaceStore != null;

        private void saveShown()
        {
            if (onGameplayTab)
                GameplayTab.Save();
            else
                Save();
        }

        protected override void Update()
        {
            base.Update();

            // Centre the header in its row; the open menu hangs below it and never moves it.
            selector.Y = (selectorRow.DrawHeight - selector.HeaderHeight) / 2;

            // Ritsu: the interface draft has no bindable; follow it here for the footer.
            bool interfaceUnsaved = interfaceStore != null && GameplayTab.HasUnsavedChanges;

            if (interfaceUnsaved != lastInterfaceUnsaved)
            {
                lastInterfaceUnsaved = interfaceUnsaved;
                updateFooterState();
            }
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
                PreviewArea.FadeTo(showing.NewValue ? 1 : 0, 150, Easing.OutQuint);
                Library.FadeTo(showing.NewValue ? 0 : 1, 150, Easing.OutQuint);
                updateFooterState();
            });
            EditedSkin.BindValueChanged(onEditedSkinChanged);

            if (interfaceStore != null)
            {
                GameplayTab.EditedSkin.BindTo(EditedSkin);
                GameplayTab.Draft.BindTo(Draft);
                GameplayTab.ComparingOriginal.BindTo(ComparingOriginal);
                Tab.BindValueChanged(onTabChanged);
            }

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
            // Ritsu: on the Gameplay tab, the footer saves the interface; the retouch actions wait for the Retouches tab.
            if (onGameplayTab)
            {
                bool unsaved = GameplayTab.HasUnsavedChanges;

                if (saveState != null)
                {
                    saveState.Text = unsaved ? "Unsaved changes" : interfaceStore!.Active == null ? "No interface" : "Saved";
                    saveState.Colour = unsaved ? colours.Pink1 : RitsuCollectionStyle.SecondaryText;
                }

                if (saveButton != null)
                    saveButton.Enabled.Value = unsaved;
                if (resetButton != null)
                    resetButton.Enabled.Value = false;
                if (compareButton != null)
                    compareButton.Enabled.Value = false;
                if (gameplayButton != null)
                    gameplayButton.Enabled.Value = false;
                return;
            }

            if (compareButton != null)
                compareButton.Enabled.Value = true;
            if (gameplayButton != null)
                gameplayButton.Enabled.Value = true;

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
            if (gameplayButton != null)
                gameplayButton.OverlayState.Value = ShowingGameplay.Value ? Visibility.Visible : Visibility.Hidden;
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
                    press(resetButton, ResetCategory);
                    return true;
                }

                if (!e.ControlPressed && e.Key == Key.F3)
                {
                    press(compareButton, ComparingOriginal.Toggle);
                    return true;
                }

                if (!e.ControlPressed && e.Key == Key.Tab)
                {
                    // Tab switches the view from the search field too.
                    GetContainingFocusManager()?.ChangeFocus(null);
                    press(gameplayButton, ShowingGameplay.Toggle);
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
                if (DropDialog.State.Value == Visibility.Visible)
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

        public override bool OnExiting(ScreenExitEvent e)
        {
            // Ritsu: unsaved interface changes are asked about first, then unsaved retouches.
            if (!interfaceExitConfirmed && interfaceStore != null && GameplayTab.HasUnsavedChanges && dialogOverlay != null)
            {
                GameplayTab.ConfirmLeave(() =>
                {
                    interfaceExitConfirmed = true;
                    if (this.IsCurrentScreen())
                        this.Exit();
                });
                return true;
            }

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

            // Ritsu: retire the preview and its owned skin once the exit is accepted.
            if (base.OnExiting(e))
                return true;

            PreviewArea.Stop();
            Simulation.Stop();
            if (interfaceStore != null)
                GameplayTab.SetShown(false);
            return false;
        }

        private void confirmExit()
        {
            exitConfirmed = true;
            if (this.IsCurrentScreen())
                this.Exit();
        }

        /// <summary>Ritsu: a tab of the header; the shown one in pink.</summary>
        private partial class TabButton : OsuClickableContainer
        {
            private readonly WorkshopTab tab;
            private readonly Bindable<WorkshopTab> current = new Bindable<WorkshopTab>();
            private readonly OsuSpriteText text;

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            public TabButton(WorkshopTab tab, string label, Bindable<WorkshopTab> current)
            {
                this.tab = tab;
                this.current.BindTo(current);
                RelativeSizeAxes = Axes.Y;
                AutoSizeAxes = Axes.X;
                Child = text = new OsuSpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Text = label,
                    Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold),
                };
                Action = () => this.current.Value = tab;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                current.BindValueChanged(c => text.FadeColour(c.NewValue == tab ? colours.Pink1 : RitsuCollectionStyle.SecondaryText, 150, Easing.OutQuint), true);
            }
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
