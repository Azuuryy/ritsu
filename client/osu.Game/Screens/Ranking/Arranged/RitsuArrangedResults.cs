// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Beatmaps;
using osu.Game.Graphics.Containers;
using osu.Game.Overlays;
using osu.Game.Scoring;
using osu.Game.Screens.RankingV2.Legacy;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.Ranking.Arranged
{
    public partial class RitsuArrangedResults : CompositeDrawable, IRitsuMainComponentHost
    {
        private static readonly IReadOnlyList<string> order = new[]
        {
            // Drawn in this order, as stable stacks its own: the header last, over the light behind the rank.
            RitsuResultsBlocks.RANK, RitsuResultsBlocks.SCORE, RitsuResultsBlocks.GRAPH, RitsuResultsBlocks.PERFECT, RitsuResultsBlocks.MODS,
            RitsuResultsBlocks.BUTTONS, RitsuResultsBlocks.BACK, RitsuResultsBlocks.OTHER_SCORES, RitsuResultsBlocks.PLAYER, RitsuResultsBlocks.TITLE,
        };

        private RitsuComponentVersion start;
        private readonly Bindable<ScoreInfo> score;
        private IReadOnlyList<ScoreInfo> otherScores;
        private readonly Dictionary<string, RitsuMainComponentSlot> slots = new Dictionary<string, RitsuMainComponentSlot>();
        private ScoreInfo displayed = null!;
        private Box dim = null!;
        private int settledFrames;
        private OsuScrollContainer? scroll;
        private Container? firstPage;
        private Container? secondPageHolder;
        private Drawable? secondPageHint;

        internal IBindable<ScoreInfo> SelectedScore => score;

        /// <summary>The beatmap of an example score: set in a preview, where no button does anything.</summary>
        internal IBeatmap? PreviewBeatmap { get; init; }

        /// <summary>Whether the stable pieces shown play their entrance, as when the screen is entered.</summary>
        public bool Animate { get; init; }

        /// <summary>
        /// Stable's online ranking page, reached by scrolling below the blocks; null when the score has none. Only used when the screen
        /// starts from stable.
        /// </summary>
        public Func<ScoreInfo, Drawable>? SecondPage { get; init; }

        /// <summary>Plays the applause, when no stable rank piece shown does.</summary>
        public Action? Applaud { get; init; }

        public Action? Back { get; init; }

        // What Modern V2's bottom bar does, for its block.
        public Action? Retry { get; init; }
        public Action? Simulate { get; init; }
        public bool AllowWatchingReplay { get; init; }

        /// <summary>Whether Modern V2's pieces play the arrival after a play.</summary>
        public bool Flair { get; init; }

        private readonly BindableBool leaderboardVisible = new BindableBool();
        private Box g0v0Dim = null!;
        private bool detailsOpen;

        /// <summary>Set once the blocks of the entrance are built: a block built later does not play it again.</summary>
        private bool built;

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
        private void load(SkinManager skins)
        {
            displayed = score.Value;
            var space = new Container { RelativeSizeAxes = Axes.Both };
            var places = LazerResultsBlocks.Places.ToDictionary(p => p.ID, p => p.Bounds);

            foreach (string id in order)
            {
                var slot = new RitsuMainComponentSlot(id);
                slots.Add(id, slot);
                space.Add(slot);

                var versions = RitsuResultsBlocks.VersionsOf(id);

                if (versions.Contains(RitsuComponentVersion.Lazer))
                {
                    var content = id switch
                    {
                        RitsuResultsBlocks.BACK => LazerResultsBlocks.CreateBack(Back),
                        RitsuResultsBlocks.BUTTONS => LazerResultsBlocks.CreateButtons(Buttons),
                        RitsuResultsBlocks.OTHER_SCORES => createOtherScores(),
                        _ => LazerResultsBlocks.CreateForScore(id, displayed, PreviewBeatmap),
                    };

                    var part = slot.Add(RitsuComponentVersion.Lazer, content);
                    part.Position = places[id].TopLeft;
                    part.Size = places[id].Size;
                    space.Add(part);
                }

                foreach (var version in versions.Where(v => v != RitsuComponentVersion.Lazer))
                {
                    var block = createBlock(id, version);
                    var part = slot.Add(version, block, block.Outline);
                    part.RelativeSizeAxes = Axes.Both;
                    space.Add(part);
                }
            }

            built = true;

            space.Add(Zone);
            InternalChildren = new Drawable[]
            {
                // Stable darkens the beatmap's background behind its results.
                dim = new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.Black },
                // As Modern V2 darkens its sides.
                g0v0Dim = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = ColourInfo.GradientHorizontal(Colour4.Black.Opacity(0.3f), Colour4.Black.Opacity(0.5f)),
                },
                new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = new Vector2(1366, 768),
                    Child = SecondPage == null || start != RitsuComponentVersion.Stable ? space : createPages(space, skins),
                },
            };

            applyStart();
        }

        private Drawable createPages(Drawable blocks, SkinManager skins) => new SkinProvidingContainer(skins.DefaultClassicSkin)
        {
            RelativeSizeAxes = Axes.Both,
            Child = new SkinProvidingContainer(skins.CurrentSkin.Value)
            {
                RelativeSizeAxes = Axes.Both,
                Children = new[]
                {
                    scroll = new OsuScrollContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        ScrollbarVisible = false,
                        Child = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Children = new Drawable[]
                            {
                                firstPage = new Container { RelativeSizeAxes = Axes.X, Height = 768, Child = blocks },
                                secondPageHolder = new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Child = SecondPage!(displayed),
                                },
                            },
                        },
                    },
                    secondPageHint = new LegacyRankingOverlay.ScrollHintButton(@"v  Online Ranking  v") { Action = () => scroll?.ScrollToEnd() },
                },
            },
        };

        /// <summary>Goes back to the blocks from the second page; false when they are already shown.</summary>
        internal bool HandleBackScroll()
        {
            if (detailsOpen)
            {
                ToggleDetails();
                return true;
            }

            if (scroll == null || scroll.Current <= 32)
                return false;

            scroll.ScrollToStart();
            return true;
        }

        /// <summary>Changes which version each block has, and whether it shows, without a frame: the workshop's preview follows the style.</summary>
        internal void SetStart(RitsuComponentVersion value)
        {
            if (value == start)
                return;

            start = value;
            applyStart();
        }

        /// <summary>
        /// Opens or closes Modern V2's details over the rank, as its button and circle do. A graph block the player has placed stays as
        /// it is.
        /// </summary>
        internal void ToggleDetails()
        {
            var graph = slots[RitsuResultsBlocks.GRAPH];

            if (graph.Driver != null)
                return;

            if (detailsOpen)
            {
                applyStart();
                return;
            }

            detailsOpen = true;
            graph.DefaultVersion.Value = RitsuComponentVersion.G0v0;
            graph.ShownByDefault.Value = true;
            slots[RitsuResultsBlocks.RANK].ShownByDefault.Value = false;
        }

        /// <summary>Opens Modern V2's list of scores from the player block, which shows for it where the layout leaves it out.</summary>
        internal void ToggleLeaderboard()
        {
            var player = slots[RitsuResultsBlocks.PLAYER];
            player.ShownByDefault.Value = true;
            // Once it is on screen: the list opens from its button.
            Schedule(() => (player.DrawableOf(RitsuComponentVersion.G0v0) as G0v0ResultsBlock)?.Panel?.ToggleLeaderboard());
        }

        private void applyStart()
        {
            detailsOpen = false;
            dim.Alpha = start == RitsuComponentVersion.Stable ? 0.8f : 0;
            g0v0Dim.Alpha = start == RitsuComponentVersion.G0v0 ? 1 : 0;

            foreach (var (id, slot) in slots)
            {
                slot.ShownByDefault.Value = !RitsuResultsBlocks.HiddenByDefault(id, start);
                slot.DefaultVersion.Value = start;
            }
        }

        /// <summary>What the library's picture of a block's version shows: a stable block's main piece rather than the whole space it covers.</summary>
        internal Drawable? PictureSubject(RitsuMainComponentSlot slot, RitsuComponentVersion version)
            => slot.DrawableOf(version) is WholeSpaceResultsBlock block ? block.Subject : slot.DrawableOf(version);

        private WholeSpaceResultsBlock createBlock(string id, RitsuComponentVersion version)
        {
            if (version == RitsuComponentVersion.Stable)
                return StableResultsBlock.Create(id, displayed, Back, PreviewBeatmap != null);

            var shown = displayed;
            bool entrance = !built && Animate;

            if (G0v0ResultsBlock.DrawsFooter(id))
            {
                var footer = new V2ResultsFooter
                {
                    Block = id == RitsuResultsBlocks.BACK ? V2ResultsFooter.FooterBlock.Back : V2ResultsFooter.FooterBlock.Buttons,
                    Score = shown,
                    AllowWatchingReplay = AllowWatchingReplay,
                    BackAction = () => Back?.Invoke(),
                    RankingAction = ToggleLeaderboard,
                    DetailsAction = ToggleDetails,
                    RetryAction = Retry,
                    SimulateAction = Simulate,
                };
                footer.LeaderboardVisible.BindTo(leaderboardVisible);
                footer.CanSimulate.Value = shown.BeatmapInfo != null;
                return new G0v0ResultsBlock(footer);
            }

            var panel = new V2ResultsPanel(shown, entrance && Flair)
            {
                Block = id,
                Instant = !entrance,
                PreviewBeatmap = PreviewBeatmap,
                BlockDetailsAction = ToggleDetails,
                SelectOverride = selected => score.Value = selected,
                ScoresOverride = () => otherScores.Count == 0 ? new[] { shown } : otherScores,
            };
            panel.LeaderboardVisible.BindTo(leaderboardVisible);
            return new G0v0ResultsBlock(panel);
        }

        protected override void Update()
        {
            base.Update();

            if (scroll != null)
            {
                // The first page is as high as the view, which may be higher than 768.
                if (Math.Abs(firstPage!.Height - scroll.DrawHeight) > 0.1f)
                    firstPage.Height = scroll.DrawHeight;

                secondPageHint!.Alpha = scroll.Current <= 32 ? 1 : 0;
            }

            // The entrance waits for the frames to have chosen each block's version: they load with the zone, then claim their slot.
            if (settledFrames < 3 && Zone.ComponentsLoaded && ++settledFrames == 3)
                enter();
        }

        private void enter()
        {
            if (!Animate)
                return;

            var pieces = slots.Values.Where(s => s.Version.Value == RitsuComponentVersion.Stable && (s.Driver != null || s.ShownByDefault.Value))
                              .Select(s => s.DrawableOf(RitsuComponentVersion.Stable)).OfType<StableResultsBlock>()
                              .SelectMany(b => b.Pieces).ToArray();

            StableResultsLayout.Animate(pieces, Time.Current);

            // Modern V2's circle applauds itself at the end of its arrival.
            var rank = slots[RitsuResultsBlocks.RANK];
            bool circleApplauds = Flair && rank.Version.Value == RitsuComponentVersion.G0v0 && (rank.Driver != null || rank.ShownByDefault.Value);

            // The stable rank piece applauds from a B up.
            if (!circleApplauds && (displayed.Rank < ScoreRank.B || !pieces.OfType<LegacyRankingGrade>().Any()))
                Applaud?.Invoke();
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

            leaderboardVisible.Value = false;

            foreach (var (id, slot) in slots)
            {
                if (id == RitsuResultsBlocks.BACK)
                    continue;

                foreach (var version in RitsuResultsBlocks.VersionsOf(id).Where(v => v != RitsuComponentVersion.Lazer))
                {
                    var block = createBlock(id, version);
                    slot.PartOf(version)!.SetContent(block, block.Outline);
                }
            }

            if (secondPageHolder != null)
                secondPageHolder.Child = SecondPage!(next);
        }
    }
}
