// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Online.Leaderboards;
using osu.Game.Overlays.Toolbar;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Select;
using osu.Game.Screens.Play.Leaderboards;
using osu.Game.Skinning.Interfaces;
using osuTK;
using osuTK.Input;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: the Interface Workshop's Song Select preview (part 1a). A <see cref="WorkshopSongSelect"/> runs in a screen stack of its own, with
    /// its own beatmap, ruleset, mods, settings, logo and footer, so nothing it selects reaches the game. It takes no input: the editor's tools
    /// above it select and move its components. In <see cref="TestMode"/> (part 2b) it can be tried: the list, the search and sorting controls,
    /// the details tabs and the leaderboard's scrolling react, and nothing else.
    /// </summary>
    public partial class WorkshopSongSelectPreview : Container, IWorkshopPictureSource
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

        /// <summary>Ritsu: whether the preview can be tried (part 2b).</summary>
        public readonly BindableBool TestMode = new BindableBool();

        public override bool PropagatePositionalInputSubTree => TestMode.Value;
        public override bool PropagateNonPositionalInputSubTree => TestMode.Value;

        private readonly TestGuard guard = new TestGuard { RelativeSizeAxes = Axes.Both };

        // Ritsu: only what changes nothing but the preview's own view is left in the input queues.
        protected override void FilterInputQueue(List<Drawable> queue, int start)
        {
            for (int i = queue.Count - 1; i >= start; i--)
            {
                if (!reachable(queue[i]))
                    queue.RemoveAt(i);
            }
        }

        private bool reachable(Drawable drawable)
        {
            if (drawable == guard)
                return true;

            bool allowed = false;
            // A scroll container and its bar, for the leaderboard: its scores take no click.
            bool scrolls = drawable is OsuScrollContainer || drawable.Parent is OsuScrollContainer;

            for (Drawable? d = drawable; d != null && d != this; d = d.Parent)
            {
                switch (d)
                {
                    // Their buttons download, or change a collection or the search history.
                    case PanelUpdateBeatmapButton:
                    case IconButton:
                        return false;

                    case BeatmapCarousel:
                    case FilterControl:
                    case LegacySongSelectTop:
                    case BeatmapDetailsArea.Header:
                    case LegacyStableDropdown<BeatmapLeaderboardScope>:
                        allowed = true;
                        break;

                    case BeatmapLeaderboardWedge:
                    case LegacyLeaderboard:
                        allowed |= scrolls;
                        break;
                }
            }

            return allowed;
        }

        /// <summary>
        /// Ritsu: in front of the tried preview. Takes the other mouse buttons, so no menu opens, the keys the game would act on and the
        /// scrolls that change the volume.
        /// </summary>
        private partial class TestGuard : Drawable
        {
            protected override bool OnMouseDown(MouseDownEvent e) => e.Button != MouseButton.Left;

            protected override bool OnScroll(ScrollEvent e) => e.AltPressed;

            protected override bool OnKeyDown(KeyDownEvent e)
            {
                // The workshop's own, full preview and Test mode; with Ctrl they are the game's (Ctrl+F4 mutes).
                if (e.Key is Key.F4 or Key.F5)
                    return e.ControlPressed;

                switch (e.Key)
                {
                    case Key.Up:
                    case Key.Down:
                    case Key.Left:
                    case Key.Right:
                    case Key.Escape:
                    case Key.ShiftLeft:
                    case Key.ShiftRight:
                    case Key.ControlLeft:
                    case Key.ControlRight:
                        return false;
                }

                // Editing keys reach a focused text box through the platform actions.
                if (GetContainingInputManager()?.FocusedDrawable is TextBox)
                {
                    bool editing = e.Key is Key.BackSpace or Key.Delete or Key.Home or Key.End
                                   || (e.ControlPressed && e.Key is Key.A or Key.C or Key.V or Key.X or Key.Z or Key.Y);

                    return !editing || (e.ShiftPressed && e.Key == Key.Delete);
                }

                return true;
            }
        }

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
                            // The screen's logo: the preview's own, shown as the screen shows it and scaled with the screen. The game's logo
                            // stays with the workshop. Sized like the screen: the footer tracks the logo, and a container without size has no
                            // space to track it in.
                            logoHolder = new Container
                            {
                                RelativeSizeAxes = Axes.Both,
                                AlwaysPresent = true,
                                Child = logo = new OsuLogo(),
                            },
                            TopBar,
                        },
                    },
                },
                leaderboards,
                guard,
            };
        }

        private readonly OsuLogo logo;

        /// <summary>The preview's own footer, apart from the game's.</summary>
        public readonly ScreenStackFooter StackFooter;

        // Its own leaderboards: a request replaces the game's criteria and subscriptions.
        private readonly LeaderboardManager leaderboards = new LeaderboardManager();

        private WorkshopPreviewConfig? previewConfig;

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            previewConfig?.Dispose();
        }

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

            OsuConfigManager config = previewConfig = new WorkshopPreviewConfig(parent.Get<Storage>(), parent.Get<OsuConfigManager>());
            dependencies.CacheAs(config);
            return dependencies;
        }

        protected override void Update()
        {
            base.Update();

            // Ritsu: the screen sits below the preview's bar, as in the game, and has no top margin where the bar is removed.
            float top = TopBar.RemovedByInterface ? 0 : Toolbar.HEIGHT;

            if (stack.Padding.Top != top)
                stack.Padding = new MarginPadding { Top = top };

            // As in the game, the background reaches behind the bar: without it the screen seems to start below.
            stack.BackgroundTopExtension = top;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // Ritsu: the search box has the keyboard as soon as it can be typed in, as on the game's screen, and gives it back with the rest.
            TestMode.BindValueChanged(testing =>
            {
                GetContainingFocusManager()?.TriggerFocusContention(this);

                if (testing.NewValue)
                    Schedule(focusSearch);
            });

            TopBar.Show();
            stack.Push(SongSelect);
        }

        private void focusSearch()
        {
            var search = SongSelect.ChildrenOfType<FocusedTextBox>().FirstOrDefault(box => box.HoldFocus);

            if (TestMode.Value && search != null)
                GetContainingFocusManager()?.ChangeFocus(search);
        }

        IEnumerable<(string id, RitsuComponentVersion version)> IWorkshopPictureSource.WantedPictures
            => RitsuSongSelectComponents.All.SelectMany(id => RitsuSongSelectComponents.VersionsOf(id).Select(version => (id, version)))
                                        // The stable top bar is no bar: there is nothing to draw.
                                        .Where(wanted => wanted.id != RitsuSongSelectComponents.TOP_BAR || wanted.version != RitsuComponentVersion.Stable);

        RitsuMainComponentSlot? IWorkshopPictureSource.PictureSlot(string id)
            => SongSelect.IsLoaded && SongSelect.Slots.TryGetValue(id, out var slot) ? slot : null;

        IDisposable? IWorkshopPictureSource.ShowPictureSample(string id) => id == RitsuSongSelectComponents.ACTIVE_MODS ? ShowSampleMods() : null;

        /// <summary>Ritsu: what is photographed for a component's version (part 2c). The lazer Play button is the logo, which the slot only holds a place for.</summary>
        public Drawable? PictureSubject(RitsuMainComponentSlot slot, RitsuComponentVersion version)
            => slot.ID == RitsuSongSelectComponents.PLAY_BUTTON && version == RitsuComponentVersion.Lazer ? logo : slot.DrawableOf(version);

        /// <summary>Ritsu: two mods in the preview only, so the active mods have something to show in their picture; disposing gives the preview's back.</summary>
        internal IDisposable ShowSampleMods()
        {
            var previous = mods.Value;
            var instance = ruleset.Value.CreateInstance();
            mods.Value = new[] { instance.CreateModFromAcronym("HD"), instance.CreateModFromAcronym("DT") }.OfType<Mod>().ToArray();

            return new InvokeOnDisposal(() => mods.Value = previous);
        }

        /// <summary>Leaves the preview's Song Select, so it lets go of what it follows in the game (the music, the leaderboards) and of its top bar.</summary>
        public void Stop()
        {
            TestMode.Value = false;

            if (SongSelect.IsCurrentScreen())
                SongSelect.Exit();

            TopBar.ReleaseTopBar();
        }
    }
}
