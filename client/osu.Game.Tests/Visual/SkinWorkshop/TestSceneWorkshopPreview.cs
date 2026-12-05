// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
// Ritsu: verify the music position against the platform and configured offsets.
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Audio;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Textures;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics.Sprites;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.Osu.Skinning;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Rulesets.Osu.UI.Cursor;
using osu.Game.Screens.Play;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.Play.Leaderboards;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Beatmaps;
using osu.Game.Tests.Resources;
using osu.Game.Users.Drawables;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneWorkshopPreview : ScreenTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        // Ritsu: drive the same global offset as the gameplay clock.
        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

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
        // Ritsu: cover initial sync, transport changes and read-only ownership.
        public void PreviewFollowsNowPlaying()
        {
            const double user_offset = 37;
            const double beatmap_offset = 23;
            const double tolerance = 20;

            DrawableTrack track = null!;
            (double Position, double Rate, bool Running) before = default;
            double previousOffset = 0;
            double expectedTime() => track.CurrentTime + expectedOffset();
            double expectedOffset()
            {
                double platform = RuntimeInfo.OS == RuntimeInfo.Platform.Windows ? FramedBeatmapClock.WINDOWS_BASE_AUDIO_OFFSET : 0;
                if (RuntimeInfo.OS == RuntimeInfo.Platform.Windows && Audio.UseExperimentalWasapi.Value)
                    platform += FramedBeatmapClock.WINDOWS_EXPERIMENTAL_AUDIO_OFFSET;

                return (user_offset + platform) * track.Rate + beatmap_offset;
            }

            openWorkshop(() =>
            {
                var map = new TestWorkingBeatmap(new TestBeatmap(new OsuRuleset().RulesetInfo), audioManager: Audio);
                map.BeatmapInfo.UserSettings = new BeatmapUserSettings { Offset = beatmap_offset };
                return map;
            }, () =>
            {
                previousOffset = config.Get<double>(OsuSetting.AudioOffset);
                config.SetValue(OsuSetting.AudioOffset, user_offset);
                track = MusicController.CurrentTrack;
                track.Stop();
                track.AddAdjustment(AdjustableProperty.Tempo, new BindableDouble(1.25));
                track.Seek(4242);
                before = (track.CurrentTime, track.Rate, track.IsRunning);
            });

            AddUntilStep("first loaded replay frame matches paused music with gameplay offsets", () =>
            {
                if (previewRuleset?.HasReplayLoaded.Value != true || !previewRuleset.IsLoaded)
                    return false;

                Assert.That(previewClock.CurrentTime, Is.EqualTo(expectedTime()).Within(1));
                Assert.That(previewRuleset.FrameStableClock.CurrentTime, Is.EqualTo(expectedTime()).Within(1));
                Assert.That(previewClock.IsPaused.Value, Is.True);
                return true;
            });
            AddAssert("opening the preview preserved the track snapshot", () =>
                (track.CurrentTime, track.Rate, track.IsRunning) == before && ReferenceEquals(track, MusicController.CurrentTrack));
            AddAssert("preview follows the adjusted track rate", () => previewClock.Rate, () => Is.EqualTo(1.25));

            double? firstSeekFrame = null;
            AddStep("seek the paused track via Now Playing", () =>
            {
                var replayClock = previewRuleset!.FrameStableClock;
                SchedulerAfterChildren.Add(captureSeekFrame);
                MusicController.SeekTo(11500);

                void captureSeekFrame()
                {
                    if (track.CurrentTime != 11500)
                    {
                        Schedule(() => SchedulerAfterChildren.Add(captureSeekFrame));
                        return;
                    }

                    firstSeekFrame = replayClock.CurrentTime;
                }
            });
            AddUntilStep("seek reaches the replay on the first frame", () => firstSeekFrame.HasValue);
            AddAssert("seek includes gameplay offsets and stays paused", () =>
                Math.Abs(firstSeekFrame!.Value - expectedTime()) < 1 && previewClock.IsPaused.Value && !previewClock.IsRunning);

            AddStep("resume track", () => MusicController.Play(requestedByUser: true));
            AddUntilStep("preview follows playing audio", () => previewClock.IsRunning && !previewClock.IsPaused.Value && track.CurrentTime > 11600);
            AddAssert("running preview keeps the same position", () => Math.Abs(previewRuleset!.FrameStableClock.CurrentTime - expectedTime()) < tolerance);

            AddStep("pause track", () => MusicController.Stop(requestedByUser: true));
            AddUntilStep("preview follows the pause", () => !track.IsRunning && !previewClock.IsRunning && previewClock.IsPaused.Value);
            AddAssert("paused preview stays at the paused position", () => previewClock.CurrentTime, () => Is.EqualTo(expectedTime()).Within(1));

            AddStep("restart the track from its restart point", () =>
            {
                track.RestartPoint = 1250;
                MusicController.Play(restart: true, requestedByUser: true);
            });
            AddUntilStep("preview follows the restarted track", () => previewClock.IsRunning && previewClock.CurrentTime < 3000);
            AddAssert("replay rewinds with restarted audio", () => Math.Abs(previewRuleset!.FrameStableClock.CurrentTime - expectedTime()) < tolerance);

            AddStep("seek close to the track loop point", () =>
            {
                track.Looping = true;
                Assert.That(track.Seek(track.Length - 100), Is.True);
            });
            AddUntilStep("track and replay wrap to the restart point", () =>
                track.IsRunning && track.CurrentTime >= 1250 && track.CurrentTime < 3000
                                && Math.Abs(previewRuleset!.FrameStableClock.CurrentTime - expectedTime()) < tolerance);

            AddStep("close workshop while music is playing", () =>
            {
                before = (track.CurrentTime, track.Rate, track.IsRunning);
                workshop.Exit();
                config.SetValue(OsuSetting.AudioOffset, previousOffset);
            });
            AddAssert("music keeps playing at the same rate after exit", () =>
                ReferenceEquals(track, MusicController.CurrentTrack) && track.IsRunning && before.Running && track.Rate == before.Rate && track.CurrentTime >= before.Position);
        }

        [Test]
        public void LiveBeatmapSwitchReplacesPlayback()
        {
            openWorkshop(() => CreateWorkingBeatmap(new OsuRuleset().RulesetInfo), () => MusicController.CurrentTrack.Seek(4242));
            AddUntilStep("first beatmap is playing", () => previewRuleset?.HasReplayLoaded.Value == true && previewClock.IsRunning);
            // Ritsu: verify initial sync when the track was already running.
            AddAssert("first replay uses the sampled music time", () => previewRuleset!.FrameStableClock.CurrentTime, () => Is.EqualTo(previewClock.CurrentTime));
            AddAssert("first replay starts at the seeked position", () => previewClock.CurrentTime, () => Is.GreaterThan(4000));

            Player firstPlayer = null!;
            GameplayClockContainer firstClock = null!;
            WorkingBeatmap secondMap = null!;
            AddStep("switch global osu! map", () =>
            {
                firstPlayer = previewPlayer!;
                firstClock = previewClock;
                Beatmap.Value = secondMap = CreateWorkingBeatmap(new OsuRuleset().RulesetInfo);
                // Ritsu: start the replacement track at a distinct position.
                MusicController.CurrentTrack.Seek(9500);
                MusicController.Play(requestedByUser: true);
            });

            AddUntilStep("replacement beatmap is playing", () =>
                previewPlayer is { LoadedBeatmapSuccessfully: true } player
                && player.Score.ScoreInfo.BeatmapInfo?.OnlineID == secondMap.BeatmapInfo.OnlineID && previewClock.IsRunning);
            AddAssert("old player detached and stopped", () => firstPlayer.Parent == null && !firstClock.IsRunning);
            AddAssert("global map still points at the replacement", () => ReferenceEquals(Beatmap.Value, secondMap));
            // Ritsu: the replacement starts at the active track position.
            AddAssert("replacement replay uses the sampled music time", () => previewRuleset!.FrameStableClock.CurrentTime, () => Is.EqualTo(previewClock.CurrentTime));
            AddAssert("replacement replay starts at the new track position", () => previewClock.CurrentTime, () => Is.GreaterThan(9000));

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
                // Ritsu: tests that expect advancing autoplay need playing music.
                if (Beatmap.Value is not DummyWorkingBeatmap && Beatmap.Value.BeatmapInfo.Ruleset.OnlineID == 0)
                    MusicController.Play(requestedByUser: true);
            });
            if (beforeOpen != null)
                AddStep("capture state before opening the workshop", beforeOpen);

            // Hovering the simulation plays its object; the frame holds only away from it.
            AddStep("move the mouse away", () => InputManager.MoveMouseTo(osuTK.Vector2.Zero));

            AddStep("open workshop with classic skin", () => LoadScreen(workshop = new SkinWorkshopScreen(DefaultLegacySkin.CreateInfo())));
            AddUntilStep("workshop preview loaded", () => workshop.IsCurrentScreen() && preview.IsLoaded);
        }

        [Test]
        public void SimulationShowsEveryElementWithoutAMap()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            assertEmptyPreview();

            AddUntilStep("circle cell shows one circle", () => cellObjects(WorkshopCategory.Circles).OfType<DrawableHitCircle>().Count(), () => Is.EqualTo(1));
            AddUntilStep("slider cell shows a slider", () => cellObjects(WorkshopCategory.Sliders).OfType<DrawableSlider>().Any());
            AddUntilStep("spinner cell shows a spinner", () => cellObjects(WorkshopCategory.Spinners).OfType<DrawableSpinner>().Any());
            AddUntilStep("cursor cell waits for the mouse", () => cellRuleset(WorkshopCategory.Cursor)?.HasReplayLoaded.Value == false);
            AddAssert("autoplay cursor hidden in the element cells", () => cellRuleset(WorkshopCategory.Sliders)!.Cursor.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("map preview not affected", () => !preview.ChildrenOfType<Player>().Any());
            AddAssert("cells are silent", () => volume(workshop.Simulation.Cells[WorkshopCategory.Circles]), () => Is.Zero);

            AddStep("select sounds", () => workshop.SelectedCategory.Value = WorkshopCategory.Sounds);
            AddUntilStep("simulation hidden", () => workshop.Simulation.DrawHeight, () => Is.Zero);
            AddAssert("simulation plays nothing of its own", () => ownedBy<Player>(workshop.Simulation).Any(), () => Is.False);
            AddAssert("elements hidden", () => workshop.Simulation.Cells.Values.All(c => c.Alpha == 0));

            AddStep("select elements", () => workshop.SelectedCategory.Value = WorkshopCategory.Elements);
            AddUntilStep("simulation still hidden", () => workshop.Simulation.DrawHeight, () => Is.Zero);

            AddStep("select cursor", () => workshop.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddUntilStep("simulation back", () => workshop.Simulation.DrawHeight, () => Is.GreaterThan(0));
            AddUntilStep("only the cursor shown", () => workshop.Simulation.Cells.All(c => c.Value.Alpha == (c.Key == WorkshopCategory.Cursor ? 1 : 0)));
        }

        [Test]
        public void ElementsFillTheirCells()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("circle held", () => timeHeld(WorkshopCategory.Circles, 940));
            AddUntilStep("slider held", () => timeHeld(WorkshopCategory.Sliders, 1390));
            AddUntilStep("spinner held", () => timeHeld(WorkshopCategory.Spinners, 2600));

            // Shares of the cell's height (width for the slider), as sketched: elements fill their cell, the cursor stays small.
            AddAssert("circle fills its cell", () => circleCell(), () => Is.InRange(0.6f, 0.8f));
            AddAssert("approach circle stays inside", () => share(WorkshopCategory.Circles, cellObjects(WorkshopCategory.Circles).OfType<DrawableHitCircle>().First().ApproachCircle),
                () => Is.LessThan(0.95f));
            AddAssert("slider spans its cell", () => cellObjects(WorkshopCategory.Sliders).OfType<DrawableSlider>().First().Body.ScreenSpaceDrawQuad.Width
                                                     / workshop.Simulation.Cells[WorkshopCategory.Sliders].ScreenSpaceDrawQuad.Width, () => Is.InRange(0.65f, 0.9f));
            AddAssert("spinner fills its cell", () => share(WorkshopCategory.Spinners, cellObjects(WorkshopCategory.Spinners).OfType<DrawableSpinner>().First().Body),
                () => Is.InRange(0.6f, 0.85f));
            AddAssert("circle centred", () => centreOffset(WorkshopCategory.Circles, cellObjects(WorkshopCategory.Circles).OfType<DrawableHitCircle>().First().CirclePiece),
                () => Is.LessThan(0.01f));
            AddAssert("slider centred", () => centreOffset(WorkshopCategory.Sliders, cellObjects(WorkshopCategory.Sliders).OfType<DrawableSlider>().First().Body),
                () => Is.LessThan(0.01f));
            AddAssert("spinner centred", () => centreOffset(WorkshopCategory.Spinners, cellObjects(WorkshopCategory.Spinners).OfType<DrawableSpinner>().First().Body),
                () => Is.LessThan(0.01f));
            AddAssert("cursor stays small", () => share(WorkshopCategory.Cursor, ((OsuCursorContainer)cellRuleset(WorkshopCategory.Cursor)!.Cursor).ActiveCursor),
                () => Is.InRange(0.12f, 0.3f));
        }

        /// <summary>How far <paramref name="drawable"/> sits from the middle of its view, as a share of the view's size.</summary>
        private float centreOffset(WorkshopCategory cell, Drawable drawable)
        {
            var view = workshop.Simulation.Cells[cell].ScreenSpaceDrawQuad;
            var offset = drawable.ScreenSpaceDrawQuad.Centre - view.Centre;
            return Math.Max(Math.Abs(offset.X / view.Width), Math.Abs(offset.Y / view.Height));
        }

        private float circleCell() => share(WorkshopCategory.Circles, cellObjects(WorkshopCategory.Circles).OfType<DrawableHitCircle>().First().CirclePiece);

        private float share(WorkshopCategory cell, Drawable drawable) => drawable.ScreenSpaceDrawQuad.Height / workshop.Simulation.Cells[cell].ScreenSpaceDrawQuad.Height;

        [Test]
        public void SimulationHoldsAStillFrame()
        {
            double heldTime = 0;

            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("still frame reached", () => timeHeld(WorkshopCategory.Circles, 940));
            AddAssert("held just before the hit", () => cellRuleset(WorkshopCategory.Circles)!.FrameStableClock.CurrentTime, () => Is.EqualTo(940).Within(30));
            AddAssert("circle still approaching", () => cellObjects(WorkshopCategory.Circles).OfType<DrawableHitCircle>().Single().Judged, () => Is.False);
            AddStep("note the time", () => heldTime = cellRuleset(WorkshopCategory.Circles)!.FrameStableClock.CurrentTime);
            AddWaitStep("let time pass", 10);
            AddAssert("frame held", () => cellRuleset(WorkshopCategory.Circles)!.FrameStableClock.CurrentTime, () => Is.EqualTo(heldTime));

            AddUntilStep("slider held", () => timeHeld(WorkshopCategory.Sliders, 1390));
            AddAssert("held at the middle of the first slide", () => cellRuleset(WorkshopCategory.Sliders)!.FrameStableClock.CurrentTime, () => Is.EqualTo(1390).Within(30));
            AddAssert("slider ball shown", () => firstSlider()?.Ball.IsPresent == true);
        }

        [Test]
        public void HoverPlaysTheObject()
        {
            double lastTime = 0;
            bool wrapped = false;

            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddStep("select circles", () => workshop.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("still frame reached", () => timeHeld(WorkshopCategory.Circles, 940));
            AddStep("hover the simulation", () => InputManager.MoveMouseTo(workshop.Simulation.ScreenSpaceDrawQuad.Centre));
            AddUntilStep("circle hit", () => cellObjects(WorkshopCategory.Circles).OfType<DrawableHitCircle>().Single().Judged);
            AddUntilStep("play-in starts again", () =>
            {
                double now = cellRuleset(WorkshopCategory.Circles)!.FrameStableClock.CurrentTime;
                wrapped |= now < lastTime - 500;
                lastTime = now;
                return wrapped;
            });
            AddStep("leave the simulation", () => InputManager.MoveMouseTo(osuTK.Vector2.Zero));
            AddUntilStep("back to the still frame", () => timeHeld(WorkshopCategory.Circles, 940));
            AddAssert("held just before the hit", () => cellRuleset(WorkshopCategory.Circles)!.FrameStableClock.CurrentTime, () => Is.EqualTo(940).Within(30));
            AddAssert("circle not yet hit", () => cellObjects(WorkshopCategory.Circles).OfType<DrawableHitCircle>().Single().Judged, () => Is.False);
        }

        [Test]
        public void CursorFollowsTheMouse()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddStep("select cursor", () => workshop.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddUntilStep("simulation cursor loaded", () => simulationCursor() != null);
            AddStep("hover the cursor cell", () => InputManager.MoveMouseTo(workshop.Simulation.Cells[WorkshopCategory.Cursor].ScreenSpaceDrawQuad.Centre + new osuTK.Vector2(10, 5)));
            AddUntilStep("skin cursor shown", () => simulationCursorContainer()!.State.Value, () => Is.EqualTo(Visibility.Visible));
            AddUntilStep("skin cursor under the mouse", () => (simulationCursorContainer()!.ActiveCursor.ScreenSpaceDrawQuad.Centre
                                                                - InputManager.CurrentState.Mouse.Position).Length, () => Is.LessThan(2));
            AddStep("select sliders", () => workshop.SelectedCategory.Value = WorkshopCategory.Sliders);
            AddUntilStep("skin cursor hidden", () => simulationCursorContainer()!.State.Value, () => Is.EqualTo(Visibility.Hidden));
        }

        [Test]
        public void SimulationUsesTheDraft()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("simulation cursor loaded", () => simulationCursor() != null);
            AddStep("tint the cursor red", () => setDraft(d => d.CursorTint = Colour4.Red.ToHex()));
            AddUntilStep("simulation cursor is red", () => simulationCursorColour(), () => Is.EqualTo(Colour4.Red));
        }

        [Test]
        public void TrailComesBackWhenReEnabled()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("trail shown", () => simulationTrail()?.Alpha, () => Is.EqualTo(1));
            AddStep("turn the trail off", () => setDraft(d => d.CursorTrailEnabled = false));
            AddUntilStep("trail hidden", () => simulationTrail()?.Alpha, () => Is.EqualTo(0));
            AddStep("turn the trail back on", () => setDraft(d => d.CursorTrailEnabled = true));
            AddUntilStep("trail shown again", () => simulationTrail()?.Alpha, () => Is.EqualTo(1));
        }

        [Test]
        public void TrailDensityTightensTheParts()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("trail at its own density", () => (simulationTrail()?.Drawable as CursorTrail)?.Density, () => Is.EqualTo(1));
            AddStep("triple the density", () => setDraft(d => d.CursorTrailDensity = 3));
            AddUntilStep("trail three times denser", () => (simulationTrail()?.Drawable as CursorTrail)?.Density, () => Is.EqualTo(3));
        }

        [Test]
        public void PressedSizeScalesTheExpansion()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("simulation cursor loaded", () => simulationCursor() != null);
            AddStep("double the pressed size", () => setDraft(d => d.CursorPressedScale = 2));
            AddUntilStep("cursor takes the multiplier", () => simulationCursor()?.PressedScaleMultiplier, () => Is.EqualTo(2));
            AddStep("press", () => simulationCursor()!.Expand());
            // The legacy cursor grows to 1.3x when pressed: twice that here.
            AddUntilStep("cursor grows twice as much", () => simulationCursor()!.ExpandTarget!.Scale.X, () => Is.EqualTo(2.6f).Within(0.01f));
            AddStep("release", () => simulationCursor()!.Contract());
            AddUntilStep("cursor back to its size", () => simulationCursor()!.ExpandTarget!.Scale.X, () => Is.EqualTo(1).Within(0.01f));
        }

        [Test]
        public void PressedSizeTurnsGrowthOnWhenTheSkinTurnsItOff()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("simulation cursor loaded", () => simulationCursor() != null);
            AddStep("skin turns growth off", () => setDraft(d => d.Config["CursorExpand"] = "0"));
            AddStep("press through the game cursor", () => simulationCursorContainer()!.ActiveCursor.Expand());
            AddWaitStep("let a growth play", 5);
            AddAssert("cursor does not grow", () => simulationCursor()!.ExpandTarget!.Scale.X, () => Is.EqualTo(1).Within(0.01f));
            AddStep("release", () => simulationCursorContainer()!.ActiveCursor.Contract());

            AddStep("set a pressed size", () => setDraft(d =>
            {
                d.Config["CursorExpand"] = "0";
                d.CursorPressedScale = 2;
            }));
            AddUntilStep("cursor takes the multiplier", () => simulationCursor()?.PressedScaleMultiplier, () => Is.EqualTo(2));
            AddStep("press through the game cursor", () => simulationCursorContainer()!.ActiveCursor.Expand());
            AddUntilStep("cursor grows despite the skin", () => simulationCursor()!.ExpandTarget!.Scale.X, () => Is.EqualTo(2.6f).Within(0.01f));
        }

        [Test]
        public void TrailWidthWidensTheParts()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("trail at its own width", () => (simulationTrail()?.Drawable as CursorTrail)?.PartWidth, () => Is.EqualTo(1));
            AddStep("double the width", () => setDraft(d => d.CursorTrailWidth = 2));
            AddUntilStep("trail parts twice as wide", () => (simulationTrail()?.Drawable as CursorTrail)?.PartWidth, () => Is.EqualTo(2));
        }

        [Test]
        public void BorderAndApproachRetouches()
        {
            float border = 0;

            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("slider shown", () => firstSlider()?.Body.Drawable is SliderBody);
            AddStep("measure the border", () => border = ((SliderBody)firstSlider()!.Body.Drawable).BorderSize);
            AddStep("double the border", () => setDraft(d => d.SliderBorderWidth = 2));
            AddUntilStep("border twice as wide", () => ((SliderBody)firstSlider()!.Body.Drawable).BorderSize, () => Is.EqualTo(border * 2).Within(0.001f));

            AddUntilStep("circle shown", () => firstCircle() != null);
            AddStep("enlarge and colour the approach circle", () => setDraft(d =>
            {
                d.ApproachCircleScale = 1.5f;
                d.ApproachCircleColour = Colour4.Red.ToHex();
            }));
            AddUntilStep("approach circle enlarged", () => firstCircle()!.ApproachCircle.Size.X, () => Is.EqualTo(1.5f).Within(0.001f));
            AddUntilStep("approach circle red", () => (Colour4)firstCircle()!.ApproachCircle.Drawable.Colour, () => Is.EqualTo(Colour4.Red));
        }

        [Test]
        public void DynamicComboColourReachesTheCircle()
        {
            openDynamic(d => d.ComboColours = new List<RitsuColour> { redToBlue });
            // The game's combo colour normalisation changes the brightness, not the mix: as much red as blue, no green.
            AddUntilStep("circle halfway between red and blue", () => firstCircle()?.AccentColour.Value is Color4 c && Math.Abs(c.R - c.B) < 2f / 255 && c.G < 2f / 255 && c.R > 0.25f);
        }

        [Test]
        public void DynamicApproachCircle()
        {
            openDynamic(d => d.ApproachCircleColour = redToBlue);
            AddUntilStep("approach circle at the halfway shade", () => (Color4?)(Colour4?)firstCircle()?.ApproachCircle.Drawable.Colour, () => isHalfway);
        }

        [Test]
        public void DynamicCursorTintAndPressedColour()
        {
            openDynamic(d =>
            {
                d.CursorTint = redToBlue;
                d.CursorPressedColour = RitsuColour.Dynamic(RitsuColourSource.Progression, 0, new[] { Color4.White, Color4.Black });
            });
            AddUntilStep("cursor at the halfway shade", () => (Color4?)simulationCursorColour(), () => isHalfway);
            AddStep("press", () => simulationCursor()!.Expand());
            AddUntilStep("pressed cursor at its halfway grey", () => (Color4?)simulationCursorColour(), () => Is.EqualTo(new Color4(0.5f, 0.5f, 0.5f, 1)).Using(colourComparer));
            AddStep("release", () => simulationCursor()!.Contract());
        }

        [Test]
        public void DynamicTrailColour()
        {
            openDynamic(d => d.CursorTrailColour = redToBlue);
            AddUntilStep("trail at the halfway shade", () => (Color4?)(Colour4?)(simulationTrail()?.Drawable as CursorTrail)?.Colour, () => isHalfway);
        }

        [Test]
        public void DynamicSliderColours()
        {
            openDynamic(d =>
            {
                d.SliderTrack = redToBlue;
                d.SliderBorder = redToBlue;
                d.SliderBall = redToBlue;
                // The classic skin tints the ball with the combo colour, which wins over a ball colour.
                d.Config["AllowSliderBallTint"] = "0";
            });
            AddUntilStep("track at the halfway shade", () => ((SliderBody?)firstSlider()?.Body.Drawable)?.AccentColour.Opacity(1f), () => isHalfway);
            AddUntilStep("border at the halfway shade", () => ((SliderBody?)firstSlider()?.Body.Drawable)?.BorderColour, () => isHalfway);
            AddUntilStep("ball at the halfway shade", () => (Color4?)(Colour4?)firstSlider()?.ChildrenOfType<LegacySliderBall>().FirstOrDefault()?
                                                                          .ChildrenOfType<LegacySkinExtensions.SkinnableTextureAnimation>().Single().Colour, () => isHalfway);
        }

        [Test]
        public void SliderPiecesFollowTheirSlidersCombo()
        {
            int sliderIndex = 0;

            openDynamic(_ => { });
            AddStep("read the slider's combo", () => sliderIndex = firstSlider()!.HitObject.ComboIndex);
            // Only the first entry is dynamic: the slider's own entry is fixed green, so its head must stay green.
            AddStep("first combo colour dynamic, the slider's fixed", () => setDraft(d =>
            {
                d.ComboColours = Enumerable.Range(0, sliderIndex + 1).Select(i => i == 0 ? redToBlue : RitsuColour.Fixed(Color4.Lime)).ToList();
            }));
            AddAssert("the slider is not in the first combo", () => sliderIndex, () => Is.GreaterThan(0));
            AddWaitStep("let frames pass", 3);
            AddUntilStep("head takes the slider's colour", () => firstSlider()?.HeadCircle.AccentColour.Value,
                () => Is.EqualTo(firstSlider()!.AccentColour.Value).Using(colourComparer));
        }

        [Test]
        public void FixedAfterDynamicStopsChanging()
        {
            openDynamic(d => d.CursorTint = redToBlue);
            AddUntilStep("cursor at the halfway shade", () => (Color4?)simulationCursorColour(), () => isHalfway);
            AddStep("tint fixed green", () => setDraft(d => d.CursorTint = RitsuColour.Fixed(Color4.Lime)));
            AddUntilStep("cursor green", () => (Color4?)simulationCursorColour(), () => Is.EqualTo(Color4.Lime).Using(colourComparer));
            AddStep("move the simulation", () => workshop.ColourSimulation.Value.Value = 1);
            AddWaitStep("let frames pass", 3);
            AddAssert("cursor still green", () => (Color4?)simulationCursorColour(), () => Is.EqualTo(Color4.Lime).Using(colourComparer));
        }

        [Test]
        public void NoSimulationShowsTheFirstShade()
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("circle shown", () => firstCircle() != null);
            AddStep("dynamic over misses", () => setDraft(d => d.ComboColours = new List<RitsuColour> { RitsuColour.Dynamic(RitsuColourSource.Misses, 10, new[] { Color4.Red, Color4.Blue }) }));
            AddUntilStep("circle red", () => firstCircle()?.AccentColour.Value is Color4 c && c.R > 0.25f && c.G < 2f / 255 && c.B < 2f / 255);
        }

        private static readonly RitsuColour spinningConic = RitsuColour.Gradient(RitsuGradientType.Conic, 0, new[] { Color4.Red, Color4.Blue },
            new RitsuGradientRotation(RitsuRotationDrive.Beat, 0.25));

        private static RitsuColour? gradientOf(Drawable? drawable) => (drawable == null ? null : RitsuGradientEffect.EffectOf(drawable) as RitsuGradientEffect)?.Gradient;

        private Sprite? circleSprite() => firstCircle()?.CirclePiece.ChildrenOfType<LegacyKiaiFlashingDrawable>().FirstOrDefault()?.ChildrenOfType<Sprite>().FirstOrDefault();

        private LegacySkinExtensions.SkinnableTextureAnimation? ballAnimation()
            => firstSlider()?.ChildrenOfType<LegacySliderBall>().FirstOrDefault()?.ChildrenOfType<LegacySkinExtensions.SkinnableTextureAnimation>().SingleOrDefault();

        [Test]
        public void GradientComboColourOnCircle()
        {
            openDynamic(d => d.ComboColours = new List<RitsuColour> { spinningConic });
            AddUntilStep("circle drawn with the gradient", () => gradientOf(circleSprite()), () => Is.EqualTo(spinningConic));
            AddAssert("kiai flash too", () => gradientOf(firstCircle()!.CirclePiece.ChildrenOfType<LegacyKiaiFlashingDrawable>().First().FlashingDrawable), () => Is.EqualTo(spinningConic));
            AddAssert("tint left white", () => (Color4)firstCircle()!.CirclePiece.ChildrenOfType<LegacyKiaiFlashingDrawable>().First().Colour, () => Is.EqualTo(Color4.White));
        }

        [Test]
        public void GradientOnApproachCircle()
        {
            openDynamic(d => d.ApproachCircleColour = spinningConic);
            AddUntilStep("approach circle drawn with the gradient", () => gradientOf(firstCircle()?.ApproachCircle.Drawable), () => Is.EqualTo(spinningConic));
            AddAssert("tint left white", () => (Color4)firstCircle()!.ApproachCircle.Drawable.Colour, () => Is.EqualTo(Color4.White));
        }

        [Test]
        public void ApproachCircleFollowsAGradientComboColour()
        {
            openDynamic(d => d.ComboColours = new List<RitsuColour> { spinningConic });
            AddUntilStep("approach circle takes the combo gradient", () => gradientOf(firstCircle()?.ApproachCircle.Drawable), () => Is.EqualTo(spinningConic));
        }

        [Test]
        public void GradientOnSliderBall()
        {
            openDynamic(d =>
            {
                d.SliderBall = spinningConic;
                d.Config["AllowSliderBallTint"] = "0";
            });
            AddUntilStep("ball drawn with the gradient", () => gradientOf(ballAnimation()), () => Is.EqualTo(spinningConic));
            AddAssert("ball tint left white", () => (Color4)ballAnimation()!.Colour, () => Is.EqualTo(Color4.White));
        }

        [Test]
        public void AnimatedBallKeepsGradient()
        {
            openDynamic(d =>
            {
                d.SliderBall = spinningConic;
                d.Config["AllowSliderBallTint"] = "0";
            });
            AddUntilStep("the ball's image is drawn with the gradient", () => gradientOf(ballAnimation()?.ChildrenOfType<Sprite>().SingleOrDefault()), () => Is.EqualTo(spinningConic));
            AddWaitStep("let the animation change frames", 10);
            AddAssert("still drawn with the gradient", () => gradientOf(ballAnimation()!.ChildrenOfType<Sprite>().Single()), () => Is.EqualTo(spinningConic));
        }

        [Test]
        public void GradientOnTintedBall()
        {
            // The classic skin tints the ball with the combo colour: a gradient combo colour reaches it.
            openDynamic(d => d.ComboColours = new List<RitsuColour> { spinningConic });
            AddUntilStep("ball drawn with the combo gradient", () => gradientOf(ballAnimation()), () => Is.EqualTo(spinningConic));
        }

        [Test]
        public void GradientCursorFadesOnPress()
        {
            var rest = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { Color4.Red, Color4.Blue });
            var pressed = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { Color4.Blue, Color4.Red });

            openDynamic(d =>
            {
                d.CursorTint = rest;
                d.CursorPressedColour = pressed;
            });
            AddUntilStep("cursor drawn with its gradient", () => gradientOf(simulationCursor()?.ExpandTarget), () => Is.EqualTo(rest));
            AddStep("press", () => simulationCursor()!.Expand());
            AddUntilStep("pressed gradient", () => gradientOf(simulationCursor()?.ExpandTarget), () => Is.EqualTo(pressed));
            AddStep("release", () => simulationCursor()!.Contract());
            AddUntilStep("back to its gradient", () => gradientOf(simulationCursor()?.ExpandTarget), () => Is.EqualTo(rest));
        }

        [Test]
        public void FixedAfterGradientDropsEffect()
        {
            openDynamic(d => d.ComboColours = new List<RitsuColour> { spinningConic });
            AddUntilStep("circle drawn with the gradient", () => gradientOf(circleSprite()), () => Is.EqualTo(spinningConic));
            AddStep("combo colour fixed green", () => setDraft(d => d.ComboColours = new List<RitsuColour> { RitsuColour.Fixed(Color4.Lime) }));
            AddUntilStep("no gradient", () => circleSprite() is Sprite s && s.ShaderEffect == null);
            // Legacy skins adjust the combo colour a little: the circle is tinted with the colour the object shows, no longer white.
            AddUntilStep("tinted with the combo colour", () => (Color4)firstCircle()!.CirclePiece.ChildrenOfType<LegacyKiaiFlashingDrawable>().First().Colour,
                () => Is.EqualTo(firstCircle()!.AccentColour.Value).Using(colourComparer));
            AddAssert("green", () => firstCircle()!.AccentColour.Value.G > 0.9f && firstCircle()!.AccentColour.Value.R < 0.1f);
        }

        [Test]
        public void PooledCircleDropsGradient()
        {
            int circleIndex = 0;

            openDynamic(_ => { });
            AddStep("read the circle's combo", () => circleIndex = firstCircle()!.HitObject.ComboIndex);
            // Every other entry is a gradient; the circle's own entry is fixed green, so it must not draw one.
            AddStep("only the circle's entry fixed", () => setDraft(d =>
                d.ComboColours = Enumerable.Range(0, circleIndex + 2).Select(i => i == circleIndex ? RitsuColour.Fixed(Color4.Lime) : spinningConic).ToList()));
            AddWaitStep("let frames pass", 3);
            AddUntilStep("circle not drawn with a gradient", () => circleSprite() is Sprite s && s.ShaderEffect == null);
        }

        private static readonly RitsuColour redToBlue = RitsuColour.Dynamic(RitsuColourSource.Progression, 0, new[] { Color4.Red, Color4.Blue });

        private static readonly Comparison<Color4> colourComparer = (a, b) =>
            Math.Abs(a.R - b.R) <= 1.5f / 255 && Math.Abs(a.G - b.G) <= 1.5f / 255 && Math.Abs(a.B - b.B) <= 1.5f / 255 && Math.Abs(a.A - b.A) <= 1.5f / 255 ? 0 : 1;

        private static NUnit.Framework.Constraints.IResolveConstraint isHalfway => Is.EqualTo(new Color4(0.5f, 0f, 0.5f, 1)).Using(colourComparer);

        /// <summary>Opens the workshop on the still simulation, sets <paramref name="change"/> and holds Simulate halfway.</summary>
        private void openDynamic(Action<SkinRetouches> change)
        {
            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("simulation loaded", () => simulationCursor() != null && firstCircle() != null && firstSlider() != null);
            AddStep("simulate halfway", () => workshop.ColourSimulation.Value.Value = 0.5);
            AddStep("set dynamic colours", () => setDraft(change));
        }

        [Test]
        public void SizeRetouchesScaleDrawingOnly()
        {
            float circleRatio = 0, hitArea = 0, bodyRadius = 0, ballScale = 0;

            openWorkshop(() => new DummyWorkingBeatmap(Audio, null));
            AddUntilStep("circle shown", () => firstCircle() != null);
            AddStep("measure the circle", () =>
            {
                hitArea = firstCircle()!.HitArea.ScreenSpaceDrawQuad.Width;
                circleRatio = firstCircle()!.CirclePiece.ScreenSpaceDrawQuad.Width / hitArea;
            });
            AddStep("double the circle size", () => setDraft(d => d.CircleScale = 2));
            AddUntilStep("circle drawn twice as large", () => firstCircle()!.CirclePiece.ScreenSpaceDrawQuad.Width / firstCircle()!.HitArea.ScreenSpaceDrawQuad.Width,
                () => Is.EqualTo(circleRatio * 2).Within(0.01f));
            AddAssert("hit area unchanged", () => firstCircle()!.HitArea.ScreenSpaceDrawQuad.Width, () => Is.EqualTo(hitArea).Within(0.5f));
            AddAssert("circle stays on its hit area", () => (firstCircle()!.CirclePiece.ScreenSpaceDrawQuad.Centre - firstCircle()!.HitArea.ScreenSpaceDrawQuad.Centre).Length,
                () => Is.LessThan(0.5f));

            AddUntilStep("slider shown", () => firstSlider()?.Body.Drawable is SliderBody);
            AddStep("measure the slider", () =>
            {
                bodyRadius = ((SliderBody)firstSlider()!.Body.Drawable).PathRadius;
                ballScale = firstSlider()!.Ball.Scale.X;
            });
            AddStep("double the slider, halve its body", () => setDraft(d =>
            {
                d.SliderScale = 2;
                d.SliderThickness = 0.5f;
            }));
            AddUntilStep("slider head stays on its hit area", () => (firstSlider()!.HeadCircle.CirclePiece.ScreenSpaceDrawQuad.Centre
                                                                     - firstSlider()!.HeadCircle.HitArea.ScreenSpaceDrawQuad.Centre).Length, () => Is.LessThan(0.5f));
            AddUntilStep("ball drawn twice as large", () => firstSlider()?.Ball.Scale.X, () => Is.EqualTo(ballScale * 2).Within(0.001f));
            AddAssert("body radius kept (2 × 0.5)", () => ((SliderBody)firstSlider()!.Body.Drawable).PathRadius, () => Is.EqualTo(bodyRadius).Within(0.01f));

            AddUntilStep("spinner shown", () => cellObjects(WorkshopCategory.Spinners).OfType<DrawableSpinner>().Any());
            AddStep("halve the spinner", () => setDraft(d => d.SpinnerScale = 0.5f));
            AddUntilStep("spinner body halved", () => cellObjects(WorkshopCategory.Spinners).OfType<DrawableSpinner>().First().Body.Scale.X, () => Is.EqualTo(0.5f));
        }

        private double lastSimulationTime = double.NaN;

        /// <summary>Whether the cell reached <paramref name="target"/> and its time stopped changing since the last call.</summary>
        private bool timeHeld(WorkshopCategory cell, double target)
        {
            double? now = cellRuleset(cell)?.FrameStableClock.CurrentTime;
            bool held = now >= target && now == lastSimulationTime;
            lastSimulationTime = now ?? double.NaN;
            return held;
        }

        private DrawableHitCircle? firstCircle() => cellObjects(WorkshopCategory.Circles).OfType<DrawableHitCircle>().FirstOrDefault();

        private DrawableSlider? firstSlider() => cellObjects(WorkshopCategory.Sliders).OfType<DrawableSlider>().FirstOrDefault();

        private void setDraft(Action<SkinRetouches> change)
        {
            var draft = workshop.Draft.Value.Clone();
            change(draft);
            workshop.Draft.Value = draft;
        }

        private DrawableOsuRuleset? cellRuleset(WorkshopCategory cell) => workshop.Simulation.Cells[cell].ChildrenOfType<DrawableOsuRuleset>().SingleOrDefault();

        private IEnumerable<DrawableHitObject> cellObjects(WorkshopCategory cell)
            => cellRuleset(cell)?.Playfield.AllHitObjects ?? Enumerable.Empty<DrawableHitObject>();


        private static IEnumerable<T> ownedBy<T>(WorkshopPreview preview) where T : Drawable
            => preview.ChildrenOfType<T>().Where(d => d.FindClosestParent<WorkshopPreview>() == preview);

        private static double volume(WorkshopPreview preview)
            => ownedBy<osu.Framework.Graphics.Containers.AudioContainer>(preview).First(a => a.ChildrenOfType<Player>().Any()).Volume.Value;

        private Colour4? simulationCursorColour() => simulationCursor()?.ExpandTarget?.Colour;

        private SkinnableDrawable? simulationTrail() => simulationCursorContainer()?.ChildrenOfType<SkinnableDrawable>().FirstOrDefault(s => s.Drawable is CursorTrail);

        private OsuCursorContainer? simulationCursorContainer() => cellRuleset(WorkshopCategory.Cursor)?.Cursor as OsuCursorContainer;

        private LegacyCursor? simulationCursor() => simulationCursorContainer()?.ActiveCursor.ChildrenOfType<LegacyCursor>().SingleOrDefault();

        private void assertEmptyPreview()
        {
            AddUntilStep("select an osu! map message shown", () => preview.ChildrenOfType<OsuSpriteText>()
                                                                        .Any(text => text.IsPresent && text.Text.ToString() == "Select an osu! map to preview"));
            AddAssert("preview has no player", () => !preview.ChildrenOfType<Player>().Any());
        }
    }
}
