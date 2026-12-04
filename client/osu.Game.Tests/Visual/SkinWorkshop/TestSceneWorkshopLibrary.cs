// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays.Dialog;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Resources;
using osuTK.Input;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneWorkshopLibrary : ScreenTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private ComponentLibraryStore library { get; set; } = null!;

        private SkinWorkshopScreen screen = null!;
        private Live<SkinInfo> other = null!;
        private TemporaryNativeStorage? sources;

        private Live<SkinInfo> skin(Guid id) => realm.Run(r => r.Find<SkinInfo>(id)!.ToLive(realm));

        private WorkshopLibraryPanel grid => screen.LibraryPanel;

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("empty the library", () =>
            {
                foreach (var component in library.All())
                    library.Delete(component.ID);
            });
            AddStep("import another legacy skin", () =>
            {
                other = skins.Import(new ImportTask(TestResources.OpenResource("Archives/ogg-skin.osk"), "ogg-skin.osk")).GetResultSafely()!;
                skins.RetouchStore.Save(other.ID, new SkinRetouches());
                skins.RetouchStore.Save(SkinInfo.CLASSIC_SKIN, new SkinRetouches());
            });
        }

        public override void TearDownSteps()
        {
            AddStep("drop unsaved changes", () =>
            {
                if (screen?.IsCurrentScreen() == true)
                    screen.Draft.Value = skins.RetouchStore.Load(screen.EditedSkin.Value.ID);
                DialogOverlay.CurrentDialog?.Hide();
                sources?.Dispose();
                sources = null;
            });

            base.TearDownSteps();
        }

        [Test]
        public void CopyThenPlaceOnAnotherSkin()
        {
            (string, string)[] otherFiles = null!;

            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select HUD", () => screen.SelectedCategory.Value = WorkshopCategory.Hud);
            AddStep("copy the health bar", () => grid.CopyToLibrary(LibraryComponentType.HealthBar));
            AddUntilStep("thumbnail shown", () => grid.Thumbnails.Count(), () => Is.EqualTo(1));
            AddAssert("named after the skin and type", () => library.All().Single().Name, () => Does.EndWith("Health bar"));

            AddStep("record the other skin's files", () => otherFiles = snapshot(other));
            AddStep("switch to the other skin", () => screen.EditedSkin.Value = other);
            AddUntilStep("other skin loaded", () => screen.Style.Value == WorkshopSkinStyle.Legacy && screen.EditedSkin.Value.ID == other.ID);
            AddStep("select HUD", () => screen.SelectedCategory.Value = WorkshopCategory.Hud);
            AddUntilStep("thumbnail shown", () => grid.Thumbnails.Count(), () => Is.EqualTo(1));

            AddStep("click the thumbnail", () =>
            {
                InputManager.MoveMouseTo(grid.Thumbnails.Single());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("health bar placed on the draft", () => screen.Draft.Value.Images.Keys, () => Does.Contain("scorebar-bg").And.Contain("scorebar-colour"));
            AddAssert("placed files are in the other skin's retouches",
                () => screen.Draft.Value.Images.Values.All(path => skins.RetouchStore.GetSkinStorage(other.ID).Exists(path)));
            AddAssert("other skin's files unchanged", () => snapshot(other), () => Is.EqualTo(otherFiles));
        }

        [Test]
        public void RenameAndDeleteFromTheGrid()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select HUD", () => screen.SelectedCategory.Value = WorkshopCategory.Hud);
            AddStep("copy the health bar", () => grid.CopyToLibrary(LibraryComponentType.HealthBar));
            AddUntilStep("thumbnail shown", () => grid.Thumbnails.Count(), () => Is.EqualTo(1));
            AddStep("place it", () => grid.Thumbnails.Single().TriggerClick());
            AddUntilStep("placed", () => screen.Draft.Value.Images.Keys, () => Does.Contain("scorebar-bg"));

            AddStep("double-click the name", () =>
            {
                InputManager.MoveMouseTo(grid.Thumbnails.Single().NameText);
                InputManager.Click(MouseButton.Left);
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("renaming", () => grid.Thumbnails.Single().NameText.Editing);
            AddStep("type a name", () =>
            {
                grid.Thumbnails.Single().NameText.ChildrenOfType<OsuTextBox>().Single().Text = "My bar";
                InputManager.Key(Key.Enter);
            });
            AddUntilStep("renamed in the library", () => library.All().Single().Name, () => Is.EqualTo("My bar"));

            AddStep("right-click the thumbnail", () =>
            {
                InputManager.MoveMouseTo(grid.Thumbnails.Single());
                InputManager.Click(MouseButton.Right);
            });
            AddStep("choose Delete", () => screen.ChildrenOfType<OsuContextMenu>().Single().ChildrenOfType<DrawableOsuMenuItem>()
                                                 .Single(i => i.Item.Text.Value.ToString() == "Delete").TriggerClick());
            AddUntilStep("asks first", () => DialogOverlay.CurrentDialog is DeletionDialog);
            AddAssert("still in the library", () => library.All(), () => Has.Count.EqualTo(1));
            AddStep("confirm", () => DialogOverlay.CurrentDialog!.ChildrenOfType<PopupDialogDangerousButton>().Single().TriggerClick());
            AddUntilStep("thumbnail gone", () => grid.Thumbnails.Count(), () => Is.Zero);
            AddAssert("library empty", () => library.All(), () => Is.Empty);
            AddAssert("the draft keeps the placed copy", () => screen.Draft.Value.Images.Keys, () => Does.Contain("scorebar-bg"));
        }

        [Test]
        public void ImportMatchesFilesToLayers()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("import a cursor and a note", () =>
            {
                sources = new TemporaryNativeStorage($"workshop-library-{Guid.NewGuid():N}");
                grid.Import(new[] { image("cursor.png"), image("cursortrail@2x.png"), text("readme.txt") });
            });

            AddUntilStep("component added", () => library.All(), () => Has.Count.EqualTo(1));
            AddAssert("a cursor", () => library.All().Single().Type, () => Is.EqualTo(LibraryComponentType.Cursor));
            AddAssert("two layers", () => library.All().Single().Files.Keys, () => Is.EquivalentTo(new[] { "cursor", "cursortrail@2x" }));
            AddAssert("the note is listed as skipped", () => grid.SkippedText.Text.ToString(), () => Does.Contain("readme.txt"));
        }

        [Test]
        public void ArgonTakesOnlySoundSets()
        {
            loadWorkshop(SkinInfo.ARGON_SKIN);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddAssert("no type for the Argon cursor", () => grid.ShownTypes, () => Is.Empty);
            AddStep("show all", () => grid.ShowAll.Value = true);
            AddAssert("only sound sets for Argon", () => grid.ShownTypes, () => Is.EqualTo(new[] { LibraryComponentType.SoundSet }));
            AddAssert("category types", () => WorkshopLibraryPanel.TypesFor(WorkshopCategory.Circles),
                () => Is.EqualTo(new[] { LibraryComponentType.HitCircle, LibraryComponentType.ApproachCircle, LibraryComponentType.HitCircleNumbers }));
        }

        [Test]
        public void FilterShowsTheCategoryOrEverything()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select HUD", () => screen.SelectedCategory.Value = WorkshopCategory.Hud);
            AddStep("copy the health bar", () => grid.CopyToLibrary(LibraryComponentType.HealthBar));
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("copy the cursor", () => grid.CopyToLibrary(LibraryComponentType.Cursor));
            AddUntilStep("only the cursor in this category", () => grid.Thumbnails.Select(t => t.Component.Type), () => Is.EqualTo(new[] { LibraryComponentType.Cursor }));

            AddStep("show all", () => grid.ShowAll.Value = true);
            AddUntilStep("both, in category order", () => grid.Thumbnails.Select(t => t.Component.Type),
                () => Is.EqualTo(new[] { LibraryComponentType.Cursor, LibraryComponentType.HealthBar }));
        }

        [Test]
        public void F1AndEscapeToggleThePanel()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("closed, workshop still open", () => grid.State.Value == Visibility.Hidden && screen.IsCurrentScreen());
            AddStep("press F1", () => InputManager.Key(Key.F1));
            AddUntilStep("open", () => grid.State.Value, () => Is.EqualTo(Visibility.Visible));
            AddStep("press F1", () => InputManager.Key(Key.F1));
            AddUntilStep("closed", () => grid.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("settings no longer hold the library", () => screen.SettingsPanel.ChildrenOfType<WorkshopLibraryPanel>(), () => Is.Empty);
        }

        private void loadWorkshop(Guid skinId)
        {
            AddStep("set current skin", () => skins.CurrentSkinInfo.Value = skin(skinId));
            AddStep("open workshop", () => LoadScreen(screen = new SkinWorkshopScreen()));
            AddUntilStep("wait for workshop", () => screen.IsCurrentScreen() && screen.IsLoaded);
            AddStep("open the library", () => screen.LibraryPanel.Show());
        }

        private string image(string name)
        {
            string path = sources!.GetFullPath(name, true);
            using var picture = new Image<Rgba32>(16, 16);
            picture.SaveAsPng(path);
            return path;
        }

        private string text(string name)
        {
            string path = sources!.GetFullPath(name, true);
            File.WriteAllText(path, "notes");
            return path;
        }

        private static (string, string)[] snapshot(Live<SkinInfo> info) =>
            info.PerformRead(s => s.Files.Select(f => (f.Filename, f.File.Hash)).OrderBy(f => f.Filename, StringComparer.Ordinal).ToArray());
    }
}
