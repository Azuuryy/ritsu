// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Localisation;
using osu.Game.LocalPriority;
using osu.Game.Overlays.Dialog;
using osu.Game.Scoring;

namespace osu.Game.Screens.Select
{
    public partial class LocalScoreDeleteDialog : DeletionDialog
    {
        private readonly ScoreInfo score;

        public LocalScoreDeleteDialog(ScoreInfo score)
        {
            this.score = score;
        }

        [BackgroundDependencyLoader]
        private void load(ScoreManager scoreManager, LocalProfileManager? localProfiles)
        {
            BodyText = LocalisableString.Interpolate($"{score.User} ({score.DisplayAccuracy}, {score.Rank.GetLocalisableDescription()})");

            if (localProfiles == null)
            {
                DangerousAction = () => scoreManager.Delete(score);
                return;
            }

            if (!localProfiles.CanDeleteLeaderboardScore(score.ID))
                HeaderText = @"Remove score from this profile?";

            DangerousAction = () => localProfiles.DeleteScoreShowingChange(score, () => localProfiles.RemoveLeaderboardScore(score));
        }
    }
}
