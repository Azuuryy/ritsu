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
        {
            HeaderText = "Save your retouches?";
            BodyText = $"The retouches of \"{skinName}\" have unsaved changes.";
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
