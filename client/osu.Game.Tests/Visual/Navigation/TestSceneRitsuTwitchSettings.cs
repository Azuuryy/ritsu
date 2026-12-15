// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Settings.Sections.Twitch;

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
            // Loading the sections runs a search with an empty term, which must not bring back the other buttons.
            AddAssert("only the current state's buttons", () => Game.Settings.ChildrenOfType<RitsuTwitchSettings>().Single()
                                                                   .ChildrenOfType<RoundedButton>()
                                                                   .Where(button => button.Parent!.IsPresent && button.IsPresent)
                                                                   .Select(button => button.Text.ToString()),
                () => Is.SubsetOf(new[] { "Connect Twitch" }));
        }
    }
}
