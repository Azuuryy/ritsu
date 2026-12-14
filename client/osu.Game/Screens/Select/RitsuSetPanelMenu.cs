// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Offline;
using osu.Game.Overlays;
using osu.Game.Rulesets;
using WebCommonStrings = osu.Game.Resources.Localisation.Web.CommonStrings;

namespace osu.Game.Screens.Select
{
    /// <summary>Ritsu: the right-click menu of a beatmap set, the same on the lazer and the stable panels.</summary>
    internal partial class RitsuSetPanelMenu : Component
    {
        [Resolved]
        private BeatmapSetOverlay? beatmapOverlay { get; set; }

        [Resolved]
        private ISongSelect? songSelect { get; set; }

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private osu.Game.LocalPriority.LocalProfileManager? localProfiles { get; set; }

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private ManageCollectionsDialog? manageCollectionsDialog { get; set; }

        public MenuItem[] ForSet(BeatmapSetInfo beatmapSet, bool expanded, Action expand)
        {
            List<MenuItem> items = new List<MenuItem>();

            if (expanded)
            {
                if (songSelect is SoloSongSelect soloSongSelect)
                {
                    // Assume the current set has one of its beatmaps selected since it is expanded.
                    items.Add(new OsuMenuItem(ButtonSystemStrings.Edit.ToSentence(), MenuItemType.Standard, () => soloSongSelect.Edit(soloSongSelect.Beatmap.Value.BeatmapInfo))
                    {
                        Icon = FontAwesome.Solid.PencilAlt
                    });
                    items.Add(new OsuMenuItemSpacer());
                }
            }
            else
            {
                items.Add(new OsuMenuItem(WebCommonStrings.ButtonsExpand.ToSentence(), MenuItemType.Highlighted, expand));
                items.Add(new OsuMenuItemSpacer());
            }

            // osu!local: never give PP on local profiles for any difficulty of this set (instead of Ritsu's own item).
            if (localProfiles != null)
            {
                items.Add(osu.Game.LocalPriority.LocalPerformanceExclusions.CreateBeatmapSetMenuItem(localProfiles, beatmapSet));
                items.Add(new OsuMenuItemSpacer());
            }

            if (beatmapSet.OnlineID > 0)
            {
                items.Add(new OsuMenuItem(CommonStrings.Details, MenuItemType.Standard, () => beatmapOverlay?.FetchAndShowBeatmapSet(beatmapSet.OnlineID)));

                // ritsu: el link de la API offline apunta a offline.invalid; solo se copia el de osu!.
                if (beatmapSet.GetOfficialOnlineURL(ruleset.Value) is string osuUrl)
                    items.Add(new OsuMenuItem(CommonStrings.CopyLink, MenuItemType.Standard, () => game?.CopyToClipboard(osuUrl)));

                items.Add(new OsuMenuItemSpacer());
            }

            // torii: mandar la cancion del set a mapperatorinator. cualquier diff
            // sirve como fuente, el audio es del set. para sets ya generados con
            // la IA el mismo helper devuelve el submenu de regenerar/nueva diff.
            if (beatmapSet.Beatmaps.FirstOrDefault() is BeatmapInfo sourceBeatmap && songSelect is SoloSongSelect solo)
            {
                items.AddRange(solo.CreateMapperatorinatorMenuItems(sourceBeatmap));
                items.Add(new OsuMenuItemSpacer());
            }

            if (manageCollectionsDialog != null)
                items.Add(new OsuMenuItem(CommonStrings.Collections, MenuItemType.Standard,
                    () => manageCollectionsDialog.ShowForSet(beatmapSet, (songSelect as SongSelect)?.Beatmap.Value.BeatmapInfo)));

            if (beatmapSet.Beatmaps.Any(b => b.Hidden))
                items.Add(new OsuMenuItem(SongSelectStrings.RestoreAllHidden, MenuItemType.Standard, () => songSelect?.RestoreAllHidden(beatmapSet)));

            items.Add(new OsuMenuItem(CommonStrings.DeleteWithConfirmation, MenuItemType.Destructive, () => songSelect?.Delete(beatmapSet)));

            return items.ToArray();
        }
    }
}
