// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using System.Threading.Tasks;
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Game.IO;
using osu.Game.Localisation;
using osu.Game.Overlays.Settings.Sections.Maintenance;
using osu.Game.Overlays.Settings.Sections.Torii;
using osu.Game.Screens;
using osu.Game.Screens.Import;
using osu.Game.Utils;

namespace osu.Game.Overlays.Settings.Sections.General
{
    /// <summary>
    /// The player's data folders and file imports.
    /// </summary>
    public partial class InstallationSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Data folders";

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        private ISystemFileSelector? selector;

        [BackgroundDependencyLoader]
        private void load(Storage storage, OsuGameBase gameBase, GameHost host, IPerformFromScreenRunner? performer)
        {
            if (RuntimeInfo.IsDesktop)
            {
                Add(new SettingsButtonV2
                {
                    Text = GeneralSettingsStrings.OpenOsuFolder,
                    Keywords = new[] { @"logs", @"files", @"access", "directory" },
                    Action = () => storage.PresentExternally(),
                });
            }

            if (RuntimeInfo.IsDesktop && !Offline.RitsuOffline.Enabled)
            {
                Add(new DangerousSettingsButtonV2
                {
                    Text = GeneralSettingsStrings.ChangeFolderLocation,
                    Action = () => game?.PerformFromScreen(menu => menu.Push(new MigrationSelectScreen()))
                });

                // This is a temporary stand-in until we have a setup for `SettingsItemV2` which can handle buttons.
                Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = SettingsPanel.CONTENT_PADDING,
                    Children = new Drawable[]
                    {
                        new SettingsNote
                        {
                            RelativeSizeAxes = Axes.X,
                            Margin = new MarginPadding { Top = -SettingsSection.ITEM_SPACING_V2 },
                            Current =
                            {
                                Value = new SettingsNote.Data(GeneralSettingsStrings.ChangeFolderLocationTooltip, SettingsNote.Type.Informational)
                            }
                        }
                    }
                });
            }

            Add(new SettingsButtonV2
            {
                Text = ToriiSettingsStrings.ManageDataSource,
                TooltipText = (storage as OsuStorage)?.CustomStoragePath is string customPath && !string.IsNullOrEmpty(customPath)
                    ? ToriiSettingsStrings.CurrentModeLinked(customPath)
                    : ToriiSettingsStrings.CurrentModePortable,
                Keywords = new[] { "torii", "lazer", "storage", "folder", "maps", "skins", "scores", "portable", "data" },
                Action = () => game?.PerformFromScreen(menu => menu.Push(new ToriiLazerDataSelectScreen())),
            });

            if ((selector = host.CreateSystemFileSelector(gameBase.HandledExtensions.ToArray())) != null)
                selector.Selected += f => Task.Run(() => gameBase.Import(f.FullName));

            Add(new SettingsButtonV2
            {
                Text = DebugSettingsStrings.ImportFiles,
                Action = () =>
                {
                    if (selector != null)
                    {
                        selector.Present();
                        return;
                    }

                    // The system's own file window first; the in-game browser when the system cannot show one.
                    RitsuNativeFileDialog.ChooseFiles(host, "osu! files", gameBase.HandledExtensions,
                        paths => Task.Run(() => gameBase.Import(paths)),
                        () => performer?.PerformFromScreen(menu => menu.Push(new FileImportScreen())));
                },
            });
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            selector?.Dispose();
        }
    }
}
