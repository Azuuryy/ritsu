// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Framework.Utils;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics.Sprites;
using osu.Game.Online.Leaderboards;
using osu.Game.Overlays;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Overlays.Toolbar;
using osu.Game.Rulesets;
using osu.Game.Screens.InterfaceWorkshop;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Filter;
using osu.Game.Skinning.Interfaces;
using osu.Game.Online;
using osu.Game.Tests.Resources;
using osu.Game.Tests.Visual.Online;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>Ritsu: trying the Play menu preview in the Interface Workshop (part 2b).</summary>
    public partial class TestSceneInterfaceWorkshopTestMode : ScreenTestScene
    {
        [Cached(typeof(INotificationOverlay))]
        private readonly INotificationOverlay notifications = new NotificationOverlay();

        [Cached]
        private readonly LeaderboardManager leaderboards = new LeaderboardManager();

        [Cached(typeof(LocalUserStatisticsProvider))]
        private readonly TestSceneUserPanel.TestUserStatisticsProvider statisticsProvider = new TestSceneUserPanel.TestUserStatisticsProvider();

        [Cached(typeof(BeatmapStore))]
        private readonly RealmDetachedBeatmapStore beatmapStore = new RealmDetachedBeatmapStore();

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved]
        private osu.Framework.Platform.Storage storage { get; set; } = null!;

        [Resolved]
        private osu.Game.Library.RitsuLibrary library { get; set; } = null!;

        [Resolved]
        private osu.Framework.Audio.AudioManager audio { get; set; } = null!;

        private InterfaceWorkshopScreen screen = null!;

        private WorkshopSongSelectPreview tried => screen.Editor!.Preview;

        private Screens.Select.SongSelect preview => tried.SongSelect;

        [BackgroundDependencyLoader]
        private void load()
        {
            Add(leaderboards);
            Add(beatmapStore);
            Add((Drawable)notifications);
        }

        public override void SetUpSteps()
        {
            // A failed test skips its tear down: its unsaved changes would hold the screen open.
            dropUnsavedChanges();
            base.SetUpSteps();

            AddStep("leave room for the bar", () => Stack.Padding = new MarginPadding { Top = Toolbar.HEIGHT });
            AddStep("import two beatmaps", () =>
            {
                for (int i = 0; i < 2; i++)
                    beatmaps.Import(TestResources.CreateTestBeatmapSetInfo(3, rulesets.AvailableRulesets.Take(1).ToArray()));
            });
            AddStep("open the interface workshop", () => LoadScreen(screen = new InterfaceWorkshopScreen()));
            AddUntilStep("the preview is ready", () => screen.IsCurrentScreen() && screen.Editor?.Session is { ReloadPending: false }
                                                       && tried.ChildrenOfType<RitsuMainComponent>().Any() && panels().Length > 0);
        }

        // As the game does (OsuGame), the current screen may handle Back itself.
        protected override void BackButtonPressed()
        {
            if (Stack.CurrentScreen is Screens.OsuScreen current && current.OnBackButton())
                return;

            base.BackButtonPressed();
        }

        public override void TearDownSteps()
        {
            dropUnsavedChanges();
            base.TearDownSteps();
        }

        private void dropUnsavedChanges() => AddStep("drop unsaved changes", () =>
        {
            if (screen?.IsCurrentScreen() == true)
                screen.Editor?.Discard();

            DialogOverlay.CurrentDialog?.Hide();
        });

        private Panel[] panels() => tried.ChildrenOfType<BeatmapCarousel>().Single().ChildrenOfType<Panel>()
                                         .Where(p => p.IsPresent && p.Item != null).ToArray();

        private FilterControl filter => tried.ChildrenOfType<FilterControl>().Single();

        private void startTesting() => AddStep("start test mode", () => screen.Editor!.Testing.Value = true);

        private void clickPanel(MouseButton button) => AddStep($"{button} click another panel", () =>
        {
            var panel = panels().First(p => !p.Selected.Value && filter.ScreenSpaceDrawQuad.AABBFloat.Bottom < p.ScreenSpaceDrawQuad.Centre.Y
                                            && p.ScreenSpaceDrawQuad.Centre.Y < Stack.ScreenSpaceDrawQuad.AABBFloat.Bottom - 100);
            InputManager.MoveMouseTo(panel.ScreenSpaceDrawQuad.Centre);
            InputManager.Click(button);
        });

        private bool anyInput(Drawable d) => InputManager.PositionalInputQueue.Contains(d) || InputManager.NonPositionalInputQueue.Contains(d);

        [Test]
        public void ElementsAreCalledByTheirComponentName()
        {
            AddUntilStep("the outlines are named", () => screen.Editor!.ChildrenOfType<SkinBlueprint>()
                                                                        .Select(blueprint => blueprint.ChildrenOfType<OsuSpriteText>().First().Text.ToString())
                                                                        .ToArray(),
                () => Does.Contain("Top bar").And.Contain("Search").And.Not.Contain(nameof(RitsuMainComponent)));
        }

        [Test]
        public void PreviewShowsItsScreenAsTheGameWould()
        {
            float pixelsPerUnit(Drawable d) => d.ScreenSpaceDrawQuad.Width / d.DrawWidth;

            AddWaitStep("let the preview settle", 5);
            AddAssert("the logo is scaled with the screen", () => pixelsPerUnit(tried.LogoHolder), () => Is.EqualTo(pixelsPerUnit(tried.StackFooter)).Within(0.001f));
            AddAssert("the background reaches behind the top bar", () => tried.ScreenStack.BackgroundTopExtension, () => Is.EqualTo(tried.ScreenStack.Padding.Top));
            AddAssert("what is outside the screen is dimmed", () =>
            {
                var area = tried.ScreenSpaceDrawQuad.AABBFloat;
                var sides = screen.Editor!.Surround.Shades.Select(s => s.ScreenSpaceDrawQuad.AABBFloat).ToArray();

                // One shade against each edge of the screen, above, below, left and right.
                return Precision.AlmostEquals(sides[0].Bottom, area.Top, 1)
                       && Precision.AlmostEquals(sides[1].Top, area.Bottom, 1)
                       && Precision.AlmostEquals(sides[2].Right, area.Left, 1)
                       && Precision.AlmostEquals(sides[3].Left, area.Right, 1);
            });
        }

        [Test]
        public void OffTakesNoInput()
        {
            AddStep("hover the list", () => InputManager.MoveMouseTo(tried.ChildrenOfType<BeatmapCarousel>().Single()));
            AddAssert("nothing of the preview takes input", () => tried.ChildrenOfType<Drawable>().Any(anyInput), () => Is.False);
            startTesting();
            AddUntilStep("the list takes input", () => anyInput(tried.ChildrenOfType<BeatmapCarousel>().Single()));
            AddAssert("the screen itself does not", () => anyInput(preview), () => Is.False);
            AddAssert("the footer does not", () => tried.StackFooter.ChildrenOfType<Drawable>().Any(anyInput), () => Is.False);
            AddStep("stop", () => screen.Editor!.Testing.Value = false);
            AddAssert("nothing again", () => string.Join(", ", tried.ChildrenOfType<Drawable>().Where(anyInput).Select(d => d.GetType().Name)), () => Is.Empty);
        }

        [Test]
        public void ClickSelectsInThePreviewOnly()
        {
            WorkingBeatmap game = null!;
            BeatmapInfo before = null!;

            startTesting();
            AddStep("note both selections", () =>
            {
                game = Beatmap.Value;
                before = preview.Beatmap.Value.BeatmapInfo;
            });
            clickPanel(MouseButton.Left);
            AddUntilStep("the preview selects another map", () => preview.Beatmap.Value.BeatmapInfo.ID, () => Is.Not.EqualTo(before.ID));
            AddAssert("the game's map is unchanged", () => Beatmap.Value, () => Is.SameAs(game));
        }

        [Test]
        public void SearchAndSortWork()
        {
            SortMode gameSort = default;

            startTesting();
            AddStep("note the game's sort", () => gameSort = config.Get<SortMode>(OsuSetting.SongSelectSortingMode));
            AddUntilStep("the search box has focus", () => InputManager.FocusedDrawable is osu.Game.Graphics.UserInterface.FocusedTextBox box && box.FindClosestParent<FilterControl.SongSelectSearchTextBox>() != null);
            // Typed characters come from the text input source, which tests do not drive: the box is filled, and an editing key shortens it.
            AddStep("fill the box", () => filter.ChildrenOfType<FilterControl.SongSelectSearchTextBox>().Single().Current.Value = "zz");
            AddStep("erase one", () => InputManager.Key(Key.BackSpace));
            AddUntilStep("editing keys work", () => filter.ChildrenOfType<FilterControl.SongSelectSearchTextBox>().Single().Current.Value, () => Is.EqualTo("z"));
            AddStep("open the sort dropdown", () =>
            {
                InputManager.MoveMouseTo(sortDropdown().ChildrenOfType<osu.Framework.Graphics.UserInterface.DropdownHeader>().Single());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("its items take the mouse", () =>
            {
                var item = sortDropdown().ChildrenOfType<osu.Framework.Graphics.UserInterface.Menu.DrawableMenuItem>().FirstOrDefault(i => i.IsPresent);
                if (item == null) return false;

                InputManager.MoveMouseTo(item);
                return InputManager.PositionalInputQueue.Contains(item);
            });
            AddAssert("the game's sort is unchanged", () => config.Get<SortMode>(OsuSetting.SongSelectSortingMode), () => Is.EqualTo(gameSort));
        }

        private Drawable sortDropdown() => filter.ChildrenOfType<osu.Game.Graphics.UserInterfaceV2.ShearedDropdown<SortMode>>().Single();

        [Test]
        public void GameSettingsUnchanged()
        {
            string before = null!;

            string settings() => string.Join(';',
                config.Get<SortMode>(OsuSetting.SongSelectSortingMode),
                config.Get<GroupMode>(OsuSetting.SongSelectGroupMode),
                config.Get<string>(OsuSetting.SongSelectCollectionFilter),
                config.Get<bool>(OsuSetting.ShowConvertedBeatmaps),
                config.Get<BeatmapDetailTab>(OsuSetting.BeatmapDetailTab),
                config.Get<bool>(OsuSetting.BeatmapDetailModsFilter));

            startTesting();
            AddStep("note the game's settings", () => before = settings());
            AddStep("sort, group and convert in the preview", () =>
            {
                filter.ChildrenOfType<osu.Game.Graphics.UserInterfaceV2.ShearedDropdown<SortMode>>().Single().Current.Value = SortMode.Length;
                var converted = filter.ChildrenOfType<osu.Game.Graphics.UserInterface.ShearedToggleButton>().First();
                converted.Active.Value = !converted.Active.Value;
                var tabs = tried.ChildrenOfType<BeatmapDetailsArea.Header>().Single();
                InputManager.MoveMouseTo(tabs.ChildrenOfType<osu.Framework.Graphics.UserInterface.TabItem>().Last());
                InputManager.Click(MouseButton.Left);
            });
            AddWaitStep("let it settle", 5);
            AddAssert("the game's settings are unchanged", settings, () => Is.EqualTo(before));
        }

        [Test]
        public void EnterAndDeleteDoNothing()
        {
            int count = 0;

            startTesting();
            AddStep("count the maps", () => count = beatmaps.GetAllUsableBeatmapSets().Count);
            AddStep("press enter, delete, shift delete and F keys", () =>
            {
                InputManager.Key(Key.Enter);
                InputManager.Key(Key.Delete);
                InputManager.PressKey(Key.ShiftLeft);
                InputManager.Key(Key.Delete);
                InputManager.ReleaseKey(Key.ShiftLeft);
                InputManager.Key(Key.F1);
                InputManager.Key(Key.F2);
                InputManager.Key(Key.F3);
            });
            AddWaitStep("let it act", 5);
            AddAssert("no dialog", () => DialogOverlay.CurrentDialog, () => Is.Null);
            AddAssert("the maps are all there", () => beatmaps.GetAllUsableBeatmapSets().Count, () => Is.EqualTo(count));
            AddAssert("the workshop stays", () => screen.IsCurrentScreen() && preview.IsCurrentScreen());
        }

        private Screens.Select.Stable.StableCarouselPanel[] stablePanels() => tried.ChildrenOfType<BeatmapCarousel>().Single()
                                                                                  .ChildrenOfType<Screens.Select.Stable.StableCarouselPanel>()
                                                                                  .Where(p => p.IsPresent && p.Item != null).ToArray();

        private void showStableList()
        {
            AddStep("the stable list", () => Assert.That(screen.Editor!.SetVersion(RitsuSongSelectComponents.BEATMAP_LIST, RitsuComponentVersion.Stable)));
            AddUntilStep("its panels are shown", () => stablePanels().Length, () => Is.GreaterThan(0));
        }

        private void clickStablePanel(MouseButton button) => AddStep($"{button} click a stable panel", () =>
        {
            var panel = stablePanels().First(p => !p.Selected.Value && !p.Expanded.Value && p.ScreenSpaceDrawQuad.Centre.Y > filter.ScreenSpaceDrawQuad.AABBFloat.Bottom
                                                                     && p.ScreenSpaceDrawQuad.Centre.Y < Stack.ScreenSpaceDrawQuad.AABBFloat.Bottom - 100);
            InputManager.MoveMouseTo(panel.ScreenSpaceDrawQuad.Centre);
            InputManager.Click(button);
        });

        [Test]
        public void StableStartingPointShowsStableList()
        {
            AddStep("start from stable", () => Assert.That(screen.Editor!.SetStartingPoint(RitsuComponentVersion.Stable)));
            AddUntilStep("the list is stable, on the right of the screen", () =>
            {
                var shown = stablePanels();
                return shown.Length > 0 && shown.All(p => p.ScreenSpaceDrawQuad.Centre.X > Stack.ScreenSpaceDrawQuad.Centre.X);
            });
        }

        [Test]
        public void ListVersionsKeepTheSelection()
        {
            osu.Game.Beatmaps.BeatmapInfo? selected = null;
            BeatmapCarousel carousel() => tried.ChildrenOfType<BeatmapCarousel>().Single();

            AddUntilStep("something is selected", () => (selected = carousel().CurrentBeatmap) != null);
            showStableList();
            AddAssert("still selected", () => carousel().CurrentBeatmap, () => Is.EqualTo(selected));
            AddStep("lazer again", () => screen.Editor!.SetVersion(RitsuSongSelectComponents.BEATMAP_LIST, RitsuComponentVersion.Lazer));
            AddUntilStep("lazer panels", () => panels().Length, () => Is.GreaterThan(0));
            AddAssert("still selected", () => carousel().CurrentBeatmap, () => Is.EqualTo(selected));
        }

        [Test]
        public void StableListCanBeTried()
        {
            osu.Game.Beatmaps.BeatmapInfo? selected = null;
            BeatmapCarousel carousel() => tried.ChildrenOfType<BeatmapCarousel>().Single();

            showStableList();
            startTesting();
            AddWaitStep("let the panels settle", 10);
            AddStep("note the selection", () => selected = carousel().CurrentBeatmap);
            clickStablePanel(MouseButton.Right);
            AddWaitStep("let it act", 5);
            AddAssert("no menu", () => this.ChildrenOfType<osu.Game.Graphics.UserInterface.OsuContextMenu>()
                                           .Any(m => m.State == osu.Framework.Graphics.UserInterface.MenuState.Open), () => Is.False);
            clickStablePanel(MouseButton.Left);
            AddUntilStep("a click selects", () => carousel().CurrentBeatmap, () => Is.Not.EqualTo(selected));

            AddStep("search nothing", () => filter.Search("nothing matches this"));
            AddUntilStep("nothing is listed", () => stablePanels().Length, () => Is.Zero);
            AddAssert("and no message covers the list", () => tried.ChildrenOfType<NoResultsPlaceholder>().Single().State.Value,
                () => Is.EqualTo(osu.Framework.Graphics.Containers.Visibility.Hidden));
            AddStep("clear the search", () => filter.Search(string.Empty));
            AddUntilStep("the panels come back", () => stablePanels().Length, () => Is.GreaterThan(0));
        }

        [Test]
        public void RightClickOpensNoMenu()
        {
            startTesting();
            clickPanel(MouseButton.Right);
            AddWaitStep("let it act", 5);
            AddAssert("no menu", () => this.ChildrenOfType<osu.Game.Graphics.UserInterface.OsuContextMenu>()
                                           .Any(m => m.State == osu.Framework.Graphics.UserInterface.MenuState.Open), () => Is.False);
        }

        [Test]
        public void ScoresAndLinksTakeNoInput()
        {
            startTesting();
            AddUntilStep("the list takes input", () => anyInput(tried.ChildrenOfType<BeatmapCarousel>().Single()));
            AddAssert("the title and details do not", () => tried.ChildrenOfType<BeatmapTitleWedge>().SelectMany(w => w.ChildrenOfType<Drawable>())
                                                                .Concat(tried.ChildrenOfType<BeatmapMetadataWedge>().SelectMany(w => w.ChildrenOfType<Drawable>()))
                                                                .Any(anyInput), () => Is.False);
        }

        [Test]
        public void DropdownPicksAreNotRecorded()
        {
            int changes = 0;
            void count() => changes++;

            startTesting();
            AddStep("watch the library", () => library.Changed += count);
            AddStep("open the sort list", () =>
            {
                InputManager.MoveMouseTo(sortDropdown().ChildrenOfType<osu.Framework.Graphics.UserInterface.DropdownHeader>().Single());
                InputManager.Click(MouseButton.Left);
            });
            AddStep("pick with the keyboard", () =>
            {
                InputManager.Key(Key.Down);
                InputManager.Key(Key.Enter);
            });
            AddStep("open it again and click a choice", () =>
            {
                InputManager.MoveMouseTo(sortDropdown().ChildrenOfType<osu.Framework.Graphics.UserInterface.DropdownHeader>().Single());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("the choice takes the mouse", () =>
            {
                var item = sortDropdown().ChildrenOfType<osu.Framework.Graphics.UserInterface.Menu.DrawableMenuItem>().LastOrDefault(i => i.IsPresent);
                if (item == null) return false;

                InputManager.MoveMouseTo(item);
                return InputManager.PositionalInputQueue.Contains(item);
            });
            AddStep("click it", () => InputManager.Click(MouseButton.Left));
            AddWaitStep("let it save", 5);
            AddAssert("the library is untouched", () => changes, () => Is.Zero);
            AddStep("stop watching", () => library.Changed -= count);
        }

        [Test]
        public void VolumeAndDroppedFilesAreLeftAlone()
        {
            double volume = 0;

            AddAssert("a drop is imported as usual while editing", () => screen.HandleDroppedFile("a.osz"), () => Is.False);
            startTesting();
            AddAssert("a drop is ignored while testing", () => screen.HandleDroppedFile("a.osz"), () => Is.True);
            AddStep("note the volume", () => volume = audio.Volume.Value);
            AddStep("alt scroll over the preview", () =>
            {
                InputManager.MoveMouseTo(tried);
                InputManager.PressKey(Key.AltLeft);
                InputManager.ScrollVerticalBy(-3);
                InputManager.ReleaseKey(Key.AltLeft);
            });
            AddStep("ctrl F4", () =>
            {
                InputManager.PressKey(Key.ControlLeft);
                InputManager.Key(Key.F4);
                InputManager.ReleaseKey(Key.ControlLeft);
            });
            AddWaitStep("let it act", 5);
            AddAssert("the volume is unchanged", () => audio.Volume.Value, () => Is.EqualTo(volume));
            AddAssert("no full preview", () => screen.FullPreview.Value, () => Is.False);
        }

        [Test]
        public void SearchesAreNotRemembered()
        {
            string history() => storage.Exists("ritsu/search-history.json") ? System.IO.File.ReadAllText(storage.GetFullPath("ritsu/search-history.json")) : string.Empty;
            string before = null!;

            startTesting();
            AddStep("note the history", () => before = history());
            AddStep("search", () => filter.ChildrenOfType<FilterControl.SongSelectSearchTextBox>().Single().Current.Value = "remember me");
            AddWaitStep("past the history delay", 30);
            AddAssert("the history is unchanged", history, () => Is.EqualTo(before));
        }

        [Test]
        public void TheStableScreenCanBeTriedToo()
        {
            BeatmapInfo before = null!;

            AddStep("pick the stable starting point", () => screen.Panel.StartingPoint!.OptionFor(RitsuComponentVersion.Stable).TriggerClick());
            AddUntilStep("the stable top is shown", () => tried.ChildrenOfType<LegacySongSelectTop>().Any(t => t.IsPresent));
            startTesting();
            AddStep("note the selection", () => before = preview.Beatmap.Value.BeatmapInfo);
            AddUntilStep("the list takes input", () => anyInput(tried.ChildrenOfType<BeatmapCarousel>().Single()));
            AddUntilStep("the stable group and sort lists take the mouse", () =>
            {
                var header = tried.ChildrenOfType<LegacySongSelectTop>().Single().ChildrenOfType<LegacyStableDropdown<SortMode>>().Single()
                                  .ChildrenOfType<osu.Framework.Graphics.UserInterface.DropdownHeader>().Single();
                InputManager.MoveMouseTo(header);
                return InputManager.PositionalInputQueue.Contains(header);
            });
            AddStep("click a map", () =>
            {
                var panel = stablePanels().First(p => !p.Selected.Value && !p.Expanded.Value && p.ScreenSpaceDrawQuad.Centre.Y > Stack.ScreenSpaceDrawQuad.AABBFloat.Centre.Y
                                                      && p.ScreenSpaceDrawQuad.Centre.Y < Stack.ScreenSpaceDrawQuad.AABBFloat.Bottom - 100);
                InputManager.MoveMouseTo(panel.ScreenSpaceDrawQuad.Centre);
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("the preview selects it", () => preview.Beatmap.Value.BeatmapInfo.ID, () => Is.Not.EqualTo(before.ID));
        }

        private void press(Key key) => AddStep($"press {key}", () => InputManager.Key(key));

        private bool testing => screen.TestMode.Value;

        [Test]
        public void F5StartsAndEscStops()
        {
            press(Key.F5);
            AddUntilStep("testing", () => testing && tried.TestMode.Value);
            press(Key.Escape);
            AddUntilStep("stopped", () => !testing && !tried.TestMode.Value);
            AddAssert("still in the workshop", () => screen.IsCurrentScreen());
        }

        [Test]
        public void NothingMovesWhileTesting()
        {
            press(Key.F5);
            AddStep("drag on the search box", () =>
            {
                InputManager.MoveMouseTo(filter);
                InputManager.PressButton(MouseButton.Left);
                InputManager.MoveMouseTo(filter.ScreenSpaceDrawQuad.Centre + new osuTK.Vector2(-120, 90));
                InputManager.ReleaseButton(MouseButton.Left);
            });
            AddAssert("nothing is selected", () => screen.Editor!.SelectedComponents, () => Is.Empty);
            AddAssert("the draft is unchanged", () => screen.Editor!.HasUnsavedChanges, () => Is.False);
        }

        [Test]
        public void EditingIsOffWhileTesting()
        {
            press(Key.F5);
            AddStep("try save, compare, reset and the library", () =>
            {
                InputManager.Key(Key.F2);
                InputManager.Key(Key.F3);
                InputManager.Key(Key.Tab);
            });
            AddAssert("nothing happened", () => !screen.Editor!.Comparing.Value && !screen.Editor.ShowLibrary.Value && !screen.Editor.HasUnsavedChanges);
        }

        [Test]
        public void BackStopsTestingBeforeLeaving()
        {
            press(Key.F5);
            AddStep("go back", () => Assert.That(screen.OnBackButton(), Is.True));
            AddAssert("stopped", () => testing, () => Is.False);
            AddAssert("still in the workshop", () => screen.IsCurrentScreen());
        }

        [Test]
        public void OtherCategoryStopsTesting()
        {
            press(Key.F5);
            AddStep("open the results category", () => screen.SelectedCategory.Value = InterfaceWorkshopCategory.Results);
            AddAssert("stopped", () => testing, () => Is.False);
            press(Key.F5);
            AddAssert("not started there", () => testing, () => Is.False);
        }

        [Test]
        public void WorksInFullPreview()
        {
            press(Key.F4);
            press(Key.F5);
            AddUntilStep("testing", () => testing);
            AddUntilStep("the list takes input", () => anyInput(tried.ChildrenOfType<BeatmapCarousel>().Single()));
            press(Key.Escape);
            AddUntilStep("stopped", () => !testing);
            AddAssert("still in the full preview", () => screen.FullPreview.Value);
            press(Key.Escape);
            AddUntilStep("back from the full preview", () => !screen.FullPreview.Value);
        }

        [Test]
        public void ManageCollectionsOpensNothing()
        {
            startTesting();
            AddStep("ask to manage collections", () => preview.ManageCollections());
            AddWaitStep("let it act", 5);
            AddAssert("no collection dialog", () => this.ChildrenOfType<osu.Game.Collections.ManageCollectionsDialog>()
                                                        .Any(d => d.State.Value == Visibility.Visible), () => Is.False);
        }
    }
}
