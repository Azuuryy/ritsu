// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Bindables;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Osu.Mods
{
    public class OsuModNightcore : ModNightcore<OsuHitObject>, IApplicableToDifficulty, IKeepArOdRate
    {
        [SettingSource(OsuKeepArOd.SETTING_LABEL, OsuKeepArOd.SETTING_DESCRIPTION)]
        public BindableBool KeepArAndOd { get; } = new BindableBool();

        public override bool Ranked => base.Ranked && !KeepArAndOd.Value;

        // After Difficulty Adjust and the other difficulty mods, so their values are the ones kept.
        public int DifficultyAdjustmentOrder => 1;

        public void ApplyToDifficulty(BeatmapDifficulty difficulty)
        {
            if (KeepArAndOd.Value)
                OsuKeepArOd.Apply(difficulty, SpeedChange.Value);
        }
    }
}
