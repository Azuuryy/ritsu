// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;

namespace osu.Game.Rulesets.UI
{
    /// <summary>
    /// Ritsu: a gameplay cursor the Skin Workshop's cursor view presses itself, with the gameplay keys set in the settings.
    /// </summary>
    public interface IRitsuPressableCursor
    {
        /// <summary>Shows the cursor as pressed (size and colour).</summary>
        void Expand();

        /// <summary>Shows the cursor as released.</summary>
        void Contract();

        /// <summary>The ruleset actions (as stored in key bindings) that press the cursor in gameplay.</summary>
        IReadOnlyCollection<int> PressActions { get; }
    }
}
