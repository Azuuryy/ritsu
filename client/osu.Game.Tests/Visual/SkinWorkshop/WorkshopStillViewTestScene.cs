// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Rulesets.Osu.UI.Cursor;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Beatmaps;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>
    /// Ritsu: opens the Skin Workshop's still view on a given skin, to check how each element draws a retouch (Skin Workshop colours).
    /// </summary>
    public abstract partial class WorkshopStillViewTestScene : ScreenTestScene
    {
        protected static readonly RitsuColour SpinningConic = RitsuColour.Gradient(RitsuGradientType.Conic, 0, new[] { Color4.Red, Color4.Blue },
            new RitsuGradientRotation(RitsuRotationDrive.Beat, 0.25));

        protected SkinWorkshopScreen Workshop { get; private set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        // Leaving the workshop with unsaved edits asks first: drop them so the next test starts on a fresh screen.
        public override void TearDownSteps()
        {
            AddStep("discard unsaved edits", () =>
            {
                if (Workshop?.IsCurrentScreen() == true)
                    Workshop.Draft.Value = skins.RetouchStore.Load(Workshop.EditedSkin.Value.ID);
            });

            base.TearDownSteps();
        }

        protected static RitsuColour? GradientOf(Drawable? drawable) => (drawable == null ? null : RitsuGradientEffect.EffectOf(drawable) as RitsuGradientEffect)?.Gradient;

        protected static RitsuGradientEffect? EffectOf(Drawable? drawable) => drawable == null ? null : RitsuGradientEffect.EffectOf(drawable) as RitsuGradientEffect;

        protected void OpenStillView(SkinInfo skin, Action<SkinRetouches> change)
        {
            AddStep("set global map and ruleset", () =>
            {
                Beatmap.Value = new DummyWorkingBeatmap(Audio, null);
                Ruleset.Value = new ManiaRuleset().RulesetInfo;
                SelectedMods.Value = new Mod[] { new ManiaModNoFail() };
            });
            // Hovering the simulation plays its object; the frame holds only away from it.
            AddStep("move the mouse away", () => InputManager.MoveMouseTo(osuTK.Vector2.Zero));
            AddStep($"open workshop with {skin.Name}", () => LoadScreen(Workshop = new SkinWorkshopScreen(skin)));
            AddUntilStep("workshop loaded", () => Workshop.IsCurrentScreen() && Workshop.PreviewArea.IsLoaded);
            AddUntilStep("simulation loaded", () => SimulationCursor() != null && FirstCircle() != null && FirstSlider() != null);
            AddStep("edit retouches", () => SetDraft(change));
        }

        protected void SetDraft(Action<SkinRetouches> change)
        {
            var draft = Workshop.Draft.Value.Clone();
            change(draft);
            Workshop.Draft.Value = draft;
        }

        protected DrawableHitCircle? FirstCircle() => cellObjects(WorkshopCategory.Circles).OfType<DrawableHitCircle>().FirstOrDefault();

        protected DrawableSlider? FirstSlider() => cellObjects(WorkshopCategory.Sliders).OfType<DrawableSlider>().FirstOrDefault();

        protected SkinnableCursor? SimulationCursor()
            => (cellRuleset(WorkshopCategory.Cursor)?.Cursor as OsuCursorContainer)?.ActiveCursor.ChildrenOfType<SkinnableCursor>().SingleOrDefault();

        private DrawableOsuRuleset? cellRuleset(WorkshopCategory cell) => Workshop.Simulation.Cells[cell].ChildrenOfType<DrawableOsuRuleset>().SingleOrDefault();

        private IEnumerable<DrawableHitObject> cellObjects(WorkshopCategory cell)
            => cellRuleset(cell)?.Playfield.AllHitObjects ?? Enumerable.Empty<DrawableHitObject>();
    }
}
