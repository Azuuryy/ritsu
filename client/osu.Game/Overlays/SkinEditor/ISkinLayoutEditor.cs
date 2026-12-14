// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Bindables;
using osu.Game.Skinning;

namespace osu.Game.Overlays.SkinEditor
{
    /// <summary>
    /// Ritsu: what the layout tools (blueprints, selection, rotation and scale) need from whoever hosts them, so they work in the
    /// skin editor's window and in the Skin Workshop's Gameplay category alike (Skin Workshop interfaces, part 1).
    /// </summary>
    public interface ISkinLayoutEditor
    {
        BindableList<ISerialisableDrawable> SelectedComponents { get; }

        /// <summary>The interface version being edited, when the tools work on gameplay zones.</summary>
        RitsuInterfaceEditSession? InterfaceSession { get; }

        void DeleteItems(ISerialisableDrawable[] items);

        void BringSelectionToFront();

        void SendSelectionToBack();
    }
}
