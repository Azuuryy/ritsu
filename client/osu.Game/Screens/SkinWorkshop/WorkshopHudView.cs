// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Scoring;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the HUD category's enlarged view: the legacy health bar at 70 % health, with the score and combo counters beneath it,
    /// drawn with the simulation's draft skin and scaled to fill the view. The HUD reads the skin once when it loads, so it is
    /// rebuilt whenever the skin changes.
    /// </summary>
    public partial class WorkshopHudView : WorkshopPreview
    {
        public const double HEALTH = 0.7;
        public const long SCORE = 1234567;
        public const int COMBO = 727;

        private const float margin = 0.9f;

        private readonly Container hud;
        private Drawable? content;
        private Ruleset? osu;

        protected override string EmptyText => string.Empty;
        protected override bool BuildsOwnSkin => false;

        // Nothing plays here: the HUD shows fixed values.
        protected override WorkingBeatmap? SelectSource(RulesetInfo osu) => null;

        public WorkshopHudView()
        {
            Add(hud = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
            });
        }

        [BackgroundDependencyLoader]
        private void load(RulesetStore rulesets)
        {
            osu = rulesets.GetRuleset(0)?.CreateInstance();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            SourceChanged += scheduleRebuild;
            rebuild();
        }

        private void scheduleRebuild() => Scheduler.AddOnce(rebuild);

        private void rebuild()
        {
            if (osu == null)
                return;

            var scoreProcessor = new ScoreProcessor(osu);
            scoreProcessor.ApplyBeatmap(new Beatmap { BeatmapInfo = { Ruleset = osu.RulesetInfo } });
            scoreProcessor.TotalScore.Value = SCORE;
            scoreProcessor.Combo.Value = COMBO;

            var healthProcessor = new DrainingHealthProcessor(0);
            healthProcessor.Health.Value = HEALTH;

            hud.Child = content = new ProcessorsContainer(scoreProcessor, healthProcessor)
            {
                AutoSizeAxes = Axes.Both,
                Child = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 10),
                    Children = new Drawable[]
                    {
                        new LegacyHealthDisplay { Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(40, 0),
                            Children = new Drawable[]
                            {
                                new LegacyDefaultComboCounter { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Margin = new MarginPadding() },
                                new LegacyScoreCounter { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Margin = new MarginPadding() },
                            },
                        },
                    },
                },
            };
        }

        protected override void Update()
        {
            base.Update();

            // Fill the view, whatever the size of the skin's images.
            if (content != null && content.DrawWidth > 0 && content.DrawHeight > 0)
                hud.Scale = new Vector2(Math.Min(DrawWidth * margin / content.DrawWidth, DrawHeight * margin / content.DrawHeight));
        }

        /// <summary>Gives the HUD the processors gameplay would.</summary>
        private partial class ProcessorsContainer : Container
        {
            private readonly ScoreProcessor scoreProcessor;
            private readonly HealthProcessor healthProcessor;

            public ProcessorsContainer(ScoreProcessor scoreProcessor, HealthProcessor healthProcessor)
            {
                this.scoreProcessor = scoreProcessor;
                this.healthProcessor = healthProcessor;
            }

            protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
            {
                var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
                dependencies.CacheAs(scoreProcessor);
                dependencies.CacheAs(healthProcessor);
                return dependencies;
            }
        }
    }
}
