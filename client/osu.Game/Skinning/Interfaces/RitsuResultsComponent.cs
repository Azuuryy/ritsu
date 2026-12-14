// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;

namespace osu.Game.Skinning.Interfaces
{
    public enum RitsuResultsComponent
    {
        Beatmap,
        Accuracy,
        Score,
        Difficulty,
        Statistics,
    }

    internal static class RitsuResultsLayout
    {
        public static IReadOnlyList<RitsuResultsComponent> DefaultOrder { get; } = Array.AsReadOnly(Enum.GetValues<RitsuResultsComponent>());

        public static RitsuResultsComponent[] CompleteOrder(IEnumerable<RitsuResultsComponent>? order) =>
            (order ?? DefaultOrder).Where(DefaultOrder.Contains).Concat(DefaultOrder).Distinct().ToArray();
    }
}
