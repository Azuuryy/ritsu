// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Backdrops;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Mods;
using osu.Game.Overlays.Music;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.UserInterface
{
    public partial class TestSceneRitsuInterfaceStyle : OsuTestScene
    {
        private OsuConfigManager localConfig = null!;
        private TestPopupDialog dialog = null!;
        private OsuDropdown<string> dropdown = null!;
        private OsuContextMenu contextMenu = null!;
        private OsuPopover popover = null!;
        private SettingsOverlay settings = null!;
        private NotificationOverlay notifications = null!;
        private PlaylistOverlay playlist = null!;
        private TestFullscreenOverlay fullscreen = null!;
        private ModSelectOverlay modSelect = null!;

        [BackgroundDependencyLoader]
        private void load(GameHost host)
        {
            Dependencies.Cache(localConfig = new OsuConfigManager(LocalStorage));
            Dependencies.Cache(beatmapManager = new BeatmapManager(LocalStorage, Realm, null, Audio, Resources, host, Beatmap.Default));
        }

        private BeatmapManager beatmapManager = null!;

        [Cached]
        private readonly RitsuMenuBackground menuBackground = new RitsuMenuBackground();

        [Test]
        public void TestBackdropShowsWhatTheMenuShows()
        {
            RitsuPanelBackdrop backdrop = null!;

            AddStep("Ritsu background style, rotating menu", () =>
            {
                localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, RitsuInterfaceStyle.Background);
                localConfig.SetValue(OsuSetting.RitsuInterfaceBackground, RitsuBackgroundStyle.Rotation);
                localConfig.SetValue(OsuSetting.MenuBackgroundSource, BackgroundSource.Ritsu);
                localConfig.SetValue(OsuSetting.RitsuBackgroundStyle, RitsuBackgroundStyle.Rotation);
                menuBackground.RotationStyle.Value = RitsuBackgroundStyle.Silk;
            });
            AddStep("create backdrop", () => Child = backdrop = new RitsuPanelBackdrop());
            AddUntilStep("the rotation's style", () => drawnStyle(backdrop), () => Is.EqualTo(RitsuBackgroundStyle.Silk));
            AddStep("the menu rotates", () => menuBackground.RotationStyle.Value = RitsuBackgroundStyle.Nebula);
            AddUntilStep("follows", () => drawnStyle(backdrop), () => Is.EqualTo(RitsuBackgroundStyle.Nebula));
            AddStep("one menu style", () => localConfig.SetValue(OsuSetting.RitsuBackgroundStyle, RitsuBackgroundStyle.Waves));
            AddUntilStep("follows the setting", () => drawnStyle(backdrop), () => Is.EqualTo(RitsuBackgroundStyle.Waves));
            AddStep("beatmap source", () => localConfig.SetValue(OsuSetting.MenuBackgroundSource, BackgroundSource.Beatmap));
            AddUntilStep("the beatmap's picture", () => backdrop.ChildrenOfType<BeatmapBackground>().Any());
            AddStep("fix the interfaces", () => localConfig.SetValue(OsuSetting.RitsuInterfaceBackground, RitsuBackgroundStyle.Galaxy));
            AddUntilStep("the fixed style", () => drawnStyle(backdrop), () => Is.EqualTo(RitsuBackgroundStyle.Galaxy));
            AddStep("reset", () =>
            {
                localConfig.SetValue(OsuSetting.RitsuInterfaceBackground, RitsuBackgroundStyle.Rotation);
                localConfig.SetValue(OsuSetting.MenuBackgroundSource, BackgroundSource.Ritsu);
                localConfig.SetValue(OsuSetting.RitsuBackgroundStyle, RitsuBackgroundStyle.Rotation);
            });
        }

        private static RitsuBackgroundStyle? drawnStyle(RitsuPanelBackdrop backdrop) => backdrop.ChildrenOfType<RitsuBackground>().SingleOrDefault()?.Style;

        [TestCase(RitsuInterfaceStyle.Background)]
        [TestCase(RitsuInterfaceStyle.Calm)]
        [TestCase(RitsuInterfaceStyle.Glass)]
        public void TestSettingsBackdropDrawsWhenShown(RitsuInterfaceStyle style)
        {
            AddStep("set style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, style));
            AddStep("create settings", () => Child = settings = new SettingsOverlay());
            AddUntilStep("settings loaded", () => settings.IsLoaded);

            AddAssert("never shown settings draw no backdrop", () => !hasBackdropContent(settingsBackdrop()));

            AddStep("show settings", () => settings.State.Value = Visibility.Visible);
            AddAssert("shown settings draw style", () => drawsStyle(settingsBackdrop(), style));
            AddAssert("settings backdrop is untinted", () => isUntinted(settingsBackdrop()));

            // Disposing the overlay before its sections load trips a pre-existing null reference in SettingsRevertToDefaultButton.
            AddUntilStep("settings sections loaded", () => settings.SectionsContainer.Any());

            AddStep("hide settings", () => settings.State.Value = Visibility.Hidden);
            AddUntilStep("hidden settings backdrop is not drawn", () => !isDrawn(settingsBackdrop()));
        }

        [TestCase(RitsuInterfaceStyle.Background)]
        [TestCase(RitsuInterfaceStyle.Calm)]
        [TestCase(RitsuInterfaceStyle.Glass)]
        public void TestNotificationBackdropDrawsWhenShown(RitsuInterfaceStyle style)
        {
            AddStep("set style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, style));
            AddStep("create notifications", () => Child = notifications = new NotificationOverlay());
            AddUntilStep("notifications loaded", () => notifications.IsLoaded);

            AddAssert("never shown notifications draw no backdrop", () => !hasBackdropContent(notifications.ChildrenOfType<RitsuPanelBackdrop>().Single()));

            AddStep("show notifications", () => notifications.State.Value = Visibility.Visible);
            AddAssert("shown notifications draw style", () => drawsStyle(notifications.ChildrenOfType<RitsuPanelBackdrop>().Single(), style));
            AddAssert("notifications backdrop is untinted", () => isUntinted(notifications.ChildrenOfType<RitsuPanelBackdrop>().Single()));

            AddStep("hide notifications", () => notifications.State.Value = Visibility.Hidden);
            AddUntilStep("hidden notifications backdrop is not drawn", () => !isDrawn(notifications.ChildrenOfType<RitsuPanelBackdrop>().Single()));
        }

        [TestCase(RitsuInterfaceStyle.Background)]
        [TestCase(RitsuInterfaceStyle.Calm)]
        [TestCase(RitsuInterfaceStyle.Glass)]
        public void TestPlaylistBackdropDrawsWhenShown(RitsuInterfaceStyle style)
        {
            AddStep("set style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, style));
            AddStep("create playlist", () => Child = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(300, 500),
                Child = playlist = new PlaylistOverlay
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.X,
                    State = { Value = Visibility.Hidden },
                },
            });
            AddUntilStep("playlist loaded", () => playlist.IsLoaded);

            AddAssert("never shown playlist draws no backdrop", () => !hasBackdropContent(playlist.ChildrenOfType<RitsuPanelBackdrop>().Single()));

            AddStep("show playlist", () => playlist.State.Value = Visibility.Visible);
            AddUntilStep("shown playlist has faded in", () => playlist.Alpha == 1);
            AddAssert("shown playlist draws style", () => drawsStyle(playlist.ChildrenOfType<RitsuPanelBackdrop>().Single(), style));
            AddAssert("playlist backdrop is untinted", () => isUntinted(playlist.ChildrenOfType<RitsuPanelBackdrop>().Single()));

            AddStep("hide playlist", () => playlist.State.Value = Visibility.Hidden);
            AddUntilStep("hidden playlist backdrop is not drawn", () => !isDrawn(playlist.ChildrenOfType<RitsuPanelBackdrop>().Single()));
        }

        [TestCase(RitsuInterfaceStyle.Background)]
        [TestCase(RitsuInterfaceStyle.Calm)]
        [TestCase(RitsuInterfaceStyle.Glass)]
        public void TestFullscreenBackdropDrawsWhenShown(RitsuInterfaceStyle style)
        {
            AddStep("set style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, style));
            AddStep("create fullscreen overlay", () => Child = fullscreen = new TestFullscreenOverlay());
            AddUntilStep("fullscreen overlay loaded", () => fullscreen.IsLoaded);

            AddAssert("never shown fullscreen overlay draws no backdrop", () => !hasBackdropContent(fullscreenBackdrop()));

            AddStep("show fullscreen overlay", () => fullscreen.Show());
            AddAssert("shown fullscreen overlay draws style", () => drawsStyle(fullscreenBackdrop(), style));
            AddAssert("fullscreen backdrop is untinted", () => isUntinted(fullscreenBackdrop()));
            AddAssert("shown fullscreen overlay title strip is translucent", () => titleStripIsTranslucent());

            AddStep("hide fullscreen overlay", () => fullscreen.Hide());
            AddUntilStep("hidden fullscreen backdrop is not drawn", () => !isDrawn(fullscreenBackdrop()));
        }

        [Test]
        public void TestFullscreenSwitchingStyleWhileOpen()
        {
            AddStep("set background style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, RitsuInterfaceStyle.Background));
            AddStep("create fullscreen overlay", () => Child = fullscreen = new TestFullscreenOverlay());
            AddUntilStep("fullscreen overlay loaded", () => fullscreen.IsLoaded);
            AddStep("show fullscreen overlay", () => fullscreen.Show());
            AddAssert("fullscreen draws background", () => drawsStyle(fullscreenBackdrop(), RitsuInterfaceStyle.Background));

            AddStep("switch to glass", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, RitsuInterfaceStyle.Glass));
            AddAssert("fullscreen draws glass", () => drawsStyle(fullscreenBackdrop(), RitsuInterfaceStyle.Glass));
            AddAssert("fullscreen title strip stays translucent", () => titleStripIsTranslucent());
        }

        [TestCase(RitsuInterfaceStyle.Background)]
        [TestCase(RitsuInterfaceStyle.Calm)]
        [TestCase(RitsuInterfaceStyle.Glass)]
        public void TestModSelectBackdropDrawsWhenShown(RitsuInterfaceStyle style)
        {
            AddStep("set style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, style));
            AddStep("create mod select", () => Child = modSelect = new ModSelectOverlay());
            AddUntilStep("mod select loaded", () => modSelect.IsLoaded);

            AddAssert("never shown mod select draws no backdrop", () => !hasBackdropContent(modSelectBackdrop()));

            AddStep("show mod select", () => modSelect.Show());
            AddAssert("shown mod select draws style", () => drawsStyle(modSelectBackdrop(), style));
            AddUntilStep("mod select backdrop is untinted", () => isUntinted(modSelectBackdrop()));

            AddStep("hide mod select", () => modSelect.Hide());
            AddUntilStep("hidden mod select backdrop is not drawn", () => !isDrawn(modSelectBackdrop()));
        }

        private RitsuPanelBackdrop fullscreenBackdrop() => fullscreen.ChildrenOfType<RitsuPanelBackdrop>().Single();

        // Dropdowns and popovers in the overlay draw their own backdrops too: only the overlay's own, under its content, is wanted.
        private RitsuPanelBackdrop modSelectBackdrop() => modSelect.ChildrenOfType<RitsuPanelBackdrop>().Single(b => b.Parent?.Parent == modSelect);

        // The title strip of the overlay header is the only box with the translucent fill of the header.
        private bool titleStripIsTranslucent() => fullscreen.Header.ChildrenOfType<Box>()
                                                             .Any(b => b.Colour.TopLeft.Linear.A > 0 && b.Colour.TopLeft.Linear.A < 1);

        // The settings panel also holds its sub-panels, each with a backdrop of its own: only the panel's own backdrop is wanted.
        private RitsuPanelBackdrop settingsBackdrop() => settings.ChildrenOfType<RitsuPanelBackdrop>().Single(b => b.Parent?.Parent == settings);

        // A drawable is drawn only when it and every ancestor is present: a hidden overlay hides its backdrop through its parents.
        private static bool isDrawn(Drawable drawable)
        {
            for (Drawable? current = drawable; current != null; current = current.Parent)
            {
                if (!current.IsPresent)
                    return false;
            }

            return true;
        }

        [TestCase(RitsuInterfaceStyle.Background)]
        [TestCase(RitsuInterfaceStyle.Calm)]
        [TestCase(RitsuInterfaceStyle.Glass)]
        public void TestDialogDrawsStyle(RitsuInterfaceStyle style)
        {
            AddStep("set style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, style));
            showDialog();

            AddAssert("backdrop draws style", () => backdropDraws(style));
            AddAssert("buttons use palette", () => buttonsUsePalette(style));
        }

        [Test]
        public void TestSwitchingStyleWhileOpen()
        {
            AddStep("set background style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, RitsuInterfaceStyle.Background));
            showDialog();
            AddUntilStep("backdrop draws background", () => backdropDraws(RitsuInterfaceStyle.Background));

            AddStep("switch to glass", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, RitsuInterfaceStyle.Glass));
            AddUntilStep("backdrop draws glass", () => backdropDraws(RitsuInterfaceStyle.Glass));
            AddUntilStep("buttons follow glass", () => buttonsUsePalette(RitsuInterfaceStyle.Glass));

            AddStep("switch to calm", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, RitsuInterfaceStyle.Calm));
            AddUntilStep("backdrop draws calm", () => backdropDraws(RitsuInterfaceStyle.Calm));
            AddUntilStep("buttons follow calm", () => buttonsUsePalette(RitsuInterfaceStyle.Calm));
        }

        private void showDialog() => AddStep("show dialog", () =>
        {
            Child = dialog = new TestPopupDialog
            {
                State = { Value = Visibility.Visible },
            };
        });

        [TestCase(RitsuInterfaceStyle.Background)]
        [TestCase(RitsuInterfaceStyle.Calm)]
        [TestCase(RitsuInterfaceStyle.Glass)]
        public void TestDropdownBackdropDrawsWhenOpened(RitsuInterfaceStyle style)
        {
            AddStep("set style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, style));
            showDropdown();
            AddUntilStep("dropdown menu loaded", () => dropdownMenu().IsLoaded);

            AddAssert("closed dropdown draws no backdrop", () => !hasBackdropContent(dropdownBackdrop()));

            AddStep("open dropdown", () => dropdownMenu().Open());

            AddAssert("open dropdown draws style", () => drawsStyle(dropdownBackdrop(), style));
            AddAssert("dropdown backdrop is untinted", () => isUntinted(dropdownBackdrop()));
        }

        [Test]
        public void TestDropdownSwitchingStyleWhileOpen()
        {
            AddStep("set background style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, RitsuInterfaceStyle.Background));
            showDropdown();
            AddUntilStep("dropdown menu loaded", () => dropdownMenu().IsLoaded);
            AddStep("open dropdown", () => dropdownMenu().Open());
            AddAssert("dropdown draws background", () => drawsStyle(dropdownBackdrop(), RitsuInterfaceStyle.Background));

            AddStep("switch to glass", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, RitsuInterfaceStyle.Glass));
            AddAssert("dropdown draws glass", () => drawsStyle(dropdownBackdrop(), RitsuInterfaceStyle.Glass));
        }

        [TestCase(RitsuInterfaceStyle.Background)]
        [TestCase(RitsuInterfaceStyle.Calm)]
        [TestCase(RitsuInterfaceStyle.Glass)]
        public void TestContextMenuBackdropDrawsWhenOpened(RitsuInterfaceStyle style)
        {
            AddStep("set style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, style));
            AddStep("show context menu", () => Child = contextMenu = new OsuContextMenu(false)
            {
                Items = new MenuItem[]
                {
                    new OsuMenuItem("First"),
                    new OsuMenuItem("Destructive", MenuItemType.Destructive),
                },
            });
            AddUntilStep("context menu loaded", () => contextMenu.IsLoaded);

            AddAssert("closed context menu draws no backdrop", () => !hasBackdropContent(contextMenuBackdrop()));

            AddStep("open context menu", () => contextMenu.Open());

            AddAssert("open context menu draws style", () => drawsStyle(contextMenuBackdrop(), style));
            AddAssert("context menu backdrop is untinted", () => isUntinted(contextMenuBackdrop()));
        }

        [TestCase(RitsuInterfaceStyle.Background)]
        [TestCase(RitsuInterfaceStyle.Calm)]
        [TestCase(RitsuInterfaceStyle.Glass)]
        public void TestPopoverBackdropDrawsWhenOpened(RitsuInterfaceStyle style)
        {
            AddStep("set style", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, style));
            AddStep("show popover", () => Child = popover = new OsuPopover
            {
                Child = new Box
                {
                    Size = new Vector2(120, 60),
                    Colour = Color4.White,
                },
            });
            AddUntilStep("popover loaded", () => popover.IsLoaded);

            AddAssert("closed popover draws no backdrop", () => !hasBackdropContent(popoverBackdrop()));

            AddStep("open popover", () => popover.State.Value = Visibility.Visible);

            AddAssert("open popover draws style", () => drawsStyle(popoverBackdrop(), style));
            AddAssert("popover backdrop is untinted", () => isUntinted(popoverBackdrop()));
        }

        private void showDropdown() => AddStep("show dropdown", () =>
        {
            Child = dropdown = new OsuDropdown<string>
            {
                Width = 200,
                Items = new[] { "First", "Second", "Third" },
            };
        });

        private OsuDropdown<string>.OsuDropdownMenu dropdownMenu() => dropdown.ChildrenOfType<OsuDropdown<string>.OsuDropdownMenu>().Single();

        private RitsuPanelBackdrop dropdownBackdrop() => dropdownMenu().ChildrenOfType<RitsuPanelBackdrop>().Single();

        private RitsuPanelBackdrop contextMenuBackdrop() => contextMenu.ChildrenOfType<RitsuPanelBackdrop>().Single();

        private RitsuPanelBackdrop popoverBackdrop() => popover.ChildrenOfType<RitsuPanelBackdrop>().Single();

        private static bool hasBackdropContent(RitsuPanelBackdrop backdrop) => backdrop.CurrentStyle != null || backdrop.ChildrenOfType<Drawable>().Any(d => d != backdrop);

        // The backdrop must not be a child of a tinted drawable: its colour reaching it from the menu background would tint the panel.
        private static bool isUntinted(RitsuPanelBackdrop backdrop) =>
            backdrop.DrawColourInfo.Colour.TopLeft.Linear == Color4.White
            && backdrop.DrawColourInfo.Colour.BottomRight.Linear == Color4.White;

        private bool backdropDraws(RitsuInterfaceStyle style)
        {
            var backdrop = dialog.ChildrenOfType<RitsuPanelBackdrop>().SingleOrDefault();
            return backdrop != null && drawsStyle(backdrop, style);
        }

        private static bool drawsStyle(RitsuPanelBackdrop backdrop, RitsuInterfaceStyle style)
        {
            if (backdrop.CurrentStyle != style)
                return false;

            bool hasBackground = backdrop.ChildrenOfType<RitsuBackground>().Any();
            bool hasGlass = backdrop.ChildrenOfType<GlassBackdrop>().Any();
            bool hasCalmWaves = backdrop.ChildrenOfType<Sprite>().Any(s => s is not Box);

            return style switch
            {
                RitsuInterfaceStyle.Calm => hasCalmWaves && !hasBackground && !hasGlass,
                RitsuInterfaceStyle.Glass => hasGlass && !hasBackground && !hasCalmWaves,
                _ => hasBackground && !hasGlass,
            };
        }

        private bool buttonsUsePalette(RitsuInterfaceStyle style)
        {
            var palette = RitsuInterfacePalette.For(style);

            return dialog.Ok.ButtonColour == palette.PrimaryButton
                   && dialog.Ok.TextColour == palette.PrimaryButtonText
                   && dialog.Cancel.ButtonColour == palette.SecondaryButton
                   && dialog.Cancel.TextColour == palette.SecondaryButtonText;
        }

        private partial class TestFullscreenOverlay : FullscreenOverlay<TestFullscreenHeader>
        {
            public TestFullscreenOverlay()
                : base(OverlayColourScheme.Pink)
            {
                // Like the real overlays, the header is part of the content: it loads with the overlay and takes its colours.
                Add(Header);
            }

            protected override TestFullscreenHeader CreateHeader() => new TestFullscreenHeader();
        }

        private partial class TestFullscreenHeader : OverlayHeader
        {
            protected override OverlayTitle CreateTitle() => new TestFullscreenTitle();

            private partial class TestFullscreenTitle : OverlayTitle
            {
            }
        }

        private partial class TestPopupDialog : PopupDialog
        {
            public PopupDialogOkButton Ok { get; }
            public PopupDialogCancelButton Cancel { get; }
            public PopupDialogDangerousButton Dangerous { get; }

            public TestPopupDialog()
            {
                Icon = FontAwesome.Solid.Palette;

                HeaderText = @"Interface style";
                BodyText = "Ok, cancel and dangerous buttons, drawn in the chosen style.";

                Buttons = new PopupDialogButton[]
                {
                    Cancel = new PopupDialogCancelButton { Text = @"Cancel" },
                    Ok = new PopupDialogOkButton { Text = @"Ok" },
                    Dangerous = new PopupDialogDangerousButton { Text = @"Dangerous" },
                };
            }
        }
    }
}
