// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Platform;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>
    /// Ritsu: one screen's interface, read from and saved into the interface sets (part 2a). The screen's active version is the active set's
    /// entry for it; saving a version saves it into a set. Nothing is written into a skin.
    /// </summary>
    public class RitsuInterfaceStore
    {
        /// <summary>The sets this screen's interface belongs to, shared by every screen.</summary>
        public RitsuInterfaceSetStore Sets { get; }

        /// <summary>The screen these versions lay out.</summary>
        public RitsuInterfaceScreen Screen { get; }

        /// <summary>Raised after a save, a deletion or a change of the active set.</summary>
        public event Action? Changed
        {
            add => Sets.Changed += value;
            remove => Sets.Changed -= value;
        }

        public RitsuInterfaceStore(RitsuInterfaceSetStore sets, RitsuInterfaceScreen screen = RitsuInterfaceScreen.Gameplay)
        {
            Sets = sets;
            Screen = screen;
        }

        /// <summary>A view over its own sets in <paramref name="gameStorage"/> (tests).</summary>
        public RitsuInterfaceStore(Storage gameStorage, RitsuInterfaceScreen screen = RitsuInterfaceScreen.Gameplay)
            : this(new RitsuInterfaceSetStore(gameStorage), screen)
        {
        }

        /// <summary>Set files that could not be read. They are left on disk as they are.</summary>
        public IReadOnlyList<string> FailedFiles => Sets.FailedFiles;

        /// <summary>This screen's interface in each player set that has one, in the sets' order. Its ID and name are the set's.</summary>
        public IReadOnlyList<RitsuInterfaceVersion> Versions => Sets.Sets.Where(s => !s.IsBuiltIn).Select(s => s.EntryFor(Screen)).OfType<RitsuInterfaceVersion>().ToList();

        /// <summary>The active set's ID.</summary>
        public string ActiveID
        {
            get => Sets.ActiveID;
            set => Sets.ActiveID = value;
        }

        /// <summary>The active set's interface for this screen, or none (the screen's default). Its ID and name are the set's.</summary>
        public RitsuInterfaceVersion? Active => Sets.Active.EntryFor(Screen);

        /// <summary>
        /// Saves <paramref name="version"/> as this screen's interface in the set it belongs to, or in the active set for a new version. A built-in
        /// set is copied first. The version takes the ID of the set it was saved into, which is returned; the active set does not change.
        /// </summary>
        public string Save(RitsuInterfaceVersion version)
        {
            string target = Sets.Get(version.ID) != null ? version.ID : Sets.ActiveID;
            string id = Sets.Edit(target, s => s.SetEntry(Screen, version));

            version.ID = id;
            return id;
        }

        /// <summary>Deletes a player's set (never a built-in one).</summary>
        public void Delete(string id) => Sets.Delete(id);
    }
}
