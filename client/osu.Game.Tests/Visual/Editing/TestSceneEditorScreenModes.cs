// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Testing;
using osu.Framework.Utils;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Edit;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Edit;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Screens.Edit;
using osuTK;

namespace osu.Game.Tests.Visual.Editing
{
    public partial class TestSceneEditorScreenModes : EditorTestScene
    {
        protected override Ruleset CreateEditorRuleset() => new OsuRuleset();

        [Test]
        public void TestModPreviewUsesUnsavedMapAndKeepsEditorObjects()
        {
            int originalCount = 0;
            double originalSize = 0;
            AddStep("add an unsaved note and enable Hard Rock and Double Time", () =>
            {
                originalSize = EditorBeatmap.Difficulty.CircleSize;
                EditorBeatmap.Add(new HitCircle { StartTime = 1500 });
                originalCount = EditorBeatmap.HitObjects.Count;
                Editor.Mods.Value = new Mod[] { new OsuModHardRock(), new OsuModDoubleTime() };
                Editor.PreviewMods.Value = true;
            });
            AddUntilStep("modded preview shows the current objects",
                () => Editor.ChildrenOfType<DrawableOsuRuleset>().Any(r => r.Mods.OfType<OsuModHardRock>().Any()
                    && r.Beatmap.HitObjects.Count == originalCount && r.Beatmap.Difficulty.CircleSize > originalSize));
            AddAssert("editable difficulty is unchanged", () => EditorBeatmap.Difficulty.CircleSize, () => Is.EqualTo(originalSize));
            AddAssert("track follows Double Time", () => Beatmap.Value.Track.AggregateTempo.Value, () => Is.EqualTo(1.5));
            AddStep("set Double Time to 1.25x", () => Editor.Mods.Value.OfType<OsuModDoubleTime>().Single().SpeedChange.Value = 1.25);
            AddUntilStep("track follows the updated speed", () => Beatmap.Value.Track.AggregateTempo.Value == 1.25);
            AddStep("disable preview", () => Editor.PreviewMods.Value = false);
            AddUntilStep("only the editable composer remains", () => !Editor.ChildrenOfType<DrawableOsuRuleset>().Any(r => r.Mods.OfType<OsuModHardRock>().Any()));
            AddAssert("track returns to normal speed", () => Beatmap.Value.Track.AggregateTempo.Value, () => Is.EqualTo(1));
        }

        [Test]
        public void TestPreviewInterfaceRevealsTogether()
        {
            EditorPreviewPanel timeline() => Editor.ChildrenOfType<EditorPreviewPanel>().Single(panel => panel.Name == "Timeline" && panel.CollapseEnabled);
            EditorPreviewPanel playback() => Editor.ChildrenOfType<EditorPreviewPanel>().Single(panel => panel.Name == "Playback controls");
            EditorPreviewPanel topBar() => Editor.ChildrenOfType<EditorPreviewPanel>().Single(panel => panel.Name == "Top bar");
            bool allShown() => timeline().Child.IsPresent && playback().Child.IsPresent && topBar().Child.IsPresent;
            bool allHidden() => !timeline().Child.IsPresent && !playback().Child.IsPresent && !topBar().Child.IsPresent;

            AddStep("move over the playfield and enable preview", () =>
            {
                InputManager.MoveMouseTo(Editor.ScreenSpaceDrawQuad.Centre);
                Editor.PreviewMods.Value = true;
            });
            AddUntilStep("whole interface hidden", () => Editor.ChildrenOfType<EditorPreviewPanel>().Any(panel => panel.Name == "Timeline" && panel.CollapseEnabled) && allHidden());
            AddUntilStep("composer and its sidebars give way to the gameplay view", () => !Editor.ChildrenOfType<HitObjectComposer>().Single().IsPresent);

            AddStep("enter the timeline area", () => InputManager.MoveMouseTo(timeline().ToScreenSpace(new Vector2(40, 5))));
            AddUntilStep("whole interface revealed", allShown);
            AddAssert("timeline below the top bar", () => timeline().ScreenSpaceDrawQuad.TopLeft.Y >= topBar().ScreenSpaceDrawQuad.BottomLeft.Y - 1);

            AddStep("back over the playfield", () => InputManager.MoveMouseTo(Editor.ScreenSpaceDrawQuad.Centre));
            AddUntilStep("whole interface hidden again", allHidden);

            AddStep("enter the playback area", () => InputManager.MoveMouseTo(playback().ToScreenSpace(new Vector2(40, 45))));
            AddUntilStep("whole interface revealed from the bottom", allShown);

            AddStep("back over the playfield", () => InputManager.MoveMouseTo(Editor.ScreenSpaceDrawQuad.Centre));
            AddUntilStep("hidden", allHidden);
            AddStep("enter the top bar area", () => InputManager.MoveMouseTo(topBar().ToScreenSpace(new Vector2(40, 10))));
            AddUntilStep("whole interface revealed from the top", allShown);


            AddStep("disable preview", () => Editor.PreviewMods.Value = false);
            AddStep("move over the playfield", () => InputManager.MoveMouseTo(Editor.ScreenSpaceDrawQuad.Centre));
            AddUntilStep("normal layout is restored", () => playback().Child.IsPresent && topBar().Child.IsPresent
                                                             && Editor.ChildrenOfType<EditorPreviewPanel>().Any(panel => panel.Name == "Timeline" && panel.Child.IsPresent));
        }

        [Test]
        public void TestPreviewWithoutModsUsesGameplayPlayfieldSize()
        {
            DrawableOsuRuleset preview() => Editor.ChildrenOfType<DrawableOsuRuleset>().SingleOrDefault(r => r is not DrawableOsuEditorRuleset);

            int framesComposerShownWhileLoading = 0;

            AddStep("move over the playfield and enable preview without mods", () =>
            {
                var composer = Editor.ChildrenOfType<HitObjectComposer>().Single();
                InputManager.MoveMouseTo(Editor.ScreenSpaceDrawQuad.Centre);
                Editor.Mods.Value = Array.Empty<Mod>();
                Editor.PreviewMods.Value = true;
                // the editor's larger playfield must not stay visible until the preview loads (it would zoom in, then out).
                Editor.OnUpdate += _ =>
                {
                    if (preview()?.IsLoaded != true && composer.IsPresent)
                        framesComposerShownWhileLoading++;
                };
            });
            AddUntilStep("gameplay preview shown", () => preview()?.IsLoaded == true && !Editor.ChildrenOfType<HitObjectComposer>().Single().IsPresent);
            // the editor updates before the compose screen's scheduler in the frame the preview is enabled, so that frame can still count.
            AddAssert("editor playfield hidden while the preview loaded", () => framesComposerShownWhileLoading <= 1);

            // in gameplay the osu! playfield takes 80% of the available height (on a screen wider than 4:3); the editor's own playfield takes all of it.
            AddUntilStep("playfield has its gameplay size", () =>
                Precision.AlmostEquals(preview()!.Playfield.ScreenSpaceDrawQuad.Height / Editor.ScreenSpaceDrawQuad.Height, 0.8f, 0.01f));

            AddStep("disable preview", () => Editor.PreviewMods.Value = false);
            AddUntilStep("editor composer shown again", () => preview() == null && Editor.ChildrenOfType<HitObjectComposer>().Single().IsPresent);
        }

        [Test]
        public void TestSwitchScreensInstantaneously()
        {
            AddStep("switch between all screens at once", () =>
            {
                foreach (var screen in Enum.GetValues(typeof(EditorScreenMode)).Cast<EditorScreenMode>())
                    Editor.Mode.Value = screen;
            });
        }
    }
}
