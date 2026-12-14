// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Input;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osu.Game.Graphics.UserInterface;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Tests.Visual.Gameplay;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneWorkshopComponentLibrary : OsuPlayerTestScene
    {
        [Cached(typeof(TextInputSource))]
        private readonly ManualTextInputSource textInput = new ManualTextInputSource();

        private WorkshopComponentLibrary library = null!;
        private SkinnableContainer source = null!;

        [SetUpSteps]
        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("open the component library", () =>
            {
                Clear();
                source = Player.ChildrenOfType<SkinnableContainer>()
                               .Single(c => c.Lookup.Lookup == GlobalSkinnableContainers.MainHUDComponents && c.Lookup.Ruleset != null);
                LoadComponentAsync(library = new WorkshopComponentLibrary(source), Add);
            });
            AddUntilStep("library loaded", () => library.IsLoaded);
            AddStep("show the Score tab", () => library.SelectedTab.Value = WorkshopInterfaceTab.Score);
            AddUntilStep("listed", () => library.Listed);
        }

        [Test]
        public void ListsHudComponents()
        {
            AddAssert("lists the Argon score counter", () => library.Tiles.Any(tile => tile.Entry is GenericEntry && tile.ComponentType == typeof(ArgonScoreCounter)));
        }

        [Test]
        public void ATabListsOnlyItsKind()
        {
            AddAssert("every generic tile is a score component", () => library.Tiles.Where(tile => tile.Entry is GenericEntry)
                                                                                  .All(tile => WorkshopInterfaceCatalogue.TabOf(tile.ComponentType) == WorkshopInterfaceTab.Score));
            AddStep("show the Other tab", () => library.SelectedTab.Value = WorkshopInterfaceTab.Other);
            AddUntilStep("listed again", () => library.Listed);
            AddAssert("no score counter there", () => library.Tiles.Any(tile => tile.ComponentType == typeof(ArgonScoreCounter)), () => Is.False);
        }

        [TestCase(1f)]
        [TestCase(0.45f)]
        public void AllTabsFitBeforeTheSearch(float width)
        {
            AddStep("set the library's width", () => library.Width = width);
            AddUntilStep("every tab ends before the search", () => library.TabButtons.All(tab => tab.ScreenSpaceDrawQuad.TopRight.X <= library.SearchBox.ScreenSpaceDrawQuad.TopLeft.X));
            AddAssert("eight tabs", () => library.TabButtons.Count, () => Is.EqualTo(8));
        }

        [Test]
        public void SearchFilters()
        {
            AddStep("focus the search field", () =>
            {
                InputManager.MoveMouseTo(library.ChildrenOfType<SearchTextBox>().Single());
                InputManager.Click(MouseButton.Left);
            });
            AddStep("type score", () => textInput.Text("score"));
            AddUntilStep("score entered", () => library.ChildrenOfType<SearchTextBox>().Single().Text == "score");
            AddAssert("the Argon score counter is shown", () => library.Tiles.Any(tile => tile.ComponentType == typeof(ArgonScoreCounter)));
            AddAssert("only tiles named for score are shown",
                () => library.Tiles.All(tile => tile.Entry.Name.Contains("score", StringComparison.OrdinalIgnoreCase)));
        }

        [Test]
        public void ClickRaisesPicked()
        {
            WorkshopInterfaceEntry? picked = null;
            WorkshopInterfaceEntry? expected = null;

            AddAssert("a tile is available to click", () => library.Tiles.Any());
            AddStep("click the first tile", () =>
            {
                var tile = library.Tiles.First();
                expected = tile.Entry;
                library.Picked += entry => picked = entry;
                InputManager.MoveMouseTo(tile);
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("picked the clicked entry", () => picked, () => Is.SameAs(expected));
        }
    }
}
