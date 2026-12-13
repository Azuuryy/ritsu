// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Online;
using osu.Game.Screens.Select;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Tests.Visual.Online;
using osuTK;

namespace osu.Game.Tests.Visual.SongSelect
{
    /// <summary>Ritsu: Song Select's own components each sit in a slot an interface can drive (Interface Workshop, part 1a).</summary>
    public partial class TestSceneSongSelectSlots : SongSelectTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        // The stable footer shows the player's card.
        [Cached(typeof(LocalUserStatisticsProvider))]
        private readonly TestSceneUserPanel.TestUserStatisticsProvider statisticsProvider = new TestSceneUserPanel.TestUserStatisticsProvider();

        private RitsuMainComponentSlot slot(string id) => SongSelect.Slots[id];

        private void setStable(bool stable) => AddStep($"stable-style song select {(stable ? "on" : "off")}", () => Config.SetValue(OsuSetting.ToriiLegacyFooterUseSkin, stable));

        [TearDownSteps]
        public void TearDownSteps() => setStable(false);

        [Test]
        public void EverySlotExists()
        {
            LoadSongSelect();
            // Ritsu: the footer lends the Play button too, and a game-less scene has the footer but no top bar (part 2b).
            AddAssert("one slot per component", () => SongSelect.Slots.Keys.OrderBy(k => k).SequenceEqual(RitsuSongSelectComponents.OnScreen.Concat(RitsuSongSelectComponents.InFooter)
                                                                                                          .Append(RitsuSongSelectComponents.PLAY_BUTTON).OrderBy(k => k)));
            AddAssert("song select lends its slots", () => RitsuSongSelectComponents.OnScreen.Concat(RitsuSongSelectComponents.InFooter).All(id => ((IRitsuMainComponentHost)SongSelect).SlotFor(id) == SongSelect.Slots[id]));
        }

        [Test]
        public void OptionOffShowsLazer()
        {
            setStable(false);
            LoadSongSelect();
            AddUntilStep("lazer versions", () => new[] { RitsuSongSelectComponents.BEATMAP_LIST, RitsuSongSelectComponents.BEATMAP_INFO, RitsuSongSelectComponents.SEARCH, RitsuSongSelectComponents.LEADERBOARD }
                .All(id => slot(id).Version.Value == RitsuComponentVersion.Lazer));
            AddAssert("active mods hidden", () => !slot(RitsuSongSelectComponents.ACTIVE_MODS).ShownByDefault.Value);
            AddUntilStep("stable search hidden", () => slot(RitsuSongSelectComponents.SEARCH).PartOf(RitsuComponentVersion.Stable)!.Alpha == 0);
            AddUntilStep("lazer search shown", () => slot(RitsuSongSelectComponents.SEARCH).PartOf(RitsuComponentVersion.Lazer)!.Alpha == 1);
        }

        [Test]
        public void OptionOnShowsStable()
        {
            setStable(true);
            LoadSongSelect();
            AddUntilStep("stable versions", () => new[] { RitsuSongSelectComponents.BEATMAP_INFO, RitsuSongSelectComponents.SEARCH, RitsuSongSelectComponents.LEADERBOARD, RitsuSongSelectComponents.ACTIVE_MODS }
                .All(id => slot(id).Version.Value == RitsuComponentVersion.Stable));
            AddAssert("beatmap list is stable too", () => slot(RitsuSongSelectComponents.BEATMAP_LIST).Version.Value == RitsuComponentVersion.Stable);
            AddAssert("active mods shown", () => slot(RitsuSongSelectComponents.ACTIVE_MODS).ShownByDefault.Value);
            AddUntilStep("stable leaderboard shown", () => slot(RitsuSongSelectComponents.LEADERBOARD).PartOf(RitsuComponentVersion.Stable)!.Alpha == 1);
            AddUntilStep("lazer details hidden", () => slot(RitsuSongSelectComponents.LEADERBOARD).PartOf(RitsuComponentVersion.Lazer)!.Alpha == 0);
        }

        [Test]
        public void SwitchingTheOptionSwitchesEverySlot()
        {
            setStable(false);
            LoadSongSelect();
            setStable(true);
            AddUntilStep("search is stable", () => slot(RitsuSongSelectComponents.SEARCH).Version.Value == RitsuComponentVersion.Stable);
            setStable(false);
            AddUntilStep("search is lazer", () => slot(RitsuSongSelectComponents.SEARCH).Version.Value == RitsuComponentVersion.Lazer);
        }

        [Test]
        public void OutlinesAreTheComponentsNotTheScreen()
        {
            setStable(true);
            LoadSongSelect();
            AddUntilStep("stable leaderboard narrower than the screen", () =>
            {
                var bounds = slot(RitsuSongSelectComponents.LEADERBOARD).DefaultScreenBounds;
                return bounds.Width > 0 && bounds.Width < SongSelect.ScreenSpaceDrawQuad.Width / 2;
            });
            AddAssert("stable info narrower than the screen", () => slot(RitsuSongSelectComponents.BEATMAP_INFO).DefaultScreenBounds.Width < SongSelect.ScreenSpaceDrawQuad.Width);
        }

        [Test]
        public void SkinChangeKeepsMovedStableComponent()
        {
            setStable(true);
            LoadSongSelect();
            float defaultX = 0;
            AddUntilStep("stable info loaded", () => slot(RitsuSongSelectComponents.BEATMAP_INFO).DrawableOf(RitsuComponentVersion.Stable) is Drawable d && d.IsLoaded);
            AddStep("drive info 50 px right", () =>
            {
                defaultX = slot(RitsuSongSelectComponents.BEATMAP_INFO).DefaultScreenBounds.X;
                slot(RitsuSongSelectComponents.BEATMAP_INFO).Claim(SongSelect);
                slot(RitsuSongSelectComponents.BEATMAP_INFO).Drive(new Vector2(50, 0), Vector2.One);
            });
            Drawable? before = null;
            AddStep("note info", () => before = slot(RitsuSongSelectComponents.BEATMAP_INFO).DrawableOf(RitsuComponentVersion.Stable));
            AddStep("change skin", () => skins.CurrentSkinInfo.Value = DefaultLegacySkin.CreateInfo().ToLiveUnmanaged());
            AddUntilStep("info rebuilt", () => slot(RitsuSongSelectComponents.BEATMAP_INFO).DrawableOf(RitsuComponentVersion.Stable) is Drawable d && d != before && d.IsLoaded);
            AddAssert("still 50 px right", () =>
            {
                var info = slot(RitsuSongSelectComponents.BEATMAP_INFO).PartOf(RitsuComponentVersion.Stable)!.ChildrenOfType<LegacyBeatmapInfoPanel>().Single();
                return System.Math.Abs(info.ScreenSpaceDrawQuad.AABBFloat.X - defaultX - 50) < 2;
            });
        }
    }
}
