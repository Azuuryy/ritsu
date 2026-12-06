// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.IO;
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
using osu.Game.Overlays;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Osu;
using osu.Game.Screens.Edit;
using osu.Game.Skinning;
using osu.Game.Skinning.Components;
using osu.Game.Skinning.Interfaces;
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

        private RitsuInterfaceEditSession session => skinEditor.InterfaceSession!;

        [SetUpSteps]
        public override void SetUpSteps()
        {
            AddStep("clear interfaces", () =>
            {
                foreach (var v in store.Versions.ToArray())
                    store.Delete(v.ID);
                store.ActiveID = null;
                layouts.Draft = null;
            });

            base.SetUpSteps();

            AddStep("reset skin", () => skins.CurrentSkinInfo.SetDefault());
            AddUntilStep("wait for hud load", () => Player.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));

            AddStep("reload skin editor", () =>
            {
                if (skinEditor.IsNotNull())
                    skinEditor.Expire();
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

        private void addBox(System.Func<SkinnableContainer> target) => AddStep("add a box", () => target().Add(new BigBlackBox { Anchor = Anchor.Centre, Origin = Anchor.Centre }));

        private void save() => AddStep("save", () => skinEditor.Save());

        private void waitReload() => AddUntilStep("zones rebuilt", () => !session.ReloadPending && Player.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));

        private RitsuInterfaceLayer sharedLayer(int index) => store.Active!.Zones[RitsuInterfaceZone.SharedHud][index];

        private static bool hasBox(RitsuInterfaceLayer layer) => layer.Readable().Any(i => i.Type == typeof(BigBlackBox));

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
            AddStep("count shared HUD elements", () => shown = shared.Components.Count);
            save();
            AddAssert("active version named Gameplay 1", () => store.Active?.Name, () => Is.EqualTo("Gameplay 1"));
            AddAssert("one layer per zone", () => store.Active!.Zones.Count == 3 && store.Active.Zones.Values.All(l => l.Count == 1));
            AddAssert("shared HUD holds what was shown", () => sharedLayer(0).Readable().Count(), () => Is.EqualTo(shown));
        }

        [Test]
        public void PlacedComponentGoesToTheCurrentLayer()
        {
            save();
            AddStep("add a layer", () => session.AddLayer(RitsuInterfaceZone.SharedHud));
            waitReload();
            addBox(() => shared);
            save();
            AddAssert("box in the new layer", () => hasBox(sharedLayer(1)) && !hasBox(sharedLayer(0)));
        }

        [Test]
        public void HiddenLayerElementsSurviveSave()
        {
            save();
            AddStep("add a layer", () => session.AddLayer(RitsuInterfaceZone.SharedHud));
            waitReload();
            addBox(() => shared);
            AddStep("hide the new layer", () => session.SetHidden(RitsuInterfaceZone.SharedHud, session.Draft!.Zones[RitsuInterfaceZone.SharedHud][1].ID, true));
            waitReload();
            AddAssert("box not shown", () => !shared.Components.OfType<BigBlackBox>().Any());
            save();
            AddAssert("box still saved in the hidden layer", () => hasBox(sharedLayer(1)) && sharedLayer(1).Hidden);
        }

        [Test]
        public void UndoRestoresLayerChanges()
        {
            string front = string.Empty;
            string back = string.Empty;

            save();
            AddStep("add a layer", () => session.AddLayer(RitsuInterfaceZone.SharedHud));
            waitReload();
            addBox(() => shared);
            AddStep("remember the layers", () =>
            {
                back = session.Draft!.Zones[RitsuInterfaceZone.SharedHud][0].ID;
                front = session.Draft.Zones[RitsuInterfaceZone.SharedHud][1].ID;
            });
            AddStep("move the box to the back layer", () => session.MoveToLayer(shared.Components.OfType<BigBlackBox>().ToArray(), back));
            waitReload();
            AddAssert("box in the back layer", () => RitsuInterfaceLayouts.LayerOf(shared.Components.OfType<BigBlackBox>().Single()), () => Is.EqualTo(back));

            AddStep("undo", () => ((IEditorChangeHandler)skinEditor).RestoreState(-1));
            waitReload();
            AddAssert("box back in the front layer", () => RitsuInterfaceLayouts.LayerOf(shared.Components.OfType<BigBlackBox>().Single()), () => Is.EqualTo(front));

            AddStep("hide the front layer", () => session.SetHidden(RitsuInterfaceZone.SharedHud, front, true));
            waitReload();
            AddAssert("box hidden", () => !shared.Components.OfType<BigBlackBox>().Any());
            AddStep("undo", () => ((IEditorChangeHandler)skinEditor).RestoreState(-1));
            waitReload();
            AddAssert("box shown again", () => shared.Components.OfType<BigBlackBox>().Count(), () => Is.EqualTo(1));
        }

        [Test]
        public void RevertToDefaultKeepsTheVersion()
        {
            addBox(() => shared);
            save();
            AddStep("revert to default", () => typeof(SkinEditor).GetMethod("revert", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(skinEditor, null));
            waitReload();
            AddAssert("box gone from the screen", () => !shared.Components.OfType<BigBlackBox>().Any());
            AddAssert("saved version still has the box", () => hasBox(sharedLayer(0)));
            save();
            AddAssert("after saving, the version holds the default", () => !hasBox(sharedLayer(0)));
            assertSkinUntouched();
        }

        [Test]
        public void DeleteLayerMovesItsElementsDown()
        {
            save();
            AddStep("add a layer", () => session.AddLayer(RitsuInterfaceZone.SharedHud));
            waitReload();
            addBox(() => shared);
            AddStep("delete the front layer", () => session.DeleteLayer(RitsuInterfaceZone.SharedHud, session.Draft!.Zones[RitsuInterfaceZone.SharedHud][1].ID));
            waitReload();
            AddAssert("box still shown", () => shared.Components.OfType<BigBlackBox>().Count(), () => Is.EqualTo(1));
            save();
            AddAssert("one layer, holding the box", () => store.Active!.Zones[RitsuInterfaceZone.SharedHud].Count == 1 && hasBox(sharedLayer(0)));
        }

        [Test]
        public void LastLayerCannotBeDeleted()
        {
            save();
            AddAssert("deleting the only layer fails", () => !session.DeleteLayer(RitsuInterfaceZone.SharedHud, session.Draft!.Zones[RitsuInterfaceZone.SharedHud][0].ID));
        }

        [Test]
        public void SongSelectStillSavesToTheSkin()
        {
            SkinEditor songSelectEditor = null!;
            SkinnableContainer songSelect = null!;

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
            AddUntilStep("song select layout saved in the skin", () => skins.CurrentSkin.Value.LayoutInfos.ContainsKey(GlobalSkinnableContainers.SongSelect));
            AddAssert("no interface version", () => store.Versions, () => Is.Empty);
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
}
