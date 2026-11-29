// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Graphics.Sprites;
using osu.Game.Overlays.Dialog;

namespace osu.Game.Collections
{
    /// <summary>
    /// Asks what happens to a folder's content when it is deleted: move its subfolders and difficulties up to the parent,
    /// or delete the whole branch. Difficulties always stay in the collection.
    /// </summary>
    internal partial class RitsuDeleteFolderDialog : PopupDialog
    {
        public RitsuDeleteFolderDialog(string name, bool parentIsCollection, Action<bool> delete)
        {
            HeaderText = $"Delete \"{name}\"";
            BodyText = parentIsCollection
                ? "Its difficulties stay in the collection. Its subfolders can move up to the top of the collection."
                : "Its difficulties stay in the collection. Its subfolders and difficulties can move up to the parent folder.";
            Icon = FontAwesome.Solid.Trash;

            Buttons = new PopupDialogButton[]
            {
                new PopupDialogOkButton
                {
                    Text = parentIsCollection ? "Delete, keep subfolders" : "Delete, move content to the parent folder",
                    Action = () => delete(true),
                },
                new PopupDialogDangerousButton
                {
                    Text = "Delete with all its subfolders",
                    Action = () => delete(false),
                },
                new PopupDialogCancelButton { Text = "Cancel" },
            };
        }
    }
}
