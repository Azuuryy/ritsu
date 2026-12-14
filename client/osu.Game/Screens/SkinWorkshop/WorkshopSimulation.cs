// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using osu.Framework.Audio;
using osu.Framework.Audio.Track;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Bindings;
using osu.Framework.Timing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Formats;
using osu.Game.Database;
using osu.Game.Input.Bindings;
using osu.Game.IO;
using osu.Game.Rulesets;
using osu.Game.Rulesets.UI;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the element of the open category drawn with the draft skin, since maps do not always contain what is being retouched.
    /// A circle, a slider and a spinner are each a permanent still object, reached once by autoplay out of sight, which plays while the
    /// mouse is over the simulation; the skin's cursor follows the mouse. All four stay loaded so switching categories shows them at once.
    /// The HUD has its own view with fixed values. Sounds and Elements have nothing to show, and the screen hides the simulation for them. This preview builds the skin once; the views
    /// draw with it.
    /// </summary>
    public partial class WorkshopSimulation : WorkshopPreview
    {
        public readonly Bindable<WorkshopCategory> Category = new Bindable<WorkshopCategory>();

        /// <summary>The combo colour last selected in the settings: the simulated elements all take it, so an edit shows at once.</summary>
        public readonly Bindable<RitsuColour?> FocusedComboColour = new Bindable<RitsuColour?>();

        /// <summary>The views, by the element each shows.</summary>
        internal readonly IReadOnlyDictionary<WorkshopCategory, WorkshopPreview> Cells;

        private readonly Dictionary<WorkshopCategory, SimulationCell> cells = new Dictionary<WorkshopCategory, SimulationCell>();

        protected override string EmptyText => string.Empty;
        protected override bool NeedsSkin => true;
        protected override bool FollowsMouse => Category.Value == WorkshopCategory.Cursor;
        internal override bool PlaybackLoading => base.PlaybackLoading || cells.Values.Any(cell => cell.PlaybackLoading);

        public WorkshopSimulation()
        {
            foreach (var category in new[] { WorkshopCategory.Circles, WorkshopCategory.Sliders, WorkshopCategory.Spinners, WorkshopCategory.Cursor })
                Add(cells[category] = new SimulationCell(category) { RelativeSizeAxes = Axes.Both });

            Cells = cells.ToDictionary(pair => pair.Key, pair => (WorkshopPreview)pair.Value);
        }

        /// <summary>Whether <paramref name="category"/> has an element to show.</summary>
        public static bool Shows(WorkshopCategory category) => category is WorkshopCategory.Circles or WorkshopCategory.Sliders
                                                                              or WorkshopCategory.Spinners or WorkshopCategory.Cursor;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.Cache(new RitsuColourClock(Clock));
            return dependencies;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Category.BindValueChanged(category =>
            {
                foreach (var (element, cell) in cells)
                    cell.Shown = element == category.NewValue;
            }, true);

            FocusedComboColour.BindValueChanged(_ => RequestSkinRebuild());
        }

        protected override SkinRetouches DraftToDraw(SkinRetouches draft)
        {
            if (FocusedComboColour.Value is not RitsuColour focused)
                return draft;

            var shown = draft.Clone();
            shown.ComboColours = new List<RitsuColour> { focused };
            return shown;
        }

        // The views play their own maps; this preview only builds the skin they draw with.
        protected override WorkingBeatmap? SelectSource(RulesetInfo osu) => null;

        internal override void Stop()
        {
            foreach (var cell in cells.Values)
                cell.Stop();

            base.Stop();
        }

        /// <summary>One element, with the skin of the simulation around it. Hidden ones keep updating, so they are ready when shown.</summary>
        private partial class SimulationCell : WorkshopPreview
        {
            private readonly WorkshopCategory category;
            private SimulationBeatmap? beatmap;
            private SimulationClock? clock;

            [Resolved]
            private AudioManager audio { get; set; } = null!;

            [Resolved]
            private RealmAccess realm { get; set; } = null!;

            [Resolved]
            private RulesetStore rulesets { get; set; } = null!;


            /// <summary>Whether this element is the one on display.</summary>
            public bool Shown;

            public SimulationCell(WorkshopCategory category)
            {
                this.category = category;
                AlwaysPresent = true;
            }

            protected override string EmptyText => string.Empty;
            protected override bool BuildsOwnSkin => false;

            // The cursor has its own view; elsewhere it would cover the element.
            protected override bool ShowsAutoplayCursor => false;
            protected override bool FollowsMouse => Shown && category == WorkshopCategory.Cursor;

            protected override WorkingBeatmap SelectSource(RulesetInfo osu) => beatmap ??= new SimulationBeatmap(WorkshopSimulationMaps.For(category), osu, audio);
            protected override WorkingBeatmap CreatePlaybackBeatmap(WorkingBeatmap source) => ((SimulationBeatmap)source).Copy(audio);
            protected override IPreviewClock CreateClock(WorkingBeatmap source) => clock = new SimulationClock(((SimulationBeatmap)source).Map);
            protected override float GetZoom(WorkingBeatmap source) => ((SimulationBeatmap)source).Map.Zoom;
            protected override bool UsesAutoplay(WorkingBeatmap source) => ((SimulationBeatmap)source).Map.Mode != WorkshopSimulationMode.Mouse;

            // Hit sounds would cover the map preview.
            protected override bool IsAudible(WorkingBeatmap source) => false;

            protected override void Update()
            {
                base.Update();

                // The way to the still frame stays out of sight: only the held object is shown.
                Alpha = Shown && clock?.Held == true ? 1 : 0;

                if (clock != null)
                    clock.Playing = Shown && clock.Held && mouseOver();

                if (category == WorkshopCategory.Cursor)
                    followGameplayKeys();
            }

            // Whether the keys pressed the cursor; it is released only after that, so a mouse click (which the game handles) is left alone.
            private bool keysPressed;
            private KeyCombination[]? pressBindings;

            // The hovered cursor view presses with the gameplay keys set in the settings. The keys are only read, never taken, so the
            // workshop keeps its own shortcuts.
            private void followGameplayKeys()
            {
                if (!Shown || PlaybackCursor is not { IsLoaded: true } loaded || loaded is not IRitsuPressableCursor cursor)
                {
                    // Read again when shown, so a change made in the settings meanwhile applies.
                    pressBindings = null;
                    keysPressed = false;
                    return;
                }

                pressBindings ??= readPressBindings(cursor);

                bool pressed = false;

                if (GetContainingInputManager()?.CurrentState is { } state && mouseOver())
                {
                    var held = KeyCombination.FromInputState(state);

                    // Nothing held reads as "None", which no binding matches.
                    pressed = !held.Keys.Contains(InputKey.None) && pressBindings.Any(binding => binding.IsPressed(held, state, KeyCombinationMatchingMode.Any));
                }

                if (pressed == keysPressed)
                    return;

                keysPressed = pressed;

                if (pressed)
                    cursor.Expand();
                else
                    cursor.Contract();
            }

            private KeyCombination[] readPressBindings(IRitsuPressableCursor cursor)
            {
                var osu = rulesets.GetRuleset(@"osu")!;
                var actions = cursor.PressActions;

                var bindings = realm.Run(r => r.All<RealmKeyBinding>()
                                                .Where(b => b.RulesetName == osu.ShortName && b.Variant == 0)
                                                .AsEnumerable()
                                                .Where(b => actions.Contains(b.ActionInt))
                                                .Select(b => b.KeyCombination)
                                                .ToArray());

                // Bindings are stored when the ruleset is first set up; until then its defaults apply, as in gameplay.
                if (bindings.Length == 0)
                {
                    bindings = osu.CreateInstance().GetDefaultKeyBindings()
                                  .Where(b => actions.Contains(Convert.ToInt32(b.Action)))
                                  .Select(b => b.KeyCombination)
                                  .ToArray();
                }

                // Only keys: a click on the workshop's own controls over this view must not press the cursor.
                return bindings.Where(b => !b.Keys.Any(k => k >= InputKey.FirstMouseButton)).ToArray();
            }

            // Positional input reaches this view only for the cursor, so hovering is read from the mouse position.
            private bool mouseOver()
            {
                var mouse = GetContainingInputManager()?.CurrentState.Mouse;
                return mouse?.IsPositionValid == true && ScreenSpaceDrawQuad.Contains(mouse.Position);
            }
        }

        private class SimulationBeatmap : WorkingBeatmap
        {
            public readonly WorkshopSimulationMap Map;

            public SimulationBeatmap(WorkshopSimulationMap map, RulesetInfo ruleset, AudioManager audio)
                : base(createInfo(ruleset), audio)
            {
                Map = map;
            }

            public SimulationBeatmap Copy(AudioManager audio) => new SimulationBeatmap(Map, BeatmapInfo.Ruleset, audio);

            private static BeatmapInfo createInfo(RulesetInfo ruleset)
            {
                var info = new BeatmapInfo(ruleset, new BeatmapDifficulty(), new BeatmapMetadata { Title = "Skin Workshop simulation" });
                info.BeatmapSet = new BeatmapSetInfo(new[] { info });
                return info;
            }

            protected override IBeatmap GetBeatmap()
            {
                using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Map.Content));
                using var reader = new LineBufferedReader(stream);
                var beatmap = Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
                beatmap.BeatmapInfo.Ruleset = BeatmapInfo.Ruleset;
                return beatmap;
            }

            public override Texture? GetBackground() => null;
            protected override Track GetBeatmapTrack() => GetVirtualTrack();
            protected internal override ISkin? GetSkin() => null;
            public override Stream? GetStream(string storagePath) => null;
        }

        /// <summary>
        /// Runs from zero: up to the still frame and stops there, or on and on while the mouse plays. Going back to the frame rewinds
        /// gameplay like a seek. A still frame plays its object while <see cref="Playing"/>, then goes back to the frame.
        /// </summary>
        private sealed class SimulationClock : IPreviewClock
        {
            private readonly StopwatchClock stopwatch = new StopwatchClock(true);
            private readonly WorkshopSimulationMap map;
            private bool detached;
            private bool playing;
            private double playStart;

            /// <summary>Whether a held still frame plays its object, from its start each time this is set.</summary>
            public bool Playing
            {
                set
                {
                    if (value && !playing)
                        playStart = stopwatch.CurrentTime;

                    playing = value && map.PlayTo > map.PlayFrom;
                }
            }

            public SimulationClock(WorkshopSimulationMap map)
            {
                this.map = map;
            }

            public double CurrentTime
            {
                get
                {
                    if (detached)
                        return 0;

                    switch (map.Mode)
                    {
                        case WorkshopSimulationMode.Still:
                            if (playing)
                                return map.PlayFrom + (stopwatch.CurrentTime - playStart) % (map.PlayTo - map.PlayFrom);

                            return System.Math.Min(stopwatch.CurrentTime, map.Time);

                        default:
                            return stopwatch.CurrentTime;
                    }
                }
            }

            /// <summary>Whether the still frame is reached; the mouse never has one to wait for.</summary>
            public bool Held => detached || map.Mode != WorkshopSimulationMode.Still || stopwatch.CurrentTime >= map.Time;

            public double Rate => 1;
            public bool IsRunning => !detached && (map.Mode != WorkshopSimulationMode.Still || playing || stopwatch.CurrentTime < map.Time);
            public ChannelAmplitudes CurrentAmplitudes => default;

            public void Detach() => detached = true;
        }
    }
}
