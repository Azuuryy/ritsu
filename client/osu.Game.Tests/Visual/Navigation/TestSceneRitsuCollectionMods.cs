// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Testing;
using osuTK.Input;
using osu.Game.Rulesets.UI;
using osu.Framework.Graphics.Sprites;
using osu.Game.Collections;
using osu.Game.Library;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Tests.Visual.Navigation
{
    public partial class TestSceneRitsuCollectionMods : OsuGameTestScene
    {
        private ManageCollectionsDialog manager = null!;
        private RitsuLibrary library = null!;
        private Guid source;
        private Guid target;

        [SetUpSteps]
        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddUntilStep("wait for collection manager", () => Game.Dependencies.Get<ManageCollectionsDialog>()?.IsLoaded == true);
            AddStep("create collections", () =>
            {
                manager = Game.Dependencies.Get<ManageCollectionsDialog>();
                library = Game.Dependencies.Get<RitsuLibrary>();
                source = Game.Realm.Write(realm => realm.Add(new BeatmapCollection("Mods source", new[] { "a", "b" })).ID);
                target = Game.Realm.Write(realm => realm.Add(new BeatmapCollection("Mods target")).ID);
                Game.Ruleset.Value = new OsuRuleset().RulesetInfo;
                Game.SelectedMods.Value = Array.Empty<Mod>();
            });
        }

        [Test]
        public void TestAddingStoresCurrentModsAndOpeningRestoresThem()
        {
            AddStep("select HD and DT", () => Game.SelectedMods.Value = new Mod[] { new OsuModHidden(), new OsuModDoubleTime() });
            AddStep("capture", () => Game.CaptureRitsuCollectionMods(source, new[] { "a" }));
            AddStep("select nothing", () => Game.SelectedMods.Value = Array.Empty<Mod>());
            AddStep("apply", () => Game.ApplyRitsuCollectionMods(source, "a"));
            AddAssert("HD and DT restored", () => acronyms(), () => Is.EquivalentTo(new[] { "HD", "DT" }));
            AddAssert("realm collection unchanged", () => hashes(source), () => Is.EqualTo(new[] { "a", "b" }));
        }

        [Test]
        public void TestNoModEntryClearsModsAndNoEntryKeepsThem()
        {
            AddStep("capture without selection", () => Game.CaptureRitsuCollectionMods(source, new[] { "a" }));
            AddAssert("nothing stored", () => library.GetCollectionMods(source, "a"), () => Is.Null);
            AddStep("add as NoMod", () => Game.CaptureRitsuCollectionMods(source, new[] { "b" }, true));

            AddStep("select HD", () => Game.SelectedMods.Value = new Mod[] { new OsuModHidden() });
            AddStep("apply map without entry", () => Game.ApplyRitsuCollectionMods(source, "a"));
            AddAssert("mods kept", () => acronyms(), () => Is.EqualTo(new[] { "HD" }));
            AddStep("apply NoMod map", () => Game.ApplyRitsuCollectionMods(source, "b"));
            AddAssert("mods cleared", () => acronyms(), () => Is.Empty);
        }

        [Test]
        public void TestUnavailableModKeepsCurrentMods()
        {
            AddStep("store an unknown mod", () => library.SaveCollectionMods(source, "a", "osu", "[{\"acronym\":\"ZZ\"}]"));
            AddStep("select HD", () => Game.SelectedMods.Value = new Mod[] { new OsuModHidden() });
            AddAssert("not applied", () => Game.ApplyRitsuCollectionMods(source, "a"), () => Is.False);
            AddAssert("mods kept", () => acronyms(), () => Is.EqualTo(new[] { "HD" }));
            AddAssert("entry kept", () => library.GetCollectionMods(source, "a").AsNonNull().Mods.Contains("ZZ"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestCopyAndMoveCarrySavedMods(bool move)
        {
            AddStep("save HR for the first map", () =>
            {
                Game.SelectedMods.Value = new Mod[] { new OsuModHardRock() };
                Game.CaptureRitsuCollectionMods(source, new[] { "a" });
                Game.SelectedMods.Value = new Mod[] { new OsuModHidden() };
            });
            AddStep("copy both maps", () => manager.CopyMembers(target, null, new[] { "a", "b" }, source, move));
            AddAssert("target has both", () => hashes(target), () => Is.EquivalentTo(new[] { "a", "b" }));
            AddAssert("saved mods carried", () => library.GetCollectionMods(target, "a").AsNonNull().Mods.Contains("HR"));
            AddAssert("map without entry stays without", () => library.GetCollectionMods(target, "b"), () => Is.Null);
        }

        [Test]
        public void TestHoveringASavedModShowsItsTooltip()
        {
            AddStep("save HD for the first map", () =>
            {
                Game.SelectedMods.Value = new Mod[] { new OsuModHidden() };
                Game.CaptureRitsuCollectionMods(source, new[] { "a" });
            });
            AddStep("open the manager", () => manager.Show());
            AddUntilStep("open the collection", () =>
            {
                if (manager.ChildrenOfType<ModIcon>().Any())
                    return true;

                var name = manager.ChildrenOfType<SpriteText>().FirstOrDefault(s => s.Text.ToString() == "Mods source");

                if (name != null)
                {
                    InputManager.MoveMouseTo(name);
                    InputManager.Click(MouseButton.Left);
                }

                return false;
            });
            AddWaitStep("let the list settle", 5);
            AddStep("point at the row", () => InputManager.MoveMouseTo(manager.ChildrenOfType<ModIcon>().First()));
            AddWaitStep("the row's actions appear", 5);
            AddStep("point at the mod", () => InputManager.MoveMouseTo(manager.ChildrenOfType<ModIcon>().First()));
            AddUntilStep("its tooltip shows", () => Game.ChildrenOfType<ModTooltip>().Any(tooltip => tooltip.IsPresent));
        }

        private string[] acronyms() => Game.SelectedMods.Value.Select(m => m.Acronym).ToArray();

        private string[] hashes(Guid id) => Game.Realm.Run(realm => realm.Find<BeatmapCollection>(id)!.BeatmapMD5Hashes.ToArray());
    }
}
