// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Textures;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Graphics.Sprites;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Rulesets.Osu.UI.Cursor;
using osu.Game.Screens.Play;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.Play.Leaderboards;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Resources;
using osu.Game.Users.Drawables;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneWorkshopPreview : ScreenTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        private SkinWorkshopScreen workshop = null!;
        private WorkshopPreview preview => workshop.PreviewArea;
        private Player? previewPlayer => preview.ChildrenOfType<Player>().SingleOrDefault();
        private GameplayClockContainer previewClock => preview.ChildrenOfType<GameplayClockContainer>().Single();
        private DrawableOsuRuleset? previewRuleset => preview.ChildrenOfType<DrawableOsuRuleset>().SingleOrDefault();
        private Colour4? cursorTint => (previewRuleset?.Cursor as OsuCursorContainer)?.ActiveCursor
                                                                                     .ChildrenOfType<LegacyCursor>().SingleOrDefault()?.ExpandTarget?.Colour;

        public override void TearDownSteps()
        {
            AddStep("discard unsaved edits", () =>
            {
                if (workshop?.IsCurrentScreen() == true)
                    workshop.Draft.Value = skins.RetouchStore.Load(workshop.EditedSkin.Value.ID);
            });

            base.TearDownSteps();
        }

        [Test]
        public void PreviewUsesDraft()
        {
            Live<SkinInfo> originalInfo = null!;
            Skin originalSkin = null!;
            SkinRetouchResolver? originalRetouches = null;
            string saved = null!;
            WorkingBeatmap originalBeatmap = null!;
            IBeatmap originalParsedBeatmap = null!;
            var lastPlayed = DateTimeOffset.UtcNow.AddDays(-1);
            var userSettings = new BeatmapUserSettings { Offset = 42 };
            RulesetInfo originalRuleset = null!;
            IReadOnlyList<Mod> originalMods = null!;
            var timer = new Stopwatch();

            openWorkshop(() =>
            {
                var imported = beatmaps.Import(new ImportTask(TestResources.GetQuickTestBeatmapForImport())).GetResultSafely();
                return beatmaps.GetWorkingBeatmap(imported!.Value.Beatmaps.First(info => info.Ruleset.OnlineID == 0));
            }, () =>
            {
                originalInfo = skins.CurrentSkinInfo.Value;
                originalSkin = skins.CurrentSkin.Value;
                originalRetouches = originalSkin.Retouches;
                saved = JsonConvert.SerializeObject(skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN));
                originalBeatmap = Beatmap.Value;
                originalParsedBeatmap = originalBeatmap.Beatmap;
                originalParsedBeatmap.BeatmapInfo.LastPlayed = lastPlayed;
                originalParsedBeatmap.BeatmapInfo.UserSettings = userSettings;
                originalRuleset = Ruleset.Value;
                originalMods = SelectedMods.Value;
            });

            AddUntilStep("original cursor loaded", () => cursorTint == Colour4.White);
            AddStep("apply draft tint", () =>
            {
                timer.Restart();
                setTint();
            });
            AddUntilStep("draft reaches the gameplay cursor", () =>
            {
                if (cursorTint != Colour4.Red)
                    return false;

                timer.Stop();
                return true;
            });
            AddAssert("tint appeared within one second", () => timer.Elapsed < TimeSpan.FromSeconds(1));
            AddAssert("current skin selection unchanged", () => ReferenceEquals(originalInfo, skins.CurrentSkinInfo.Value));
            AddAssert("current skin and resolver unchanged", () => ReferenceEquals(originalSkin, skins.CurrentSkin.Value)
                                                                   && ReferenceEquals(originalRetouches, originalSkin.Retouches));
            AddAssert("saved retouches unchanged", () => JsonConvert.SerializeObject(skins.RetouchStore.Load(workshop.EditedSkin.Value.ID)), () => Is.EqualTo(saved));
            AddAssert("osu! replay is active", () => previewRuleset?.HasReplayLoaded.Value == true);
            AddAssert("global map and parsed metadata unchanged", () => ReferenceEquals(originalBeatmap, Beatmap.Value)
                                                                      && ReferenceEquals(originalParsedBeatmap, Beatmap.Value.Beatmap)
                                                                      && ReferenceEquals(userSettings, originalParsedBeatmap.BeatmapInfo.UserSettings)
                                                                      && originalParsedBeatmap.BeatmapInfo.LastPlayed == lastPlayed);
            AddAssert("global ruleset unchanged", () => ReferenceEquals(originalRuleset, Ruleset.Value));
            AddAssert("global mods unchanged", () => ReferenceEquals(originalMods, SelectedMods.Value));
            AddAssert("preview owns its beatmap and user settings", () =>
            {
                var player = previewPlayer!;
                var previewInfo = player.Score.ScoreInfo.BeatmapInfo!;
                return previewInfo.Hash == originalBeatmap.BeatmapInfo.Hash
                       && !ReferenceEquals(previewInfo, originalBeatmap.BeatmapInfo)
                       && !ReferenceEquals(previewInfo.UserSettings, originalBeatmap.BeatmapInfo.UserSettings)
                       && !ReferenceEquals(player.GameplayState.Beatmap, originalParsedBeatmap)
                       && !ReferenceEquals(player.GameplayState.Beatmap.HitObjects[0], originalParsedBeatmap.HitObjects[0]);
            });
        }

        [Test]
        public void CompareShowsOriginal()
        {
            openWorkshop(() => CreateWorkingBeatmap(new OsuRuleset().RulesetInfo));
            AddUntilStep("original cursor loaded", () => cursorTint == Colour4.White);
            AddStep("tint cursor", setTint);
            AddUntilStep("draft applied", () => cursorTint == Colour4.Red);

            Player player = null!;
            double beforeCompare = 0;
            AddStep("compare with original", () =>
            {
                player = previewPlayer!;
                beforeCompare = previewClock.CurrentTime;
                workshop.ComparingOriginal.Value = true;
            });
            AddUntilStep("untouched cursor is white", () => cursorTint == Colour4.White);
            AddStep("show draft again", () => workshop.ComparingOriginal.Value = false);
            AddUntilStep("retouched cursor is red again", () => cursorTint == Colour4.Red);
            AddAssert("compare kept the same player", () => ReferenceEquals(player, previewPlayer));
            AddUntilStep("autoplay advances through compare", () => previewClock.CurrentTime > beforeCompare + 100);
        }

        [Test]
        public void DummyBeatmapShowsEmptyState()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            assertEmptyPreview();
        }

        [Test]
        public void ManiaBeatmapShowsEmptyState()
        {
            openWorkshop(() => CreateWorkingBeatmap(new ManiaRuleset().RulesetInfo));
            assertEmptyPreview();
        }

        [Test]
        public void ReplacedAndExitedSkinsAreDisposed()
        {
            openWorkshop(() => CreateWorkingBeatmap(new OsuRuleset().RulesetInfo));
            AddUntilStep("gameplay loaded", () => cursorTint == Colour4.White);

            SkinRetouchResolver? first = null;
            SkinRetouchResolver? second = null;
            AddStep("hide approach circles", () => workshop.Draft.Value = new SkinRetouches { ShowApproachCircles = false });
            AddUntilStep("first resolver serves a texture", () => hasHiddenTexture(first = previewSkin().Retouches));
            AddStep("replace draft", () => workshop.Draft.Value = new SkinRetouches { ShowApproachCircles = false, CursorTint = Colour4.Red.ToHex() });
            AddUntilStep("new draft appears", () => cursorTint == Colour4.Red);
            AddUntilStep("replaced resolver was disposed", () => !hasHiddenTexture(first));
            AddStep("capture active resolver and close workshop", () =>
            {
                second = previewSkin().Retouches;
                Assert.That(hasHiddenTexture(second), Is.True);
                workshop.Draft.Value = skins.RetouchStore.Load(workshop.EditedSkin.Value.ID);
                var player = previewPlayer!;
                var clock = previewClock;
                workshop.Exit();

                Assert.That(previewPlayer, Is.Null);
                Assert.That(player.Parent, Is.Null);
                Assert.That(clock.IsRunning, Is.False);
            });
            AddUntilStep("active resolver was disposed on exit", () => !hasHiddenTexture(second));
        }

        [Test]
        public void PreviewDoesNotLoadOnlineHudOrRequestApi()
        {
            var requests = new ConcurrentQueue<APIRequest>();
            openWorkshop(() => CreateWorkingBeatmap(new OsuRuleset().RulesetInfo), () =>
            {
                ((DummyAPIAccess)API).HandleRequest = request =>
                {
                    requests.Enqueue(request);
                    return false;
                };
            });

            AddUntilStep("autoplay started", () => previewRuleset?.HasReplayLoaded.Value == true && previewClock.IsRunning);
            AddAssert("no leaderboard, spectator list or avatar was loaded", () =>
                !preview.ChildrenOfType<SoloGameplayLeaderboardProvider>().Any()
                && !preview.ChildrenOfType<DrawableGameplayLeaderboard>().Any()
                && !preview.ChildrenOfType<SpectatorList>().Any()
                && !preview.ChildrenOfType<DrawableAvatar>().Any());
            AddAssert("no API requests were made", () => requests, () => Is.Empty);
            AddStep("stop tracing API requests", () => ((DummyAPIAccess)API).HandleRequest = null);
        }

        [Test]
        public void LiveBeatmapSwitchReplacesPlayback()
        {
            openWorkshop(() => CreateWorkingBeatmap(new OsuRuleset().RulesetInfo));
            AddUntilStep("first beatmap is playing", () => previewRuleset?.HasReplayLoaded.Value == true && previewClock.IsRunning);

            Player firstPlayer = null!;
            GameplayClockContainer firstClock = null!;
            WorkingBeatmap secondMap = null!;
            AddStep("switch global osu! map", () =>
            {
                firstPlayer = previewPlayer!;
                firstClock = previewClock;
                Beatmap.Value = secondMap = CreateWorkingBeatmap(new OsuRuleset().RulesetInfo);
            });

            AddUntilStep("replacement beatmap is playing", () =>
                previewPlayer is { LoadedBeatmapSuccessfully: true } player
                && player.Score.ScoreInfo.BeatmapInfo?.OnlineID == secondMap.BeatmapInfo.OnlineID && previewClock.IsRunning);
            AddAssert("old player detached and stopped", () => firstPlayer.Parent == null && !firstClock.IsRunning);
            AddAssert("global map still points at the replacement", () => ReferenceEquals(Beatmap.Value, secondMap));

            AddStep("switch to dummy map", () => Beatmap.Value = new DummyWorkingBeatmap(Audio, null));
            assertEmptyPreview();
        }

        [Test]
        public void RapidDraftEditsBuildOneSkin()
        {
            openWorkshop(() => CreateWorkingBeatmap(new OsuRuleset().RulesetInfo));
            AddUntilStep("original cursor loaded", () => cursorTint == Colour4.White);

            int rebuilds = 0;
            void countRebuild() => rebuilds++;

            AddStep("edit the draft on successive frames", () =>
            {
                preview.SourceChanged += countRebuild;
                workshop.Draft.Value = new SkinRetouches { CursorTint = Colour4.Blue.ToHex() };
                Scheduler.AddDelayed(() => workshop.Draft.Value = new SkinRetouches { CursorTint = Colour4.Green.ToHex() }, 35);
                Scheduler.AddDelayed(setTint, 70);
            });

            AddUntilStep("only the final tint is applied", () => cursorTint == Colour4.Red);
            AddAssert("exactly one source rebuild", () => rebuilds, () => Is.EqualTo(1));
            AddStep("stop counting rebuilds", () => preview.SourceChanged -= countRebuild);
        }

        private Skin previewSkin() => (Skin)preview.AllSources.First();

        private static bool hasHiddenTexture(SkinRetouchResolver? resolver)
            => resolver?.TryGetTexture("approachcircle", WrapMode.None, WrapMode.None, out _) == true;

        private void setTint() => workshop.Draft.Value = new SkinRetouches { CursorTint = Colour4.Red.ToHex() };

        private void openWorkshop(Func<WorkingBeatmap> beatmap, Action? beforeOpen = null)
        {
            AddStep("set global map and ruleset", () =>
            {
                Beatmap.Value = beatmap();
                Ruleset.Value = new ManiaRuleset().RulesetInfo;
                SelectedMods.Value = new Mod[] { new ManiaModNoFail() };
            });
            if (beforeOpen != null)
                AddStep("capture state before opening the workshop", beforeOpen);

            AddStep("open workshop with classic skin", () => LoadScreen(workshop = new SkinWorkshopScreen(DefaultLegacySkin.CreateInfo())));
            AddUntilStep("workshop preview loaded", () => workshop.IsCurrentScreen() && preview.IsLoaded);
        }

        private void assertEmptyPreview()
        {
            AddUntilStep("select an osu! map message shown", () => preview.ChildrenOfType<OsuSpriteText>()
                                                                        .Any(text => text.IsPresent && text.Text.ToString() == "Select an osu! map to preview"));
            AddAssert("preview has no player", () => !preview.ChildrenOfType<Player>().Any());
        }
    }
}
