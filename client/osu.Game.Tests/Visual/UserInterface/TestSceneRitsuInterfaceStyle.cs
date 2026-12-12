// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Backdrops;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Overlays.Dialog;

namespace osu.Game.Tests.Visual.UserInterface
{
    public partial class TestSceneRitsuInterfaceStyle : OsuTestScene
    {
        private OsuConfigManager localConfig = null!;
        private TestPopupDialog dialog = null!;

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

        private bool backdropDraws(RitsuInterfaceStyle style)
        {
            var backdrop = dialog.ChildrenOfType<RitsuPanelBackdrop>().SingleOrDefault();

            if (backdrop == null || backdrop.CurrentStyle != style)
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
