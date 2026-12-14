// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Overlays.Settings;
using osu.Game.Overlays.Settings.Sections.Torii;

namespace osu.Game.Tests.Visual.Settings
{
    [TestFixture]
    [NonParallelizable]
    public partial class TestSceneRitsuAccentHue : OsuManualInputManagerTestScene
    {
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);
        private ToriiMenusSettings menus;
        private OsuConfigManager config;

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            this.config = config;
            Dependencies.Cache(colourProvider);
        }

        // The Menus subsection is added directly rather than through SettingsOverlay: the overlay loads its
        // sections asynchronously after PopIn, and that takes longer than the 10 second until-step limit
        // in a cold test host (the sections were still NotLoaded when the step gave up).
        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create menus settings", () =>
            {
                config.SetValue(OsuSetting.CustomUIAccentEnabled, false);
                Add(menus = new ToriiMenusSettings());
            });
        }

        [Test]
        public void AccentHueControlsAreUsable()
        {
            FormCheckBox separateAccent = null;
            FormHuePicker accentHue = null;

            AddUntilStep("accent controls loaded", () =>
            {
                separateAccent = menus.ChildrenOfType<FormCheckBox>().FirstOrDefault(control => control.Caption.ToString() == "Separate accent hue");
                accentHue = menus.ChildrenOfType<FormHuePicker>().FirstOrDefault(control => control.Caption.ToString() == "Accent hue");
                return separateAccent != null && accentHue != null;
            });
            AddAssert("no locked label in Menus", () => !menus.ChildrenOfType<osu.Game.Graphics.Sprites.OsuSpriteText>()
                .Any(text => text.Text.ToString() == "LOCKED"));
            AddAssert("accent picker starts editable", () => !accentHue.IsDisabled);
            AddStep("enable separate accent", () => separateAccent.Current.Value = true);
            AddAssert("accent picker still editable", () => !accentHue.IsDisabled);
            AddStep("change accent hue", () => accentHue.Current.Value = 123);
            AddAssert("accent settings updated", () => config.Get<bool>(OsuSetting.CustomUIAccentEnabled)
                                                       && config.Get<float>(OsuSetting.CustomUIAccentHue) == 123);
        }

        [Test]
        public void AccentPickerIsNotDisabledWhenToggleOff()
        {
            FormHuePicker accentHue = null;

            // Wait for the revert buttons too: a scene torn down while they are still unloaded throws in SettingsRevertToDefaultButton.Dispose.
            AddUntilStep("accent picker loaded", () =>
            {
                accentHue = menus.ChildrenOfType<FormHuePicker>().FirstOrDefault(control => control.Caption.ToString() == "Accent hue");
                return accentHue != null && accentHue.IsLoaded && menus.ChildrenOfType<SettingsRevertToDefaultButton>().All(button => button.IsLoaded);
            });
            AddAssert("separate accent is off", () => !config.Get<bool>(OsuSetting.CustomUIAccentEnabled));
            AddAssert("accent picker is not disabled", () => !accentHue.IsDisabled);
            AddStep("write accent hue while separate accent is off", () => config.SetValue(OsuSetting.CustomUIAccentHue, 150f));
            AddAssert("accent hue stored with accent off", () => config.Get<float>(OsuSetting.CustomUIAccentHue) == 150f
                                                                && !config.Get<bool>(OsuSetting.CustomUIAccentEnabled));
            AddStep("restore default accent hue", () => config.GetBindable<float>(OsuSetting.CustomUIAccentHue).SetDefault());
        }

        [Test]
        public void AccentValuesPersistAcrossToggle()
        {
            AddStep("store accent hue, then turn separate accent off", () =>
            {
                config.SetValue(OsuSetting.CustomUIAccentEnabled, true);
                config.SetValue(OsuSetting.CustomUIAccentHue, 240f);
                config.SetValue(OsuSetting.CustomUIAccentEnabled, false);
            });
            AddAssert("stored hue survives with accent off", () => !config.Get<bool>(OsuSetting.CustomUIAccentEnabled)
                                                                   && config.Get<float>(OsuSetting.CustomUIAccentHue) == 240f);
            AddStep("turn separate accent on with a new hue", () =>
            {
                config.SetValue(OsuSetting.CustomUIAccentEnabled, true);
                config.SetValue(OsuSetting.CustomUIAccentHue, 123f);
            });
            AddAssert("configured values apply", () => config.Get<bool>(OsuSetting.CustomUIAccentEnabled)
                                                          && config.Get<float>(OsuSetting.CustomUIAccentHue) == 123f);
        }
    }
}
