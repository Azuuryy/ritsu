// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using Web = osu.Game.Resources.Localisation.Web;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.OSD;
using osu.Game.Overlays.Settings;
using osu.Game.Screens.Edit;
using osu.Game.Screens.Edit.Components;
using osu.Game.Screens.Edit.Components.Menus;
using osu.Game.Skinning;
using osu.Game.Screens;
using osu.Game.Screens.Select;
using osu.Game.Screens.SkinWorkshop;
using osu.Framework.Graphics.Cursor;
using osu.Game.Input.Bindings;
using osu.Game.Utils;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Overlays.SkinEditor
{
    [Cached(typeof(SkinEditor))]
    [Cached(typeof(ISkinLayoutEditor))] // Ritsu: the layout tools resolve their host through this (Skin Workshop interfaces, part 1).
    public partial class SkinEditor : VisibilityContainer, ICanAcceptFiles, IKeyBindingHandler<PlatformAction>, IKeyBindingHandler<GlobalAction>, IEditorChangeHandler, ISkinLayoutEditor
    {
        public const double TRANSITION_DURATION = 300;

        public const float MENU_HEIGHT = 40;

        public BindableList<ISerialisableDrawable> SelectedComponents { get; } = new BindableList<ISerialisableDrawable>();

        public bool ExternalEditInProgress => externalEditOperation != null && !externalEditOperation.IsCompleted;

        protected override bool StartHidden => true;

        private Drawable? targetScreen;

        private OsuTextFlowContainer headerText = null!;

        private Bindable<Skin> currentSkin = null!;
        private Bindable<string> clipboardContent = null!;

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private SkinEditorOverlay? skinEditorOverlay { get; set; }

        // Ritsu: opens the Skin Workshop from the File menu.
        [Resolved]
        private IPerformFromScreenRunner? performer { get; set; }

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        private readonly Bindable<GlobalSkinnableContainerLookup?> selectedTarget = new Bindable<GlobalSkinnableContainerLookup?>();

        // Ritsu: the container new and pasted components go to (tests).
        internal Bindable<GlobalSkinnableContainerLookup?> SelectedTarget => selectedTarget;

        private bool hasBegunMutating;

        private Container? content;

        private EditorSidebar componentsSidebar = null!;
        private EditorSidebar settingsSidebar = null!;

        private EditorChangeHandler? changeHandler;

        // Ritsu: interface zones are edited in an interface version, never in the skin.
        [Resolved(CanBeNull = true)]
        private RitsuInterfaceLayoutSet? interfaceSet { get; set; }

        [Resolved(CanBeNull = true)]
        private RitsuInterfaceLayouts? gameplayLayouts { get; set; }

        /// <summary>
        /// Ritsu: set when the editor sits inside the Skin Workshop's Gameplay tab. The scene library, "Open Skin Workshop" and "Exit"
        /// are hidden there, since they would leave the workshop.
        /// </summary>
        public bool Embedded { get; init; }

        /// <summary>Ritsu: the interface version being edited for the target screen.</summary>
        public RitsuInterfaceEditSession? InterfaceSession { get; private set; }

        private EditorMenuItem undoMenuItem = null!;
        private EditorMenuItem redoMenuItem = null!;

        private EditorMenuItem cutMenuItem = null!;
        private EditorMenuItem copyMenuItem = null!;
        private EditorMenuItem cloneMenuItem = null!;
        private EditorMenuItem pasteMenuItem = null!;

        private readonly BindableWithCurrent<bool> canCut = new BindableWithCurrent<bool>();
        private readonly BindableWithCurrent<bool> canCopy = new BindableWithCurrent<bool>();
        private readonly BindableWithCurrent<bool> canPaste = new BindableWithCurrent<bool>();

        [Resolved]
        private OnScreenDisplay? onScreenDisplay { get; set; }

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        [Resolved]
        private ExternalEditOverlay? externalEditOverlay { get; set; }

        private Task? externalEditOperation;

        public SkinEditor()
        {
        }

        public SkinEditor(Drawable targetScreen)
        {
            UpdateTargetScreen(targetScreen);
        }

        private OsuMenuItem[] createFileMenuItems()
        {
            var items = new List<OsuMenuItem>
            {
                new EditorMenuItem(Web.CommonStrings.ButtonsSave, MenuItemType.Standard, () => Save()) { Hotkey = new Hotkey(PlatformAction.Save) },
                new EditorMenuItem(CommonStrings.Export, MenuItemType.Standard, () => skins.ExportCurrentSkin()) { Action = { Disabled = !RuntimeInfo.IsDesktop } },
                new EditorMenuItem(EditorStrings.EditExternally, MenuItemType.Standard, () => _ = editExternally()) { Action = { Disabled = !RuntimeInfo.IsDesktop } },
            };

            // Ritsu: retouch the current skin without changing its files; not offered from inside the workshop.
            if (!Embedded)
                items.Add(new EditorMenuItem("Open Skin Workshop", MenuItemType.Standard, openSkinWorkshop));

            items.Add(new OsuMenuItemSpacer());
            items.Add(new EditorMenuItem(CommonStrings.RevertToDefault, MenuItemType.Destructive, () => dialogOverlay?.Push(new RevertConfirmDialog(revert))));

            if (!Embedded)
            {
                items.Add(new OsuMenuItemSpacer());
                items.Add(new EditorMenuItem(CommonStrings.Exit, MenuItemType.Standard, () => skinEditorOverlay?.Hide()));
            }

            return items.ToArray();
        }

        [BackgroundDependencyLoader]
        private void load(EditorClipboard clipboard)
        {
            RelativeSizeAxes = Axes.Both;

            InternalChild = new OsuContextMenuContainer
            {
                RelativeSizeAxes = Axes.Both,
                Child = new PopoverContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        RowDimensions = new[]
                        {
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(),
                        },

                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new Container
                                {
                                    Name = @"Menu container",
                                    RelativeSizeAxes = Axes.X,
                                    Depth = float.MinValue,
                                    Height = MENU_HEIGHT,
                                    Children = new Drawable[]
                                    {
                                        new EditorMenuBar
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            RelativeSizeAxes = Axes.Both,
                                            Items = new[]
                                            {
                                                new MenuItem(CommonStrings.MenuBarFile)
                                                {
                                                    Items = createFileMenuItems(),
                                                },
                                                new MenuItem(CommonStrings.MenuBarEdit)
                                                {
                                                    Items = new OsuMenuItem[]
                                                    {
                                                        undoMenuItem = new EditorMenuItem(CommonStrings.Undo, MenuItemType.Standard, Undo) { Hotkey = new Hotkey(PlatformAction.Undo) },
                                                        redoMenuItem = new EditorMenuItem(CommonStrings.Redo, MenuItemType.Standard, Redo) { Hotkey = new Hotkey(PlatformAction.Redo) },
                                                        new OsuMenuItemSpacer(),
                                                        cutMenuItem = new EditorMenuItem(CommonStrings.Cut, MenuItemType.Standard, Cut) { Hotkey = new Hotkey(PlatformAction.Cut) },
                                                        copyMenuItem = new EditorMenuItem(CommonStrings.Copy, MenuItemType.Standard, Copy) { Hotkey = new Hotkey(PlatformAction.Copy) },
                                                        pasteMenuItem = new EditorMenuItem(CommonStrings.Paste, MenuItemType.Standard, Paste) { Hotkey = new Hotkey(PlatformAction.Paste) },
                                                        cloneMenuItem = new EditorMenuItem(CommonStrings.Clone, MenuItemType.Standard, Clone) { Hotkey = new Hotkey(GlobalAction.EditorCloneSelection) },
                                                    }
                                                },
                                            }
                                        },
                                        headerText = new OsuTextFlowContainer
                                        {
                                            TextAnchor = Anchor.TopRight,
                                            Padding = new MarginPadding(5),
                                            Anchor = Anchor.TopRight,
                                            Origin = Anchor.TopRight,
                                            AutoSizeAxes = Axes.X,
                                            RelativeSizeAxes = Axes.Y,
                                        },
                                    },
                                },
                            },
                            new Drawable[]
                            {
                                // Ritsu: the workshop's Gameplay tab has no scenes to switch to.
                                Embedded
                                    ? Empty()
                                    : new SkinEditorSceneLibrary
                                    {
                                        RelativeSizeAxes = Axes.X,
                                    },
                            },
                            new Drawable[]
                            {
                                new GridContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    ColumnDimensions = new[]
                                    {
                                        new Dimension(GridSizeMode.AutoSize),
                                        new Dimension(),
                                        new Dimension(GridSizeMode.AutoSize),
                                    },
                                    Content = new[]
                                    {
                                        new Drawable[]
                                        {
                                            componentsSidebar = new EditorSidebar(),
                                            content = new Container
                                            {
                                                Depth = float.MaxValue,
                                                RelativeSizeAxes = Axes.Both,
                                            },
                                            settingsSidebar = new EditorSidebar(),
                                        }
                                    }
                                }
                            },
                        }
                    }
                }
            };

            clipboardContent = clipboard.Content.GetBoundCopy();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            canCut.Current.BindValueChanged(cut => cutMenuItem.Action.Disabled = !cut.NewValue, true);
            canCopy.Current.BindValueChanged(copy =>
            {
                copyMenuItem.Action.Disabled = !copy.NewValue;
                cloneMenuItem.Action.Disabled = !copy.NewValue;
            }, true);
            canPaste.Current.BindValueChanged(paste => pasteMenuItem.Action.Disabled = !paste.NewValue, true);

            SelectedComponents.BindCollectionChanged((_, _) =>
            {
                canCopy.Value = canCut.Value = SelectedComponents.Any();
            }, true);

            clipboardContent.BindValueChanged(content => canPaste.Value = !string.IsNullOrEmpty(content.NewValue), true);

            Show();

            game?.RegisterImportHandler(this);

            // as long as the skin editor is loaded, let's make sure we can modify the current skin.
            currentSkin = skins.CurrentSkin.GetBoundCopy();

            // schedule ensures this only happens when the skin editor is visible.
            // also avoid some weird endless recursion / bindable feedback loop (something to do with tracking skins across three different bindable types).
            // probably something which will be factored out in a future database refactor so not too concerning for now.
            currentSkin.BindValueChanged(val =>
            {
                if (val.OldValue != null && hasBegunMutating)
                    save(val.OldValue, onSkinChange: true);

                hasBegunMutating = false;
                Scheduler.AddOnce(skinChanged);
            }, true);

            SelectedComponents.BindCollectionChanged((_, _) => Scheduler.AddOnce(populateSettings), true);

            selectedTarget.BindValueChanged(targetChanged, true);
        }

        private async Task editExternally()
        {
            Save();

            var skin = currentSkin.Value.SkinInfo.PerformRead(s => s.Detach());

            externalEditOperation = await externalEditOverlay!.Begin(skin).ConfigureAwait(false);
        }

        public bool OnPressed(KeyBindingPressEvent<PlatformAction> e)
        {
            switch (e.Action)
            {
                case PlatformAction.Cut:
                    Cut();
                    return true;

                case PlatformAction.Copy:
                    Copy();
                    return true;

                case PlatformAction.Paste:
                    Paste();
                    return true;

                case PlatformAction.Undo:
                    Undo();
                    return true;

                case PlatformAction.Redo:
                    Redo();
                    return true;

                case PlatformAction.Save:
                    if (e.Repeat)
                        return false;

                    Save();
                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<PlatformAction> e)
        {
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Repeat)
                return false;

            switch (e.Action)
            {
                case GlobalAction.EditorCloneSelection:
                    Clone();
                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        public void UpdateTargetScreen(Drawable targetScreen)
        {
            bool screenChanged = this.targetScreen != targetScreen;
            this.targetScreen = targetScreen;

            changeHandler?.Dispose();

            // Immediately clear the previous blueprint container to ensure it doesn't try to interact with the old target.
            if (content?.Child is SkinBlueprintContainer)
                content.Clear();

            Scheduler.AddOnce(loadBlueprintContainer);
            Scheduler.AddOnce(populateSettings);

            if (screenChanged && currentSkin != null)
                Scheduler.AddOnce(skinChanged);

            void loadBlueprintContainer()
            {
                updateInterfaceSession();

                selectedTarget.Default = getFirstTarget()?.Lookup;

                if (!availableTargets.Any(t => t.Lookup.Equals(selectedTarget.Value)))
                    selectedTarget.SetDefault();
            }
        }

        private void targetChanged(ValueChangedEvent<GlobalSkinnableContainerLookup?> target)
        {
            foreach (var toolbox in componentsSidebar.OfType<SkinComponentToolbox>())
                toolbox.Expire();

            componentsSidebar.Clear();
            SelectedComponents.Clear();

            Debug.Assert(content != null);

            var skinComponentsContainer = getTarget(target.NewValue);

            if (target.NewValue == null || skinComponentsContainer == null)
            {
                content.Child = new NonSkinnableScreenPlaceholder();
                return;
            }

            if (skinComponentsContainer.ComponentsLoaded)
                bindChangeHandler(skinComponentsContainer);
            else
                skinComponentsContainer.OnComponentsLoaded += onComponentsLoaded;

            content.Child = new SkinBlueprintContainer(skinComponentsContainer);

            componentsSidebar.Children = new[]
            {
                new EditorSidebarSection(SkinEditorStrings.CurrentWorkingLayer)
                {
                    Children = new Drawable[]
                    {
                        new SettingsDropdown<GlobalSkinnableContainerLookup?>
                        {
                            Items = availableTargets.Select(t => t.Lookup).Distinct(),
                            Current = selectedTarget,
                        }
                    }
                },
            };

            // Ritsu: the interface version's one list of layers, above the component toolboxes (Skin Workshop interfaces, part 1).
            if (InterfaceSession is { } interfaceSession)
                componentsSidebar.Add(new LayersSidebarSection(new RitsuLayersSection(interfaceSession, SelectedComponents)));

            // Pinned at the top: the Torii-exclusive components
            // (anything implementing IToriiSkinComponent). Drawn from
            // both osu.Game and the active ruleset's assembly so a
            // bonus Torii piece living in either DLL ends up in the
            // same dedicated header. The regular toolboxes below
            // explicitly exclude these so nothing appears twice.
            var toriiToolbox = SkinComponentToolbox.CreateToriiExclusive(skinComponentsContainer, target.NewValue.Ruleset);
            toriiToolbox.RequestPlacement = requestPlacement;
            componentsSidebar.Add(toriiToolbox);

            // If the new target has a ruleset, let's show ruleset-specific items at the top, and the rest below.
            if (target.NewValue.Ruleset != null)
            {
                componentsSidebar.Add(new SkinComponentToolbox(skinComponentsContainer, target.NewValue.Ruleset)
                {
                    RequestPlacement = requestPlacement
                });
            }

            // Remove the ruleset from the lookup to get base components.
            componentsSidebar.Add(new SkinComponentToolbox(skinComponentsContainer, null)
            {
                RequestPlacement = requestPlacement
            });

            void onComponentsLoaded(Drawable d)
            {
                SkinnableContainer container = (SkinnableContainer)d;
                container.OnComponentsLoaded -= onComponentsLoaded;
                Schedule(() => bindChangeHandler(container));
            }

            void requestPlacement(Type type)
            {
                if (!(Activator.CreateInstance(type) is ISerialisableDrawable component))
                    throw new InvalidOperationException($"Attempted to instantiate a component for placement which was not an {typeof(ISerialisableDrawable)}.");

                SelectedComponents.Clear();
                placeComponent(component);
            }

            void bindChangeHandler(SkinnableContainer skinnableContainer)
            {
                changeHandler = createChangeHandler(skinnableContainer);
                changeHandler.CanUndo.BindValueChanged(v => undoMenuItem.Action.Disabled = !v.NewValue, true);
                changeHandler.CanRedo.BindValueChanged(v => redoMenuItem.Action.Disabled = !v.NewValue, true);
            }
        }

        private RitsuInterfaceLayouts? getInterfaceLayouts()
        {
            if (availableTargets.Any(t => RitsuInterfaceZones.Of(t.Lookup) == RitsuInterfaceZone.SongSelect))
                return interfaceSet?.SongSelect;

            return availableTargets.Any(t => RitsuInterfaceZones.For(t.Lookup) != null) ? gameplayLayouts ?? interfaceSet?.Gameplay : null;
        }

        private void updateInterfaceSession()
        {
            var layouts = getInterfaceLayouts();

            if (ReferenceEquals(InterfaceSession?.Store, layouts?.Store))
            {
                InterfaceSession?.Attach();
                return;
            }

            InterfaceSession?.End();
            InterfaceSession = layouts == null ? null : new RitsuInterfaceEditSession(layouts, () => availableTargets);
        }

        private bool isInterfaceZone(SkinnableContainer target)
            => InterfaceSession is { } session && isInterfaceZone(target, session.Store.Screen);

        private static bool isInterfaceZone(SkinnableContainer target, RitsuInterfaceScreen screen)
            => RitsuInterfaceZones.Of(target.Lookup) is RitsuInterfaceZone zone && RitsuInterfaceZones.ScreenOf(zone) == screen;

        protected override void Update()
        {
            base.Update();

            if (State.Value != Visibility.Visible || targetScreen is not SongSelect songSelect
                || InterfaceSession is not { ReloadPending: false, Comparing: false } session)
                return;

            var target = availableTargets.FirstOrDefault(isInterfaceZone);
            if (target is { ComponentsLoaded: true })
                RitsuSongSelectFrames.AddMissing(target, songSelect, session);
        }

        private EditorChangeHandler createChangeHandler(SkinnableContainer target) =>
            isInterfaceZone(target) ? new RitsuInterfaceChangeHandler(InterfaceSession!, availableTargets) : new SkinEditorChangeHandler(target);

        private void skinChanged()
        {
            if (targetScreen == null)
                return;

            // Ritsu: a screen showing only interface zones needs no editable copy of the skin.
            var layouts = getInterfaceLayouts();
            bool interfaceOnly = layouts != null && availableTargets.All(t => isInterfaceZone(t, layouts.Store.Screen));

            if (!interfaceOnly && skins.EnsureMutableSkin())
                // Another skin changed event will arrive which will complete the process.
                return;

            headerText.Clear();

            headerText.AddText(SkinEditorStrings.SkinEditor, cp => cp.Font = OsuFont.Default.With(size: 16));
            headerText.NewLine();
            headerText.AddText(SkinEditorStrings.CurrentlyEditing, cp =>
            {
                cp.Font = OsuFont.Default.With(size: 12);
                cp.Colour = colours.Yellow;
            });

            headerText.AddText($" {currentSkin.Value.SkinInfo}", cp =>
            {
                cp.Font = OsuFont.Default.With(size: 12, weight: FontWeight.Bold);
                cp.Colour = colours.Yellow;
            });

            changeHandler?.Dispose();
            changeHandler = null;

            // Schedule is required to ensure that all layout in `LoadComplete` methods has been completed
            // before storing an undo state.
            //
            // See https://github.com/ppy/osu/blob/8e6a4559e3ae8c9892866cf9cf8d4e8d1b72afd0/osu.Game/Skinning/SkinReloadableDrawable.cs#L76.
            Schedule(() =>
            {
                var targetContainer = getTarget(selectedTarget.Value);

                if (targetContainer != null)
                    changeHandler = createChangeHandler(targetContainer);

                hasBegunMutating = true;

                // Reload sidebar components.
                selectedTarget.TriggerChange();
            });
        }

        /// <summary>
        /// Attempt to place a given component in the current target. If successful, the new component will be added to <see cref="SelectedComponents"/>.
        /// </summary>
        /// <param name="component">The component to be placed.</param>
        /// <param name="applyDefaults">Whether to apply default anchor / origin / position values.</param>
        /// <returns>Whether placement succeeded. Could fail if no target is available, or if the current target has missing dependency requirements for the component.</returns>
        private bool placeComponent(ISerialisableDrawable component, bool applyDefaults = true)
        {
            var targetContainer = getTarget(selectedTarget.Value);

            if (targetContainer == null)
                return false;

            var drawableComponent = (Drawable)component;

            if (applyDefaults)
            {
                // give newly added components a sane starting location.
                drawableComponent.Origin = Anchor.TopCentre;
                drawableComponent.Anchor = Anchor.TopCentre;
                drawableComponent.Y = targetContainer.DrawSize.Y / 2;
            }

            try
            {
                targetContainer.Add(component);
            }
            catch
            {
                // May fail if dependencies are not available, for instance.
                return false;
            }

            SelectedComponents.Add(component);
            InterfaceSession?.MarkEdited();

            if (!component.UsesFixedAnchor)
                SkinSelectionHandler.ApplyClosestAnchorOrigin(drawableComponent);
            return true;
        }

        private void populateSettings()
        {
            settingsSidebar.Clear();

            foreach (var component in SelectedComponents.OfType<Drawable>())
                settingsSidebar.Add(new SkinSettingsToolbox(component));
        }

        private IEnumerable<SkinnableContainer> availableTargets => targetScreen.ChildrenOfType<SkinnableContainer>()
                                                                                 .Where(target => target.Lookup.Lookup != GlobalSkinnableContainers.Results);

        private SkinnableContainer? getFirstTarget() => availableTargets.FirstOrDefault();

        private SkinnableContainer? getTarget(GlobalSkinnableContainerLookup? target)
        {
            return availableTargets.FirstOrDefault(c => c.Lookup.Equals(target));
        }

        private void revert()
        {
            SkinnableContainer[] targetContainers = availableTargets.ToArray();

            foreach (var t in targetContainers)
            {
                // Ritsu: interface zones go back to the skin's layout in the interface draft, saved with Save.
                if (isInterfaceZone(t))
                    continue;

                currentSkin.Value.ResetDrawableTarget(t);

                // add back default components
                getTarget(t.Lookup)?.Reload();
            }

            InterfaceSession?.RevertToDefault();
        }

        protected void Cut()
        {
            Copy();
            DeleteItems(SelectedComponents.ToArray());
        }

        protected void Copy()
        {
            // Ritsu: a screen's own component has one frame; it is never copied (Interface Workshop, part 1a).
            var copied = SelectedComponents.Cast<Drawable>().Where(d => d is not RitsuMainComponent).ToArray();

            if (copied.Length > 0)
                clipboardContent.Value = JsonConvert.SerializeObject(copied.Select(s => s.CreateSerialisedInfo()).ToArray());
        }

        protected void Clone()
        {
            // Avoid attempting to clone if copying is not available (as it may result in pasting something unexpected).
            if (!canCopy.Value)
                return;

            Copy();
            Paste();
        }

        protected void Paste()
        {
            if (!canPaste.Value)
                return;

            beginEdit();

            var drawableInfo = JsonConvert.DeserializeObject<SerialisedDrawableInfo[]>(clipboardContent.Value);

            if (drawableInfo == null)
                return;

            bool interfaceTarget = getTarget(selectedTarget.Value) is SkinnableContainer pasteTarget && isInterfaceZone(pasteTarget);

            var instances = Pastable(drawableInfo, interfaceTarget)
                                        .Select(d => d.CreateInstance())
                                        .OfType<ISerialisableDrawable>()
                                        .ToArray();

            SelectedComponents.Clear();

            foreach (var i in instances)
                placeComponent(i, false);

            changeHandler?.EndChange();
        }

        /// <summary>
        /// Ritsu: what a paste adds. A skin piece lives only in the gameplay interface; it is never written into a skin's layout. A screen's own
        /// component exists once, so its frame is never pasted (Interface Workshop, part 1a).
        /// </summary>
        internal static IEnumerable<SerialisedDrawableInfo> Pastable(IEnumerable<SerialisedDrawableInfo> infos, bool interfaceTarget)
            => infos.Where(d => (interfaceTarget || d.Type != typeof(RitsuSkinPiece)) && d.Type != typeof(RitsuMainComponent));

        protected void Undo() => ((IEditorChangeHandler)this).RestoreState(-1);

        protected void Redo() => ((IEditorChangeHandler)this).RestoreState(1);

        void IEditorChangeHandler.RestoreState(int direction)
        {
            InterfaceSession?.MarkEdited();
            changeHandler?.RestoreState(direction);
        }

        // Ritsu: an edit by the player, as opposed to the zones reloading on a skin change.
        private void beginEdit()
        {
            InterfaceSession?.MarkEdited();
            changeHandler?.BeginChange();
        }

        public void Save(bool userTriggered = true) => save(currentSkin.Value, userTriggered);

        private void save(Skin skin, bool userTriggered = true, bool onSkinChange = false)
        {
            if (!hasBegunMutating)
                return;

            if (targetScreen?.IsLoaded != true)
                return;

            SkinnableContainer[] targetContainers = availableTargets.ToArray();

            if (!targetContainers.All(c => c.ComponentsLoaded))
                return;

            bool skinTargets = false;

            foreach (var t in targetContainers)
            {
                // Ritsu: interface zones are saved in the interface version below, never in the skin.
                if (isInterfaceZone(t))
                    continue;

                skin.UpdateDrawableTarget(t);
                skinTargets = true;
            }

            // Ritsu: an automatic save (on a skin change or when the editor closes) creates no version unless something was edited.
            bool interfaceEdited = (userTriggered && !onSkinChange) || InterfaceSession?.Edited == true;

            if (interfaceEdited && InterfaceSession?.SaveToStore() is RitsuInterfaceVersion saved && userTriggered)
                onScreenDisplay?.Display(new SkinEditorToast("Interface saved", saved.Name));

            // In the case the save was user triggered, always show the save message to make them feel confident.
            if (skinTargets && (skins.Save(skin) || userTriggered))
                onScreenDisplay?.Display(new SkinEditorToast(ToastStrings.SkinSaved, skin.SkinInfo.ToString() ?? "Unknown"));
        }

        protected override bool OnHover(HoverEvent e) => true;

        protected override bool OnMouseDown(MouseDownEvent e) => true;

        // Ritsu: the skin editor is hidden first so the workshop is not covered by it.
        private void openSkinWorkshop()
        {
            skinEditorOverlay?.Hide();
            performer?.PerformFromScreen(screen => screen.Push(new SkinWorkshopScreen()));
        }

        public override void Hide()
        {
            base.Hide();
            SelectedComponents.Clear();
        }

        protected override void PopIn()
        {
            this.FadeIn(TRANSITION_DURATION, Easing.OutQuint);
        }

        protected override void PopOut()
        {
            this.FadeOut(TRANSITION_DURATION, Easing.OutQuint);
        }

        public void DeleteItems(ISerialisableDrawable[] items)
        {
            beginEdit();

            // Ritsu: a screen's own component keeps its frame (Interface Workshop, part 1a).
            foreach (var item in items.Where(i => i is not RitsuMainComponent))
                availableTargets.FirstOrDefault(t => t.Components.Contains(item))?.Remove(item, true);

            changeHandler?.EndChange();
        }

        public void BringSelectionToFront()
        {
            if (getTarget(selectedTarget.Value) is not SkinnableContainer target)
                return;

            // Ritsu: in an interface version, the order is kept per layer.
            if (isInterfaceZone(target))
            {
                InterfaceSession!.BringToFront(SelectedComponents.OfType<Drawable>());
                return;
            }

            beginEdit();

            // Iterating by target components order ensures we maintain the same order across selected components, regardless
            // of the order they were selected in.
            foreach (var d in target.Components.ToArray())
            {
                if (!SelectedComponents.Contains(d))
                    continue;

                target.Remove(d, false);

                // Selection would be reset by the remove.
                SelectedComponents.Add(d);
                target.Add(d);
            }

            changeHandler?.EndChange();
        }

        public void SendSelectionToBack()
        {
            if (getTarget(selectedTarget.Value) is not SkinnableContainer target)
                return;

            // Ritsu: in an interface version, the order is kept per layer.
            if (isInterfaceZone(target))
            {
                InterfaceSession!.SendToBack(SelectedComponents.OfType<Drawable>());
                return;
            }

            beginEdit();

            foreach (var d in target.Components.ToArray())
            {
                if (SelectedComponents.Contains(d))
                    continue;

                target.Remove(d, false);
                target.Add(d);
            }

            changeHandler?.EndChange();
        }

        #region Drag & drop import handling

        public Task Import(params string[] paths)
        {
            Schedule(() =>
            {
                var file = new FileInfo(paths.First());

                // Ritsu: images would be imported into the skin; interfaces take them in a later update (Skin Workshop step 5).
                if ((getTarget(selectedTarget.Value) ?? getFirstTarget()) is SkinnableContainer imageTarget && isInterfaceZone(imageTarget))
                {
                    onScreenDisplay?.Display(new SkinEditorToast("Images can be added to interfaces in a later update", file.Name));
                    return;
                }

                // import to skin
                currentSkin.Value.SkinInfo.PerformWrite(skinInfo =>
                {
                    using (var contents = file.OpenRead())
                        skins.AddFile(skinInfo, contents, file.Name);
                });

                // Even though we are 100% on an update thread, we need to wait for realm callbacks to fire (to correctly invalidate caches in RealmBackedResourceStore).
                // See https://github.com/realm/realm-dotnet/discussions/2634#discussioncomment-2483573 for further discussion.
                // This is the best we can do for now.
                realm.Run(r => r.Refresh());

                var skinnableTarget = getFirstTarget();

                // Import still should happen for now, even if not placeable (as it allows a user to import skin resources that would apply to legacy gameplay skins).
                if (skinnableTarget == null)
                    return;

                // place component
                var sprite = new SkinnableSprite
                {
                    SpriteName = { Value = file.Name },
                    Origin = Anchor.Centre,
                    Position = skinnableTarget.ToLocalSpace(GetContainingInputManager()!.CurrentState.Mouse.Position),
                };

                SelectedComponents.Clear();
                placeComponent(sprite, false);
            });

            return Task.CompletedTask;
        }

        Task ICanAcceptFiles.Import(ImportTask[] tasks, ImportParameters parameters) => throw new NotImplementedException();

        public IEnumerable<string> HandledExtensions => SupportedExtensions.IMAGE_EXTENSIONS;

        #endregion

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            game?.UnregisterImportHandler(this);

            // Ritsu: stop showing an unsaved interface draft.
            InterfaceSession?.End();
        }

        /// <summary>Ritsu: holds the Layers section, which draws its own header, in the components sidebar.</summary>
        private partial class LayersSidebarSection : EditorSidebarSection
        {
            public LayersSidebarSection(Drawable section)
                : base(string.Empty)
            {
                InternalChild = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding(10),
                    Child = section,
                };
            }
        }

        private partial class SkinEditorToast : Toast
        {
            public SkinEditorToast(LocalisableString value, string skinDisplayName)
                : base(SkinSettingsStrings.SkinLayoutEditor, value)
            {
                ExtraText = skinDisplayName;
            }
        }

        public partial class RevertConfirmDialog : DangerousActionDialog
        {
            public RevertConfirmDialog(Action revert)
            {
                HeaderText = CommonStrings.RevertToDefault;
                BodyText = SkinEditorStrings.RevertToDefaultDescription;
                DangerousAction = revert;
            }
        }

        #region Delegation of IEditorChangeHandler

        public event Action? OnStateChange;

        private IEditorChangeHandler? beginChangeHandler;

        public void BeginChange()
        {
            // Change handler may change between begin and end, which can cause unbalanced operations.
            // Let's track the one that was used when beginning the change so we can call EndChange on it specifically.
            InterfaceSession?.MarkEdited();
            (beginChangeHandler = changeHandler)?.BeginChange();

            if (beginChangeHandler != null)
                beginChangeHandler.OnStateChange += OnStateChange;
        }

        public void EndChange() => beginChangeHandler?.EndChange();
        public void SaveState() => changeHandler?.SaveState();

        #endregion
    }
}
