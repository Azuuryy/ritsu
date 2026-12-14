# Interface sets (part 2a) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace per-screen interface versions and the separate display options with interface sets chosen for the whole client: built-in Lazer, Stable and g0v0, plus the player's own sets.

**Architecture:** A new `RitsuInterfaceSetStore` (folder `ritsu/interfaces/sets/`) holds the sets and the active set. Today's `RitsuInterfaceStore` becomes a per-screen view over it, so `RitsuInterfaceLayouts`, the edit session and the workshops keep their shape: a screen's "active version" is the active set's entry for that screen, and saving a version saves into a set. A small `RitsuInterfaceSetSync` keeps the old configuration values (`ToriiLegacyFooterUseSkin`, `ToriiLegacySongSelectFooter`, `ToriiStableResults`, `UseV2ResultsScreen`) derived from the active set, so the code that reads them (Song Select, footer, results, leaderboard) is unchanged. A one-time conversion turns the old per-screen folders and options into sets without touching the old folders.

**Tech Stack:** C# / osu!framework (Ritsu fork of the Torii client), NUnit tests in `osu.Game.Tests`.

**Spec:** `docs/superpowers/specs/2026-12-07-interface-sets-design.md`

## Global Constraints

- Never write to skins, the realm or linked osu!lazer data. Sets live in Ritsu's own data, `ritsu/interfaces/sets/`, shared by every profile.
- The old `ritsu/interfaces/gameplay/` and `ritsu/interfaces/song-select/` folders are left in place, unchanged (no deletion, no rewrite).
- Choosing a built-in set must look exactly like today's matching options: Lazer = stable song select off, Legacy footer off, results Default, no Gameplay or Song Select interface; Stable = stable song select on, results Legacy, no interfaces; g0v0 = Lazer with results Modern V2.
- Built-in sets are read only; IDs are stable internal strings: `ritsu.lazer`, `ritsu.stable`, `ritsu.g0v0`. Names: "Lazer", "Stable", "g0v0". Default active set: `ritsu.lazer`.
- Changes to a built-in set are a draft; **Save** creates a copy named "<name> (copy)" (made unique as today's names are), which becomes the selected and active set. Discarding leaves nothing behind.
- The setting "skin interfaces override the current interface" (`RitsuSkinInterfacesOverride`) stays as it is.
- The score simulation is unchanged in 2a. The stable font (Aller) and unslanted song select options stay.
- Auth, score submission and telemetry stay disabled. CRLF C# files (edit with Python bytes, never `sed -i`), no `object.Equals`, framework changes into `patches/framework-offline.patch`. Game UI follows `skills/ritsu-ui/SKILL.md`.
- Commit locally only; end each commit message with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Docs only after Nathan's in-game review.

## Review Focus

1. **A player who never opens the workshop** keeps exactly today's screens after the conversion, whatever combination of the old options they had. (Task 3: `ConversionPicksTheMatchingBuiltInSet`, `ConversionKeepsLegacyFooterAsALayout`.)
2. **Switching sets while Song Select is open** changes it the way flipping the old option did (stable chrome, 1366×768 shape, footer). (Task 4: `SwitchingSetsRebuildsSongSelect`.)
3. **Saving in the in-game editor (Ctrl+Shift+S) while a built-in set is active** creates and activates a copy; the built-in set is unchanged. (Task 5: `InGameEditorCopiesABuiltInSet`.)
4. **A damaged set file**, or the active set's file deleted by hand: the client falls back to Lazer and keeps working; the file is left on disk. (Task 1: `DamagedSetFileIsLeftInPlace`, `MissingActiveSetFallsBackToLazer`.)
5. **Deleting the active player set** in a workshop: Lazer becomes active and every screen follows. (Task 5: `DeletingTheActiveSetActivatesLazer`.)

---

## File structure

- Create `client/osu.Game/Skinning/Interfaces/RitsuInterfaceSet.cs` — the set model and the three built-in sets.
- Create `client/osu.Game/Skinning/Interfaces/RitsuInterfaceSetStore.cs` — player sets on disk, built-ins, active set, edits that copy built-ins.
- Create `client/osu.Game/Skinning/Interfaces/RitsuInterfaceFolder.cs` — read-only reader of the old per-screen folders (today's `RitsuInterfaceStore` loading code, moved).
- Modify `client/osu.Game/Skinning/Interfaces/RitsuInterfaceStore.cs` — becomes the per-screen view.
- Create `client/osu.Game/Skinning/Interfaces/RitsuInterfaceSetConversion.cs` — one-time conversion.
- Create `client/osu.Game/Skinning/Interfaces/RitsuInterfaceSetSync.cs` — derives the old config values from the active set.
- Create `client/osu.Game/Overlays/Settings/Sections/UserInterface/InterfaceSetSettings.cs` — the **Interface set** dropdown.
- Modify the settings, welcome, hint and results notice files listed in Task 4; the workshop files listed in Tasks 5 and 6.
- Tests: `client/osu.Game.Tests/NonVisual/RitsuInterfaceSetStoreTest.cs`, `RitsuInterfaceSetConversionTest.cs`, `RitsuInterfaceSetSyncTest.cs`; existing `RitsuInterfaceStoreTest.cs`, `RitsuInterfaceScreensTest.cs` and the workshop/Song Select visual tests.

Test command pattern (run from `client/`): `dotnet test osu.Game.Tests --artifacts-path <your build dir> --filter FullyQualifiedName~<Name> < /dev/null`.

---

### Task 1: Set model and set store

**Files:**
- Create: `client/osu.Game/Skinning/Interfaces/RitsuInterfaceSet.cs`, `client/osu.Game/Skinning/Interfaces/RitsuInterfaceSetStore.cs`
- Test: `client/osu.Game.Tests/NonVisual/RitsuInterfaceSetStoreTest.cs`

**Interfaces:**
- Produces:
  - `public class RitsuInterfaceSet` with `const int CURRENT_FORMAT = 1`; `int FormatVersion`; `string ID` (new GUID by default); `string Name`; `RitsuInterfaceVersion? Gameplay`; `RitsuComponentVersion PlayMenuStart` (default `Lazer`); `RitsuInterfaceVersion? PlayMenu`; `ResultsScreenStyle Results` (default `Default`); `[JsonIgnore] bool IsBuiltIn`; `RitsuInterfaceSet Copy(string name)` (new set ID, entries deep-copied with `RitsuInterfaceVersion.Duplicate`, `IsBuiltIn = false`); `RitsuInterfaceVersion? EntryFor(RitsuInterfaceScreen screen)`; `void SetEntry(RitsuInterfaceScreen screen, RitsuInterfaceVersion? version)`.
  - `public static class RitsuBuiltInSets` with `const string LAZER = "ritsu.lazer", STABLE = "ritsu.stable", G0V0 = "ritsu.g0v0"` and `IReadOnlyList<RitsuInterfaceSet> All` (Lazer: start Lazer, Results Default; Stable: start Stable, Results Legacy; g0v0: start Lazer, Results V2; no entries; fresh instances each call so callers can't mutate them).
  - `public class RitsuInterfaceSetStore(Storage gameStorage)`: folder `ritsu/interfaces/sets`; `IReadOnlyList<RitsuInterfaceSet> Sets` (built-ins first, then player sets by file name); `IReadOnlyList<string> FailedFiles`; `string ActiveID { get; set; }` (stored in `active.json`, falls back to `ritsu.lazer` when missing or unknown); `RitsuInterfaceSet Active`; `RitsuInterfaceSet? Get(string id)`; `string Edit(string id, Action<RitsuInterfaceSet> change)` (built-in or unknown ID → copy of that built-in, or of the active set for an unknown ID, named "<name> (copy)" made unique, then `change`, then save; player set → `change` then save; returns the ID saved under; does not change `ActiveID`); `void Delete(string id)` (no-op for built-ins; deleting the active set sets `ActiveID = ritsu.lazer`); `string UniqueName(string name)`; `event Action? Changed`.
  - Files written with `LocalDurableFile.WriteText`, read with the same file-or-backup logic as today's store; unreadable files are skipped, listed in `FailedFiles` and left on disk.

- [ ] **Step 1: Write the failing tests** in `RitsuInterfaceSetStoreTest` (`TemporaryNativeStorage`, as `RitsuInterfaceStoreTest` does):
  - `BuiltInSetsComeFirst`: a new store lists IDs `ritsu.lazer`, `ritsu.stable`, `ritsu.g0v0` in that order, all `IsBuiltIn`; `Active.ID == "ritsu.lazer"`; Stable has `PlayMenuStart == Stable` and `Results == Legacy`; g0v0 has `Results == V2`.
  - `EditingABuiltInSetCreatesACopy`: `Edit("ritsu.stable", s => s.Results = ResultsScreenStyle.V2)` returns a new ID; that set is named "Stable (copy)", has `PlayMenuStart == Stable`, `Results == V2`; `Get("ritsu.stable").Results` is still `Legacy`; a second store on the same storage lists the copy.
  - `EditingAnUnknownIdCopiesTheActiveSet`: with `ActiveID = "ritsu.g0v0"`, `Edit("new-id", s => s.Name = "Mine")` returns an ID whose set has `Results == V2` and name "Mine".
  - `ActiveSetIsRemembered`: set `ActiveID` to a player set, reopen → same `ActiveID`.
  - `MissingActiveSetFallsBackToLazer`: active player set's file deleted from disk, reopen → `ActiveID == "ritsu.lazer"`.
  - `DamagedSetFileIsLeftInPlace`: write `broken.json` with `{`, reopen → listed in `FailedFiles`, file still on disk with the same bytes, `Sets.Count == 3`.
  - `DeletingTheActivePlayerSetActivatesLazer`; `BuiltInSetsCannotBeDeleted`.
  - `SetKeepsItsScreens`: a player set with a two-layer Gameplay version and a Play menu version survives save and reload (layer names, element positions).

- [ ] **Step 2: Run** `--filter FullyQualifiedName~RitsuInterfaceSetStoreTest` — Expected: build FAIL (types missing).
- [ ] **Step 3: Implement** `RitsuInterfaceSet`, `RitsuBuiltInSets`, `RitsuInterfaceSetStore` as above.
- [ ] **Step 4: Run** the same filter — Expected: all PASS.
- [ ] **Step 5: Commit** `feat(interfaces): interface sets and their store`.

### Task 2: Per-screen view over the sets

**Files:**
- Create: `client/osu.Game/Skinning/Interfaces/RitsuInterfaceFolder.cs`
- Modify: `client/osu.Game/Skinning/Interfaces/RitsuInterfaceStore.cs`, `client/osu.Game/OsuGameBase.cs:360-380`, callers of `Store.Save` (`WorkshopInterfaceEditor.cs`, `SkinWorkshopScreen.cs`, `RitsuInterfaceEditSession.cs`)
- Test: `client/osu.Game.Tests/NonVisual/RitsuInterfaceStoreTest.cs`, `RitsuInterfaceScreensTest.cs`, new `RitsuInterfaceFolderTest.cs`

**Interfaces:**
- Consumes: Task 1's `RitsuInterfaceSetStore`, `RitsuInterfaceSet.EntryFor/SetEntry`, `Edit`.
- Produces:
  - `public class RitsuInterfaceFolder(Storage gameStorage, RitsuInterfaceScreen screen)`: read-only; `IReadOnlyList<RitsuInterfaceVersion> Versions`, `string? ActiveID`, `IReadOnlyList<string> FailedFiles` — exactly today's loading of `ritsu/interfaces/gameplay` or `ritsu/interfaces/song-select` (format 1 read as one list, backups), no writes ever.
  - `RitsuInterfaceStore(RitsuInterfaceSetStore sets, RitsuInterfaceScreen screen)`; the old `RitsuInterfaceStore(Storage, RitsuInterfaceScreen = Gameplay)` constructor stays for tests and builds its own `RitsuInterfaceSetStore` on that storage.
  - `RitsuInterfaceSetStore Sets`; `RitsuInterfaceScreen Screen`; `RitsuInterfaceVersion? Active` = active set's entry for this screen (its `ID` and `Name` are the set's); `string ActiveID { get; set; }` = the set store's; `string Save(RitsuInterfaceVersion version)` = `Sets.Edit(version.ID, s => { s.SetEntry(Screen, version); s.Name = version.Name unless the edit made a copy })`, sets `version.ID` to the returned ID, returns it; `void Delete(string id)` → `Sets.Delete`; `event Action? Changed` forwards `Sets.Changed`; `IReadOnlyList<string> FailedFiles` → `Sets.FailedFiles`. `Versions` is removed; callers use `Sets.Sets`.
  - Every caller that did `Store.Save(x); Store.ActiveID = x.ID` (or of a clone) uses the returned ID: `Store.ActiveID = Store.Save(...)`.
  - `OsuGameBase` caches one `RitsuInterfaceSetStore` and builds both screen views on it.

- [ ] **Step 1: Write / adapt the failing tests:**
  - Move the format-1, backup and damaged-file tests of `RitsuInterfaceStoreTest` to `RitsuInterfaceFolderTest` against `RitsuInterfaceFolder`, adding `FolderIsNeverWritten` (files' bytes and timestamps unchanged after reading).
  - In `RitsuInterfaceStoreTest`: `SaveAndReloadKeepsLayersAndOrder` now asserts through a second view on the same storage; new `ScreensShareTheActiveSet` (Gameplay view and Song Select view on one set store: saving a Gameplay version and making it active makes the Song Select view's `ActiveID` the same set, and its `Active` is null until a Play menu entry is saved); new `SavingOnABuiltInSetReturnsACopy` (`ActiveID = "ritsu.stable"`, `Save(version with ID ritsu.stable)` returns another ID; Gameplay entry of that copy has the version's layers; Stable unchanged).
  - `RitsuInterfaceScreensTest.SongSelectVersionsLiveInTheirOwnFolder` becomes `SetsLiveInTheSetsFolder` (files under `ritsu/interfaces/sets`, nothing written under `gameplay` or `song-select`).
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~RitsuInterfaceStoreTest|FullyQualifiedName~RitsuInterfaceFolderTest|FullyQualifiedName~RitsuInterfaceScreensTest"` — Expected: FAIL (build or assertions).
- [ ] **Step 3: Implement** `RitsuInterfaceFolder`, the view, the `OsuGameBase` wiring and the callers.
- [ ] **Step 4: Run** the filter above, then the workshop suite (`--filter "FullyQualifiedName~SkinWorkshop|FullyQualifiedName~Interface|FullyQualifiedName~SongSelectInterface|FullyQualifiedName~SongSelectFooterInterface"`) — Expected: the store tests PASS; the suite has no failure that was not there before Task 1, except tests that list versions (fixed in Task 5) — ledger each such failure by name.
- [ ] **Step 5: Commit** `feat(interfaces): screens read and save their interface through the active set`.

### Task 3: One-time conversion

**Files:**
- Create: `client/osu.Game/Skinning/Interfaces/RitsuInterfaceSetConversion.cs`
- Modify: `client/osu.Game/Configuration/OsuConfigManager.cs` (new `OsuSetting.RitsuInterfaceSetsConverted`, default `false`), `client/osu.Game/OsuGameBase.cs` (run once after the existing one-time conversions, before the sync of Task 4 starts)
- Test: `client/osu.Game.Tests/NonVisual/RitsuInterfaceSetConversionTest.cs`

**Interfaces:**
- Consumes: `RitsuInterfaceFolder`, `RitsuInterfaceSetStore`.
- Produces: `public static class RitsuInterfaceSetConversion` with `public record OldOptions(bool StableSongSelect, bool LegacyFooter, ResultsScreenStyle Results)` and `public static void Run(Storage gameStorage, RitsuInterfaceSetStore sets, OldOptions options)`. `OsuGameBase` builds `OldOptions` from `ToriiLegacyFooterUseSkin`, `ToriiLegacySongSelectFooter` and `ToriiStableResults`/`UseV2ResultsScreen` (Legacy wins over V2, as `ResultsSettings` shows them today), calls `Run`, then sets `RitsuInterfaceSetsConverted = true`.

Conversion rules (from the spec):
- Each saved Gameplay version → a player set with that Gameplay entry, named after it; each saved Song Select version → a player set with that Play menu entry, named after it. Other screens from Lazer; `PlayMenuStart` = Stable if `StableSongSelect`, else Lazer.
- Active set: if neither old folder has an active version, `LegacyFooter` is off or `StableSongSelect` is on, and `(StableSongSelect, Results)` is `(false, Default)` → Lazer, `(true, Legacy)` → Stable, `(false, V2)` → g0v0: that built-in set. Otherwise create **My interface**: Gameplay = active Gameplay version (or none), Play menu = active Song Select version, or — when there is none and `LegacyFooter` is on with `StableSongSelect` off — a Play menu version whose footer and Back button frames are Stable (`RitsuMainComponent` elements for `RitsuSongSelectComponents.FOOTER` and `BACK_BUTTON` with version Stable, default places, as the Interface Workshop writes them), `PlayMenuStart` from `StableSongSelect`, `Results` from the options; make it active.

- [ ] **Step 1: Write the failing tests** (`TemporaryNativeStorage`, old folders written as today's store writes them):
  - `ConversionPicksTheMatchingBuiltInSet` (three cases: Lazer, Stable, g0v0; no player set created).
  - `ConversionCreatesMyInterfaceForOtherCombinations` (stable song select on + results V2 → "My interface", start Stable, Results V2, active).
  - `ConversionKeepsLegacyFooterAsALayout` (legacy footer on, stable off → My interface whose Play menu has footer and Back frames at version Stable).
  - `ConversionTurnsVersionsIntoSets` (two Gameplay versions, one Song Select version, Gameplay "Competition" active → three named sets plus My interface combining the active ones; My interface active).
  - `ConversionLeavesOldFoldersUntouched` (bytes of every old file unchanged; nothing added there).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~RitsuInterfaceSetConversionTest` — Expected: build FAIL.
- [ ] **Step 3: Implement** the conversion and its once-only call in `OsuGameBase`.
- [ ] **Step 4: Run** the filter — Expected: PASS.
- [ ] **Step 5: Commit** `feat(interfaces): convert saved versions and display options into sets once`.

### Task 4: The active set drives the display options; the settings show the set

**Files:**
- Create: `client/osu.Game/Skinning/Interfaces/RitsuInterfaceSetSync.cs`, `client/osu.Game/Overlays/Settings/Sections/UserInterface/InterfaceSetSettings.cs`
- Modify: `OsuGameBase.cs` (create the sync after the conversion), `Overlays/Settings/Sections/UserInterfaceSection.cs` (add `InterfaceSetSettings` first), `Overlays/Settings/Sections/Torii/ToriiSongSelectSettings.cs` (remove the **Legacy (stable-style) song select**, **Legacy (stable-style) results screen** and **Legacy footer** checkboxes and their sync code), `Overlays/Settings/Sections/UserInterface/ResultsSettings.cs` (remove the **Results style** dropdown; drop the subsection if empty), `Overlays/ToriiWelcome/ScreenToriiOptions.cs`, `OsuGame.cs:1687-1703` (the two stable song select hints), `Overlays/ToriiBriefing/ToriiResultsNoticeOverlay.cs:163-180`
- Test: `client/osu.Game.Tests/NonVisual/RitsuInterfaceSetSyncTest.cs`, `client/osu.Game.Tests/Visual/SongSelect/TestSceneSongSelectInterface.cs`

**Interfaces:**
- Consumes: `RitsuInterfaceSetStore`.
- Produces:
  - `public class RitsuInterfaceSetSync(RitsuInterfaceSetStore sets, OsuConfigManager config)`: on creation and on every `sets.Changed`, writes `ToriiLegacyFooterUseSkin = Active.PlayMenuStart == Stable`, `ToriiLegacySongSelectFooter = false`, `ToriiStableResults = Active.Results == Legacy`, `UseV2ResultsScreen = Active.Results == V2`; `Bindable<bool> StableSwitch` — true while `ritsu.stable` is active; setting it true activates `ritsu.stable`, false activates `ritsu.lazer`. Cached in `OsuGameBase` (offline only, like the stores).
  - `InterfaceSetSettings`: a `FormDropdown` **Interface set** listing `sets.Sets` by name (built-ins first), current = active set, hint: "Chooses how every screen looks: Lazer, Stable, g0v0 or one of your sets from the workshops." Keywords include `stable`, `legacy`, `results`, `footer`, `song select`, `interface`, `set`.
  - The welcome options screen's **Legacy song select** checkbox binds to `StableSwitch`; its **Stable results** checkbox is removed. Both hints' `Toggle` bind to `StableSwitch`. The results notice's **Lazer Classic** button activates `ritsu.lazer`, **Torii (Stable)** activates `ritsu.stable`; its text presents the **g0v0** set.

- [ ] **Step 1: Write the failing tests:**
  - `RitsuInterfaceSetSyncTest` (`OsuConfigManager` on a `TemporaryNativeStorage`): `BuiltInSetsGiveTodaysOptions` (each built-in → the four values above); `PlayerSetDrivesTheOptions` (player set start Stable, Results V2 → `ToriiLegacyFooterUseSkin` true, `UseV2ResultsScreen` true, `ToriiStableResults` false); `StableSwitchSwitchesSets`.
  - `TestSceneSongSelectInterface.SwitchingSetsRebuildsSongSelect`: with Song Select open and Lazer active, activating Stable shows the stable chrome (the stable search/top panel present, as the existing stable-option test checks it) and back to Lazer hides it.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~RitsuInterfaceSetSyncTest|FullyQualifiedName~TestSceneSongSelectInterface"` — Expected: FAIL.
- [ ] **Step 3: Implement** the sync, the settings subsection, and the removals/rebinds listed above.
- [ ] **Step 4: Run** the filter, then the Song Select, footer and results suites (`--filter "FullyQualifiedName~SongSelect|FullyQualifiedName~Footer|FullyQualifiedName~Ranking|FullyQualifiedName~Results"`) — Expected: the new tests PASS; failures only those of the baseline before Task 1 (compare lists, not counts).
- [ ] **Step 5: Commit** `feat(interfaces): one interface set choice replaces the display options`.

### Task 5: Sets list in both workshops and the in-game editor

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopInterfaceVersionList.cs` (becomes the sets list; rename the class to `WorkshopInterfaceSetList` and the row to `WorkshopInterfaceSetRow`), `WorkshopInterfaceEditor.cs` (`Activate`, `NewVersion`, `Rename`, `Duplicate`, `Delete`, `Save` on sets), `SkinWorkshopScreen.cs`, `client/osu.Game/Screens/InterfaceWorkshop/InterfaceWorkshopScreen.cs`, `client/osu.Game/Overlays/SkinEditor/RitsuInterfaceEditSession.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopGameplay.cs`, `TestSceneInterfaceWorkshop.cs`, `TestSceneInterfaceEditing.cs`

**Interfaces:**
- Consumes: `RitsuInterfaceStore.Sets`, `Save` returning the ID, `RitsuInterfaceSetStore.Edit/Delete/UniqueName`.
- Produces:
  - The section title is **Sets**; rows list `Sets.Sets`; built-in rows show a lock icon and have no Rename/Delete in their context menu; the active row is marked as today's active version is. Summary text: "N sets".
  - **New** creates a copy of the selected set (`Sets.Edit(unknown ID, ...)` with a unique name "New set") and selects it; **Duplicate** copies that set ("<name> (copy)").
  - Selecting a row makes that set active (as **Versions** does today).
  - Editing while a built-in set is selected is a draft; **Save** stores it through `Store.Save`, which returns the copy's ID, and that ID becomes active. Discard leaves no set behind.
  - The in-game editor's session saves the same way: on a built-in set, the copy is created and activated.

- [ ] **Step 1: Write the failing tests:**
  - `TestSceneWorkshopGameplay.SetsListShowsBuiltInSetsLocked` (three built-in rows first with the lock; no Delete in their menu).
  - `TestSceneWorkshopGameplay.SavingOnABuiltInSetCreatesACopy` (Lazer active, move an element, Save → a row "Lazer (copy)" is active; Lazer's Gameplay entry is still none).
  - `TestSceneWorkshopGameplay.DiscardOnABuiltInSetLeavesNoSet`.
  - `TestSceneInterfaceWorkshop.SetsAreSharedBetweenWorkshops` (a set created in the Interface Workshop appears and is active in the Skin Workshop's list).
  - `TestSceneInterfaceWorkshop.DeletingTheActiveSetActivatesLazer`.
  - `TestSceneInterfaceEditing.InGameEditorCopiesABuiltInSet` (Stable active, edit Song Select in the in-game editor, save → active set is a copy named "Stable (copy)" with the change; Stable unchanged).
  - Update the existing tests that counted or named versions to sets.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~TestSceneWorkshopGameplay|FullyQualifiedName~TestSceneInterfaceWorkshop|FullyQualifiedName~TestSceneInterfaceEditing"` — Expected: the new tests FAIL.
- [ ] **Step 3: Implement** the list, editor and session changes.
- [ ] **Step 4: Run** the filter, then the workshop suite of Task 2 — Expected: all PASS.
- [ ] **Step 5: Commit** `feat(workshop): sets list shared by both workshops`.

### Task 6: Play menu name, Starting point and Results category

**Files:**
- Modify: `client/osu.Game/Screens/InterfaceWorkshop/InterfaceWorkshopCategory.cs` (`[Description("Play menu")] SongSelect`, add `[Description("Results")] Results`), `InterfaceWorkshopScreen.cs` (category list, Results category), `WorkshopSongSelectEditor.cs` (Starting point row), `client/osu.Game/Skinning/Interfaces/RitsuInterfaceVersion.cs` (only if the draft must carry the starting point: `RitsuComponentVersion? StartingPoint`, serialised only when set)
- Create: `client/osu.Game/Screens/InterfaceWorkshop/WorkshopResultsEditor.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceWorkshop.cs`

**Interfaces:**
- Consumes: Task 5's save flow; `WorkshopInterfaceEditor.SetVersion(string componentID, RitsuComponentVersion version)`.
- Produces:
  - Category list: **Play menu**, **Results**. Internal identifiers (`RitsuInterfaceScreen.SongSelect`, `song-select.*` component IDs) unchanged.
  - Play menu category, under **Element** or as the first row of the right column: **Starting point** (Lazer / Stable). Changing it calls `SetVersion` for every main component in `RitsuSongSelectComponents.All` with the new version, as one undoable change, and records the starting point in the draft; Save writes it to the set's `PlayMenuStart`.
  - Results category: centre shows a short text ("The results screen can't be arranged yet. Choose its style here."); right column: **Style** dropdown (Default, Modern V2, Legacy) as a draft; Save stores it through `Sets.Edit` (built-in → copy, activated); the footer's unsaved state and Discard work as for the other categories.

- [ ] **Step 1: Write the failing tests** in `TestSceneInterfaceWorkshop`:
  - `CategoriesArePlayMenuAndResults` (row texts "Play menu", "Results").
  - `StartingPointSwitchesEveryMainComponent` (Lazer → Stable: every main component's version is Stable; one Undo restores all).
  - `StartingPointIsSavedToTheSet` (save → active set's `PlayMenuStart == Stable`).
  - `ResultsStyleOnABuiltInSetSavesACopy` (Lazer active, Style → Legacy, Save → active set "Lazer (copy)" with `Results == Legacy`; Lazer unchanged; Discard instead leaves no set).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneInterfaceWorkshop` — Expected: the new tests FAIL.
- [ ] **Step 3: Implement** the category, the row and the Results editor.
- [ ] **Step 4: Run** the filter, then the whole workshop suite, Song Select, HUD, footer/navigation and osu! ruleset suites as in part 1b — Expected: new tests PASS; other failures only those of the baselines recorded before Task 1.
- [ ] **Step 5: Commit** `feat(interface-workshop): Play menu, Starting point and Results style`.

---

## Before Task 1

Record baselines (failure lists) of the Song Select, HUD, footer/navigation, results/ranking and osu! ruleset suites at the current HEAD, in the ledger, so later runs compare lists.

## After Task 6

Final review of the whole branch range by Codex Sol, one fix pass (each fix with a test that failed first), then stop for Nathan's in-game review. Docs (CHANGELOG, GUIDE, ROADMAP, VALIDATION, ritsu-ui guide) only after that review.
