// Adapted from Modosu (Azuuryy), derived from MOsu (p-720), GPL-3.0.
// See LICENCE-Modosu.txt in the distribution.
using osu.Game.Graphics;
using osu.Framework.Graphics.Sprites;
using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Framework.Statistics;
using osu.Game.Configuration;
using osu.Game.Offline;
using osu.Game.Overlays.Settings;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Screens.Play;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Osu.Mods
{
    public class OsuModMissChallenge : ModFailCondition, IApplicableToPlayer, IModosuMod
    {
        public override string Name => "Miss Challenge";
        public override IconUsage? Icon => OsuIcon.ModMissChallenge;
        public override string Acronym => "MC";
        public override LocalisableString Description => "Fail if the miss limit is exceeded.";
        public override ModType Type => ModType.DifficultyIncrease;
        public override bool Ranked => false;
        public override bool AlwaysValidForSubmission => false;
        public override bool ValidForMultiplayer => false;
        public override bool ValidForMultiplayerAsFreeMod => false;
        public override Type[] IncompatibleMods => base.IncompatibleMods.Concat(new[] { typeof(ModPerfect) }).ToArray();

        [SettingSource("Use best local score", "Use the active profile's best miss count for this map and matching mods.")]
        public BindableBool UseBestLocalScore { get; } = new BindableBool();

        [SettingSource("Max misses", "Fail once the miss count exceeds this limit.", SettingControlType = typeof(MissLimitSlider))]
        public BindableInt MaxMisses { get; } = new BindableInt(10) { MinValue = 1, MaxValue = 100, Default = 10 };

        private int missCount;
        private int? preparedMissLimit;

        public override IEnumerable<(LocalisableString setting, LocalisableString value)> SettingDescription
        {
            get
            {
                if (UseBestLocalScore.Value) yield return ("Use best local score", "On");
                if (!MaxMisses.IsDefault) yield return ("Max misses", MaxMisses.Value.ToString());
                if (!Restart.IsDefault) yield return ("Restart on fail", "On");
            }
        }

        public void PrepareForPlayer(Player player)
        {
            preparedMissLimit = null;
            if (!UseBestLocalScore.Value || player.Dependencies.Get(typeof(RitsuProfileManager)) is not RitsuProfileManager profiles)
                return;

            using var measurement = FrameProfileCapture.Measure("MissChallenge.ResolveBestLocalScore");
            var scores = profiles.GetScores(profiles.ActiveProfileId, player.Ruleset.Value.ShortName, player.Beatmap.Value.BeatmapInfo.Hash);
            preparedMissLimit = FindBestMissCount(scores, player.Mods.Value);
        }

        public void ApplyToPlayer(Player player)
        {
            if (preparedMissLimit is int limit)
                MaxMisses.Value = Math.Clamp(limit, MaxMisses.MinValue, MaxMisses.MaxValue);
        }

        internal static int? FindBestMissCount(IEnumerable<ScoreInfo> scores, IEnumerable<Mod> mods)
        {
            static string modKey(Mod mod)
            {
                if (mod is ModRateAdjust rate)
                    return $"{mod.GetType().Name}:{rate.SpeedChange.Value:F2}";
                if (mod is OsuModDifficultyAdjust difficulty)
                {
                    var parts = new List<string> { mod.GetType().Name };
                    if (!difficulty.CircleSize.IsDefault) parts.Add($"CS:{difficulty.CircleSize.Value:F1}");
                    if (!difficulty.ApproachRate.IsDefault) parts.Add($"AR:{difficulty.ApproachRate.Value:F1}");
                    return string.Join(",", parts);
                }
                return mod.GetType().Name;
            }

            static string[] keys(IEnumerable<Mod> mods) => mods.Where(m => m is not OsuModMissChallenge && m is not ModNoFail).Select(modKey).OrderBy(k => k).ToArray();

            var activeMods = keys(mods);
            int? best = null;
            foreach (var score in scores)
            {
                if (!keys(score.Mods).SequenceEqual(activeMods))
                    continue;

                int misses = score.Statistics.GetValueOrDefault(HitResult.Miss, int.MaxValue);
                best = best.HasValue ? Math.Min(best.Value, misses) : misses;
            }

            return best;
        }

        protected override bool FailCondition(HealthProcessor healthProcessor, JudgementResult result)
            => result.Type == HitResult.Miss && ++missCount > MaxMisses.Value;

        public override void ResetSettingsToDefaults()
        {
            base.ResetSettingsToDefaults();
            missCount = 0;
            preparedMissLimit = null;
        }
    }

    public partial class MissLimitSlider : SettingsSlider<int>
    {
        protected override void LoadComplete()
        {
            base.LoadComplete();
            if (SettingSourceObject is OsuModMissChallenge mod)
                mod.UseBestLocalScore.BindValueChanged(e => { if (e.NewValue) Hide(); else Show(); }, true);
        }
    }
}
