// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game.Configuration;
using osu.Game.Graphics.Backdrops;

namespace osu.Game.Graphics.Backgrounds
{
    /// <summary>
    /// Ritsu: the panel behind a pop-up or another overlay, drawn in the current <see cref="RitsuInterfaceStyle"/> and
    /// switched live when that setting changes. It fills its parent and masks itself, so set <see cref="CornerRadius"/>
    /// to the parent's radius; the frosted glass border then follows the corners.
    /// </summary>
    public partial class RitsuPanelBackdrop : Container
    {
        // Tall enough to show above a pop-up's full width buttons.
        private const float calm_wave_height = 320;

        private readonly Bindable<RitsuInterfaceStyle> style = new Bindable<RitsuInterfaceStyle>();

        [Resolved(CanBeNull = true)]
        private IBackdropProvider? backdropProvider { get; set; }

        private OsuConfigManager config = null!;
        private TextureStore textures = null!;

        /// <summary>The style currently drawn, or <c>null</c> before the backdrop has loaded.</summary>
        public RitsuInterfaceStyle? CurrentStyle { get; private set; }

        public RitsuPanelBackdrop()
        {
            RelativeSizeAxes = Axes.Both;
            Masking = true;
        }

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config, TextureStore textures)
        {
            this.config = config;
            this.textures = textures;

            style.BindTo(config.GetBindable<RitsuInterfaceStyle>(OsuSetting.RitsuInterfaceStyle));
            style.BindValueChanged(e => rebuild(e.NewValue), true);
        }

        protected override void Dispose(bool isDisposing)
        {
            style.UnbindAll();
            base.Dispose(isDisposing);
        }

        private void rebuild(RitsuInterfaceStyle newStyle)
        {
            ClearInternal();
            CurrentStyle = newStyle;
            BorderThickness = 0;

            switch (newStyle)
            {
                case RitsuInterfaceStyle.Calm:
                    buildCalm();
                    break;

                case RitsuInterfaceStyle.Glass:
                    buildGlass();
                    break;

                default:
                    buildBackground();
                    break;
            }
        }

        private void buildBackground()
        {
            var backgroundStyle = config.Get<RitsuBackgroundStyle>(OsuSetting.RitsuBackgroundStyle);

            // Rotation shows a different style on each screen; the panel always uses the painted clouds.
            if (backgroundStyle == RitsuBackgroundStyle.Rotation)
                backgroundStyle = RitsuBackgroundStyle.PaintedClouds;

            bool animate = config.Get<bool>(OsuSetting.RitsuBackgroundAnimation);

            AddInternal(new RitsuBackground(backgroundStyle, animate) { RelativeSizeAxes = Axes.Both });
            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = ColourInfo.GradientVertical(
                    Color4Extensions.FromHex(@"161934").Opacity(0.6f),
                    Color4Extensions.FromHex(@"161934").Opacity(0.9f)),
            });
        }

        private void buildCalm()
        {
            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = Color4Extensions.FromHex(@"191822"),
            });
            AddInternal(new Sprite
            {
                Anchor = Anchor.BottomCentre,
                Origin = Anchor.BottomCentre,
                RelativeSizeAxes = Axes.X,
                Height = calm_wave_height,
                FillMode = FillMode.Stretch,
                Texture = textures.Get(@"Ritsu/calm-waves"),
            });
        }

        private void buildGlass()
        {
            // Without the scene capture (style chosen since startup, or potato mode) nothing is blurred,
            // so the panel is made nearly opaque to stay readable.
            AddInternal(new GlassBackdrop
            {
                RelativeSizeAxes = Axes.Both,
                BlurInEveryTheme = true,
                TintColour = Color4Extensions.FromHex(@"1c192d").Opacity(backdropProvider?.Available == true ? 0.55f : 0.92f),
            });

            BorderThickness = 2;
            BorderColour = Color4Extensions.FromHex(@"b9b8fb").Opacity(0.6f);
        }
    }
}
