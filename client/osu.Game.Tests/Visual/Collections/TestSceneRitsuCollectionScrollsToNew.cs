// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Library;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Collections
{
    public partial class TestSceneRitsuCollectionScrollsToNew : OsuManualInputManagerTestScene
    {
        private const int collection_count = 60;

        protected override Container<Drawable> Content { get; } = new Container { RelativeSizeAxes = Axes.Both };

        [Cached]
        private OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Aquamarine);

        private DialogOverlay dialogOverlay = null!;
        private ManageCollectionsDialog dialog = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            Dependencies.Cache(new RitsuLibrary(LocalStorage));
            Dependencies.Cache(Realm);

            base.Content.AddRange(new Drawable[]
            {
                Content,
                dialogOverlay = new DialogOverlay(),
            });

            Dependencies.CacheAs<IDialogOverlay>(dialogOverlay);
        }

        [SetUp]
        public void SetUp() => Schedule(() =>
        {
            Realm.Write(r => r.RemoveAll<BeatmapCollection>());
            Realm.Write(r =>
            {
                for (int i = 1; i <= collection_count; i++)
                    r.Add(new BeatmapCollection($"Collection {i:D2}"));
            });

            Child = dialog = new ManageCollectionsDialog();
        });

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("show dialog", () => dialog.Show());
            AddUntilStep("every collection is listed", () => browser.Tree.Rows.Count() == collection_count);
            AddStep("scroll to the top", () => scroll.ScrollToStart(false));
        }

        [Test]
        public void AddedCollectionIsScrolledIntoView()
        {
            addCollection("Collection 40b");

            AddUntilStep("new collection is listed", () => rowOf("Collection 40b") != null);
            AddUntilStep("new collection is visible", () => isVisible("Collection 40b"));
            AddUntilStep("new collection is centred", () => isCentred("Collection 40b"));
        }

        [Test]
        public void AddedCollectionNearTopStaysAtTop()
        {
            addCollection("Aardvark");

            AddUntilStep("new collection is listed", () => rowOf("Aardvark") != null);
            AddUntilStep("new collection is visible", () => isVisible("Aardvark"));
            AddAssert("list does not scroll above the top", () => scroll.Target == 0);
        }

        [Test]
        public void AddedCollectionNearBottomClampsAtEnd()
        {
            addCollection("Zebra");

            AddUntilStep("new collection is listed", () => rowOf("Zebra") != null);
            AddUntilStep("new collection is visible", () => isVisible("Zebra"));
            AddUntilStep("list is scrolled to the end", () => scroll.IsScrolledToEnd());
            AddAssert("list does not scroll past the end", () => scroll.Target <= scroll.ScrollableExtent + 0.5);
        }

        private RitsuCollectionBrowser browser => dialog.ChildrenOfType<RitsuCollectionBrowser>().Single();

        private OsuScrollContainer scroll => browser.TreeScroll;

        private void addCollection(string name)
        {
            AddStep($"add {name}", () =>
            {
                InputManager.MoveMouseTo(browser.NewCollectionBox);
                InputManager.Click(MouseButton.Left);
                browser.NewCollectionBox.Text = name;
                InputManager.Key(Key.Enter);
            });
        }

        private RitsuFolderTree.Row? rowOf(string name)
        {
            Guid? id = Realm.Run(r => r.All<BeatmapCollection>().AsEnumerable().Where(c => c.Name == name).Select(c => (Guid?)c.ID).FirstOrDefault());
            return browser.Tree.Rows.SingleOrDefault(r => r.Node.FolderId == null && r.Node.CollectionId == id);
        }

        private bool isVisible(string name)
        {
            var row = rowOf(name);
            if (row == null)
                return false;

            var quad = row.ScreenSpaceDrawQuad;
            var view = scroll.ScreenSpaceDrawQuad;
            return quad.TopLeft.Y >= view.TopLeft.Y - 1 && quad.BottomLeft.Y <= view.BottomLeft.Y + 1;
        }

        private bool isCentred(string name)
        {
            var row = rowOf(name);
            if (row == null)
                return false;

            double rowCentre = scroll.GetChildPosInContent(row, row.DrawSize / 2);
            double viewCentre = scroll.Current + scroll.DisplayableContent / 2;
            return Math.Abs(rowCentre - viewCentre) <= scroll.DisplayableContent * 0.1;
        }
    }
}
