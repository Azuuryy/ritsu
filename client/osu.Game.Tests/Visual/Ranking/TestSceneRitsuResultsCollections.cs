// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
using osu.Game.Online;
using osu.Game.Overlays;
using osu.Game.Screens;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Play;
using osu.Game.Screens.Ranking;
using osu.Game.Tests.Resources;
using osu.Game.Tests.Visual;
using osu.Game.Users;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Ranking
{
    [TestFixture]
    public partial class TestSceneRitsuResultsCollections : OsuManualInputManagerTestScene
    {
        [Cached]
        private OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Aquamarine);

        private readonly BeatmapInfo beatmap = new BeatmapInfo
        {
            OnlineID = 88,
            MD5Hash = "0123456789abcdef0123456789abcdef",
            DifficultyName = "Collections",
            Metadata = new BeatmapMetadata { Title = "Collections", Artist = "Ritsu" },
        };

        [Test]
        public void CollectionButtonOpensNewManager()
        {
            CollectionButton button = null!;
            DialogHost host = null!;

            AddStep("create classic collection button", () =>
            {
                host = new DialogHost();
                host.Add(button = new CollectionButton(beatmap)
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                });
                Child = host;
            });

            AddStep("click collection button", () =>
            {
                InputManager.MoveMouseTo(button);
                InputManager.Click(MouseButton.Left);
            });

            AddAssert("new manager is shown", () => host.Dialog.State.Value == Visibility.Visible);
            AddAssert("new manager targets the beatmap", () => host.Dialog.Target.Value?.DifficultyHash == beatmap.MD5Hash);
            AddAssert("no legacy collection popover", () => !this.ChildrenOfType<CollectionPopover>().Any());
        }

        [Test]
        public void V2PanelHasNoTopCollectionButton()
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
            AddAssert("panel has no collection button", () => !this.ChildrenOfType<V2ResultsPanel>().Single().ChildrenOfType<CollectionButton>().Any());
        }

        [Test]
        public void V2FooterHasCollectionModule()
        {
            V2ResultsFooter footer = null!;
            DialogHost host = null!;

            AddStep("create footer", () =>
            {
                host = new DialogHost();
                host.Add(footer = new V2ResultsFooter
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    Score = TestResources.CreateTestScoreInfo(beatmap),
                    SimulateAction = () => { },
                });
                Child = host;
            });

            AddUntilStep("collections module loaded", () => footer.ChildrenOfType<ScreenFooterButton>().Any(b => b.Name == "Collections"));

            AddStep("click collections module", () =>
            {
                InputManager.MoveMouseTo(footer.ChildrenOfType<ScreenFooterButton>().Single(b => b.Name == "Collections"));
                InputManager.Click(MouseButton.Left);
            });

            AddAssert("new manager is shown", () => host.Dialog.State.Value == Visibility.Visible);
            AddAssert("new manager targets the score's beatmap", () => host.Dialog.Target.Value?.DifficultyHash == beatmap.MD5Hash);
        }

        private partial class DialogHost : PopoverContainer
        {
            [Cached]
            public readonly ManageCollectionsDialog Dialog = new ManageCollectionsDialog { UseFolderBrowser = false };

            public DialogHost()
            {
                RelativeSizeAxes = Axes.Both;
                AddInternal(Dialog);
            }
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
