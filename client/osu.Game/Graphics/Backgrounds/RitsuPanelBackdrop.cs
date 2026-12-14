// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics.Backdrops;
using osu.Game.Skinning;
using osuTK.Graphics;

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

        // A menu or popover is smaller, so its calm waves are a strip of this height at the bottom.
        private const float compact_calm_wave_height = 80;

        // A tall side panel (settings, notifications, playlist) shows a strip of calm waves at the bottom.
        private const float panel_calm_wave_height = 220;

        /// <summary>
        /// The alpha of the opaque fills that sit over a side panel's backdrop, so that the style shows through them while their text stays readable.
        /// </summary>
        public const float PANEL_FILL_ALPHA = 0.6f;

        private readonly Bindable<RitsuInterfaceStyle> style = new Bindable<RitsuInterfaceStyle>();

        private readonly bool compact;
        private readonly bool panel;
        private readonly bool deferred;
        private bool activated;

        [Resolved(CanBeNull = true)]
        private IBackdropProvider? backdropProvider { get; set; }

        private OsuConfigManager config = null!;
        private TextureStore textures = null!;

        private readonly Bindable<RitsuBackgroundStyle> fixedBackground = new Bindable<RitsuBackgroundStyle>();
        private readonly Bindable<RitsuBackgroundStyle> menuStyle = new Bindable<RitsuBackgroundStyle>();
        private readonly Bindable<BackgroundSource> source = new Bindable<BackgroundSource>();
        private readonly Bindable<RitsuBackgroundStyle> rotationStyle = new Bindable<RitsuBackgroundStyle>(RitsuBackgroundStyle.PaintedClouds);
        private readonly Bindable<string> menuTexture = new Bindable<string>(@"Menu/menu-background-1");
        private readonly IBindable<Skin> skin = new Bindable<Skin>();

        [Resolved(CanBeNull = true)]
        private IBindable<WorkingBeatmap>? globalBeatmap { get; set; }

        private IBindable<WorkingBeatmap>? beatmap;

        // What the Ritsu background style draws: a style, a beatmap, a skin or a bundled picture.
        private object? drawnBackground;

        /// <summary>The style currently drawn, or <c>null</c> before the backdrop has loaded.</summary>
        public RitsuInterfaceStyle? CurrentStyle { get; private set; }

        /// <param name="compact">
        /// For a small surface such as a menu or a popover. It is drawn behind the items of its owner, its background is darker
        /// and not animated, and nothing is drawn until <see cref="Activate"/> is called.
        /// </param>
        /// <param name="panel">
        /// For a tall side panel with long lists of text (settings, notifications, playlist). Its background is animated when the
        /// animation setting is on, its calm waves are taller, its glass has no border, and nothing is drawn until <see cref="Activate"/> is called.
        /// It is drawn behind the content of its owner, which must be its sibling or a child of it.
        /// </param>
        public RitsuPanelBackdrop(bool compact = false, bool panel = false)
        {
            this.compact = compact;
            this.panel = panel;
            deferred = compact || panel;

            RelativeSizeAxes = Axes.Both;
            Masking = true;

            // A higher depth is drawn behind, so the items of a menu, popover or side panel stay above the backdrop.
            if (deferred)
                Depth = 1;
        }

        /// <summary>
        /// Ritsu: the colour of a fill that sits over a side panel's backdrop: translucent when <paramref name="overBackdrop"/> is true,
        /// so that the interface style shows through it.
        /// </summary>
        public static Color4 OverBackdrop(Color4 colour, bool overBackdrop) => overBackdrop ? colour.Opacity(PANEL_FILL_ALPHA) : colour;

        /// <summary>
        /// Ritsu: draws a compact panel or a side panel for the first time, when its owner is opened. Calling this again does nothing.
        /// Later changes of the interface style are drawn live.
        /// </summary>
        public void Activate()
        {
            if (!deferred || activated)
                return;

            activated = true;

            // The configuration is set by load. IsLoaded is not used: it is set after load, so a panel can load after this call.
            if (config != null)
                rebuild(style.Value);
        }

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config, TextureStore textures, RitsuMenuBackground? menu, SkinManager? skins)
        {
            this.config = config;
            this.textures = textures;

            config.BindWith(OsuSetting.RitsuInterfaceBackground, fixedBackground);
            config.BindWith(OsuSetting.RitsuBackgroundStyle, menuStyle);
            config.BindWith(OsuSetting.MenuBackgroundSource, source);

            if (menu != null)
            {
                rotationStyle.BindTo(menu.RotationStyle);
                menuTexture.BindTo(menu.Texture);
            }

            if (skins != null)
                skin.BindTo(skins.CurrentSkin);

            beatmap = globalBeatmap?.GetBoundCopy();

            style.BindTo(config.GetBindable<RitsuInterfaceStyle>(OsuSetting.RitsuInterfaceStyle));
            style.BindValueChanged(e =>
            {
                // A compact or side panel stays empty until it is activated.
                if (!deferred || activated)
                    rebuild(e.NewValue);
            }, true);

            fixedBackground.BindValueChanged(_ => followBackground());
            menuStyle.BindValueChanged(_ => followBackground());
            source.BindValueChanged(_ => followBackground());
            rotationStyle.BindValueChanged(_ => followBackground());
            menuTexture.BindValueChanged(_ => followBackground());
            skin.BindValueChanged(_ => followBackground());
            beatmap?.BindValueChanged(_ => followBackground());
        }

        // A hidden panel runs no schedule, so it catches up when it shows.
        private void followBackground() => Scheduler.AddOnce(() =>
        {
            if (CurrentStyle == RitsuInterfaceStyle.Background && !EqualityComparer<object?>.Default.Equals(wantedBackground(), drawnBackground))
                rebuild(RitsuInterfaceStyle.Background);
        });

        /// <summary>The fixed style, or what the menu shows.</summary>
        private object wantedBackground()
        {
            if (fixedBackground.Value != RitsuBackgroundStyle.Rotation)
                return fixedBackground.Value;

            switch (source.Value)
            {
                case BackgroundSource.Beatmap:
                case BackgroundSource.BeatmapWithStoryboard:
                    if (beatmap != null)
                        return beatmap.Value;

                    break;

                case BackgroundSource.Skin:
                    // The default skins have no menu background of their own: the menu shows a bundled picture.
                    if (skin.Value is null or TrianglesSkin or ArgonSkin or DefaultLegacySkin)
                        return menuTexture.Value;

                    return skin.Value;
            }

            return menuStyle.Value == RitsuBackgroundStyle.Rotation ? rotationStyle.Value : menuStyle.Value;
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

            // A compact panel is clipped by its owner. Masking again here would hide the owner's border, so only the
            // frosted glass, which draws its own border, masks itself.
            Masking = !compact || newStyle == RitsuInterfaceStyle.Glass;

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
            // A compact panel is never animated: it is a background behind small, frequently read rows.
            bool animate = !compact && config.Get<bool>(OsuSetting.RitsuBackgroundAnimation);

            object wanted = wantedBackground();
            drawnBackground = wanted;

            if (wanted is RitsuBackgroundStyle ritsuStyle)
                AddInternal(new RitsuBackground(ritsuStyle, animate) { RelativeSizeAxes = Axes.Both });
            else
            {
                // A picture fills the panel and overflows it, so it is clipped here; it loads off the update thread.
                AddInternal(new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    Child = new DelayedLoadWrapper(() => pictureOf(wanted), timeBeforeLoad: 0) { RelativeSizeAxes = Axes.Both },
                });
            }

            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                // A picture can be bright all over, so it is darkened more than a Ritsu style.
                Colour = backgroundGradient(wanted is RitsuBackgroundStyle ? 0 : 0.1f),
            });
        }

        private static Background pictureOf(object wanted)
        {
            switch (wanted)
            {
                case WorkingBeatmap working:
                    return new BeatmapBackground(working);

                case Skin current:
                    return new SkinBackground(current, @"Menu/menu-background-1");

                default:
                    return new Background((string)wanted);
            }
        }

        private ColourInfo backgroundGradient(float darker)
        {
            // A compact panel uses a stronger gradient so that its rows stay readable over the background.
            // A side panel uses its own gradient.
            float top = compact ? 0.75f : panel ? 0.78f : 0.6f;
            float bottom = compact ? 0.92f : 0.9f;

            return ColourInfo.GradientVertical(
                Color4Extensions.FromHex(@"161934").Opacity(top + darker),
                Color4Extensions.FromHex(@"161934").Opacity(Math.Min(1, bottom + darker)));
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
                Height = compact ? compact_calm_wave_height : panel ? panel_calm_wave_height : calm_wave_height,
                // A side panel is wider than its waves, so they fill it without being stretched.
                FillMode = panel ? FillMode.Fill : FillMode.Stretch,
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

            // A side panel has no frame: the panel it replaces had none.
            if (panel)
                return;

            BorderThickness = 2;
            BorderColour = Color4Extensions.FromHex(@"b9b8fb").Opacity(0.6f);
        }
    }
}
