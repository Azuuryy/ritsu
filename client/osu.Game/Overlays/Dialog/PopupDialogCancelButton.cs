// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.UserInterface;

namespace osu.Game.Overlays.Dialog
{
    public partial class PopupDialogCancelButton : PopupDialogButton
    {
        private Bindable<RitsuInterfaceStyle> interfaceStyle = null!;

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            interfaceStyle = RitsuInterfacePalette.Track(config, palette =>
            {
                ButtonColour = palette.SecondaryButton;
                TextColour = palette.SecondaryButtonText;
            });
        }

        protected override void Dispose(bool isDisposing)
        {
            interfaceStyle?.UnbindAll();
            base.Dispose(isDisposing);
        }

        public PopupDialogCancelButton()
            : base(HoverSampleSet.DialogCancel)
        {
        }
    }
}
