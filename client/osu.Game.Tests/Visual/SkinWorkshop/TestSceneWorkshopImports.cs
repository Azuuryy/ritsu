// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Graphics.Containers;
using osu.Game.Audio;
using osu.Game.Database;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Dialog;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Resources;
using osuTK.Input;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneWorkshopImports : ScreenTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        private SkinWorkshopScreen screen = null!;
        private TemporaryNativeStorage? sources;

        private Live<SkinInfo> skin(Guid id) => realm.Run(r => r.Find<SkinInfo>(id)!.ToLive(realm));

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("prepare sample and image import locations", () =>
            {
                sources = new TemporaryNativeStorage($"workshop-imports-{Guid.NewGuid():N}");
                skins.RetouchStore.Save(SkinInfo.CLASSIC_SKIN, new SkinRetouches());
                skins.RetouchStore.Save(SkinInfo.ARGON_SKIN, new SkinRetouches());
            });
        }

        public override void TearDownSteps()
        {
            AddStep("discard draft and close dialogs", () =>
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
        public void ImportTargetsEditedSkinAndOnlySavesDraftOnSave()
        {
            const string imageName = "HITCIRCLE.PnG";
            AddStep("generate a PNG with a mixed-case extension", () =>
            {
                using var image = new Image<Rgba32>(8, 8, new Rgba32(128, 64, 32, 255));
                using var output = sources!.CreateFileSafely(imageName);
                image.SaveAsPng(output);
            });

            AddStep("set current skin to Argon", () => skins.CurrentSkinInfo.Value = skin(SkinInfo.ARGON_SKIN));
            AddStep("open workshop", () => LoadScreen(screen = new SkinWorkshopScreen()));
            AddUntilStep("workshop loaded", () => screen.IsCurrentScreen() && screen.IsLoaded);
            AddStep("select Legacy skin", () => screen.EditedSkin.Value = skin(SkinInfo.CLASSIC_SKIN));
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            // A row scrolled out of the panel is masked away and does not animate: bring it into view, as the player would.
            AddStep("scroll to the hit circle row", () => screen.SettingsPanel.ChildrenOfType<OsuScrollContainer>().First().ScrollIntoView(row("hitcircle")));
            string? importedPath = null;
            AddStep("open the hit circle file picker", () => row("hitcircle").ImportButton.TriggerClick());
            OsuFileSelector? picker = null;
            AddUntilStep("file picker loaded", () => (picker = this.ChildrenOfType<OsuFileSelector>().FirstOrDefault())?.IsLoaded == true);
            AddStep("open the source folder", () => picker!.CurrentPath.Value = new DirectoryInfo(sources!.GetFullPath(string.Empty)));
            OsuSpriteText? listedFile = null;
            AddUntilStep("mixed-case PNG is listed", () =>
                (listedFile = picker!.ChildrenOfType<OsuSpriteText>().FirstOrDefault(text => text.Text.ToString() == imageName)) != null);
            AddStep("select the PNG in the file picker", () =>
            {
                InputManager.MoveMouseTo(listedFile!);
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("draft references unique image", () => screen.Draft.Value.Images.TryGetValue("hitcircle", out importedPath) ? importedPath : null,
                () => Does.Match(@"^images/hitcircle-[0-9a-f]{8}\.png$"));
            AddUntilStep("import turns the marker on", () => row("hitcircle").Marker.Alpha, () => Is.EqualTo(1));
            AddAssert("row displays imported filename", () => row("hitcircle").SourceText, () => Is.EqualTo(Path.GetFileName(importedPath)));
            AddAssert("edited folder has image", () => skins.RetouchStore.GetSkinStorage(SkinInfo.CLASSIC_SKIN).Exists(screen.Draft.Value.Images["hitcircle"]), () => Is.True);
            AddAssert("current skin folder is untouched", () => skins.RetouchStore.GetSkinStorage(SkinInfo.ARGON_SKIN).Exists(screen.Draft.Value.Images["hitcircle"]), () => Is.False);
            AddAssert("retouch JSON remains unchanged before save", () => skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).Images.ContainsKey("hitcircle"), () => Is.False);
            AddAssert("draft texture is decoded", () => screen.EditedSkin.Value.PerformRead(info =>
            {
                using var draftSkin = skins.GetSkin(info, screen.Draft.Value);
                return draftSkin.GetTexture("hitcircle", default, default)?.Width;
            }), () => Is.EqualTo(8));
            AddStep("save image retouch", () => screen.Save());
            AddAssert("save persists draft path", () => skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).Images["hitcircle"], () => Is.EqualTo(importedPath));
            AddStep("try importing a file that disappeared", () => row("hitcircle").ImportFromPath(sources!.GetFullPath("missing.png")));
            AddUntilStep("failed copy displays a row error", () => row("hitcircle").SourceText, () => Is.EqualTo("Could not import file"));
            AddAssert("failed copy keeps the draft entry", () => screen.Draft.Value.Images["hitcircle"], () => Is.EqualTo(importedPath));
            AddStep("clear image row", () => row("hitcircle").ClearButton.TriggerClick());
            AddAssert("clear removes only draft entry", () => screen.Draft.Value.Images.ContainsKey("hitcircle"), () => Is.False);
            AddUntilStep("clear turns the marker off", () => row("hitcircle").Marker.Alpha, () => Is.EqualTo(0));
            AddAssert("clear leaves saved entry intact", () => skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).Images["hitcircle"], () => Is.EqualTo(importedPath));
            AddAssert("clear keeps imported file", () => skins.RetouchStore.GetSkinStorage(SkinInfo.CLASSIC_SKIN).Exists(importedPath!), () => Is.True);
            AddStep("save after clear", () => screen.Save());
            AddAssert("save persists the removal", () => !skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).Images.ContainsKey("hitcircle"));
        }

        [Test]
        public void ArgonHidesImagesAndShowsSounds()
        {
            AddStep("set current skin to Argon", () => skins.CurrentSkinInfo.Value = skin(SkinInfo.ARGON_SKIN));
            AddStep("open workshop", () => LoadScreen(screen = new SkinWorkshopScreen()));
            AddUntilStep("workshop loaded", () => screen.IsCurrentScreen() && screen.IsLoaded);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddAssert("Argon has no image rows", () => screen.SettingsPanel.FileRows, () => Is.Empty);
            AddStep("select sounds", () => screen.SelectedCategory.Value = WorkshopCategory.Sounds);
            AddAssert("sounds visible for Argon", () => screen.CategoryList.VisibleCategories, () => Does.Contain(WorkshopCategory.Sounds));
            AddAssert("sound rows present", () => screen.SettingsPanel.FileRows.Select(r => r.SettingName), () => Does.Contain("soft-hitclap"));
            AddAssert("sounds apply to every style", () => Enum.GetValues<WorkshopSkinStyle>().All(style => WorkshopSettingsPanel.CreateFileRows(WorkshopCategory.Sounds, style, _ => { }).Any()), () => Is.True);
            AddStep("import soft hitclap", () =>
            {
                string path = sources!.GetFullPath("hitclap.WAV");
                using (var input = TestResources.OpenResource("Samples/hitsound-no-delay.wav"))
                using (var output = File.Create(path))
                    input.CopyTo(output);
                row("soft-hitclap").ImportFromPath(path);
            });
            AddUntilStep("sound import reaches the draft", () => screen.Draft.Value.Samples.ContainsKey("soft-hitclap"));
            // Ritsu: sounds are cells of one grid, like the editor's sample settings; a set cell is marked and can be cleared.
            AddAssert("every sound is a cell of the grid", () => screen.SettingsPanel.ChildrenOfType<WorkshopSoundGrid>().Single().ChildrenOfType<WorkshopFileRow>().Count(),
                () => Is.EqualTo(WorkshopFileTargets.For(WorkshopCategory.Sounds, WorkshopSkinStyle.Argon).Count()));
            // Ritsu: a cell's button stays inside its cell (a button built at 40 px kept that height as a relative size and covered the titles).
            AddAssert("cell buttons fit their cells", () => screen.SettingsPanel.ChildrenOfType<WorkshopSoundGrid>().Single().ChildrenOfType<WorkshopFileRow>()
                .All(cell => cell.ImportButton.DrawHeight == cell.DrawHeight && cell.ImportButton.DrawWidth == cell.DrawWidth));
            AddUntilStep("imported cell marked", () => row("soft-hitclap").Marker.Alpha, () => Is.EqualTo(1));
            AddAssert("other cells unmarked", () => row("soft-hitnormal").Marker.Alpha, () => Is.EqualTo(0));
            AddAssert("sound import leaves the store unchanged", () => !skins.RetouchStore.Load(screen.EditedSkin.Value.ID).Samples.ContainsKey("soft-hitclap"));
            AddAssert("draft resolves the imported sample", () => screen.EditedSkin.Value.PerformRead(info =>
            {
                using var draftSkin = skins.GetSkin(info, screen.Draft.Value);
                return draftSkin.GetSample(new HitSampleInfo(HitSampleInfo.HIT_CLAP, HitSampleInfo.BANK_SOFT))?.Name;
            }), () => Is.EqualTo(screen.Draft.Value.Samples["soft-hitclap"]));
        }

        [TestCase("cursortrail@2x.png", WorkshopSkinStyle.Legacy, "cursortrail")]
        [TestCase("HitCircleOverlay.JPG", WorkshopSkinStyle.Legacy, "hitcircleoverlay")]
        [TestCase("soft-hitclap.wav", WorkshopSkinStyle.Legacy, "soft-hitclap")]
        [TestCase("combobreak.ogg", WorkshopSkinStyle.Argon, "combobreak")]
        [TestCase("cursortrail.wav", WorkshopSkinStyle.Legacy, null)]
        [TestCase("hitcircle.png", WorkshopSkinStyle.Argon, null)]
        [TestCase("my-cursor.png", WorkshopSkinStyle.Legacy, null)]
        public void FileNamesMatchTheirElement(string fileName, WorkshopSkinStyle style, string? expectedKey)
            => Assert.That(WorkshopFileTargets.Match(fileName, style)?.Key, Is.EqualTo(expectedKey));

        [Test]
        public void TargetsMatchTheRowsShownPerCategory()
        {
            foreach (var style in Enum.GetValues<WorkshopSkinStyle>())
            {
                Assert.That(WorkshopFileTargets.All(style).Select(t => t.Key),
                    Is.EquivalentTo(Enum.GetValues<WorkshopCategory>().SelectMany(c => WorkshopSettingsPanel.CreateFileRows(c, style, _ => { })).Select(r => r.SettingName)));
            }
        }

        [Test]
        public void DroppedFilesOpenResolutionAndImportIntoDraft()
        {
            string trail = null!, unknown = null!, sound = null!;

            AddStep("create files to drop", () =>
            {
                trail = writeImage("cursortrail@2x.png");
                unknown = writeImage("my-picture.png");
                sound = sources!.GetFullPath("soft-hitclap.wav");
                using (var input = TestResources.OpenResource("Samples/hitsound-no-delay.wav"))
                using (var output = File.Create(sound))
                    input.CopyTo(output);
            });

            AddStep("set current skin to classic", () => skins.CurrentSkinInfo.Value = skin(SkinInfo.CLASSIC_SKIN));
            AddStep("open workshop", () => LoadScreen(screen = new SkinWorkshopScreen()));
            AddUntilStep("workshop loaded", () => screen.IsCurrentScreen() && screen.IsLoaded);

            AddAssert("other files keep the game's import", () => !screen.HandleDroppedFile(sources!.GetFullPath("skin.osk")) && !screen.HandleDroppedFile(sources!.GetFullPath("notes.txt")));
            AddStep("drop three files", () =>
            {
                screen.HandleDroppedFile(trail);
                screen.HandleDroppedFile(unknown);
                screen.HandleDroppedFile(sound);
            });

            AddUntilStep("one dialog for the drop", () => screen.DropDialog.State.Value == Visibility.Visible);
            AddAssert("three rows", () => screen.DropDialog.Rows.Count(), () => Is.EqualTo(3));
            AddAssert("trail guessed from its name", () => dropRow(trail).Target.Value.Key, () => Is.EqualTo("cursortrail"));
            AddAssert("sound guessed from its name", () => dropRow(sound).Target.Value.Key, () => Is.EqualTo("soft-hitclap"));
            AddAssert("unknown name skipped", () => dropRow(unknown).Target.Value, () => Is.EqualTo(WorkshopDropDialog.SKIP));
            AddAssert("unknown image offered image targets only", () => dropRow(unknown).ChildrenOfType<OsuDropdown<WorkshopFileTarget>>().Single().Items
                                                                                         .Where(t => t != WorkshopDropDialog.SKIP).All(t => t.Image));
            AddStep("send the unknown image to the cursor", () => dropRow(unknown).Target.Value = WorkshopFileTargets.Match("cursor.png", WorkshopSkinStyle.Legacy)!);
            AddAssert("draft untouched before confirming", () => screen.Draft.Value.Images.Count + screen.Draft.Value.Samples.Count, () => Is.Zero);

            AddStep("confirm", () => screen.DropDialog.Confirm());
            AddUntilStep("dialog closed", () => screen.DropDialog.State.Value == Visibility.Hidden);
            AddUntilStep("all three in the draft", () => screen.Draft.Value.Images.ContainsKey("cursortrail")
                                                         && screen.Draft.Value.Images.ContainsKey("cursor")
                                                         && screen.Draft.Value.Samples.ContainsKey("soft-hitclap"));
            AddAssert("store unchanged until saved", () => skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).IsEmpty);
        }

        [Test]
        public void DroppedImagesAreLeftToTheGameOnArgon()
        {
            AddStep("set current skin to Argon", () => skins.CurrentSkinInfo.Value = skin(SkinInfo.ARGON_SKIN));
            AddStep("open workshop", () => LoadScreen(screen = new SkinWorkshopScreen()));
            AddUntilStep("workshop loaded", () => screen.IsCurrentScreen() && screen.IsLoaded);
            AddAssert("image not taken", () => !screen.HandleDroppedFile(sources!.GetFullPath("cursor.png")));
            AddAssert("sound taken", () => screen.HandleDroppedFile(sources!.GetFullPath("combobreak.wav")));
            AddUntilStep("dialog shown", () => screen.DropDialog.State.Value == Visibility.Visible);
            AddStep("escape closes it", () => InputManager.Key(Key.Escape));
            AddUntilStep("dialog closed", () => screen.DropDialog.State.Value == Visibility.Hidden);
            AddAssert("workshop still open", () => screen.IsCurrentScreen());
        }

        private WorkshopDropDialog.FileRow dropRow(string path) => screen.DropDialog.Rows.Single(r => r.Path == path);

        private string writeImage(string name)
        {
            using var image = new Image<Rgba32>(8, 8, new Rgba32(128, 64, 32, 255));
            using var output = sources!.CreateFileSafely(name);
            image.SaveAsPng(output);
            return sources.GetFullPath(name);
        }

        private WorkshopFileRow row(string key) => screen.SettingsPanel.FileRows.Single(r => r.SettingName == key);
    }
}
