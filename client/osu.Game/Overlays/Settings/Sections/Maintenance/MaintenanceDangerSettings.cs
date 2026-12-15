// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Localisation;
using osu.Game.Overlays.Notifications;
using osu.Game.Rulesets.Mods;
using osu.Game.Scoring;
using osu.Game.Skinning;

namespace osu.Game.Overlays.Settings.Sections.Maintenance
{
    /// <summary>
    /// Every mass deletion of the game, each behind its confirmation.
    /// </summary>
    public partial class MaintenanceDangerSettings : DangerZoneSubsection
    {
        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private INotificationOverlay? notificationOverlay { get; set; }

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        [BackgroundDependencyLoader]
        private void load(BeatmapManager beatmaps, SkinManager skins, ScoreManager scores)
        {
            addDeletion(MaintenanceSettingsStrings.DeleteAllBeatmaps, DeleteConfirmationContentStrings.Beatmaps, () => beatmaps.Delete());
            addDeletion(MaintenanceSettingsStrings.DeleteAllBeatmapVideos, DeleteConfirmationContentStrings.BeatmapVideos, () => beatmaps.DeleteAllVideos());
            addDeletion(MaintenanceSettingsStrings.ResetAllOffsets, DeleteConfirmationContentStrings.Offsets, () => beatmaps.ResetAllOffsets());
            addDeletion(MaintenanceSettingsStrings.DeleteAllSkins, DeleteConfirmationContentStrings.Skins, () => skins.Delete());
            addDeletion(MaintenanceSettingsStrings.DeleteAllScores, DeleteConfirmationContentStrings.Scores, () => scores.Delete());

            Add(new DangerousSettingsButtonV2
            {
                Text = MaintenanceSettingsStrings.DeleteAllCollections,
                Action = () => dialogOverlay?.Push(new MassDeleteConfirmationDialog(deleteAllCollections, DeleteConfirmationContentStrings.Collections)),
            });

            DangerousSettingsButtonV2 deletePresets = null!;
            Add(deletePresets = new DangerousSettingsButtonV2
            {
                Text = MaintenanceSettingsStrings.DeleteAllModPresets,
                Action = () => dialogOverlay?.Push(new MassDeleteConfirmationDialog(() =>
                {
                    deletePresets.Enabled.Value = false;
                    Task.Run(deleteAllModPresets).ContinueWith(t => Schedule(() =>
                    {
                        deletePresets.Enabled.Value = true;
                        onAllModPresetsDeleted(t);
                    }));
                }, DeleteConfirmationContentStrings.ModPresets)),
            });
        }

        private void addDeletion(LocalisableString text, LocalisableString confirmation, Action delete)
        {
            DangerousSettingsButtonV2 button = null!;
            Add(button = new DangerousSettingsButtonV2
            {
                Text = text,
                Action = () => dialogOverlay?.Push(new MassDeleteConfirmationDialog(() =>
                {
                    button.Enabled.Value = false;
                    Task.Run(delete).ContinueWith(_ => Schedule(() => button.Enabled.Value = true));
                }, confirmation)),
            });
        }

        private void deleteAllCollections()
        {
            bool anyDeleted = realm.Write(r =>
            {
                if (r.All<BeatmapCollection>().Any())
                {
                    r.RemoveAll<BeatmapCollection>();
                    return true;
                }

                return false;
            });

            notificationOverlay?.Post(new ProgressCompletionNotification { Text = anyDeleted ? MaintenanceSettingsStrings.DeletedAllCollections : MaintenanceSettingsStrings.NoCollectionsFoundToDelete });
        }

        private bool deleteAllModPresets() =>
            realm.Write(r =>
            {
                bool anyDeleted = false;

                foreach (var preset in r.All<ModPreset>())
                {
                    anyDeleted |= !preset.DeletePending;
                    preset.DeletePending = true;
                }

                return anyDeleted;
            });

        private void onAllModPresetsDeleted(Task<bool> deletionTask)
        {
            if (deletionTask.IsCompletedSuccessfully)
                notificationOverlay?.Post(new ProgressCompletionNotification { Text = deletionTask.GetResultSafely() ? MaintenanceSettingsStrings.DeletedAllModPresets : MaintenanceSettingsStrings.NoModPresetsFoundToDelete });
            else if (deletionTask.IsFaulted)
                Logger.Error(deletionTask.Exception, "Failed to delete all mod presets");
        }
    }
}
