// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: the centre of the Interface Workshop's Song Select category (part 1a). A real Song Select runs in the preview and the skin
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

        public WorkshopSongSelectEditor(RitsuInterfaceVersion? draft = null, bool edited = false)
            : base(draft, edited)
        {
        }

        protected override Drawable CreatePreview() => new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both,
            // Laid out with a 16:9 screen's shape, as most players see it.
            FillMode = FillMode.Fit,
            FillAspectRatio = 16f / 9,
            Child = Preview = new WorkshopSongSelectPreview(),
        };

        private static IEnumerable<SkinnableContainer> zonesOf(Drawable screen)
            => screen.ChildrenOfType<SkinnableContainer>().Where(c => RitsuInterfaceZones.Of(c.Lookup) == RitsuInterfaceZone.SongSelect);

        protected override IEnumerable<SkinnableContainer> Targets()
            => AttachedPreview is Drawable screen ? zonesOf(screen) : Enumerable.Empty<SkinnableContainer>();

        protected override void Update()
        {
            base.Update();

            if (AttachedPreview != null)
            {
                addMissingFrames();
                return;
            }

            var songSelect = Preview.SongSelect;

            if (!songSelect.IsLoaded || !songSelect.IsCurrentScreen())
                return;

            var found = zonesOf(songSelect).ToArray();
            if (found.Length == 0 || found.Any(z => !z.ComponentsLoaded))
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

            if (frame == null ? !CanPlace(out _) || storedFrameIDs().Contains(componentID) : session.IsLocked(frame))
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

        // Each component the screen shows gets a frame where the screen puts it, so it can be selected and moved; the version keeps it once saved.
        private void addMissingFrames()
        {
            if (Session is not { ReloadPending: false } || Comparing.Value || AttachedPreview is not Screens.Select.SongSelect songSelect
                || PlacementTarget is not SkinnableContainer target || !target.ComponentsLoaded)
                return;

            var framed = target.Components.OfType<RitsuMainComponent>().Select(f => f.ComponentID.Value).ToHashSet();

            var missing = songSelect.Slots.Where(kv => kv.Value.ShownByDefault.Value && kv.Value.Driver is not RitsuHiddenMainComponent
                                                      && !framed.Contains(kv.Key)).ToArray();
            if (missing.Length == 0)
                return;

            framed.UnionWith(storedFrameIDs());

            foreach (var (id, slot) in missing)
            {
                if (!framed.Contains(id))
                    target.Add(RitsuMainComponent.For(id, slot.Version.Value));
            }
        }

        private IEnumerable<string> storedFrameIDs()
            => Session?.Draft?.Layers.SelectMany(l => l.Readable()).Where(e => !e.followsPlayfield)
                      .Select(e => RitsuMainComponent.StoredComponentID(e.info)).OfType<string>() ?? Enumerable.Empty<string>();

        /// <summary>Leaves the preview's Song Select and gives the draft back to the game; call before removing the editor.</summary>
        public override void Stop()
        {
            // Null if the editor never loaded.
            Preview?.Stop();
            base.Stop();
        }
    }
}
