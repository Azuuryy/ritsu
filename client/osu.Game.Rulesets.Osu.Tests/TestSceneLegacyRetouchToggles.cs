// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Framework.Timing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Screens.Play;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Visual;
using osuTK;

namespace osu.Game.Rulesets.Osu.Tests
{
    // Ritsu: exercise retouches through the Legacy skin components resolved by real hit circles.
    [HeadlessTest]
    public partial class TestSceneLegacyRetouchToggles : OsuTestScene
    {
        private const double kiai_beat_length = 500;
        private const double circle_start_time_in_kiai = 1800;

        [Resolved]
        private SkinManager skinManager { get; set; } = null!;

        [Resolved]
        private GameHost host { get; set; } = null!;

        private readonly List<Skin> skins = new List<Skin>();
        private TemporaryNativeStorage? retouchStorage;

        // Ritsu: verify the retouch omits the number drawable from every loaded circle piece.
        [Test]
        public void NumbersHidden()
        {
            loadCircle(new SkinRetouches { ShowHitCircleNumbers = false });

            AddAssert("Legacy pieces contain no number text", () =>
            {
                var pieces = this.ChildrenOfType<LegacyMainCirclePiece>().ToArray();
                return pieces.Length > 0 && pieces.All(piece => !piece.ChildrenOfType<SkinnableSpriteText>().Any());
            });
        }

        [Test]
        public void HittingCircleWithNumbersHiddenDoesNotThrow()
        {
            DrawableHitCircle drawable = null!;

            AddStep("load Legacy hit circle without numbers", () =>
            {
                var beatmap = CreateWorkingBeatmap(Ruleset.Value).GetPlayableBeatmap(Ruleset.Value);
                var circle = createCircle(beatmap, Time.Current + 500, new Vector2(256, 192));

                Child = new OsuInputManager(Ruleset.Value)
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = provideSkin(drawable = new AutoHitCircle(circle), beatmap, new SkinRetouches { ShowHitCircleNumbers = false }),
                };
            });

            // The Hit state transforms used to touch the number text even when it was never created.
            AddUntilStep("circle is judged", () => drawable.Judged);
            AddAssert("circle was hit", () => drawable.State.Value, () => Is.EqualTo(ArmedState.Hit));
            AddWaitStep("let hit transforms run", 5);
        }

        /// <summary>
        /// Hits itself with a Great once its start time passes (same approach as TestSceneHitCircle's auto circles).
        /// </summary>
        private partial class AutoHitCircle : DrawableHitCircle
        {
            public AutoHitCircle(HitCircle h)
                : base(h)
            {
            }

            protected override void CheckForResult(bool userTriggered, double timeOffset)
            {
                if (!userTriggered && timeOffset >= 0)
                    ApplyResult(HitResult.Great);
                else
                    base.CheckForResult(userTriggered, timeOffset);
            }
        }

        // Ritsu: sample the real flash overlays every frame while both circles play through kiai.
        [Test]
        public void KiaiFlashHidden()
        {
            ObservedGameplayClock gameplay = null!;
            LegacyKiaiFlashingDrawable hiddenFlash = null!;
            LegacyKiaiFlashingDrawable defaultFlash = null!;
            float hiddenPeakAlpha = 0;
            float defaultPeakAlpha = 0;

            AddStep("create two Legacy circles in kiai", () =>
            {
                var beatmap = new Beatmap { BeatmapInfo = { Ruleset = Ruleset.Value } };
                beatmap.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = kiai_beat_length });
                beatmap.ControlPointInfo.Add(0, new EffectControlPoint { KiaiMode = true });

                var hiddenCircle = createCircle(beatmap, circle_start_time_in_kiai, new Vector2(192, 192));
                var defaultCircle = createCircle(beatmap, circle_start_time_in_kiai, new Vector2(320, 192));
                beatmap.HitObjects.AddRange(new[] { hiddenCircle, defaultCircle });

                var hiddenDrawable = new DrawableHitCircle(hiddenCircle);
                var defaultDrawable = new DrawableHitCircle(defaultCircle);

                gameplay = new ObservedGameplayClock(CreateWorkingBeatmap(beatmap));
                gameplay.Child = new OsuInputManager(Ruleset.Value)
                {
                    RelativeSizeAxes = Axes.Both,
                    Clock = new FramedClock(gameplay),
                    Children = new Drawable[]
                    {
                        provideSkin(hiddenDrawable, beatmap, new SkinRetouches { ShowKiaiFlash = false }),
                        provideSkin(defaultDrawable, beatmap),
                    },
                };
                Child = gameplay;

                hiddenFlash = circleFlash(hiddenDrawable);
                defaultFlash = circleFlash(defaultDrawable);
                gameplay.AfterFrame = () =>
                {
                    hiddenPeakAlpha = Math.Max(hiddenPeakAlpha, hiddenFlash.FlashingDrawable.Alpha);
                    defaultPeakAlpha = Math.Max(defaultPeakAlpha, defaultFlash.FlashingDrawable.Alpha);
                };
            });

            AddAssert("retouched circle has flashing disabled", () => !hiddenFlash.FlashEnabled);
            AddStep("start kiai playback", () => gameplay.Start());
            AddUntilStep("play through three kiai beats", () => gameplay.CurrentTime >= 3 * kiai_beat_length);
            AddAssert("untouched circle flashed in kiai", () => defaultPeakAlpha > 0);
            AddAssert("retouched overlay remained transparent", () => hiddenPeakAlpha, () => Is.Zero);
        }

        // Ritsu: verify the approach circle sprite uses the resolver's transparent texture.
        [Test]
        public void ApproachCircleHidden()
        {
            loadCircle(new SkinRetouches { ShowApproachCircles = false });

            AddAssert("Legacy approach circle uses the 1-pixel texture",
                () => this.ChildrenOfType<LegacyApproachCircle>().Single().Texture?.Width, () => Is.EqualTo(1));
        }

        // Ritsu: protect the original number and flash behaviour when no retouches are attached.
        [Test]
        public void DefaultsUnchanged()
        {
            loadCircle();

            AddAssert("Legacy circle contains number text",
                () => this.ChildrenOfType<LegacyMainCirclePiece>().Single().ChildrenOfType<SkinnableSpriteText>().Any());
            AddAssert("Legacy circle has flashing enabled",
                () => circleFlash(this.ChildrenOfType<DrawableHitCircle>().Single()).FlashEnabled);
        }

        // Ritsu: use the same ruleset transformer and skin provider as gameplay.
        protected override Ruleset CreateRuleset() => new OsuRuleset();

        private void loadCircle(SkinRetouches? retouches = null) => AddStep("load Legacy hit circle", () =>
        {
            var beatmap = CreateWorkingBeatmap(Ruleset.Value).GetPlayableBeatmap(Ruleset.Value);
            var circle = createCircle(beatmap, Time.Current + 1000, new Vector2(256, 192));

            Child = new OsuInputManager(Ruleset.Value)
            {
                RelativeSizeAxes = Axes.Both,
                Child = provideSkin(new DrawableHitCircle(circle), beatmap, retouches),
            };
        });

        private SkinProvidingContainer provideSkin(DrawableHitCircle circle, IBeatmap beatmap, SkinRetouches? retouches = null)
        {
            var skin = new DefaultLegacySkin(skinManager);
            skins.Add(skin);

            if (retouches != null)
            {
                retouchStorage ??= new TemporaryNativeStorage($"{nameof(TestSceneLegacyRetouchToggles)}-{Guid.NewGuid()}");
                skin.Retouches = new SkinRetouchResolver(retouches, retouchStorage, host.Renderer, Audio);
            }

            return new SkinProvidingContainer(Ruleset.Value.CreateInstance().CreateSkinTransformer(skin, beatmap))
            {
                RelativeSizeAxes = Axes.Both,
                Child = circle,
            };
        }

        private static HitCircle createCircle(IBeatmap beatmap, double startTime, Vector2 position)
        {
            var circle = new HitCircle { StartTime = startTime, Position = position };
            circle.ApplyDefaults(beatmap.ControlPointInfo, new BeatmapDifficulty { ApproachRate = 0 });
            return circle;
        }

        private static LegacyKiaiFlashingDrawable circleFlash(DrawableHitCircle circle) =>
            circle.ChildrenOfType<LegacyMainCirclePiece>().Single().ChildrenOfType<LegacyKiaiFlashingDrawable>().Single();

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            foreach (var skin in skins)
                skin.Dispose();

            retouchStorage?.Dispose();
        }

        // Ritsu: observe alpha after the gameplay drawables have processed the current frame.
        private partial class ObservedGameplayClock : MasterGameplayClockContainer
        {
            public Action? AfterFrame { get; set; }

            public ObservedGameplayClock(WorkingBeatmap working)
                : base(working, 0)
            {
            }

            protected override void UpdateAfterChildren()
            {
                base.UpdateAfterChildren();
                AfterFrame?.Invoke();
            }
        }
    }
}
