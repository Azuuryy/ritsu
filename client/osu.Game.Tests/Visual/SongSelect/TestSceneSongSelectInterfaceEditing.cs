// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Input;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Screens.Select;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneSongSelectInterfaceEditing : OsuGameTestScene
    {
        private SoloSongSelect songSelect = null!;
        private SkinManager skins => Game.Dependencies.Get<SkinManager>();
        private RitsuInterfaceStore store => Game.Dependencies.Get<RitsuInterfaceLayoutSet>().SongSelect.Store;
        private SkinEditor editor => Game.ChildrenOfType<SkinEditor>().Single();

        [Test]
        public void InGameEditorNeverWritesTheSkin()
        {
            const string id = RitsuSongSelectComponents.LEADERBOARD;
            (Guid id, string hash, (string name, string hash)[] files, string layout) before = default;
            RitsuMainComponent? leaderboard = null;
            Vector2 start = Vector2.Zero;
            Vector2? movement = null;

            AddStep("make Lazer the active set", () => store.ActiveID = RitsuBuiltInSets.LAZER);
            loadSongSelect();
            AddAssert("no saved Song Select interface", () => store.Versions.Count, () => Is.Zero);
            AddStep("snapshot the current skin", () => before = skinSnapshot());
            openEditor();
            AddWaitStep("let the editor scaling settle", 5);

            AddStep("select the leaderboard frame if present", () =>
            {
                leaderboard = frameOf(id);
                if (leaderboard == null)
                    return;

                InputManager.MoveMouseTo(leaderboard.ScreenSpaceDrawQuad.Centre);
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("leaderboard selected when present", () => leaderboard == null || editor.SelectedComponents.SingleOrDefault() == leaderboard);
            AddStep("drag the leaderboard 100 px right", () =>
            {
                if (leaderboard == null)
                    return;

                InputManager.MoveMouseTo(start = leaderboard.ScreenSpaceDrawQuad.Centre);
                InputManager.PressKey(Key.AltLeft);
                InputManager.PressButton(MouseButton.Left);
                InputManager.MoveMouseTo(start + new Vector2(50, 0));
                InputManager.MoveMouseTo(start + new Vector2(100, 0));
                InputManager.ReleaseButton(MouseButton.Left);
                InputManager.ReleaseKey(Key.AltLeft);
            });
            AddStep("save through the editor", () =>
            {
                movement = leaderboard?.ScreenSpaceDrawQuad.Centre - start;
                InputManager.Keys(PlatformAction.Save);
            });
            AddStep("verify the interface was saved and the skin stayed untouched", () =>
            {
                var after = skinSnapshot();
                Assert.Multiple(() =>
                {
                    Assert.That(store.Versions.Select(v => v.Name), Is.EqualTo(new[] { "Lazer (copy)" }), "saved into a copy of Lazer");
                    Assert.That(store.Active?.Layers.SelectMany(l => l.Readable()).Select(e => RitsuMainComponent.StoredComponentID(e.info))
                                ?? Enumerable.Empty<string?>(), Does.Contain(id), "saved leaderboard frame");
                    Assert.That(movement?.X, Is.EqualTo(100).Within(2), "leaderboard drag in screen pixels");
                    Assert.That(movement?.Y, Is.EqualTo(0).Within(2), "leaderboard vertical movement");
                    Assert.That(after.id, Is.EqualTo(before.id), "current skin ID");
                    Assert.That(after.hash, Is.EqualTo(before.hash), "current skin hash");
                    Assert.That(after.files, Is.EqualTo(before.files), "current skin files");
                    Assert.That(after.layout, Is.EqualTo(before.layout), "current skin Song Select layout");
                });
            });
        }

        [Test]
        public void InGameEditorShowsEveryComponent()
        {
            loadSongSelect();
            openEditor();
            AddStep("verify exactly one frame for each default component", () =>
            {
                var expected = songSelect.Slots.Where(kv => kv.Value.ShownByDefault.Value).Select(kv => kv.Key).ToArray();
                var actual = songSelect.ChildrenOfType<RitsuMainComponent>().Select(f => f.ComponentID.Value).ToArray();
                Assert.That(expected, Is.Not.Empty);
                Assert.That(actual, Is.EquivalentTo(expected));
            });
        }

        [Test]
        public void InGameEditorCopiesABuiltInSet()
        {
            AddStep("make Stable the active set", () => store.ActiveID = RitsuBuiltInSets.STABLE);
            loadSongSelect();
            openEditor();
            AddStep("save through the editor", () => InputManager.Keys(PlatformAction.Save));
            AddUntilStep("a copy of Stable is active", () => store.Sets.Active.Name, () => Is.EqualTo("Stable (copy)"));
            AddAssert("the copy starts from Stable", () => store.Sets.Active.PlayMenuStart, () => Is.EqualTo(RitsuComponentVersion.Stable));
            AddAssert("the copy holds the Play menu", () => store.Active, () => Is.Not.Null);
            AddAssert("Stable is unchanged", () => store.Sets.Get(RitsuBuiltInSets.STABLE)!.PlayMenu, () => Is.Null);
            AddStep("back to Lazer", () => store.ActiveID = RitsuBuiltInSets.LAZER);
        }

        [Test]
        public void InGameEditorRefusesDelete()
        {
            const string id = RitsuSongSelectComponents.SEARCH;
            RitsuMainComponent? search = null;

            loadSongSelect();
            openEditor();
            AddStep("select the search frame", () =>
            {
                search = frameOf(id);
                Assert.That(search, Is.Not.Null, "the editor must supply a search frame to delete");
                InputManager.MoveMouseTo(search!.ScreenSpaceDrawQuad.Centre);
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("search frame selected", () => editor.SelectedComponents.SingleOrDefault(), () => Is.SameAs(search));
            AddStep("press Delete", () => InputManager.Key(Key.Delete));
            AddAssert("the search frame is still present", () => frameOf(id), () => Is.SameAs(search));
        }

        private void loadSongSelect()
        {
            AddStep("use the default skin, lazer Song Select and no player set", () =>
            {
                foreach (var set in store.Sets.Sets.Where(s => !s.IsBuiltIn).ToList())
                    store.Delete(set.ID);
                skins.CurrentSkinInfo.SetDefault();
                Game.LocalConfig.SetValue(OsuSetting.ToriiLegacyFooterUseSkin, false);
            });
            PushAndConfirm(() => songSelect = new SoloSongSelect());
            AddUntilStep("Song Select is ready", () => songSelect.CarouselItemsPresented && songSelect.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));
        }

        private void openEditor()
        {
            AddStep("open the in-game editor", () =>
            {
                InputManager.PressKey(Key.ControlLeft);
                InputManager.PressKey(Key.ShiftLeft);
                InputManager.Key(Key.S);
                InputManager.ReleaseKey(Key.ShiftLeft);
                InputManager.ReleaseKey(Key.ControlLeft);
            });
            AddUntilStep("editor is ready", () => Game.ChildrenOfType<SkinBlueprintContainer>().Any()
                                                  && songSelect.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));
        }

        private RitsuMainComponent? frameOf(string id) => songSelect.ChildrenOfType<RitsuMainComponent>().SingleOrDefault(f => f.ComponentID.Value == id);

        private (Guid id, string hash, (string name, string hash)[] files, string layout) skinSnapshot()
        {
            var skin = skins.CurrentSkin.Value;
            skin.LayoutInfos.TryGetValue(GlobalSkinnableContainers.SongSelect, out var layout);
            return skin.SkinInfo.PerformRead(info => (
                info.ID,
                info.Hash,
                info.Files?.OrderBy(f => f.Filename, StringComparer.Ordinal).Select(f => (f.Filename, f.File.Hash)).ToArray() ?? Array.Empty<(string, string)>(),
                JsonConvert.SerializeObject(layout)));
        }
    }
}
