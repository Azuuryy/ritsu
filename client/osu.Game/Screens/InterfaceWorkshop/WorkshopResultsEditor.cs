// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.Ranking.Expanded;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning.Interfaces;
using osuTK;
using osuTK.Input;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// The interface set's Results style and Default panel arrangement.
    /// </summary>
    public partial class WorkshopResultsEditor : CompositeDrawable, IWorkshopSetDraft
    {
        /// <summary>The style in the draft.</summary>
        public readonly Bindable<ResultsScreenStyle> Style = new Bindable<ResultsScreenStyle>();

        /// <summary>The Style row, shown in the workshop's right column.</summary>
        public WorkshopOptionSwitch<ResultsScreenStyle> StyleSwitch { get; }

        private readonly RitsuInterfaceSetStore sets;
        private ResultsScreenStyle saved;
        private RitsuResultsComponent[] order = RitsuResultsLayout.CompleteOrder(null);
        private RitsuResultsComponent[] savedOrder = RitsuResultsLayout.CompleteOrder(null);
        private Drawable preview = null!;
        private ExpandedPanelMiddleContent panel = null!;
        private OsuTextFlowContainer unsupported = null!;

        internal IReadOnlyList<RitsuResultsComponent> ComponentOrder => order;
        internal bool CanResetLayout => Style.Value == ResultsScreenStyle.Default && !order.SequenceEqual(RitsuResultsLayout.DefaultOrder);

        public WorkshopResultsEditor(RitsuInterfaceSetStore sets)
        {
            this.sets = sets;

            StyleSwitch = new WorkshopOptionSwitch<ResultsScreenStyle>("Style", new[]
            {
                (ResultsScreenStyle.Default, "Default", "The lazer results screen"),
                (ResultsScreenStyle.V2, "Modern V2", "The g0v0 results screen"),
                (ResultsScreenStyle.Legacy, "Legacy", "The stable results screen"),
            })
            {
                Picked = v => Style.Value = v,
            };
            StyleSwitch.Current.BindTo(Style);

            Masking = true;
            CornerRadius = 8;
            Discard();
        }

        [BackgroundDependencyLoader]
        private void load(IRulesetStore rulesets)
        {
            var ruleset = rulesets.GetRuleset(0)!.CreateInstance().RulesetInfo;
            var beatmap = new BeatmapInfo(ruleset, metadata: new BeatmapMetadata { Title = "Example beatmap", Artist = "Example artist" })
            {
                DifficultyName = "Insane",
                StarRating = 5.2,
            };
            var score = new ScoreInfo(beatmap, ruleset)
            {
                Accuracy = 0.967,
                MaxCombo = 462,
                Rank = ScoreRank.A,
                Passed = true,
                PP = 214,
                TotalScore = 865_400,
                Statistics = new Dictionary<HitResult, int> { [HitResult.Great] = 572, [HitResult.Ok] = 13, [HitResult.Meh] = 2, [HitResult.Miss] = 3 },
            };
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                preview = new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = new Vector2(420, 650),
                    Strategy = DrawSizePreservationStrategy.Minimum,
                    Child = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Y = 16,
                                Text = "Drag sections to reorder",
                                Colour = RitsuCollectionStyle.SecondaryText,
                                Font = OsuFont.GetFont(size: 17),
                            },
                            new Container
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Size = new Vector2(ScorePanel.EXPANDED_WIDTH, 550),
                                Masking = true,
                                CornerRadius = 10,
                                Children = new Drawable[]
                                {
                                    new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                                    panel = new ExpandedPanelMiddleContent(score),
                                    new OrderPreview(this) { RelativeSizeAxes = Axes.Both, Depth = -1 },
                                },
                            },
                        },
                    },
                },
                unsupported = new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold))
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Horizontal = 40 },
                    TextAnchor = Anchor.TopCentre,
                    Colour = RitsuCollectionStyle.SecondaryText,
                    Text = "Choose Default to arrange the Results panel.",
                },
            };
            panel.OnLoadComplete += _ => refreshOrder();
        }

        public bool HasUnsavedChanges => Style.Value != saved || !order.SequenceEqual(savedOrder);

        public void ApplyTo(RitsuInterfaceSet set)
        {
            set.Results = Style.Value;
            set.DefaultResultsOrder = order.SequenceEqual(RitsuResultsLayout.DefaultOrder) ? null : order.ToArray();
        }

        public void Discard()
        {
            var active = sets.Active;
            savedOrder = RitsuResultsLayout.CompleteOrder(active.DefaultResultsOrder);
            order = savedOrder;
            Style.Value = saved = active.Results;
            refreshOrder();
        }

        internal void ResetLayout()
        {
            if (!CanResetLayout)
                return;

            order = RitsuResultsLayout.CompleteOrder(null);
            refreshOrder();
        }

        internal void MoveComponent(RitsuResultsComponent moved, RitsuResultsComponent target)
        {
            if (Style.Value != ResultsScreenStyle.Default || moved == target)
                return;

            var next = order.ToList();
            int targetIndex = next.IndexOf(target);
            if (targetIndex < 0 || !next.Remove(moved))
                return;

            next.Insert(targetIndex, moved);
            order = next.ToArray();
            refreshOrder();
        }

        private void refreshOrder()
        {
            if (panel?.IsLoaded == true)
                panel.SetComponentOrder(order);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            sets.Changed += onSetsChanged;
            Style.BindValueChanged(change =>
            {
                bool canArrange = change.NewValue == ResultsScreenStyle.Default;
                preview.Alpha = canArrange ? 1 : 0;
                unsupported.Alpha = canArrange ? 0 : 1;
            }, true);
            refreshOrder();
        }

        // Another set became active, or the active one changed elsewhere: an untouched draft follows it.
        private void onSetsChanged() => Schedule(() =>
        {
            if (!HasUnsavedChanges)
                Discard();
        });

        protected override void Dispose(bool isDisposing)
        {
            sets.Changed -= onSetsChanged;
            base.Dispose(isDisposing);
        }

        private partial class OrderPreview : CompositeDrawable
        {
            private readonly WorkshopResultsEditor editor;
            private readonly Box indicator;
            private RitsuResultsComponent? dragged;
            private RitsuResultsComponent? target;

            public OrderPreview(WorkshopResultsEditor editor)
            {
                this.editor = editor;
                AddInternal(indicator = new Box
                {
                    Depth = -1,
                    RelativeSizeAxes = Axes.X,
                    Height = 2,
                    Colour = RitsuCollectionStyle.SecondaryText,
                    Alpha = 0,
                });
            }

            protected override bool OnMouseDown(MouseDownEvent e) =>
                e.Button == MouseButton.Left && componentAt(e.ScreenSpaceMousePosition).HasValue;

            protected override bool OnDragStart(DragStartEvent e)
            {
                if (e.Button != MouseButton.Left)
                    return false;

                dragged = componentAt(e.ScreenSpaceMouseDownPosition);
                return dragged.HasValue;
            }

            protected override void OnDrag(DragEvent e)
            {
                target = componentAt(e.ScreenSpaceMousePosition);
                if (target == null || target == dragged)
                {
                    indicator.Hide();
                    return;
                }

                var bounds = editor.panel.Components[target.Value].ScreenSpaceDrawQuad;
                bool down = Array.IndexOf(editor.order, dragged!.Value) < Array.IndexOf(editor.order, target.Value);
                indicator.Y = ToLocalSpace(down ? bounds.BottomLeft : bounds.TopLeft).Y;
                indicator.Show();
            }

            protected override void OnDragEnd(DragEndEvent e)
            {
                if (dragged is { } source && target is { } destination && ReceivePositionalInputAt(e.ScreenSpaceMousePosition))
                    editor.MoveComponent(source, destination);

                indicator.Hide();
                dragged = target = null;
            }

            private RitsuResultsComponent? componentAt(Vector2 position)
            {
                if (!ReceivePositionalInputAt(position))
                    return null;

                float mouseY = ToLocalSpace(position).Y;
                foreach (var (component, drawable) in editor.panel.Components)
                {
                    var bounds = drawable.ScreenSpaceDrawQuad;
                    if (mouseY >= ToLocalSpace(bounds.TopLeft).Y && mouseY <= ToLocalSpace(bounds.BottomLeft).Y)
                        return component;
                }

                return null;
            }
        }
    }
}
