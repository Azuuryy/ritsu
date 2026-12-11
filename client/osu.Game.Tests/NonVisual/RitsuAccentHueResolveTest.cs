// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Screens.Footer;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuAccentHueResolveTest
    {
        [TestCase(CustomUiHueScope.Menu)]
        [TestCase(CustomUiHueScope.Overlays)]
        [TestCase(CustomUiHueScope.SettingsPanel)]
        public void AccentAppliesEvenIfUnlockFlagIsFalse(CustomUiHueScope scope)
        {
            using var storage = new TemporaryNativeStorage("ritsu-accent-hue");
            using var config = new OsuConfigManager(storage);

            config.SetValue(OsuSetting.CustomUIHueEnabled, true);
            config.SetValue(OsuSetting.CustomUIAccentEnabled, true);
            config.SetValue(OsuSetting.CustomUIAccentHue, 200f);
            config.SetValue(OsuSetting.CustomUIAccentUnlocked, false);
            config.SetValue(OsuSetting.CustomUIHueApplyToMenu, true);
            config.SetValue(OsuSetting.CustomUIHueApplyToOverlays, true);
            config.SetValue(OsuSetting.CustomUIHueApplyToSettingsPanel, true);

            var (hue, hasOverride) = CustomUiHueHelper.ResolveAccentHue(config, 30, scope);

            Assert.That(hue, Is.EqualTo(200));
            Assert.That(hasOverride, Is.True);
        }

        [Test]
        public void FooterAccentIgnoresUnlockFlag()
        {
            Assert.That(ScreenFooter.IsFooterAccentActive(hueEnabled: true, applyToMenu: true, accentEnabled: true), Is.True);
        }

        [Test]
        public void AccentIsIgnoredWhenSeparateAccentIsOff()
        {
            using var storage = new TemporaryNativeStorage("ritsu-accent-hue");
            using var config = new OsuConfigManager(storage);

            config.SetValue(OsuSetting.CustomUIHueEnabled, true);
            config.SetValue(OsuSetting.CustomUIAccentEnabled, false);
            config.SetValue(OsuSetting.CustomUIAccentHue, 200f);
            config.SetValue(OsuSetting.CustomUIAccentUnlocked, false);
            config.SetValue(OsuSetting.CustomUIHueApplyToMenu, true);

            var (hue, hasOverride) = CustomUiHueHelper.ResolveAccentHue(config, 30, CustomUiHueScope.Menu);

            Assert.That(hue, Is.EqualTo(30));
            Assert.That(hasOverride, Is.False);
        }
    }
}
