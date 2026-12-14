// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Game.Graphics;
using osu.Game.Graphics.Backdrops;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Threading;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Input.Bindings;
using osu.Game.Online.API;
using osu.Game.Overlays;
using osu.Game.Overlays.Mods;
using osu.Game.Screens.Menu;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.Footer
{
    public partial class ScreenFooter : OverlayContainer
    {
        public ScreenBackButton BackButton { get; private set; } = null!;

        /// <summary>
        /// Called when logo tracking begins, intended to bring the osu! logo to the frontmost visually.
        /// </summary>
        public Action<bool>? RequestLogoInFront { private get; init; }

        /// <summary>
        /// The back button was pressed.
        /// </summary>
        public Action? BackButtonPressed { private get; init; }

        public bool HasButtons => leftButtonsFlow.Count > 0 || rightButtonsFlow.Count > 0;

        public const int HEIGHT = 50;

        private const int padding = 60;
        private const float delay_per_button = 30;
        private const double transition_duration = 500;

        // Disable masking because it breaks due to the height of this container being less than the displayed content.
        // The height being set as it is is required for transition purposes.
        public override bool UpdateSubTreeMasking() => false;

        private readonly List<OverlayContainer> overlays = new List<OverlayContainer>();

        // torii DARK GLASS: GlassBackdrop en vez de Box plano para el footer.
        private GlassBackdrop background = null!;
        private GridContainer buttonsGrid = null!;
        private FillFlowContainer<ScreenFooterButton> leftButtonsFlow = null!;
        private FillFlowContainer<ShearedButton> rightButtonsFlow = null!;
        private Container overlayContentContainer = null!;
        private Container<ScreenFooterButton> hiddenLeftButtonsContainer = null!;
        private Container<ShearedButton> hiddenRightButtonsContainer = null!;
        private IDisposable? customUiHueBinding;

        // ─── Torii: legacy footer integration hooks ─────────────────────────
        // The legacy (stable-style) footer is owned by ScreenStackFooter (which is
        // full-screen, as the legacy chrome must render inside a scaled container).
        // These let it take over the footer cleanly when a legacy skin is active.

        /// <summary>Whether a footer overlay (mod select etc.) currently owns the footer.</summary>
        public bool HasActiveOverlay => ActiveOverlay != null;

        /// <summary>Fired when an overlay starts/stops owning the footer.</summary>
        public event Action? OverlayStateChanged;

        /// <summary>
        /// Whether the default lazer footer chrome is showing. False while the legacy footer has taken
        /// over — in that case the default footer buttons are faded to alpha 0 and so leave the global
        /// key-binding queue (IsPresent == false), which is why SongSelect drives their hotkeys instead.
        /// </summary>
        public bool DefaultChromeVisible { get; private set; } = true;

        // Ritsu: hidden for the stable footer, this one must let the mouse through to what is drawn behind it.
        protected override bool BlockPositionalInput => DefaultChromeVisible;

        /// <summary>Show/hide the default lazer footer chrome (used when the legacy footer takes over).</summary>
        public void SetDefaultChromeVisible(bool visible)
        {
            DefaultChromeVisible = visible;

            background.FadeTo(visible ? 1 : 0, 120, Easing.OutQuint);
            buttonsGrid.FadeTo(visible ? 1 : 0, 120, Easing.OutQuint);
        }

        /// <summary>Ritsu: shows or hides the lazer Back button, apart from the rest of the footer (Interface Workshop, part 1b).</summary>
        public void SetBackButtonVisible(bool visible) => BackButton.FadeTo(visible ? 1 : 0);

        /// <summary>Ritsu: the footer that owns this one in the game, which lends Song Select its footer components (Interface Workshop, part 1b).</summary>
        public ScreenStackFooter? Owner { get; internal set; }

        /// <summary>Ritsu: the slot the footer's buttons and background are drawn in, given by <see cref="Owner"/>.</summary>
        internal RitsuMainComponentSlot? ChromeSlot { get; init; }

        /// <summary>Ritsu: the slot the Back button is drawn in, given by <see cref="Owner"/>.</summary>
        internal RitsuMainComponentSlot? BackButtonSlot { get; init; }

        /// <summary>Ritsu: the slot the logo is drawn in as the lazer version of the Play button, given by <see cref="Owner"/> (Interface Workshop, part 2b).</summary>
        internal RitsuMainComponentSlot? PlayButtonSlot { get; init; }

        /// <summary>Ritsu: holds <paramref name="content"/> as the lazer version of <paramref name="slot"/>, outlined by <paramref name="outline"/>.</summary>
        private static Drawable slotted(RitsuMainComponentSlot? slot, Drawable content, Drawable outline)
        {
            if (slot == null)
                return content;

            var part = slot.Add(RitsuComponentVersion.Lazer, content, outline);
            part.RelativeSizeAxes = Axes.Both;
            return part;
        }

        /// <summary>Trigger the screen's footer button at the given index (legacy footer forwards to these).</summary>
        public void TriggerFooterButton(int index) => leftButtonsFlow.ElementAtOrDefault(index)?.TriggerClick();

        /// <summary>Ritsu: how the tracked logo is drawn on top of its owner's style, by the Play button's stable version and frame (Interface Workshop, part 2b).</summary>
        internal void StyleLogo(float alpha, Vector2 scale)
        {
            logoTrackingContainer.AlphaMultiplier = alpha;
            logoTrackingContainer.ScaleMultiplier = scale;
        }

        /// <summary>Ritsu: runs the tracked logo's action, as a click on the logo does. The stable Play button uses it (Interface Workshop, part 2b).</summary>
        internal void TriggerTrackedLogo() => logoTrackingContainer.TrackedLogo?.Action?.Invoke();

        /// <summary>Ritsu: the logo as the lazer version of the Play button. It stays present while hidden, so it keeps following its facade.</summary>
        private Drawable playButtonLazer(LogoTrackingContainer logo)
        {
            if (PlayButtonSlot == null)
                return logo;

            var part = PlayButtonSlot.Add(RitsuComponentVersion.Lazer, logo, logo.LogoFacade);
            part.RelativeSizeAxes = Axes.Both;
            part.AlwaysPresent = true;
            return part;
        }

        private LogoTrackingContainer logoTrackingContainer = null!;
        private IDisposable? logoTracking;

        // TODO: This has some weird update logic local in this class, but it only works for overlay containers.
        // This is not what we want. The footer is to be displayed on *screens* with different colour schemes.
        // It needs to update on screen switch.
        //
        // For now it's locked to Blue to match song select (the most prominent usage).
        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        public ScreenFooter(BackReceptor? receptor = null)
        {
            RelativeSizeAxes = Axes.X;
            Height = HEIGHT;
            Anchor = Anchor.BottomLeft;
            Origin = Anchor.BottomLeft;

            if (receptor == null)
                Add(receptor = new BackReceptor());

            receptor.OnBackPressed = () => BackButton.TriggerClick();
        }

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            colourProvider.ChangeColourScheme(CustomUiHueHelper.ResolveHue(config, OverlayColourScheme.Blue.GetHue(), CustomUiHueScope.Menu));

            // Ritsu: the buttons with their background, and the Back button, are each one of Song Select's components (Interface Workshop, part 1b).
            var chrome = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    background = new GlassBackdrop
                    {
                        RelativeSizeAxes = Axes.Both,
                        TintColour = colourProvider.Background5.Opacity(ThemeAware.GlassAlpha(0.75f)) // torii dark glass
                    },
                    buttonsGrid = new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding
                        {
                            Left = OsuGame.SCREEN_EDGE_MARGIN + ScreenBackButton.BUTTON_WIDTH + padding,
                            Right = OsuGame.SCREEN_EDGE_MARGIN,
                        },
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                leftButtonsFlow = new FillFlowContainer<ScreenFooterButton>
                                {
                                    Name = @"Left footer buttons",
                                    Anchor = Anchor.BottomLeft,
                                    Origin = Anchor.BottomLeft,
                                    Y = ScreenFooterButton.CORNER_RADIUS,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(7, 0),
                                    AutoSizeAxes = Axes.Both,
                                },
                                overlayContentContainer = new Container
                                {
                                    Name = @"Overlay-provided content",
                                    RelativeSizeAxes = Axes.Both,
                                    Y = -OsuGame.SCREEN_EDGE_MARGIN,
                                },
                                rightButtonsFlow = new FillFlowContainer<ShearedButton>
                                {
                                    Name = @"Right footer buttons",
                                    Anchor = Anchor.BottomRight,
                                    Origin = Anchor.BottomRight,
                                    Y = -OsuGame.SCREEN_EDGE_MARGIN,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(7, 0),
                                    AutoSizeAxes = Axes.Both,
                                }
                            },
                        }
                    },
                }
            };

            // Ritsu: the logo is built here, so that the Play button's lazer version can hold it (Interface Workshop, part 2b).
            logoTrackingContainer = new LogoTrackingContainer
            {
                RelativeSizeAxes = Axes.Both,
            };

            logoTrackingContainer.Child = logoTrackingContainer.LogoFacade.With(f =>
            {
                f.Anchor = Anchor.BottomRight;
                f.Origin = Anchor.Centre;
                f.Position = new Vector2(-76, -36);
            });

            BackButton = new ScreenBackButton
            {
                Margin = new MarginPadding { Bottom = OsuGame.SCREEN_EDGE_MARGIN, Left = OsuGame.SCREEN_EDGE_MARGIN },
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Action = onBackPressed,
            };

            InternalChildren = new Drawable[]
            {
                slotted(ChromeSlot, chrome, background),
                slotted(BackButtonSlot, BackButton, BackButton),
                hiddenLeftButtonsContainer = new Container<ScreenFooterButton>
                {
                    Name = "Hidden left footer buttons",
                    Margin = new MarginPadding { Left = OsuGame.SCREEN_EDGE_MARGIN + ScreenBackButton.BUTTON_WIDTH + padding },
                    Y = ScreenFooterButton.CORNER_RADIUS,
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    AutoSizeAxes = Axes.Both,
                },
                hiddenRightButtonsContainer = new Container<ShearedButton>
                {
                    Name = "Hidden right footer buttons",
                    Margin = new MarginPadding { Bottom = OsuGame.SCREEN_EDGE_MARGIN, Right = OsuGame.SCREEN_EDGE_MARGIN },
                    Anchor = Anchor.BottomRight,
                    Origin = Anchor.BottomRight,
                    AutoSizeAxes = Axes.Both,
                },
                playButtonLazer(logoTrackingContainer),
            };

            // Base hue: only applied when no overlay is "owning" the footer
            // (when an overlay is active the footer mirrors that overlay's
            // hue via updateColourScheme). Accent hue: pushed through
            // unconditionally so the donator's chosen accent reads through
            // mod buttons, BackButton, etc. even when the chrome is
            // borrowing an overlay's hue.
            customUiHueBinding = CustomUiHueHelper.BindHue(config, OverlayColourScheme.Blue.GetHue(), CustomUiHueScope.Menu, hue =>
            {
                if (ActiveOverlay != null)
                    return;

                if (background == null)
                    colourProvider.ChangeColourScheme(hue);
                else
                    updateColourScheme(hue);
            });

            customUiAccentBinding = bindFooterAccent(config);
        }

        [Resolved(CanBeNull = true)]
        private IAPIProvider? api { get; set; }

        private IDisposable bindFooterAccent(OsuConfigManager config)
        {
            var accentEnabled = config.GetBindable<bool>(OsuSetting.CustomUIAccentEnabled);
            var accentHue = config.GetBindable<float>(OsuSetting.CustomUIAccentHue);
            var hueEnabled = config.GetBindable<bool>(OsuSetting.CustomUIHueEnabled);
            var applyToMenu = config.GetBindable<bool>(OsuSetting.CustomUIHueApplyToMenu);
            var localUser = api?.LocalUser.GetBoundCopy();

            void apply()
            {
                // Same toggles as CustomUiHueHelper.ResolveAccentHue for the Menu scope.
                // The accent is not gated by the store unlock or supporter status.
                bool active = IsFooterAccentActive(hueEnabled.Value, applyToMenu.Value, accentEnabled.Value);

                if (active)
                    colourProvider.ChangeAccentColourScheme((int)accentHue.Value);
                else
                    colourProvider.ResetAccentToBase();
            }

            accentEnabled.BindValueChanged(_ => apply());
            accentHue.BindValueChanged(_ => apply());
            hueEnabled.BindValueChanged(_ => apply());
            applyToMenu.BindValueChanged(_ => apply());
            localUser?.BindValueChanged(_ => apply(), true);

            // If api wasn't available (test scenes etc.), fall back to
            // the original immediate apply so the footer still resolves.
            if (localUser == null)
                apply();

            return new FooterAccentSubscription(() =>
            {
                accentEnabled.UnbindAll();
                accentHue.UnbindAll();
                hueEnabled.UnbindAll();
                applyToMenu.UnbindAll();
                localUser?.UnbindAll();
            });
        }

        internal static bool IsFooterAccentActive(bool hueEnabled, bool applyToMenu, bool accentEnabled)
            => hueEnabled && applyToMenu && accentEnabled;

        private sealed class FooterAccentSubscription : IDisposable
        {
            private Action? unsubscribe;
            public FooterAccentSubscription(Action unsubscribe) { this.unsubscribe = unsubscribe; }
            public void Dispose()
            {
                unsubscribe?.Invoke();
                unsubscribe = null;
            }
        }

        private IDisposable? customUiAccentBinding;

        private ScheduledDelegate? changeLogoDepthDelegate;

        public void StartTrackingLogo(OsuLogo logo, float duration = 0, Easing easing = Easing.None)
        {
            changeLogoDepthDelegate?.Cancel();
            changeLogoDepthDelegate = null;

            logoTracking = logoTrackingContainer.StartTracking(logo, duration, easing);
            RequestLogoInFront?.Invoke(true);
        }

        public void StopTrackingLogo()
        {
            logoTracking?.Dispose();
            logoTracking = null;

            changeLogoDepthDelegate = Scheduler.AddDelayed(() => RequestLogoInFront?.Invoke(false), transition_duration);
        }

        protected override void PopIn()
        {
            leftButtonsFlow.FadeIn(transition_duration / 4, Easing.OutQuint);

            this.MoveToY(0, transition_duration, Easing.OutQuint)
                .FadeIn();
        }

        protected override void PopOut()
        {
            // Really we shouldn't need to do this, but some buttons protrude vertically more than expected
            // (see FooterButtonMods).
            leftButtonsFlow.FadeOut(transition_duration, Easing.OutQuint);

            this.MoveToY(ScreenFooterButton.HEIGHT, transition_duration, Easing.OutQuint)
                .Then()
                .FadeOut();
        }

        public void SetButtons(IReadOnlyList<ScreenFooterButton> leftButtons, IReadOnlyList<ShearedButton> rightButtons, Direction direction)
        {
            overlays.Clear();

            this.HidePopover();
            clearActiveOverlayContainer();

            var oldLeftButtons = leftButtonsFlow.ToArray();

            for (int i = 0; i < oldLeftButtons.Length; i++)
            {
                var oldButton = oldLeftButtons[i];
                oldButton.State.Value = Visibility.Hidden;

                leftButtonsFlow.Remove(oldButton, false);
                hiddenLeftButtonsContainer.Add(oldButton);

                if (direction == Direction.Horizontal)
                    makeButtonDisappearToRight(oldButton, i, oldLeftButtons.Length, true);
                else
                    makeButtonDisappearToBottom(oldButton, i, oldLeftButtons.Length, true);
            }

            for (int i = 0; i < leftButtons.Count; i++)
            {
                var newButton = leftButtons[i];

                if (newButton.Overlay != null)
                {
                    newButton.Action = () => showOverlay(newButton.Overlay);
                    overlays.Add(newButton.Overlay);
                }

                Debug.Assert(!newButton.IsLoaded);
                leftButtonsFlow.Add(newButton);

                int index = i;

                // ensure transforms are added after LoadComplete to not be aborted by the FinishTransforms call.
                newButton.OnLoadComplete += _ =>
                {
                    if (direction == Direction.Horizontal)
                        makeButtonAppearFromLeft(newButton, index, leftButtons.Count, 240);
                    else
                        makeButtonAppearFromBottom(newButton, index);
                };
            }

            var oldRightButtons = rightButtonsFlow.ToArray();

            for (int i = 0; i < oldRightButtons.Length; i++)
            {
                var oldButton = oldRightButtons[i];

                rightButtonsFlow.Remove(oldButton, false);
                hiddenRightButtonsContainer.Add(oldButton);

                if (direction == Direction.Horizontal)
                    makeButtonDisappearToRight(oldButton, i, oldRightButtons.Length, true);
                else
                    makeButtonDisappearToBottom(oldButton, i, oldRightButtons.Length, true);
            }

            for (int i = 0; i < rightButtons.Count; i++)
            {
                var newButton = rightButtons[i];

                Debug.Assert(!newButton.IsLoaded);
                rightButtonsFlow.Add(newButton);

                int index = i;

                // ensure transforms are added after LoadComplete to not be aborted by the FinishTransforms call.
                newButton.OnLoadComplete += _ =>
                {
                    if (direction == Direction.Horizontal)
                        makeButtonAppearFromLeft(newButton, index, leftButtons.Count, 240);
                    else
                        makeButtonAppearFromBottom(newButton, index);
                };
            }
        }

        public ShearedOverlayContainer? ActiveOverlay { get; private set; }

        private VisibilityContainer? activeOverlayContent;

        private readonly List<ScreenFooterButton> temporarilyHiddenLeftButtons = new List<ScreenFooterButton>();

        public IDisposable RegisterActiveOverlayContainer(ShearedOverlayContainer overlay, out VisibilityContainer? overlayContent)
        {
            if (ActiveOverlay != null)
            {
                throw new InvalidOperationException(@"Cannot set overlay content while one is already present. " +
                                                    $@"The previous overlay ({ActiveOverlay.GetType().Name}) should be hidden first.");
            }

            ActiveOverlay = overlay;
            OverlayStateChanged?.Invoke();

            Debug.Assert(temporarilyHiddenLeftButtons.Count == 0);

            var targetButton = leftButtonsFlow.SingleOrDefault(b => b.Overlay == overlay);

            temporarilyHiddenLeftButtons.AddRange(targetButton != null
                ? leftButtonsFlow.SkipWhile(b => b != targetButton).Skip(1)
                : leftButtonsFlow);

            for (int i = temporarilyHiddenLeftButtons.Count - 1; i >= 0; i--)
            {
                var button = temporarilyHiddenLeftButtons[i];
                button.State.Value = Visibility.Hidden;
                leftButtonsFlow.Remove(button, false);
                hiddenLeftButtonsContainer.Add(button);

                makeButtonDisappearToBottom(button, 0, 0, false);
            }

            for (int i = rightButtonsFlow.Count - 1; i >= 0; i--)
            {
                var button = rightButtonsFlow[i];
                makeButtonDisappearToBottom(button, 0, 0, false);
            }

            updateColourScheme(overlay.ColourProvider.Hue);

            overlayContent = overlay.CreateFooterContent();
            activeOverlayContent = overlayContent;
            var content = overlayContent;

            if (content != null)
                overlayContentContainer.Child = content;

            if (temporarilyHiddenLeftButtons.Count > 0)
                this.Delay(60).Schedule(() => content?.Show());
            else
                content?.Show();

            return new InvokeOnDisposal(clearActiveOverlayContainer);
        }

        private void clearActiveOverlayContainer()
        {
            if (ActiveOverlay == null)
                return;

            Debug.Assert(activeOverlayContent != null);

            activeOverlayContent.Hide();
            activeOverlayContent.Expire();

            double timeUntilRun = activeOverlayContent.LatestTransformEndTime - Time.Current;

            for (int i = 0; i < temporarilyHiddenLeftButtons.Count; i++)
            {
                var button = temporarilyHiddenLeftButtons[i];
                button.State.Value = Visibility.Visible;
                hiddenLeftButtonsContainer.Remove(button, false);

                // temporarily bypass autosize on the X axis to prevent the buttons taking space
                // immediately upon being moved back to the flow.
                // this prevents the overlay content jumping to the right during its fade-out.
                button.BypassAutoSizeAxes = Axes.X;
                leftButtonsFlow.Add(button);

                makeButtonAppearFromBottom(button, 0);
            }

            temporarilyHiddenLeftButtons.Clear();

            for (int i = rightButtonsFlow.Count - 1; i >= 0; i--)
            {
                var button = rightButtonsFlow[i];
                makeButtonAppearFromBottom(button, 0);
            }

            updateColourScheme(OverlayColourScheme.Aquamarine.GetHue());

            Scheduler.AddDelayed(() =>
            {
                // overlay content is done displaying, re-enable autosize on all active buttons
                foreach (var button in leftButtonsFlow)
                    button.BypassAutoSizeAxes = Axes.None;
            }, timeUntilRun);

            activeOverlayContent = null;
            ActiveOverlay = null;
            OverlayStateChanged?.Invoke();
        }

        private void updateColourScheme(int hue)
        {
            colourProvider.ChangeColourScheme(hue);

            background.TintColour = colourProvider.Background5.Opacity(ThemeAware.GlassAlpha(0.75f)); // torii dark glass (TintColour: FadeColour tintaria el blur)

            foreach (var button in leftButtonsFlow)
                button.UpdateDisplay();
        }

        private void makeButtonAppearFromLeft(IScreenFooterButton button, int index, int count, float startDelay)
            => button.AppearFromLeft(startDelay + (count - index) * delay_per_button);

        private void makeButtonAppearFromBottom(IScreenFooterButton button, int index)
            => button.AppearFromBottom(index * delay_per_button);

        private void makeButtonDisappearToRight(IScreenFooterButton button, int index, int count, bool expire)
            => button.DisappearToRight((count - index) * delay_per_button, expire);

        private void makeButtonDisappearToBottom(IScreenFooterButton button, int index, int count, bool expire)
            => button.DisappearToBottom((count - index) * delay_per_button, expire);

        private void showOverlay(OverlayContainer overlay)
        {
            this.HidePopover();

            foreach (var o in overlays.Where(o => o != overlay))
                o.Hide();

            overlay.ToggleVisibility();
        }

        private void onBackPressed()
        {
            if (ActiveOverlay != null)
            {
                if (ActiveOverlay.OnBackButton())
                    return;

                ActiveOverlay.Hide();
                return;
            }

            BackButtonPressed?.Invoke();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                customUiHueBinding?.Dispose();
                customUiHueBinding = null;
                customUiAccentBinding?.Dispose();
                customUiAccentBinding = null;
            }

            base.Dispose(isDisposing);
        }

        public partial class BackReceptor : Drawable, IKeyBindingHandler<GlobalAction>
        {
            public Action? OnBackPressed;

            public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
            {
                if (e.Repeat)
                    return false;

                switch (e.Action)
                {
                    case GlobalAction.Back:
                        OnBackPressed?.Invoke();
                        return true;
                }

                return false;
            }

            public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
            {
            }
        }
    }
}
