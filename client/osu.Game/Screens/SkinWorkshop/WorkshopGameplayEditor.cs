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
using osu.Framework.Testing;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Overlays;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Screens.Edit;
using osu.Game.Screens.Play;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the centre of the Gameplay category (Skin Workshop interfaces, part 1). Autoplay runs the current osu! map with its HUD,
    /// and the skin editor's layout tools sit on it: elements are selected and moved on the preview itself, in every gameplay zone.
    /// It edits a draft of the active interface version, and manages the versions listed in the right column.
    /// </summary>
    public partial class WorkshopGameplayEditor : CompositeDrawable, ISkinLayoutEditor, IEditorChangeHandler, IKeyBindingHandler<PlatformAction>
    {
        public readonly Bindable<Live<SkinInfo>> EditedSkin = new Bindable<Live<SkinInfo>>();
        public readonly Bindable<SkinRetouches> Draft = new Bindable<SkinRetouches>(new SkinRetouches());

        /// <summary>While true, the centre shows the component library instead of the preview (Tab).</summary>
        public readonly BindableBool ShowLibrary = new BindableBool();

        /// <summary>Fills the whole screen, as in game: no shading past the screen's edge. Elements can still be edited.</summary>
        public readonly BindableBool Previewing = new BindableBool();

        /// <summary>While true, the preview shows the screen without the version, and nothing can be edited.</summary>
        public readonly BindableBool Comparing = new BindableBool();

        public BindableList<ISerialisableDrawable> SelectedComponents { get; } = new BindableList<ISerialisableDrawable>();

        /// <summary>The draft being edited, once the preview's player has loaded.</summary>
        public RitsuInterfaceEditSession? Session { get; private set; }

        RitsuInterfaceEditSession? ISkinLayoutEditor.InterfaceSession => Session;

        /// <summary>Raised when the session or the gameplay zones it edits are replaced.</summary>
        public event Action? SessionChanged;

        public WorkshopHudPreview Preview { get; private set; } = null!;

        public bool HasUnsavedChanges => Session?.Edited ?? keptEdited;

        /// <summary>The draft and whether it was edited, kept while the category is not shown.</summary>
        public (RitsuInterfaceVersion? draft, bool edited) Kept => (Session?.Draft ?? keptDraft, HasUnsavedChanges);

        /// <summary>The name of the version being edited, for prompts.</summary>
        public string EditedName => Session?.Draft?.Name ?? keptDraft?.Name ?? store.Active?.Name ?? "Gameplay";

        [Resolved]
        private RitsuInterfaceStore store { get; set; } = null!;

        [Resolved]
        private RitsuInterfaceLayouts layouts { get; set; } = null!;

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private osu.Framework.Platform.Storage storage { get; set; } = null!;

        [Resolved]
        private RitsuInterfacePieceStore? pieces { get; set; }

        /// <summary>The component library's tab, kept while the workshop is open.</summary>
        public readonly Bindable<WorkshopInterfaceTab> LibraryTab = new Bindable<WorkshopInterfaceTab>();

        private WorkshopComponentLibrary? library;

        private EditorClipboard clipboard = null!;

        private RitsuInterfaceVersion? keptDraft;
        private bool keptEdited;

        private Container blueprintLayer = null!;
        private Container libraryLayer = null!;
        private Container screenFrame = null!;

        /// <summary>Shades what lies past the edge of the screen: elements there are cut off in game.</summary>
        public Container ScreenEdge { get; private set; } = null!;
        private Player? target;
        private RitsuInterfaceChangeHandler? changeHandler;
        private IEditorChangeHandler? beginChangeHandler;

        public event Action? OnStateChange;

        /// <param name="draft">A draft kept from an earlier visit to the category, shown instead of the active version.</param>
        /// <param name="edited">Whether <paramref name="draft"/> has unsaved changes.</param>
        public WorkshopGameplayEditor(RitsuInterfaceVersion? draft = null, bool edited = false)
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
                // Gameplay is laid out with the screen's shape, so the HUD sits and scales as it will in game.
                screenFrame = new Container
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both,
                    FillMode = FillMode.Fit,
                    FillAspectRatio = 16f / 9,
                    Child = Preview = new WorkshopHudPreview(),
                },
                ScreenEdge = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        edgeShade(Anchor.TopLeft), edgeShade(Anchor.BottomRight),
                    },
                },
                blueprintLayer = new Container { RelativeSizeAxes = Axes.Both },
                libraryLayer = new Container { RelativeSizeAxes = Axes.Both },
            };

            Preview.EditedSkin.BindTo(EditedSkin);
            Preview.Draft.BindTo(Draft);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Comparing.BindValueChanged(c =>
            {
                Session?.SetComparing(c.NewValue);
                SelectedComponents.Clear();
                blueprintLayer.FadeTo(c.NewValue ? 0 : 1, 100, Easing.OutQuint);

                if (c.NewValue)
                    ShowLibrary.Value = false;
            });

            ShowLibrary.BindValueChanged(_ => updateLibrary());
            SelectedComponents.BindCollectionChanged((_, _) => updateMarkedKey());

            Previewing.BindValueChanged(p =>
            {
                SelectedComponents.Clear();
                ShowLibrary.Value = false;
                CornerRadius = p.NewValue ? 0 : 8;
                ScreenEdge.FadeTo(p.NewValue ? 0 : 1, 100, Easing.OutQuint);
            });
        }

        // The component library covers the preview while it is shown; it borrows the screen HUD's dependencies to list what can be placed there.
        private void updateLibrary()
        {
            libraryLayer.Clear();
            library = null;

            if (!ShowLibrary.Value)
                return;

            if (Session == null || Comparing.Value || zones().FirstOrDefault(z => RitsuInterfaceZones.For(z.Lookup) == RitsuInterfaceZone.RulesetHud) is not SkinnableContainer hud)
            {
                ShowLibrary.Value = false;
                return;
            }

            library = new WorkshopComponentLibrary(hud);
            library.SelectedTab.BindTo(LibraryTab);
            library.Picked += entry =>
            {
                ShowLibrary.Value = false;
                Place(entry);
            };
            libraryLayer.Child = library;
            updateMarkedKey();
        }

        // The library marks the tile of the one selected element.
        private void updateMarkedKey()
        {
            if (library == null)
                return;

            library.MarkedKey.Value = SelectedComponents.Count == 1 && SelectedComponents[0] is Drawable selected
                ? WorkshopComponentLibrary.KeyOf(selected, pieces)
                : null;
        }

        private static Box edgeShade(Anchor side) => new Box
        {
            Anchor = side,
            Origin = side,
            Colour = Colour4.Black,
            Alpha = 0.6f,
        };

        /// <summary>The width-to-height ratio the preview is laid out with.</summary>
        internal float ScreenAspect => screenFrame.FillAspectRatio;

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        // The player plays on the screen stack the workshop sits in, but with the toolbar hidden:
        // the area above the workshop that the toolbar takes belongs to gameplay too.
        private void updateScreenFrame()
        {
            var screen = this.FindClosestParent<Screens.OsuScreen>();
            if (screen == null || screen.DrawHeight <= 0)
                return;

            var area = screen.ScreenSpaceDrawQuad.AABBFloat;
            float top = game != null ? Math.Min(area.Top, game.ScreenSpaceDrawQuad.AABBFloat.Top) : area.Top;

            if (area.Bottom - top > 0)
                screenFrame.FillAspectRatio = area.Width / (area.Bottom - top);

            // Two shades cover the bands left by the frame, on its sides or above and below it.
            var frame = screenFrame.DrawSize;
            bool sideBands = DrawWidth - frame.X > DrawHeight - frame.Y;
            var band = sideBands ? new Vector2((DrawWidth - frame.X) / 2, DrawHeight) : new Vector2(DrawWidth, (DrawHeight - frame.Y) / 2);

            foreach (var shade in ScreenEdge.Children)
                shade.Size = Vector2.ComponentMax(band, Vector2.Zero);
        }

        private IEnumerable<SkinnableContainer> zones()
            => target?.ChildrenOfType<SkinnableContainer>().Where(c => RitsuInterfaceZones.For(c.Lookup) != null) ?? Enumerable.Empty<SkinnableContainer>();

        protected override void Update()
        {
            base.Update();

            updateScreenFrame();

            // The tools leave a player as soon as it is replaced, so nothing edits or captures zones on their way out.
            if (target != null && Preview.PlaybackPlayer != target)
                detach();

            if (Preview.PlaybackPlayer is not { IsLoaded: true } player || player == target)
                return;

            var found = player.ChildrenOfType<SkinnableContainer>().Where(c => RitsuInterfaceZones.For(c.Lookup) != null).ToArray();
            if (found.Length == 0 || found.Any(z => !z.ComponentsLoaded))
                return;

            target = player;
            attach();
        }

        // Builds the session (once), the undo history and the tools over the current player's zones.
        private void attach()
        {
            SelectedComponents.Clear();

            if (Session == null)
            {
                Session = new RitsuInterfaceEditSession(layouts, zones);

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
            changeHandler = new RitsuInterfaceChangeHandler(Session, zones());

            blueprintLayer.Child = new SkinBlueprintContainer(zones().Cast<ISerialisableDrawableContainer>().ToArray()) { RelativeSizeAxes = Axes.Both };

            if (ShowLibrary.Value)
                updateLibrary();

            SessionChanged?.Invoke();
        }

        private void detach()
        {
            changeHandler?.Dispose();
            changeHandler = null;
            blueprintLayer.Clear();
            SelectedComponents.Clear();
            ShowLibrary.Value = false;
            target = null;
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
            target = null;
            SelectedComponents.Clear();
            SessionChanged?.Invoke();
        }

        /// <summary>Saves the version being edited.</summary>
        public void Save()
        {
            if (Session != null)
            {
                Session.SaveToStore();
                return;
            }

            // The preview is not back yet: the draft kept from before is saved as it is.
            if (keptEdited && keptDraft != null)
            {
                store.Save(RitsuInterfaceEditSession.Clone(keptDraft));
                store.ActiveID = keptDraft.ID;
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

        /// <summary>Stops the preview and gives the draft back to the game; call before removing the editor.</summary>
        public void Stop()
        {
            // Null if the editor never loaded.
            Preview?.Stop();
            Session?.End();
        }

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

        public void Activate(RitsuInterfaceVersion version)
        {
            if (version.ID == store.ActiveID && Session?.Draft?.ID == version.ID)
                return;

            ConfirmLeave(() =>
            {
                store.ActiveID = version.ID;
                restart();
            });
        }

        /// <summary>Copies what is shown, unsaved changes included, into a new active version.</summary>
        public void NewVersion()
        {
            if (Session == null)
                return;

            Session.Capture();

            string name = nextName();
            var version = Session.Draft?.Duplicate(name) ?? new RitsuInterfaceVersion { Name = name };

            store.Save(version);
            store.ActiveID = version.ID;
            restart();
        }

        public void Rename(RitsuInterfaceVersion version, string name)
        {
            version.Name = name;
            store.Save(version);

            // The draft of this version is saved over it later; it keeps the new name.
            if (Session?.Draft is RitsuInterfaceVersion draft && draft.ID == version.ID)
                draft.Name = name;
        }

        public void Duplicate(RitsuInterfaceVersion version) => store.Save(version.Duplicate($"{version.Name} (copy)"));

        public void Delete(RitsuInterfaceVersion version)
        {
            bool edited = Session?.Draft?.ID == version.ID;

            store.Delete(version.ID);

            if (edited)
                restart();
        }

        private string nextName()
        {
            var names = store.Versions.Select(v => v.Name).ToHashSet();

            for (int i = 1;; i++)
            {
                string name = $"Gameplay {i}";
                if (!names.Contains(name))
                    return name;
            }
        }

        #endregion

        #region Editing

        /// <summary>Adds a new element of <paramref name="type"/> at the centre of the screen, in the current layer, and selects it.</summary>
        public bool Place(Type type) => canPlace(out _) && Activator.CreateInstance(type) is ISerialisableDrawable component && Place(component);

        /// <summary>
        /// Adds what a library entry places: a generic component, a code-drawn skin's component with its settings, or a legacy skin's element
        /// copied as a <see cref="RitsuSkinPiece"/> (its files go to Ritsu's interface storage; the skin is only read).
        /// </summary>
        public bool Place(WorkshopInterfaceEntry entry)
        {
            if (!canPlace(out _))
                return false;

            ISerialisableDrawable? component;

            try
            {
                component = entry switch
                {
                    GenericEntry generic => Activator.CreateInstance(generic.Component) as ISerialisableDrawable,
                    CodeEntry code => CreateFromInfo(code.Info) as ISerialisableDrawable,
                    LegacyEntry legacy => createPiece(legacy),
                    _ => null,
                };
            }
            catch (Exception e)
            {
                osu.Framework.Logging.Logger.Error(e, $"Ritsu: could not place {entry.Name}.");
                return false;
            }

            return component != null && Place(component);
        }

        /// <summary>A code-drawn skin's component with its settings, without the place it had in that skin.</summary>
        public static Drawable CreateFromInfo(SerialisedDrawableInfo info)
        {
            var drawable = info.CreateInstance();
            drawable.Position = Vector2.Zero;
            drawable.Rotation = 0;
            drawable.Scale = Vector2.One;
            drawable.Anchor = Anchor.Centre;
            drawable.Origin = Anchor.Centre;
            return drawable;
        }

        /// <summary>A legacy skin's element files (with saved retouches) and the skin.ini values a piece keeps, its Version included.</summary>
        public static (IReadOnlyDictionary<string, byte[]> Files, IReadOnlyDictionary<string, string> Config) ReadPiece(LegacyEntry entry, SkinManager skins,
                                                                                                                     osu.Framework.Platform.Storage storage)
        {
            var info = entry.Skin.Skin.PerformRead(s => s.Detach());
            var retouches = skins.RetouchStore.Load(info.ID);
            var reader = new SkinComponentReader(info, retouches, skins, storage);
            var (files, config) = reader.Read(entry.ImageSet);

            // A legacy health bar is drawn by the skin that has its background: without one, the game draws the classic bar, so that is what is copied.
            if (entry.ImageSet == LibraryComponentType.HealthBar && !files.Keys.Any(f => f.StartsWith("scorebar-bg", StringComparison.OrdinalIgnoreCase)))
            {
                var classic = skins.DefaultClassicSkin.SkinInfo.PerformRead(s => s.Detach());
                reader = new SkinComponentReader(classic, new Skinning.Retouches.SkinRetouches(), skins, storage);
                (files, config) = reader.Read(entry.ImageSet);
            }

            return (files, RitsuPieceSkin.ConfigFor(entry.ImageSet, config, reader.Version, retouches));
        }

        private RitsuSkinPiece? createPiece(LegacyEntry entry)
        {
            if (pieces == null)
                return null;

            var (files, config) = ReadPiece(entry, skins, storage);
            string id = pieces.Create(entry.Component, entry.ImageSet, entry.Skin.Skin.ID, entry.Skin.Name, RitsuPieceSkin.Normalise(entry.ImageSet, files), config);
            return pieces.Get(id) is RitsuInterfacePiece piece ? RitsuSkinPiece.For(piece) : null;
        }

        private bool canPlace(out SkinnableContainer hud)
        {
            hud = null!;

            if (Session == null || Comparing.Value || Session.CurrentLayerLocked
                || zones().FirstOrDefault(z => RitsuInterfaceZones.For(z.Lookup) == RitsuInterfaceZone.RulesetHud) is not SkinnableContainer found)
                return false;

            hud = found;
            return true;
        }

        /// <summary>Adds <paramref name="component"/> at the centre of the screen, in the current layer, and selects it.</summary>
        public bool Place(ISerialisableDrawable component)
        {
            if (!canPlace(out var hud))
                return false;

            var drawable = (Drawable)component;
            drawable.Anchor = Anchor.Centre;
            drawable.Origin = Anchor.Centre;

            BeginChange();

            try
            {
                hud.Add(component);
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

            foreach (var item in items)
                zones().FirstOrDefault(t => t.Components.Contains(item))?.Remove(item, true);

            EndChange();
        }

        public void BringSelectionToFront() => Session?.BringToFront(SelectedComponents.OfType<Drawable>().ToArray());

        public void SendSelectionToBack() => Session?.SendToBack(SelectedComponents.OfType<Drawable>().ToArray());

        public bool OnPressed(KeyBindingPressEvent<PlatformAction> e)
        {
            if (Session == null || Comparing.Value || ShowLibrary.Value)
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
            if (SelectedComponents.Count > 0)
                clipboard.Content.Value = JsonConvert.SerializeObject(SelectedComponents.Cast<Drawable>().Select(s => s.CreateSerialisedInfo()).ToArray());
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

            if (infos == null || zones().FirstOrDefault(z => RitsuInterfaceZones.For(z.Lookup) == RitsuInterfaceZone.RulesetHud) is not SkinnableContainer hud)
                return;

            BeginChange();
            SelectedComponents.Clear();

            foreach (var component in infos.Select(i => i.CreateInstance()).OfType<ISerialisableDrawable>())
            {
                try
                {
                    hud.Add(component);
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

    /// <summary>Ritsu: the workshop preview with its HUD and gameplay layouts shown, for the layout tools to sit on.</summary>
    public partial class WorkshopHudPreview : WorkshopPreview
    {
        protected override bool ShowsHud => true;

        public WorkshopHudPreview()
        {
            // Elements placed past the screen's edge stay visible (shaded by the editor) so they can still be grabbed.
            Masking = false;
            CornerRadius = 0;
        }
    }
}
