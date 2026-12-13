// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Collections;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics.UserInterface;
using osu.Game.Online;
using osu.Game.Overlays.Toolbar;
using osu.Game.Screens.Play;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Filter;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Tests.Visual.Online;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SongSelect
{
    /// <summary>Ritsu: Song Select laid out by a saved Song Select interface (Interface Workshop, part 1a).</summary>
    public partial class TestSceneSongSelectInterface : SongSelectTestScene
    {
        // The stable footer shows the player's card.
        [Cached(typeof(LocalUserStatisticsProvider))]
        private readonly TestSceneUserPanel.TestUserStatisticsProvider statisticsProvider = new TestSceneUserPanel.TestUserStatisticsProvider();

        private RitsuInterfaceLayoutSet interfaces = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private RitsuInterfaceStore store => interfaces.SongSelect.Store;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            var noOverride = new Bindable<bool>();

            dependencies.Cache(interfaces = new RitsuInterfaceLayoutSet(
                new RitsuInterfaceLayouts(new RitsuInterfaceStore(LocalStorage), noOverride),
                new RitsuInterfaceLayouts(new RitsuInterfaceStore(LocalStorage, RitsuInterfaceScreen.SongSelect), noOverride)));

            return dependencies;
        }

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            setStable(false);
            AddStep("no saved interface", () =>
            {
                foreach (var version in store.Versions.ToList())
                    store.Delete(version.ID);
            });
        }

        private RitsuMainComponentSlot slot(string id) => SongSelect.Slots[id];

        private RitsuMainComponent frameOf(string id) => SongSelect.ChildrenOfType<RitsuMainComponent>().Single(f => f.ComponentID.Value == id);

        private void setStable(bool stable) => AddStep($"stable-style song select {(stable ? "on" : "off")}", () => Config.SetValue(OsuSetting.ToriiLegacyFooterUseSkin, stable));

        private static SerialisedDrawableInfo frame(string id, RitsuComponentVersion version) => RitsuMainComponent.For(id, version).CreateSerialisedInfo();

        private void saveInterface(string name, params SerialisedDrawableInfo[] elements) => AddStep($"save interface {name}", () => save(name, elements));

        private RitsuInterfaceVersion save(string name, params SerialisedDrawableInfo[] elements)
        {
            var version = RitsuInterfaceVersion.CreateFrom(name, new Dictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]> { [RitsuInterfaceZone.SongSelect] = elements });
            store.Save(version);
            store.ActiveID = version.ID;
            return version;
        }

        /// <summary>How far the shown version of a lazer component is from where the screen puts it, in screen space.</summary>
        private Vector2 offsetOf(string id)
        {
            var s = slot(id);
            return s.DrawableOf(s.Version.Value)!.ScreenSpaceDrawQuad.AABBFloat.TopLeft - s.DefaultScreenBounds.TopLeft;
        }

        private LegacyLeaderboard stableLeaderboard => slot(RitsuSongSelectComponents.LEADERBOARD).PartOf(RitsuComponentVersion.Stable)!.ChildrenOfType<LegacyLeaderboard>().Single();

        [Test]
        public void SwitchingSetsRebuildsSongSelect()
        {
            RitsuInterfaceSetStore sets = null!;

            AddStep("activate Lazer", () =>
            {
                sets = new RitsuInterfaceSetStore(LocalStorage) { ActiveID = RitsuBuiltInSets.LAZER };
                _ = new RitsuInterfaceSetSync(sets, Config);
            });
            LoadSongSelect();

            AddUntilStep("stable search hidden", () => slot(RitsuSongSelectComponents.SEARCH).PartOf(RitsuComponentVersion.Stable)!.Alpha == 0);
            AddStep("activate Stable", () => sets.ActiveID = RitsuBuiltInSets.STABLE);
            AddUntilStep("stable search shown", () => slot(RitsuSongSelectComponents.SEARCH).PartOf(RitsuComponentVersion.Stable)!.Alpha == 1);
            AddStep("activate Lazer", () => sets.ActiveID = RitsuBuiltInSets.LAZER);
            AddUntilStep("stable search hidden again", () => slot(RitsuSongSelectComponents.SEARCH).PartOf(RitsuComponentVersion.Stable)!.Alpha == 0);
        }

        [Test]
        public void StableLeaderboardFromInterfaceFetches()
        {
            ImportBeatmapForRuleset(0);
            saveInterface("stable leaderboard", frame(RitsuSongSelectComponents.LEADERBOARD, RitsuComponentVersion.Stable));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.LEADERBOARD);
            AddUntilStep("stable leaderboard active", () => stableLeaderboard.IsActive);
        }

        [Test]
        public void LazerLeaderboardFromInterfaceLeavesStableIdle()
        {
            setStable(true);
            ImportBeatmapForRuleset(0);
            saveInterface("lazer leaderboard", frame(RitsuSongSelectComponents.LEADERBOARD, RitsuComponentVersion.Lazer));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.LEADERBOARD);
            AddAssert("stable leaderboard idle", () => !stableLeaderboard.IsActive);
        }

        [Test]
        public void SkinChangeRebuildsStableFromInterface()
        {
            Drawable? before = null;

            saveInterface("stable search", frame(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Stable));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.SEARCH);
            AddUntilStep("stable search loaded", () => slot(RitsuSongSelectComponents.SEARCH).DrawableOf(RitsuComponentVersion.Stable) is Drawable d && d.IsLoaded);
            AddStep("note the stable search", () => before = slot(RitsuSongSelectComponents.SEARCH).DrawableOf(RitsuComponentVersion.Stable));
            AddStep("change skin", () => skins.CurrentSkinInfo.Value = DefaultLegacySkin.CreateInfo().ToLiveUnmanaged());
            AddUntilStep("stable search rebuilt", () => slot(RitsuSongSelectComponents.SEARCH).DrawableOf(RitsuComponentVersion.Stable) is Drawable d && d != before && d.IsLoaded);
        }

        private void waitForFrame(string id) => AddUntilStep($"{id} frame drives its slot", () => SongSelect.ChildrenOfType<RitsuMainComponent>().Any(f => f.ComponentID.Value == id && f.Slot != null));

        [Test]
        public void StyleIsSavedAndApplied()
        {
            ImportBeatmapForRuleset(0);
            AddStep("save a half-transparent red leaderboard", () =>
            {
                var styled = RitsuMainComponent.For(RitsuSongSelectComponents.LEADERBOARD, RitsuComponentVersion.Lazer);
                styled.Opacity.Value = 0.5f;
                styled.Tint.Value = Colour4.Red;
                save("styled", styled.CreateSerialisedInfo());
            });
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.LEADERBOARD);
            AddUntilStep("the leaderboard is drawn styled", () =>
            {
                var drawn = slot(RitsuSongSelectComponents.LEADERBOARD).DrawableOf(RitsuComponentVersion.Lazer)!.Parent!;
                return drawn.Alpha == 0.5f && ((Colour4)drawn.Colour.TopLeft.SRGB).Equals(Colour4.Red);
            });
        }

        [Test]
        public void TransparentComponentStillWorks()
        {
            ImportBeatmapForRuleset(0);
            AddStep("save a transparent stable search", () =>
            {
                var hidden = RitsuMainComponent.For(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Stable);
                hidden.Opacity.Value = 0;
                save("transparent search", hidden.CreateSerialisedInfo());
            });
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.SEARCH);
            AddUntilStep("the search is not seen", () => slot(RitsuSongSelectComponents.SEARCH).DrawableOf(RitsuComponentVersion.Stable)!.Parent!.Alpha == 0);
            AddStep("type in the stable search", () => SongSelect.ChildrenOfType<LegacySearchBox>().Single().ChildrenOfType<FocusedTextBox>().Single().Text = "nothing matches this");
            AddUntilStep("filter applied", () => SongSelect.ChildrenOfType<FilterControl>().Single().SearchQuery.Value == "nothing matches this");
        }

        [Test]
        public void StableCollectionListShowsOnlyWhileFiltering()
        {
            var collection = new BeatmapCollection("stable filter");
            CollectionDropdown dropdown() => SongSelect.ChildrenOfType<LegacySongSelectTop>().Single().ChildrenOfType<CollectionDropdown>().Single();

            ImportBeatmapForRuleset(0);
            AddStep("add a collection", () => Realm.Write(r => r.Add(collection)));
            setStable(true);
            LoadSongSelect();

            AddUntilStep("hidden with all beatmaps", () => dropdown().IsLoaded && dropdown().Alpha == 0);
            AddStep("filter by the collection", () => Config.SetValue(OsuSetting.SongSelectCollectionFilter, collection.ID.ToString()));
            AddUntilStep("shown", () => dropdown().Alpha == 1);
            AddStep("all beatmaps again", () => dropdown().Current.Value = dropdown().Items.First());
            AddUntilStep("hidden again", () => dropdown().Alpha == 0);
            AddStep("no collection filter", () => Config.SetValue(OsuSetting.SongSelectCollectionFilter, string.Empty));
        }

        [TestCase(GroupMode.None, false)]
        [TestCase(GroupMode.Collections, false)]
        [TestCase(GroupMode.None, true)]
        public void StableListIsSeen(GroupMode group, bool switchedOnTheScreen)
        {
            for (int i = 0; i < 3; i++)
                ImportBeatmapForRuleset(0);

            AddStep("group", () => Config.SetValue(OsuSetting.SongSelectGroupMode, group));
            if (!switchedOnTheScreen) setStable(true);
            LoadSongSelect();
            if (switchedOnTheScreen) setStable(true);
            AddWaitStep("let it settle", 20);

            AddUntilStep("a stable panel is on screen and drawn", () => SongSelect.ChildrenOfType<Screens.Select.Stable.StableCarouselPanel>()
                .Any(panel => panel.Item != null && panel.Body.DrawColourInfo.Colour.AverageColour.Linear.A > 0.5f
                              && SongSelect.ScreenSpaceDrawQuad.AABBFloat.Contains(panel.Body.ScreenSpaceDrawQuad.TopLeft + new Vector2(150, 20))));
            AddStep("group back", () => Config.SetValue(OsuSetting.SongSelectGroupMode, GroupMode.None));
        }

        [Test]
        public void HoveredStablePanelMeetsTheScreensEdge()
        {
            Screens.Select.Stable.StableCarouselPanel panel = null!;

            for (int i = 0; i < 3; i++)
                ImportBeatmapForRuleset(0);

            setStable(true);
            LoadSongSelect();
            AddWaitStep("let it settle", 20);

            AddUntilStep("point at a panel", () =>
            {
                foreach (var candidate in SongSelect.ChildrenOfType<Screens.Select.Stable.StableCarouselPanel>().Where(p => p.Item != null && p.Alpha > 0))
                {
                    InputManager.MoveMouseTo(candidate.Body.ScreenSpaceDrawQuad.TopLeft + new Vector2(150, 40));

                    if (InputManager.HoveredDrawables.Contains(candidate))
                    {
                        panel = candidate;
                        return true;
                    }
                }

                return false;
            });
            AddUntilStep("its right end comes to the screen's edge", () => panel.Body.ScreenSpaceDrawQuad.TopRight.X,
                () => Is.EqualTo(SongSelect.ScreenSpaceDrawQuad.TopRight.X
                                 - Screens.Select.Stable.StableCarouselPanel.HOVERED_MARGIN * panel.Body.ScreenSpaceDrawQuad.Width / Screens.Select.Stable.StableCarouselPanel.WIDTH).Within(2));
        }

        [Test]
        public void MixedVersionsWork()
        {
            ImportBeatmapForRuleset(0);
            saveInterface("mixed", frame(RitsuSongSelectComponents.BEATMAP_LIST, RitsuComponentVersion.Lazer), frame(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Stable));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.SEARCH);

            AddAssert("search is stable", () => slot(RitsuSongSelectComponents.SEARCH).Version.Value == RitsuComponentVersion.Stable);
            AddAssert("list is lazer", () => slot(RitsuSongSelectComponents.BEATMAP_LIST).Version.Value == RitsuComponentVersion.Lazer);
            AddUntilStep("stable search box has focus", () => SongSelect.ChildrenOfType<LegacySearchBox>().Single().ChildrenOfType<FocusedTextBox>().Single().HasFocus);

            AddStep("type in the stable search", () => SongSelect.ChildrenOfType<LegacySearchBox>().Single().ChildrenOfType<FocusedTextBox>().Single().Text = "nothing matches this");
            AddUntilStep("filter applied", () => SongSelect.ChildrenOfType<FilterControl>().Single().SearchQuery.Value == "nothing matches this");
            AddStep("clear the search", () => SongSelect.ChildrenOfType<LegacySearchBox>().Single().ChildrenOfType<FocusedTextBox>().Single().Text = string.Empty);
            WaitForFiltering();

            AddStep("select with the keyboard", () => InputManager.Key(Key.Right));
            AddUntilStep("selection moved", () => !Beatmap.IsDefault);
            AddStep("press enter", () => InputManager.Key(Key.Enter));
            AddUntilStep("player loader pushed", () => Stack.CurrentScreen is PlayerLoader);
        }

        [Test]
        public void MovedComponentStaysMovedAfterReload()
        {
            Vector2 moved = Vector2.Zero;

            ImportBeatmapForRuleset(0);
            saveInterface("first", frame(RitsuSongSelectComponents.LEADERBOARD, RitsuComponentVersion.Lazer));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.LEADERBOARD);
            AddUntilStep("frame on its component", () => offsetOf(RitsuSongSelectComponents.LEADERBOARD).Length < 1);

            AddStep("move the frame 120 px right and save", () =>
            {
                var f = frameOf(RitsuSongSelectComponents.LEADERBOARD);
                float before = f.ScreenSpaceDrawQuad.AABBFloat.X;
                f.X += 120;
                moved = new Vector2(f.ScreenSpaceDrawQuad.AABBFloat.X - before, 0);
                save("moved", f.CreateSerialisedInfo());
            });

            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.LEADERBOARD);
            AddUntilStep("still moved", () => Vector2.Distance(offsetOf(RitsuSongSelectComponents.LEADERBOARD), moved) < 1);
        }

        [Test]
        public void MissingComponentFallsBack()
        {
            ImportBeatmapForRuleset(0);
            saveInterface("no info", frame(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Stable));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.SEARCH);

            AddAssert("info has no frame", () => slot(RitsuSongSelectComponents.BEATMAP_INFO).Driver == null);
            AddAssert("info shows the option's version", () => slot(RitsuSongSelectComponents.BEATMAP_INFO).Version.Value == RitsuComponentVersion.Lazer);
            AddUntilStep("info where the screen puts it", () => offsetOf(RitsuSongSelectComponents.BEATMAP_INFO).Length < 1);
        }

        [Test]
        public void UnknownElementIsSkipped()
        {
            AddStep("save interface with an unknown element", () =>
            {
                var version = RitsuInterfaceVersion.CreateFrom("unknown", new Dictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]>
                {
                    [RitsuInterfaceZone.SongSelect] = new[] { frame(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Lazer) },
                });
                version.Layers[0].Elements.Add(new RitsuInterfaceElement { Info = new JObject { ["Type"] = "osu.Game.Ritsu.NoSuchElement, osu.Game" } });
                store.Save(version);
                store.ActiveID = version.ID;
            });

            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.SEARCH);
            AddAssert("every slot present", () => RitsuSongSelectComponents.OnScreen.Concat(RitsuSongSelectComponents.InFooter).All(id => SongSelect.Slots.ContainsKey(id)));
            AddAssert("only the frame was built", () => SongSelect.ChildrenOfType<RitsuMainComponent>().Count() == 1);
        }

        [Test]
        public void OptionIgnoredWithSavedInterface()
        {
            saveInterface("lazer search", frame(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Lazer));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.SEARCH);
            setStable(true);

            AddUntilStep("components without a frame follow the option", () => slot(RitsuSongSelectComponents.LEADERBOARD).Version.Value == RitsuComponentVersion.Stable);
            AddAssert("search stays lazer", () => slot(RitsuSongSelectComponents.SEARCH).Version.Value == RitsuComponentVersion.Lazer);
            AddAssert("song select uses the interface (no aspect lock)", () => SongSelect.UsesInterface);
        }

        [Test]
        public void FrameFollowsAfterResize()
        {
            ImportBeatmapForRuleset(0);
            saveInterface("resize", frame(RitsuSongSelectComponents.LEADERBOARD, RitsuComponentVersion.Lazer));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.LEADERBOARD);
            AddUntilStep("frame on its component", () => offsetOf(RitsuSongSelectComponents.LEADERBOARD).Length < 1);
            AddStep("move the frame 100 px right", () => frameOf(RitsuSongSelectComponents.LEADERBOARD).X += 100);

            AddStep("resize the screen", () => Stack.Padding = new MarginPadding { Top = Toolbar.HEIGHT, Right = 300 });
            AddUntilStep("frame matches its component's size", () =>
            {
                var bounds = slot(RitsuSongSelectComponents.LEADERBOARD).DefaultScreenBounds;
                var f = frameOf(RitsuSongSelectComponents.LEADERBOARD).ScreenSpaceDrawQuad.AABBFloat;
                return System.Math.Abs(f.Width - bounds.Width) < 1 && System.Math.Abs(f.Height - bounds.Height) < 1;
            });
            AddUntilStep("component drawn where the frame is", () =>
            {
                var s = slot(RitsuSongSelectComponents.LEADERBOARD);
                var f = frameOf(RitsuSongSelectComponents.LEADERBOARD).ScreenSpaceDrawQuad.AABBFloat.TopLeft;
                return Vector2.Distance(s.DrawableOf(s.Version.Value)!.ScreenSpaceDrawQuad.AABBFloat.TopLeft, f) < 1;
            });
            AddStep("restore the screen", () => Stack.Padding = new MarginPadding { Top = Toolbar.HEIGHT });
        }
    }
}
