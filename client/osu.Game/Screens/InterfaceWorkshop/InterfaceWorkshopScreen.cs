// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Screens;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays;
using osu.Game.Overlays.Toolbar;
using osu.Game.Screens.Footer;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning.Interfaces;
using osuTK;
using osuTK.Input;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: the Interface Workshop (part 1a; Play menu and Results, part 2a). It lays out the game's screens other than gameplay with interface versions, as the Skin
    /// Workshop's Gameplay category does for gameplay: the screens on the left, the screen itself in the centre, its versions, layers and
    /// selected element on the right.
    /// </summary>
    public partial class InterfaceWorkshopScreen : OsuScreen, IHandleDroppedFile
    {
        private const float category_width = 220;
        private const float settings_width = 320;
        private const float gap = 10;

        public override string Title => "Interface Workshop";

        public readonly Bindable<InterfaceWorkshopCategory> SelectedCategory = new Bindable<InterfaceWorkshopCategory>();

        /// <summary>Shows the screen alone on the whole window; its elements can still be edited.</summary>
        public readonly BindableBool FullPreview = new BindableBool();

        /// <summary>The Play menu's preview can be tried, and nothing can be edited (part 2b).</summary>
        public readonly BindableBool TestMode = new BindableBool();

        public WorkshopSongSelectEditor? Editor { get; private set; }

        /// <summary>The Results category's centre and style draft (interface sets, part 2a).</summary>
        public WorkshopResultsEditor? Results { get; private set; }

        private WorkshopResultsLayoutEditor? resultsLayout;
        private WorkshopInterfaceEditor? panelEditor;
        private WorkshopInterfaceEditor? fullPreviewEditor;
        private Container styleHolder = null!;

        /// <summary>The category rows, in order.</summary>
        public IReadOnlyList<WorkshopListRow> CategoryRows => categoryRows;

        private readonly List<WorkshopListRow> categoryRows = new List<WorkshopListRow>();

        public WorkshopGameplayPanel Panel { get; private set; } = null!;

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Purple);

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        private Container centre = null!;
        private Container fullPreviewLayer = null!;
        private Container fullPreviewHolder = null!;
        private OsuSpriteText saveState = null!;
        private OverlayActivation activationBeforeFullPreview;
        private bool exitConfirmed;
        private bool lastUnsaved;

        private ScreenFooterButton? resetButton;
        private ScreenFooterButton? compareButton;
        private ScreenFooterButton? saveButton;
        private ScreenFooterButton? libraryButton;
        private ScreenFooterButton? fullPreviewButton;
        private ScreenFooterButton? testButton;

        // Over the settings column while testing: it takes their input.
        private InputShade settingsShade = null!;

        public InterfaceWorkshopScreen()
        {
            FooterContent.Value = ScreenFooterContent.Argon(leftButtons: createFooterButtons);
        }

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));

            // The versions list shows the screen being laid out, not gameplay.
            dependencies.CacheAs(parent.Get<RitsuInterfaceLayoutSet>().SongSelect.Store);
            return dependencies;
        }

        private IReadOnlyList<ScreenFooterButton> createFooterButtons()
        {
            resetButton = new ScreenFooterButton
            {
                Text = "Reset",
                Icon = FontAwesome.Solid.Undo,
                AccentColour = colours.Blue1,
                TooltipText = "Return the screen to its default layout (F2)",
                Action = resetLayout,
            };
            compareButton = new ScreenFooterButton
            {
                Text = "Compare",
                Icon = FontAwesome.Solid.Adjust,
                AccentColour = colours.Purple1,
                TooltipText = "Show the screen without the version (F3)",
                Action = () => shownEditor?.Comparing.Toggle(),
            };
            saveButton = new ScreenFooterButton
            {
                Text = "Save",
                Icon = FontAwesome.Solid.Save,
                AccentColour = colours.Pink1,
                TooltipText = "Save the version (Ctrl+S)",
                Action = save,
            };
            libraryButton = new ScreenFooterButton
            {
                Text = "Library",
                Icon = FontAwesome.Solid.ThLarge,
                AccentColour = colours.Lime1,
                TooltipText = "Show the library instead of the screen (Tab)",
                Action = () => shownEditor?.ShowLibrary.Toggle(),
            };
            fullPreviewButton = new ScreenFooterButton
            {
                Text = "Full preview",
                Icon = FontAwesome.Solid.Expand,
                AccentColour = colours.Orange1,
                TooltipText = "Show the screen on the whole window (F4; Esc to return)",
                Action = FullPreview.Toggle,
            };

            testButton = new ScreenFooterButton
            {
                Text = "Test",
                Icon = FontAwesome.Solid.MousePointer,
                AccentColour = colours.Green1,
                TooltipText = "Try the screen; nothing is changed (F5; Esc to stop)",
                Action = toggleTestMode,
            };

            updateFooterState();
            return new[] { resetButton, compareButton, saveButton, libraryButton, fullPreviewButton, testButton };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            AddInternal(new OsuContextMenuContainer
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = Toolbar.HEIGHT, Bottom = ScreenFooter.HEIGHT },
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
                                    ColumnDimensions = columns(),
                                    Content = new[]
                                    {
                                        new Drawable[]
                                        {
                                            new Container
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                                Masking = true,
                                                CornerRadius = 8,
                                                Child = createCategoryList(),
                                            },
                                            Empty(),
                                            centre = new Container
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                                Masking = true,
                                                CornerRadius = 8,
                                            },
                                            Empty(),
                                            new Container
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                                Masking = true,
                                                CornerRadius = 8,
                                                Children = new Drawable[]
                                                {
                                                    Panel = new WorkshopGameplayPanel { RelativeSizeAxes = Axes.Both },
                                                    settingsShade = new InputShade { RelativeSizeAxes = Axes.Both, Alpha = 0 },
                                                },
                                            },
                                        },
                                    },
                                },
                                new GridContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Height = 36,
                                    ColumnDimensions = columns(),
                                    Content = new[]
                                    {
                                        new[]
                                        {
                                            createHeader(),
                                            Empty(),
                                            styleHolder = new Container { RelativeSizeAxes = Axes.Both },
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

            // The full preview, above everything the workshop shows.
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
                },
            });
        }

        private static Dimension[] columns() => new[]
        {
            new Dimension(GridSizeMode.Absolute, category_width),
            new Dimension(GridSizeMode.Absolute, gap),
            new Dimension(),
            new Dimension(GridSizeMode.Absolute, gap),
            new Dimension(GridSizeMode.Absolute, settings_width),
        };

        private Drawable createHeader()
        {
            var header = WorkshopCategoryList.CreateHeader(out _, out var title, out _, colours, FontAwesome.Solid.ObjectGroup);
            title.Text = "Interface Workshop";
            return header;
        }

        private Drawable createCategoryList()
        {
            foreach (var category in Enum.GetValues<InterfaceWorkshopCategory>())
            {
                var icon = category == InterfaceWorkshopCategory.Results ? FontAwesome.Solid.Trophy : FontAwesome.Solid.ListUl;

                categoryRows.Add(new WorkshopListRow(icon, category.GetLocalisableDescription())
                {
                    Action = () => SelectedCategory.Value = category,
                });
            }

            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding(10),
                        Spacing = new Vector2(0, 10),
                        Children = new[] { categoriesHeader() }.Concat(categoryRows).ToArray(),
                    },
                },
            };
        }

        private Drawable categoriesHeader()
        {
            var header = WorkshopCategoryList.CreateHeader(out _, out var title, out _, colours, FontAwesome.Solid.ThList);
            title.Text = "Screens";
            return header;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            centre.Add(Editor = new WorkshopSongSelectEditor { RelativeSizeAxes = Axes.Both });
            Editor.Comparing.BindValueChanged(_ => updateFooterState());
            Editor.ShowLibrary.BindValueChanged(_ => updateFooterState());
            Editor.Testing.BindTo(TestMode);

            Results = new WorkshopResultsEditor(interfaces.SongSelect.Store.Sets) { RelativeSizeAxes = Axes.Both, Alpha = 0, Depth = -1 };
            centre.Add(resultsLayout = new WorkshopResultsLayoutEditor(Results) { RelativeSizeAxes = Axes.Both, Alpha = 0 });
            centre.Add(Results);
            Results.LayoutEditor = resultsLayout;
            Results.Style.BindValueChanged(_ => refreshLayoutTools());
            Editor.SetDraft = Results;
            resultsLayout.Comparing.BindValueChanged(_ => updateFooterState());
            resultsLayout.ShowLibrary.BindValueChanged(_ => updateFooterState());
            resultsLayout.Testing.BindTo(TestMode);
            styleHolder.Child = Results.StyleSwitch;
            interfaces.SongSelect.Store.Sets.ActivationRequested += activateSet;

            SelectedCategory.BindValueChanged(c => showCategory(c.NewValue), true);

            FullPreview.BindValueChanged(updateFullPreview);
            TestMode.BindValueChanged(t =>
            {
                settingsShade.FadeTo(t.NewValue ? 0.6f : 0, 100, Easing.OutQuint);
                updateFooterState();
            });
            updateFooterState();
        }

        private bool activateSet(RitsuInterfaceSet set)
        {
            if (!this.IsCurrentScreen() || Editor == null)
                return false;

            Editor.Activate(set);
            return true;
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && interfaces != null)
                interfaces.SongSelect.Store.Sets.ActivationRequested -= activateSet;

            base.Dispose(isDisposing);
        }

        private bool showsPlayMenu => SelectedCategory.Value == InterfaceWorkshopCategory.SongSelect;

        private WorkshopInterfaceEditor? shownEditor => showsPlayMenu ? Editor : Results?.CanArrange == true ? resultsLayout : null;

        private void refreshLayoutTools()
        {
            var next = showsPlayMenu ? (WorkshopInterfaceEditor?)Editor : resultsLayout;
            if (next != panelEditor)
            {
                if (panelEditor == resultsLayout)
                    routeSetActions(Editor, add: false);

                Panel.Attach(panelEditor = next);

                if (next != null && next == resultsLayout)
                {
                    routeSetActions(next, add: false);
                    routeSetActions(Editor, add: true);
                }
            }

            Panel.ShowsLayout.Value = shownEditor != null;
            updateFooterState();
        }

        private void routeSetActions(WorkshopInterfaceEditor? editor, bool add)
        {
            if (editor == null)
                return;

            var versions = Panel.Versions;
            if (add)
            {
                versions.ActivateRequested += editor.Activate;
                versions.NewVersionRequested += editor.NewVersion;
                versions.RenameRequested += editor.Rename;
                versions.DuplicateRequested += editor.Duplicate;
                versions.DeleteConfirmed += editor.Delete;
            }
            else
            {
                versions.ActivateRequested -= editor.Activate;
                versions.NewVersionRequested -= editor.NewVersion;
                versions.RenameRequested -= editor.Rename;
                versions.DuplicateRequested -= editor.Duplicate;
                versions.DeleteConfirmed -= editor.Delete;
            }
        }

        private void showCategory(InterfaceWorkshopCategory category)
        {
            for (int i = 0; i < categoryRows.Count; i++)
                categoryRows[i].UpdateState(i == (int)category, false);

            TestMode.Value = false;
            FullPreview.Value = false;

            var leaving = showsPlayMenu ? (WorkshopInterfaceEditor?)resultsLayout : Editor;
            if (leaving != null)
            {
                leaving.ShowLibrary.Value = false;
                leaving.Comparing.Value = false;
                leaving.SelectedComponents.Clear();
            }

            Editor?.FadeTo(showsPlayMenu ? 1 : 0, 150, Easing.OutQuint);
            resultsLayout?.FadeTo(showsPlayMenu ? 0 : 1, 150, Easing.OutQuint);
            Results?.FadeTo(showsPlayMenu ? 0 : 1, 150, Easing.OutQuint);
            styleHolder.Alpha = showsPlayMenu ? 0 : 1;
            refreshLayoutTools();
        }

        private bool canTest => shownEditor is { Session: not null, Comparing.Value: false, ShowLibrary.Value: false };

        private void toggleTestMode()
        {
            if (TestMode.Value || canTest)
                TestMode.Toggle();
        }

        // A file dropped while testing is not imported: Test mode changes nothing.
        public bool HandleDroppedFile(string path) => TestMode.Value;

        private void save()
        {
            if (unsaved)
                Editor?.Save();

            updateFooterState();
        }

        private void resetLayout()
        {
            if (showsPlayMenu)
                Editor?.RevertToDefault();
            else
                resultsLayout?.ResetLayout();
        }

        // Moves the editor to the whole window and back; the toolbar and the footer hide meanwhile.
        private void updateFullPreview(ValueChangedEvent<bool> change)
        {
            if (change.NewValue)
            {
                if (shownEditor is not { } editor)
                {
                    FullPreview.Value = false;
                    return;
                }

                fullPreviewEditor = editor;
                centre.Remove(editor, false);
                fullPreviewHolder.Add(editor);
                editor.Previewing.Value = true;

                activationBeforeFullPreview = OverlayActivationMode.Value;
                OverlayActivationMode.Value = OverlayActivation.Disabled;
                game?.Toolbar.Hide();
                Footer?.Hide();
                fullPreviewLayer.FadeIn(150, Easing.OutQuint);
            }
            else
            {
                if (fullPreviewEditor is { } editor)
                {
                    fullPreviewHolder.Remove(editor, false);
                    centre.Add(editor);
                    editor.Previewing.Value = false;
                    fullPreviewEditor = null;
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

        private bool unsaved => Editor?.HasUnsavedChanges == true;

        protected override void Update()
        {
            base.Update();

            // The draft has no bindable: follow it here.
            if (unsaved != lastUnsaved)
            {
                lastUnsaved = unsaved;
                updateFooterState();
            }

            if (resetButton != null)
                resetButton.Enabled.Value = !TestMode.Value && (showsPlayMenu ? Editor?.Session?.Draft?.Layers.Count > 0 : resultsLayout?.CanReset == true);

            if (testButton != null)
                testButton.Enabled.Value = TestMode.Value || canTest;
        }

        private void updateFooterState()
        {
            if (saveState != null)
            {
                saveState.Text = unsaved ? "Unsaved changes" : Editor?.Session?.Draft == null && !hasActive ? "No interface" : "Saved";
                saveState.Colour = unsaved ? colours.Pink1 : RitsuCollectionStyle.SecondaryText;
            }

            if (saveButton != null)
                saveButton.Enabled.Value = unsaved && !TestMode.Value;

            foreach (var button in new[] { compareButton, libraryButton, fullPreviewButton })
            {
                if (button != null)
                    button.Enabled.Value = shownEditor != null && (!TestMode.Value || button == fullPreviewButton);
            }

            if (compareButton != null)
                compareButton.OverlayState.Value = shownEditor?.Comparing.Value == true ? Visibility.Visible : Visibility.Hidden;

            if (libraryButton != null)
                libraryButton.OverlayState.Value = shownEditor?.ShowLibrary.Value == true ? Visibility.Visible : Visibility.Hidden;

            if (testButton != null)
                testButton.OverlayState.Value = TestMode.Value ? Visibility.Visible : Visibility.Hidden;
        }

        [Resolved]
        private RitsuInterfaceLayoutSet interfaces { get; set; } = null!;

        private bool hasActive => interfaces.SongSelect.Store.Active != null;

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            // While testing, nothing edits or saves: only the keys that change the view or stop.
            if (TestMode.Value && e.Key is not (Key.F4 or Key.F5 or Key.Escape))
                return base.OnKeyDown(e);

            if (!e.Repeat && !e.AltPressed && !e.ShiftPressed && !e.SuperPressed)
            {
                if (!e.ControlPressed && e.Key == Key.F5)
                {
                    press(testButton, toggleTestMode);
                    return true;
                }

                if (!e.ControlPressed && e.Key == Key.F2)
                {
                    press(resetButton, resetLayout);
                    return true;
                }

                if (!e.ControlPressed && e.Key == Key.F3)
                {
                    press(compareButton, () => shownEditor?.Comparing.Toggle());
                    return true;
                }

                if (!e.ControlPressed && e.Key == Key.F4)
                {
                    press(fullPreviewButton, FullPreview.Toggle);
                    return true;
                }

                if (!e.ControlPressed && e.Key == Key.Tab)
                {
                    GetContainingFocusManager()?.ChangeFocus(null);
                    press(libraryButton, () => shownEditor?.ShowLibrary.Toggle());
                    return true;
                }

                if (e.ControlPressed && e.Key == Key.S)
                {
                    press(saveButton, save);
                    return true;
                }
            }

            if (e.Key == Key.Escape && !e.Repeat)
            {
                if (TestMode.Value)
                    TestMode.Value = false;
                else if (FullPreview.Value)
                    FullPreview.Value = false;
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

        // Back (Esc, the back button) stops Test mode, then returns from the full preview, rather than leaving the workshop.
        public override bool OnBackButton()
        {
            if (TestMode.Value)
            {
                TestMode.Value = false;
                return true;
            }

            if (!FullPreview.Value)
                return base.OnBackButton();

            FullPreview.Value = false;
            return true;
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            // Leaving (or closing the game) stops Test mode and returns from the full preview first, so the prompt and the toolbar show.
            TestMode.Value = false;
            FullPreview.Value = false;

            if (!exitConfirmed && unsaved && Editor != null)
            {
                bool asking = true;

                Editor.ConfirmLeave(() =>
                {
                    exitConfirmed = true;

                    // Without a dialog, this runs at once, within this exit.
                    if (!asking && this.IsCurrentScreen())
                        this.Exit();
                });

                asking = false;

                if (!exitConfirmed)
                    return true;
            }

            if (base.OnExiting(e))
                return true;

            if (panelEditor == resultsLayout)
                routeSetActions(Editor, add: false);

            Panel.Attach(null);
            Editor?.Stop();
            resultsLayout?.Stop();
            return false;
        }

        /// <summary>Darkens what it covers and takes its pointer input while shown.</summary>
        private partial class InputShade : CompositeDrawable
        {
            public InputShade()
            {
                InternalChild = new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.Black };
            }

            protected override bool OnHover(HoverEvent e) => true;

            protected override bool OnMouseDown(MouseDownEvent e) => true;

            protected override bool OnClick(ClickEvent e) => true;

            protected override bool OnScroll(ScrollEvent e) => true;
        }
    }
}
