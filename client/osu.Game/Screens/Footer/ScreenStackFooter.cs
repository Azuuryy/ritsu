// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Diagnostics;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterface;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Select;
using osuTK;

namespace osu.Game.Screens.Footer
{
    public partial class ScreenStackFooter : CompositeDrawable
    {
        /// <summary>
        /// Called when logo tracking begins, intended to bring the osu! logo to the frontmost visually.
        /// </summary>
        public Action<bool>? RequestLogoInFront { private get; init; }

        /// <summary>
        /// The back button was pressed.
        /// </summary>
        public Action? BackButtonPressed { private get; init; }

        /// <summary>
        /// The (legacy) back button.
        /// </summary>
        public readonly BackButton BackButton;

        /// <summary>
        /// The footer.
        /// </summary>
        public readonly ScreenFooter Footer;

        /// <summary>
        /// Describes the footer content to be displayed, as requested by the current <see cref="IOsuScreen"/>.
        /// </summary>
        private readonly IBindable<ScreenFooterContent> footerContent = new Bindable<ScreenFooterContent>(ScreenFooterContent.None);

        private readonly ScreenStackTracker screenTracker;

        /// <summary>
        /// Ritsu: the footer's buttons with their background, as one of Song Select's components (Interface Workshop, part 1b). Lent to Song
        /// Select only while it leads and no overlay holds the footer; this footer decides which version shows.
        /// </summary>
        public readonly RitsuMainComponentSlot FooterSlot = new RitsuMainComponentSlot(RitsuSongSelectComponents.FOOTER) { ManagesVisibility = false };

        /// <summary>Ritsu: the Back button, as one of Song Select's components, lent like <see cref="FooterSlot"/>.</summary>
        public readonly RitsuMainComponentSlot BackButtonSlot = new RitsuMainComponentSlot(RitsuSongSelectComponents.BACK_BUTTON) { ManagesVisibility = false };

        /// <summary>
        /// Ritsu: the osu! Play button, as one of Song Select's components: the logo in the lazer version, the skin's button in the stable one.
        /// Lent like <see cref="FooterSlot"/> (Interface Workshop, part 2b).
        /// </summary>
        public readonly RitsuMainComponentSlot PlayButtonSlot = new RitsuMainComponentSlot(RitsuSongSelectComponents.PLAY_BUTTON) { ManagesVisibility = false };

        // Ritsu: where the stable footer and the stable Back button are drawn once loaded.
        private readonly RitsuSlotPart stableFooterPart;
        private readonly RitsuSlotPart stableBackPart;

        // Ritsu: the stable Play button, drawn in the stable 1366x768 space, and the part holding it.
        private readonly RitsuStablePlayButton stablePlayButton;
        private readonly RitsuSlotPart stablePlayPart;

        // ─── Torii: legacy (stable-style) song-select footer ────────────────
        // frenzibyte's upstream PRs add the skinnable legacy footer but leave it
        // unmounted. We render it here (ScreenStackFooter is full-screen) inside a
        // DrawSizePreservingFillContainer at the same 1366x768 logical space the PR
        // calibrates its coordinates against, then hand the default footer chrome
        // off to it when a legacy skin is active on an opted-in screen (song select).
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved]
        private IBindable<WorkingBeatmap> beatmap { get; set; } = null!;

        private readonly IBindable<Skin> currentSkin = new Bindable<Skin>();
        private Bindable<bool> footerUseSkin = null!;
        // torii: toggle independiente del footer legacy. el footer legacy se muestra si el stable esta
        // prendido (footerUseSkin) O si este toggle standalone esta prendido.
        private Bindable<bool> legacyFooterStandalone = null!;
        private DrawSizePreservingFillContainer? legacyFooterContainer;
        private DrawSizePreservingFillContainer? legacyBackContainer;
        private LegacyFooter? legacyFooter;
        private bool legacyFooterLoading;
        private int legacyFooterGeneration;
        private bool allowLegacyFooterSkinning;

        public ScreenStackFooter(ScreenStack screenStack, ScreenFooter.BackReceptor? backReceptor = null)
        {
            RelativeSizeAxes = Axes.Both;

            stablePlayButton = new RitsuStablePlayButton(() => Footer.TriggerTrackedLogo()) { Alpha = 0 };
            stablePlayPart = PlayButtonSlot.Add(RitsuComponentVersion.Stable, new DrawSizePreservingFillContainer
            {
                RelativeSizeAxes = Axes.Both,
                TargetDrawSize = new Vector2(1366, 768),
                Child = stablePlayButton,
            }, stablePlayButton);

            InternalChildren = new Drawable[]
            {
                BackButton = new BackButton(backReceptor)
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    Action = () => BackButtonPressed?.Invoke(),
                },
                // Ritsu: the stable footer is drawn behind the lazer footer (whose chrome steps aside while it shows), so a lazer Back button stays in front.
                stableFooterPart = FooterSlot.Add(RitsuComponentVersion.Stable, new Container()),
                Footer = new ScreenFooter(backReceptor)
                {
                    RequestLogoInFront = v => RequestLogoInFront?.Invoke(v),
                    BackButtonPressed = () => BackButtonPressed?.Invoke(),
                    ChromeSlot = FooterSlot,
                    BackButtonSlot = BackButtonSlot,
                    PlayButtonSlot = PlayButtonSlot,
                    Owner = this,
                },
                stableBackPart = BackButtonSlot.Add(RitsuComponentVersion.Stable, new Container()),
                FooterSlot,
                BackButtonSlot,
                stablePlayPart,
                PlayButtonSlot,
            };

            stableFooterPart.RelativeSizeAxes = Axes.Both;
            stableBackPart.RelativeSizeAxes = Axes.Both;
            stablePlayPart.RelativeSizeAxes = Axes.Both;

            screenTracker = new ScreenStackTracker(screenStack);
            screenTracker.ScreenChanged += onScreenChanged;

            footerContent.BindValueChanged(_ => Scheduler.AddOnce(footerContentChanged));
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            currentSkin.BindTo(skins.CurrentSkin);
            currentSkin.BindValueChanged(_ => onSkinChanged());

            // Rebuild the legacy footer when the "skin the footer" toggle changes so it
            // applies live (it reads the setting once at construction).
            footerUseSkin = config.GetBindable<bool>(OsuSetting.ToriiLegacyFooterUseSkin);
            footerUseSkin.BindValueChanged(_ => onSkinChanged());

            // The standalone "Legacy footer" toggle only flips whether the footer is mounted, so a plain
            // updateLegacyFooter (lazy-load + fade) is enough - no full skin teardown needed.
            legacyFooterStandalone = config.GetBindable<bool>(OsuSetting.ToriiLegacySongSelectFooter);
            legacyFooterStandalone.BindValueChanged(_ => updateLegacyFooter());

            // When an overlay (mod select etc.) takes/leaves the footer, the legacy
            // chrome must step aside / return.
            Footer.OverlayStateChanged += updateLegacyFooter;

            // Ritsu: without a frame, the options choose the footer's and the Back button's versions; a Song Select interface chooses them otherwise.
            footerUseSkin.BindValueChanged(_ => updateDefaultVersions());
            legacyFooterStandalone.BindValueChanged(_ => updateDefaultVersions(), true);
            FooterSlot.Version.BindValueChanged(_ => Scheduler.AddOnce(updateLegacyFooter));
            BackButtonSlot.Version.BindValueChanged(_ => Scheduler.AddOnce(updateLegacyFooter));

            // An overlay holding the footer puts it back where it belongs.
            Footer.OverlayStateChanged += releaseWhileOverlayHolds;
        }

        private void updateDefaultVersions()
        {
            var version = footerUseSkin.Value || legacyFooterStandalone.Value ? RitsuComponentVersion.Stable : RitsuComponentVersion.Lazer;
            FooterSlot.DefaultVersion.Value = version;
            BackButtonSlot.DefaultVersion.Value = version;

            // Ritsu: the Play button follows the stable-style option alone, as the top bar does.
            PlayButtonSlot.DefaultVersion.Value = footerUseSkin.Value ? RitsuComponentVersion.Stable : RitsuComponentVersion.Lazer;
        }

        private bool legacyFooterSkinned;
        private bool stableFooterShown;

        private bool skinnedFooterWanted => footerUseSkin.Value || FooterSlot.Driver is RitsuMainComponent;

        /// <summary>Ritsu: whether the stable footer on screen draws the bottom of the skin's mode button image.</summary>
        internal bool StableFooterDrawsModeImage => stableFooterShown && legacyFooter?.DrawsModeImage == true;

        protected override void Update()
        {
            base.Update();

            refreshPlayButton();

            // The legacy footer reads its images once: rebuild it when an interface starts or stops choosing it. Only while it shows, so an overlay
            // taking the footer for a moment (which lets go of the frames) does not rebuild it twice.
            if (legacyFooter != null && stableFooterShown && legacyFooterSkinned != skinnedFooterWanted)
                onSkinChanged();
        }

        // Ritsu: the osu! Play button is lent to Song Select while it leads and no overlay holds the footer. In the stable version the logo is not drawn:
        // the stable button (the skin's menu-osu, nothing for a skin without it) takes its place. A frame's scale reaches the logo. Elsewhere the logo is drawn as its owner sets it (Interface Workshop, part 2b).
        private void refreshPlayButton()
        {
            bool lent = screenTracker.LeadingScreen is OsuScreen { AllowLegacyFooterSkinning: true } && !Footer.HasActiveOverlay;
            bool hiddenByLayer = PlayButtonSlot.Driver is RitsuHiddenMainComponent && !PlayButtonSlot.Photographing;
            bool stableShown = lent && !hiddenByLayer && PlayButtonSlot.Version.Value == RitsuComponentVersion.Stable;

            float stableAlpha = stableShown && stablePlayButton.HasTexture ? 1 : 0;

            if (stablePlayButton.Alpha != stableAlpha)
                stablePlayButton.Alpha = stableAlpha;

            bool logoHidden = lent && (hiddenByLayer || stableShown);
            Vector2 logoScale = lent ? (PlayButtonSlot.PartOf(RitsuComponentVersion.Lazer)?.DrivenScale ?? Vector2.One) : Vector2.One;

            Footer.StyleLogo(logoHidden ? 0 : 1, logoScale);
        }

        private void releaseWhileOverlayHolds()
        {
            if (Footer.HasActiveOverlay)
                ReleaseSlots();
        }

        /// <summary>Ritsu: puts the footer and the Back button back where they belong, in their default versions, until Song Select's frames take them again.</summary>
        public void ReleaseSlots()
        {
            FooterSlot.Release();
            BackButtonSlot.Release();
            PlayButtonSlot.Release();
        }

        /// <summary>
        /// Ritsu: the footer component <paramref name="id"/> for <paramref name="screen"/>'s frames: only while <paramref name="screen"/> leads and no
        /// overlay holds the footer, so other screens' footers are never moved or switched.
        /// </summary>
        public RitsuMainComponentSlot? SlotFor(IScreen screen, string id)
        {
            // Only the screens that may reshape the footer (solo Song Select and its workshop preview), never multiplayer's.
            if (screenTracker.LeadingScreen != screen || screen is not OsuScreen { AllowLegacyFooterSkinning: true } || Footer.HasActiveOverlay)
                return null;

            switch (id)
            {
                case RitsuSongSelectComponents.FOOTER:
                    return FooterSlot;

                case RitsuSongSelectComponents.BACK_BUTTON:
                    return BackButtonSlot;

                case RitsuSongSelectComponents.PLAY_BUTTON:
                    return PlayButtonSlot;

                default:
                    return null;
            }
        }

        private void onSkinChanged()
        {
            // Ritsu: the stable Play button reads the skin's image when it is built, so a skin change builds it again.
            if (stablePlayButton.IsLoaded)
                stablePlayButton.Rebuild();

            // The legacy footer reads its textures from the skin at load time, so a skin
            // change must drop and rebuild it. The generation bump cancels an in-flight load.
            legacyFooterGeneration++;

            if (legacyFooterContainer != null)
            {
                // Ritsu: the stable parts keep a frame's move across the rebuild.
                stableFooterPart.SetContent(new Container());
                stableBackPart.SetContent(new Container());
                legacyFooterContainer = null;
                legacyBackContainer = null;
                legacyFooter = null;
            }

            legacyFooterLoading = false;
            updateLegacyFooter();
        }

        private void updateLegacyFooter()
        {
            // torii: el footer legacy se muestra cuando la pantalla lo permite Y (el stable song select
            // esta prendido O el toggle standalone del footer esta prendido) Y no hay overlay activo.
            // antes el gate era "hay un skin legacy activo", lo que mostraba el footer ignorando el toggle.
            // Ritsu: the options decide through the slots' default versions, unless a Song Select interface chose a version (Interface Workshop, part 1b).
            bool allowed = allowLegacyFooterSkinning && !Footer.HasActiveOverlay;
            bool stableFooter = allowed && FooterSlot.Version.Value == RitsuComponentVersion.Stable;
            bool stableBack = allowed && BackButtonSlot.Version.Value == RitsuComponentVersion.Stable;
            stableFooterShown = stableFooter;

            if (stableFooter || stableBack)
                ensureLegacyFooterLoaded();

            legacyFooterContainer?.FadeTo(stableFooter ? 1 : 0, 120, Easing.OutQuint);
            // The Back buttons switch at once: during a fade both would show and take clicks.
            legacyBackContainer?.FadeTo(stableBack ? 1 : 0);

            // Hand the default lazer footer chrome off to the legacy footer (or take it back).
            Footer.SetDefaultChromeVisible(!stableFooter);
            Footer.SetBackButtonVisible(!stableBack);
        }

        private void ensureLegacyFooterLoaded()
        {
            if (legacyFooter != null || legacyFooterLoading)
                return;

            legacyFooterLoading = true;
            int generation = legacyFooterGeneration;

            var footer = new LegacyFooter
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.X,
                // Torii: nudge the whole footer down a few logical px so its content sits flush
                // on the screen bottom (closes the small gap the bottom-anchored elements leave).
                Y = 4,
                // Ritsu: the Back button is drawn on its own, so it can be its own component (Interface Workshop, part 1b).
                ShowsBackButton = false,
                // A stable footer chosen by a Song Select interface uses the skin, like the interface's other stable components.
                UseSkin = legacyFooterSkinned = skinnedFooterWanted,
                // The legacy footer drives the real song-select actions via the default footer.
                BackAction = () => BackButtonPressed?.Invoke(),
                ModsAction = () => Footer.TriggerFooterButton(0),
                RandomAction = () => Footer.TriggerFooterButton(1),
                // el boton options abre el popup estilo stable del propio footer (las mismas
                // acciones forward del song select que el menu contextual del carousel).
                OptionsMenuItems = getStableOptionsMenuItems,
            };

            // Render at the same 1366x768 logical space the upstream PR calibrates against,
            // so the stable-derived pixel coordinates land correctly at any resolution.
            var container = new DrawSizePreservingFillContainer
            {
                RelativeSizeAxes = Axes.Both,
                TargetDrawSize = new Vector2(1366, 768),
                Alpha = 0,
                Child = footer,
            };

            // Ritsu: the stable Back button where the stable footer drew it, in the same space.
            var backButton = new LegacyBackButton
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Y = 4,
                Action = () => BackButtonPressed?.Invoke(),
            };

            var backContainer = new DrawSizePreservingFillContainer
            {
                RelativeSizeAxes = Axes.Both,
                TargetDrawSize = new Vector2(1366, 768),
                Alpha = 0,
                Child = backButton,
            };

            LoadComponentsAsync(new[] { container, backContainer }, _ =>
            {
                if (generation != legacyFooterGeneration)
                {
                    container.Dispose();
                    backContainer.Dispose();
                    return;
                }

                legacyFooter = footer;
                legacyFooterContainer = container;
                legacyBackContainer = backContainer;
                legacyFooterLoading = false;
                stableFooterPart.SetContent(container, footer.Bar);
                stableBackPart.SetContent(backContainer, backButton);
                updateLegacyFooter();
            });
        }

        private osu.Framework.Graphics.UserInterface.MenuItem[] getStableOptionsMenuItems()
        {
            if (screenTracker.LeadingScreen is not Select.ISongSelect songSelect)
                return Array.Empty<osu.Framework.Graphics.UserInterface.MenuItem>();

            var beatmapInfo = beatmap.Value?.BeatmapInfo;

            if (beatmapInfo == null)
                return Array.Empty<osu.Framework.Graphics.UserInterface.MenuItem>();

            return songSelect.GetForwardActions(beatmapInfo).Cast<osu.Framework.Graphics.UserInterface.MenuItem>().ToArray();
        }

        private void onScreenChanged(IScreen lastScreen, IScreen newScreen)
        {
            // Ritsu: another screen's footer is never moved or switched by Song Select's interface (Interface Workshop, part 1b).
            ReleaseSlots();

            unbindScreen(lastScreen);
            bindScreen(newScreen);
        }

        private void bindScreen(IScreen screen)
        {
            if (screen is not OsuScreen osuScreen)
            {
                ((Bindable<ScreenFooterContent>)footerContent).Value = ScreenFooterContent.Legacy(showBackButton: true);

                Footer.SetButtons([], [], Direction.Vertical);
                Footer.Hide();
                return;
            }

            footerContent.BindTo(osuScreen.FooterContent);
        }

        private void unbindScreen(IScreen screen)
        {
            if (screen is not OsuScreen osuScreen)
                return;

            footerContent.UnbindFrom(osuScreen.FooterContent);
        }

        private void footerContentChanged()
        {
            var osuScreen = screenTracker.LeadingScreen as OsuScreen;

            allowLegacyFooterSkinning = osuScreen != null
                && footerContent.Value.Mode == ScreenFooterContent.FooterMode.Argon
                && osuScreen.AllowLegacyFooterSkinning;
            updateLegacyFooter();

            switch (footerContent.Value.Mode)
            {
                case ScreenFooterContent.FooterMode.None:
                    Footer.SetButtons([], [], Direction.Vertical);
                    Footer.Hide();
                    BackButton.Hide();
                    break;

                case ScreenFooterContent.FooterMode.Legacy:
                    Footer.SetButtons([], [], Direction.Vertical);
                    Footer.Hide();
                    BackButton.State.Value = footerContent.Value.BackButton ? Visibility.Visible : Visibility.Hidden;
                    break;

                case ScreenFooterContent.FooterMode.Argon:
                    BackButton.State.Value = Visibility.Hidden;
                    Footer.Show();

                    Debug.Assert(osuScreen != null);

                    bool anyOldButtons = Footer.HasButtons;
                    // the condition below is slightly indirect.
                    // the point is to check if there are any new buttons to show.
                    // checking if the actions to create the buttons are present isn't the same thing - they could return empty enumerables after all.
                    // however, the buttons cannot be reliably constructed at this time because the screen is possibly not loaded yet,
                    // and so buttons created at this time may not be hooked up to screen contents properly.
                    // therefore settle for the next best thing. consumers who set the actions to return empty arrays have only themselves to blame.
                    bool anyNewButtons = footerContent.Value.LeftButtons != null || footerContent.Value.RightButtons != null;

                    var direction = anyOldButtons && anyNewButtons ? Direction.Horizontal : Direction.Vertical;

                    if (osuScreen.IsLoaded)
                        updateFooterButtons(osuScreen, direction);
                    else
                    {
                        // ensure the current buttons are immediately disabled on screen change (so they can't be pressed).
                        Footer.SetButtons([], [], direction);

                        osuScreen.OnLoadComplete += _ => updateFooterButtons(osuScreen, direction);
                    }

                    break;
            }

            void updateFooterButtons(OsuScreen osuScreen, Direction direction)
            {
                var leftButtons = footerContent.Value.LeftButtons?.Invoke().ToArray() ?? [];
                var rightButtons = footerContent.Value.RightButtons?.Invoke().ToArray() ?? [];

                osuScreen.LoadComponentsAgainstScreenDependencies(leftButtons);
                osuScreen.LoadComponentsAgainstScreenDependencies(rightButtons);

                Footer.SetButtons(leftButtons, rightButtons, direction);
                Footer.Show();
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            Footer.OverlayStateChanged -= updateLegacyFooter;
            Footer.OverlayStateChanged -= releaseWhileOverlayHolds;

            screenTracker.Dispose();
        }

        /// <summary>
        /// Recursively represents a single screen stack and any nested subscreen stack.
        /// </summary>
        private class ScreenStackTracker : IDisposable
        {
            /// <summary>
            /// Invoked when the leading screen changes.
            /// </summary>
            /// <remarks>
            /// This differs from <see cref="ScreenStack.ScreenPushed"/> and <see cref="ScreenStack.ScreenExited"/>
            /// because <c>lastScreen</c> and <c>newScreen</c> may be subscreens of the current screen stack.
            /// <br />
            /// As such, no assumptions may be made as to the relation of screens to this entry's <see cref="ScreenStack"/>.
            /// </remarks>
            public event ScreenChangedDelegate? ScreenChanged;

            /// <summary>
            /// The screen stack tracked by this entry.
            /// </summary>
            private readonly ScreenStack stack;

            /// <summary>
            /// An entry corresponding to the subscreen stack of the current screen, if any.
            /// </summary>
            private ScreenStackTracker? subScreenTracker;

            /// <summary>
            /// The screen which should be bound to the screen footer - the most nested subscreen.
            /// </summary>
            public IScreen LeadingScreen => subScreenTracker?.LeadingScreen ?? stack.CurrentScreen;

            public ScreenStackTracker(ScreenStack stack)
            {
                this.stack = stack;

                stack.ScreenPushed += onParentScreenChanged;
                stack.ScreenExited += onParentScreenChanged;
            }

            private void onParentScreenChanged(IScreen lastScreen, IScreen newScreen)
            {
                // The screen which we will be UNBINDING from the screen footer later on.
                IScreen lastLeadingScreen = subScreenTracker?.LeadingScreen ?? lastScreen;

                // Subscreens are attached to a parent screen, so when the parent changes the subscreen must also.
                subScreenTracker?.Dispose();
                subScreenTracker = null;

                // Check if we've switched to a screen that has a subscreen.
                if (newScreen is IHasSubScreenStack newStack)
                {
                    subScreenTracker = new ScreenStackTracker(newStack.SubScreenStack);
                    subScreenTracker.ScreenChanged += onSubScreenScreenChanged;
                }

                ScreenChanged?.Invoke(lastLeadingScreen, LeadingScreen);
            }

            private void onSubScreenScreenChanged(IScreen lastScreen, IScreen newScreen)
            {
                ScreenChanged?.Invoke(lastScreen, newScreen);
            }

            public void Dispose()
            {
                stack.ScreenPushed -= onParentScreenChanged;
                stack.ScreenExited -= onParentScreenChanged;

                if (subScreenTracker != null)
                {
                    subScreenTracker.ScreenChanged -= onSubScreenScreenChanged;
                    subScreenTracker.Dispose();
                }
            }
        }
    }
}
