// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Online.Leaderboards;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Menu;
using osuTK;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: the Interface Workshop's Song Select preview (part 1a). A <see cref="WorkshopSongSelect"/> runs in a screen stack of its own, with
    /// its own beatmap, ruleset and mods, logo and footer, so nothing it selects reaches the game. It takes no input: the editor's tools
    /// above it select and move its components.
    /// </summary>
    public partial class WorkshopSongSelectPreview : Container
    {
        private readonly Bindable<WorkingBeatmap> beatmap = new Bindable<WorkingBeatmap>();
        private readonly Bindable<RulesetInfo> ruleset = new Bindable<RulesetInfo>();
        private readonly Bindable<IReadOnlyList<Mod>> mods = new Bindable<IReadOnlyList<Mod>>(Array.Empty<Mod>());

        private readonly OsuScreenStack stack;

        public WorkshopSongSelect SongSelect { get; } = new WorkshopSongSelect();

        public override bool PropagatePositionalInputSubTree => false;
        public override bool PropagateNonPositionalInputSubTree => false;

        public WorkshopSongSelectPreview()
        {
            RelativeSizeAxes = Axes.Both;

            Children = new Drawable[]
            {
                // Laid out like the game's screens.
                new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = new Vector2(1024, 768),
                    Strategy = DrawSizePreservationStrategy.Minimum,
                    Child = stack = new OsuScreenStack { Name = nameof(WorkshopSongSelectPreview) },
                },
                // The screen's logo and footer, kept out of sight: the game's own stay with the workshop. Present, so they load and follow the screen.
                new Container
                {
                    Alpha = 0,
                    AlwaysPresent = true,
                    Children = new Drawable[] { logo = new OsuLogo(), footer = new ScreenFooter() },
                },
                leaderboards,
            };
        }

        private readonly OsuLogo logo;
        private readonly ScreenFooter footer;

        // Its own leaderboards: a request replaces the game's criteria and subscriptions.
        private readonly LeaderboardManager leaderboards = new LeaderboardManager();

        [BackgroundDependencyLoader]
        private void load(BeatmapManager beatmaps, IBindable<WorkingBeatmap> gameBeatmap, IBindable<RulesetInfo> gameRuleset, IBindable<IReadOnlyList<Mod>> gameMods)
        {
            // Starts where the game is; changes stay here.
            beatmap.Default = (WorkingBeatmap)beatmaps.DefaultBeatmap;
            beatmap.Value = gameBeatmap.Value;
            ruleset.Value = gameRuleset.Value;
            mods.Value = gameMods.Value;
        }

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.CacheAs(beatmap);
            dependencies.CacheAs<IBindable<WorkingBeatmap>>(beatmap);
            dependencies.CacheAs(ruleset);
            dependencies.CacheAs<IBindable<RulesetInfo>>(ruleset);
            dependencies.CacheAs(mods);
            dependencies.CacheAs<IBindable<IReadOnlyList<Mod>>>(mods);
            dependencies.CacheAs(logo);
            dependencies.CacheAs(footer);
            dependencies.CacheAs(leaderboards);
            return dependencies;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            stack.Push(SongSelect);
        }

        /// <summary>Leaves the preview's Song Select, so it lets go of what it follows in the game (the music, the leaderboards).</summary>
        public void Stop()
        {
            if (SongSelect.IsCurrentScreen())
                SongSelect.Exit();
        }
    }
}
