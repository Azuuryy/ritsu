// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Overlays;
using osu.Game.Screens;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.Play;
using osu.Game.Screens.Select;
using osu.Game.Tests.Resources;
using osu.Game.Tests.Visual;
using osu.Game.Users;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Ranking
{
    [TestFixture]
    public partial class TestSceneRitsuResultsButtons : OsuManualInputManagerTestScene
    {
        [Cached]
        private OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Aquamarine);

        [Test]
        public void SimulateButtonsShareOneIcon()
        {
            FooterButtonSimulate songSelectButton = null!;
            V2ResultsFooter resultsFooter = null!;

            AddStep("create both simulate buttons", () => Child = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    songSelectButton = new FooterButtonSimulate
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.TopLeft,
                        Size = new Vector2(120, 50),
                    },
                    resultsFooter = new V2ResultsFooter
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        Score = TestResources.CreateTestScoreInfo(),
                        SimulateAction = () => { },
                    },
                },
            });

            AddAssert("song select simulate uses the calculator icon", () =>
                songSelectButton.ChildrenOfType<SpriteIcon>().First().Icon.Icon == FontAwesome.Solid.Calculator.Icon);
            AddAssert("results simulate uses the calculator icon", () =>
                resultsFooter.ChildrenOfType<ScreenFooterButton>().Single(b => b.Name == "Simulate score").ChildrenOfType<SpriteIcon>().First().Icon.Icon
                == FontAwesome.Solid.Calculator.Icon);
        }

        [Test]
        public void ResultsHasNoMoreInfoButton()
        {
            ResultsScreen screen = null!;

            AddStep("open results in Modern V2", () =>
            {
                var config = Dependencies.Get<OsuConfigManager>();
                config.SetValue(OsuSetting.UseV2ResultsScreen, true);
                config.SetValue(OsuSetting.ToriiStableResults, false);

                Child = new ResultsContainer(screen = new SoloResultsScreen(TestResources.CreateTestScoreInfo())
                {
                    IsLocalPlay = true,
                });
            });

            AddUntilStep("panel loaded", () => this.ChildrenOfType<V2ResultsPanel>().Any());

            AddAssert("no footer button says More info", () => !this.ChildrenOfType<ScreenFooterButton>()
                                                                   .Any(b => b.Text.ToString() == ResultsScreenStrings.MoreInfo.ToString()));
            AddAssert("no inline show score details button", () => !this.ChildrenOfType<Drawable>().Any(d => d.Name == "Show score details"));
        }

        [Test]
        public void DetailsStillReachable()
        {
            ResultsScreen screen = null!;

            AddStep("open results in Modern V2", () =>
            {
                var config = Dependencies.Get<OsuConfigManager>();
                config.SetValue(OsuSetting.UseV2ResultsScreen, true);
                config.SetValue(OsuSetting.ToriiStableResults, false);

                Child = new ResultsContainer(screen = new SoloResultsScreen(TestResources.CreateTestScoreInfo())
                {
                    IsLocalPlay = true,
                });
            });

            AddUntilStep("panel loaded", () => this.ChildrenOfType<V2ResultsPanel>().Any());
            AddAssert("details hidden initially", () => !screen.V2DetailsVisible.Value);

            AddStep("click accuracy circle", () =>
            {
                InputManager.MoveMouseTo(this.ChildrenOfType<V2ResultsPanel>().Single().ChildrenOfType<Drawable>().First(d => d.Name == "Accuracy circle"));
                InputManager.Click(MouseButton.Left);
            });

            AddAssert("details shown", () => screen.V2DetailsVisible.Value);
        }

        private partial class ResultsContainer : Container
        {
            [Cached(typeof(Player))]
            public readonly Player Player = new TestPlayer();

            [Cached(typeof(UserStatisticsWatcher))]
            public readonly UserStatisticsWatcher UserStatisticsWatcher;

            public ResultsContainer(IScreen screen)
            {
                RelativeSizeAxes = Axes.Both;
                OsuScreenStack stack;

                InternalChildren = new Drawable[]
                {
                    UserStatisticsWatcher = new UserStatisticsWatcher(new LocalUserStatisticsProvider()),
                    stack = new OsuScreenStack
                    {
                        RelativeSizeAxes = Axes.Both,
                    }
                };

                stack.Push(screen);
            }
        }
    }
}
