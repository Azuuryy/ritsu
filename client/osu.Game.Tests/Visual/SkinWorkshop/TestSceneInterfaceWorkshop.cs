// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using SixLabors.ImageSharp.PixelFormats;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Input;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Online.API;
using osu.Game.Online.Leaderboards;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.Containers;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Overlays.Notifications;
using osu.Game.Overlays.Toolbar;
using osu.Game.Rulesets;
using osu.Game.Screens.Footer;
using osu.Game.Screens.InterfaceWorkshop;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.Ranking.Arranged;
using osu.Game.Rulesets.UI;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Screens.Select;
using osu.Game.Skinning;
using osu.Game.Skinning.Components;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Select;
using osu.Game.Online;
using osu.Game.Tests.Resources;
using osu.Game.Tests.Visual.Online;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>Ritsu: the Interface Workshop and its Song Select category (part 1a).</summary>
    public partial class TestSceneInterfaceWorkshop : ScreenTestScene
    {
        [Cached(typeof(INotificationOverlay))]
        private readonly INotificationOverlay notifications = new NotificationOverlay();

        [Cached]
        private readonly LeaderboardManager leaderboards = new LeaderboardManager();

        // The preview's stable footer shows the player's card.
        [Cached(typeof(LocalUserStatisticsProvider))]
        private readonly TestSceneUserPanel.TestUserStatisticsProvider statisticsProvider = new TestSceneUserPanel.TestUserStatisticsProvider();

        // The game provides the beatmap store the carousel lists; the test brings its own.
        [Cached(typeof(BeatmapStore))]
        private readonly RealmDetachedBeatmapStore beatmapStore = new RealmDetachedBeatmapStore();

        [Resolved]
        private RitsuInterfaceLayoutSet interfaces { get; set; } = null!;

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        [Resolved]
        private osu.Framework.Platform.Storage storage { get; set; } = null!;

        private InterfaceWorkshopScreen screen = null!;

        private WorkshopSongSelectEditor editor => screen.Editor!;

        private RitsuInterfaceStore store => interfaces.SongSelect.Store;

        private Screens.Select.SongSelect preview => editor.Preview.SongSelect;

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

            AddStep("clear Song Select interfaces", () =>
            {
                Stack.Padding = new MarginPadding { Top = Toolbar.HEIGHT };
                foreach (var set in store.Sets.Sets.Where(s => !s.IsBuiltIn).ToList())
                    store.Delete(set.ID);
                store.ActiveID = RitsuBuiltInSets.LAZER;
                interfaces.SongSelect.Draft = null;
            });
            AddStep("import a beatmap", () => beatmaps.Import(TestResources.CreateTestBeatmapSetInfo(3, rulesets.AvailableRulesets.Take(1).ToArray())));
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

        [Test]
        public void SetsAreSharedBetweenWorkshops()
        {
            openWorkshop();
            AddStep("press New set", () => screen.Panel.Versions.NewVersionButton.TriggerClick());
            AddUntilStep("a player set is active", () => store.Sets.Active.IsBuiltIn, () => Is.False);
            AddAssert("gameplay uses the same active set", () => interfaces.Gameplay.Store.ActiveID, () => Is.EqualTo(store.ActiveID));
            AddAssert("both screens read one set store", () => interfaces.Gameplay.Store.Sets, () => Is.SameAs(store.Sets));
            AddUntilStep("the list marks it", () => screen.Panel.Versions.Rows.Single(r => r.IsActive).Set.ID, () => Is.EqualTo(store.ActiveID));
        }

        [Test]
        public void DeletingTheActiveSetActivatesLazer()
        {
            RitsuInterfaceSet mine = null!;

            AddStep("seed and activate a set", () =>
            {
                mine = store.Sets.Get(store.Sets.Edit(System.Guid.NewGuid().ToString(), s => s.Name = "Mine"))!;
                store.ActiveID = mine.ID;
            });
            openWorkshop();
            AddStep("delete it", () => screen.Editor!.Delete(mine));
            AddUntilStep("Lazer is active", () => store.ActiveID, () => Is.EqualTo(RitsuBuiltInSets.LAZER));
            AddUntilStep("the list follows", () => screen.Panel.Versions.Rows.Single(r => r.IsActive).Set.ID, () => Is.EqualTo(RitsuBuiltInSets.LAZER));
            AddUntilStep("the editor is ready again", () => screen.Editor?.Session is { ReloadPending: false });
        }

        private void openWorkshop()
        {
            AddStep("open the interface workshop", () => LoadScreen(screen = new InterfaceWorkshopScreen()));
            AddUntilStep("the editor is ready", () => screen.IsCurrentScreen() && screen.Editor?.Session is { ReloadPending: false }
                                                      && frames().Any());
        }

        private RitsuMainComponent[] frames() => editor.Preview.ChildrenOfType<RitsuMainComponent>().ToArray();

        private RitsuMainComponent frameOf(string id) => frames().Single(f => f.ComponentID.Value == id);

        private RitsuMainComponentSlot slot(string id) => preview.Slots[id];

        /// <summary>How far the shown version of a component is from where the screen puts it, in screen space.</summary>
        private Vector2 offsetOf(string id)
        {
            var s = slot(id);
            return s.DrawableOf(s.Version.Value)!.ScreenSpaceDrawQuad.AABBFloat.TopLeft - s.DefaultScreenBounds.TopLeft;
        }

        private int songSelectFiles() => storage.GetStorageForDirectory("ritsu/interfaces/sets").GetFiles(".").Count();

        [Test]
        public void OpensOnSongSelect()
        {
            openWorkshop();

            AddAssert("the category is Song Select", () => screen.SelectedCategory.Value, () => Is.EqualTo(InterfaceWorkshopCategory.SongSelect));
            AddAssert("the preview runs a workshop Song Select", () => editor.Preview.SongSelect.IsCurrentScreen());
            AddAssert("every component has a slot", () => RitsuSongSelectComponents.All.All(id => preview.Slots.ContainsKey(id)));
            AddAssert("each shown component has a frame", () => frames().Length, () => Is.EqualTo(preview.Slots.Values.Count(s => s.ShownByDefault.Value)));
        }

        [Test]
        public void CategoriesArePlayMenuAndResults()
        {
            openWorkshop();
            AddAssert("the categories", () => screen.CategoryRows.Select(r => r.ChildrenOfType<OsuSpriteText>().First().Text.ToString()),
                () => Is.EqualTo(new[] { "Play menu", "Results" }));
        }

        private void pickStartingPoint(RitsuComponentVersion version) => AddStep($"pick the {version} starting point",
            () => screen.Panel.StartingPoint!.OptionFor(version).TriggerClick());

        [Test]
        public void StartingPointSwitchesEveryMainComponent()
        {
            openWorkshop();
            AddAssert("starts from Lazer", () => editor.StartingPoint, () => Is.EqualTo(RitsuComponentVersion.Lazer));
            pickStartingPoint(RitsuComponentVersion.Stable);
            AddUntilStep("every component with a stable version is stable", () => frames().Where(f => RitsuSongSelectComponents.VersionsOf(f.ComponentID.Value).Contains(RitsuComponentVersion.Stable))
                                                                                         .All(f => f.Version.Value == RitsuComponentVersion.Stable));
            AddAssert("the draft starts from Stable", () => editor.StartingPoint, () => Is.EqualTo(RitsuComponentVersion.Stable));

            AddStep("undo once", () => InputManager.Keys(PlatformAction.Undo));
            AddUntilStep("every component is lazer again", () => frames().All(f => f.Version.Value == RitsuComponentVersion.Lazer));
            AddUntilStep("the draft starts from Lazer again", () => editor.StartingPoint, () => Is.EqualTo(RitsuComponentVersion.Lazer));
        }

        [Test]
        public void StartingPointIsSavedToTheSet()
        {
            openWorkshop();
            pickStartingPoint(RitsuComponentVersion.Stable);
            AddUntilStep("unsaved", () => editor.HasUnsavedChanges);
            AddStep("save", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("saved", () => !editor.HasUnsavedChanges);
            AddAssert("the active set starts from Stable", () => store.Sets.Active.PlayMenuStart, () => Is.EqualTo(RitsuComponentVersion.Stable));
            AddAssert("it is a copy of Lazer", () => store.Sets.Active.Name, () => Is.EqualTo("Lazer (copy)"));
            AddAssert("Lazer still starts from Lazer", () => store.Sets.Get(RitsuBuiltInSets.LAZER)!.PlayMenuStart, () => Is.EqualTo(RitsuComponentVersion.Lazer));
        }

        [Test]
        public void StartingPointReplacesTheLayoutAndUndoRestoresItAfterSave()
        {
            openWorkshop();
            AddStep("add a custom element", () => Assert.That(editor.Place(typeof(BigBlackBox)), Is.True));
            pickStartingPoint(RitsuComponentVersion.Stable);
            AddUntilStep("the custom element was removed", () => !editor.Preview.ChildrenOfType<BigBlackBox>().Any());
            AddStep("save the Stable starting point", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("the set was saved", () => store.Sets.Active.PlayMenuStart, () => Is.EqualTo(RitsuComponentVersion.Stable));
            AddStep("undo once", () => InputManager.Keys(PlatformAction.Undo));
            AddUntilStep("the previous starting point is restored", () => editor.StartingPoint, () => Is.EqualTo(RitsuComponentVersion.Lazer));
            AddUntilStep("the custom element is restored", () => editor.Preview.ChildrenOfType<BigBlackBox>().Any());
        }

        [Test]
        public void StartingPointLazerRemovesTheStableOnlyModsFrame()
        {
            openWorkshop();
            pickStartingPoint(RitsuComponentVersion.Stable);
            AddUntilStep("active mods has a frame", () => frames().Any(f => f.ComponentID.Value == RitsuSongSelectComponents.ACTIVE_MODS));
            pickStartingPoint(RitsuComponentVersion.Lazer);
            AddUntilStep("active mods has no frame", () => frames().All(f => f.ComponentID.Value != RitsuSongSelectComponents.ACTIVE_MODS));
        }

        [Test]
        public void ASetWithoutALayoutIsFramedAgainAfterAnother()
        {
            openWorkshop();
            int lazer = 0;
            AddUntilStep("the components have frames", () => driving(), () => Is.GreaterThan(0));
            AddStep("count Lazer's", () => lazer = driving());

            AddStep("select Stable", () => editor.Activate(store.Sets.Get(RitsuBuiltInSets.STABLE)!));
            AddUntilStep("Stable is framed, active mods too", () => driving(), () => Is.EqualTo(lazer + 1));

            AddStep("select Lazer", () => editor.Activate(store.Sets.Get(RitsuBuiltInSets.LAZER)!));
            AddUntilStep("Lazer is framed again", () => driving(), () => Is.EqualTo(lazer));
            AddWaitStep("let it settle", 10);
            AddAssert("its frames stay", () => driving(), () => Is.EqualTo(lazer));
            AddAssert("nothing to save", () => editor.HasUnsavedChanges, () => Is.False);

            int driving() => preview.ChildrenOfType<RitsuMainComponent>().Count(f => f.Slot != null);
        }

        [Test]
        public void NewSetInResultsWorksAfterSwitchingSets()
        {
            openWorkshop();
            AddStep("show Results", () => screen.SelectedCategory.Value = InterfaceWorkshopCategory.Results);
            AddUntilStep("the Play menu preview is hidden", () => !editor.IsPresent);
            AddStep("select g0v0", () => editor.Activate(store.Sets.Get(RitsuBuiltInSets.G0V0)!));
            AddStep("pick Legacy", () => screen.Results!.StyleSwitch.OptionFor(ResultsScreenStyle.Legacy).TriggerClick());
            AddStep("press New set", () => screen.Panel.Versions.NewVersionButton.TriggerClick());
            AddUntilStep("the new set is active with the draft style", () => !store.Sets.Active.IsBuiltIn && store.Sets.Active.Results == ResultsScreenStyle.Legacy);
            AddAssert("g0v0 still uses Modern V2", () => store.Sets.Get(RitsuBuiltInSets.G0V0)!.Results, () => Is.EqualTo(ResultsScreenStyle.V2));
        }

        [Test]
        public void ExternalSetSelectionPromptsBeforeLeavingTheResultsDraft()
        {
            openWorkshop();
            AddStep("show Results", () => screen.SelectedCategory.Value = InterfaceWorkshopCategory.Results);
            AddUntilStep("the results editor shows", () => screen.Results?.IsPresent == true);
            AddStep("pick Legacy", () => screen.Results!.StyleSwitch.OptionFor(ResultsScreenStyle.Legacy).TriggerClick());
            AddStep("request g0v0 from outside the workshop", () => store.Sets.RequestActivation(RitsuBuiltInSets.G0V0));
            AddUntilStep("the workshop asks about unsaved changes", () => DialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog { IsLoaded: true });
            AddAssert("Lazer is still active", () => store.ActiveID, () => Is.EqualTo(RitsuBuiltInSets.LAZER));
            AddStep("save Lazer's draft", () => DialogOverlay.CurrentDialog!.ChildrenOfType<PopupDialogOkButton>().Single().TriggerClick());
            AddUntilStep("g0v0 becomes active", () => store.ActiveID, () => Is.EqualTo(RitsuBuiltInSets.G0V0));
            AddAssert("the copy of Lazer contains the draft", () => store.Sets.Sets.Single(s => s.Name == "Lazer (copy)").Results, () => Is.EqualTo(ResultsScreenStyle.Legacy));
            AddAssert("g0v0 still uses Modern V2", () => store.Sets.Active.Results, () => Is.EqualTo(ResultsScreenStyle.V2));
        }

        [Test]
        public void ResultsStyleOnABuiltInSetSavesACopy()
        {
            openWorkshop();
            AddStep("show Results", () => screen.SelectedCategory.Value = InterfaceWorkshopCategory.Results);
            AddUntilStep("the results editor shows", () => screen.Results?.IsPresent == true);
            AddAssert("the style is Default", () => screen.Results!.Style.Value, () => Is.EqualTo(ResultsScreenStyle.Default));

            AddStep("pick Legacy", () => screen.Results!.StyleSwitch.OptionFor(ResultsScreenStyle.Legacy).TriggerClick());
            AddAssert("unsaved", () => editor.HasUnsavedChanges);
            AddAssert("nothing switched yet", () => store.ActiveID, () => Is.EqualTo(RitsuBuiltInSets.LAZER));
            AddStep("discard", () => editor.Discard());
            AddAssert("no set was made", () => store.Sets.Sets.All(s => s.IsBuiltIn));
            AddAssert("the style is Default again", () => screen.Results!.Style.Value, () => Is.EqualTo(ResultsScreenStyle.Default));

            AddStep("pick Legacy", () => screen.Results!.StyleSwitch.OptionFor(ResultsScreenStyle.Legacy).TriggerClick());
            AddStep("save", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("saved", () => !editor.HasUnsavedChanges);
            AddAssert("the active set is a copy of Lazer", () => store.Sets.Active.Name, () => Is.EqualTo("Lazer (copy)"));
            AddAssert("its results are Legacy", () => store.Sets.Active.Results, () => Is.EqualTo(ResultsScreenStyle.Legacy));
            AddAssert("Lazer is unchanged", () => store.Sets.Get(RitsuBuiltInSets.LAZER)!.Results, () => Is.EqualTo(ResultsScreenStyle.Default));
        }

        [Resolved]
        private Configuration.OsuConfigManager config { get; set; } = null!;

        [Test]
        public void TestSelectingABlockAndMovingItSaves()
        {
            openWorkshop();
            openResults();
            moveResultsTitle();
            AddStep("save", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("the moved frame is persisted", () => storedResultsTitle()?.Position.X > 40);
            AddAssert("one copy of Lazer contains the arrangement", () => store.Sets.Active.Name, () => Is.EqualTo("Lazer (copy)"));
        }

        [Test]
        public void TestResetEmptiesTheLayout()
        {
            seedResultsLayout();
            openWorkshop();
            openResults();
            AddUntilStep("the saved title is shown", () => resultsPreview()?.Slots[RitsuResultsBlocks.TITLE].Driver != null);
            AddStep("reset Results", () => InputManager.Key(Key.F2));
            AddUntilStep("the preview title returns to its default", () => resultsPreview()?.Slots[RitsuResultsBlocks.TITLE].Driver == null);
            AddStep("save", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("the set has no results layout", () => store.Sets.Active.ResultsLayout == null);
        }

        [TestCase(ResultsScreenStyle.Legacy)]
        [TestCase(ResultsScreenStyle.V2)]
        public void TestStyleChangeEmptiesTheDraftLayout(ResultsScreenStyle style)
        {
            seedResultsLayout();
            openWorkshop();
            openResults();
            AddUntilStep("the saved title is shown", () => resultsPreview()?.Slots[RitsuResultsBlocks.TITLE].Driver != null);
            AddStep("choose a different style", () => screen.Results!.StyleSwitch.OptionFor(style).TriggerClick());
            AddUntilStep("the draft has no frames", () => resultsEditor()?.Session?.Draft?.Layers.All(l => l.Elements.Count == 0) == true);
            AddAssert("the saved layout is intact", () => storedResultsTitle()?.Position, () => Is.EqualTo(new Vector2(90, 60)));
            AddStep("undo", () => InputManager.Keys(PlatformAction.Undo));
            AddUntilStep("undo restores the Default style and the frame", () => screen.Results!.Style.Value == ResultsScreenStyle.Default
                && resultsPreview()?.Slots[RitsuResultsBlocks.TITLE].Driver is RitsuMainComponent f && f.Position == new Vector2(90, 60));
        }

        [Test]
        public void TestSavingBothScreensOfABuiltInSetMakesOneCopy()
        {
            openWorkshop();
            pickStartingPoint(RitsuComponentVersion.Stable);
            AddUntilStep("Play menu edit is pending", () => editor.Kept.draft?.StartingPoint == RitsuComponentVersion.Stable);
            openResults();
            moveResultsTitle();
            AddStep("save both screens", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("both layouts are in the active set", () => store.Sets.Active.PlayMenu != null && storedResultsTitle() != null);
            AddAssert("only one copy was made", () => store.Sets.Sets.Count(s => !s.IsBuiltIn), () => Is.EqualTo(1));
            AddAssert("Play menu uses the edited starting point", () => store.Sets.Active.PlayMenuStart, () => Is.EqualTo(RitsuComponentVersion.Stable));
        }

        [Test]
        public void TestG0v0PictureIsCutToWhatIsDrawn()
        {
            AddAssert("only the drawn part is kept", () =>
            {
                using var image = new SixLabors.ImageSharp.Image<Rgba32>(100, 80);
                image[10, 20] = new Rgba32(255, 0, 0, 255);
                image[39, 29] = new Rgba32(0, 255, 0, 128);
                return WorkshopComponentPhotographer.CropToDrawn(image) && image.Width == 30 && image.Height == 10;
            });
            AddAssert("an empty picture is not kept", () =>
            {
                using var image = new SixLabors.ImageSharp.Image<Rgba32>(10, 10);
                return !WorkshopComponentPhotographer.CropToDrawn(image);
            });
        }

        [Test]
        public void TestModernV2IsArrangeable()
        {
            openWorkshop();
            openResults();
            AddStep("pick Modern V2", () => screen.Results!.StyleSwitch.OptionFor(ResultsScreenStyle.V2).TriggerClick());
            AddUntilStep("the preview shows g0v0's blocks", () => resultsPreview()?.Slots[RitsuResultsBlocks.SCORE].Version.Value == RitsuComponentVersion.G0v0
                                                                && resultsPreview()!.ChildrenOfType<V2ResultsPanel>().Any());
            AddAssert("layout tools are shown", () => screen.Panel.ShowsLayout.Value);
            AddStep("open the library", () => InputManager.Key(Key.Tab));
            AddUntilStep("the results library opens", () => resultsEditor()?.ShowLibrary.Value == true);
        }

        [Test]
        public void TestLeavingAsksAboutUnsavedResults()
        {
            openWorkshop();
            openResults();
            moveResultsTitle();
            AddStep("deselect the block", () => InputManager.Key(Key.Escape));
            AddUntilStep("the selection is clear", () => resultsEditor()!.SelectedComponents.Count == 0);
            AddStep("leave the workshop", () => InputManager.Key(Key.Escape));
            AddUntilStep("the workshop asks about unsaved changes", () => DialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog { IsLoaded: true });
            AddAssert("the workshop stays open", () => screen.IsCurrentScreen());
        }

        [Test]
        public void TestOpeningAndSavingNothingWritesNothing()
        {
            int files = 0;
            int requests = 0;
            Func<APIRequest, bool>? originalHandler = null;
            openWorkshop();
            AddStep("observe set files and API requests", () =>
            {
                files = songSelectFiles();
                var api = (DummyAPIAccess)API;
                originalHandler = api.HandleRequest;
                api.HandleRequest = request =>
                {
                    Interlocked.Increment(ref requests);
                    return originalHandler?.Invoke(request) == true;
                };
            });
            openResults();
            AddStep("open the results library", () => InputManager.Key(Key.Tab));
            AddUntilStep("the results library is loaded", () => resultsEditor()!.ChildrenOfType<WorkshopComponentLibrary>().SingleOrDefault()?.IsLoaded == true);
            AddAssert("one tile per version of each block", () => resultsEditor()!.ChildrenOfType<WorkshopComponentLibrary>().Single().Tiles
                .Select(tile => tile.Entry).OfType<MainComponentEntry>().Select(entry => (entry.ComponentID, entry.Version)),
                () => Is.EquivalentTo(RitsuResultsBlocks.All.SelectMany(id => RitsuResultsBlocks.VersionsOf(id).Select(v => (id, v)))));
            AddAssert("tiles are named after their block", () => resultsEditor()!.ChildrenOfType<WorkshopComponentLibrary>().Single().Tiles
                .Select(tile => tile.Entry).OfType<MainComponentEntry>().All(entry => !entry.Name.Contains("results.")));
            AddStep("return to the preview", () => InputManager.Key(Key.Tab));
            AddStep("save without changing anything", () => InputManager.Keys(PlatformAction.Save));
            AddAssert("the built-in set is still active", () => store.ActiveID, () => Is.EqualTo(RitsuBuiltInSets.LAZER));
            AddAssert("no set file was written", songSelectFiles, () => Is.EqualTo(files));
            AddStep("select the title at its default place", () =>
            {
                InputManager.MoveMouseTo(resultsPreview()!.Slots[RitsuResultsBlocks.TITLE].DefaultScreenBounds.Centre);
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("the default title was selected", () => resultsEditor()!.SelectedComponents.Count == 1);
            AddStep("save after selecting a block", () => InputManager.Keys(PlatformAction.Save));
            AddAssert("selecting a default block stores no layout", () => store.Sets.Active.ResultsLayout, () => Is.Null);
            AddAssert("selection wrote no set file", songSelectFiles, () => Is.EqualTo(files));
            AddStep("stop observing API requests", () => ((DummyAPIAccess)API).HandleRequest = originalHandler);
            AddAssert("the results preview issued no request", () => Volatile.Read(ref requests), () => Is.Zero);
        }

        [Test]
        public void TestResultsPreviewShowsAFilledExample()
        {
            openWorkshop();
            openResults();
            AddAssert("max combo has a maximum", () => !resultsPreview()!.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == "/0"));
            AddAssert("mods are shown", () => resultsPreview()!.Slots[RitsuResultsBlocks.MODS].PartOf(RitsuComponentVersion.Lazer)!.ChildrenOfType<ModIcon>().Any());
            AddAssert("buttons are shown", () => resultsPreview()!.Slots[RitsuResultsBlocks.BUTTONS].PartOf(RitsuComponentVersion.Lazer)!.ChildrenOfType<RoundedButton>().Count(), () => Is.EqualTo(2));
        }

        [Test]
        public void TestAStableBlockMixesIntoTheDefaultStyle()
        {
            openWorkshop();
            openResults();
            AddStep("place the stable score block", () => resultsEditor()!.SetVersion(RitsuResultsBlocks.SCORE, RitsuComponentVersion.Stable));
            AddUntilStep("the preview shows it", () => resultsPreview()!.Slots[RitsuResultsBlocks.SCORE] is { Driver: RitsuMainComponent, Version.Value: RitsuComponentVersion.Stable });
            AddAssert("unsaved", () => editor.HasUnsavedChanges);
            AddStep("switch it back", () => resultsEditor()!.SetVersion(RitsuResultsBlocks.SCORE, RitsuComponentVersion.Lazer));
            AddUntilStep("lazer is shown", () => resultsPreview()!.Slots[RitsuResultsBlocks.SCORE].Version.Value == RitsuComponentVersion.Lazer);
            AddStep("and stable again", () => resultsEditor()!.SetVersion(RitsuResultsBlocks.SCORE, RitsuComponentVersion.Stable));
            AddStep("save", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("the version is stored", () => storedResultsVersion(RitsuResultsBlocks.SCORE) == RitsuComponentVersion.Stable);
            AddAssert("the style stays Default", () => store.Sets.Active.Results, () => Is.EqualTo(ResultsScreenStyle.Default));
        }

        [Test]
        public void TestLegacyStyleArrangesStableBlocks()
        {
            openWorkshop();
            openResults();
            AddStep("pick Legacy", () => screen.Results!.StyleSwitch.OptionFor(ResultsScreenStyle.Legacy).TriggerClick());
            AddUntilStep("the preview shows stable blocks", () => resultsPreview()!.Slots[RitsuResultsBlocks.SCORE].Version.Value == RitsuComponentVersion.Stable
                                                                  && resultsPreview()!.Slots[RitsuResultsBlocks.SCORE].DefaultScreenBounds.Width > 0);
            AddAssert("there is something to arrange", () => screen.Panel.ShowsLayout.Value);
            AddStep("place the graph", () => resultsEditor()!.SetVersion(RitsuResultsBlocks.GRAPH, RitsuComponentVersion.Lazer));
            AddStep("save", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("a stable layout is stored", () => store.Sets.Active.ResultsLayout?.StartingPoint == RitsuComponentVersion.Stable);
            AddAssert("with the lazer graph", () => storedResultsVersion(RitsuResultsBlocks.GRAPH), () => Is.EqualTo(RitsuComponentVersion.Lazer));
            AddAssert("in the Legacy style", () => store.Sets.Active.Results, () => Is.EqualTo(ResultsScreenStyle.Legacy));
        }

        [Test]
        public void TestTheLibraryPhotographsEveryResultsBlockVersion()
        {
            var taken = new List<(string id, RitsuComponentVersion version)>();

            openWorkshop();
            openResults();
            AddStep("capture without a renderer", () =>
            {
                taken.Clear();
                var photographer = ((WorkshopResultsLayoutEditor)resultsEditor()!).Photographer;
                // Longer than a version's fade in.
                photographer.SettleTime = 300;
                photographer.Capture = (target, received) =>
                {
                    var slot = resultsPreview()!.Slots.Values.Single(s => s.Photographing);
                    var image = new SixLabors.ImageSharp.Image<Rgba32>(8, 8, new Rgba32(255, 255, 255, 255));
                    taken.Add((slot.ID, slot.Version.Value));
                    received(image);
                    return Empty();
                };
            });
            AddStep("open the library", () => InputManager.Key(Key.Tab));
            AddUntilStep("every version is photographed", () => taken.Distinct().Count(),
                () => Is.EqualTo(RitsuResultsBlocks.All.Sum(id => RitsuResultsBlocks.VersionsOf(id).Count)));
            AddStep("return to the preview", () => InputManager.Key(Key.Tab));
            AddAssert("nothing to save", () => editor.HasUnsavedChanges, () => Is.False);
        }

        private RitsuComponentVersion? storedResultsVersion(string id) => store.Sets.Active.ResultsLayout?.Layers.SelectMany(l => l.Readable())
                                                                              .Select(e => e.info.CreateInstance()).OfType<RitsuMainComponent>()
                                                                              .FirstOrDefault(f => f.ComponentID.Value == id)?.Version.Value;

        private WorkshopInterfaceEditor? resultsEditor() => screen.ChildrenOfType<WorkshopInterfaceEditor>().SingleOrDefault(e => e.DefaultName == "Results");

        private RitsuArrangedResults? resultsPreview() => screen.ChildrenOfType<RitsuArrangedResults>().SingleOrDefault();

        private void openResults()
        {
            AddStep("show Results", () => screen.SelectedCategory.Value = InterfaceWorkshopCategory.Results);
            AddUntilStep("Results layout tools are ready", () => resultsEditor() is { Alpha: > 0.99f, Session.ReloadPending: false }
                && resultsPreview()?.Slots[RitsuResultsBlocks.TITLE].DefaultScreenBounds.Width > 0);
        }

        private void moveResultsTitle()
        {
            Vector2 start = Vector2.Zero;
            AddAssert("title starts without a frame", () => resultsPreview()!.Slots[RitsuResultsBlocks.TITLE].Driver, () => Is.Null);
            AddStep("select the map title", () =>
            {
                start = resultsPreview()!.Slots[RitsuResultsBlocks.TITLE].DefaultScreenBounds.Centre;
                InputManager.MoveMouseTo(start);
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("a title frame is selected", () => resultsEditor()!.SelectedComponents.SingleOrDefault() is RitsuMainComponent { ComponentID.Value: RitsuResultsBlocks.TITLE });
            AddStep("drag the title right", () =>
            {
                InputManager.PressButton(MouseButton.Left);
                InputManager.MoveMouseTo(start + new Vector2(15, 0));
                InputManager.MoveMouseTo(start + new Vector2(40, 0));
                InputManager.ReleaseButton(MouseButton.Left);
            });
            AddUntilStep("the title moves", () =>
            {
                var slot = resultsPreview()!.Slots[RitsuResultsBlocks.TITLE];
                return slot.PartOf(RitsuComponentVersion.Lazer)!.Held!.ScreenSpaceDrawQuad.TopLeft.X > slot.DefaultScreenBounds.Left + 20;
            });
        }

        private void seedResultsLayout() => AddStep("activate a set with a moved title", () =>
        {
            var title = RitsuMainComponent.For(RitsuResultsBlocks.TITLE, RitsuComponentVersion.Lazer);
            title.FollowsDefault.Value = false;
            title.Position = new Vector2(90, 60);
            var layer = new RitsuInterfaceLayer { Name = RitsuInterfaceVersion.FIRST_LAYER_NAME };
            layer.Add(title.CreateSerialisedInfo(), false);
            store.ActiveID = store.Sets.Edit(System.Guid.NewGuid().ToString(), set =>
            {
                set.Name = "Results arrangement";
                set.ResultsLayout = new RitsuInterfaceVersion { StartingPoint = RitsuComponentVersion.Lazer, Layers = { layer } };
            });
        });

        private SerialisedDrawableInfo? storedResultsTitle() => store.Sets.Active.ResultsLayout?.Layers.SelectMany(l => l.Readable())
            .Select(e => e.info).SingleOrDefault(i => RitsuMainComponent.StoredComponentID(i) == RitsuResultsBlocks.TITLE);

        [Test]
        public void PreviewLeavesTheGameAlone()
        {
            int visits = 0;

            AddStep("pause the music", () => MusicController.Stop());
            AddStep("note the visits", () => visits = config.Get<int>(Configuration.OsuSetting.ToriiSongSelectViews));
            openWorkshop();
            AddWaitStep("let the preview settle", 5);

            AddAssert("music still paused", () => MusicController.IsPlaying, () => Is.False);
            AddAssert("no visit counted", () => config.Get<int>(Configuration.OsuSetting.ToriiSongSelectViews), () => Is.EqualTo(visits));
            AddAssert("the game's leaderboards untouched", () => leaderboards.CurrentCriteria, () => Is.Null);

            AddStep("leave the workshop", () => screen.Exit());
            AddUntilStep("left", () => !screen.IsCurrentScreen());
            AddAssert("music still paused", () => MusicController.IsPlaying, () => Is.False);
        }

        [Test]
        public void PreviewChangesNothing()
        {
            WorkingBeatmap beatmap = null!;
            RulesetInfo ruleset = null!;
            int files = 0;

            // The game moves to the next track when one ends; that is the game's doing, not the preview's.
            AddStep("pause the music", () => MusicController.Stop());
            openWorkshop();
            AddStep("note the game's state", () =>
            {
                beatmap = Beatmap.Value;
                ruleset = Ruleset.Value;
                files = songSelectFiles();
            });

            foreach (string id in new[] { RitsuSongSelectComponents.SEARCH, RitsuSongSelectComponents.BEATMAP_LIST, RitsuSongSelectComponents.LEADERBOARD })
            {
                AddStep($"click {id}", () =>
                {
                    InputManager.MoveMouseTo(frameOf(id).ScreenSpaceDrawQuad.Centre);
                    InputManager.Click(MouseButton.Left);
                });
            }

            AddAssert("same beatmap", () => Beatmap.Value, () => Is.SameAs(beatmap));
            AddAssert("same ruleset", () => Ruleset.Value, () => Is.EqualTo(ruleset));
            AddAssert("no mods", () => SelectedMods.Value, () => Is.Empty);
            AddAssert("no screen pushed", () => Stack.CurrentScreen, () => Is.SameAs(screen));
            AddAssert("the preview is still Song Select", () => editor.Preview.SongSelect.IsCurrentScreen());
            AddAssert("nothing saved", songSelectFiles, () => Is.EqualTo(files));
        }

        [Test]
        public void DraggingMovesAComponent()
        {
            Vector2 start = Vector2.Zero;

            openWorkshop();
            AddUntilStep("leaderboard on its place", () => offsetOf(RitsuSongSelectComponents.LEADERBOARD).Length < 1);
            waitUntilSettled(RitsuSongSelectComponents.LEADERBOARD);
            AddStep("select the leaderboard", () =>
            {
                InputManager.MoveMouseTo(start = frameOf(RitsuSongSelectComponents.LEADERBOARD).ScreenSpaceDrawQuad.Centre);
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("selected", () => editor.SelectedComponents.SingleOrDefault() is RitsuMainComponent { ComponentID.Value: RitsuSongSelectComponents.LEADERBOARD });
            AddStep("drag 100 px right", () =>
            {
                InputManager.PressButton(MouseButton.Left);
                InputManager.MoveMouseTo(start + new Vector2(50, 0));
                InputManager.MoveMouseTo(start + new Vector2(100, 0));
                InputManager.ReleaseButton(MouseButton.Left);
            });
            AddUntilStep("moved 100 px", () => offsetOf(RitsuSongSelectComponents.LEADERBOARD), () => Is.EqualTo(new Vector2(100, 0)).Using(new Vector2Tolerance(2)));

            AddStep("save", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("saved with the frame", () => store.Active?.Layers.SelectMany(l => l.Readable()).Any(e => e.info.Type == typeof(RitsuMainComponent)) == true);
            AddUntilStep("the versions list shows the Song Select version", () => screen.Panel.Versions.Rows.Any(r => r.Set.ID == store.ActiveID));
        }

        // Song Select slides its components in as it arrives: a drag measured against a place still moving would be off.
        private void waitUntilSettled(string id)
        {
            Vector2 last = Vector2.Zero;
            int still = 0;

            AddUntilStep($"{id} has stopped moving", () =>
            {
                var place = preview.Slots[id].DefaultScreenBounds.TopLeft;
                still = place == last ? still + 1 : 0;
                last = place;
                return still >= 10;
            });
        }

        [Test]
        public void UntouchedFrameFollowsDefaultAfterSaveAndResize()
        {
            const string id = RitsuSongSelectComponents.SEARCH;
            SoloSongSelect songSelect = null!;
            Vector2 defaultBefore = Vector2.Zero;

            openWorkshop();
            AddUntilStep("search frame on its default", () => offsetOf(id).Length < 1);
            AddStep("save the untouched frames", () => editor.Save());
            AddUntilStep("search frame saved", () => store.Active?.Layers.SelectMany(l => l.Readable()).Any(e => e.info.Type == typeof(RitsuMainComponent)) == true);
            AddStep("leave the workshop", () => screen.Exit());
            AddUntilStep("workshop closed", () => Stack.CurrentScreen == null);

            AddStep("reload Song Select with the saved interface", () => LoadScreen(songSelect = new SoloSongSelect()));
            AddUntilStep("saved search frame loaded", () => songSelect.Slots.TryGetValue(id, out var search) && search.Driver is RitsuMainComponent);
            AddStep("measure the default search position in frame space", () =>
            {
                var search = songSelect.Slots[id];
                defaultBefore = search.Driver!.Parent!.ToLocalSpace(search.DefaultScreenBounds.TopLeft);
            });
            AddStep("narrow Song Select", () => Stack.Padding = new MarginPadding { Top = Toolbar.HEIGHT, Right = 300 });
            AddUntilStep("search default moved within the layout", () =>
            {
                var search = songSelect.Slots[id];
                return Vector2.Distance(defaultBefore, search.Driver!.Parent!.ToLocalSpace(search.DefaultScreenBounds.TopLeft)) > 5;
            });
            AddAssert("saved frame is still at the resized default", () =>
            {
                var search = songSelect.Slots[id];
                assertNear(search.Driver!.ScreenSpaceDrawQuad.AABBFloat, search.DefaultScreenBounds);
                return true;
            });
        }

        [Test]
        public void HiddenLayerKeepsItsFrame()
        {
            const string id = RitsuSongSelectComponents.SEARCH;
            string layerID = null!;

            openWorkshop();
            AddStep("add a layer for search", () =>
            {
                layerID = editor.Session!.AddLayer()!.ID;
            });
            AddUntilStep("new layer loaded", () => !editor.Session!.ReloadPending);
            AddStep("move search to the new layer", () => editor.Session!.MoveToLayer(new[] { frameOf(id) }, layerID));
            AddUntilStep("search is on the new layer", () => !editor.Session!.ReloadPending && RitsuInterfaceLayouts.LayerOf(frameOf(id)) == layerID);
            AddStep("select the other layer and hide the search layer", () =>
            {
                var session = editor.Session!;
                session.SetCurrentLayer(session.Draft!.Layers.Single(l => l.ID != layerID).ID);
                session.SetHidden(layerID, true);
            });
            AddUntilStep("hidden layer loaded", () => !editor.Session!.ReloadPending);
            AddWaitStep("let the editor update", 5);
            AddAssert("no replacement search frame", () => frames().Count(f => f.ComponentID.Value == id), () => Is.Zero);
            AddUntilStep("search is hidden", () => !slot(id).PartOf(RitsuComponentVersion.Lazer)!.IsPresent);
            AddStep("save while the layer is hidden", () => editor.Save());
            AddUntilStep("hidden layer saved", () => store.Active?.Layers.Any(l => l.ID == layerID && l.Hidden) == true);
            AddAssert("only the hidden layer owns a search frame", () =>
                store.Active!.Layers.Where(l => l.Readable().Any(e => e.info.Type == typeof(RitsuMainComponent)
                    && e.info.Settings["component_id"].ToString() == id)).Select(l => l.ID).ToArray(), () => Is.EqualTo(new[] { layerID }));
            AddUntilStep("saved layout reloaded", () => !editor.Session!.ReloadPending);
            AddStep("show the search layer again", () => editor.Session!.SetHidden(layerID, false));
            AddUntilStep("search frame back on its own layer", () => !editor.Session!.ReloadPending && RitsuInterfaceLayouts.LayerOf(frameOf(id)) == layerID);
            AddUntilStep("search is visible again", () => slot(id).PartOf(RitsuComponentVersion.Lazer)!.IsPresent);
        }

        [Test]
        public void SetVersionRespectsTheFramesLayerLock()
        {
            const string id = RitsuSongSelectComponents.SEARCH;
            string frameLayer = null!;
            string otherLayer = null!;
            bool changed = false;

            openWorkshop();
            AddStep("choose a new layer", () =>
            {
                frameLayer = RitsuInterfaceLayouts.LayerOf(frameOf(id))!;
                otherLayer = editor.Session!.AddLayer()!.ID;
            });
            AddUntilStep("new layer loaded", () => !editor.Session!.ReloadPending && editor.Session.CurrentLayer == otherLayer);
            AddStep("lock the search layer", () => editor.Session!.SetLocked(frameLayer, true));
            AddStep("try to change the locked search frame", () => changed = editor.SetVersion(id, RitsuComponentVersion.Stable));
            AddAssert("version change is refused", () => changed, () => Is.False);
            AddAssert("search still uses Lazer", () => frameOf(id).Version.Value, () => Is.EqualTo(RitsuComponentVersion.Lazer));
            AddStep("undo the lock", () => editor.RestoreState(-1));
            AddUntilStep("one undo unlocks the search layer", () => !editor.Session!.ReloadPending && !editor.Session.IsLocked(frameOf(id)));

            AddStep("lock the current layer while search is unlocked", () =>
            {
                editor.Session!.SetCurrentLayer(otherLayer);
                editor.Session.SetLocked(otherLayer, true);
            });
            AddStep("change the unlocked search frame", () => changed = editor.SetVersion(id, RitsuComponentVersion.Stable));
            AddAssert("version change is accepted", () => changed);
            AddAssert("search now uses Stable", () => frameOf(id).Version.Value, () => Is.EqualTo(RitsuComponentVersion.Stable));
        }

        [Test]
        public void DraftNotShownOutsideWorkshop()
        {
            openWorkshop();
            AddStep("move the leaderboard", () => frameOf(RitsuSongSelectComponents.LEADERBOARD).X += 150);
            AddStep("drop the changes", () => editor.Discard());
            AddStep("leave", () => screen.Exit());
            AddUntilStep("left", () => !screen.IsCurrentScreen() && Stack.CurrentScreen == null);
            AddAssert("no draft left", () => interfaces.SongSelect.Draft, () => Is.Null);

            SoloSongSelect songSelect = null!;
            AddStep("open Song Select", () => LoadScreen(songSelect = new SoloSongSelect()));
            AddUntilStep("loaded", () => songSelect.IsCurrentScreen() && songSelect.IsLoaded);
            AddAssert("no frame drives the leaderboard", () => songSelect.Slots[RitsuSongSelectComponents.LEADERBOARD].Driver, () => Is.Null);
            AddAssert("no frame on Song Select", () => !songSelect.ChildrenOfType<RitsuMainComponent>().Any());
        }

        [Test]
        public void FullPreviewHasNoButtons()
        {
            openWorkshop();
            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddUntilStep("full preview", () => screen.FullPreview.Value);
            AddUntilStep("the footer hides", () => ScreenFooter.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("only the screen is shown", () => editor.Parent is Container holder && holder.Children.Count == 1 && holder.Child == editor
                                                         // Part 1b: the preview's own footer is part of the screen shown.
                                                         && editor.ChildrenOfType<ScreenFooterButton>().All(b => b.FindClosestParent<ScreenStackFooter>() == editor.Preview.StackFooter));
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("back to the workshop", () => !screen.FullPreview.Value && screen.IsCurrentScreen());
        }

        [Test]
        public void PreviewTopBarIsItsOwn()
        {
            openWorkshop();
            AddAssert("the top bar slot is the preview's own", () => preview.Slots[RitsuSongSelectComponents.TOP_BAR], () => Is.SameAs(editor.Preview.TopBar.TopBarSlot));
            AddAssert("the preview's bar is shown on Lazer", () => !editor.Preview.TopBar.RemovedByInterface && editor.Preview.TopBar.State.Value == Visibility.Visible);
            AddAssert("the screen is below the bar", () => editor.Preview.ScreenStack.Padding.Top, () => Is.EqualTo(Toolbar.HEIGHT));
            AddAssert("the bar belongs to the preview", () => editor.Preview.TopBar.FindClosestParent<WorkshopSongSelectPreview>(), () => Is.SameAs(editor.Preview));
        }

        [Test]
        public void PreviewLogoIsShown()
        {
            openWorkshop();
            AddUntilStep("the preview's logo is drawn", () => editor.Preview.LogoHolder.Alpha, () => Is.EqualTo(1f));
        }

        [Test]
        public void StableStartingPointRemovesThePreviewBar()
        {
            openWorkshop();
            pickStartingPoint(RitsuComponentVersion.Stable);
            AddUntilStep("the preview bar is removed", () => editor.Preview.TopBar.RemovedByInterface);
            AddUntilStep("the screen has no top margin", () => editor.Preview.ScreenStack.Padding.Top, () => Is.EqualTo(0f));
            pickStartingPoint(RitsuComponentVersion.Lazer);
            AddUntilStep("the preview bar is back", () => !editor.Preview.TopBar.RemovedByInterface);
            AddUntilStep("the screen is below the bar again", () => editor.Preview.ScreenStack.Padding.Top, () => Is.EqualTo(Toolbar.HEIGHT));
        }

        [Test]
        public void LibraryChoosesNoTopBarAndUndoRestores()
        {
            openWorkshop();
            pickTile("Top bar \u2014 No top bar");
            AddUntilStep("the bar is removed", () => editor.Preview.TopBar.RemovedByInterface);
            AddUntilStep("the frame is stable", () => frameOf(RitsuSongSelectComponents.TOP_BAR).Version.Value, () => Is.EqualTo(RitsuComponentVersion.Stable));
            AddStep("undo", () => InputManager.Keys(PlatformAction.Undo));
            AddUntilStep("the bar is back", () => !editor.Preview.TopBar.RemovedByInterface);
        }

        [Test]
        public void SavedTopBarChoiceSurvivesReload()
        {
            openWorkshop();
            pickTile("Top bar \u2014 No top bar");
            AddUntilStep("the bar is removed", () => editor.Preview.TopBar.RemovedByInterface);
            AddStep("save", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("saved", () => !editor.HasUnsavedChanges);
            AddStep("leave", () => screen.Exit());
            AddUntilStep("left", () => !screen.IsCurrentScreen() && Stack.CurrentScreen == null);

            openWorkshop();
            AddUntilStep("the saved top bar is stable", () => frames().Any(f => f.ComponentID.Value == RitsuSongSelectComponents.TOP_BAR && f.Version.Value == RitsuComponentVersion.Stable));
            AddUntilStep("the preview bar is removed", () => editor.Preview.TopBar.RemovedByInterface);
        }

        [Test]
        public void EditingTheTopBarOfABuiltInSetCreatesACopy()
        {
            openWorkshop();
            AddAssert("the active set is built in", () => store.Sets.Active.IsBuiltIn);
            pickTile("Top bar \u2014 No top bar");
            AddAssert("unsaved", () => editor.HasUnsavedChanges);
            AddAssert("Lazer is still the active set", () => store.ActiveID, () => Is.EqualTo(RitsuBuiltInSets.LAZER));
            AddStep("save", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("saved", () => !editor.HasUnsavedChanges);
            AddAssert("the active set is a copy of Lazer", () => store.Sets.Active.Name, () => Is.EqualTo("Lazer (copy)"));
        }

        [Test]
        public void PreviewShortcutsDoNothing()
        {
            int toggles = 0;

            openWorkshop();
            AddStep("note the toolbar toggles", () => toggles = config.Get<int>(Configuration.OsuSetting.ToriiToolbarToggleCount));
            // Ctrl+T is the game bar's hotkey: only the game's bar may take it.
            AddStep("press ctrl+T", () =>
            {
                InputManager.PressKey(Key.ControlLeft);
                InputManager.Key(Key.T);
                InputManager.ReleaseKey(Key.ControlLeft);
            });
            AddWaitStep("let it act", 5);
            AddAssert("the preview bar stays shown", () => editor.Preview.TopBar.State.Value, () => Is.EqualTo(Visibility.Visible));
            AddAssert("no toggle counted", () => config.Get<int>(Configuration.OsuSetting.ToriiToolbarToggleCount), () => Is.EqualTo(toggles));
            AddAssert("the workshop stays", () => screen.IsCurrentScreen());
            AddAssert("the preview's Song Select stays", () => preview.IsCurrentScreen());
        }

        private WorkshopComponentLibrary? library() => editor.ChildrenOfType<WorkshopComponentLibrary>().SingleOrDefault(l => l.IsPresent);

        private WorkshopComponentLibrary.EntryTile tile(string name) => library()!.Tiles.Single(t => t.Entry.Name == name);

        private void selectFrame(string id) => AddStep($"select the {id} frame", () =>
        {
            InputManager.MoveMouseTo(frameOf(id).ScreenSpaceDrawQuad.Centre);
            InputManager.Click(MouseButton.Left);
        });

        private void waitSelected(string id) => AddUntilStep($"{id} frame selected", () => editor.SelectedComponents.SingleOrDefault() is RitsuMainComponent f && f.ComponentID.Value == id);

        private void pickTile(string name)
        {
            AddStep("show the library", () => InputManager.Key(Key.Tab));
            AddUntilStep("components listed", () => library()?.Listed == true && library()!.Tiles.Any());
            AddStep($"click {name}", () =>
            {
                InputManager.MoveMouseTo(tile(name));
                InputManager.Click(MouseButton.Left);
            });
        }

        private static void assertNear(RectangleF actual, RectangleF expected)
        {
            Assert.That(actual.X, Is.EqualTo(expected.X).Within(2));
            Assert.That(actual.Y, Is.EqualTo(expected.Y).Within(2));
            Assert.That(actual.Width, Is.EqualTo(expected.Width).Within(2));
            Assert.That(actual.Height, Is.EqualTo(expected.Height).Within(2));
        }

        [Test]
        public void PickingAVersionReplacesIt()
        {
            openWorkshop();
            pickTile("Search \u2014 Stable");

            AddUntilStep("one stable search frame", () => frames().Count(f => f.ComponentID.Value == RitsuSongSelectComponents.SEARCH) == 1
                                                         && frameOf(RitsuSongSelectComponents.SEARCH).Version.Value == RitsuComponentVersion.Stable);
            AddUntilStep("the slot shows stable", () => slot(RitsuSongSelectComponents.SEARCH).Version.Value == RitsuComponentVersion.Stable);
            AddAssert("the frame sits on the stable default", () =>
            {
                assertNear(frameOf(RitsuSongSelectComponents.SEARCH).ScreenSpaceDrawQuad.AABBFloat,
                    slot(RitsuSongSelectComponents.SEARCH).DefaultScreenBoundsOf(RitsuComponentVersion.Stable));
                return true;
            });
        }

        [Test]
        public void UndoRestoresVersionAndPlace()
        {
            RectangleF before = RectangleF.Empty;

            openWorkshop();
            AddUntilStep("search on its place", () => offsetOf(RitsuSongSelectComponents.SEARCH).Length < 1);
            AddStep("note the lazer frame", () => before = frameOf(RitsuSongSelectComponents.SEARCH).ScreenSpaceDrawQuad.AABBFloat);
            pickTile("Search \u2014 Stable");
            AddUntilStep("stable", () => frameOf(RitsuSongSelectComponents.SEARCH).Version.Value == RitsuComponentVersion.Stable);

            AddStep("undo", () => InputManager.Keys(PlatformAction.Undo));
            AddUntilStep("lazer again", () => frames().Any(f => f.ComponentID.Value == RitsuSongSelectComponents.SEARCH && f.Version.Value == RitsuComponentVersion.Lazer)
                                              && slot(RitsuSongSelectComponents.SEARCH).Version.Value == RitsuComponentVersion.Lazer);
            AddUntilStep("at its previous place", () => Vector2.Distance(frameOf(RitsuSongSelectComponents.SEARCH).ScreenSpaceDrawQuad.AABBFloat.TopLeft, before.TopLeft) < 2);

            AddStep("redo", () => InputManager.Keys(PlatformAction.Redo));
            AddUntilStep("stable again", () => frames().Any(f => f.ComponentID.Value == RitsuSongSelectComponents.SEARCH && f.Version.Value == RitsuComponentVersion.Stable));
        }

        [Test]
        public void NeverTwice()
        {
            openWorkshop();
            selectFrame(RitsuSongSelectComponents.SEARCH);
            waitSelected(RitsuSongSelectComponents.SEARCH);
            AddStep("copy and paste", () =>
            {
                InputManager.Keys(PlatformAction.Copy);
                InputManager.Keys(PlatformAction.Paste);
            });
            AddWaitStep("let the paste land", 5);
            AddAssert("one search frame", () => frames().Count(f => f.ComponentID.Value == RitsuSongSelectComponents.SEARCH), () => Is.EqualTo(1));
        }

        [Test]
        public void DeleteIsRefused()
        {
            openWorkshop();
            selectFrame(RitsuSongSelectComponents.LEADERBOARD);
            waitSelected(RitsuSongSelectComponents.LEADERBOARD);
            AddStep("press Delete", () => InputManager.Key(Key.Delete));
            AddWaitStep("let it settle", 5);
            AddAssert("the frame remains", () => frames().Count(f => f.ComponentID.Value == RitsuSongSelectComponents.LEADERBOARD), () => Is.EqualTo(1));
        }

        [Test]
        public void SelectedVersionTileIsMarked()
        {
            openWorkshop();
            selectFrame(RitsuSongSelectComponents.LEADERBOARD);
            waitSelected(RitsuSongSelectComponents.LEADERBOARD);
            AddStep("show the library", () => InputManager.Key(Key.Tab));
            AddUntilStep("components listed", () => library()?.Listed == true);
            AddAssert("the lazer leaderboard tile is marked", () => tile("Leaderboard \u2014 Lazer").Marked);
            AddAssert("no other tile is marked", () => library()!.Tiles.Count(t => t.Marked), () => Is.EqualTo(1));
            AddAssert("Components is the only tab", () => library()!.TabTitles, () => Is.EqualTo(new[] { "Components" }));
        }

        [Test]
        public void VersionRowSwitchesTheVersion()
        {
            openWorkshop();
            selectFrame(RitsuSongSelectComponents.SEARCH);
            waitSelected(RitsuSongSelectComponents.SEARCH);
            AddUntilStep("the Version row shows", () => screen.Panel.Element.VersionChoice.Alpha == 1 && screen.Panel.Element.VersionChoice.Options.Count() == 2);
            AddStep("click stable", () =>
            {
                InputManager.MoveMouseTo(screen.Panel.Element.VersionChoice.Options.Last());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("stable", () => frameOf(RitsuSongSelectComponents.SEARCH).Version.Value == RitsuComponentVersion.Stable);
        }

        [Test]
        public void FooterIsOnThePreview()
        {
            openWorkshop();
            AddUntilStep("footer and Back button frames", () => frames().Any(f => f.ComponentID.Value == RitsuSongSelectComponents.FOOTER)
                                                               && frames().Any(f => f.ComponentID.Value == RitsuSongSelectComponents.BACK_BUTTON));
            AddAssert("the footer is drawn inside the preview", () =>
            {
                var area = editor.Preview.ScreenSpaceDrawQuad.AABBFloat.Inflate(1);
                var footer = slot(RitsuSongSelectComponents.FOOTER).DefaultScreenBounds;
                return footer.Width > 0 && area.Contains(footer.TopLeft) && area.Contains(footer.BottomRight);
            });
        }

        [Test]
        public void PickingTheStableFooter()
        {
            openWorkshop();
            pickTile("Footer \u2014 Stable");
            AddUntilStep("the preview shows a stable footer", () => editor.Preview.StackFooter.ChildrenOfType<LegacyFooter>().Any(f => f.IsPresent)
                                                                    && !editor.Preview.StackFooter.Footer.DefaultChromeVisible);
            AddAssert("the game's footer is unchanged", () => ScreenFooter.DefaultChromeVisible && ScreenFooter.Owner!.FooterSlot.Driver == null
                                                             && !ScreenFooter.Owner.ChildrenOfType<LegacyFooter>().Any());
        }

        [Test]
        public void PreviewHasItsOwnPopovers()
        {
            openWorkshop();
            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddUntilStep("full preview", () => screen.FullPreview.Value);
            AddAssert("the preview's footer finds popovers in the preview", () =>
                editor.Preview.StackFooter.FindClosestParent<osu.Framework.Graphics.Cursor.PopoverContainer>()?.FindClosestParent<WorkshopSongSelectPreview>() == editor.Preview);
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
        }

        [Test]
        public void PreviewBackButtonDoesNothing()
        {
            openWorkshop();
            AddStep("press the preview's Back button", () => editor.Preview.StackFooter.Footer.BackButton.TriggerClick());
            AddWaitStep("let it act", 5);
            AddAssert("the workshop stays", () => screen.IsCurrentScreen());
            AddAssert("the preview's Song Select stays", () => preview.IsCurrentScreen());
        }

        [Test]
        public void StyleRowsShowForComponents()
        {
            openWorkshop();
            selectFrame(RitsuSongSelectComponents.LEADERBOARD);
            waitSelected(RitsuSongSelectComponents.LEADERBOARD);
            AddUntilStep("Opacity and Tint rows show", () =>
            {
                var labels = screen.Panel.Element.ChildrenOfType<SkinSettingsToolbox>().SelectMany(t => t.ChildrenOfType<OsuSpriteText>()).Select(t => t.Text.ToString()).ToArray();
                return labels.Contains("Opacity") && labels.Contains("Tint");
            });
            AddStep("set the opacity to 50%", () => frameOf(RitsuSongSelectComponents.LEADERBOARD).Opacity.Value = 0.5f);
            AddUntilStep("the leaderboard is drawn at 50%", () => slot(RitsuSongSelectComponents.LEADERBOARD).PartOf(RitsuComponentVersion.Lazer)!.Held!.Parent!.Alpha, () => Is.EqualTo(0.5f));
            AddStep("undo", () => InputManager.Keys(PlatformAction.Undo));
            AddUntilStep("opaque again", () => frames().Any(f => f.ComponentID.Value == RitsuSongSelectComponents.LEADERBOARD && f.Opacity.Value == 1));
        }

        private class Vector2Tolerance : System.Collections.Generic.IEqualityComparer<Vector2>
        {
            private readonly float tolerance;

            public Vector2Tolerance(float tolerance) => this.tolerance = tolerance;

            public bool Equals(Vector2 x, Vector2 y) => Vector2.Distance(x, y) <= tolerance;

            public int GetHashCode(Vector2 obj) => 0;
        }
    }
}
