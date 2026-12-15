# Torii to Ritsu rename inventory (read-only, Task 6)

Snapshot: HEAD f994ecbe22 on feat/skin-workshop-retouches. Working tree has other uncommitted work; it was ignored. All counts use `git grep` on tracked files, so untracked files are excluded.

## 0. Global counts

- verified: `git grep -il torii | wc -l` = 559 tracked files; `git grep -i torii | wc -l` = 2934 lines.
- verified: files per folder (`git grep -il torii | cut -d/ -f1-2 | sort | uniq -c`): client/osu.Game 428, client/osu.Game.Tests 37, docs/superpowers 14, client/osu.Desktop 11, client/Torii.CosmeticCreator 9, client/.github 9; every other folder has 5 or fewer.
- verified: `git grep -i torii -- client/osu.Game client/osu.Game.Tests client/osu.Desktop client/osu.Android client/osu.iOS client/osu.Game.Rulesets.* client/osu.Game.Tournament` = 2420 lines (dump saved at scratchpad `waveB/torii_cs.txt`). A Python classifier (scratchpad `waveB/classify.py`) split those 2420 lines as:
  - comment-only (line starts with //, ///, * or /*): 981
  - Torii inside a string literal: 405 (186 literal lines contain the capitalised word "Torii" in 82 files; 219 contain only lowercase tokens such as `torii.ini`, `torii.exe`, `sh.shikkesora.torii`)
  - namespace/using: 70 lines in 69 files
  - identifier or other code: 964
  - Caveat: the classifier does not strip trailing inline comments, so a few comment-tails may be counted as literals. belief: check for the exact numbers.

## A. User-visible strings

- verified: `git grep -c -i torii -- client/osu.Game/Localisation/*.cs` sums to 99 lines across 17 files (token count); `git grep -c -E '@"[^"]*Torii|"[^"]*Torii[^"]*"' -- client/osu.Game/Localisation/*.cs` sums to 88 lines carrying the word in a literal. Per-file counts (from `git grep -c -E 'Description\(|TranslatableString|=>' -- client/osu.Game/Localisation/*.cs` restricted to lines with Torii, a close but not exact proxy for literal lines; belief: check): ToriiSettingsStrings.cs 13, ToriiWelcomeStrings.cs 8, NotificationsStrings.cs 8, WindowsAssociationManagerStrings.cs 5, StorageErrorDialogStrings.cs 3, BeatmapOverlayStrings.cs 3, the rest 1 to 2 each.
- Most prominent user-visible strings (verified by file:line):
  1. Window title and exe name: `client/osu.Game/OsuGameBase.cs:82-84` `GAME_NAME = "Torii Nova"` (DEBUG build: "Torii Nova (development)"). Used as `Name` at `OsuGameBase.cs:276`, window title at `client/osu.Desktop/OsuGameDesktop.cs:208` and `client/osu.Game/OsuGame.cs:1250-1275` (updateWindowTitle).
  2. Fatal-error MessageBox: `client/osu.Desktop/Program.cs:310` ("Torii - Fatal Error", "Check torii-crash.txt"); Windows-version dialog `Program.cs:362-365`; "does not support multiple running instances" `Program.cs:480`.
  3. Exit confirm: `client/osu.Game/Localisation/DialogStrings.cs:70` "Are you sure you want to exit Torii?"
  4. Welcome/first run: `client/osu.Game/Localisation/ToriiSettingsStrings.cs:14` "Welcome to Torii"; `:12` "Torii data source"; `:46` "Current mode: portable Torii data"; `:54` "Manage Torii data source"; `:56` "Switch back to portable Torii data"; `:58` "Torii will close..." (restart text); `FirstRunSetupOverlayStrings.cs:31` "Set up Torii to suit you", `:50` UI-scale text.
  5. Settings: `SettingsStrings.cs:20` "change the way Torii behaves"; `GeneralSettingsStrings.cs:65` "Open Torii folder", `:90` "Learn more about Torii"; `GraphicsSettingsStrings.cs:160` "Minimise Torii when switching to another app"; `LayoutSettingsStrings.cs:20` "Torii is running in exclusive fullscreen..."; `MaintenanceSettingsStrings.cs:45` "...already seems to have a Torii install... Torii will restart."
  6. Theme names: `client/osu.Game/Configuration/UIThemeOption.cs:47` `[Description("Torii")]`, `:60` `"Torii Legacy"`; `client/osu.Game/Graphics/Cursor/MenuCursorStyle.cs:53` "Torii cursor"; `UserInterfaceStrings.cs:290` "Torii (Stable)" (label, also `client/README.Torii.md:103`).
  7. Notifications: `NotificationsStrings.cs:126` "This is Torii, an unofficial fork of the game..."; `:161` "Torii will be operating with limited functionality."; `:206` "A newer release of Torii has been found ({0} -> {1})."; `:216` "...bring Torii up-to-date!"; `:246` "Running Torii as {0} ..."; `:251` "...installing Torii to a directory other than /Applications...".
  8. Storage errors: `StorageErrorDialogStrings.cs:15` "Torii storage error"; `:25` "The specified Torii data location...".
  9. Updater: `client/osu.Desktop/Updater/VelopackUpdateManager.cs:315` `"Torii {target} is out. Click to update..."`; `:330` user agent "torii-updater".
  10. Windows protocol registration: `client/osu.Desktop/Windows/WindowsAssociationManager.cs:44` ApplicationCapability description "Torii"; `WindowsAssociationManagerStrings.cs` 5 lines.
  11. Discord and NVIDIA: `client/osu.Desktop/DiscordRichPresence.cs:62` `LargeImageKey = "torii_logo"`; `client/osu.Desktop/NVAPI.cs:29-30` APPLICATION_NAME and PROFILE_NAME = "Torii".
  12. Online/leaderboard copy: `BeatmapOverlayStrings.cs:44,49`, `LeaderboardStrings.cs:45`, `OnlinePlayStrings.cs` ("Torii supporter tag").
  13. Beatmap menu: `client/osu.Game/Beatmaps/Drawables/Cards/BeatmapCardNormal.cs:368` "Copy Torii beatmap link".
  14. Cosmetic creator (separate app): `client/Torii.CosmeticCreator/Editor/CosmeticEditorScreen.cs:238` "Export .toriicosmetic"; `:295` default name "Torii"; `AuraPreviewStage.cs:37,82`.
  15. Android: `client/osu.Android/osu.Android.csproj:25` `<ApplicationTitle>Torii Nova</ApplicationTitle>`; `AndroidManifest.xml:6` `android:label="Torii Nova"`.
  16. Desktop project metadata: `client/osu.Desktop/osu.Desktop.csproj:6` Description "Torii Nova, a community rhythm game client."; `:10-12` AssemblyTitle, Title, Product = "Torii Nova"; `client/app.manifest:3` assembly name "Torii".
  - Not counted: the translation tables for other languages (no localisation JSON/resx containing "Torii" was found; my search of tracked *.json, *.resx and paths matching lang/locali did not match any file with "torii").

## B. Names on disk, OS and packaging

- Executable: `client/osu.Desktop/osu.Desktop.csproj:9` `<AssemblyName>torii</AssemblyName>` (comment at :7 says the binary must stay torii.exe so the Velopack update overwrites the old Nova build). `tools/package-artifacts.py:49` executable 'torii' / 'torii.exe'; `:77` "Launch Ritsu.cmd" runs `torii.exe`; `:93` runs `./torii`. `Pipeline.ps1:13` requires `torii.exe`, `torii.dll`, `torii.runtimeconfig.json`. `Package-WindowsUpdate.ps1:53` `--mainExe torii.exe`. verified by the cited lines.
- Icons embedded and shipped: `osu.Desktop.csproj:13` ApplicationIcon torii.ico, `:47` EmbeddedResource torii.ico; `client/osu.Desktop/OsuGameDesktop.cs:203` loads manifest resource "torii.ico"; `client/osu.Desktop/Windows/Icons.cs:15,17` `torii.ico` used for the osu:// and beatmap file associations.
- macOS: `osu.Desktop.csproj:63-70` CFBundleName/DisplayName "Torii Nova", `CFBundleIdentifier` `com.shikkesora.torii`, `CFBundleExecutable` torii, `CFBundleIconFile` torii.icns; `tools/package-artifacts.py:116` app folder "Torii Nova.app", `:131-139` the same plist values, `:128` copies torii.icns; `client/osu.Desktop/macos-package/Install Torii.command` and `README.txt` (file names contain "Torii").
- Android: `client/osu.Android/osu.Android.csproj:24` ApplicationId `sh.shikkesora.torii`; `AndroidManifest.xml:2` package and `:11` fileprovider authority `sh.shikkesora.torii.fileprovider`. Changing ApplicationId would make Android treat the app as a new install (belief: check, based on standard Android behaviour; not verified in this repo).
- Windows registry: `client/osu.Desktop/Windows/WindowsAssociationManager.cs:44` capability path `Software\ppy\osu\Capabilities` (HKCU, `:200-244`), registered apps `Software\RegisteredApplications`, and URI associations `osu` and `osump` (`:54-57`). `NVAPI.cs:29-30` profile names "Torii".
- Data folder names: default storage root is already `Ritsu` (`client/osu.Game/Offline/RitsuOffline.cs:9` `StorageName = "Ritsu"`; `client/osu.Desktop/Program.cs:24`, `:42` Roaming/Ritsu on Windows and macOS, LocalAppData/Ritsu elsewhere). Torii-named items inside the storage root are listed in section E.
- Pipe name: `RitsuOffline.cs:10` `PipeName = "ritsu-offline"` (already Ritsu).
- Discord asset key: `DiscordRichPresence.cs:62` "torii_logo" (external asset name, belief: check, it is configured in the Discord developer portal).
- Environment variables: `client/osu.Game/Online/ToriiEndpointConfiguration.cs:18-19` `TORII_API_URL`, `TORII_WEB_URL`.
- Log and crash names: `client/osu.Desktop/Program.cs:305` `torii-crash.txt` (in the exe folder); `:157,174,289,397,402` log prefix "[Torii]"; `client/Torii.CosmeticCreator/Program.cs:28` `torii-creator-crash.log` in the temp folder; `client/osu.Game/Database/BackgroundDataStoreProcessor.cs:130` `torii-difficulty-recalc.journal`.
- Package names in the repo: `client/osu.Android.props:3`, `client/osu.Game.Tests/osu.Game.Tests.csproj:26` ItemGroup label "torii nova"; `client/Torii.CosmeticCreator/Torii.CosmeticCreator.csproj` (project name).
- Upstream AssemblyInfo: `client/app.manifest:3` name "Torii"; no AssemblyInfo.cs was checked by name (search of `AssemblyInfo*` in tracked files not run, belief: check).
- AppUserModelID: my search for `AppUserModel` / `SetCurrentProcessExplicitAppUserModelID` in client/ did not match.

## C. Logos and image assets

- `client/assets/torii-512.png`: referenced by `client/README.Torii.md:2` and `client/osu.Game/osu.Game.csproj:15` (`..\assets\torii-512.png` as None item). Runtime use: none found (belief: check, search covered only tracked text files).
- `client/osu.Desktop/torii-256.png`: my search for `torii-256` over tracked non-png files did not match.
- `client/osu.Desktop/torii.ico` (46,603 bytes): see section B (ApplicationIcon, embedded resource, Icons.cs). Referenced also by `client/.github/workflows/build-gu.yml.disabled:244-254` (disabled workflow).
- `client/osu.Desktop/torii.icns` (396,602 bytes): `osu.Desktop.csproj:70,76` (CFBundleIconFile, Content with Condition Exists), `tools/package-artifacts.py:128,139`.
- Ritsu logo already present: `client/osu.Game/Textures/Ritsu/logo.png`, used by `client/osu.Game/Overlays/Mods/ModPanel.cs:126` (`textures.Get("Ritsu/logo")`). `design/logo-ritsu/ritsu.ico`, `ritsu-256.png`, `ritsu-512.png`, `ritsu-round-dark.png` exist. my search for `ritsu\.ico` and `ritsu-512|ritsu-256` in tracked text files did not match, so those design files are not referenced by code.
- `design/logo-propositions/*.png` (04, 07, 08, 09 names): unrelated to Torii naming, listed only for completeness.
- Shipped cosmetics named `*.toriicosmetic`: verified 28 files under `client/osu.Game/Cosmetics/Definitions/Shipped/`; 3 sample auras under `client/Torii.CosmeticCreator/SampleAuras/`. Extension used in code: `client/osu.Game/Graphics/UserEffects/AuraRegistry.cs:131`, `client/Torii.CosmeticCreator/Editor/CosmeticExporter.cs:21` (`EXTENSION = ".toriicosmetic"`).
- Torii-named texture: none found under client/osu.Game/Textures (file list checked: only `Textures/Ritsu/logo.png` and mod icons `ritsu-*.png/svg`).
- Font glyph: `client/osu.Game/Graphics/UserInterface/ToriiGateGlyph.cs`, `AuraParticleShapes.cs:787` `FontAwesome.Solid.ToriiGate` (code name, not a file).

## D. Upstream names that probably stay

- `dependencies.json`: 6 lines mention torii (client repo `ShikkesoraSIM/torii-osu`, ref `v2026.1026.0-torii`, framework `torii-framework` and `toriirefresh-framework`, resources `torii-resources` and `toriirefresh-resources`). verified: `git grep -c -i torii -- dependencies.json` = 6.
- Credits and licences: `README.md`, `client/THIRD-PARTY-NOTICES.txt` and `client/README.Torii.md` contain "Torii" (verified by `git grep -l -i torii` on those names). Licence files (LICENCE, LICENSE) matched no Torii text in my search.
- Namespaces with Torii (verified `git grep -h -E '^\s*(namespace|using) [^;{]*[Tt]orii'`): 16 distinct names. Top: `osu.Game.Overlays.ToriiBriefing` (14 namespace lines, 36 using lines), `osu.Game.Overlays.Settings.Sections.Torii` (12 + 3), `osu.Game.Overlays.ToriiWelcome` (4 + 1), `Torii.CosmeticCreator` (2) and `Torii.CosmeticCreator.Editor` (6).
- Type names containing Torii: `git grep -h -o -E '(class|struct|enum|interface|record) \w*[Tt]orii\w*'` gives 80 declaration lines and 79 distinct names. Examples (20 of 79): APIToriiServerPulse, APIToriiServerPulseRecentPlay, APIToriiServerPulseSparkline, APIToriiServerPulseTopMap, APIToriiUserPreferences, APIToriiUserRestriction, GetToriiBriefingRadarRequest, GetToriiServerPulseRequest, GetToriiUserPreferencesRequest, GetToriiUserRestrictionRequest, IToriiExclusiveMod, IToriiSkinComponent, PatchToriiUserPreferencesRequest, ScreenToriiFolderPicker, ScreenToriiIntro, ScreenToriiOptions, ScreenToriiShortcuts, ScreenToriiStorage, ScreenToriiThemes, TestSceneToriiAutumnAuras.
- Upstream-facing endpoints (unauthenticated catalogue and Torii API): `client/osu.Game/Online/ToriiEndpointConfiguration.cs:18-19` (api.toriinova.com, toriinova.com); `client/osu.Game/Online/TrustedDomainOnlineStore.cs:24` (`api.toriinova.com` allowed path). These are the real Torii hosts and must stay unless the source changes.
- Ritsu test names that intentionally reference Torii catalogue: `client/osu.Game.Tests/NonVisual/RitsuOfflineCatalogueTest.cs:121` `RitsuCatalogueProvider.Torii`.
- Authorship note: `client/osu.Game/Offline/RitsuProfileManager.cs:956`, `RitsuLocalProfileHeader.cs:1` credit Modosu (Azuuryy) and MOsu; not Torii, not touched by a rename.

## E. Migration surface (where Torii-named data lives)

Storage root default is `Ritsu` (`Program.cs:42`). A storage.ini FullPath can redirect it to a chosen folder, which may be a linked osu!lazer folder (`Program.cs:44-60`; `OsuGameBase.cs:354-358` linkedStorage = OsuStorage with CustomStoragePath).

| Item | Where | Reads/writes | Inside Ritsu storage or possibly a linked lazer folder |
|---|---|---|---|
| `torii.ini` pre-host read | `client/osu.Desktop/Program.cs:84-88`, `storageFolder` from `resolveDefaultStorageFolder` (`Program.cs:24-60`) | read | Both: storageFolder follows storage.ini FullPath, so it can be the linked folder |
| `torii.ini` constant | `client/osu.Game/Configuration/OsuConfigManager.cs:44` `TORII_CONFIG_FILENAME`, `:50` `Filename` | read/write (main config, contains token) | Both, storage is the one passed into OsuConfigManager (`OsuGameBase` config path) |
| One-time migration game.ini to torii.ini | `OsuConfigManager.cs:94-118` `prepareMigratedStorage` (copies game.ini; CreateFileSafely) | read game.ini, write torii.ini | Both: writes into the storage it is given |
| Token check | `OsuConfigManager.cs:122-134` `toriiIniContainsToken` | read | Same as above |
| Obsolete sidecar `torii.ini` | `client/osu.Game/Configuration/ToriiSettingsPersistence.cs:67-76` (marked Obsolete), read `:180-183`, write `:211` | read/write | Same storage; class scheduled for removal per its own Obsolete note |
| Copy torii.ini to a chosen lazer folder | `client/osu.Game/Overlays/FirstRunSetup/ToriiFirstRunFlow.cs:48-79` (destination = chosen folder; skips if destination already has torii.ini) | write to destination | Writes INTO a linked osu!lazer folder (explicitly so) |
| `torii/` sidecar folder (new-feature badges) | `client/osu.Game/Configuration/NewFeatureTracker.cs:88` `GetStorageForDirectory(@"torii")`, read `:194-196`, write `:243-255`; base storage from `OsuGameBase.cs:308-310` (passes `Storage`) | read/write JSON | Could be the linked lazer folder (base = Storage) |
| `torii/` sidecar folder (pinned skins) | `client/osu.Game/Skinning/PinnedSkinsStore.cs:73-78` (ctor `Storage baseStorage`), read `:169-171`, write `:211-223`; constructed from `SkinManager.cs:104` with `storage` (belief: check that this is the Storage root) | read/write | Could be the linked lazer folder (belief: check) |
| `torii-difficulty-recalc.journal` | `client/osu.Game/Database/BackgroundDataStoreProcessor.cs:130`, read `:316-319`, storage = field at `:73` | read/write | Probably the storage root (belief: check which storage is set at its creation) |
| `.torii-vulkan-session` marker | `client/osu.Desktop/Program.cs:130`, in storageFolder | write/delete | storageFolder, so could be linked |
| `ritsu/local-profiles/` | `OsuGameBase.cs:348` comment (profiles under ritsu, not torii) | read/write | Storage root (Ritsu-named, not Torii) |
| `torii-crash.txt` | `Program.cs:305`, written next to the exe (`AppDomain.BaseDirectory`) | write | Neither (exe folder) |
| `torii-creator-crash.log` | `client/Torii.CosmeticCreator/Program.cs:28` (temp folder) | write | Neither |
| Stable install path | `client/osu.Desktop/OsuGameDesktop.cs:75-90` (`osu!` in LocalAppData, registry progIds `osustable.File.osz` and `osu!`) | read | External upstream osu!stable folder, not Torii-named |
| Registry | `WindowsAssociationManager.cs:44,54-57,200-244` (HKCU) | write | Neither (user registry), uses the `osu` protocol name |

- Lazer-folder detection code: my search for "DetectLazer|FindLazer|LazerFolder|osu!lazer" in client/osu.Desktop and client/osu.Game found only UI strings (`ToriiSettingsStrings.cs:16-66`, `ScreenToriiFolderPicker.cs`); the detection routine itself was not located (belief: check, it may use the storage FullPath path).

## F. Update feed (renaming assets could break old builds)

- Which manager runs: `client/osu.Game/Offline/RitsuOffline.cs:7` `Enabled => true` (constant true in the current source). `client/osu.Desktop/OsuGameDesktop.cs:117-118`: when Enabled, the code returns `RitsuWindowsUpdateManager` if `IsManagedInstallation`, else base `UpdateManager`. The Torii path `new VelopackUpdateManager()` (`OsuGameDesktop.cs:126`) is therefore not reached at runtime in this source (verified by reading; the compiler still builds it).
- Ritsu Windows feed: `client/osu.Desktop/Updater/RitsuWindowsUpdateManager.cs:30` `app_id = "Ritsu.Desktop"`, `:31` `channel = "win-x64"`, `:32` `repository = "https://github.com/Azuuryy/ritsu"`. `:33` signingKey loaded from embedded "Ritsu.UpdatePublicKey.pem" (`:182`). `:39` managed only when the installed Velopack AppId is `Ritsu.Desktop` and not portable.
- Ritsu signature check: `:112` `GithubSource(repository)`; `:124` downloads `{repository}/releases/download/v{version}/Ritsu-win-x64.update.sig`; `:128` `verifyPackage`; on failure file deleted and exception thrown (`:128-132`). `verifyPackage` (`:170-177`): SHA256 of the package file, signed data `"Ritsu.Desktop\nwin-x64\n{version}\n{hash}\n"`, RSA PKCS1 SHA-256.
- Packaging side: `Package-WindowsUpdate.ps1:52-53` `--packId Ritsu.Desktop --packTitle Ritsu --mainExe torii.exe --channel win-x64`; `:59-61` writes the signed data and `Ritsu-win-x64.update.sig`; signing via `--signTemplate` (`:53`).
- Torii feed (not reached at runtime, see above): `client/osu.Desktop/Updater/VelopackUpdateManager.cs:149-164` `ToriiUpdateSource` on `https://github.com/ShikkesoraSIM/torii-osu` with tag-suffix streams (nova, vanilla, default stable). `:332` lists releases via api.github.com `ShikkesoraSIM/torii-osu/releases`. The release filter is `client/osu.Desktop/Updater/ToriiUpdateSource.cs:43-55`: it takes the release **Name** after its last dash and compares to `nova`/`vanilla`; for stable there is no suffix filter but prereleases are excluded (`:145-164` comments; prerelease flag). Velopack asset selection and signature check are inside the Velopack library (not in this repo; belief: check). `VelopackUpdateManager.cs:86-98` maps the stored stream name (`torii`, `lazer`, `nova`, `vanilla`) and treats `-lazer` old tags as stable.
- macOS manual path: `VelopackUpdateManager.cs:238-243` and `:330-332` (user agent "torii-updater", releases of `torii-osu`, `:315` notification "Torii {target} is out"). Install script name "Install Torii.command" (section B).
- Mobile and package-managed feeds, still on `ShikkesoraSIM/torii-osu`: `client/osu.Game/Updater/MobileUpdateNotifier.cs:58` (releases list), `:97-106` FindUpdate matches tag suffix `-torii` (or the stream suffix) and asset extension `.apk`/`.ipa` (`:48-49`, `:125`, `:133`); `client/osu.Game/Updater/NoActionUpdateManager.cs:41` (releases of `ShikkesoraSIM/torii-osu`).
- Test fixtures that encode the old asset name: `client/osu.Game.Tests/NonVisual/MobileUpdateNotifierTest.cs:14-35,84-93` (tags `...-torii`, asset `torii{extension}`).
- Release scripts: `client/release.ps1:1,8,20,29-32` (tags `v2026.MDD.N-torii`, `lazer`, `nova` suffixes); `client/release.bat:2`. `client/.github/workflows/build-gu.yml.disabled` (disabled; has the torii.icns generation).

## Notes for the orchestrator

- Renaming the GitHub release asset or tag suffix would break `MobileUpdateNotifier` (matches `-torii` and extension) and any old Velopack Torii install that follows `ShikkesoraSIM/torii-osu`; the Ritsu feed uses `Ritsu-win-x64.update.sig` and `Ritsu.Desktop` pack ID, which are already Ritsu-named.
- `torii.exe` is intentionally kept as the executable name (`osu.Desktop.csproj:7-9` comment) so that an existing Torii Nova install is overwritten by the update. Renaming it needs a migration path.
- Android `ApplicationId` `sh.shikkesora.torii` and macOS bundle id `com.shikkesora.torii` are install identity; changing them creates a second app (belief: check, not verified on devices).

Could not check: the Velopack library's asset selection and signature verification (external package); the cosmetic and Discord external asset names (configured outside the repo); whether a lazer-folder detection routine exists beyond the UI strings; runtime behaviour of any path (no builds or runs, per the rules).
Deviated from the brief: the brief asked for "Torii (Stable)" labels, namespaces, and the 40 most prominent literals; I listed 16 groups of prominent strings (about 50 literals), not exactly 40. I did not list every `torii` identifier. The brief's group B item "AssemblyInfo" was not checked by file name.
Risks: the classifier in scratchpad is approximate (inline comments not stripped), so the literal counts are approximate and marked as such; the update-feed behaviour depends on the RitsuOffline.Enabled constant, which may change.
