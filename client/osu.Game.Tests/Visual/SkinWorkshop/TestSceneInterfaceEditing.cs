// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Framework.Extensions;
using osu.Game.Overlays;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Osu;
using osu.Game.Screens.Edit;
using osu.Game.Screens.Play;
using osu.Game.Skinning;
using osu.Game.Skinning.Components;
using osu.Game.Skinning.Interfaces;
using osuTK;
using osu.Game.Tests.Resources;
using osu.Game.Tests.Visual.Gameplay;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>Ritsu: the skin editor saves gameplay zones to the interface version, never to the skin (Skin Workshop interfaces, part 1).</summary>
    public partial class TestSceneInterfaceEditing : PlayerTestScene
    {
        private SkinEditor skinEditor = null!;

        protected override bool Autoplay => true;

        protected override Ruleset CreatePlayerRuleset() => new OsuRuleset();

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        [Cached]
        public readonly EditorClipboard Clipboard = new EditorClipboard();

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        private TemporaryNativeStorage storage = null!;
        private RitsuInterfaceStore store = null!;
        private RitsuInterfaceLayouts layouts = null!;

        private System.Guid skinID;
        private int skinCount;
        private string skinLayouts = string.Empty;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            storage = new TemporaryNativeStorage("ritsu-interface-editing");
            store = new RitsuInterfaceStore(storage);
            layouts = new RitsuInterfaceLayouts(store, new Bindable<bool>());
            dependencies.Cache(store);
            dependencies.Cache(layouts);
            return dependencies;
        }

        private SkinnableContainer zone(RitsuInterfaceZone z) => Player.ChildrenOfType<SkinnableContainer>().Single(c => RitsuInterfaceZones.For(c.Lookup) == z);

        private SkinnableContainer shared => zone(RitsuInterfaceZone.SharedHud);

        /// <summary>The osu! HUD, where a version draws every element that follows the screen.</summary>
        private SkinnableContainer hud => zone(RitsuInterfaceZone.RulesetHud);

        private SkinnableContainer playfieldZone => zone(RitsuInterfaceZone.Playfield);

        private IEnumerable<BigBlackBox> screenBoxes() => shared.Components.Concat(hud.Components).OfType<BigBlackBox>();

        private RitsuInterfaceEditSession session => skinEditor.InterfaceSession!;

        [SetUpSteps]
        public override void SetUpSteps()
        {
            AddStep("clear interfaces", () =>
            {
                // The last test's editor goes first, at once: left fading out, it would still show its draft over the next test's zones.
                if (skinEditor.IsNotNull())
                    Remove(skinEditor, true);

                foreach (var v in store.Versions.ToArray())
                    store.Delete(v.ID);
                store.ActiveID = null;
                layouts.Draft = null;
            });

            // Before the player loads: a skin change reaching the zones later would rebuild one zone in the middle of a test.
            AddStep("reset skin", () => skins.CurrentSkinInfo.SetDefault());

            base.SetUpSteps();

            AddUntilStep("wait for hud load", () => Player.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));

            AddStep("reload skin editor", () =>
            {
                Player.ScaleTo(0.4f);
                LoadComponentAsync(skinEditor = new SkinEditor(Player), Add);
            });
            AddUntilStep("wait for loaded", () => skinEditor.IsLoaded && skinEditor.InterfaceSession != null);

            AddStep("remember the skin", () =>
            {
                skinID = skins.CurrentSkinInfo.Value.ID;
                skinCount = realm.Run(r => r.All<SkinInfo>().Count());
                skinLayouts = JsonConvert.SerializeObject(skins.CurrentSkin.Value.LayoutInfos);
            });
        }

        private void addBox(System.Func<SkinnableContainer> target, float x = 0) => AddStep("add a box", () => target().Add(new BigBlackBox { Anchor = Anchor.Centre, Origin = Anchor.Centre, X = x }));

        private void save() => AddStep("save", () => skinEditor.Save());

        private void waitReload() => AddUntilStep("zones rebuilt", () => !session.ReloadPending && Player.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));

        private RitsuInterfaceLayer savedLayer(int index) => store.Active!.Layers[index];

        private static bool hasBox(RitsuInterfaceLayer layer) => layer.Readable().Any(i => i.info.Type == typeof(BigBlackBox));

        private void assertSkinUntouched() => AddAssert("skin untouched", () =>
            skins.CurrentSkinInfo.Value.ID == skinID
            && realm.Run(r => r.All<SkinInfo>().Count()) == skinCount
            && JsonConvert.SerializeObject(skins.CurrentSkin.Value.LayoutInfos) == skinLayouts);

        [Test]
        public void GameplaySaveNeverTouchesTheSkin()
        {
            addBox(() => shared);
            save();
            assertSkinUntouched();
            AddAssert("one version saved", () => store.Versions.Count, () => Is.EqualTo(1));
        }

        [Test]
        public void ChangingSkinWithoutEditsCreatesNoVersion()
        {
            AddStep("change the skin", () => skins.CurrentSkinInfo.Value = skins.DefaultClassicSkin.SkinInfo);
            AddUntilStep("skin changed", () => skins.CurrentSkin.Value.SkinInfo.ID == skins.DefaultClassicSkin.SkinInfo.ID);
            AddWaitStep("let the editor react", 5);
            AddAssert("no version created", () => store.Versions, () => Is.Empty);
        }

        [Test]
        public void FirstSaveCreatesAVersionFromWhatIsShown()
        {
            int shown = 0;
            AddStep("count shown elements", () => shown = shared.Components.Count + hud.Components.Count + playfieldZone.Components.Count);
            save();
            AddAssert("saved into a copy of Lazer, now active", () => store.Active?.Name, () => Is.EqualTo("Lazer (copy)"));
            AddAssert("Lazer is unchanged", () => store.Sets.Get(RitsuBuiltInSets.LAZER)!.Gameplay, () => Is.Null);
            AddAssert("one layer", () => store.Active!.Layers.Count, () => Is.EqualTo(1));
            AddAssert("it holds what was shown", () => savedLayer(0).Readable().Count(), () => Is.EqualTo(shown));
        }

        [Test]
        public void PlacedComponentGoesToTheCurrentLayer()
        {
            save();
            AddStep("add a layer", () => session.AddLayer());
            waitReload();
            addBox(() => shared);
            save();
            AddAssert("box in the new layer", () => hasBox(savedLayer(1)) && !hasBox(savedLayer(0)));
        }

        [Test]
        public void HiddenLayerElementsSurviveSave()
        {
            save();
            AddStep("add a layer", () => session.AddLayer());
            waitReload();
            addBox(() => shared);
            AddStep("hide the new layer", () => session.SetHidden(session.Draft!.Layers[1].ID, true));
            waitReload();
            AddAssert("box not shown", () => !screenBoxes().Any());
            save();
            AddAssert("box still saved in the hidden layer", () => hasBox(savedLayer(1)) && savedLayer(1).Hidden);
        }

        [Test]
        public void UndoRestoresLayerChanges()
        {
            string front = string.Empty;
            string back = string.Empty;

            save();
            AddStep("add a layer", () => session.AddLayer());
            waitReload();
            addBox(() => shared);
            AddStep("remember the layers", () =>
            {
                back = session.Draft!.Layers[0].ID;
                front = session.Draft.Layers[1].ID;
            });
            AddStep("move the box to the back layer", () => session.MoveToLayer(screenBoxes().ToArray<Drawable>(), back));
            waitReload();
            AddAssert("box in the back layer", () => RitsuInterfaceLayouts.LayerOf(screenBoxes().Single()), () => Is.EqualTo(back));

            AddStep("undo", () => ((IEditorChangeHandler)skinEditor).RestoreState(-1));
            waitReload();
            AddAssert("box back in the front layer", () => RitsuInterfaceLayouts.LayerOf(screenBoxes().Single()), () => Is.EqualTo(front));

            AddStep("hide the front layer", () => session.SetHidden(front, true));
            waitReload();
            AddAssert("box hidden", () => !screenBoxes().Any());
            AddStep("undo", () => ((IEditorChangeHandler)skinEditor).RestoreState(-1));
            waitReload();
            AddAssert("box shown again", () => screenBoxes().Count(), () => Is.EqualTo(1));
        }

        [Test]
        public void RevertToDefaultKeepsTheVersion()
        {
            addBox(() => shared);
            save();
            AddStep("revert to default", () => typeof(SkinEditor).GetMethod("revert", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(skinEditor, null));
            waitReload();
            AddAssert("box gone from the screen", () => !screenBoxes().Any());
            AddAssert("saved version still has the box", () => hasBox(savedLayer(0)));
            save();
            AddAssert("after saving, the version holds the default", () => !hasBox(savedLayer(0)));
            assertSkinUntouched();
        }

        [Test]
        public void DeleteLayerMovesItsElementsDown()
        {
            save();
            AddStep("add a layer", () => session.AddLayer());
            waitReload();
            addBox(() => shared);
            AddStep("delete the front layer", () => session.DeleteLayer(session.Draft!.Layers[1].ID));
            waitReload();
            AddAssert("box still shown", () => screenBoxes().Count(), () => Is.EqualTo(1));
            save();
            AddAssert("one layer, holding the box", () => store.Active!.Layers.Count == 1 && hasBox(savedLayer(0)));
        }

        [Test]
        public void LastLayerCannotBeDeleted()
        {
            save();
            AddAssert("deleting the only layer fails", () => !session.DeleteLayer(session.Draft!.Layers[0].ID));
        }

        [Test]
        public void SwitchingFollowsKeepsTheScreenPosition()
        {
            Vector2 before = Vector2.Zero;

            save();
            AddStep("scale the playfield", () => playfieldZone.Scale = new Vector2(0.7f));
            addBox(() => hud, 40);
            AddStep("remember the box's place", () => before = screenBoxes().Single().ScreenSpaceDrawQuad.Centre);
            AddStep("follow the playfield", () => session.SetFollowsPlayfield(screenBoxes().ToArray<Drawable>(), true));
            waitReload();
            AddAssert("the box is in the playfield", () => playfieldZone.Components.OfType<BigBlackBox>().Count(), () => Is.EqualTo(1));
            AddAssert("at the same place on screen", () => Vector2.Distance(playfieldZone.Components.OfType<BigBlackBox>().Single().ScreenSpaceDrawQuad.Centre, before),
                () => Is.LessThan(1));
            AddAssert("the session knows", () => session.FollowsPlayfield(playfieldZone.Components.OfType<BigBlackBox>().Single()));

            AddStep("undo", () => ((IEditorChangeHandler)skinEditor).RestoreState(-1));
            waitReload();
            AddAssert("back on the screen", () => screenBoxes().Count() == 1 && !playfieldZone.Components.OfType<BigBlackBox>().Any());
            AddAssert("at its old place", () => Vector2.Distance(screenBoxes().Single().ScreenSpaceDrawQuad.Centre, before), () => Is.LessThan(1));
        }

        [Test]
        public void SwitchingFollowsKeepsTheCentreOfAnOffCentreElementUnderARotatedPlayfield()
        {
            Vector2 before = Vector2.Zero;

            save();
            AddStep("rotate and scale the playfield", () =>
            {
                playfieldZone.Rotation = 30;
                playfieldZone.Scale = new Vector2(0.8f);
            });
            AddStep("add a box with its origin in a corner", () => hud.Add(new BigBlackBox { Anchor = Anchor.Centre, Origin = Anchor.TopRight, X = 60 }));
            AddStep("remember its centre", () => before = screenBoxes().Single().ScreenSpaceDrawQuad.Centre);

            AddStep("follow the playfield", () => session.SetFollowsPlayfield(screenBoxes().ToArray<Drawable>(), true));
            waitReload();
            AddAssert("its centre stays", () => Vector2.Distance(playfieldZone.Components.OfType<BigBlackBox>().Single().ScreenSpaceDrawQuad.Centre, before),
                () => Is.LessThan(1));

            AddStep("follow the screen again", () => session.SetFollowsPlayfield(playfieldZone.Components.OfType<BigBlackBox>().ToArray<Drawable>(), false));
            waitReload();
            AddAssert("its centre still stays", () => Vector2.Distance(screenBoxes().Single().ScreenSpaceDrawQuad.Centre, before), () => Is.LessThan(1));
        }

        [Test]
        public void CaptureKeepsWhatEachElementFollows()
        {
            save();
            addBox(() => playfieldZone);
            save();
            AddAssert("stored as following the playfield", () => store.Active!.AllElements()
                                                                    .Single(e => RitsuInterfaceLayer.Read(e.element)?.Type == typeof(BigBlackBox))
                                                                    .element.FollowsPlayfield);
        }

        [Test]
        public void BringToFrontStaysInItsLayer()
        {
            string[] layerIDs = null!;

            save();
            AddStep("add a layer", () => session.AddLayer());
            waitReload();
            addBox(() => hud, 10);
            addBox(() => hud, 50);
            AddStep("remember the layers", () => layerIDs = session.Draft!.Layers.Select(l => l.ID).ToArray());
            AddStep("bring the first box to front", () => session.BringToFront(screenBoxes().Where(b => b.X == 10).ToArray<Drawable>()));
            waitReload();
            save();
            AddAssert("layer order unchanged", () => store.Active!.Layers.Select(l => l.ID), () => Is.EqualTo(layerIDs));
            AddAssert("the first box is last in its layer", () => savedLayer(1).Readable().Last().info.Position.X, () => Is.EqualTo(10));
        }

        [Test]
        public void SongSelectSavesToTheSongSelectInterface()
        {
            SkinEditor songSelectEditor = null!;
            SkinnableContainer songSelect = null!;
            RitsuInterfaceStore songSelectStore = null!;

            AddStep("clear Song Select interfaces", () =>
            {
                songSelectStore = Dependencies.Get<RitsuInterfaceLayoutSet>().SongSelect.Store;
                foreach (var v in songSelectStore.Versions.ToArray())
                    songSelectStore.Delete(v.ID);
                songSelectStore.ActiveID = null;
            });
            AddStep("edit a song select target", () =>
            {
                var target = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = songSelect = new SkinnableContainer(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.SongSelect)) { RelativeSizeAxes = Axes.Both },
                };
                Add(target);
                skinEditor.Expire();
                LoadComponentAsync(songSelectEditor = new SkinEditor(target), Add);
            });
            AddUntilStep("loaded", () => songSelectEditor.IsLoaded && songSelect.ComponentsLoaded);
            addBox(() => songSelect);
            AddStep("save", () => songSelectEditor.Save());
            AddUntilStep("Song Select interface saved", () => songSelectStore.Versions.Count, () => Is.EqualTo(1));
            AddAssert("no gameplay interface version", () => store.Versions, () => Is.Empty);
            assertSkinUntouched();
        }

        [Test]
        public void ImageDropIsRefusedOnGameplay()
        {
            int files = 0;
            string image = Path.Combine(Path.GetTempPath(), "ritsu-interface-drop.png");

            AddStep("count skin files", () => files = skins.CurrentSkinInfo.Value.PerformRead(s => s.Files.Count));
            AddStep("drop an image", () =>
            {
                File.WriteAllBytes(image, new byte[] { 0x89, 0x50, 0x4E, 0x47 });
                skinEditor.Import(image);
            });
            AddWaitStep("let it run", 5);
            AddAssert("no sprite placed", () => !Player.ChildrenOfType<SkinnableSprite>().Any(sp => sp.SpriteName.Value == "ritsu-interface-drop.png"));
            AddAssert("no file added to the skin", () => skins.CurrentSkinInfo.Value.PerformRead(s => s.Files.Count), () => Is.EqualTo(files));
            assertSkinUntouched();
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            storage?.Dispose();
        }
    }

    public partial class TestSceneInterfaceEditorClosing : OsuGameTestScene
    {
        private const string version_path = "ritsu/interfaces/gameplay/old.json";
        private static readonly byte[] format_one = """
            {
                "FormatVersion": 1,
                "ID": "old",
                "Name": "First build",
                "Zones": { "Playfield": [{ "Name": "Playfield", "Elements": [] }] }
            }
            """u8.ToArray();

        protected override TestOsuGame CreateTestGame()
        {
            File.WriteAllBytes(LocalStorage.GetFullPath(version_path, true), format_one);
            File.WriteAllText(LocalStorage.GetFullPath("ritsu/interfaces/gameplay/active.json", true), @"{ ""ID"": ""old"" }");
            return base.CreateTestGame();
        }

        [Test]
        public void ClosingTheEditorWithoutEditingLeavesTheFileAlone()
        {
            SkinEditorOverlay overlay = null!;

            AddAssert("the format 1 interface was converted into the active set", () => Game.Dependencies.Get<RitsuInterfaceStore>().Active, () => Is.Not.Null);
            AddStep("select a playable beatmap", () =>
            {
                using var archive = TestResources.OpenResource("Archives/241526 Soleily - Renatus_virtual_quick.osz");
                var imported = Game.BeatmapManager.Import(new ImportTask(archive, "Renatus.osz")).GetResultSafely();
                Game.Beatmap.Value = imported!.PerformRead(set => Game.BeatmapManager.GetWorkingBeatmap(set.Beatmaps.First(b => b.Ruleset.ShortName == "osu")));
            });
            AddStep("open the editor in gameplay", () =>
            {
                overlay = Game.Dependencies.Get<SkinEditorOverlay>();
                overlay.Show();
            });
            AddUntilStep("gameplay editor ready", () => Game.ScreenStack.CurrentScreen is Player player
                                                        && player.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded)
                                                        && Game.ChildrenOfType<SkinEditor>().SingleOrDefault() is { InterfaceSession: { ReloadPending: false } }
                                                        && Game.ChildrenOfType<SkinBlueprintContainer>().Any());
            AddStep("close the editor", () => overlay.Hide());
            AddAssert("the format 1 bytes are unchanged", () => File.ReadAllBytes(Game.Storage.GetFullPath(version_path)), () => Is.EqualTo(format_one));
        }
    }
}
