// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Framework.Timing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.UI;
using osu.Game.Tests.Visual;

namespace osu.Game.Tests.Visual.Gameplay
{
    [HeadlessTest]
    public partial class TestSceneRitsuHitObjectOrder : OsuTestScene
    {
        private HitObjectContainer container = null!;
        private HitCircle first = null!;
        private HitCircle second = null!;
        private DrawableHitCircle secondDrawable = null!;

        [Test]
        public void TestCachedOrderFollowsChanges()
        {
            AddStep("create", () =>
            {
                Child = container = new HitObjectContainer
                {
                    // late enough for both circles to have appeared, early enough for none to have expired.
                    Clock = new FramedClock(new ManualClock { CurrentTime = 1000 }),
                };

                container.Add(createDrawable(first = createCircle(1000)));
                container.Add(secondDrawable = createDrawable(second = createCircle(2000)));
            });

            AddUntilStep("both alive", () => container.AliveObjects.Count() == 2);
            assertOrder(() => new[] { first, second });

            AddStep("move first after second", () => first.StartTime = 2100);
            assertOrder(() => new[] { second, first });

            AddStep("remove second", () => container.Remove(secondDrawable));
            AddUntilStep("one alive", () => container.AliveObjects.Count() == 1);
            assertOrder(() => new[] { first });

            AddStep("add an earlier one", () => container.Add(createDrawable(second = createCircle(500))));
            AddUntilStep("both alive", () => container.AliveObjects.Count() == 2);
            assertOrder(() => new[] { second, first });
        }

        private void assertOrder(System.Func<HitCircle[]> expected)
        {
            AddAssert("alive objects in order", () => container.AliveObjects.Select(d => d.HitObject).SequenceEqual(expected()));
            AddAssert("objects in order", () => container.Objects.Select(d => d.HitObject).SequenceEqual(expected()));
        }

        private static HitCircle createCircle(double startTime)
        {
            var circle = new HitCircle { StartTime = startTime };
            circle.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            return circle;
        }

        private static DrawableHitCircle createDrawable(HitCircle circle) => new DrawableHitCircle(circle);
    }
}
