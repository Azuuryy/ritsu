// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using osu.Framework.Bindables;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.Online.Leaderboards;
using osu.Game.Screens.Select;
using osu.Game.Screens.Play.Leaderboards;
using osu.Game.Screens.Select.Filter;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: the settings of the Interface Workshop's preview (part 2b). It starts from the game's settings, follows them for what Song
    /// Select lets the player change, and reads and writes no file: sorting or grouping in the preview leaves the game as it was.
    /// </summary>
    public class WorkshopPreviewConfig : OsuConfigManager
    {
        // Held so that the game's changes keep arriving.
        private readonly List<IUnbindable> followed = new List<IUnbindable>();

        private readonly OsuConfigManager game;

        public WorkshopPreviewConfig(Storage storage, OsuConfigManager game)
            : base(storage)
        {
            this.game = game;
            CopyValuesFrom(game);

            follow<SortMode>(OsuSetting.SongSelectSortingMode);
            follow<GroupMode>(OsuSetting.SongSelectGroupMode);
            follow<string>(OsuSetting.SongSelectCollectionFilter);
            follow<bool>(OsuSetting.ShowConvertedBeatmaps);
            follow<BeatmapDetailTab>(OsuSetting.BeatmapDetailTab);
            follow<bool>(OsuSetting.BeatmapDetailModsFilter);
            follow<BeatmapLeaderboardScope>(OsuSetting.RitsuLeaderboardScope);
            follow<LeaderboardSortMode>(OsuSetting.BeatmapLeaderboardSortMode);

            // An applied interface set holds these in memory only.
            follow<bool>(OsuSetting.ToriiLegacyFooterUseSkin);
            follow<bool>(OsuSetting.ToriiLegacySongSelectFooter);
        }

        private void follow<T>(OsuSetting setting)
        {
            var source = game.GetBindable<T>(setting);
            source.BindValueChanged(value => SetValue(setting, value.NewValue), true);
            followed.Add(source);
        }

        // No file: the game may be writing its own while the preview loads.
        protected override string Filename => string.Empty;

        protected override bool PerformSave() => true;

        protected override void Dispose(bool isDisposing)
        {
            foreach (var bindable in followed)
                bindable.UnbindAll();

            base.Dispose(isDisposing);
        }
    }
}
