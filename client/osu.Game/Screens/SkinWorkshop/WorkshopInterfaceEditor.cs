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
using osu.Framework.Input;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Screens.Edit;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Screens.SkinWorkshop
{
    public abstract partial class WorkshopInterfaceEditor : CompositeDrawable, ISkinLayoutEditor, IEditorChangeHandler, IKeyBindingHandler<PlatformAction>
    {
        protected abstract RitsuInterfaceLayouts Layouts { get; }

        protected abstract Drawable CreatePreview();

        protected abstract IEnumerable<SkinnableContainer> Targets();

        public abstract string DefaultName { get; }

        /// <summary>Whether the screen has a playfield elements can follow.</summary>
        public virtual bool HasPlayfield => true;

        /// <summary>Shows another version of one of the screen's own components, on screens that have them.</summary>
        public virtual bool SetVersion(string componentID, RitsuComponentVersion version) => false;

        /// <summary>Where the screen's main components start from, for screens that have a starting point (the Play menu), or null.</summary>
        public virtual RitsuComponentVersion? StartingPoint => null;

        /// <summary>Shows every main component in <paramref name="start"/>'s version and records it in the draft, as one undo step.</summary>
        public virtual bool SetStartingPoint(RitsuComponentVersion start) => false;

        /// <summary>
        /// A draft of the active set kept beside the layout (the results style), saved, discarded and asked about with it (interface sets,
        /// part 2a).
        /// </summary>
        public IWorkshopSetDraft? SetDraft { get; set; }

        protected virtual SkinnableContainer? PlacementTarget => Targets().FirstOrDefault();

        protected Drawable? AttachedPreview { get; private set; }

        /// <summary>While true, the centre shows the component library instead of the preview (Tab).</summary>
        public readonly BindableBool ShowLibrary = new BindableBool();

        /// <summary>Fills the whole screen while keeping the editing tools available.</summary>
        public readonly BindableBool Previewing = new BindableBool();

        /// <summary>While true, the preview shows the screen without the version, and nothing can be edited.</summary>
        public readonly BindableBool Comparing = new BindableBool();

        /// <summary>While true, the preview can be tried and nothing can be edited (part 2b).</summary>
        public readonly BindableBool Testing = new BindableBool();

        public BindableList<ISerialisableDrawable> SelectedComponents { get; } = new BindableList<ISerialisableDrawable>();

        /// <summary>The draft being edited, once the preview has loaded.</summary>
        public RitsuInterfaceEditSession? Session { get; private set; }

        RitsuInterfaceEditSession? ISkinLayoutEditor.InterfaceSession => Session;

        /// <summary>Raised when the session or the zones it edits are replaced.</summary>
        public event Action? SessionChanged;

        public bool HasUnsavedChanges => layoutEdited || SetDraft?.HasUnsavedChanges == true;

        private bool layoutEdited => Session?.Edited ?? keptEdited;

        /// <summary>The draft and whether it was edited, kept while the category is not shown.</summary>
        public (RitsuInterfaceVersion? draft, bool edited) Kept => (Session?.Draft ?? keptDraft, layoutEdited);

        /// <summary>The name of the version being edited, for prompts.</summary>
        public string EditedName => Store.Sets.Active.Name;

        private RitsuInterfaceStore Store => Layouts.Store;

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        private EditorClipboard clipboard = null!;

        private RitsuInterfaceVersion? keptDraft;
        private bool keptEdited;

        private Container blueprintLayer = null!;
        private Container libraryLayer = null!;
        private Container testingNote = null!;
        private RitsuInterfaceChangeHandler? changeHandler;
        private IEditorChangeHandler? beginChangeHandler;

        public event Action? OnStateChange;

        /// <param name="draft">A draft kept from an earlier visit to the category, shown instead of the active version.</param>
        /// <param name="edited">Whether <paramref name="draft"/> has unsaved changes.</param>
        protected WorkshopInterfaceEditor(RitsuInterfaceVersion? draft = null, bool edited = false)
        {
            keptDraft = draft;
            keptEdited = edited;
        }

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            // The layout tools resolve their host and its undo history through these.
            dependencies.CacheAs<ISkinLayoutEditor>(this);
            dependencies.CacheAs<IEditorChangeHandler>(this);
            // The editor's clipboard, shared with the game's skin editor when there is one.
            dependencies.Cache(clipboard = parent.Get<SkinEditorOverlay>()?.Clipboard ?? new EditorClipboard());
            return dependencies;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Masking = true;
            CornerRadius = 8;

            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                CreatePreview(),
                blueprintLayer = new Container { RelativeSizeAxes = Axes.Both },
                libraryLayer = new Container { RelativeSizeAxes = Axes.Both },
                testingNote = new Container
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Y = 48,
                    AutoSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 8,
                    Alpha = 0,
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                        new OsuSpriteText
                        {
                            Margin = new MarginPadding { Horizontal = 12, Vertical = 6 },
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                            Text = "Test mode — nothing is changed. Esc to stop.",
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Comparing.BindValueChanged(c =>
            {
                Session?.SetComparing(c.NewValue);
                SelectedComponents.Clear();
                updateTools();

                if (c.NewValue)
                    ShowLibrary.Value = false;
            });

            Testing.BindValueChanged(t =>
            {
                SelectedComponents.Clear();
                updateTools();
                testingNote.FadeTo(t.NewValue ? 1 : 0, 100, Easing.OutQuint);

                if (t.NewValue)
                    ShowLibrary.Value = false;
            });

            ShowLibrary.BindValueChanged(_ => updateLibrary());
            SelectedComponents.BindCollectionChanged((_, _) => updateMarkedKey());

            Previewing.BindValueChanged(p =>
            {
                SelectedComponents.Clear();
                ShowLibrary.Value = false;
                CornerRadius = p.NewValue ? 0 : 8;
            });
        }

        // The tools are drawn, and take input, only while the screen is being edited.
        private void updateTools() => blueprintLayer.FadeTo(Comparing.Value || Testing.Value ? 0 : 1, 100, Easing.OutQuint);

        protected virtual Drawable? CreateLibrary() => null;

        protected virtual void UpdateLibrarySelection(Drawable library)
        {
        }

        private void updateLibrary()
        {
            libraryLayer.Clear();

            if (!ShowLibrary.Value)
                return;

            if (Session == null || Comparing.Value || Testing.Value || CreateLibrary() is not Drawable library)
            {
                ShowLibrary.Value = false;
                return;
            }

            libraryLayer.Child = library;
            UpdateLibrarySelection(library);
        }

        private void updateMarkedKey()
        {
            if (libraryLayer.Children.FirstOrDefault() is Drawable library)
                UpdateLibrarySelection(library);
        }

        // Builds the session (once), the undo history and the tools over the preview's zones.
        protected void AttachTargets(Drawable preview)
        {
            AttachedPreview = preview;
            SelectedComponents.Clear();

            if (Session == null)
            {
                Session = new RitsuInterfaceEditSession(Layouts, Targets);

                if (keptDraft != null)
                {
                    Session.Show(keptDraft);
                    if (keptEdited)
                        Session.MarkEdited();
                }

                keptDraft = null;
                keptEdited = false;
            }

            Session.Attach();

            if (Comparing.Value)
                Session.SetComparing(true);

            changeHandler?.Dispose();
            changeHandler = new RitsuInterfaceChangeHandler(Session, Targets());

            blueprintLayer.Child = new SkinBlueprintContainer(Targets().Cast<ISerialisableDrawableContainer>().ToArray()) { RelativeSizeAxes = Axes.Both };

            if (ShowLibrary.Value)
                updateLibrary();

            SessionChanged?.Invoke();
        }

        protected void DetachTargets()
        {
            changeHandler?.Dispose();
            changeHandler = null;
            blueprintLayer.Clear();
            SelectedComponents.Clear();
            ShowLibrary.Value = false;
            AttachedPreview = null;
            SessionChanged?.Invoke();
        }

        /// <summary>Starts again from the active version: unsaved changes and the undo history are dropped.</summary>
        private void restart()
        {
            Session?.End();
            Session = null;
            keptDraft = null;
            keptEdited = false;
            changeHandler?.Dispose();
            changeHandler = null;
            blueprintLayer.Clear();
            ShowLibrary.Value = false;
            AttachedPreview = null;
            SelectedComponents.Clear();
            SetDraft?.Discard();
            SessionChanged?.Invoke();
        }

        /// <summary>Saves the version being edited, and the set's other draft.</summary>
        public void Save()
        {
            // A change to the set's other draft alone leaves the layout as it is stored.
            if (layoutEdited || SetDraft?.HasUnsavedChanges != true)
                saveLayout();

            if (SetDraft?.HasUnsavedChanges == true)
            {
                // After the layout, so both land in the same set (a built-in one's copy, made by whichever saves first).
                Store.ActiveID = Store.Sets.Edit(Store.ActiveID, SetDraft.ApplyTo);
                SetDraft.Discard();
            }
        }

        private void saveLayout()
        {
            if (Session != null)
            {
                Session.SaveToStore();
                return;
            }

            // The preview is not back yet: the draft kept from before is saved as it is.
            if (keptEdited && keptDraft != null)
            {
                Store.ActiveID = keptDraft.ID = Store.Save(RitsuInterfaceEditSession.Clone(keptDraft));
                keptEdited = false;
            }
        }

        /// <summary>Drops unsaved changes: editing starts again from the active version.</summary>
        public void Discard()
        {
            if (HasUnsavedChanges)
                restart();
        }

        /// <summary>Empties the draft, so the skin's layout shows. Saved only by <see cref="Save"/>.</summary>
        public void RevertToDefault()
        {
            SelectedComponents.Clear();
            Session?.RevertToDefault();
        }

        /// <summary>Ends the edit session before removing the editor.</summary>
        public virtual void Stop() => Session?.End();

        #region Versions

        /// <summary>Runs <paramref name="proceed"/>, asking first about unsaved changes.</summary>
        public void ConfirmLeave(Action proceed)
        {
            if (!HasUnsavedChanges || dialogOverlay == null)
            {
                proceed();
                return;
            }

            if (dialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog existing)
            {
                existing.Flash();
                return;
            }

            dialogOverlay.Push(WorkshopUnsavedChangesDialog.ForInterface(EditedName,
                save: () =>
                {
                    Save();
                    proceed();
                },
                discard: () =>
                {
                    restart();
                    proceed();
                },
                cancel: () => { }));
        }

        public void Activate(RitsuInterfaceSet set)
        {
            if (set.ID == Store.ActiveID)
                return;

            ConfirmLeave(() =>
            {
                Store.ActiveID = set.ID;
                restart();
            });
        }

        /// <summary>Copies what is shown, unsaved changes included, into a new active version.</summary>
        public void NewVersion()
        {
            Session?.Capture();

            string name = Store.Sets.UniqueName("New set");
            var version = Kept.draft?.Duplicate(name);

            // A new set, copied from the active one, holding what is shown for this screen.
            Store.ActiveID = Store.Sets.Edit(Guid.NewGuid().ToString(), s =>
            {
                s.Name = name;
                if (version != null)
                    s.SetEntry(Store.Screen, version);

                if (SetDraft?.HasUnsavedChanges == true)
                    SetDraft.ApplyTo(s);
            });
            restart();
        }

        public void Rename(RitsuInterfaceSet set, string name)
        {
            if (set.IsBuiltIn || string.IsNullOrWhiteSpace(name))
                return;

            Store.Sets.Edit(set.ID, s => s.Name = name);

            // The draft of this set is saved over it later; it keeps the new name.
            if (Session?.Draft is RitsuInterfaceVersion draft && draft.ID == set.ID)
                draft.Name = name;
        }

        /// <summary>A copy of the set, named after it, left inactive.</summary>
        public void Duplicate(RitsuInterfaceSet set) => Store.Sets.Duplicate(set.ID);

        public void Delete(RitsuInterfaceSet set)
        {
            if (set.IsBuiltIn)
                return;

            bool shown = set.ID == Store.ActiveID || Session?.Draft?.ID == set.ID;

            Store.Delete(set.ID);

            if (shown)
                restart();
        }

        #endregion

        #region Editing

        /// <summary>Adds a new element of <paramref name="type"/> at the centre of the screen, in the current layer, and selects it.</summary>
        public bool Place(Type type) => CanPlace(out _) && Activator.CreateInstance(type) is ISerialisableDrawable component && Place(component);

        protected bool CanPlace(out SkinnableContainer target)
        {
            target = null!;

            if (Session == null || Comparing.Value || Session.CurrentLayerLocked
                || PlacementTarget is not SkinnableContainer found)
                return false;

            target = found;
            return true;
        }

        /// <summary>Adds <paramref name="component"/> at the centre of the screen, in the current layer, and selects it.</summary>
        public bool Place(ISerialisableDrawable component)
        {
            if (!CanPlace(out var target))
                return false;

            var drawable = (Drawable)component;
            drawable.Anchor = Anchor.Centre;
            drawable.Origin = Anchor.Centre;

            BeginChange();

            try
            {
                target.Add(component);
            }
            catch
            {
                // May fail if dependencies are not available, for instance.
                EndChange();
                return false;
            }

            EndChange();

            SelectedComponents.Clear();
            SelectedComponents.Add(component);
            return true;
        }

        public void DeleteItems(ISerialisableDrawable[] items)
        {
            BeginChange();

            // A screen's own component keeps its frame.
            foreach (var item in items.Where(i => i is not RitsuMainComponent))
                Targets().FirstOrDefault(t => t.Components.Contains(item))?.Remove(item, true);

            EndChange();
        }

        public void BringSelectionToFront() => Session?.BringToFront(SelectedComponents.OfType<Drawable>().ToArray());

        public void SendSelectionToBack() => Session?.SendToBack(SelectedComponents.OfType<Drawable>().ToArray());

        public bool OnPressed(KeyBindingPressEvent<PlatformAction> e)
        {
            if (Session == null || Comparing.Value || Testing.Value || ShowLibrary.Value)
                return false;

            switch (e.Action)
            {
                case PlatformAction.Cut:
                    copy();
                    DeleteItems(SelectedComponents.ToArray());
                    return true;

                case PlatformAction.Copy:
                    copy();
                    return true;

                case PlatformAction.Paste:
                    paste();
                    return true;

                case PlatformAction.Undo:
                    RestoreState(-1);
                    return true;

                case PlatformAction.Redo:
                    RestoreState(1);
                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<PlatformAction> e)
        {
        }

        private void copy()
        {
            // A screen's own component has one frame; it is never copied.
            var copied = SelectedComponents.Cast<Drawable>().Where(d => d is not RitsuMainComponent).ToArray();

            if (copied.Length > 0)
                clipboard.Content.Value = JsonConvert.SerializeObject(copied.Select(s => s.CreateSerialisedInfo()).ToArray());
        }

        private void paste()
        {
            if (string.IsNullOrEmpty(clipboard.Content.Value) || Session?.CurrentLayerLocked != false)
                return;

            SerialisedDrawableInfo[]? infos;

            try
            {
                infos = JsonConvert.DeserializeObject<SerialisedDrawableInfo[]>(clipboard.Content.Value);
            }
            catch (JsonException)
            {
                return;
            }

            if (infos == null || PlacementTarget is not SkinnableContainer target)
                return;

            BeginChange();
            SelectedComponents.Clear();

            foreach (var component in infos.Where(i => i.Type != typeof(RitsuMainComponent)).Select(i => i.CreateInstance()).OfType<ISerialisableDrawable>())
            {
                try
                {
                    target.Add(component);
                    SelectedComponents.Add(component);
                }
                catch
                {
                    // May fail if dependencies are not available, for instance.
                }
            }

            EndChange();
        }

        #endregion

        #region IEditorChangeHandler, delegated to the interface's undo history

        public void BeginChange()
        {
            Session?.MarkEdited();

            // The handler may be replaced between begin and end: end the one that began.
            (beginChangeHandler = changeHandler)?.BeginChange();

            if (beginChangeHandler != null)
                beginChangeHandler.OnStateChange += OnStateChange;
        }

        public void EndChange() => beginChangeHandler?.EndChange();

        public void SaveState()
        {
            // Called by the element's settings when one changes.
            Session?.MarkEdited();
            changeHandler?.SaveState();
        }

        public void RestoreState(int direction)
        {
            if (changeHandler == null)
                return;

            Session?.MarkEdited();
            SelectedComponents.Clear();
            changeHandler.RestoreState(direction);
        }

        #endregion

        protected override void Dispose(bool isDisposing)
        {
            Session?.End();
            changeHandler?.Dispose();
            base.Dispose(isDisposing);
        }
    }

    /// <summary>Ritsu: a draft of part of the active interface set other than a screen's layout (the results style, part 2a).</summary>
    public interface IWorkshopSetDraft
    {
        bool HasUnsavedChanges { get; }

        /// <summary>Writes the draft into <paramref name="set"/>.</summary>
        void ApplyTo(RitsuInterfaceSet set);

        /// <summary>Drops the draft: it shows the active set again.</summary>
        void Discard();
    }
}
