// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Online;
using osu.Game.Online.Leaderboards;
using osu.Game.Overlays;
using osu.Game.Overlays.Toolbar;
using osu.Game.Rulesets;
using osu.Game.Screens.InterfaceWorkshop;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning.Interfaces;
using osu.Game.Tests.Resources;
using osu.Game.Tests.Visual.Online;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>Ritsu: the pictures in the Play menu library's component tiles (part 2c). The capture is replaced: a headless renderer draws nothing.</summary>
    public partial class TestSceneInterfaceWorkshopPictures : ScreenTestScene
    {
        // Every component version but the stable top bar, which is no bar.
        private const int picture_count = 16;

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
        private Storage storage { get; set; } = null!;

        private InterfaceWorkshopScreen screen = null!;

        // What was photographed: the slot and version, and how opaque it was drawn.
        private readonly List<(string id, RitsuComponentVersion version, float alpha)> captured = new List<(string, RitsuComponentVersion, float)>();

        private WorkshopSongSelectEditor editor => (WorkshopSongSelectEditor)screen.Editor!;

        private WorkshopSongSelectPreview preview => editor.Preview;

        private Screens.Select.SongSelect songSelect => preview.SongSelect;

        private WorkshopComponentLibrary.EntryTile[] tiles => editor.ChildrenOfType<WorkshopComponentLibrary.EntryTile>().ToArray();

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

            AddStep("forget the pictures", () =>
            {
                captured.Clear();

                if (storage.ExistsDirectory("cache/ritsu-library-pictures"))
                    storage.DeleteDirectory("cache/ritsu-library-pictures");
            });
            AddStep("leave room for the bar", () => Stack.Padding = new MarginPadding { Top = Toolbar.HEIGHT });
            AddStep("import a beatmap", () => beatmaps.Import(TestResources.CreateTestBeatmapSetInfo(3, rulesets.AvailableRulesets.Take(1).ToArray())));
            AddStep("open the interface workshop", () => LoadScreen(screen = new InterfaceWorkshopScreen()));
            AddUntilStep("the preview is ready", () => screen.IsCurrentScreen() && screen.Editor?.Session is { ReloadPending: false }
                                                       && preview.ChildrenOfType<RitsuMainComponent>().Any());
            AddStep("capture without a renderer", () =>
            {
                // Longer than a version's fade in.
                editor.Photographer.SettleTime = 300;
                editor.Photographer.Capture = fakeCapture;
            });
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
        });

        private Drawable fakeCapture(Drawable target, Action<Image<Rgba32>?> received)
        {
            var slot = songSelect.Slots.Values.Single(s => s.Photographing);
            captured.Add((slot.ID, slot.Version.Value, target.DrawColourInfo.Colour.TopLeft.SRGB.A));

            received(new Image<Rgba32>(40, 20, new Rgba32(255, 0, 0, 255)));

            var stub = new Container();
            stub.Expire();
            return stub;
        }

        private void openLibrary() => AddStep("open the library", () => editor.ShowLibrary.Value = true);

        private void closeLibrary() => AddStep("close the library", () => editor.ShowLibrary.Value = false);

        private void waitForPictures() => AddUntilStep("the pictures are taken", () => !editor.Photographer.Running);

        [Test]
        public void OpeningTheLibraryTakesMissingPictures()
        {
            openLibrary();
            waitForPictures();
            AddAssert("every version but the absent bar", () => captured.Select(c => (c.id, c.version)).Distinct().Count(), () => Is.EqualTo(picture_count));
            AddAssert("each once", () => captured.Count, () => Is.EqualTo(picture_count));

            closeLibrary();
            openLibrary();
            AddUntilStep("each tile shows one", () => tiles.Count(t => t.ShowsKeptPicture), () => Is.EqualTo(picture_count));
        }

        [Test]
        public void KeptPicturesAreNotTakenAgain()
        {
            openLibrary();
            waitForPictures();
            closeLibrary();
            openLibrary();
            waitForPictures();
            AddAssert("nothing was taken twice", () => captured.Count, () => Is.EqualTo(picture_count));
        }

        [Test]
        public void TakingPicturesLeavesTheDraftAlone()
        {
            string before = null!;

            AddWaitStep("let the screen settle", 10);
            AddStep("remember", () => before = state());
            openLibrary();
            waitForPictures();
            closeLibrary();
            AddWaitStep("let the screen settle", 10);
            AddAssert("nothing changed", () => state(), () => Is.EqualTo(before));
        }

        [Test]
        public void ClosingTheLibraryPutsThePreviewBack()
        {
            string before = null!;

            AddWaitStep("let the screen settle", 10);
            AddStep("remember", () => before = state());
            AddStep("take slowly", () => editor.Photographer.SettleTime = 2000);
            openLibrary();
            AddUntilStep("a version is being photographed", () => songSelect.Slots.Values.Any(s => s.Photographing));
            closeLibrary();
            AddAssert("nothing is photographed", () => !songSelect.Slots.Values.Any(s => s.Photographing) && !editor.Photographer.Running);
            AddWaitStep("let the screen settle", 10);
            AddAssert("nothing changed", () => state(), () => Is.EqualTo(before));

            AddStep("take quickly", () => editor.Photographer.SettleTime = 300);
            openLibrary();
            waitForPictures();
            AddAssert("the rest were taken", () => captured.Select(c => (c.id, c.version)).Distinct().Count(), () => Is.EqualTo(picture_count));
        }

        [Test]
        public void HiddenComponentIsStillPhotographed()
        {
            const string hidden = RitsuSongSelectComponents.SEARCH;
            const string transparent = RitsuSongSelectComponents.LEADERBOARD;
            string layerID = null!;

            RitsuMainComponent frameOf(string id) => preview.ChildrenOfType<RitsuMainComponent>().Single(f => f.ComponentID.Value == id);

            AddStep("add a layer", () => layerID = editor.Session!.AddLayer()!.ID);
            AddUntilStep("new layer loaded", () => !editor.Session!.ReloadPending);
            AddStep("move search to it", () => editor.Session!.MoveToLayer(new[] { frameOf(hidden) }, layerID));
            AddUntilStep("search is on it", () => !editor.Session!.ReloadPending && RitsuInterfaceLayouts.LayerOf(frameOf(hidden)) == layerID);
            AddStep("hide the layer", () =>
            {
                var session = editor.Session!;
                session.SetCurrentLayer(session.Draft!.Layers.Single(l => l.ID != layerID).ID);
                session.SetHidden(layerID, true);
            });
            AddUntilStep("hidden layer loaded", () => !editor.Session!.ReloadPending);
            AddStep("make the leaderboard transparent", () => frameOf(transparent).Opacity.Value = 0);
            AddWaitStep("let the editor update", 10);

            openLibrary();
            waitForPictures();
            AddAssert("both were drawn opaque", () => captured.Where(c => c.id == hidden || c.id == transparent).Select(c => c.alpha),
                () => Has.Exactly(4).GreaterThan(0.99f));
            closeLibrary();
            AddUntilStep("search is hidden again", () => !songSelect.Slots[hidden].PartOf(RitsuComponentVersion.Lazer)!.IsPresent);
        }

        // Everything taking pictures must leave as it was.
        private string state() => JsonConvert.SerializeObject(new
        {
            // Places are compared to a tenth of a pixel: they are worked out again each frame.
            Frames = preview.ChildrenOfType<RitsuMainComponent>().Select(f =>
                FormattableString.Invariant($"{f.ComponentID.Value}:{f.Version.Value}:{f.Position.X:F1},{f.Position.Y:F1}:{f.Width:F1}x{f.Height:F1}:{f.Scale}:{f.Opacity.Value}")).ToArray(),
            Versions = songSelect.Slots.OrderBy(s => s.Key).Select(s => $"{s.Key}:{s.Value.Version.Value}").ToArray(),
            Mods = songSelect.Mods.Value.Select(m => m.Acronym).ToArray(),
            editor.HasUnsavedChanges,
            Selected = editor.SelectedComponents.Count,
        });
    }
}
