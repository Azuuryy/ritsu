// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: the centre of the Interface Workshop's Play menu category (Song Select, part 1a). A real Song Select runs in the preview and the skin
    /// editor's layout tools sit on it: its own components are selected, moved and resized through their frames.
    /// </summary>
    public partial class WorkshopSongSelectEditor : WorkshopInterfaceEditor
    {
        [Resolved]
        private RitsuInterfaceLayoutSet interfaces { get; set; } = null!;

        protected override RitsuInterfaceLayouts Layouts => interfaces.SongSelect;

        public override string DefaultName => "Song Select";

        public override bool HasPlayfield => false;

        public WorkshopSongSelectPreview Preview { get; private set; } = null!;

        /// <summary>Dims what is drawn outside the previewed screen and outlines the screen.</summary>
        internal WorkshopScreenSurround Surround { get; private set; } = null!;

        public WorkshopSongSelectEditor(RitsuInterfaceVersion? draft = null, bool edited = false)
            : base(draft, edited)
        {
        }

        // Ritsu: the library's pictures of the components, and what takes them from the preview (part 2c).
        private RitsuLibraryPictures pictures = null!;

        internal WorkshopComponentPhotographer Photographer { get; private set; } = null!;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.Cache(pictures = new RitsuLibraryPictures(parent.Get<Storage>()));
            return dependencies;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            AddInternal(Photographer = new WorkshopComponentPhotographer(Preview, pictures) { RelativeSizeAxes = Axes.Both });

            // In full preview the screen is the window: no outline over it.
            Previewing.BindValueChanged(p => Surround.ShowOutline = !p.NewValue, true);

            // The library hides the preview, so the versions are switched behind it. Bound after the base class, which has made the library by now.
            ShowLibrary.BindValueChanged(_ =>
            {
                if (ShowLibrary.Value)
                    Photographer.Start();
                else
                    Photographer.Stop();
            }, true);
        }

        protected override Drawable CreatePreview()
        {
            Preview = new WorkshopSongSelectPreview();
            Preview.TestMode.BindTo(Testing);

            return new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both,
                // Laid out with a 16:9 screen's shape, as most players see it.
                FillMode = FillMode.Fit,
                FillAspectRatio = 16f / 9,
                Children = new Drawable[]
                {
                    Preview,
                    Surround = new WorkshopScreenSurround { RelativeSizeAxes = Axes.Both },
                },
            };
        }

        private static IEnumerable<SkinnableContainer> zonesOf(Drawable screen)
            => screen.ChildrenOfType<SkinnableContainer>().Where(c => RitsuInterfaceZones.Of(c.Lookup) == RitsuInterfaceZone.SongSelect);

        protected override IEnumerable<SkinnableContainer> Targets()
            => AttachedPreview is Drawable screen ? zonesOf(screen) : Enumerable.Empty<SkinnableContainer>();

        protected override void Update()
        {
            base.Update();

            if (AttachedPreview != null)
            {
                if (Session is { ReloadPending: false } session && !Comparing.Value && AttachedPreview is Screens.Select.SongSelect attached
                    && PlacementTarget is { ComponentsLoaded: true } target)
                {
                    if (Kept.draft?.StartingPoint is RitsuComponentVersion start)
                    {
                        attached.Slots[RitsuSongSelectComponents.ACTIVE_MODS].ShownByDefault.Value = start == RitsuComponentVersion.Stable;

                        // Ritsu: the top bar and the Play button start from the draft's starting point too; a set without them keeps the game's choice.
                        foreach (string id in new[] { RitsuSongSelectComponents.TOP_BAR, RitsuSongSelectComponents.PLAY_BUTTON })
                        {
                            if (attached.Slots.TryGetValue(id, out var slot))
                                slot.DefaultVersion.Value = start;
                        }
                    }

                    RitsuSongSelectFrames.AddMissing(target, attached, session);
                }

                return;
            }

            var songSelect = Preview.SongSelect;

            if (!songSelect.IsLoaded || !songSelect.IsCurrentScreen())
                return;

            var found = zonesOf(songSelect).ToArray();
            // Just after a set switch the zones still show the set left behind: a draft read from them would keep its frames.
            if (found.Length == 0 || found.Any(z => !z.ComponentsLoaded || z.InterfaceReloadScheduled))
                return;

            AttachTargets(songSelect);
        }

        /// <summary>
        /// Shows <paramref name="version"/> of a component at that version's place and size, in one undo step. A component without a frame
        /// gets one. The frame is selected.
        /// </summary>
        public override bool SetVersion(string componentID, RitsuComponentVersion version)
        {
            if (Session is not { ReloadPending: false } session || Comparing.Value || PlacementTarget is not { ComponentsLoaded: true } target
                || AttachedPreview is not Screens.Select.SongSelect songSelect
                || !songSelect.Slots.ContainsKey(componentID) || !RitsuSongSelectComponents.VersionsOf(componentID).Contains(version))
                return false;

            var frame = target.Components.OfType<RitsuMainComponent>().FirstOrDefault(f => f.ComponentID.Value == componentID);

            if (frame == null ? !CanPlace(out _) || RitsuSongSelectFrames.StoredFrameIDs(session).Contains(componentID) : session.IsLocked(frame))
                return false;

            BeginChange();

            if (frame == null)
                // A new frame sits where the screen puts its version.
                target.Add(frame = RitsuMainComponent.For(componentID, version));
            else
            {
                frame.Version.Value = version;
                frame.Scale = Vector2.One;
                frame.Rotation = 0;
                frame.ResetToDefaultPlace();
            }

            EndChange();

            SelectedComponents.Clear();
            SelectedComponents.Add(frame);
            return true;
        }

        public override RitsuComponentVersion? StartingPoint => Kept.draft?.StartingPoint ?? Layouts.Store.Sets.Active.PlayMenuStart;

        /// <summary>
        /// Shows every main component in <paramref name="start"/>'s version at that version's place, and records the starting point in the
        /// draft, as one undo step. Saving writes it to the set (Play menu, part 2a).
        /// </summary>
        public override bool SetStartingPoint(RitsuComponentVersion start)
        {
            if (Session is not { ReloadPending: false } session || Comparing.Value || start == StartingPoint
                || PlacementTarget is not { ComponentsLoaded: true })
                return false;

            SaveState();

            var layer = new RitsuInterfaceLayer { Name = RitsuInterfaceVersion.FIRST_LAYER_NAME };
            foreach (string id in RitsuSongSelectComponents.All)
            {
                var versions = RitsuSongSelectComponents.VersionsOf(id);
                if (start == RitsuComponentVersion.Lazer && !versions.Contains(start))
                    continue;

                var version = versions.Contains(start) ? start : versions[0];
                layer.Add(RitsuMainComponent.For(id, version).CreateSerialisedInfo(), false);
            }

            session.Show(new RitsuInterfaceVersion
            {
                ID = session.Draft!.ID,
                Name = session.Draft.Name,
                StartingPoint = start,
                Layers = { layer },
            });

            SelectedComponents.Clear();
            return true;
        }

        // The library lists every version of every component; a click shows that version.
        protected override Drawable? CreateLibrary()
        {
            if (PlacementTarget is not SkinnableContainer target)
                return null;

            var entries = RitsuSongSelectComponents.All
                                                   .SelectMany(id => RitsuSongSelectComponents.VersionsOf(id).Select(v => new MainComponentEntry(id, v)))
                                                   .ToArray();

            var library = new WorkshopComponentLibrary(target, entries);
            library.Picked += entry =>
            {
                if (entry is not MainComponentEntry main)
                    return;

                ShowLibrary.Value = false;
                SetVersion(main.ComponentID, main.Version);
            };
            return library;
        }

        // The library marks the tile of the selected frame's version.
        protected override void UpdateLibrarySelection(Drawable drawable)
        {
            if (drawable is WorkshopComponentLibrary library)
                library.MarkedKey.Value = SelectedComponents.Count == 1 && SelectedComponents[0] is Drawable selected ? WorkshopComponentLibrary.KeyOf(selected, null) : null;
        }

        /// <summary>Leaves the preview's Song Select and gives the draft back to the game; call before removing the editor.</summary>
        public override void Stop()
        {
            // Null if the editor never loaded.
            Photographer?.Stop();
            Preview?.Stop();
            base.Stop();
        }
    }
}
