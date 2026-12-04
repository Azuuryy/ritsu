// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>How a simulation map is played.</summary>
    public enum WorkshopSimulationMode
    {
        /// <summary>
        /// Autoplay runs once up to <see cref="WorkshopSimulationMap.Time"/>, then the frame holds. While the mouse is over the simulation,
        /// the object plays over and over from <see cref="WorkshopSimulationMap.PlayFrom"/> to <see cref="WorkshopSimulationMap.PlayTo"/>.
        /// </summary>
        Still,

        /// <summary>Autoplay restarts every <see cref="WorkshopSimulationMap.Time"/> milliseconds.</summary>
        Loop,

        /// <summary>No autoplay: the skin's cursor follows the mouse over the simulation.</summary>
        Mouse,
    }

    /// <summary>A simulation map: its .osu content, how it is played, how much the playfield is enlarged and what hovering plays.</summary>
    public sealed record WorkshopSimulationMap(string Content, WorkshopSimulationMode Mode, double Time, float Zoom, double PlayFrom = 0, double PlayTo = 0);

    /// <summary>
    /// Ritsu: the maps played by <see cref="WorkshopSimulation"/>, written as .osu content so they go through the usual decoder and
    /// osu! conversion. Positions are around the playfield centre (256, 192), which stays visible once enlarged.
    /// </summary>
    public static class WorkshopSimulationMaps
    {
        // Approach rate 8: objects appear 750 ms before they are hit and are fully faded in 400 ms later.
        private const double first_hit = 1000;

        private const int circle = 1;
        private const int slider = 2;
        private const int new_combo = 4;
        private const int spinner = 8;

        private const int whistle = 2;
        private const int finish = 4;
        private const int clap = 8;

        public static WorkshopSimulationMap For(WorkshopCategory category)
        {
            var objects = new StringBuilder();

            switch (category)
            {
                case WorkshopCategory.Sliders:
                    // Centred, held during the first slide: the ball, the follow circle, the reverse arrow and the ticks ahead.
                    objects.AppendLine(sliderLine(146, 192, first_hit, 220, 2, 0, 0));
                    // Hovering plays it from its fade-in to the end of the return slide (2571 ms) and its fade-out.
                    return map(objects, WorkshopSimulationMode.Still, first_hit + 390, 2.2f, first_hit - 750, 3000);

                case WorkshopCategory.Spinners:
                    // Held well into the spin, with its progress shown.
                    objects.AppendLine(FormattableString.Invariant($"256,192,{first_hit},{spinner | new_combo},0,4400,0:0:0:0:"));
                    return map(objects, WorkshopSimulationMode.Still, 2600, 0.9f, first_hit - 750, 4800);

                case WorkshopCategory.Cursor:
                    // Nothing to hit while the mouse tries the cursor; a player needs one object, far beyond any session.
                    objects.AppendLine(circleLine(256, 192, 1e9, true, 0, 0));
                    return map(objects, WorkshopSimulationMode.Mouse, 0, 4);

                case WorkshopCategory.Sounds:
                    // Each addition, then the soft and drum banks, then a slider with its slide and ticks.
                    objects.AppendLine(circleLine(176, 192, first_hit, true, 0, 0));
                    objects.AppendLine(circleLine(226, 192, 1400, false, whistle, 0));
                    objects.AppendLine(circleLine(276, 192, 1800, false, finish, 0));
                    objects.AppendLine(circleLine(326, 192, 2200, false, clap, 0));
                    objects.AppendLine(circleLine(206, 232, 2600, true, clap, 2));
                    objects.AppendLine(circleLine(306, 232, 3000, false, clap, 3));
                    objects.AppendLine(sliderLine(156, 152, 3400, 200, 1, 0, 2));
                    return map(objects, WorkshopSimulationMode.Loop, 5000, 1.6f);

                default:
                    // One circle, held just before it is hit, with its approach circle close around it.
                    objects.AppendLine(circleLine(256, 192, first_hit, true, 0, 0));
                    // Hovering plays its approach, the hit and its explosion.
                    return map(objects, WorkshopSimulationMode.Still, first_hit - 60, 4.6f, first_hit - 750, first_hit + 700);
            }
        }

        private static string circleLine(int x, int y, double time, bool newCombo, int hitSound, int sampleSet)
            => FormattableString.Invariant($"{x},{y},{time},{circle | (newCombo ? new_combo : 0)},{hitSound},{sampleSet}:0:0:0:");

        private static string sliderLine(int x, int y, double time, int length, int slides, int hitSound, int sampleSet)
        {
            // Every node (head, repeats, tail) gets the same sounds and bank.
            string edgeSounds = string.Join('|', Enumerable.Repeat(hitSound.ToString(CultureInfo.InvariantCulture), slides + 1));
            string edgeSets = string.Join('|', Enumerable.Repeat(FormattableString.Invariant($"{sampleSet}:0"), slides + 1));
            return FormattableString.Invariant($"{x},{y},{time},{slider | new_combo},{hitSound},L|{x + length}:{y},{slides},{length},{edgeSounds},{edgeSets},{sampleSet}:0:0:0:");
        }

        private static WorkshopSimulationMap map(StringBuilder objects, WorkshopSimulationMode mode, double time, float zoom, double playFrom = 0, double playTo = 0)
        {
            string content = string.Join('\n',
                "osu file format v14",
                "",
                "[General]",
                "Mode: 0",
                "SampleSet: Normal",
                "",
                "[Difficulty]",
                "HPDrainRate:5",
                "CircleSize:4",
                "OverallDifficulty:8",
                "ApproachRate:8",
                "SliderMultiplier:1.4",
                "SliderTickRate:2",
                "",
                "[TimingPoints]",
                "0,500,4,1,0,70,1,0",
                "",
                "[HitObjects]",
                objects.ToString());

            return new WorkshopSimulationMap(content, mode, time, zoom, playFrom, playTo);
        }
    }
}
