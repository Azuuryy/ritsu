// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Database;
using osu.Game.Overlays;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Screens.Edit;
using osu.Game.Screens.Edit.Components;
using osu.Game.Screens.Play;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Retouches;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>Ritsu: the tabs of the Skin Workshop.</summary>
    public enum WorkshopTab
    {
        Retouches,
        Gameplay,
    }

    /// <summary>
    /// Ritsu: the Gameplay tab of the Skin Workshop (Skin Workshop interfaces, part 1). Autoplay runs the current osu! map with its HUD,
    /// the skin editor of the game sits on it and edits the active interface version, and the versions are listed beside it.
    /// The preview and the editor exist only while the tab is shown.
    /// </summary>
    public partial class WorkshopGameplayTab : CompositeDrawable
    {
        private const float list_width = 220;
        private const float gap = 10;

        public readonly Bindable<Live<SkinInfo>> EditedSkin = new Bindable<Live<SkinInfo>>();
        public readonly Bindable<SkinRetouches> Draft = new Bindable<SkinRetouches>(new SkinRetouches());
        public readonly BindableBool ComparingOriginal = new BindableBool();

        [Resolved]
        private RitsuInterfaceStore store { get; set; } = null!;

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        public WorkshopInterfaceVersionList Versions { get; private set; } = null!;

        /// <summary>The gameplay the editor sits on, while the tab is shown.</summary>
        public WorkshopHudPreview? Preview { get; private set; }

        /// <summary>The skin editor, once the preview's player has loaded.</summary>
        public SkinEditor? Editor { get; private set; }

        public bool HasUnsavedChanges => Editor?.InterfaceSession?.Edited == true;

        /// <summary>The name of the version being edited, for prompts.</summary>
        public string EditedName => Editor?.InterfaceSession?.Draft?.Name ?? store.Active?.Name ?? "Gameplay";

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            // The editor's clipboard, shared with the game's skin editor when there is one.
            dependencies.Cache(parent.Get<SkinEditorOverlay>()?.Clipboard ?? new EditorClipboard());
            return dependencies;
        }

        private Container editorHost = null!;
        private Player? editorTarget;
        private bool shown;

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChild = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.Absolute, list_width),
                    new Dimension(GridSizeMode.Absolute, gap),
                    new Dimension(),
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
                            Child = Versions = new WorkshopInterfaceVersionList { RelativeSizeAxes = Axes.Both },
                        },
                        Empty(),
                        editorHost = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 8,
                        },
                    },
                },
            };

            Versions.ActivateRequested += Activate;
            Versions.NewVersionRequested += NewVersion;
            Versions.RenameRequested += Rename;
            Versions.DuplicateRequested += Duplicate;
            Versions.DeleteConfirmed += Delete;
        }

        /// <summary>Shows or hides the tab. Hiding drops the editor without saving: ask first.</summary>
        public void SetShown(bool value)
        {
            if (shown == value)
                return;

            shown = value;

            if (shown)
            {
                editorHost.Add(Preview = new WorkshopHudPreview
                {
                    // The editor's menu and sidebars frame the gameplay.
                    Padding = new MarginPadding { Top = SkinEditor.MENU_HEIGHT, Horizontal = EditorSidebar.WIDTH },
                });
                Preview.EditedSkin.BindTo(EditedSkin);
                Preview.Draft.BindTo(Draft);
                Preview.ComparingOriginal.BindTo(ComparingOriginal);
            }
            else
            {
                dropEditor();

                if (Preview != null)
                {
                    Preview.Stop();
                    editorHost.Remove(Preview, true);
                    Preview = null;
                }
            }
        }

        protected override void Update()
        {
            base.Update();

            if (!shown || Preview?.PlaybackPlayer is not { IsLoaded: true } player || player == editorTarget)
                return;

            editorTarget = player;

            // Created once the player's zones exist, so the editor sees only gameplay zones and never makes the skin editable.
            if (Editor == null)
                editorHost.Add(Editor = new SkinEditor(player) { Embedded = true });
            else
                Editor.UpdateTargetScreen(player);
        }

        private void dropEditor()
        {
            if (Editor == null)
                return;

            Editor.InterfaceSession?.End();
            Editor.Expire();
            Editor = null;
            editorTarget = null;
        }

        /// <summary>Saves the version being edited.</summary>
        public void Save() => Editor?.Save();

        /// <summary>Drops unsaved changes: the editor starts again from the active version.</summary>
        public void Discard()
        {
            if (HasUnsavedChanges)
                dropEditor();
        }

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
                    dropEditor();
                    proceed();
                },
                cancel: () => { }));
        }

        public void Activate(RitsuInterfaceVersion version)
        {
            if (version.ID == store.ActiveID && Editor?.InterfaceSession?.Draft?.ID == version.ID)
                return;

            ConfirmLeave(() =>
            {
                store.ActiveID = version.ID;
                dropEditor();
            });
        }

        /// <summary>Copies what is shown, unsaved changes included, into a new active version.</summary>
        public void NewVersion()
        {
            var session = Editor?.InterfaceSession;
            if (session == null)
                return;

            session.Capture();

            string name = nextName();
            var version = session.Draft?.Duplicate(name) ?? new RitsuInterfaceVersion { Name = name };

            store.Save(version);
            store.ActiveID = version.ID;
            dropEditor();
        }

        public void Rename(RitsuInterfaceVersion version, string name)
        {
            version.Name = name;
            store.Save(version);

            // The draft of this version is saved over it later; it keeps the new name.
            if (Editor?.InterfaceSession?.Draft is RitsuInterfaceVersion draft && draft.ID == version.ID)
                draft.Name = name;
        }

        public void Duplicate(RitsuInterfaceVersion version) => store.Save(version.Duplicate($"{version.Name} (copy)"));

        public void Delete(RitsuInterfaceVersion version)
        {
            bool edited = Editor?.InterfaceSession?.Draft?.ID == version.ID;

            store.Delete(version.ID);

            if (edited)
                dropEditor();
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

        protected override void Dispose(bool isDisposing)
        {
            Editor?.InterfaceSession?.End();
            base.Dispose(isDisposing);
        }
    }

    /// <summary>Ritsu: the workshop preview with its HUD and gameplay layouts shown, for the skin editor to sit on.</summary>
    public partial class WorkshopHudPreview : WorkshopPreview
    {
        protected override bool ShowsHud => true;
    }
}
