// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using osu.Framework.Graphics;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>Ritsu: a workshop preview the library's component pictures are taken from.</summary>
    internal interface IWorkshopPictureSource
    {
        /// <summary>Every component version which should have a picture.</summary>
        IEnumerable<(string id, RitsuComponentVersion version)> WantedPictures { get; }

        /// <summary>The slot of a component, or null while the preview is not ready or lacks it.</summary>
        RitsuMainComponentSlot? PictureSlot(string id);

        /// <summary>What is photographed for a component's version.</summary>
        Drawable? PictureSubject(RitsuMainComponentSlot slot, RitsuComponentVersion version);

        /// <summary>Gives a component something to show in the preview while it is photographed; disposing takes it back.</summary>
        IDisposable? ShowPictureSample(string id);
    }
}
