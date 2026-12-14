// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
using osuTK;

namespace osu.Game.Tests.Visual.UserInterface
{
    public partial class TestSceneRitsuAspectLock : OsuTestScene
    {
        private ScalingContainer scaling = null!;
        private Box content = null!;

        [TestCase(1920, 1080, true)]
        [TestCase(1600, 900, true)]
        [TestCase(1920, 1200, false)]
        public void TestStableLockFillsANearlyMatchingScreen(int width, int height, bool filled)
        {
            AddStep("a screen with the stable lock", () =>
            {
                Child = new Container
                {
                    Scale = new Vector2(0.3f),
                    Size = new Vector2(width, height),
                    Child = scaling = new ScalingContainer(ScalingMode.Everything) { Child = content = new Box { RelativeSizeAxes = Axes.Both } },
                };
                scaling.SetForcedAspectRatio(1366f / 768f);
            });
            AddWaitStep("let it settle", 30);
            AddAssert("its height", () => content.ScreenSpaceDrawQuad.Height >= scaling.ScreenSpaceDrawQuad.Height - 0.01f, () => Is.EqualTo(filled));
        }
    }
}
