// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Extensions;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Library;
using osu.Game.Screens.Select;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.Visual.Navigation
{
    public partial class TestSceneRitsuQueue : OsuGameTestScene
    {
        [TestCase(true)]
        [TestCase(false)]
        public void TestThumbnailsWithAndWithoutLocalBackground(bool hasBackground)
        {
            BeatmapInfo beatmap = null!;
            RitsuQueuePanel queue = null!;

            AddStep("import and queue a difficulty", () =>
            {
                var manager = Game.BeatmapManager;
                var imported = manager.Import(new ImportTask(TestResources.GetQuickTestBeatmapForImport())).GetResultSafely()!;
                var beatmapId = imported.PerformRead(set => set.Beatmaps[0].ID);

                if (!hasBackground)
                    Game.Realm.Write(realm => realm.Find<BeatmapInfo>(beatmapId)!.Metadata.BackgroundFile = string.Empty);

                beatmap = manager.QueryBeatmap(b => b.ID == beatmapId)!;
                Assert.That(manager.GetWorkingBeatmap(beatmap).GetBackground() != null, Is.EqualTo(hasBackground));
                Game.PresentBeatmap(beatmap.BeatmapSet!, difficulty => difficulty.ID == beatmapId);
                Game.QueueRitsuBeatmap(beatmap);
            });

            AddUntilStep("wait for the queued difficulty in Song Select", () => Game.ScreenStack.CurrentScreen is SoloSongSelect
                && Game.Beatmap.Value.BeatmapInfo.ID == beatmap.ID);
            AddStep("load the play queue", () => Add(queue = new RitsuQueuePanel(Game, (SoloSongSelect)Game.ScreenStack.CurrentScreen)));
            AddUntilStep("wait for the queue to load", () => queue.IsLoaded);
            AddStep("show the play queue", () => queue.Show());
            AddUntilStep("the current selection and queued row both show thumbnails", () =>
                queue.State.Value == Visibility.Visible
                && queue.ChildrenOfType<BeatmapBackground>().Count(background =>
                    background.Beatmap.BeatmapInfo.ID == beatmap.ID && background.Sprite.Texture is { Available: true }) == 2);
        }
    }
}
