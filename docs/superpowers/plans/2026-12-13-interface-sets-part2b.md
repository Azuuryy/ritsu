# Interface sets part 2b Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Top bar and osu! Play button as Play menu main components, and a Test mode in the Interface Workshop.

**Architecture:** Both new components reuse `RitsuMainComponentSlot`: the game's `Toolbar` owns the top bar slot, `ScreenStackFooter` owns the Play button slot (the logo already follows the footer). Test mode filters the preview's input queues to an allow list and gives the preview a config that is never saved.

**Tech Stack:** C# / .NET 10, osu!framework fork, NUnit (non-visual and headless visual tests).

**Spec:** `docs/superpowers/specs/2026-12-13-interface-sets-part2b-design.md`

## Global Constraints

- Never write to skins, the realm or linked osu!lazer data. Test mode writes nothing at all, game settings included.
- A lazer set whose top bar and Play button were never changed behaves as today.
- Auth, score submission and telemetry stay disabled.
- C# files CRLF (Edit tool or Python bytes, never `sed -i`; new files CRLF with BOM); no `object.Equals`; no new NuGet package; framework changes in `patches/framework-offline.patch`.
- UI follows `skills/ritsu-ui`. No docs (CHANGELOG, README, ROADMAP, GUIDE, VALIDATION, ritsu-ui) before Nathan's review. No GPU captures.
- Local commits only, the task's files only, never `ProfilerSettings.cs` or `RitsuFrameProfilerController.cs`; end messages with the session's attribution line.

Paths below are under `client/`. Build and test (from the repository root, `$S` = the session scratchpad):

```bash
dotnet build client/osu.Game.Tests --artifacts-path $S/build-claude < /dev/null
dotnet test client/osu.Game.Tests --no-build --artifacts-path $S/build-claude --filter "<filter>" < /dev/null
```

`BASE_FILTER` = `FullyQualifiedName~Interface|FullyQualifiedName~TestSceneSongSelect|FullyQualifiedName~Toolbar`

## Review Focus

1. **Hidden bar, hotkeys.** With no top bar, Ctrl+O, the toolbar's other shortcuts and ruleset shortcuts still work (Task 1).
2. **Hidden bar, clicks.** The 40 px strip the bar occupied takes clicks for the screen under it (Task 1).
3. **Leaving by any path** (Back, gameplay, editor, another screen pushed, game exit) restores the bar and the logo (Tasks 1, 2).
4. **A skin change** while the stable Play button shows, to a skin with or without `menu-osu`, updates it (Task 2).
5. **Dropdown menus in Test mode** ("Manage collections…", links in the beatmap panel) open nothing outside the preview (Task 4).

---

### Task 0: Baseline

- [ ] **Step 1:** Build, run `BASE_FILTER`, save the names of the failing tests to `.superpowers/sdd/2026-12-13-interface-sets-part2b/baseline-failures.txt`. Later tasks may add no name to it.

### Task 1: Top bar component

**Files:**
- Modify: `osu.Game/Skinning/Interfaces/RitsuSongSelectComponents.cs`, `osu.Game/Overlays/Toolbar/Toolbar.cs`, `osu.Game/Screens/Select/SongSelect.cs` (slots, `SlotFor`), `osu.Game/OsuGame.cs` (`UpdateAfterChildren`, auto-hide)
- Test: Create `osu.Game.Tests/Visual/Navigation/TestSceneRitsuTopBar.cs` (an `OsuGameTestScene`: the margin needs the real game)

**Interfaces:**
- Produces in `RitsuSongSelectComponents`: `const string TOP_BAR = "song-select.top-bar"`, name `"Top bar"`, versions Lazer and Stable; `IReadOnlyList<string> Chrome = { TOP_BAR }`; `All = OnScreen + InFooter + Chrome`. `InFooter` is unchanged (the set conversion depends on it).
- Produces in `Toolbar`: `internal readonly RitsuMainComponentSlot TopBarSlot` (`ManagesVisibility = false`); `internal bool RemovedByInterface { get; }` (true when the slot shows the stable version, or a hidden layer drives it).
- Produces in `SongSelect`: `protected virtual Toolbar? TopBarOwner => (game as OsuGame)?.Toolbar;`, used by `SlotFor` for `TOP_BAR` only while this screen is current and `AllowLegacyFooterSkinning`.

**Behaviour that the code must give:**
- The toolbar's background, buttons and hover interceptor become the slot's Lazer content; the `Toolbar` drawable keeps its own position and height, so a moved bar does not reflow screens.
- Removed means invisible but still updating (`AlwaysPresent` content at alpha 0, never `Hide()` on it: its buttons own hotkeys), and no positional input, the overlay's own blocking included.
- Removed means a top margin of 0 for the screen and for overlays, no hover reveal, and `ToggleToolbar` does not bring it back.
- Default version without a frame: Stable when `OsuSetting.ToriiLegacyFooterUseSkin` is on, else Lazer.
- The slot is released when Song Select stops being current. It is **not** released while the mod select or another footer overlay is open (the bar coming back would move the whole screen).

- [ ] **Step 1: Write the failing tests** in `TestSceneRitsuTopBar`:
  - `LazerSongSelectKeepsTheBar`: `Game.Toolbar.RemovedByInterface` false, screen top margin == `Toolbar.HEIGHT`.
  - `StableSongSelectHasNoBar`: set the option on, open Song Select; removed true, margin 0.
  - `BarReturnsOnLeaving`: exit to the main menu, and separately push gameplay then exit: removed false, margin back.
  - `HotkeysWorkWithoutTheBar`: Ctrl+O opens settings; Ctrl+T leaves the bar removed.
  - `ClickInTheBarStripReachesTheScreen`: with no bar, a click at y = 20 is received by a Song Select drawable, not the toolbar.
  - `ModSelectDoesNotBringTheBarBack`.
  - `AddedLazerBarShows`: a saved set with a Stable starting point and a `TOP_BAR` frame in the Lazer version shows the bar.
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~TestSceneRitsuTopBar"`. Expected: compile errors, then failures.
- [ ] **Step 3:** Implement. `RitsuHiddenMainComponent` calls `Hide()` on parts: give the slot's part for the toolbar no visible effect from that call by letting `Toolbar` read `Driver is RitsuHiddenMainComponent` and apply its own removal.
- [ ] **Step 4:** Run the new tests (all pass), then `BASE_FILTER` (no new name against the baseline).
- [ ] **Step 5:** Commit `feat(interfaces): the top bar is a Play menu component`.

### Task 2: Play button component

**Files:**
- Modify: `RitsuSongSelectComponents.cs`, `osu.Game/Screens/Footer/ScreenStackFooter.cs`, `ScreenFooter.cs`, `SongSelect.cs` (`LogoArriving`, `LogoSuspending`, `LogoExiting`)
- Create: `osu.Game/Screens/Footer/RitsuStablePlayButton.cs`
- Test: Create `osu.Game.Tests/Visual/SongSelect/TestSceneSongSelectPlayButton.cs`

**Interfaces:**
- Consumes: `Chrome` from Task 1.
- Produces: `const string PLAY_BUTTON = "song-select.play-button"`, name `"Play button"`, both versions, added to `Chrome`; `ScreenStackFooter.PlayButtonSlot`, returned by `SlotFor` under the footer's rules, released by `ReleaseSlots()`.
- `RitsuStablePlayButton(Action clicked)`: a skinnable button drawing `menu-osu` at its skin size in the 1366×768 space, bottom right; `bool HasTexture`; rebuilds on skin change.

**Behaviour:** the lazer version is the footer's `logoTrackingContainer` (moving the frame moves the facade, the logo follows); the frame's scale also multiplies the logo's `logo_scale`. The stable version hides the logo and draws the button, whose click runs the same action as `logo.Action`; without `menu-osu` the logo stays. Default version: as the top bar.

- [ ] **Step 1: Write the failing tests:** `LazerLogoStaysInPlace` (logo position equal to today's, within 1 px), `MovedFrameMovesTheLogo`, `StableSkinShowsItsButton` (test skin resource with `menu-osu`), `StableWithoutTextureKeepsTheLogo`, `SkinChangeUpdatesTheButton`, `BothVersionsStartTheSameAction` (count `OnStart`), `LogoRestoredAfterLeaving`.
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~TestSceneSongSelectPlayButton"`; expected failures.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run the new tests, then `BASE_FILTER`.
- [ ] **Step 5:** Commit `feat(interfaces): the osu! Play button is a Play menu component`.

### Task 3: Both components in the Interface Workshop

**Files:**
- Modify: `osu.Game/Screens/InterfaceWorkshop/WorkshopSongSelectPreview.cs`, `WorkshopSongSelect.cs`, `WorkshopSongSelectEditor.cs`, `osu.Game/Screens/SkinWorkshop/WorkshopInterfaceCatalogue.cs`, `osu.Game/Skinning/Interfaces/RitsuSongSelectFrames.cs` (only if a new id is not picked up)
- Test: `osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceWorkshop.cs`

**Interfaces:**
- Consumes: `Toolbar.TopBarSlot`, `SongSelect.TopBarOwner`, `PlayButtonSlot`.
- Produces: `WorkshopSongSelect` overrides `TopBarOwner` with the preview's own `Toolbar`, never the game's.

**Behaviour:** the preview draws its own toolbar (no `OnHome`, no input, no hotkey registration, never bound to the game's ruleset: give it the preview's `ruleset`) and shows its own logo. `SetStartingPoint` covers both new ids. The editor sets `Slots[TOP_BAR]` and `Slots[PLAY_BUTTON]` default versions from the draft's starting point, as it does for active mods. The library tile for the stable top bar reads `Top bar — No top bar`.

- [ ] **Step 1: Write the failing tests:** `EveryComponentHasASlot` (existing assert now includes the two ids), `PreviewTopBarIsItsOwn` (not `ReferenceEquals` to the game's slot), `StableStartingPointRemovesThePreviewBar`, `LibraryChoosesNoTopBarAndUndoRestores`, `SavedChoiceSurvivesReload`, `EditingABuiltInSetCreatesACopy` for the top bar, `PreviewShortcutsDoNothing` (Ctrl+O in the workshop opens settings once, from the game's bar only).
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~TestSceneInterfaceWorkshop"`; expected failures.
- [ ] **Step 3:** Implement. If a second `Toolbar` cannot be made inert (dependencies on `OsuGame`), rule it and draw its buttons inside an input-less wrapper; ledger the ruling.
- [ ] **Step 4:** Run the workshop tests, then `BASE_FILTER`.
- [ ] **Step 5:** Commit `feat(interface-workshop): top bar and Play button in the preview`.

### Task 4: Test mode in the preview

**Files:**
- Modify: `WorkshopSongSelectPreview.cs`, `WorkshopSongSelect.cs`
- Create: `osu.Game/Screens/InterfaceWorkshop/WorkshopPreviewConfig.cs`
- Test: Create `osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceWorkshopTestMode.cs`

**Interfaces:**
- Produces: `WorkshopSongSelectPreview.TestMode` (`BindableBool`, off).
- Produces: `WorkshopPreviewConfig : OsuConfigManager`, cached by the preview in place of the game's: starts from the game's current values of `SongSelectSortingMode`, `SongSelectGroupMode`, `SongSelectCollectionFilter`, `ShowConvertedBeatmaps`, `BeatmapDetailTab`, `BeatmapDetailModsFilter` and every other setting the screen reads; `PerformSave()` returns true without writing.

**Behaviour:**
- Off: the preview takes no input (as today).
- On: the preview overrides `BuildPositionalInputSubTree` and `BuildNonPositionalInputSubTree` and keeps only drawables inside the allowed roots: the carousel, the search/sort/group controls of the shown version (with their open menus), the details area's tabs, the leaderboard's scroll container. In the leaderboard only scrolling is kept, not score clicks.
- A front-most drawable in the preview eats non-left mouse buttons, so no context menu opens.
- Keys allowed: text input in the search box, Up, Down, Left, Right. Enter, Delete, Shift+Delete, F-keys and every other global action reach nothing.
- The preview caches its own no-op link handler and collection management, so dropdown entries and links open nothing.

- [ ] **Step 1: Write the failing tests:** `OffTakesNoInput`, `ClickSelectsInThePreviewOnly` (game beatmap, ruleset, mods, track unchanged), `SearchAndSortWork`, `GameSettingsUnchanged` (every listed setting equal before and after sorting, grouping, tab changes), `EnterAndDeleteDoNothing` (no `OnStart`, no dialog, map count unchanged), `RightClickOpensNoMenu`, `ScoreClickOpensNothing`, `ManageCollectionsOpensNothing`, `BeatmapLinksOpenNothing`, `FooterDoesNothing` (mod select stays hidden).
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~TestSceneInterfaceWorkshopTestMode"`; expected failures.
- [ ] **Step 3:** Implement. An allowed action that cannot be opened without opening a blocked one stays blocked; ledger it and tell Nathan.
- [ ] **Step 4:** Run the new tests, then `BASE_FILTER`.
- [ ] **Step 5:** Commit `feat(interface-workshop): the preview can be tried`.

### Task 5: The Test button

**Files:**
- Modify: `InterfaceWorkshopScreen.cs`, `WorkshopSongSelectEditor.cs`, `osu.Game/Screens/SkinWorkshop/WorkshopInterfaceEditor.cs` (tools layer), `WorkshopGameplayPanel.cs` (disabled state)
- Test: `TestSceneInterfaceWorkshopTestMode.cs`

**Interfaces:**
- Consumes: `WorkshopSongSelectPreview.TestMode`.
- Produces: `InterfaceWorkshopScreen.TestMode` (`BindableBool`).

**Behaviour:** footer button `Test` (F5, `FontAwesome.Solid.MousePointer`, tooltip `Try the screen; nothing is changed (F5; Esc to stop)`), enabled on the Play menu only, not while comparing or browsing the library. While on: the editor's selection tools take no input, the selection is cleared, Reset/Compare/Save/Library and the settings column are disabled, the draft is kept. Escape and Back stop Test mode first. A line over the preview reads `Test mode — nothing is changed. Esc to stop.` Works in the full preview; leaving the screen stops it.

- [ ] **Step 1: Write the failing tests:** `F5StartsAndEscStops`, `NothingMovesWhileTesting` (drag on a component leaves it in place), `EditingButtonsAreDisabled`, `DraftIsKept`, `BackStopsTestingBeforeLeaving`, `OtherCategoryStopsTesting`, `WorksInFullPreview`.
- [ ] **Step 2:** Run the Test mode filter; expected failures.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run the Test mode and workshop tests, then `BASE_FILTER`.
- [ ] **Step 5:** Commit `feat(interface-workshop): Test button`.

### Final

- [ ] One review of the whole range against the spec and the Review Focus, one fix pass, then stop for Nathan's in-game review (docs after it).
