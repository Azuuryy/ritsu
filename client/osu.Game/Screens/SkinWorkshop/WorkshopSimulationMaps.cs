// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>A looping simulation map: its .osu content, how long one loop lasts and how much the playfield is enlarged.</summary>
    public sealed record WorkshopSimulationMap(string Content, double Length, float Zoom);

    /// <summary>
    /// Ritsu: the maps played by <see cref="WorkshopSimulation"/>, written as .osu content so they go through the usual decoder and
    /// osu! conversion. Positions are around the playfield centre (256, 192), which stays visible once enlarged.
    /// </summary>
    public static class WorkshopSimulationMaps
    {
        // Approach rate 8: objects appear 750 ms before they are hit.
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
                    // One slider and back, then a shorter one: the ball, the follow circle, the reverse arrow and the ticks.
                    objects.AppendLine(sliderLine(156, 172, first_hit, 200, 2, 0, 0));
                    objects.AppendLine(sliderLine(206, 232, 2700, 100, 1, whistle, 0));
                    return map(objects, 3800, 1.8f);

                case WorkshopCategory.Spinners:
                    objects.AppendLine(FormattableString.Invariant($"256,192,{first_hit},{spinner | new_combo},0,3400,0:0:0:0:"));
                    return map(objects, 4200, 1);

                case WorkshopCategory.Cursor:
                    // Eight circles around the centre, close together, so the cursor and its trail keep moving.
                    for (int i = 0; i < 8; i++)
                    {
                        double angle = i * Math.PI / 4;
                        int x = 256 + (int)Math.Round(Math.Cos(angle) * 90);
                        int y = 192 + (int)Math.Round(Math.Sin(angle) * 70);
                        objects.AppendLine(circleLine(x, y, 800 + i * 200, i == 0, 0, 0));
                    }

                    return map(objects, 2600, 1.6f);

                case WorkshopCategory.Sounds:
                    // Each addition, then the soft and drum banks, then a slider with its slide and ticks.
                    objects.AppendLine(circleLine(176, 192, first_hit, true, 0, 0));
                    objects.AppendLine(circleLine(226, 192, 1400, false, whistle, 0));
                    objects.AppendLine(circleLine(276, 192, 1800, false, finish, 0));
                    objects.AppendLine(circleLine(326, 192, 2200, false, clap, 0));
                    objects.AppendLine(circleLine(206, 232, 2600, true, clap, 2));
                    objects.AppendLine(circleLine(306, 232, 3000, false, clap, 3));
                    objects.AppendLine(sliderLine(156, 152, 3400, 200, 1, 0, 2));
                    return map(objects, 5000, 1.6f);

                default:
                    // Three circles, each starting a new combo, so the combo colours cycle.
                    objects.AppendLine(circleLine(186, 192, first_hit, true, 0, 0));
                    objects.AppendLine(circleLine(256, 192, 1600, true, 0, 0));
                    objects.AppendLine(circleLine(326, 192, 2200, true, 0, 0));
                    return map(objects, 3200, 2);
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

        private static WorkshopSimulationMap map(StringBuilder objects, double length, float zoom)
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

            return new WorkshopSimulationMap(content, length, zoom);
        }
    }
}
