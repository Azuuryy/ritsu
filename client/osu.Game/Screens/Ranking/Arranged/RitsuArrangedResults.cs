// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Beatmaps;
using osu.Game.Overlays;
using osu.Game.Scoring;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.Ranking.Arranged
{
    public partial class RitsuArrangedResults : CompositeDrawable, IRitsuMainComponentHost
    {
        private readonly RitsuComponentVersion start;
        private readonly Bindable<ScoreInfo> score;
        private IReadOnlyList<ScoreInfo> otherScores;
        private readonly Dictionary<string, RitsuMainComponentSlot> slots = new Dictionary<string, RitsuMainComponentSlot>();
        private ScoreInfo displayed = null!;

        internal IBindable<ScoreInfo> SelectedScore => score;

        internal IBeatmap? PreviewBeatmap { get; init; }

        public Action? Back { get; init; }
        public Drawable[] Buttons { get; init; } = Array.Empty<Drawable>();

        internal IReadOnlyDictionary<string, RitsuMainComponentSlot> Slots => slots;

        internal SkinnableContainer Zone { get; } = new SkinnableContainer(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.Results))
        {
            RelativeSizeAxes = Axes.Both,
        };

        public RitsuArrangedResults(RitsuComponentVersion start, Bindable<ScoreInfo> score, IReadOnlyList<ScoreInfo> otherScores)
        {
            this.start = start;
            this.score = score.GetBoundCopy();
            this.otherScores = otherScores;
            RelativeSizeAxes = Axes.Both;
        }

        public RitsuMainComponentSlot? SlotFor(string id) => slots.GetValueOrDefault(id);

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.CacheAs<IRitsuMainComponentHost>(this);

            if (parent.Get<OverlayColourProvider>() == null)
                dependencies.Cache(new OverlayColourProvider(OverlayColourScheme.Blue));

            return dependencies;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            displayed = score.Value;
            var space = new Container { RelativeSizeAxes = Axes.Both };

            foreach (var (id, bounds) in LazerResultsBlocks.Places)
            {
                var slot = new RitsuMainComponentSlot(id)
                {
                    DefaultVersion = { Value = start },
                    ShownByDefault = { Value = start != RitsuComponentVersion.Lazer || id != RitsuResultsBlocks.GRAPH },
                };
                slots.Add(id, slot);

                var content = id switch
                {
                    RitsuResultsBlocks.BACK => LazerResultsBlocks.CreateBack(Back),
                    RitsuResultsBlocks.BUTTONS => LazerResultsBlocks.CreateButtons(Buttons),
                    RitsuResultsBlocks.OTHER_SCORES => createOtherScores(),
                    _ => LazerResultsBlocks.CreateForScore(id, displayed, PreviewBeatmap),
                };

                var part = slot.Add(RitsuComponentVersion.Lazer, content);
                part.Position = bounds.TopLeft;
                part.Size = bounds.Size;
                space.Add(slot);
                space.Add(part);
            }

            space.Add(Zone);
            InternalChild = new DrawSizePreservingFillContainer
            {
                TargetDrawSize = new Vector2(1366, 768),
                Child = space,
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            score.BindValueChanged(_ => Scheduler.AddOnce(updateScore), true);
        }

        internal void Show(ScoreInfo selected) => score.Value = selected;

        internal void SetOtherScores(IReadOnlyList<ScoreInfo> scores)
        {
            otherScores = scores;
            slots[RitsuResultsBlocks.OTHER_SCORES].PartOf(RitsuComponentVersion.Lazer)!.SetContent(createOtherScores());
        }

        private Drawable createOtherScores() => LazerResultsBlocks.CreateOtherScores(otherScores, selected => score.Value = selected);

        private void updateScore()
        {
            var next = score.Value;
            if (ReferenceEquals(next, displayed))
                return;

            displayed = next;

            foreach (string id in LazerResultsBlocks.ScoreDependent)
                slots[id].PartOf(RitsuComponentVersion.Lazer)!.SetContent(LazerResultsBlocks.CreateForScore(id, next, PreviewBeatmap));
        }
    }
}
