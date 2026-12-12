// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays.Settings.Sections.General;

namespace osu.Game.Tests.Visual.Navigation
{
    public partial class TestSceneRitsuTwitchSettings : OsuGameTestScene
    {
        [Test]
        public void TestSettingsShowTwitchRequestsOff()
        {
            AddStep("open settings", () => Game.Settings.Show());
            AddUntilStep("twitch settings loaded", () => Game.Settings.ChildrenOfType<RitsuTwitchSettings>().SingleOrDefault()?.IsLoaded == true);
            AddUntilStep("nothing connected", () => Game.Settings.ChildrenOfType<RitsuTwitchSettings>().Single()
                                                        .ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == "Off."));
        }
    }
}
