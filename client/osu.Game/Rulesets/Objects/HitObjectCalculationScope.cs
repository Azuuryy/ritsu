// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;

namespace osu.Game.Rulesets.Objects
{
    /// <summary>
    /// Marks hit objects created on this thread as calculation-only, like rosu-pp's lightweight objects: values which the editor and the
    /// drawables keep in sync through bindings (combo information of nested objects, start time and stack height propagation) are copied
    /// once instead, since a difficulty calculation reads them only after they are final. The resulting values are the same.
    /// Only used while converting beatmaps for Max PP; the objects are never shown or edited.
    /// </summary>
    public readonly struct HitObjectCalculationScope : IDisposable
    {
        [ThreadStatic]
        private static bool active;

        /// <summary>
        /// Whether hit objects on this thread are being created or prepared for a calculation only.
        /// </summary>
        public static bool Active => active;

        private readonly bool previous;
        private readonly bool started;

        private HitObjectCalculationScope(bool previous)
        {
            this.previous = previous;
            started = true;
        }

        public static HitObjectCalculationScope Begin()
        {
            var scope = new HitObjectCalculationScope(active);
            active = true;
            return scope;
        }

        // a default scope (not started) leaves the current state alone.
        public void Dispose()
        {
            if (started)
                active = previous;
        }
    }
}
