// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.Graphics.UserInterface;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osuTK;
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
        private Storage storage { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        private SkinWorkshopScreen screen = null!;
        private Live<SkinInfo> alpha = null!;
        private Live<SkinInfo> beta = null!;

        // Skins imported by earlier tests stay installed: each test's skins get their own names.
        private string run = string.Empty;

        private WorkshopLibrary library => screen.Library;

        private Live<SkinInfo> skin(Guid id) => realm.Run(r => r.Find<SkinInfo>(id)!.ToLive(realm));

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("import two legacy skins", () =>
            {
                run = Guid.NewGuid().ToString("N")[..6];
                alpha = import($"Library Alpha {run}", "hitcircle@2x.png", "approachcircle.png", "cursor.png");
                beta = import($"Library Beta {run}", new Rgba32(80, 160, 220, 255), "hitcircle.png");
                foreach (var id in new[] { alpha.ID, beta.ID, SkinInfo.CLASSIC_SKIN })
                    skins.RetouchStore.Save(id, new SkinRetouches());
            });
        }

        public override void TearDownSteps()
        {
            AddStep("drop unsaved changes", () =>
            {
                if (screen?.IsCurrentScreen() == true)
                    screen.Draft.Value = skins.RetouchStore.Load(screen.EditedSkin.Value.ID);
            });

            base.TearDownSteps();
        }

        [Test]
        public void LibraryIsTheDefaultCentreView()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddAssert("library shown", () => library.Alpha, () => Is.EqualTo(1));
            AddAssert("gameplay preview hidden", () => screen.PreviewArea.Alpha, () => Is.Zero);
        }

        // Ritsu: the space left over beside the columns is shared by both sides, not all on the right.
        [Test]
        public void GridIsCentred()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddUntilStep("tiles shown", () => library.Tiles.Any());
            AddStep("narrow the window", () => library.Width = 0.83f);
            AddUntilStep("grid as wide as its columns, centred", () =>
            {
                var grid = library.Grid;
                float available = grid.Parent!.DrawWidth;
                int columns = (int)((available + 10) / (WorkshopSkinTile.WIDTH + 10));
                float expected = columns * (WorkshopSkinTile.WIDTH + 10) - 10;
                float left = grid.ToSpaceOfOtherDrawable(Vector2.Zero, grid.Parent).X;
                return Math.Abs(grid.DrawWidth - expected) < 0.5f && Math.Abs(left - (available - grid.DrawWidth) / 2) < 0.5f;
            });
        }

        // Ritsu: cursors are framed small (64 px in a 96 px tile) so they are not enlarged past their pixels; other elements fill the tile.
        [Test]
        public void CursorsAreFramedSmall()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddUntilStep("classic cursor drawn", () => library.Tiles.FirstOrDefault() is WorkshopSkinTile tile && tile.Loaded && tile.HasPicture);
            AddAssert("within 64 px", () => pictureSize(library.Tiles.First()), () => Is.LessThanOrEqualTo(LibraryPictureFrame.CURSOR_SIZE + 0.5f));
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("classic circle drawn", () => library.Tiles.FirstOrDefault() is WorkshopSkinTile tile && tile.Loaded && tile.HasPicture
                                                                                         && library.SelectedType.Value == LibraryComponentType.HitCircle);
            AddAssert("fills the tile", () => pictureSize(library.Tiles.First()), () => Is.EqualTo(WorkshopSkinTile.PICTURE_SIZE).Within(0.5f));
        }

        // The larger side of the frame holding a tile's layers.
        private static float pictureSize(WorkshopSkinTile tile)
        {
            // The tile's background is a Box, also a Sprite.
            var frame = tile.ChildrenOfType<osu.Framework.Graphics.Sprites.Sprite>().First(s => s is not osu.Framework.Graphics.Shapes.Box).Parent!;
            return Math.Max(frame.DrawWidth, frame.DrawHeight);
        }

        [Test]
        public void TabsFollowTheCategory()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("circle tabs", () => library.TabTitles, () => Is.EqualTo(new[] { "Hit circle", "Approach circle", "Numbers" }));
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddUntilStep("cursor and trail tabs", () => library.TabTitles, () => Is.EqualTo(new[] { "Cursor", "Cursor trail" }));
            AddUntilStep("cursor selected", () => library.SelectedType.Value, () => Is.EqualTo(LibraryComponentType.Cursor));
        }

        [Test]
        public void LastTabIsRememberedPerCategory()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddStep("pick numbers", () => library.SelectedType.Value = LibraryComponentType.HitCircleNumbers);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("back to circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("numbers again", () => library.SelectedType.Value, () => Is.EqualTo(LibraryComponentType.HitCircleNumbers));
        }

        [Test]
        public void ClickPlacesTheSourceSkinsElement()
        {
            (string, string)[] alphaFiles = null!;

            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("classic first, then alpha before beta", () =>
            {
                var ids = library.Tiles.Select(t => t.Entry.Skin.ID).ToList();
                return ids.FirstOrDefault() == SkinInfo.CLASSIC_SKIN && ids.Contains(alpha.ID) && ids.IndexOf(alpha.ID) < ids.IndexOf(beta.ID);
            });
            AddUntilStep("alpha's tile loaded", () => tileOf(alpha)?.Loaded == true);
            AddStep("record alpha's files", () => alphaFiles = snapshot(alpha));

            AddStep("click alpha's tile", () =>
            {
                InputManager.MoveMouseTo(tileOf(alpha)!);
                InputManager.Click(MouseButton.Left);
            });

            AddUntilStep("hit circle placed on the draft", () => screen.Draft.Value.Images.Keys, () => Does.Contain("hitcircle"));
            AddAssert("high resolution kept", () => screen.Draft.Value.Images["hitcircle"], () => Does.EndWith("@2x.png"));
            AddAssert("alpha has no overlay: classic keeps its own", () => screen.Draft.Value.Images.Keys, () => Does.Not.Contain("hitcircleoverlay"));
            AddAssert("copied into classic's retouches",
                () => skins.RetouchStore.GetSkinStorage(SkinInfo.CLASSIC_SKIN).Exists(screen.Draft.Value.Images["hitcircle"]));
            AddAssert("alpha's files unchanged", () => snapshot(alpha), () => Is.EqualTo(alphaFiles));
        }

        [Test]
        public void EditedSkinIsMarkedAndCanBeItsOwnSource()
        {
            loadWorkshop(() => alpha.ID);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("alpha marked", () => tileOf(alpha)?.IsEditedSkin == true && library.Tiles.Count(t => t.IsEditedSkin) == 1);
            AddUntilStep("alpha's tile loaded", () => tileOf(alpha)?.Loaded == true);
            AddStep("click alpha's own tile", () => tileOf(alpha)!.TriggerClick());
            AddUntilStep("its hit circle placed on its draft", () => screen.Draft.Value.Images.Keys, () => Does.Contain("hitcircle"));
        }

        [Test]
        public void CurrentAndSavedElementsAreMarked()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("tiles loaded", () => tileOf(alpha)?.Loaded == true && tileOf(beta)?.Loaded == true
                                               && library.Tiles.SingleOrDefault(t => t.IsEditedSkin)?.Loaded == true);
            AddUntilStep("the skin's own element is current", () => library.Tiles.Single(t => t.IsEditedSkin).Mark, () => Is.EqualTo(WorkshopTileMark.Current));
            AddAssert("alpha is not marked", () => tileOf(alpha)!.Mark, () => Is.EqualTo(WorkshopTileMark.None));

            AddStep("place alpha's", () => tileOf(alpha)!.TriggerClick());
            AddUntilStep("alpha's is current", () => tileOf(alpha)!.Mark, () => Is.EqualTo(WorkshopTileMark.Current));
            AddUntilStep("the saved one is marked as saved", () => library.Tiles.Single(t => t.IsEditedSkin).Mark, () => Is.EqualTo(WorkshopTileMark.Saved));
            AddAssert("beta is not marked", () => tileOf(beta)!.Mark, () => Is.EqualTo(WorkshopTileMark.None));

            AddStep("place the skin's own again", () => library.Tiles.Single(t => t.IsEditedSkin).TriggerClick());
            AddUntilStep("it is current again", () => library.Tiles.Single(t => t.IsEditedSkin).Mark, () => Is.EqualTo(WorkshopTileMark.Current));
            AddUntilStep("alpha is no longer marked", () => tileOf(alpha)!.Mark, () => Is.EqualTo(WorkshopTileMark.None));
        }

        [Test]
        public void SearchFiltersByName()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("alpha and beta listed", () => tileOf(alpha) != null && tileOf(beta) != null);
            AddStep("search this run's beta, in capitals", () => library.Search.Value = $"BETA {run.ToUpperInvariant()}");
            AddUntilStep("only beta", () => library.Tiles.Select(t => t.Entry.Skin.ID), () => Is.EqualTo(new[] { beta.ID }));
            AddStep("clear the search", () => library.Search.Value = string.Empty);
            AddUntilStep("classic and alpha back", () => tileOf(alpha) != null && library.Tiles.First().Entry.IsDefault);
        }

        [Test]
        public void ArgonShowsTheExplanationForImages()
        {
            loadWorkshop(SkinInfo.ARGON_SKIN);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("explanation shown", () => library.ExplanationShown);
            AddAssert("no tiles", () => library.Tiles, () => Is.Empty);
            AddStep("select sounds", () => screen.SelectedCategory.Value = WorkshopCategory.Sounds);
            AddUntilStep("explanation hidden", () => !library.ExplanationShown);
            AddUntilStep("classic offered for sounds", () => library.Tiles.Select(t => t.Entry.Skin.ID), () => Does.Contain(SkinInfo.CLASSIC_SKIN));
        }

        [Test]
        public void MissingLayersKeepTheTargetsOwn()
        {
            loadWorkshop(() => beta.ID);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            // Skins from earlier tests stay installed: the search keeps this run's alpha on screen, where tiles load.
            AddStep("search this run's alpha", () => library.Search.Value = $"Alpha {run}");
            AddUntilStep("alpha's tile loaded", () => tileOf(alpha)?.Loaded == true);
            AddStep("place alpha's cursor", () => tileOf(alpha)!.TriggerClick());
            AddUntilStep("cursor placed", () => screen.Draft.Value.Images.Keys, () => Does.Contain("cursor"));
            AddAssert("middle and trail left to beta", () => screen.Draft.Value.Images.Keys, () => Has.None.EqualTo("cursormiddle").And.None.EqualTo("cursortrail"));
        }

        [Test]
        public void UnreadableSkinShowsAnEmptyTile()
        {
            AddStep("remove beta's hit circle from the file store", () =>
            {
                // Only the test's own file store is touched: the realm still lists the file.
                string path = beta.PerformRead(s => s.Files.Single(f => f.Filename == "hitcircle.png").File.GetStoragePath());
                storage.GetStorageForDirectory("files").Delete(path);
            });

            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddStep("search this run's beta", () => library.Search.Value = $"Beta {run}");
            AddUntilStep("beta's tile loaded", () => tileOf(beta)?.Loaded == true);
            // Only the skin's own files are drawn: nothing is filled in from the classic skin, and nothing throws.
            AddAssert("the tile is empty", () => tileOf(beta)!.HasPicture, () => Is.False);
        }

        [Test]
        public void ClosingWhileTilesLoadDoesNotThrow()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("switch tab and exit at once", () =>
            {
                screen.SelectedCategory.Value = WorkshopCategory.Circles;
                library.SelectedType.Value = LibraryComponentType.ApproachCircle;
                screen.Exit();
            });
            AddUntilStep("workshop closed", () => !screen.IsCurrentScreen());
            AddWaitStep("let background reads finish", 10);
        }

        [Test]
        public void TabSwitchesTheCentreView()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddAssert("the Library module is lit", () => screen.LibraryButton.OverlayState.Value, () => Is.EqualTo(osu.Framework.Graphics.Containers.Visibility.Visible));
            AddStep("press Tab", () => InputManager.Key(Key.Tab));
            AddUntilStep("gameplay shown", () => screen.PreviewArea.Alpha == 1 && library.Alpha == 0);
            AddAssert("the Library module is off", () => screen.LibraryButton.OverlayState.Value, () => Is.EqualTo(osu.Framework.Graphics.Containers.Visibility.Hidden));
            AddStep("press Tab", () => InputManager.Key(Key.Tab));
            AddUntilStep("library shown", () => library.Alpha == 1 && screen.PreviewArea.Alpha == 0);
            AddAssert("the Library module is lit again", () => screen.LibraryButton.OverlayState.Value, () => Is.EqualTo(osu.Framework.Graphics.Containers.Visibility.Visible));
        }

        [Test]
        public void TabWorksFromTheSearchField()
        {
            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("focus the search field", () =>
            {
                InputManager.MoveMouseTo(library.ChildrenOfType<SearchTextBox>().Single());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("search focused", () => library.ChildrenOfType<SearchTextBox>().Single().HasFocus);
            AddStep("press Tab", () => InputManager.Key(Key.Tab));
            AddUntilStep("gameplay shown", () => screen.ShowingGameplay.Value);
        }

        [Test]
        public void SoundTileOffersPlay()
        {
            Live<SkinInfo> sounds = null!;
            Live<SkinInfo> clapOnly = null!;

            AddStep("import sound skins", () =>
            {
                // The files are not real audio: playing them must still not throw.
                sounds = import($"Library Sounds {run}", "normal-hitnormal.ogg");
                clapOnly = import($"Library Clap {run}", "drum-hitclap.wav");
            });

            loadWorkshop(SkinInfo.CLASSIC_SKIN);
            AddStep("select sounds", () => screen.SelectedCategory.Value = WorkshopCategory.Sounds);
            AddUntilStep("sound tiles loaded", () => tileOf(sounds)?.Loaded == true && tileOf(clapOnly)?.Loaded == true);
            AddAssert("menu offers place and play", () => tileOf(sounds)!.ContextMenuItems.Select(i => i.Text.Value.ToString()),
                () => Is.EqualTo(new[] { "Place", "Play" }));
            AddStep("play an unreadable sample", () => tileOf(sounds)!.PlayPreview());
            AddStep("play a set without its own hit normal", () => tileOf(clapOnly)!.PlayPreview());
            AddStep("play classic", () => library.Tiles.First().PlayPreview());
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("alpha's tile loaded", () => tileOf(alpha)?.Loaded == true);
            AddAssert("image tiles only offer place", () => tileOf(alpha)!.ContextMenuItems.Select(i => i.Text.Value.ToString()),
                () => Is.EqualTo(new[] { "Place" }));
        }

        private WorkshopSkinTile? tileOf(Live<SkinInfo> source) => library.Tiles.SingleOrDefault(t => t.Entry.Skin.ID == source.ID);

        private void loadWorkshop(Guid skinId) => loadWorkshop(() => skinId);

        private void loadWorkshop(Func<Guid> skinId)
        {
            AddStep("set current skin", () => skins.CurrentSkinInfo.Value = skin(skinId()));
            AddStep("open workshop", () => LoadScreen(screen = new SkinWorkshopScreen()));
            AddUntilStep("wait for workshop", () => screen.IsCurrentScreen() && screen.IsLoaded);
        }

        private Live<SkinInfo> import(string name, params string[] images) => import(name, new Rgba32(200, 80, 120, 255), images);

        private Live<SkinInfo> import(string name, Rgba32 colour, params string[] images)
        {
            var stream = new MemoryStream();

            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                using (var ini = new StreamWriter(zip.CreateEntry("skin.ini").Open()))
                    ini.Write($"[General]\nName: {name}\nAuthor: Ritsu tests\n");

                foreach (string file in images)
                {
                    using var entry = zip.CreateEntry(file).Open();
                    using var picture = new Image<Rgba32>(16, 16, colour);
                    picture.SaveAsPng(entry);
                }
            }

            stream.Seek(0, SeekOrigin.Begin);
            return skins.Import(new ImportTask(stream, $"{name}-{Guid.NewGuid():N}.osk")).GetResultSafely()!;
        }

        private static (string, string)[] snapshot(Live<SkinInfo> info) =>
            info.PerformRead(s => s.Files.Select(f => (f.Filename, f.File.Hash)).OrderBy(f => f.Filename, StringComparer.Ordinal).ToArray());
    }
}
