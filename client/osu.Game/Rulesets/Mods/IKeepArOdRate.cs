// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Bindables;

namespace osu.Game.Rulesets.Mods
{
    /// <summary>
    /// A rate mod which can optionally keep the approach rate and great hit window as they are at normal speed.
    /// </summary>
    public interface IKeepArOdRate
    {
        BindableBool KeepArAndOd { get; }
    }
}
