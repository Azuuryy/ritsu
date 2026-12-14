// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Library;
using osu.Game.Library.Twitch;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Screens.Select;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.Visual.Navigation
{
    /// <summary>
    /// The Twitch requests section of the play queue. The controller is replaced by one with a fake chat and fake catalogue,
    /// so no test opens a connection or calls the catalogue.
    /// </summary>
    public partial class TestSceneRitsuTwitchQueue : OsuGameTestScene
    {
        private const int installed_beatmap_id = 9001;
        private const int missing_beatmap_id = 9002;

        private readonly Dictionary<int, RitsuTwitchInstalled> installed = new Dictionary<int, RitsuTwitchInstalled>();
        private readonly List<APIBeatmapSet> downloads = new List<APIBeatmapSet>();
        private readonly List<string> notices = new List<string>();

        private RitsuTwitchController twitch = null!;
        private RitsuQueuePanel queue = null!;
        private string installedHash = string.Empty;
        private string installedTitle = string.Empty;

        [Test]
        public void RequestsSectionListsPending()
        {
            setUpQueue(enabled: true);

            AddStep("a viewer posts a link to an installed difficulty", () => { _ = twitch.Requests.ReceiveAsync(new RitsuChatMessage("viewer", $"https://osu.ppy.sh/b/{installed_beatmap_id}")); });
            AddUntilStep("the request is listed under its header", () => shows("Twitch requests") && shows("requested by viewer") && shows(installedTitle));
            AddUntilStep("an installed request offers Add", () => shows("Add") && !shows("Download"));
        }

        [Test]
        public void AcceptMovesRequestToQueue()
        {
            setUpQueue(enabled: true);

            AddStep("a viewer posts a link to an installed difficulty", () => { _ = twitch.Requests.ReceiveAsync(new RitsuChatMessage("viewer", $"https://osu.ppy.sh/b/{installed_beatmap_id}")); });
            AddUntilStep("the request is listed", () => shows("requested by viewer"));

            AddStep("click Add", () => clickButton("Add"));
            AddUntilStep("the difficulty is in the play queue", () => Game.RitsuQueue.Snapshot().Select(item => item.Hash).SequenceEqual(new[] { installedHash }));
            AddUntilStep("the request leaves the section", () => !shows("requested by viewer") && twitch.Requests.Pending.Count == 0);
        }

        [Test]
        public void AcceptedTwitchItemShowsTheViewer()
        {
            setUpQueue(enabled: true);

            AddStep("a viewer posts a link to an installed difficulty", () => { _ = twitch.Requests.ReceiveAsync(new RitsuChatMessage("viewer", $"https://osu.ppy.sh/b/{installed_beatmap_id}")); });
            AddUntilStep("the request is listed", () => shows("requested by viewer"));
            AddStep("click Add", () => clickButton("Add"));
            AddUntilStep("the queued row shows the viewer's name", () => shows("viewer") && Game.RitsuQueue.Snapshot().Single().Viewer == "viewer");
        }

        [Test]
        public void MissingMapOffersDownload()
        {
            setUpQueue(enabled: true);

            AddStep("a viewer posts a link to a difficulty that is not installed", () => { _ = twitch.Requests.ReceiveAsync(new RitsuChatMessage("viewer", $"https://osu.ppy.sh/b/{missing_beatmap_id}")); });
            AddUntilStep("the request offers Download, not Add", () => shows("requested by viewer") && shows("Download") && !shows("Add"));

            AddStep("click Download", () => clickButton("Download"));
            AddUntilStep("the set is handed to the download", () => downloads.Count == 1 && downloads[0].OnlineID == 77);
            AddAssert("nothing is added to the play queue", () => Game.RitsuQueue.Count == 0);
        }

        [Test]
        public void DownloadedRequestOffersAdd()
        {
            setUpQueue(enabled: true);

            AddStep("a viewer posts a link to a difficulty that is not installed", () => { _ = twitch.Requests.ReceiveAsync(new RitsuChatMessage("viewer", $"https://osu.ppy.sh/b/{missing_beatmap_id}")); });
            AddUntilStep("the request offers Download", () => shows("Download"));
            AddStep("click Download", () => clickButton("Download"));

            AddStep("the difficulty is installed", () =>
            {
                installed[missing_beatmap_id] = new RitsuTwitchInstalled("missing-hash", 77, "Missing song [Hard]");
                twitch.BeatmapsInstalled();
            });
            AddUntilStep("the row now offers Add instead of Download", () => shows("Add") && !shows("Download"));
        }

        [Test]
        public void SectionHiddenWhenDisabled()
        {
            setUpQueue(enabled: false);

            AddAssert("the section is hidden while disabled", () => !shows("Twitch requests"));

            AddStep("enable Twitch requests", () => Game.LocalConfig.SetValue(OsuSetting.RitsuTwitchEnabled, true));
            AddUntilStep("the section shows that nothing was requested", () => shows("Twitch requests") && shows("No requests yet."));

            AddStep("disable Twitch requests", () => Game.LocalConfig.SetValue(OsuSetting.RitsuTwitchEnabled, false));
            AddUntilStep("the section is hidden again", () => !shows("Twitch requests"));
        }

        /// <summary>
        /// Resets the fakes, presents an installed difficulty in Song Select and shows the play queue with the fake controller.
        /// </summary>
        private void setUpQueue(bool enabled)
        {
            AddStep("reset the Twitch fakes and settings", () =>
            {
                Game.LocalConfig.SetValue(OsuSetting.RitsuTwitchEnabled, false);
                installed.Clear();
                downloads.Clear();
                notices.Clear();
            });

            AddStep("import and present a difficulty", () =>
            {
                var manager = Game.BeatmapManager;
                var imported = manager.Import(new ImportTask(TestResources.GetQuickTestBeatmapForImport())).GetResultSafely()!;
                Guid id = imported.PerformRead(set => set.Beatmaps[0].ID);

                Game.Realm.Write(realm => realm.Find<BeatmapInfo>(id)!.OnlineID = installed_beatmap_id);

                var beatmap = manager.QueryBeatmap(b => b.ID == id)!;
                installedHash = beatmap.MD5Hash;
                installedTitle = $"{beatmap.Metadata.Title} [{beatmap.DifficultyName}]";
                installed[installed_beatmap_id] = new RitsuTwitchInstalled(installedHash, imported.PerformRead(set => set.OnlineID), installedTitle);

                Game.PresentBeatmap(beatmap.BeatmapSet!, difficulty => difficulty.ID == id);
            });
            AddUntilStep("wait for Song Select", () => Game.ScreenStack.CurrentScreen is SoloSongSelect select && select.IsLoaded);

            AddStep("create the controller with fakes", () => twitch = createController());

            if (enabled)
                AddStep("enable Twitch requests", () => Game.LocalConfig.SetValue(OsuSetting.RitsuTwitchEnabled, true));

            AddStep("show the play queue with the fake controller", () =>
            {
                Add(new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (Type, object)[] { (typeof(RitsuTwitchController), twitch) },
                    Child = queue = new RitsuQueuePanel(Game, (SoloSongSelect)Game.ScreenStack.CurrentScreen),
                });
            });
            AddUntilStep("wait for the queue to load", () => queue.IsLoaded);
            AddStep("show the play queue", () => queue.Show());
        }

        private RitsuTwitchController createController() => new RitsuTwitchController(
            new FakeChat(),
            id => installed.TryGetValue(id, out var found) ? found : null,
            (_, _) => Task.FromResult(missingSet()),
            (_, _) => Task.FromResult(missingSet()),
            hash => Game.RitsuQueue.Snapshot().Any(item => item.Hash == hash),
            (hash, viewer) => Game.ResolveRitsuQueueBeatmap(hash) is { } map && Game.RitsuQueue.Add(map, viewer),
            set => downloads.Add(set),
            () => 0,
            notices.Add,
            () => false,
            action => action(),
            Game.LocalConfig.GetBindable<bool>(OsuSetting.RitsuTwitchEnabled),
            new Bindable<string>(string.Empty),
            new Bindable<bool>(),
            new Bindable<string>(string.Empty),
            RitsuTwitchRules.CreateDefault());

        private bool shows(string text) => queue.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == text);

        // The innermost clickable container that shows the label: the text action, not the panel around it.
        private void clickButton(string label) => queue.ChildrenOfType<OsuClickableContainer>()
                                                       .Last(c => c.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == label))
                                                       .TriggerClick();

        private static APIBeatmapSet missingSet() => new APIBeatmapSet
        {
            OnlineID = 77,
            Title = "Missing song",
            Beatmaps = new[]
            {
                new APIBeatmap
                {
                    OnlineID = missing_beatmap_id,
                    RulesetID = 0,
                    StarRating = 4,
                    DifficultyName = "Hard",
                },
            },
        };

        private sealed class FakeChat : IRitsuChatSource
        {
            private readonly Bindable<RitsuChatState> state = new Bindable<RitsuChatState>(RitsuChatState.Off);

            public event Action<RitsuChatMessage>? MessageReceived;

            public IBindable<RitsuChatState> State => state;

            // The channel is always empty in these tests, so the controller never asks for a connection.
            public void Connect(string channel) => throw new InvalidOperationException("The Twitch tests never connect.");

            public void Disconnect()
            {
            }

            public void Raise(RitsuChatMessage message) => MessageReceived?.Invoke(message);

            public void Dispose()
            {
            }
        }
    }
}
