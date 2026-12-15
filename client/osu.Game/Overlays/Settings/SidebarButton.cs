// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Input.Events;
using osu.Game.Configuration;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.UserInterface;

namespace osu.Game.Overlays.Settings
{
    public abstract partial class SidebarButton : OsuButton
    {
        protected const double FADE_DURATION = 500;

        [Resolved]
        protected OverlayColourProvider ColourProvider { get; private set; } = null!;

        // Ritsu: the button is translucent when the interface style backdrop is drawn behind it.
        [Resolved(CanBeNull = true)]
        private OsuConfigManager? config { get; set; }

        protected SidebarButton(HoverSampleSet? hoverSounds = HoverSampleSet.ButtonSidebar)
            : base(hoverSounds)
        {
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            updateTheme();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            ColourProvider.ColoursChanged += updateTheme;
            UpdateState();
            FinishTransforms(true);
        }

        protected override bool OnHover(HoverEvent e)
        {
            UpdateState();
            return false;
        }

        protected override void OnHoverLost(HoverLostEvent e) => UpdateState();

        protected virtual void UpdateState()
        {
            float targetAlpha = IsHovered ? 0.1f : 0;

            if (IsLoaded)
                Hover.FadeTo(targetAlpha, FADE_DURATION, Easing.OutQuint);
            else
                Hover.Alpha = targetAlpha;
        }

        private void updateTheme()
        {
            BackgroundColour = RitsuPanelBackdrop.OverBackdrop(ColourProvider.Background5, config != null);
            Hover.Colour = ColourProvider.Light4;

            if (IsLoaded)
                UpdateState();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && ColourProvider != null)
                ColourProvider.ColoursChanged -= updateTheme;

            base.Dispose(isDisposing);
        }
    }
}
