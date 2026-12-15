# Torii user-visible strings: classification (layer 1b)

Status: read-only inventory, nothing edited. Generated from the scan described below. Scope: `.cs` files under `client/osu.Game`, `client/osu.Desktop`, `client/osu.Game.Rulesets.*` (non-test), `client/osu.Android`, `client/osu.iOS`. `obj/` and `bin/` generated files are excluded. Test projects were used only to check for asserted strings.

## Method and counts

- verified: `python extract.py` (scratchpad `waveB/extract.py`) walks the scope above, skips comment-only lines, and finds every C# string literal (`"`, `@"`, `$"`, `u8`) whose body contains `Torii`/`torii`. Result: 359 literal hits; 195 contain capital `Torii` in 75 files; 164 contain only lowercase `torii` in 100 files.
- verified: `grep -rn "Torii" client/osu.Game client/osu.Desktop client/osu.Game.Rulesets.* client/osu.Android client/osu.iOS --include=*.cs` gives 1624 raw lines in 344 files, but that count includes 94 lines in 29 `obj/` generated files (AssemblyInfo `"Torii Team"`, `"Torii Nova"`) and comment lines. The old ~186 literals / 82 files figure is not reproduced by this scan.
- verified: 303 source `.cs` files contain capital `Torii` (1499 lines, excluding obj/bin and Tests). 75 of them have a capital-Torii literal. 228 files have `Torii` only in comments or identifiers (count only; not listed).
- belief: check. Limitation: the literal scan is per line. Multi-line verbatim strings, and literals split across lines, are not covered.
- verified: classified literal counts (capital `Torii`, 195 rows): RENAME 80, KEEP-SERVICE 38, KEEP-UPSTREAM 0, UNSURE 13, NON-UI 64. The brief gave four categories; NON-UI (logs, file and registry names, HTTP headers, asset paths, resource keys, user agent) is a fifth bucket I added so those rows are not forced into a user-visible category. This is a deviation from the brief.
- Each row was checked against its source line (numbered list in scratchpad `waveB/cap_list.txt`). Rows in the UNSURE table are the belief: check items.
- verified: `grep -rn "Torii" client/osu.Game.Tests client/osu.Game.Rulesets.*.Tests` and a fragment search of each RENAME/KEEP-SERVICE/UNSURE literal (text before any `{` placeholder, length 10+) across all `*Tests*` projects. Only one fragment matched, `Torii briefing`, and only in two `AddStep` names in `client/osu.Game.Tests/Visual/Navigation/TestSceneDeathProfiles.cs:50` and `TestSceneDeathScoreFade.cs:162`. Those are step labels, not assertions on the displayed text. Literals shorter than 10 characters (`Torii`, `Torii Admin` is 11 and was checked) were not searched in tests.

## RENAME (80 rows, 34 files)

Count per file:

| file | RENAME count | tests asserting the literal |
|---|---|---|
| client/osu.Game/Localisation/ToriiSettingsStrings.cs | 13 | none found |
| client/osu.Game/Mapperatorinator/MapperatorinatorReadiness.cs | 7 | none found |
| client/osu.Game/Localisation/ToriiWelcomeStrings.cs | 6 | none found |
| client/osu.Desktop/Program.cs | 5 | none found |
| client/osu.Game/Localisation/NotificationsStrings.cs | 5 | none found |
| client/osu.Game/Localisation/WindowsAssociationManagerStrings.cs | 5 | none found |
| client/osu.Game/Mapperatorinator/MapperatorinatorScreen.cs | 4 | none found |
| client/osu.Game/Localisation/StorageErrorDialogStrings.cs | 3 | none found |
| client/osu.Game/Users/Drawables/ToriiClientBadge.cs | 3 | none found |
| client/osu.Game/Configuration/UIThemeOption.cs | 2 | none found |
| client/osu.Game/Localisation/FirstRunSetupOverlayStrings.cs | 2 | none found |
| client/osu.Game/Localisation/GeneralSettingsStrings.cs | 2 | none found |
| client/osu.Game/OsuGameBase.cs | 2 | none found |
| client/osu.Desktop/Updater/VelopackUpdateManager.cs | 1 | none found |
| client/osu.Desktop/Windows/WindowsAssociationManager.cs | 1 | none found |
| client/osu.Game/Graphics/Cursor/MenuCursorStyle.cs | 1 | none found |
| client/osu.Game/Localisation/DialogStrings.cs | 1 | none found |
| client/osu.Game/Localisation/FirstRunSetupBeatmapScreenStrings.cs | 1 | none found |
| client/osu.Game/Localisation/GraphicsSettingsStrings.cs | 1 | none found |
| client/osu.Game/Localisation/LayoutSettingsStrings.cs | 1 | none found |
| client/osu.Game/Localisation/MaintenanceSettingsStrings.cs | 1 | none found |
| client/osu.Game/Localisation/SettingsStrings.cs | 1 | none found |
| client/osu.Game/Mapperatorinator/MapperatorinatorRunner.cs | 1 | none found |
| client/osu.Game/OsuGame.cs | 1 | none found |
| client/osu.Game/Overlays/FirstRunSetup/ToriiFirstRunFlow.cs | 1 | none found |
| client/osu.Game/Overlays/FirstRunSetupOverlay.cs | 1 | none found |
| client/osu.Game/Overlays/Profile/RitsuLocalProfileHeader.cs | 1 | none found |
| client/osu.Game/Overlays/Settings/Sections/Torii/ToriiGameplaySettings.cs | 1 | none found |
| client/osu.Game/Overlays/Settings/Sections/Torii/ToriiLazerDataSelectScreen.cs | 1 | none found |
| client/osu.Game/Overlays/Settings/Sections/ToriiSection.cs | 1 | none found |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulsePopover.cs | 1 | none found |
| client/osu.Game/Overlays/ToriiBriefing/DifficultyRecalcOverlay.cs | 1 | none found |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs | 1 | none found |
| client/osu.Game/Screens/Menu/CustomRulesetsBlockedDialog.cs | 1 | none found |

Rows:

| file:line | literal | reason |
|---|---|---|
| client/osu.Game/OsuGame.cs:2541 | `Torii now opens with a new glass look. We moved your old default over to it. Prefer the classic s...` | app notice or app name |
| client/osu.Game/OsuGameBase.cs:82 | `Torii Nova (development)` | app notice or app name |
| client/osu.Game/OsuGameBase.cs:84 | `Torii Nova` | app notice or app name |
| client/osu.Game/Configuration/UIThemeOption.cs:47 | `Torii` | theme option label |
| client/osu.Game/Configuration/UIThemeOption.cs:60 | `Torii Legacy` | theme option label |
| client/osu.Game/Graphics/Cursor/MenuCursorStyle.cs:53 | `Torii cursor` | cursor style label |
| client/osu.Game/Localisation/DialogStrings.cs:70 | `Are you sure you want to exit Torii?` | app dialog or setup text |
| client/osu.Game/Localisation/FirstRunSetupBeatmapScreenStrings.cs:20 | `""Beatmaps"" are what we call sets of playable levels. Torii doesn't come with any beatmaps pre-l...` | app dialog or setup text |
| client/osu.Game/Localisation/FirstRunSetupOverlayStrings.cs:31 | `Set up Torii to suit you` | app dialog or setup text |
| client/osu.Game/Localisation/FirstRunSetupOverlayStrings.cs:50 | `The size of the Torii user interface can be adjusted to your liking.` | app dialog or setup text |
| client/osu.Game/Localisation/GeneralSettingsStrings.cs:65 | `Open Torii folder` | app dialog or setup text |
| client/osu.Game/Localisation/GeneralSettingsStrings.cs:90 | `Learn more about Torii` | app name; link is osu! wiki |
| client/osu.Game/Localisation/GraphicsSettingsStrings.cs:160 | `Minimise Torii when switching to another app` | app settings or notice |
| client/osu.Game/Localisation/LayoutSettingsStrings.cs:20 | `Torii is running in exclusive fullscreen, guaranteeing low latency!` | app settings or notice |
| client/osu.Game/Localisation/MaintenanceSettingsStrings.cs:45 | `The target directory already seems to have a Torii install. Use that data instead? Torii will res...` | local install folder text |
| client/osu.Game/Localisation/NotificationsStrings.cs:161 | `Connection to online services was interrupted. Torii will be operating with limited functionality.` | app status or update notice |
| client/osu.Game/Localisation/NotificationsStrings.cs:206 | `A newer release of Torii has been found ({0} → {1}).` | app status or update notice |
| client/osu.Game/Localisation/NotificationsStrings.cs:216 | `Check with your package manager / provider to bring Torii up-to-date!` | app status or update notice |
| client/osu.Game/Localisation/NotificationsStrings.cs:246 | `Running Torii as {0} does not improve performance, may break integrations and poses a security ri...` | app status or update notice |
| client/osu.Game/Localisation/NotificationsStrings.cs:251 | `On macOS, installing Torii to a directory other than /Applications or {0}/Applications can cause ...` | app status or update notice |
| client/osu.Game/Localisation/SettingsStrings.cs:20 | `change the way Torii behaves` | settings or error dialog text |
| client/osu.Game/Localisation/StorageErrorDialogStrings.cs:15 | `Torii storage error` | settings or error dialog text |
| client/osu.Game/Localisation/StorageErrorDialogStrings.cs:20 | `The specified Torii data location (""{0}"") is not accessible. If it is on external storage, plea...` | settings or error dialog text |
| client/osu.Game/Localisation/StorageErrorDialogStrings.cs:25 | `The specified Torii data location (""{0}"") is empty. If you have moved the files, please close T...` | settings or error dialog text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:12 | `Torii data source` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:14 | `Welcome to Torii` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:16 | `We found your osu!lazer folder on this computer. Import it and Torii opens with all your beatmaps...` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:18 | `From then on Torii and osu!lazer share that folder, so a beatmap you download in one is already w...` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:22 | `We could not find an osu!lazer folder automatically. You can point Torii at one yourself, or just...` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:42 | `You can change this later from Settings > Torii.` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:46 | `Current mode: portable Torii data` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:54 | `Manage Torii data source` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:56 | `Switch back to portable Torii data` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:58 | `Torii will close and use its own portable data folder again on next launch.` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:60 | `Pick an existing osu! lazer data folder. Torii will close and use it on next launch.` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:66 | `Browse to the osu!lazer folder you want Torii to use. It is the folder that contains client.realm...` | settings or first-run text |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:83 | `We added a button that skips long mid-map breaks. To make sure you don't accidentally skip one an...` | settings or first-run text |
| client/osu.Game/Localisation/ToriiWelcomeStrings.cs:12 | `Welcome to Torii!` | welcome text or title |
| client/osu.Game/Localisation/ToriiWelcomeStrings.cs:16 | `Click to resume the Torii welcome guide at any point` | welcome text or title |
| client/osu.Game/Localisation/ToriiWelcomeStrings.cs:20 | `Torii` | welcome text or title |
| client/osu.Game/Localisation/ToriiWelcomeStrings.cs:42 | `Torii adds a shortcut osu! doesn't have: resize your cursor without opening settings.` | welcome text |
| client/osu.Game/Localisation/ToriiWelcomeStrings.cs:58 | `Torii ships its own interface themes. ""Torii"" is the default: translucent glass panels you can ...` | welcome text |
| client/osu.Game/Localisation/ToriiWelcomeStrings.cs:70 | `A handful of Torii-only options worth deciding on now. Nothing here is permanent, they all live i...` | welcome text |
| client/osu.Game/Localisation/WindowsAssociationManagerStrings.cs:15 | `Torii Beatmap` | Windows file type name |
| client/osu.Game/Localisation/WindowsAssociationManagerStrings.cs:20 | `Torii Replay` | Windows file type name |
| client/osu.Game/Localisation/WindowsAssociationManagerStrings.cs:25 | `Torii Skin` | Windows file type name |
| client/osu.Game/Localisation/WindowsAssociationManagerStrings.cs:30 | `Torii` | Windows file type name |
| client/osu.Game/Localisation/WindowsAssociationManagerStrings.cs:35 | `Torii Multiplayer` | Windows file type name |
| client/osu.Game/Mapperatorinator/MapperatorinatorReadiness.cs:153 | `{amd.Name} found. Generating on an AMD card needs ROCm, and AMD publishes a Windows build of pyto...` | app readiness text |
| client/osu.Game/Mapperatorinator/MapperatorinatorReadiness.cs:154 | `{amd.Name} found. Generating on an AMD card needs ROCm, and AMD only publishes a Windows build fo...` | app readiness text |
| client/osu.Game/Mapperatorinator/MapperatorinatorReadiness.cs:252 | `In a terminal: sudo usermod -aG render,video $USER. Then log out and back in (groups only apply a...` | app readiness text |
| client/osu.Game/Mapperatorinator/MapperatorinatorReadiness.cs:255 | `Torii downloads AMD's ROCm build of pytorch for your card (a few GB), checks it can see the card,...` | app readiness text |
| client/osu.Game/Mapperatorinator/MapperatorinatorReadiness.cs:256 | `We ask pytorch whether it can see your card at all (a build that talks to it reports itself as CU...` | app readiness text |
| client/osu.Game/Mapperatorinator/MapperatorinatorReadiness.cs:285 | `Clear the ""Use my own python"" field above to go back to the one Torii installs.` | app readiness text |
| client/osu.Game/Mapperatorinator/MapperatorinatorReadiness.cs:371 | `You selected your own Python. Install dependencies into that environment yourself, or clear 'Use ...` | app readiness text |
| client/osu.Game/Mapperatorinator/MapperatorinatorRunner.cs:1158 | `the python you pointed at isn't there any more ({Config.PythonPath}). Clear the \"use my own pyth...` | app readiness text |
| client/osu.Game/Mapperatorinator/MapperatorinatorScreen.cs:412 | `Full path to a python that already has the tool's dependencies. This is the way out when your GPU...` | UI field text |
| client/osu.Game/Mapperatorinator/MapperatorinatorScreen.cs:413 | `empty = use the one Torii installed` | UI field text |
| client/osu.Game/Mapperatorinator/MapperatorinatorScreen.cs:1194 | `kernels is what makes the card abort. Torii clears that override for its own runs now.` | probe result text |
| client/osu.Game/Mapperatorinator/MapperatorinatorScreen.cs:1198 | `install a pytorch with GPU support into Torii's environment (or point ""Use my own python"" at on...` | probe result text |
| client/osu.Game/Overlays/FirstRunSetupOverlay.cs:61 | `Set up Torii to suit you` | first-run header |
| client/osu.Game/Overlays/FirstRunSetup/ToriiFirstRunFlow.cs:25 | `To complete this operation, Torii will close. Please open it again to use the new data location.` | data location notice |
| client/osu.Game/Overlays/Profile/RitsuLocalProfileHeader.cs:377 | `Estimate from recorded scores. Failed scores use the full map; unsaved attempts are absent. {coun...` | settings path text |
| client/osu.Game/Overlays/Settings/Sections/ToriiSection.cs:20 | `Torii` | settings section header |
| client/osu.Game/Overlays/Settings/Sections/Torii/ToriiGameplaySettings.cs:79 | `Use Modosu's break skip target instead of leaving the Torii lead-in.` | lead-in setting text |
| client/osu.Game/Overlays/Settings/Sections/Torii/ToriiLazerDataSelectScreen.cs:23 | `To complete this operation, Torii will close. Please open it again to use the new data location.` | data location notice |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulsePopover.cs:470 | `widget disabled · enable in Settings → Torii` | settings path text |
| client/osu.Game/Overlays/ToriiBriefing/DifficultyRecalcOverlay.cs:175 | `Torii needs to recalculate the star rating of {count:N0} beatmaps with the new pp system. ` | recalc notice |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:400 | `enter Torii` | button label |
| client/osu.Game/Screens/Menu/CustomRulesetsBlockedDialog.cs:37 | `Delete them from the \"rulesets\" folder in your Torii folder and restart.` | client folder text |
| client/osu.Game/Users/Drawables/ToriiClientBadge.cs:61 | `Playing on Torii client` | client badge tooltip |
| client/osu.Game/Users/Drawables/ToriiClientBadge.cs:254 | `Torii Nova` | client stream name |
| client/osu.Game/Users/Drawables/ToriiClientBadge.cs:254 | `Torii` | client stream name |
| client/osu.Desktop/Program.cs:310 | `Torii - Fatal Error` | fatal error dialog title |
| client/osu.Desktop/Program.cs:362 | `Your operating system is too old to run Torii` | OS error dialog text |
| client/osu.Desktop/Program.cs:363 | `This version of Torii requires at least Windows 8.1 to run.\n` | OS error dialog text |
| client/osu.Desktop/Program.cs:364 | `Please upgrade your operating system or consider using an older version of Torii.\n\n` | OS error dialog text |
| client/osu.Desktop/Program.cs:365 | `If you are running a newer version of windows, please check you don't have \"Compatibility mode\"...` | OS error dialog text |
| client/osu.Desktop/Updater/VelopackUpdateManager.cs:315 | `Torii {target} is out. Click to update: it installs in the background and reopens the game.` | update toast text |
| client/osu.Desktop/Windows/WindowsAssociationManager.cs:44 | `Torii` | OS default-apps name |

Lowercase `torii` that is user-visible (RENAME, separate from the capital pass):

| file:line | literal | reason |
|---|---|---|
| client/osu.Game/Seasonal/IntroChristmas.cs:162 | `welcome to torii (sets visible welcomeText)` | visible intro text |
| client/osu.Game/Seasonal/IntroChristmas.cs:168 | `welcome to torii (sets visible welcomeText)` | visible intro text |
| client/osu.Game/Screens/Edit/Components/Menus/EditorMenuBar.cs:68 | `torii (AddText wordmark)` | visible editor wordmark |
| client/osu.Game/Users/Drawables/ToriiClientBadge.cs:130 | `torii (Text)` | visible client badge label |
| client/osu.Game/Users/Drawables/ToriiClientBadge.cs:211 | `nova / torii (labelText)` | visible client badge label |
| client/osu.Desktop/Program.cs:310 | `Check torii-crash.txt for full details.` | visible dialog names crash file |

## KEEP-SERVICE (38 rows)

| file:line | literal | reason |
|---|---|---|
| client/osu.Game/Beatmaps/Drawables/Cards/BeatmapCardNormal.cs:368 | `Copy Torii beatmap link` | copies Torii catalogue link |
| client/osu.Game/Localisation/BeatmapOverlayStrings.cs:44 | `Torii supporter tag` | Torii supporter tag/gating |
| client/osu.Game/Localisation/BeatmapOverlayStrings.cs:49 | `You need to be a Torii supporter to access the friend, country, or mod-specific rankings!` | Torii supporter tag/gating |
| client/osu.Game/Localisation/LeaderboardStrings.cs:45 | `Please invest in a Torii supporter tag to view this leaderboard!` | Torii supporter tag |
| client/osu.Game/Localisation/OnlinePlayStrings.cs:15 | `Playlist durations longer than 2 weeks require an active Torii supporter tag.` | Torii supporter tag |
| client/osu.Game/Localisation/ToriiWelcomeStrings.cs:28 | `Playing earns Torii points. Spend them in the store on cursor trails, name colours and auras that...` | Torii points and store |
| client/osu.Game/Online/API/CustomRulesetsLoadedException.cs:17 | `Custom rulesets are not allowed on Torii.` | Torii server policy text |
| client/osu.Game/Overlays/BeatmapSetOverlay.cs:218 | `Could not load the beatmap details from the Torii catalogue. Check your connection and try again.` | catalogue error text |
| client/osu.Game/Overlays/AccountCreation/ScreenWarning.cs:125 | `? Torii has a policy of ` | Torii account policy |
| client/osu.Game/Overlays/BeatmapListing/RitsuBeatmapCatalogue.cs:80 | `Search Torii to browse beatmaps.` | catalogue search text |
| client/osu.Game/Overlays/BeatmapListing/RitsuBeatmapCatalogue.cs:132 | `Search Torii. Downloads are imported into the currently selected beatmap library.` | catalogue search text |
| client/osu.Game/Overlays/BeatmapListing/RitsuCatalogueSources.cs:20 | `Torii` | catalogue source label |
| client/osu.Game/Overlays/BeatmapListing/RitsuCatalogueSources.cs:86 | `Torii` | catalogue source label |
| client/osu.Game/Overlays/BeatmapListing/SearchGeneral.cs:34 | `Torii maps` | catalogue filter label |
| client/osu.Game/Overlays/BeatmapSet/ToriiExclusiveBeatmapBadge.cs:19 | `Torii` | Torii-exclusive badge |
| client/osu.Game/Overlays/Changelog/ChangelogSupporterPromo.cs:147 | `Support further development of Torii and ` | supporter promo |
| client/osu.Game/Overlays/Changelog/ChangelogSupporterPromo.cs:148 | `become a Torii supporter` | supporter promo |
| client/osu.Game/Overlays/Cosmetics/GiftAdminOverlay.cs:215 | `Torii Halo` | gift sender name |
| client/osu.Game/Overlays/Cosmetics/PointsEarnedToast.cs:296 | `Gift from Torii Halo!` | gift reason text |
| client/osu.Game/Overlays/Cosmetics/RedeemCodeOverlay.cs:106 | `Enter a Torii code to claim points or a cosmetic.` | redeem code text |
| client/osu.Game/Overlays/Cosmetics/ToriiAdminOverlay.cs:169 | `Torii Admin` | Torii admin tool title |
| client/osu.Game/Overlays/Cosmetics/ToriiGiftOverlay.cs:61 | `Torii Halo` | gift sender name |
| client/osu.Game/Overlays/Cosmetics/ToriiGiftOverlay.cs:76 | `Torii Halo` | gift sender name |
| client/osu.Game/Overlays/Cosmetics/ToriiGiftOverlay.cs:164 | `You received a gift from Torii Halo!` | gift notice text |
| client/osu.Game/Overlays/Profile/Sections/Recent/DrawableRecentActivity.cs:193 | ` has once again chosen to support Torii - thanks for your generosity!` | supporter activity text |
| client/osu.Game/Overlays/Profile/Sections/Recent/DrawableRecentActivity.cs:198 | ` has become a Torii supporter - thanks for your generosity!` | supporter activity text |
| client/osu.Game/Overlays/Profile/Sections/Recent/DrawableRecentActivity.cs:203 | ` has received the gift of Torii supporter!` | supporter activity text |
| client/osu.Game/Overlays/Settings/Sections/Torii/ToriiBriefingSettings.cs:27 | `Fetch a fresh briefing from the Torii API and display it now.` | Torii API fetch text |
| client/osu.Game/Overlays/Toolbar/ToolbarPointsButton.cs:45 | `Your Torii points. click for history` | Torii points balance |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulseButton.cs:83 | `Torii server pulse. click for live activity` | Torii server pulse |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:390 | `Generated from live Torii API data and your local session snapshot.` | Torii API data note |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:958 | `ToriiHalo` | staff sender name |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:1048 | `Torii tracks your watched map leaderboard positions server-side and compares them on each briefing.` | Torii server data note |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:1060 | `This briefing is generated client-side from Torii API responses and local snapshots.` | Torii server data note |
| client/osu.Game/Screens/Menu/CustomRulesetsBlockedDialog.cs:35 | `You can't connect to Torii with custom rulesets installed, sorry.\n\n` | Torii server rule text |
| client/osu.Game/Screens/Menu/SupporterDisplay.cs:114 | `Eternal thanks to you for supporting Torii` | supporter text |
| client/osu.Game/Screens/Menu/SupporterDisplay.cs:121 | `Torii supporter` | supporter text |
| client/osu.Game/Screens/Menu/SupporterDisplay.cs:122 | ` to help support Torii's development` | supporter text |

Lowercase KEEP-SERVICE: `torii-admin`/`torii admin` admin tooling in `client/osu.Game/Overlays/Cosmetics/ToriiAdminOverlay.cs:43`, `:76` and `client/osu.Game/Overlays/Cosmetics/CosmeticStoreOverlay.cs:869`; the `torii/...` API routes and `toriinova.com` / `api.toriinova.com` hosts (about 47 literals in `client/osu.Game/Online/` and `client/osu.Game/Overlays/`).

## KEEP-UPSTREAM

No capital-Torii literal is classified KEEP-UPSTREAM. Upstream-pointing URLs exist (lowercase): `https://github.com/ShikkesoraSIM/torii-osu` in `client/osu.Desktop/Updater/VelopackUpdateManager.cs:149,153,164,332`, `client/osu.Game/Updater/MobileUpdateNotifier.cs:58` and `client/osu.Game/Updater/NoActionUpdateManager.cs:41`. See Findings.

## UNSURE (13 rows, belief: check)

| file:line | literal | reason |
|---|---|---|
| client/osu.Game/Database/RealmAccess.cs:353 | `Your local database is too new to work with this version of Torii. Please close Torii and install...` | Logger.Error; dialog not checked |
| client/osu.Game/Localisation/BeatmapOverlayStrings.cs:34 | `Featured Artists are music artists who have collaborated with osu! to make a selection of their t...` | Torii releases and ecosystem wording |
| client/osu.Game/Localisation/NamedOverlayComponentStrings.cs:20 | `track recent dev updates in the Torii ecosystem` | Torii ecosystem wording |
| client/osu.Game/Localisation/NotificationsStrings.cs:126 | `This is Torii, an unofficial fork of the game. Please support and contribute to the original proj...` | fork disclosure naming osu! |
| client/osu.Game/Localisation/UserInterfaceStrings.cs:290 | `Torii (Stable)` | results style name; brief lists it as upstream |
| client/osu.Game/Mapperatorinator/MapperatorinatorRunner.cs:2126 | `Automatic setup uses Torii's own Python environment. Clear 'Use my own python' first, or install ...` | exception text; surfacing unchecked |
| client/osu.Game/Mapperatorinator/MapperatorinatorScreen.cs:971 | `you're using your own python, so nothing gets installed into Torii's environment: testing the pyt...` | log() target unchecked |
| client/osu.Game/Mapperatorinator/MapperatorinatorSetup.cs:52 | `Torii can't write to {preferred} or {fallback}. Choose a writable folder; running the game as adm...` | exception text; surfacing unchecked |
| client/osu.Game/Overlays/Settings/Sections/General/UpdateSettings.cs:129 | `Vanilla is basically Lazer but wired to work on Torii. It won't have any Torii features and the P...` | Vanilla build description |
| client/osu.Game/Overlays/Settings/Sections/Torii/ToriiBriefingSettings.cs:34 | `Re-open the most recent Torii briefing saved on this client.` | briefing feature label |
| client/osu.Game/Overlays/SkinEditor/SkinComponentToolbox.cs:67 | `Torii Exclusive Components` | skin components label |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:317 | `Torii briefing` | briefing header label |
| client/osu.Game/Overlays/ToriiBriefing/ToriiResultsNoticeOverlay.cs:169 | `Torii (Stable)` | results style name (see 63) |

Lowercase UNSURE: `client/osu.Game/Overlays/Mods/ModPanel.cs:94` `from torii` (mod-origin badge text; scope of IToriiExclusiveMod not read).

## NON-UI (64 rows; not user-visible text; deviation from the four-category brief)

| file:line | literal | reason |
|---|---|---|
| client/osu.Game/OsuGameBase.cs:595 | `Torii: first-launch input/audio Hz auto-tuned to {(int)tunedHz} ({Environment.ProcessorCount} cor...` | Logger log line |
| client/osu.Game/OsuGameBase.cs:614 | `Torii: input/audio Hz re-tuned 2000 -> {(int)retuned} ({Environment.ProcessorCount} cores).` | Logger log line |
| client/osu.Game/OsuGameBase.cs:768 | `[Torii] Oboe low-latency audio bridge started (requested rate={sampleRate}).` | Logger log line |
| client/osu.Game/OsuGameBase.cs:772 | `[Torii] Oboe audio start failed; staying on vanilla BASS output.` | Logger log line |
| client/osu.Game/OsuGameBase.cs:790 | `[Torii] Oboe low-latency audio bridge stopped (vanilla BASS output restored).` | Logger log line |
| client/osu.Game/Configuration/ToriiSettingsPersistence.cs:214 | `# Torii sidecar settings — mirrored from osu.cfg so they survive` | sidecar file header text |
| client/osu.Game/Database/RealmAccess.cs:284 | `To perform recovery, delete {OsuGameBase.CLIENT_DATABASE_FILENAME} while Torii is not running.` | Logger.Log only |
| client/osu.Game/Localisation/ToriiSettingsStrings.cs:10 | `osu.Game.Resources.Localisation.ToriiSettings` | resource key prefix |
| client/osu.Game/Localisation/ToriiWelcomeStrings.cs:10 | `osu.Game.Resources.Localisation.ToriiWelcome` | resource key prefix |
| client/osu.Game/Mapperatorinator/MapperatorinatorRunner.cs:1864 | `Torii-Mapperatorinator` | folder path |
| client/osu.Game/Mapperatorinator/MapperatorinatorRunner.cs:2131 | `Torii-Mapperatorinator` | folder path |
| client/osu.Game/Mapperatorinator/MapperatorinatorRunner.cs:2385 | `Torii-Mapperatorinator` | folder path |
| client/osu.Game/Mapperatorinator/MapperatorinatorRunner.cs:2386 | `Torii-Mapperatorinator` | folder path |
| client/osu.Game/Mapperatorinator/MapperatorinatorRunner.cs:2390 | `Torii-Mapperatorinator` | folder path |
| client/osu.Game/Online/HardwareFingerprint.cs:82 | `[Torii] Error generating hardware fingerprint v1: {ex.Message}` | log line |
| client/osu.Game/Online/HardwareFingerprint.cs:151 | `[Torii] Error generating hardware fingerprint v2: {ex.Message}` | log line |
| client/osu.Game/Online/HardwareFingerprint.cs:553 | `Software\Torii` | registry key path |
| client/osu.Game/Online/HardwareFingerprint.cs:580 | `Software\Torii` | registry key path |
| client/osu.Game/Online/API/APIRequest.cs:139 | `X-Torii-HWID` | HTTP wire header |
| client/osu.Game/Online/API/APIRequest.cs:140 | `X-Torii-HWID-V2` | HTTP wire header |
| client/osu.Game/Online/API/APIRequest.cs:141 | `X-Torii-Device-Token` | HTTP wire header |
| client/osu.Game/Online/API/APIRequest.cs:145 | `X-Torii-Env` | HTTP wire header |
| client/osu.Game/Online/API/OsuJsonWebRequest.cs:19 | `Torii` | user agent string |
| client/osu.Game/Online/API/OsuJsonWebRequest.cs:23 | `X-Torii-HWID` | HTTP wire header |
| client/osu.Game/Online/API/OsuJsonWebRequest.cs:24 | `X-Torii-HWID-V2` | HTTP wire header |
| client/osu.Game/Online/API/OsuJsonWebRequest.cs:25 | `X-Torii-Device-Token` | HTTP wire header |
| client/osu.Game/Online/API/OsuJsonWebRequest.cs:29 | `X-Torii-Env` | HTTP wire header |
| client/osu.Game/Online/API/OsuWebRequest.cs:19 | `Torii` | user agent string |
| client/osu.Game/Online/API/OsuWebRequest.cs:23 | `X-Torii-HWID` | HTTP wire header |
| client/osu.Game/Online/API/OsuWebRequest.cs:24 | `X-Torii-HWID-V2` | HTTP wire header |
| client/osu.Game/Online/API/OsuWebRequest.cs:25 | `X-Torii-Device-Token` | HTTP wire header |
| client/osu.Game/Online/API/OsuWebRequest.cs:29 | `X-Torii-Env` | HTTP wire header |
| client/osu.Game/Online/Server/ToriiCoverPrewarmer.cs:155 | `[ToriiCoverPrewarmer] publishing with {waitFor.Count} cover(s) still in flight after {warm_timeou...` | log line |
| client/osu.Game/Online/Server/ToriiCoverPrewarmer.cs:216 | `[ToriiCoverPrewarmer] cover fetch failed for {url}: {e.GetType().Name}: {e.Message}` | log line |
| client/osu.Game/Online/Server/ToriiServerPulseProvider.cs:519 | `ToriiServerPulse poll failed: {ex.Message}` | log line |
| client/osu.Game/Online/Server/ToriiServerPulseProvider.cs:576 | `ToriiServerPulse PlayDetected handler threw: {ex}` | log line |
| client/osu.Game/Overlays/BeatmapSetOverlay.cs:209 | `Could not load beatmap details ({lookup.type} {lookup.id}) from the Torii catalogue.` | log line |
| client/osu.Game/Overlays/Toolbar/RankedPlayCrossedSwords.cs:59 | `Torii/ranked-sword` | texture asset path |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulseButton.cs:257 | `[ToriiServerPulse] popover preloaded async` | log line |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulseButton.cs:360 | `[ToriiServerPulse] togglePopover start` | log line |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulseButton.cs:375 | `[ToriiServerPulse] popover not ready yet, ignoring click` | log line |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulseButton.cs:381 | `[ToriiServerPulse] hiding popover` | log line |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulseButton.cs:387 | `[ToriiServerPulse] showing popover` | log line |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulseButton.cs:398 | `[ToriiServerPulse] togglePopover threw: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}` | log line |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulseButton.cs:412 | `[ToriiServerPulse] popover cleanup also threw: {cleanupEx.Message}` | log line |
| client/osu.Game/Overlays/Toolbar/ToriiServerPulsePopover.cs:270 | `[ToriiServerPulse] popover loaded with no provider; bindings skipped.` | log line |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:225 | `Torii/logo` | texture asset path |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:438 | `Torii briefing queued for {sessionKey}.` | log line |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:459 | `Torii briefing fetch skipped for {sessionKey} (loggedIn={api.IsLoggedIn}, state={apiState.Value},...` | log line |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:467 | `Torii briefing fetching for {sessionKey}.` | log line |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:527 | `Torii briefing ignored stale request {pending.RequestId} for {pending.SessionKey} (latest={latest...` | log line |
| client/osu.Game/Overlays/ToriiBriefing/ToriiBriefingOverlay.cs:542 | `Torii briefing shown for {pending.SessionKey}.` | log line |
| client/osu.Game/Screens/Menu/OsuLogo.cs:285 | `Torii/cookie` | texture asset path |
| client/osu.Game/Screens/Menu/OsuLogo.cs:286 | `Torii/cookie` | texture asset path |
| client/osu.Game/Screens/Ranking/V2RankEmblem.cs:196 | `Torii/Ranks/rank-{rankLetter}` | texture asset path |
| client/osu.Desktop/NVAPI.cs:29 | `Torii` | NVIDIA profile name |
| client/osu.Desktop/NVAPI.cs:30 | `Torii` | NVIDIA profile name |
| client/osu.Desktop/Program.cs:157 | `[Torii] La sesion Vulkan anterior no cerro bien; renderer reseteado a Automatic.` | log line |
| client/osu.Desktop/Program.cs:174 | `[Torii] No se pudo preparar la recuperacion de Vulkan: {ex.Message}` | log line |
| client/osu.Desktop/Program.cs:289 | `[Torii] No se pudo cerrar el marcador de Vulkan: {ex.Message}` | log line |
| client/osu.Desktop/Program.cs:397 | `[Torii] OSU_SDL3=1 set from ForceSDL3 setting; SDL3 backend will be used.` | log line |
| client/osu.Desktop/Program.cs:402 | `[Torii] Failed to read ForceSDL3 setting: {ex.Message}` | log line |
| client/osu.Desktop/Program.cs:480 | `Torii does not support multiple running instances.` | log line |
| client/osu.Android/OsuGameAndroid.cs:86 | `[Torii] Failed to read native AudioManager output sample rate: {e.Message}` | log line |

Notes on NON-UI rows that matter for the rename:
- `X-Torii-HWID`, `X-Torii-HWID-V2`, `X-Torii-Device-Token`, `X-Torii-Env` (`client/osu.Game/Online/API/APIRequest.cs:139-145`, `OsuJsonWebRequest.cs:23-29`, `OsuWebRequest.cs:23-29`) are wire headers. Renaming them changes the contract with the Torii server (belief: check the server side).
- Registry key `Software\Torii` (`client/osu.Game/Online/HardwareFingerprint.cs:553,580`), folder names `Torii-Mapperatorinator` (`client/osu.Game/Mapperatorinator/MapperatorinatorRunner.cs:1864,2131,2385,2386,2390`), `torii.ini`, `torii-crash.txt` and `.torii_device_id` (file names on the user's disk) would orphan existing data if renamed without a migration.
- `client/osu.Game/Configuration/ToriiSettingsPersistence.cs:214` writes the text into a sidecar file header; it is file content, not UI.

## Lowercase `torii` hits (164 total): summary

- Visible: 8 rows, listed above (6 RENAME, 1 KEEP-SERVICE, 1 UNSURE).
- Search keywords arrays (19 hits, e.g. `Keywords = new[] { ..., "torii" }` in `client/osu.Game/Overlays/Settings/Sections/Torii/*.cs`): not displayed; NON-UI (belief: check that keywords are never shown).
- URL, endpoint and host literals (47 hits): KEEP-SERVICE, except the upstream repo URLs above.
- File, directory, asset, cosmetic-ID and log strings (remaining hits): NON-UI. Includes `GetStorageForDirectory(@"torii")` in `NewFeatureTracker.cs:88`, `PinnedSkinsStore.cs:78`, `ToriiBriefingOverlay.cs:104`, `MigrationSelectScreen.cs:68`; `torii.ini` in `OsuConfigManager.cs:44`; cosmetic IDs `torii-admin`, `torii-founder`, etc.
- Cosmetic ID strings (`client/osu.Game/Graphics/UserEffects/Presets/*.cs`) are identifiers. Whether any is displayed is belief: check.

## Findings

- verified: `client/osu.Desktop/Updater/RitsuWindowsUpdateManager.cs:32` sets `repository = "https://github.com/Azuuryy/ritsu"`, the Ritsu feed. `client/osu.Desktop/OsuGameDesktop.cs:118` picks it for managed Windows installs. `client/osu.Desktop/OsuGameDesktop.cs:126` falls back to `VelopackUpdateManager`, which polls `ShikkesoraSIM/torii-osu` (lines 149, 153, 164, 332). AGENTS.md requires the Ritsu Releases feed on supported installs. Which branch is reached on which platform is belief: check.
- verified: `client/osu.Game/Updater/MobileUpdateNotifier.cs:58` and `NoActionUpdateManager.cs:41` also poll `ShikkesoraSIM/torii-osu`.
- verified: `client/osu.Game.Tests/NonVisual/MobileUpdateNotifierTest.cs:24,35,86` use `-torii` and `nova` release tags. Changing the tag suffix will change these tests.
- belief: check. The `Torii` and `Torii Nova` names in `client/osu.Game/OsuGameBase.cs:82,84` (`GAME_NAME`) and `client/osu.Game/Users/Drawables/ToriiClientBadge.cs:254` drive the app name shown in windows and badges. Changing them is the core of the rename.

Could not check: whether any user-visible string is produced at runtime from a key that is not a literal in these files (for example, translated resources under `assets/` or `.resx` files, which are outside the `.cs` scope); whether logs (`Logger.*`) ever reach a dialog; whether the `Torii` theme/keyword/cosmetic-ID strings are displayed; multi-line literals (see the limitation above). No test projects were built or run.

Deviated from the brief: added a NON-UI bucket (64 capital rows) for logs, paths, keys, headers and asset names, and a lowercase pass that is summarised rather than tabulated per row (164 hits). The brief's ~186/82 figures were not reproduced: this scan finds 195 capital literals in 75 source files, and 1624 raw grep lines includes obj/ and comments.

Risks: renaming wire headers, registry keys, folder names (`Torii-Mapperatorinator`, `torii.ini`, `torii-crash.txt`) and the `GAME_NAME` constant can break server compatibility or orphan user data; they should be handled as separate migration decisions. The update-feed finding (ShikkesoraSIM/torii-osu) conflicts with AGENTS.md if the VelopackUpdateManager path is reachable.
