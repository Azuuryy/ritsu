// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Online.Leaderboards;
using osu.Game.Overlays.Toolbar;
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

        public WorkshopSongSelect SongSelect { get; }

        /// <summary>
        /// Ritsu: the preview's own top bar, drawn as the game's is. It is shown, but takes no input and binds no hotkeys: the preview blocks both
        /// (see <see cref="PropagatePositionalInputSubTree"/>), and it uses the preview's ruleset, not the game's (Interface Workshop, part 2b).
        /// </summary>
        internal readonly Toolbar TopBar;

        /// <summary>The screen stack, below the preview's top bar.</summary>
        internal OsuScreenStack ScreenStack => stack;

        /// <summary>The logo's container, which the preview shows as the screen's own logo (Interface Workshop, part 2b).</summary>
        internal Container LogoHolder => logoHolder;

        public override bool PropagatePositionalInputSubTree => false;
        public override bool PropagateNonPositionalInputSubTree => false;

        private readonly Container logoHolder;

        public WorkshopSongSelectPreview()
        {
            RelativeSizeAxes = Axes.Both;

            TopBar = new Toolbar { Name = "Top bar", IsPreview = true };
            SongSelect = new WorkshopSongSelect(TopBar);

            Children = new Drawable[]
            {
                // Laid out like the game's screens.
                // Its own popovers: the footer's buttons look for them, and the preview moves out of the workshop's in full preview.
                new PopoverContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new DrawSizePreservingFillContainer
                    {
                        TargetDrawSize = new Vector2(1024, 768),
                        Strategy = DrawSizePreservationStrategy.Minimum,
                        Children = new Drawable[]
                        {
                            stack = new OsuScreenStack { Name = nameof(WorkshopSongSelectPreview) },
                            // Part 1b: the screen's own footer and Back button, drawn on the preview so its frames can move and switch them. Its
                            // Back button does nothing here.
                            StackFooter = new ScreenStackFooter(stack) { BackButtonPressed = () => { } },
                            TopBar,
                        },
                    },
                },
                // The screen's logo: the preview's own, shown as the screen shows it. The game's logo stays with the workshop. Sized like the preview:
                // the footer tracks the logo, and a container without size has no space to track it in.
                logoHolder = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    AlwaysPresent = true,
                    Child = logo = new OsuLogo(),
                },
                leaderboards,
            };
        }

        private readonly OsuLogo logo;

        /// <summary>The preview's own footer, apart from the game's.</summary>
        public readonly ScreenStackFooter StackFooter;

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
            dependencies.CacheAs(StackFooter.Footer);
            dependencies.CacheAs(leaderboards);
            return dependencies;
        }

        protected override void Update()
        {
            base.Update();

            // Ritsu: the screen sits below the preview's bar, as in the game, and has no top margin where the bar is removed.
            float top = TopBar.RemovedByInterface ? 0 : Toolbar.HEIGHT;

            if (stack.Padding.Top != top)
                stack.Padding = new MarginPadding { Top = top };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            TopBar.Show();
            stack.Push(SongSelect);
        }

        /// <summary>Leaves the preview's Song Select, so it lets go of what it follows in the game (the music, the leaderboards) and of its top bar.</summary>
        public void Stop()
        {
            if (SongSelect.IsCurrentScreen())
                SongSelect.Exit();

            TopBar.ReleaseTopBar();
        }
    }
}
