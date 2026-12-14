// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Input.Bindings;
using osu.Game.Online;
using osu.Game.Scoring;
using osu.Game.Screens.Play;
using osu.Game.Screens.RankingV2.Legacy;
using osu.Game.Skinning;
using osuTK;
using StablePanel = osu.Game.Screens.RankingV2.Legacy.LegacyRankingPanel;

namespace osu.Game.Screens.Ranking
{
    /// <summary>
    /// Ritsu: where osu!lazer's stable results pieces sit in the 1366x768 space, as lazer's <c>LegacySkin</c> results layout places
    /// them (its values are stable's, times 1.6). A skin above version 1 places the panel, graph, perfect and rank lower.
    /// </summary>
    internal static class StableResultsLayout
    {
        private const float scale = LegacySkin.STABLE_MAGIC_SCALE_FACTOR;

        public static IReadOnlyList<Drawable> CreatePieces() => new Drawable[]
        {
            new LegacyRankingBackgroundOverlay(),
            new StablePanel(),
            new LegacyRankingHealthGraph(),
            new LegacyRankingPerfectIndicator(),
            new LegacyRankingGrade(),
            new StableResultsMods(),
            new LegacyRankingRetryButton(),
            new LegacyRankingWatchReplayButton(),
        };

        public static bool UsesNewLayout(ISkin skin) => skin.GetConfig<SkinConfiguration.LegacySetting, decimal>(SkinConfiguration.LegacySetting.Version)?.Value > 1M;

        public static void Apply(IEnumerable<Drawable> pieces, ISkin skin)
        {
            bool newLayout = UsesNewLayout(skin);

            foreach (var piece in pieces)
            {
                switch (piece)
                {
                    case LegacyRankingBackgroundOverlay:
                        place(piece, Anchor.TopRight, Anchor.Centre, new Vector2(-180, newLayout ? 200 : 170));
                        break;

                    case StablePanel:
                        place(piece, Anchor.TopLeft, Anchor.TopLeft, new Vector2(0, newLayout ? 64 : 46));
                        break;

                    case LegacyRankingHealthGraph:
                        place(piece, Anchor.TopLeft, Anchor.TopLeft, new Vector2(160, newLayout ? 380 : 360));
                        break;

                    case LegacyRankingPerfectIndicator:
                        place(piece, Anchor.TopLeft, Anchor.Centre, new Vector2(newLayout ? 260 : 200, 430));
                        break;

                    case LegacyRankingGrade:
                        place(piece, Anchor.TopRight, Anchor.Centre, new Vector2(-120, newLayout ? 200 : 170));
                        break;

                    // Ritsu's own: the mod icons as stable lays them, the first 40 from the right edge.
                    case StableResultsMods:
                        place(piece, Anchor.TopRight, Anchor.TopRight, new Vector2(0, 260));
                        break;

                    case LegacyRankingRetryButton:
                        place(piece, Anchor.TopRight, Anchor.CentreRight, new Vector2(0, 360));
                        break;

                    case LegacyRankingWatchReplayButton:
                        place(piece, Anchor.TopRight, Anchor.CentreRight, new Vector2(0, 420));
                        break;
                }
            }
        }

        private static void place(Drawable piece, Anchor anchor, Anchor origin, Vector2 stablePosition)
        {
            piece.Anchor = anchor;
            piece.Origin = origin;
            piece.Position = stablePosition * scale;
        }

        /// <summary>Plays the pieces' entrances group after group, each when the one before has finished.</summary>
        public static void Animate(IEnumerable<Drawable> pieces, double startTime)
        {
            double time = startTime;

            foreach (var group in pieces.OfType<IAnimatableSkinnable>().GroupBy(p => p.GroupNumber).OrderBy(g => g.Key))
            {
                double end = time;

                foreach (var piece in group)
                    end = Math.Max(end, piece.StartAnimating(time));

                time = end;
            }
        }
    }

    /// <summary>
    /// Ritsu: the stable results page, drawn with osu!lazer's stable pieces. It gives them the score and the screen's retry and
    /// replay, and keeps the replay save and export hotkeys the old panel had.
    /// </summary>
    public partial class StableResultsPieces : CompositeDrawable, IRitsuStableResultsActions, IKeyBindingHandler<GlobalAction>
    {
        private readonly ScoreInfo score;
        private readonly bool? animate;
        private readonly Func<IReadOnlyList<Drawable>> create;

        /// <summary>Whether these pieces hold the replay: its download state, and the save and export hotkeys.</summary>
        public bool HandlesReplay { get; init; } = true;

        /// <summary>Whether this is an example, in a preview: the retry and watch replay buttons show and do nothing.</summary>
        public bool Example { get; init; }

        private readonly Bindable<IScoreInfo> scoreBindable;
        private readonly Bindable<DownloadState> replayState = new Bindable<DownloadState>();
        private readonly BindableBool canWatchReplay = new BindableBool();

        internal IReadOnlyList<Drawable> Pieces { get; private set; } = Array.Empty<Drawable>();

        [Resolved]
        private Player? player { get; set; }

        [Resolved]
        private ResultsScreen? resultsScreen { get; set; }

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private ScoreManager scoreManager { get; set; } = null!;

        [Resolved]
        private ScoreModelDownloader scoreDownloader { get; set; } = null!;

        /// <param name="score">The score shown.</param>
        /// <param name="animate">True to play the entrance, false to show the pieces at rest, null when whoever holds them plays it.</param>
        /// <param name="create">The pieces to draw; all of them when null.</param>
        public StableResultsPieces(ScoreInfo score, bool? animate, Func<IReadOnlyList<Drawable>>? create = null)
        {
            this.score = score;
            this.animate = animate;
            this.create = create ?? StableResultsLayout.CreatePieces;
            scoreBindable = new Bindable<IScoreInfo>(score);
            RelativeSizeAxes = Axes.Both;
        }

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.CacheAs<IBindable<IScoreInfo>>(scoreBindable);
            dependencies.CacheAs<IRitsuStableResultsActions>(this);
            return dependencies;
        }

        [BackgroundDependencyLoader]
        private void load(ISkinSource skin)
        {
            Pieces = create();
            StableResultsLayout.Apply(Pieces, skin);

            if (HandlesReplay && !Example)
                AddInternal(new ScoreDownloadTracker(score) { State = { BindTarget = replayState } });
            AddRangeInternal(Pieces);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            replayState.BindValueChanged(_ => canWatchReplay.Value = Example || (resultsScreen?.AllowWatchingReplay != false
                                                                                 && (replayState.Value == DownloadState.LocallyAvailable || score.HasOnlineReplay)), true);

            if (animate == true)
                StableResultsLayout.Animate(Pieces, Time.Current);
            else if (animate == false)
            {
                foreach (var piece in Pieces.OfType<IAnimatableSkinnable>())
                    piece.FinishAnimating();
            }
        }

        public bool CanRetry => Example || (player != null && resultsScreen?.AllowRetry == true);

        public void PerformRetry() => player?.Restart();

        public IBindable<bool> CanWatchReplay => canWatchReplay;

        public void WatchReplay()
        {
            switch (replayState.Value)
            {
                case DownloadState.LocallyAvailable:
                    game?.PresentScore(score, ScorePresentType.Gameplay);
                    break;

                case DownloadState.NotDownloaded:
                    if (score.HasOnlineReplay)
                        scoreDownloader.Download(score);
                    break;
            }
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Repeat || !HandlesReplay || Example)
                return false;

            switch (e.Action)
            {
                case GlobalAction.SaveReplay:
                    if (canWatchReplay.Value)
                        WatchReplay();
                    return true;

                case GlobalAction.ExportReplay:
                    if (replayState.Value == DownloadState.LocallyAvailable)
                        scoreManager.Export(score);
                    else if (score.HasOnlineReplay)
                    {
                        scoreDownloader.Download(score);
                        replayState.BindValueChanged(exportWhenReady);
                    }

                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        private void exportWhenReady(ValueChangedEvent<DownloadState> s)
        {
            if (s.NewValue != DownloadState.LocallyAvailable)
                return;

            scoreManager.Export(score);
            replayState.ValueChanged -= exportWhenReady;
        }
    }

    /// <summary>Ritsu: the score's mod icons as stable draws them on its results, overlapping leftwards; they come after the rank.</summary>
    public partial class StableResultsMods : CompositeDrawable, IAnimatableSkinnable
    {
        private const float scale = LegacySkin.STABLE_MAGIC_SCALE_FACTOR;

        private readonly List<Sprite> sprites = new List<Sprite>();

        [Resolved]
        private IBindable<IScoreInfo> score { get; set; } = null!;

        [BackgroundDependencyLoader]
        private void load(ISkinSource skin)
        {
            AutoSizeAxes = Axes.Both;

            int index = 0;

            foreach (var mod in ((score.Value as ScoreInfo)?.Mods ?? Array.Empty<Rulesets.Mods.Mod>()))
            {
                string name = mod.GetType().Name;
                int at = name.IndexOf(@"Mod", StringComparison.Ordinal);

                if (at < 0)
                    continue;

                var texture = skin.GetTexture($@"selection-mod-{LegacyRankingPanel.mapModTextureName(name[(at + 3)..].ToLowerInvariant())}");

                if (texture == null)
                    continue;

                var sprite = new Sprite
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.Centre,
                    Position = new Vector2(-(40 + index * 20) * scale, 0),
                    Texture = texture,
                };

                sprites.Add(sprite);
                AddInternal(sprite);
                index++;
            }
        }

        public int GroupNumber => 2;

        public double StartAnimating(double startTime)
        {
            FinishAnimating();

            double end = startTime;

            for (int i = 0; i < sprites.Count; i++)
            {
                sprites[i].FadeOut().ScaleTo(2);

                using (BeginAbsoluteSequence(startTime + i * 500))
                    sprites[i].ScaleTo(1, 400, Easing.Out).FadeIn(400, Easing.Out);

                end = Math.Max(end, sprites[i].LatestTransformEndTime);
            }

            return end;
        }

        public void FinishAnimating()
        {
            foreach (var sprite in sprites)
                sprite.FinishTransforms();
        }
    }
}
