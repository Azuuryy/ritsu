// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using osu.Framework.Audio;
using osu.Framework.Audio.Track;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Collections;
using osu.Framework.Graphics.Textures;
using osu.Framework.Timing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Formats;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.IO;
using osu.Game.Rulesets;
using osu.Game.Skinning;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the gameplay elements drawn with the draft skin, since maps do not always contain what is being retouched. A circle, a
    /// slider and a spinner each hold a still frame reached by autoplay in their own cell, and the skin's cursor follows the mouse in a
    /// fourth. The Sounds category plays a loop across the whole simulation instead, so its sounds can be heard.
    /// This preview builds the skin once; its cells draw with it.
    /// </summary>
    public partial class WorkshopSimulation : WorkshopPreview
    {
        private const float cell_gap = 6;

        public readonly Bindable<WorkshopCategory> Category = new Bindable<WorkshopCategory>();

        /// <summary>The cells, by the element each shows.</summary>
        internal readonly IReadOnlyDictionary<WorkshopCategory, WorkshopPreview> Cells;

        private readonly GridContainer grid;
        private SimulationBeatmap? sounds;

        [Resolved]
        private AudioManager audio { get; set; } = null!;

        protected override string EmptyText => string.Empty;
        protected override bool NeedsSkin => true;
        protected override bool FollowsMouse => Category.Value != WorkshopCategory.Sounds;
        internal override bool PlaybackLoading => base.PlaybackLoading || Cells.Values.Any(cell => cell.PlaybackLoading);

        public WorkshopSimulation()
        {
            var cells = new Dictionary<WorkshopCategory, WorkshopPreview>();

            Drawable cell(WorkshopCategory category, string label)
            {
                var preview = cells[category] = new SimulationCell(category) { RelativeSizeAxes = Axes.Both };

                return new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 6,
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Bottom = 18 },
                            Child = preview,
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.BottomCentre,
                            Origin = Anchor.BottomCentre,
                            Y = -3,
                            Text = label,
                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                            Colour = RitsuCollectionStyle.SecondaryText,
                        },
                    },
                };
            }

            Add(grid = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding(cell_gap),
                RowDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.Absolute, cell_gap), new Dimension() },
                ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.Absolute, cell_gap), new Dimension() },
                Content = new[]
                {
                    new[] { cell(WorkshopCategory.Circles, "Circle"), Empty(), cell(WorkshopCategory.Sliders, "Slider") },
                    new[] { Empty(), Empty(), Empty() },
                    new[] { cell(WorkshopCategory.Spinners, "Spinner"), Empty(), cell(WorkshopCategory.Cursor, "Cursor") },
                },
            });

            Cells = cells;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Category.BindValueChanged(category =>
            {
                grid.Alpha = category.NewValue == WorkshopCategory.Sounds ? 0 : 1;
                UpdateSource();
            }, true);
        }

        protected override WorkingBeatmap? SelectSource(RulesetInfo osu)
            => Category.Value == WorkshopCategory.Sounds ? sounds ??= new SimulationBeatmap(WorkshopSimulationMaps.For(WorkshopCategory.Sounds), osu, audio) : null;

        // Each playback decodes its own copy, so a drawable never shares hit objects with the previous loop.
        protected override WorkingBeatmap CreatePlaybackBeatmap(WorkingBeatmap source) => ((SimulationBeatmap)source).Copy(audio);

        protected override IPreviewClock CreateClock(WorkingBeatmap source) => new SimulationClock(((SimulationBeatmap)source).Map);

        protected override float GetZoom(WorkingBeatmap source) => ((SimulationBeatmap)source).Map.Zoom;

        internal override void Stop()
        {
            foreach (var cell in Cells.Values)
                cell.Stop();

            base.Stop();
        }

        /// <summary>One element, framed in its own cell with the skin of the simulation around it.</summary>
        private partial class SimulationCell : WorkshopPreview
        {
            private readonly WorkshopCategory category;
            private SimulationBeatmap? beatmap;

            [Resolved]
            private AudioManager audio { get; set; } = null!;

            public SimulationCell(WorkshopCategory category)
            {
                this.category = category;
            }

            protected override string EmptyText => string.Empty;
            protected override Colour4 BackgroundColour => RitsuCollectionStyle.Surface;
            protected override bool BuildsOwnSkin => false;

            // The cursor has its own cell; elsewhere it would cover the element.
            protected override bool ShowsAutoplayCursor => false;
            protected override bool FollowsMouse => category == WorkshopCategory.Cursor;

            protected override WorkingBeatmap SelectSource(RulesetInfo osu) => beatmap ??= new SimulationBeatmap(WorkshopSimulationMaps.For(category), osu, audio);
            protected override WorkingBeatmap CreatePlaybackBeatmap(WorkingBeatmap source) => ((SimulationBeatmap)source).Copy(audio);
            protected override IPreviewClock CreateClock(WorkingBeatmap source) => new SimulationClock(((SimulationBeatmap)source).Map);
            protected override float GetZoom(WorkingBeatmap source) => ((SimulationBeatmap)source).Map.Zoom;
            protected override bool UsesAutoplay(WorkingBeatmap source) => ((SimulationBeatmap)source).Map.Mode != WorkshopSimulationMode.Mouse;

            // Hit sounds would cover the map preview; only the Sounds loop is heard.
            protected override bool IsAudible(WorkingBeatmap source) => false;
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
