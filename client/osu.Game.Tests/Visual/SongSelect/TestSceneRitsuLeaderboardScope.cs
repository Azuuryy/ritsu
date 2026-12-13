// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Configuration;
using osu.Game.Graphics.Sprites;
using osu.Game.LocalPriority;
using osu.Game.Offline;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Play.Leaderboards;
using osu.Game.Screens.Select;
using osu.Game.Skinning.Select;
using osu.Game.Tests.Resources;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneRitsuLeaderboardScope : OsuGameTestScene
    {
        [Test]
        public void TestLocalStatusChangesWithProfile()
        {
            BeatmapInfo selected = null!;
            AddStep("import ranked beatmap", () =>
            {
                var set = TestResources.CreateTestBeatmapSetInfo(2);
                set.Status = BeatmapOnlineStatus.Ranked;
                foreach (var map in set.Beatmaps)
                    map.Status = BeatmapOnlineStatus.Ranked;
                selected = Game.BeatmapManager.Import(set)!.Value.Beatmaps.First();
            });
            AddStep("enter song select", () => Game.ChildrenOfType<ButtonSystem>().Single().OnSolo?.Invoke());
            AddUntilStep("song select is current", () => Game.ScreenStack.CurrentScreen is SoloSongSelect select && select.CarouselItemsPresented);
            AddStep("select beatmap", () => Game.Beatmap.Value = Game.BeatmapManager.GetWorkingBeatmap(selected, true));
            string displayedStatus() => Game.ChildrenOfType<BeatmapTitleWedge>().Single().ChildrenOfType<BeatmapSetOnlineStatusPill>()
                .Single().ChildrenOfType<OsuSpriteText>().Single().Text.ToString();
            AddUntilStep("ranked status shown", () => displayedStatus() == "RANKED");
            AddStep("exclude difficulty", () =>
            {
                var profiles = Game.Dependencies.Get<RitsuProfileManager>();
                profiles.SetBeatmapScoresIncludedInPP(profiles.ActiveProfileId, selected.ID, false, selected.BeatmapSet!.ID);
            });
            AddUntilStep("unranked status shown", () => displayedStatus() == "UNRANKED");
            AddStep("switch to another profile", () => Game.Dependencies.Get<RitsuProfileManager>().AddProfile("Other"));
            AddUntilStep("ranked status restored for other profile", () => displayedStatus() == "RANKED");
            AddAssert("shared status unchanged", () => selected.Status == BeatmapOnlineStatus.Ranked);
        }

        [Test]
        public void TestClassicProfileCardOpensProfile()
        {
            AddStep("enable classic layout", () => Game.Dependencies.Get<OsuConfigManager>().SetValue(OsuSetting.ToriiLegacyFooterUseSkin, true));
            AddUntilStep("the profile screens are loaded", () => Game.ChildrenOfType<LocalProfileSwitcher>().Any(o => o.IsLoaded));
            AddStep("enter song select", () => Game.ChildrenOfType<ButtonSystem>().Single().OnSolo?.Invoke());
            AddUntilStep("the card is there", () => Game.ChildrenOfType<LegacyFooterUser>().Any(card => card.IsLoaded && card.IsPresent));
            closeWelcome();
            AddUntilStep("the cursor is on the card", () =>
            {
                var card = Game.ChildrenOfType<LegacyFooterUser>().Last(c => c.IsPresent);
                InputManager.MoveMouseTo(card);
                return InputManager.HoveredDrawables.Contains(card);
            });
            AddStep("click it", () => InputManager.Click(MouseButton.Left));
            AddUntilStep("the profile or its chooser opens", () => Game.ChildrenOfType<LocalProfileOverlay>().Any(o => o.State.Value == Visibility.Visible)
                                                                   || Game.ChildrenOfType<LocalProfileSwitcher>().Any(o => o.State.Value == Visibility.Visible));
            AddStep("restore defaults", () => Game.Dependencies.Get<OsuConfigManager>().SetValue(OsuSetting.ToriiLegacyFooterUseSkin, false));
        }

        [Test]
        public void TestClassicModeButtonChangesRuleset()
        {
            LegacyModeMenu menu() => Game.ChildrenOfType<LegacyModeMenu>().Last();

            void clickOnce(System.Func<osu.Framework.Graphics.Drawable> target)
            {
                AddUntilStep("point at it", () =>
                {
                    var drawable = target();
                    InputManager.MoveMouseTo(drawable);
                    return InputManager.HoveredDrawables.Contains(drawable);
                });
                AddStep("click", () => InputManager.Click(MouseButton.Left));
            }

            AddStep("enable classic layout", () => Game.Dependencies.Get<OsuConfigManager>().SetValue(OsuSetting.ToriiLegacyFooterUseSkin, true));
            AddStep("enter song select", () => Game.ChildrenOfType<ButtonSystem>().Single().OnSolo?.Invoke());
            AddUntilStep("the button is there", () => Game.ChildrenOfType<LegacyRulesetFooterButton>().Any(b => b.IsLoaded && b.IsPresent));
            closeWelcome();
            AddAssert("it shows the mode's icon", () => Game.ChildrenOfType<LegacyRulesetFooterButton>().Last().ModeIcon.Texture != null);
            clickOnce(() => Game.ChildrenOfType<LegacyRulesetFooterButton>().Last(b => b.IsPresent));
            AddUntilStep("the modes are offered", () => menu().State.Value == Visibility.Visible);
            AddAssert("each is named", () => menu().Entry("taiko").ChildrenOfType<OsuSpriteText>().Single().Text.ToString() == "osu!taiko");
            clickOnce(() => menu().Entry("taiko"));
            AddUntilStep("the mode changes", () => Game.Ruleset.Value.ShortName == "taiko");
            AddAssert("the menu closes", () => menu().State.Value == Visibility.Hidden);
            AddStep("restore defaults", () =>
            {
                Game.Ruleset.Value = Game.Dependencies.Get<osu.Game.Rulesets.RulesetStore>().GetRuleset(0)!;
                Game.Dependencies.Get<OsuConfigManager>().SetValue(OsuSetting.ToriiLegacyFooterUseSkin, false);
            });
        }

        // A fresh game greets with a popup over the screen.
        private void closeWelcome() => AddStep("close the welcome", () =>
        {
            foreach (var popup in Game.ChildrenOfType<osu.Game.Overlays.ToriiBriefing.ToriiBriefingOverlay>())
                popup.Hide();
            foreach (var hint in Game.ChildrenOfType<osu.Game.Overlays.ToriiBriefing.ToriiFeatureHintOverlay>().ToArray())
                hint.Expire();
        });

        [Test]
        public void TestClassicProfileCardShowsLocalProfile()
        {
            LocalProfileManager profiles = null!;

            bool cardShows(string text) => Game.ChildrenOfType<LegacyFooterUser>().Any(card => card.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == text));

            AddStep("enable classic layout", () => Game.Dependencies.Get<OsuConfigManager>().SetValue(OsuSetting.ToriiLegacyFooterUseSkin, true));
            AddStep("play on a local profile", () =>
            {
                profiles = Game.Dependencies.Get<LocalProfileManager>();
                profiles.Switch(profiles.CreateProfile("CardOwner").Id);
            });
            AddStep("enter song select", () => Game.ChildrenOfType<ButtonSystem>().Single().OnSolo?.Invoke());
            AddUntilStep("the card names the profile", () => cardShows("CardOwner"));
            AddUntilStep("with its pp", () => cardShows("Performance:0pp"));
            AddAssert("and its accuracy", () => Game.ChildrenOfType<LegacyFooterUser>().Any(card => card.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString().StartsWith("Accuracy:", System.StringComparison.Ordinal))));
            AddAssert("no level", () => !Game.ChildrenOfType<LegacyFooterUser>().Any(card => card.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString().StartsWith("Lv", System.StringComparison.Ordinal))));
            AddStep("leave the profile", () => profiles.Switch(null));
            AddUntilStep("the card forgets it", () => !cardShows("CardOwner") && !cardShows("Performance:0pp"));
            AddStep("restore defaults", () => Game.Dependencies.Get<OsuConfigManager>().SetValue(OsuSetting.ToriiLegacyFooterUseSkin, false));
        }

        [Test]
        public void TestScopeFollowsBothLayouts()
        {
            var config = () => Game.Dependencies.Get<OsuConfigManager>();
            var songSelect = () => (SoloSongSelect)Game.ScreenStack.CurrentScreen;
            AddStep("start with all profiles", () => config().SetValue(OsuSetting.RitsuLeaderboardScope, BeatmapLeaderboardScope.LocalAll));
            AddStep("enter song select", () => Game.ChildrenOfType<ButtonSystem>().Single().OnSolo?.Invoke());
            AddUntilStep("song select is current", () => Game.ScreenStack.CurrentScreen is SoloSongSelect select && select.CarouselItemsPresented);
            AddUntilStep("wait for modern leaderboard", () => songSelect().ChildrenOfType<BeatmapDetailsArea.Header>().Any());
            AddAssert("modern restores scope", () => songSelect().ChildrenOfType<BeatmapDetailsArea.Header>().Single().Scope.Value == BeatmapLeaderboardScope.LocalAll);
            AddStep("enable classic layout", () => config().SetValue(OsuSetting.ToriiLegacyFooterUseSkin, true));
            AddUntilStep("classic restores scope", () => songSelect().ChildrenOfType<LegacyLeaderboard>().Any(leaderboard => leaderboard.IsLoaded && leaderboard.Scope.Value == BeatmapLeaderboardScope.LocalAll));
            AddStep("select current profile in classic", () => songSelect().ChildrenOfType<LegacyLeaderboard>().Single().Scope.Value = BeatmapLeaderboardScope.Local);
            AddAssert("choice stored", () => config().Get<BeatmapLeaderboardScope>(OsuSetting.RitsuLeaderboardScope) == BeatmapLeaderboardScope.Local);
            AddStep("enable modern layout", () => config().SetValue(OsuSetting.ToriiLegacyFooterUseSkin, false));
            AddUntilStep("modern follows classic", () => songSelect().ChildrenOfType<BeatmapDetailsArea.Header>().Single().Scope.Value == BeatmapLeaderboardScope.Local);
            AddStep("select all profiles in modern", () =>
                ((Bindable<BeatmapLeaderboardScope>)songSelect().ChildrenOfType<BeatmapDetailsArea.Header>().Single().Scope).Value = BeatmapLeaderboardScope.LocalAll);
            AddAssert("choice stored again", () => config().Get<BeatmapLeaderboardScope>(OsuSetting.RitsuLeaderboardScope) == BeatmapLeaderboardScope.LocalAll);
            AddStep("re-enable classic layout", () => config().SetValue(OsuSetting.ToriiLegacyFooterUseSkin, true));
            AddUntilStep("classic follows modern", () => songSelect().ChildrenOfType<LegacyLeaderboard>().Any(leaderboard => leaderboard.IsLoaded && leaderboard.Scope.Value == BeatmapLeaderboardScope.LocalAll));
            AddStep("restore defaults", () =>
            {
                config().SetValue(OsuSetting.RitsuLeaderboardScope, BeatmapLeaderboardScope.Local);
                config().SetValue(OsuSetting.ToriiLegacyFooterUseSkin, false);
            });
        }
    }
}
