// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.Allocation;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Library;
using osu.Game.Offline;
using osu.Game.Online.API;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens;
using osu.Game.Screens.Select;

namespace osu.Game
{
    public partial class OsuGame
    {
        private readonly RitsuBeatmapQueue ritsuQueue = new RitsuBeatmapQueue();

        internal void QueueRitsuBeatmap(BeatmapInfo beatmap) => ritsuQueue.Add(beatmap);

        internal bool ApplyRitsuCollectionMods(Guid collectionId, string hash)
        {
            var saved = Dependencies.Get<RitsuLibrary>().GetCollectionMods(collectionId, hash);
            if (saved == null)
                return false;

            if (Ruleset.Disabled || SelectedMods.Disabled)
            {
                postRitsuNotice("Collection mods were not restored: mods cannot be changed here.");
                return false;
            }

            var ruleset = RulesetStore.GetRuleset(saved.Ruleset);
            var mods = ruleset == null ? null : readRitsuMods(ruleset, saved.Mods);
            if (ruleset == null || mods == null)
            {
                postRitsuNotice($"Collection mods were not restored: {describeUnavailableMods(ruleset, saved)}.");
                return false;
            }

            Ruleset.Value = ruleset;
            SelectedMods.Value = mods;
            return true;
        }

        private static string describeUnavailableMods(RulesetInfo? ruleset, RitsuCollectionMods saved)
        {
            if (ruleset == null)
                return $"the {saved.Ruleset} ruleset is not installed";

            try
            {
                var instance = ruleset.CreateInstance();
                string[] unknown = JsonConvert.DeserializeObject<APIMod[]>(saved.Mods)!
                                              .Where(m => instance.CreateModFromAcronym(m.Acronym) == null)
                                              .Select(m => m.Acronym)
                                              .ToArray();

                if (unknown.Length > 0)
                    return $"{string.Join(", ", unknown)} unavailable";
            }
            catch (JsonException)
            {
            }

            return "the saved mods are not valid";
        }

        internal Mod[]? GetRitsuCollectionMods(Guid collectionId, string hash)
        {
            var saved = Dependencies.Get<RitsuLibrary>().GetCollectionMods(collectionId, hash);
            var ruleset = saved == null ? null : RulesetStore.GetRuleset(saved.Ruleset);
            return saved == null || ruleset == null ? null : readRitsuMods(ruleset, saved.Mods);
        }

        internal void GoToRitsuCollectionBeatmap(Guid collectionId, BeatmapInfo map)
        {
            ApplyRitsuCollectionMods(collectionId, map.MD5Hash);
            GoToRitsuBeatmap(map);
        }

        internal void CaptureRitsuCollectionMods(Guid collectionId, System.Collections.Generic.IEnumerable<string> hashes, bool noMod = false)
        {
            var library = Dependencies.Get<RitsuLibrary>();
            string? mods = noMod ? "[]" : SelectedMods.Value.Any(m => m.Type != ModType.System)
                ? JsonConvert.SerializeObject(SelectedMods.Value.Where(m => m.Type != ModType.System).Select(m => new APIMod(m)))
                : null;
            foreach (string hash in hashes.Where(h => !string.IsNullOrEmpty(h)))
                library.SaveCollectionMods(collectionId, hash, Ruleset.Value.ShortName, mods);
        }

        internal RitsuBeatmapQueue RitsuQueue => ritsuQueue;

        /// <summary>
        /// Adds installed difficulties to the end of the play queue, in order, and says how many were added.
        /// </summary>
        internal void AddToRitsuQueue(System.Collections.Generic.IEnumerable<string> hashes)
        {
            int added = hashes.Select(ResolveRitsuQueueBeatmap).Count(map => map != null && ritsuQueue.Add(map));
            postRitsuNotice(added == 0
                ? "These difficulties are already in the play queue or not in this library."
                : $"Added {added} {(added == 1 ? "difficulty" : "difficulties")} to the play queue.");
        }

        /// <summary>
        /// Shows a difficulty in Song Select, from any screen.
        /// </summary>
        internal void GoToRitsuBeatmap(BeatmapInfo map) => PresentBeatmap(map.BeatmapSet!, candidate => candidate.ID == map.ID);

        /// <summary>
        /// Starts playing a difficulty from Song Select. From another screen, the difficulty is only shown in Song Select.
        /// </summary>
        internal void PlayRitsuBeatmapNow(BeatmapInfo map)
        {
            if (ScreenStack.CurrentScreen is SongSelect select && select.IsCurrentScreen())
                select.StartQueuedBeatmap(map);
            else
                GoToRitsuBeatmap(map);
        }

        internal BeatmapInfo? ResolveRitsuQueueBeatmap(string hash)
        {
            var map = BeatmapManager.QueryBeatmap(b => b.MD5Hash == hash && !b.Hidden);
            return RitsuBeatmapQueue.IsAvailable(map) ? map : null;
        }

        internal WorkingBeatmap GetRitsuQueueWorkingBeatmap(BeatmapInfo map) => BeatmapManager.GetWorkingBeatmap(map);

        /// <summary>
        /// Selects a queued difficulty in Song Select. It stays in the queue.
        /// </summary>
        internal void SelectRitsuQueueItem(SongSelect select, string hash)
        {
            var map = ResolveRitsuQueueBeatmap(hash);
            if (map != null)
                select.SelectQueuedBeatmap(map);
            else
                postRitsuNotice("This queued difficulty is unavailable.");
        }

        /// <summary>
        /// Takes a queued difficulty out of the queue and plays it now.
        /// </summary>
        internal void PlayRitsuQueueItemNow(SongSelect select, string hash)
        {
            var map = ResolveRitsuQueueBeatmap(hash);
            if (map == null)
            {
                postRitsuNotice("This queued difficulty is unavailable.");
                return;
            }

            ritsuQueue.Take(hash);
            select.StartQueuedBeatmap(map);
        }

        internal void SelectNextRitsuQueueItem(SongSelect select)
        {
            if (!ritsuQueue.SelectNext(ResolveRitsuQueueBeatmap, select.SelectQueuedBeatmap))
                postRitsuNotice("No queued difficulties are available in this library.");
        }

        internal void QueueRitsuBeatmapNext(BeatmapInfo beatmap) => ritsuQueue.AddNext(beatmap);

        /// <summary>
        /// Adds the selected difficulty to the play queue from a shortcut, and says what happened.
        /// </summary>
        internal void AddSelectionToRitsuQueue(BeatmapInfo beatmap, bool next)
        {
            string name = $"{beatmap.Metadata.Title} [{beatmap.DifficultyName}]";

            if (!RitsuBeatmapQueue.IsAvailable(beatmap))
                postRitsuNotice("This difficulty can't be queued.");
            else if (next)
                postRitsuNotice(ritsuQueue.AddNext(beatmap) ? $"{name} plays next." : $"{name} already plays next.");
            else
                postRitsuNotice(ritsuQueue.Add(beatmap) ? $"Added {name} to the play queue." : $"{name} is already in the play queue.");
        }

        /// <summary>
        /// Plays the queue: the first difficulty starts now, and each play of a queued difficulty selects the next one.
        /// </summary>
        internal void StartRitsuQueue(SongSelect select)
        {
            if (!ritsuQueue.Start(ResolveRitsuQueueBeatmap, select.StartQueuedBeatmap))
                postRitsuNotice("No queued difficulties are available in this library.");
        }

        /// <summary>
        /// Called when Song Select is shown again after a play: selects the next difficulty of a running queue.
        /// </summary>
        internal void AdvanceRitsuQueueAfterPlay(SongSelect select, BeatmapInfo? played)
        {
            if (!ritsuQueue.ShouldAdvanceAfterPlaying(played))
                return;

            if (ritsuQueue.SelectNext(ResolveRitsuQueueBeatmap, select.SelectQueuedBeatmap))
                postRitsuNotice($"Up next from the queue: {select.BeatmapForQueue.Value.BeatmapInfo.Metadata.Title} [{select.BeatmapForQueue.Value.BeatmapInfo.DifficultyName}]. Press Enter to play.");
            else
                postRitsuNotice("Play queue finished.");
        }

        private void nextRitsuQueueItem()
        {
            withRitsuSongSelect(SelectNextRitsuQueueItem);
        }
    }
}
