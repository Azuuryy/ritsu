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
        }

        [Test]
        public void ListsHudComponents()
        {
            AddAssert("lists the Argon score counter", () => library.Tiles.Any(tile => tile.ComponentType == typeof(ArgonScoreCounter)));
        }

        [Test]
        public void ToriiExclusiveFirst()
        {
            Type[] exclusive() => SerialisedDrawableInfo.GetAllToriiSkinComponents(source.Lookup.Ruleset);
            Type[] listed() => library.Tiles.Select(tile => tile.ComponentType).ToArray();

            AddAssert("the ruleset has Torii components", () => exclusive(), () => Is.Not.Empty);
            AddAssert("Torii components form the first group", () => listed().Take(exclusive().Length), () => Is.EqualTo(exclusive()));
            AddAssert("Torii components do not recur", () => listed().Skip(exclusive().Length).Intersect(exclusive()), () => Is.Empty);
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
            AddAssert("only score components are shown",
                () => library.Tiles.All(tile => tile.ComponentType.Name.Contains("score", StringComparison.OrdinalIgnoreCase)));
        }

        [Test]
        public void ClickRaisesPicked()
        {
            Type? picked = null;
            Type? expected = null;

            AddAssert("a tile is available to click", () => library.Tiles.Any());
            AddStep("click the first tile", () =>
            {
                var tile = library.Tiles.First();
                expected = tile.ComponentType;
                library.Picked += type => picked = type;
                InputManager.MoveMouseTo(tile);
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("picked the clicked component type", () => picked == expected);
        }
    }
}
