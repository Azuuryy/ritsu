// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.ComponentModel;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Game.Graphics;
using osu.Game.Rulesets;

namespace osu.Game.Overlays.RitsuRanked
{
    public enum RitsuRankedTab
    {
        [Description("players")]
        Players,

        [Description("my scores")]
        MyScores,

        [Description("beatmaps")]
        Beatmaps,
    }

    public partial class RitsuRankedHeader : TabControlOverlayHeader<RitsuRankedTab>
    {
        public Bindable<RulesetInfo> Ruleset => rulesetSelector.Current;

        internal RitsuRankedProfileStrip Strip { get; private set; } = null!;

        private OverlayRulesetSelector rulesetSelector = null!;

        protected override OverlayTitle CreateTitle() => new RitsuRankedTitle();

        protected override Drawable CreateTabControlContent() => rulesetSelector = new OverlayRulesetSelector();

        protected override Drawable CreateContent() => Strip = new RitsuRankedProfileStrip();

        protected override Drawable CreateBackground() => new OverlayHeaderBackground("Headers/rankings");

        private partial class RitsuRankedTitle : OverlayTitle
        {
            public RitsuRankedTitle()
            {
                Title = "ranked";
                Description = "Ritsu's private ranking";
                Icon = OsuIcon.Ranking;
            }
        }
    }
}
