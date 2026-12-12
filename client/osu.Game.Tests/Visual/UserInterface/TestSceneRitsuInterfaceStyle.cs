// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Backdrops;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Dialog;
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

        [BackgroundDependencyLoader]
        private void load()
        {
            Dependencies.Cache(localConfig = new OsuConfigManager(LocalStorage));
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
            AddAssert("backdrop draws background", () => backdropDraws(RitsuInterfaceStyle.Background));

            AddStep("switch to glass", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, RitsuInterfaceStyle.Glass));
            AddAssert("backdrop draws glass", () => backdropDraws(RitsuInterfaceStyle.Glass));
            AddAssert("buttons follow glass", () => buttonsUsePalette(RitsuInterfaceStyle.Glass));

            AddStep("switch to calm", () => localConfig.SetValue(OsuSetting.RitsuInterfaceStyle, RitsuInterfaceStyle.Calm));
            AddAssert("backdrop draws calm", () => backdropDraws(RitsuInterfaceStyle.Calm));
            AddAssert("buttons follow calm", () => buttonsUsePalette(RitsuInterfaceStyle.Calm));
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
