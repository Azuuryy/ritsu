// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Graphics.Sprites;
using osu.Game.Overlays.Dialog;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Asked before the workshop leaves a skin with unsaved retouches (pattern: the editor's PromptForSaveDialog).
    /// </summary>
    public partial class WorkshopUnsavedChangesDialog : PopupDialog
    {
        public WorkshopUnsavedChangesDialog(string skinName, Action save, Action discard, Action cancel)
            : this("Save your retouches?", $"The retouches of \"{skinName}\" have unsaved changes.", save, discard, cancel)
        {
        }

        /// <summary>Ritsu: asked before the Gameplay tab leaves an interface version with unsaved changes.</summary>
        public static WorkshopUnsavedChangesDialog ForInterface(string versionName, Action save, Action discard, Action cancel)
            => new WorkshopUnsavedChangesDialog("Save your interface?", $"The interface \"{versionName}\" has unsaved changes.", save, discard, cancel);

        /// <summary>Ritsu: asked when both the retouches and the interface have unsaved changes; Save and Discard act on both.</summary>
        public static WorkshopUnsavedChangesDialog ForBoth(string skinName, string versionName, Action save, Action discard, Action cancel)
            => new WorkshopUnsavedChangesDialog("Save your changes?", $"The retouches of \"{skinName}\" and the interface \"{versionName}\" have unsaved changes.", save, discard, cancel);

        private WorkshopUnsavedChangesDialog(string header, string body, Action save, Action discard, Action cancel)
        {
            HeaderText = header;
            BodyText = body;
            Icon = FontAwesome.Regular.Save;

            Buttons = new PopupDialogButton[]
            {
                new PopupDialogOkButton
                {
                    Text = "Save",
                    Action = save,
                },
                new PopupDialogDangerousButton
                {
                    Text = "Discard changes",
                    Action = discard,
                },
                new PopupDialogCancelButton
                {
                    Text = "Cancel",
                    Action = cancel,
                },
            };
        }
    }
}
