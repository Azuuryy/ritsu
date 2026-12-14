# Skin Workshop component library Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.
>
> Ritsu: Nathan asked for no subagents (2026-12-04). Execute natively, task by task, and stop after each task for his review.

**Goal:** A personal library of skin components copied from installed Legacy skins or imported, placed on the skin being retouched as ordinary step 1 retouches, plus HUD retouches (health bar, score and combo fonts) and animated layers.

**Architecture:** Components live in `ritsu/library/<id>/` (manifest + files), managed by a store beside `SkinRetouchStore`. Placing copies the component's files through `SkinRetouchStore.ImportFile` into the target skin's retouches (`Images`, `Samples`, new `Config`), so the existing `SkinRetouchResolver` draws them. The workshop gets a HUD category and, in each category, a library grid.

**Tech Stack:** C# / osu!framework, Newtonsoft.Json, NUnit visual and non-visual tests.

**Spec:** `docs/superpowers/specs/2026-12-04-skin-workshop-library-design.md` (step 1: `docs/superpowers/specs/2026-12-03-skin-workshop-retouches-design.md`)

## Global Constraints

- Never write into a skin's folder or files, or into the realm; reading them to copy is fine, also with a linked osu!lazer folder.
- A placed component never depends on the library afterwards (copy on placement, approach A).
- No automatic migration or deletion of library or retouch data. `SkinRetouches.CURRENT_VERSION` stays readable by old files: new members are optional.
- Image replacement, HUD retouches and library placement apply to Legacy skins only (`WorkshopSkinStyle.Legacy`); sound sets to every style, as step 1 samples.
- Library writes use `LocalDurableFile` (`.bak` copy), like retouches.
- UI follows `skills/ritsu-ui/references/ui-guide.md` ("Approved: Skin Workshop", "Approved: list panels"): list colours, pink accent, double-click rename, right-click menus.
- Edit `client/` directly; check with `Bootstrap.ps1`, `Verify.ps1` and the focused tests below.
- Tests are run from `client/` with `--artifacts-path C:/Users/natha/AppData/Local/Temp/claude/s/386177908401/scratchpad/build-main`.

## Review Focus

- A source skin lacking a layer: the copied component must carry the file the game actually drew (default skin), not an empty layer. Test in Task 4.
- A component with fewer animation frames than the target skin: the target's extra frames must not show through. Test in Task 1.
- A font placed on a skin whose `ScorePrefix` is `fonts/score`: digits must be keyed `fonts/score-N`. Test in Task 5.
- Deleting a library component after placing it: the target's retouches and files are unchanged. Test in Task 5.
- A `component.json` from a newer version or damaged: the library skips it with a log line and keeps the others. Test in Task 3.

---

### Task 1: Animated layers and config retouches in the resolver

**Files:**
- Modify: `client/osu.Game/Skinning/Retouches/SkinRetouches.cs`
- Modify: `client/osu.Game/Skinning/Retouches/SkinRetouchResolver.cs`
- Test: `client/osu.Game.Tests/Skins/TestSceneSkinRetouchResolver.cs`

**Interfaces:**
- Produces: `SkinRetouches.Config : Dictionary<string, string>` (key = enum member name of `SkinConfiguration.LegacySetting` or `OsuSkinConfiguration`, value = the `skin.ini` text), cloned and null-repaired like `Images`.
- Produces: resolver frame rule for the animated elements `sliderb` (no separator), `sliderfollowcircle`, `scorebar-colour`, `followpoint`, `hit0`, `hit50`, `hit100`, `hit100k`, `hit300`, `hit300k`, `hit300g` (separator `-`), replacing `animation_prefixes`:
  - lookup `<base><sep>N` and `Images` has `<base><sep>0` → the imported frame N if present, else a handled null (the skin's frame N never shows);
  - lookup `<base><sep>N` and `Images` has only `<base>` → step 1 behaviour (frame 0 = the image, other frames handled null).
- Produces: `TryGetConfig` answers a `SkinConfiguration.LegacySetting` or `OsuSkinConfiguration` lookup whose name is in `Config`, parsed to `TValue` (`string`, `float`, `decimal`, `bool` from `0/1`, `int`) the way `LegacySkin` parses `skin.ini`; unparseable values are not answered.

- [ ] **Step 1: Write the failing tests** in `TestSceneSkinRetouchResolver`: `ImportedFramesHideTheSkinsExtraFrames` (Images `hit300-0`, `hit300-1`; lookup `hit300-2` → handled, texture null; `hit300-1` → imported), `SingleImageStillReplacesAnAnimation` (Images `scorebar-colour`; `scorebar-colour-0` → image, `scorebar-colour-3` → handled null), `ConfigRetouchAnswersLegacySettings` (Config `ScoreOverlap`=`-2` → `GetConfig<LegacySetting, float>` = -2; Config `CursorRotate`=`0` → `GetConfig<OsuSkinConfiguration, bool>` = false; Config `ScoreOverlap`=`abc` → not answered).
- [ ] **Step 2: Run** `dotnet test osu.Game.Tests/osu.Game.Tests.csproj ... --filter FullyQualifiedName~TestSceneSkinRetouchResolver`. Expected: the three new tests FAIL.
- [ ] **Step 3: Implement** the model member, the frame rule and the config answers.
- [ ] **Step 4: Run** the resolver, `SkinRetouch` and `TestSceneCursorRetouches` tests. Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): animated layers and config retouches`.

### Task 2: HUD colour retouches

**Files:**
- Modify: `client/osu.Game/Skinning/Retouches/RitsuSkinSetting.cs`, `SkinRetouches.cs`, `SkinRetouchResolver.cs`
- Modify: `client/osu.Game/Skinning/LegacyHealthDisplay.cs`, `LegacyScoreCounter.cs`, `LegacyDefaultComboCounter.cs`
- Test: `client/osu.Game.Tests/Skins/TestSceneSkinRetouchLookups.cs`

**Interfaces:**
- Produces: `RitsuSkinSetting.HealthBarColour`, `ScoreFontColour`, `ComboFontColour` (value type `Color4`), backed by `SkinRetouches.HealthBarColour`, `ScoreFontColour`, `ComboFontColour` (`string?`, hex like the cursor tint).
- Produces: the health bar fill (both legacy fill styles) and the score and combo counters multiply their colour by the retouch when answered, and keep their current colour otherwise.

- [ ] **Step 1: Write the failing tests** `HealthBarFillTakesTheRetouchColour`, `ScoreAndComboFontsTakeTheirRetouchColours` (load each legacy component in a skin with the retouch red; assert the fill / text drawable colour is red; without the retouch it is unchanged).
- [ ] **Step 2: Run** them. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `TestSceneSkinRetouchLookups` and the resolver tests. Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): health bar and font colour retouches`.

### Task 3: Library components and their store

**Files:**
- Create: `client/osu.Game/Skinning/Library/LibraryComponentType.cs`, `LibraryComponent.cs`, `LibraryComponentLayers.cs`, `ComponentLibraryStore.cs`
- Test: `client/osu.Game.Tests/NonVisual/ComponentLibraryStoreTest.cs`

**Interfaces:**
- Produces: `enum LibraryComponentType { HitCircle, ApproachCircle, HitCircleNumbers, SliderBall, Spinner, Cursor, HitJudgements, FollowPoint, HealthBar, ScoreFont, ComboFont, SoundSet }`.
- Produces: `LibraryComponentLayers.For(LibraryComponentType type) : IReadOnlyList<string>` — layer names relative to the type, from the spec's table: font and numbers types use glyph suffixes (`0`…`9`, `comma`, `dot`, `percent`, `x`; combo: digits and `x`; numbers: digits), the others full lookup names; animated layers list their base name (frames are found when copying). Also `LibraryComponentLayers.ConfigKeys(type) : IReadOnlyList<string>` (fonts: `ScoreOverlap`/`ComboOverlap`/`HitCircleOverlap`; cursor: `CursorExpand`, `CursorCentre`, `CursorRotate`, `CursorTrailRotate`; slider ball: `AllowSliderBallTint`; animated types: `AnimationFramerate`).
- Produces: `sealed class LibraryComponent { Guid ID; int Version; string Name; LibraryComponentType Type; string? SourceSkin; Dictionary<string, string> Files /* lookup or glyph name → file name in the folder */; Dictionary<string, string> Config }`.
- Produces: `ComponentLibraryStore(Storage gameStorage)` over `ritsu/library`: `IReadOnlyList<LibraryComponent> All()`, `LibraryComponent Add(string name, LibraryComponentType type, string? sourceSkin, IReadOnlyDictionary<string, byte[]> files, IReadOnlyDictionary<string, string> config)`, `void Rename(Guid id, string name)`, `void Delete(Guid id)` (removes only that component's folder), `Stream? OpenFile(LibraryComponent component, string layer)`, `event Action? Changed`.

- [ ] **Step 1: Write the failing tests** `AddedComponentRoundTrips` (files, config, type, name survive a new store instance), `RenameKeepsFiles`, `DeleteRemovesOnlyThatComponent`, `DamagedOrNewerManifestIsSkipped` (a folder with `{` and one with `"Version": 99` → `All()` returns the valid one only), `FileNamesAreSanitised` (a layer `../x` is rejected).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~ComponentLibraryStoreTest`. Expected: FAIL (types missing).
- [ ] **Step 3: Implement** with `LocalDurableFile` for `component.json`; file names inside the folder are `<layer><@2x?><ext>`.
- [ ] **Step 4: Run** it. Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): component library store`.

### Task 4: Copying a component from a skin as drawn

**Files:**
- Create: `client/osu.Game/Skinning/Library/SkinComponentReader.cs`
- Test: `client/osu.Game.Tests/Skins/TestSceneSkinComponentReader.cs`

**Interfaces:**
- Consumes: Task 3 `LibraryComponentLayers`, `ComponentLibraryStore.Add`.
- Produces: `SkinComponentReader(SkinInfo skin, SkinRetouches retouches, IStorageResourceProvider resources, Storage gameStorage)` with `(IReadOnlyDictionary<string, byte[]> Files, IReadOnlyDictionary<string, string> Config) Read(LibraryComponentType type)`.
  - Each layer is taken from, in order: the skin's imported retouch file, the skin's own file (through a `RealmBackedResourceStore<SkinInfo>`, read-only), the default legacy skin (`Skins/Legacy` in game resources). Both `@2x` and normal files are kept; image extensions `.png`, `.jpg`.
  - Font glyph layers are read under the source skin's prefix (`ScorePrefix`, `ComboPrefix`, `HitCirclePrefix`, default `score`/`score`/`default`) and stored under the glyph name.
  - Animated layers copy frames `<base>-0`, `-1`… (no separator for `sliderb`) until the first missing one, else the single `<base>` file.
  - Config: the type's `ConfigKeys` present in the skin's configuration or retouch `Config` (retouch wins).
  - Sound sets read the step 1 sample list (`WorkshopFileTargets.For(Sounds, …)` keys).

- [ ] **Step 1: Write the failing tests** with a test skin imported from a folder holding `hitcircle.png`, `scorebar-colour-0.png`, `scorebar-colour-1.png`, `fonts/score-0.png`…`-9.png` and `skin.ini` `ScorePrefix: fonts/score`, `ScoreOverlap: -2`: `MissingLayerComesFromTheDefaultSkin` (HitCircle → `hitcircleoverlay` present, bytes equal to the default skin's), `AnimatedLayerKeepsItsFrames` (HealthBar → `scorebar-colour-0`, `scorebar-colour-1`), `FontIsReadThroughThePrefix` (ScoreFont → glyph `0` present, config `ScoreOverlap` = `-2`), `RetouchImportWins` (retouch `hitcircle` → the imported bytes), `ReadingLeavesTheSkinUnchanged` (realm file hashes and count identical before and after).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneSkinComponentReader`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** it. Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): copy components from installed skins`.

### Task 5: Placing a component on a skin's retouches

**Files:**
- Create: `client/osu.Game/Skinning/Library/LibraryPlacement.cs`
- Test: `client/osu.Game.Tests/NonVisual/LibraryPlacementTest.cs`

**Interfaces:**
- Consumes: Task 3 store, `SkinRetouchStore.ImportFile(Guid skinId, string sourcePath, string kind, string name)`.
- Produces: `static void LibraryPlacement.Place(LibraryComponent component, ComponentLibraryStore library, SkinRetouchStore retouchStore, Guid targetSkin, ISkin targetSkinSource, SkinRetouches draft)`:
  - copies every file through `ImportFile` (kind `images` or `samples`) and sets `draft.Images[key]` / `draft.Samples[key]`; glyph layers become keys under the **target** skin's prefix (read from `targetSkinSource`);
  - removes the draft's existing keys for the component's animated bases before adding frames, so old frames do not mix with new ones;
  - sets `draft.Config` for the component's config;
  - layers the component lacks keep the target's own files (no key written).

- [ ] **Step 1: Write the failing tests** `PlacedFilesAreCopiesNotLinks` (place, delete the component from the library, the imported files still exist and the draft is unchanged), `FontFollowsTheTargetPrefix` (target `ScorePrefix` `fonts/score` → keys `fonts/score-0`…), `NewFramesReplaceOldFrames` (draft has `hit300-0..3`, component has `hit300-0..1` → only `-0`, `-1` remain), `MissingLayerKeepsTargetFile` (component without `hitcircleoverlay` → no `hitcircleoverlay` key), `ConfigIsPlaced`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~LibraryPlacementTest`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** it. Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): place library components as retouches`.

### Task 6: HUD category with its enlarged view

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopCategory.cs` (add `Hud` after `Cursor`), `WorkshopCategoryList.cs` (icon, title "HUD", Legacy only), `WorkshopSettingsPanel.cs` (rows), `WorkshopFileTarget.cs` (HUD image targets: `scorebar-bg`, `scorebar-colour`, `scorebar-ki`, `scorebar-kidanger`, `scorebar-kidanger2`, `scorebar-marker`), `WorkshopSimulation.cs` (`Shows(Hud)` true)
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopHudView.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopPreview.cs`, `TestSceneSkinWorkshop.cs`

**Interfaces:**
- Consumes: Task 2 colours.
- Produces: `WorkshopHudView : WorkshopPreview` (no playback, `BuildsOwnSkin false`, falls back to the simulation's skin) showing `LegacyHealthDisplay` at 70 % health (cache a `HealthProcessor` with `Health.Value = 0.7`), and `LegacyScoreCounter` at 1234567 and `LegacyDefaultComboCounter` at 727x beneath it, scaled to fill the 180 px view and centred. Added to `WorkshopSimulation.Cells` under `WorkshopCategory.Hud`.
- Produces: HUD rows: **Health bar colour**, **Score colour**, **Combo colour** (colour rows), then the HUD file rows.

- [ ] **Step 1: Write the failing tests** `HudViewShowsTheHealthBarAndFonts` (select Hud → the view's cell is shown, contains a `LegacyHealthDisplay` and both counters, all inside the view's bounds), `HudColourRetouchReachesTheView` (set Score colour red → the counter is red), and in `TestSceneSkinWorkshop` add `Hud` to the Legacy visible categories assertion and check it is hidden for Argon.
- [ ] **Step 2: Run** the workshop tests. Expected: new tests FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `--filter "FullyQualifiedName~SkinWorkshop|FullyQualifiedName~Retouch"`. Expected: PASS (known flaky: `LiveBeatmapSwitchReplacesPlayback`).
- [ ] **Step 5: Commit** `feat(skin-workshop): HUD category with health bar and font retouches`. Stop for Nathan's review in game.

### Task 7: Library grid, copy and import in the workshop

**Files:**
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopLibraryGrid.cs`, `WorkshopComponentThumbnail.cs`
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopSettingsPanel.cs` (a **Library** section at the top of each category's settings), `SkinWorkshopScreen.cs` (store wiring, **Copy to library**, import via file window and drop), `client/osu.Game/OsuGameBase.cs` (cache `ComponentLibraryStore` beside `SkinRetouchStore`)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopLibrary.cs`

**Interfaces:**
- Consumes: Tasks 3–5.
- Produces: category → types: Circles {HitCircle, ApproachCircle, HitCircleNumbers}, Sliders {SliderBall}, Spinners {Spinner}, Cursor {Cursor}, Hud {HealthBar, ScoreFont, ComboFont}, Elements {HitJudgements, FollowPoint}, Sounds {SoundSet}.
- Produces: the grid shows the library's components of the category's types as thumbnails (layers drawn live from the library files, stacked in layer order; fonts show `0123`; sound sets a speaker icon and the name); click places it on the draft (Task 5) and the preview updates; right-click: **Place**, **Rename** (also double-click the name), **Delete** (asks first; says placed copies stay). A **Copy to library** action on the section opens a menu of the category's types and adds the component read by Task 4 from the skin being retouched (name: `<skin name> – <type>`). **Import** builds a component from chosen or dropped files matched by skin file names; files that match no layer are listed as skipped.
- Argon and Triangles: the section is hidden except for sound sets.

- [ ] **Step 1: Write the failing tests** `CopyThenPlaceOnAnotherSkin` (copy the HealthBar of skin A, switch to skin B, click its thumbnail → B's draft has the `scorebar-*` keys, A's files and B's skin files unchanged), `RenameAndDeleteFromTheGrid` (rename by double-click; delete asks, then the thumbnail disappears and B's draft keeps its keys), `ImportMatchesFilesToLayers` (import `cursor.png`, `cursortrail.png`, `readme.txt` as Cursor → two layers, one skipped), `SectionHiddenForArgonExceptSounds`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneWorkshopLibrary`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** all workshop, retouch and library tests. Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): component library in the workshop`. Stop for Nathan's review in game.

### Task 8: Verification and documentation

**Files:**
- Modify: `GUIDE.md` (Skin Workshop section: HUD category, library: copy, import, place, rename, delete; that placed components are copies; storage in `ritsu/library/`), `CHANGELOG.md` (rewrite the unreleased Skin Workshop entry to include the library and HUD retouches), `ROADMAP.md` (step 2 shipped, moved under shipped foundations), `VALIDATION.md` (dated entry: what ran and what Nathan checked), `skills/ritsu-ui/references/ui-guide.md` (only decisions Nathan validates)

- [ ] **Step 1: Run** `powershell -NoProfile -ExecutionPolicy Bypass -File .\Bootstrap.ps1` then `.\Verify.ps1`. Expected: "Verified: build and offline checks."
- [ ] **Step 2: Run** every test class touched by Tasks 1–7. Expected: PASS.
- [ ] **Step 3: Ask Nathan** to check in game: copy a health bar and a score font from one skin to another, recolour them, play a map; with a linked osu!lazer folder, confirm the source and target skin files are unchanged.
- [ ] **Step 4: Update the docs** with only what steps 1–3 verified.
- [ ] **Step 5: Commit** `docs(skin-workshop): document the component library`.
