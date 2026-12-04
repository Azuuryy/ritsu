// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.IO;
using System.Text;
using osu.Framework.Audio;
using osu.Framework.Audio.Track;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Textures;
using osu.Framework.Timing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Formats;
using osu.Game.IO;
using osu.Game.Rulesets;
using osu.Game.Skinning;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the gameplay elements of the open category drawn with the draft skin, since maps do not always contain what is being
    /// retouched. Circles, sliders and spinners hold a still frame reached by autoplay; the cursor follows the mouse over the simulation;
    /// sounds loop so they can be heard.
    /// </summary>
    public partial class WorkshopSimulation : WorkshopPreview
    {
        public readonly Bindable<WorkshopCategory> Category = new Bindable<WorkshopCategory>();

        private readonly Dictionary<WorkshopCategory, SimulationBeatmap> beatmaps = new Dictionary<WorkshopCategory, SimulationBeatmap>();

        [Resolved]
        private AudioManager audio { get; set; } = null!;

        protected override string EmptyText => "No simulation";

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Category.BindValueChanged(_ => UpdateSource(), true);
        }

        protected override WorkingBeatmap SelectSource(RulesetInfo osu)
        {
            if (!beatmaps.TryGetValue(Category.Value, out var beatmap))
                beatmaps[Category.Value] = beatmap = new SimulationBeatmap(WorkshopSimulationMaps.For(Category.Value), osu, audio);

            return beatmap;
        }

        // Each playback decodes its own copy, so a drawable never shares hit objects with the previous loop.
        protected override WorkingBeatmap CreatePlaybackBeatmap(WorkingBeatmap source)
        {
            var simulation = (SimulationBeatmap)source;
            return new SimulationBeatmap(simulation.Map, simulation.BeatmapInfo.Ruleset, audio);
        }

        protected override IPreviewClock CreateClock(WorkingBeatmap source) => new SimulationClock(((SimulationBeatmap)source).Map);

        protected override bool UsesAutoplay(WorkingBeatmap source) => ((SimulationBeatmap)source).Map.Mode != WorkshopSimulationMode.Mouse;

        protected override bool FollowsMouse => Category.Value == WorkshopCategory.Cursor;

        protected override float GetZoom(WorkingBeatmap source) => ((SimulationBeatmap)source).Map.Zoom;

        // Hit sounds every few seconds would cover the map preview; only the Sounds loop is heard.
        protected override bool IsAudible(WorkingBeatmap source) => Category.Value == WorkshopCategory.Sounds;

        private class SimulationBeatmap : WorkingBeatmap
        {
            public readonly WorkshopSimulationMap Map;

            public SimulationBeatmap(WorkshopSimulationMap map, RulesetInfo ruleset, AudioManager audio)
                : base(createInfo(ruleset), audio)
            {
                Map = map;
            }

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
        /// Runs from zero: up to the still frame and stops there, back to zero at the end of each loop (gameplay rewinds with it like a seek),
        /// or on and on while the mouse plays.
        /// </summary>
        private sealed class SimulationClock : IPreviewClock
        {
            private readonly StopwatchClock stopwatch = new StopwatchClock(true);
            private readonly WorkshopSimulationMap map;
            private bool detached;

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
                            return System.Math.Min(stopwatch.CurrentTime, map.Time);

                        case WorkshopSimulationMode.Loop:
                            return stopwatch.CurrentTime % map.Time;

                        default:
                            return stopwatch.CurrentTime;
                    }
                }
            }

            public double Rate => 1;
            public bool IsRunning => !detached && (map.Mode != WorkshopSimulationMode.Still || stopwatch.CurrentTime < map.Time);
            public ChannelAmplitudes CurrentAmplitudes => default;

            public void Detach() => detached = true;
        }
    }
}
