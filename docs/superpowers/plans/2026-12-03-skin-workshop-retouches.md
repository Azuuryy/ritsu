# Skin Workshop Step 1 (Retouches) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let players retouch any installed skin (colours, cursor, trail, images, sounds, element toggles) from a full-screen Skin Workshop with a live preview, without changing the skin's files.

**Architecture:** A per-skin `SkinRetouches` JSON document lives in `ritsu/skins/<skin GUID>/` with its imported files. A `SkinRetouchResolver` is attached to each `Skin` instance and consulted at the start of that skin's own `GetConfig` / `GetTexture` / `GetSample`. New lookups (`RitsuSkinSetting`) are read by the Legacy and Argon cursor code and by the Legacy hit circle. The workshop edits a draft, previews it on its own skin instance, and saves through the store, which makes `SkinManager` rebuild the current skin.

**Tech Stack:** C#, osu!framework, NUnit test scenes, Newtonsoft.Json (already used by the client).

**Spec:** `docs/superpowers/specs/2026-12-03-skin-workshop-retouches-design.md`

## Global Constraints

- Never write to a skin's folder, its realm `SkinInfo`, or the realm schema (stays at version 52). All retouch data goes under the game storage path `ritsu/skins/<SkinInfo.ID>/`.
- No automatic migration or deletion: deleting a skin leaves its retouch folder; an unreadable retouch file is logged and treated as empty, never overwritten until the user saves.
- Beatmap colours and samples keep priority while "Beatmap colours" / "Beatmap skins" are enabled.
- Retouches are per skin and shared by all local profiles.
- Cursor lookups: Legacy and Argon. Slider/spinner colours, element toggles and image replacement: Legacy only. Combo colours and samples: all styles. The workshop hides controls that do not apply to the selected skin's style.
- New Ritsu files start with `// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.`
- UI follows `skills/ritsu-ui/` (Ritsu list-panel colours via `RitsuCollectionStyle`, sheared 36 px headers, pink as single accent, footer modules for actions, `DrawSizePreservingFillContainer`). The layout is a proposal until Nathan validates it in game; only then record it in `skills/ritsu-ui/references/ui-guide.md`.
- Tests: `dotnet test client/osu.Game.Tests/osu.Game.Tests.csproj --filter "FullyQualifiedName~<Name>" -p:NuGetPackages=.cache/nuget` and the same for `client/osu.Game.Rulesets.Osu.Tests/osu.Game.Rulesets.Osu.Tests.csproj`, after `Bootstrap.ps1` has run.

## Review Focus

1. **The global beatmap is not osu!standard, is the intro track, or is a dummy beatmap** → the preview shows a clear empty state ("Select an osu! map to preview") instead of crashing or showing a blank area. Pinned in Task 7.
2. **The retouch JSON is corrupt or from a future version** → the skin loads untouched, an error is logged, and the file stays on disk. Pinned in Task 1.
3. **An imported image or sound file is missing from the retouch folder** (deleted by hand) → that single retouch falls back to the skin's own element; nothing throws. Pinned in Task 2.
4. **Combo colours retouched while the beatmap supplies its own colours** → beatmap colours win with "Beatmap colours" on; retouches win with it off. Pinned in Task 3.
5. **The player leaves the workshop with unsaved edits, or switches the edited skin with unsaved edits** → a save/discard prompt appears both times; gameplay never sees the draft. Pinned in Task 6.

---

### Task 1: Retouch model and store

**Files:**
- Create: `client/osu.Game/Skinning/Retouches/SkinRetouches.cs`
- Create: `client/osu.Game/Skinning/Retouches/SkinRetouchStore.cs`
- Test: `client/osu.Game.Tests/NonVisual/SkinRetouchStoreTest.cs`

**Interfaces:**
- Produces:
  - `public class SkinRetouches` (JSON, Newtonsoft). `null` means "not retouched". Colours are `"#RRGGBBAA"` strings.
    - `int Version = 1`
    - `List<string>? ComboColours`
    - `string? SliderTrack, SliderBorder, SliderBall, SpinnerBackground`
    - `string? CursorTint, CursorPressedColour, CursorTrailColour`
    - `float? CursorScale` (clamped 0.5–2.0), `float? CursorTrailLength` (multiplier, clamped 0.25–3.0)
    - `bool? CursorTrailEnabled, ShowHitCircleNumbers, ShowApproachCircles, ShowHitLighting, ShowFollowPoints, ShowKiaiFlash`
    - `Dictionary<string, string> Images` (texture name → path relative to the retouch folder)
    - `Dictionary<string, string> Samples` (sample key → relative path; keys defined in Task 2)
    - `bool IsEmpty { get; }`, `SkinRetouches Clone()`, `const int CURRENT_VERSION = 1`
  - `public class SkinRetouchStore`
    - `SkinRetouchStore(Storage gameStorage)` (uses `gameStorage.GetStorageForDirectory("ritsu/skins")`)
    - `SkinRetouches Load(Guid skinId)`
    - `void Save(Guid skinId, SkinRetouches retouches)` (write to a temp file then move over `retouches.json`)
    - `string ImportFile(Guid skinId, string sourcePath, string kind, string name)` → copies to `<kind>/<name><ext>` (`kind` is `"images"` or `"samples"`), returns the relative path
    - `Storage GetSkinStorage(Guid skinId)`
    - `event Action<Guid>? Saved`

- [ ] **Step 1: Write failing tests** in `SkinRetouchStoreTest` using a `TemporaryNativeStorage`:
  - `LoadWithoutFileReturnsEmpty`: `Load(id).IsEmpty` is true and no file is created.
  - `SaveThenLoadRoundTrips`: save `ComboColours = ["#FF0000FF","#00FF00FF"]`, `CursorScale = 1.5f`, `ShowFollowPoints = false`, `Images["hitcircle"] = "images/hitcircle.png"`; a new store instance loads identical values; `Saved` fired once with `id`.
  - `CorruptFileLoadsEmptyAndIsKept`: write `"{not json"` to `ritsu/skins/<id>/retouches.json`; `Load` returns empty; file content unchanged.
  - `FutureVersionLoadsEmptyAndIsKept`: `{"Version": 99}` → empty, file unchanged.
  - `OutOfRangeValuesAreClamped`: `CursorScale = 9` loads as `2.0f`; `CursorTrailLength = 0` loads as `0.25f`.
  - `ImportFileCopiesIntoSkinFolder`: `ImportFile(id, <temp png>, "images", "hitcircle")` returns `"images/hitcircle.png"` and the file exists under the skin storage; the source is untouched.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~SkinRetouchStoreTest"`. Expected: FAIL (types missing).
- [ ] **Step 3: Implement** `SkinRetouches` and `SkinRetouchStore`. Log load failures with `Logger.Error` naming the skin ID; never delete or rewrite on load.
- [ ] **Step 4: Run tests.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): add per-skin retouch model and store`.

### Task 2: Retouch resolver and new lookups

**Files:**
- Create: `client/osu.Game/Skinning/Retouches/RitsuSkinSetting.cs`
- Create: `client/osu.Game/Skinning/Retouches/SkinRetouchResolver.cs`
- Test: `client/osu.Game.Tests/Skins/TestSceneSkinRetouchResolver.cs` (`[HeadlessTest]`, needs `IRenderer` and `AudioManager`)

**Interfaces:**
- Consumes: `SkinRetouches`, `SkinRetouchStore.GetSkinStorage` (Task 1).
- Produces:
  - `public enum RitsuSkinSetting { CursorTint, CursorPressedColour, CursorScale, CursorTrailEnabled, CursorTrailLength, CursorTrailColour, ShowHitCircleNumbers, ShowKiaiFlash }` — values typed `Color4`, `Color4`, `float`, `bool`, `float`, `Color4`, `bool`, `bool`.
  - `public class SkinRetouchResolver : IDisposable`
    - `SkinRetouchResolver(SkinRetouches retouches, Storage skinStorage, IRenderer renderer, AudioManager? audio)`
    - `SkinRetouches Retouches { get; }`
    - `bool TryGetConfig<TLookup, TValue>(TLookup lookup, out IBindable<TValue>? value)` — answers `GlobalSkinColours.ComboColours`, `SkinComboColourLookup` (index modulo the list), `SkinCustomColourLookup` whose `Lookup.ToString()` is `SliderTrackOverride` / `SliderBorder` / `SliderBall` / `SpinnerBackground`, and every `RitsuSkinSetting` that is set.
    - `bool TryGetTexture(string componentName, WrapMode s, WrapMode t, out Texture? texture)` — imported images by exact texture name; when `ShowApproachCircles == false` answers a shared fully transparent 1×1 texture for `approachcircle`; same for `lighting` (`ShowHitLighting`) and for `followpoint` and `followpoint-<n>` (`ShowFollowPoints`). A name ending in `@2x` in the imported file gets `ScaleAdjust = 2`.
    - `bool TryGetSample(ISampleInfo info, out ISample? sample)` — key is `"{Bank}-{Name}"` for `HitSampleInfo` (suffix ignored, so numbered variants fall back to the base retouch), then `"{Name}"`; otherwise each lookup name in order with the `Gameplay/` prefix removed (first match wins, like the skins' own fallback). Hitsounds use a store without global audio adjustments, other samples one with them (mirrors `Skin.RecycleSamples`). Supported keys: `{normal,soft,drum}-{hitnormal,hitwhistle,hitfinish,hitclap,slidertick,sliderslide}`, `spinnerspin`, `spinnerbonus`, `combobreak`.
    - Every `Try*` returns `false` when the retouch is unset or its file is missing or unreadable.

- [ ] **Step 1: Write failing tests:**
  - `ComboColourByIndexWraps`: two colours; `SkinComboColourLookup(3, …)` → second colour.
  - `SliderBorderAnsweredByName`: `SkinCustomColourLookup(<enum value named SliderBorder>)` → retouched colour (use a test enum with that member name).
  - `UnsetLookupNotAnswered`: empty retouches → every `Try*` returns false.
  - `HiddenFollowPointsAnswerTransparent`: `ShowFollowPoints = false` → `followpoint` and `followpoint-3` return a texture of width 1; `hitcircle` returns false.
  - `ImportedImageLoaded`: a 128×128 PNG in `images/hitcircle.png` → texture width 128; `hitcircle@2x` variant has `ScaleAdjust == 2`.
  - `MissingImportedFileFallsBack`: `Images["hitcircle"]` points to a missing file → false, no exception.
  - `NumberedHitsoundUsesBaseRetouch`: `Samples["soft-hitclap"]` set; `HitSampleInfo(HIT_CLAP, BANK_SOFT, suffix: "2")` → answered.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~TestSceneSkinRetouchResolver"`. Expected: FAIL.
- [ ] **Step 3: Implement** `RitsuSkinSetting` and `SkinRetouchResolver` (textures through a `TextureStore` over `skinStorage`, samples through `audio.GetSampleStore(new StorageBackedResourceStore(skinStorage), applyGlobalAdjustments: false)`).
- [ ] **Step 4: Run tests.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): resolve retouched colours, images, samples and toggles`.

### Task 3: Attach retouches to skins

**Files:**
- Modify: `client/osu.Game/Skinning/Skin.cs` (property and dispose)
- Modify: `client/osu.Game/Skinning/LegacySkin.cs:88` (`GetConfig`), `:551` (`GetTexture`), `:589` (`GetSample`)
- Modify: `client/osu.Game/Skinning/ArgonSkin.cs:74-76,288`, `client/osu.Game/Skinning/TrianglesSkin.cs:45-47,205`, `client/osu.Game/Skinning/ArgonProSkin.cs:23`
- Modify: `client/osu.Game/Skinning/SkinManager.cs:263` (`GetSkin`) and its constructor
- Modify: `client/osu.Game/OsuGameBase.cs` (create and cache `SkinRetouchStore`)
- Test: `client/osu.Game.Tests/Skins/TestSceneSkinRetouchLookups.cs`

**Interfaces:**
- Consumes: `SkinRetouchResolver` (Task 2), `SkinRetouchStore` (Task 1).
- Produces:
  - `Skin.Retouches { get; set; }` of type `SkinRetouchResolver?` (disposed with the skin).
  - `SkinManager.GetSkin(SkinInfo info)` attaches `new SkinRetouchResolver(store.Load(info.ID), …)` when the retouches are not empty.
  - `Skin SkinManager.GetSkin(SkinInfo info, SkinRetouches draft)` — a fresh instance with `draft` attached, for the preview.
  - On `SkinRetouchStore.Saved` for the current skin's ID, `SkinManager` calls `CurrentSkinInfo.TriggerChange()` on the update thread so `CurrentSkin` is rebuilt.
  - The default skin instances created in the `SkinManager` constructor get their retouches attached too.

- [ ] **Step 1: Write failing tests:**
  - `LegacySkinAnswersRetouchedComboColour`: a `LegacySkin` with `Retouches` set returns the retouched colour for `SkinComboColourLookup`; without, its own `skin.ini` colour.
  - `ArgonAnswersRetouchedSample`: `ArgonSkin` with `Samples["normal-hitnormal"]` returns that sample.
  - `BeatmapColoursKeepPriority`: following `TestSceneBeatmapSkinLookupDisables`, a beatmap skin with its own combo colours and a retouched user skin; with `BeatmapColours = true` the beatmap colour is returned; with `false` the retouched colour.
  - `SaveRebuildsCurrentSkin`: saving retouches for the current skin's ID changes `SkinManager.CurrentSkin.Value` to a new instance whose `Retouches` reflects the save; saving for another ID does not.
  - `SkinFilesUntouched`: after saving retouches, the skin's realm file list and hashes are unchanged.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~TestSceneSkinRetouchLookups"`. Expected: FAIL.
- [ ] **Step 3: Implement.** Each override begins with `if (Retouches?.TryGet…(…, out var r) == true) return r;`.
- [ ] **Step 4: Run tests,** plus the existing `TestSceneSkinConfigurationLookup` and `TestSceneBeatmapSkinLookupDisables`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): apply saved retouches to the current skin`.

### Task 4: Cursor and trail retouches (Legacy and Argon)

**Files:**
- Modify: `client/osu.Game.Rulesets.Osu/Skinning/Legacy/LegacyCursor.cs`, `client/osu.Game.Rulesets.Osu/Skinning/Argon/ArgonCursor.cs`
- Modify: `client/osu.Game.Rulesets.Osu/UI/Cursor/SkinnableCursor.cs` (`Expand` / `Contract`)
- Modify: `client/osu.Game.Rulesets.Osu/UI/Cursor/OsuCursor.cs` (`CalculateCursorScale`)
- Modify: `client/osu.Game.Rulesets.Osu/UI/Cursor/CursorTrail.cs` (`FadeDuration`, colour)
- Modify: `client/osu.Game.Rulesets.Osu/UI/Cursor/OsuCursorContainer.cs:51-61` (trail visibility)
- Test: `client/osu.Game.Rulesets.Osu.Tests/TestSceneCursorRetouches.cs`

**Interfaces:**
- Consumes: `RitsuSkinSetting` (Task 2); lookups reach the skin through `Skin.Retouches` (Task 3).
- Produces:
  - `SkinnableCursor.TintColour` and `SkinnableCursor.PressedColour` (`Color4?`), applied to `ExpandTarget`: tint at rest, pressed colour while expanded (fade 100 ms in, 400 ms out to match the existing scale timings).
  - `OsuCursor.CalculateCursorScale()` multiplies the existing result by `RitsuSkinSetting.CursorScale` (default 1).
  - `CursorTrail.FadeDurationMultiplier` (float, default 1) read from `RitsuSkinSetting.CursorTrailLength` and applied to every `FadeDuration`; trail `Colour` from `RitsuSkinSetting.CursorTrailColour` when set.
  - The trail is visible only when `OsuRulesetSetting.ShowCursorTrail` is on **and** `RitsuSkinSetting.CursorTrailEnabled` is not `false`.

- [ ] **Step 1: Write failing tests** (one `[TestCase]` each for a Legacy test skin and `ArgonSkin`):
  - `TintApplied`: cursor `ExpandTarget.Colour` equals the tint.
  - `PressedColourWhileHeld`: after pressing the left button, `ExpandTarget.Colour` reaches the pressed colour; after release, the tint.
  - `ScaleMultipliesUserSize`: `GameplayCursorSize = 1.5`, retouch scale `2` → `CursorScale.Value == 3`.
  - `TrailHiddenByRetouch`: retouch `CursorTrailEnabled = false` with `ShowCursorTrail = true` → trail alpha 0; both on → visible.
  - `TrailLengthMultiplied`: `LegacyCursorTrail` with length `2` → effective fade duration `1000` for a joined trail (500 × 2).
  - `NoRetouchUnchanged`: without retouches, colour is white, scale and fade durations equal the current values.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~TestSceneCursorRetouches"` in the osu ruleset tests. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run tests,** plus the existing `TestSceneGameplayCursor`, `TestSceneCursorTrail` and `TestSceneGameplayCursorSizeChange`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): retouch cursor tint, press colour, size and trail`.

### Task 5: Legacy hit circle toggles

**Files:**
- Modify: `client/osu.Game.Rulesets.Osu/Skinning/Legacy/LegacyMainCirclePiece.cs:124-200,410-460`
- Test: `client/osu.Game.Rulesets.Osu.Tests/TestSceneLegacyRetouchToggles.cs`

**Interfaces:**
- Consumes: `RitsuSkinSetting.ShowHitCircleNumbers`, `RitsuSkinSetting.ShowKiaiFlash` (Task 2). Approach circles, hit lighting and follow points are already hidden by the resolver's transparent textures (Task 2).
- Produces: numbers are not created when `ShowHitCircleNumbers == false` (same path as `hasNumber == false`); the kiai flash drawable stays at alpha 0 when `ShowKiaiFlash == false`.

- [ ] **Step 1: Write failing tests** on a Legacy test skin with autoplay hit circles:
  - `NumbersHidden`: no `LegacySpriteText` under any `LegacyMainCirclePiece`.
  - `KiaiFlashHidden`: during a kiai section, `CircleSprite.FlashingDrawable.Alpha` stays 0.
  - `ApproachCircleHidden`: the approach circle sprite's texture has width 1.
  - `DefaultsUnchanged`: without retouches, numbers exist and the flash animates.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~TestSceneLegacyRetouchToggles"`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run tests.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): toggle legacy numbers and kiai flash`.

### Task 6: Skin Workshop screen and editing flow

**Files:**
- Create: `client/osu.Game/Screens/SkinWorkshop/SkinWorkshopScreen.cs` (layout, header, footer actions, unsaved prompt)
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopCategory.cs` (`enum WorkshopCategory { Circles, Sliders, Spinners, Cursor, Sounds, Elements }`)
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopCategoryList.cs`
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopSettingsPanel.cs` (controls per category, bound to the draft)
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopSkinStyle.cs` (`enum WorkshopSkinStyle { Legacy, Argon, Triangles }` and `static WorkshopSkinStyle StyleOf(SkinInfo)`)
- Modify: `client/osu.Game/Overlays/Settings/Sections/SkinSection.cs:93` (add a "Skin Workshop" button next to the skin editor button)
- Modify: `client/osu.Game/Overlays/SkinEditor/SkinEditor.cs` (menu entry "Open Skin Workshop")
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneSkinWorkshop.cs`

**Interfaces:**
- Consumes: `SkinRetouchStore` (Task 1), `SkinManager.GetSkin(SkinInfo, SkinRetouches)` (Task 3).
- Produces:
  - `SkinWorkshopScreen(SkinInfo? initialSkin = null)` — an `OsuScreen`, opened with `performer.PerformFromScreen(s => s.Push(new SkinWorkshopScreen(…)))`.
  - `Bindable<SkinInfo> EditedSkin`, `Bindable<SkinRetouches> Draft`, `BindableBool HasUnsavedChanges`, `BindableBool ComparingOriginal` (consumed by Task 7's preview).
  - Actions as footer modules: Reset (blue; resets the selected category's values to "from the skin"), Compare with original (held or toggled; sets `ComparingOriginal`), Save (pink; `store.Save`).
  - A pink marker next to every control whose draft value is set; each control has a "from the skin" state.
  - Controls whose `WorkshopSkinStyle` does not apply are not shown (per Global Constraints).
  - Leaving (Escape, Back) or changing `EditedSkin` with `HasUnsavedChanges` shows a dialog: Save / Discard / Cancel.
  - Choosing a skin in the selector does not change `SkinManager.CurrentSkinInfo`.

- [ ] **Step 1: Write failing tests:**
  - `OpensWithCurrentSkinAndNoChanges`: `EditedSkin` equals the current skin; `HasUnsavedChanges` false; Cursor category shows tint, pressed colour, scale, trail on/off, length, colour.
  - `EditingMarksAndSaves`: set cursor tint → marker visible, `HasUnsavedChanges` true; click Save → store has the tint, marker stays, `HasUnsavedChanges` false.
  - `ResetClearsCategory`: after Reset on Cursor, all cursor values are unset and markers gone.
  - `ArgonHidesLegacyOnlyControls`: with an Argon skin, the Sliders category shows no border/body/ball colours, Elements shows no toggles, image controls are absent; Cursor and Sounds remain.
  - `LeavingWithUnsavedPrompts`: change a value, press Escape → dialog shown; Discard → screen exits and the store is unchanged.
  - `SwitchingSkinWithUnsavedPrompts`: change a value, select another skin → dialog; Cancel keeps the original skin and the draft.
  - `SelectorDoesNotChangeCurrentSkin`: select another skin in the workshop → `CurrentSkinInfo` unchanged.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~TestSceneSkinWorkshop"`. Expected: FAIL.
- [ ] **Step 3: Implement**, starting from the Ritsu UI references (`RitsuSimulationScreen` for footer modules and scaling; `RitsuCollectionStyle` and list panels for colours, headers and right-click menus). Left 220 px categories, right 320 px settings, preview in between (a placeholder until Task 7).
- [ ] **Step 4: Run tests.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): add the workshop screen with draft editing`.

### Task 7: Live gameplay preview

**Files:**
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopPreview.cs`
- Modify: `client/osu.Game/Screens/SkinWorkshop/SkinWorkshopScreen.cs` (replace the placeholder)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopPreview.cs`

**Interfaces:**
- Consumes: `EditedSkin`, `Draft`, `ComparingOriginal` (Task 6), `SkinManager.GetSkin(SkinInfo, SkinRetouches)` (Task 3).
- Produces: `WorkshopPreview` — a `SkinProvidingContainer` whose sources are the preview skin instance followed by the same fallbacks `SkinManager.AllSources` uses (`DefaultClassicSkin` for Legacy skins, then the Triangles skin), hosting a nested `OsuScreenStack` with an `EndlessPlayer` on autoplay for the global beatmap, forced to the osu! ruleset (pattern: multiplayer spectator `PlayerArea`). When `Draft` changes (debounced 150 ms) or `ComparingOriginal` toggles, it swaps the preview skin instance (empty retouches while comparing) and calls `TriggerSourceChanged()`, without restarting the player.
- Empty state: when the beatmap is a `DummyWorkingBeatmap`, is protected (intro), or has no osu! difficulty, show "Select an osu! map to preview" and no player.

- [ ] **Step 1: Write failing tests:**
  - `PreviewUsesDraft`: set draft cursor tint → the preview's cursor `ExpandTarget.Colour` equals it within 1 s, while `SkinManager.CurrentSkin.Value.Retouches` is unchanged.
  - `CompareShowsOriginal`: with `ComparingOriginal = true`, the preview cursor is white; false → tint.
  - `DummyBeatmapShowsEmptyState`: global beatmap is a dummy → empty-state text visible, no `Player` in the stack.
  - `ManiaBeatmapShowsEmptyState`: the global beatmap only has a mania difficulty → same empty state.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~TestSceneWorkshopPreview"`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run tests,** plus `TestSceneSkinWorkshop`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): live autoplay preview of the draft`.

### Task 8: Importing images and sounds

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopSettingsPanel.cs`
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopFileRow.cs` (one row: element name, "from the skin" / file name, Import, Clear)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopImports.cs`

**Interfaces:**
- Consumes: `SkinRetouchStore.ImportFile` (Task 1), `Draft` (Task 6).
- Produces: image rows (Legacy only) for `hitcircle`, `hitcircleoverlay`, `approachcircle`, `sliderb`, `sliderfollowcircle`, `reversearrow`, `cursor`, `cursormiddle`, `cursortrail`, `spinner-background`, `spinner-circle`, `spinner-approachcircle`, placed in their category (Circles, Sliders, Cursor, Spinners); sound rows (all styles) for the sample keys of Task 2, under Sounds grouped by bank. Import opens the client's existing file selector filtered to `SupportedExtensions.IMAGE_EXTENSIONS` or `AUDIO_EXTENSIONS`, copies the file at import time under a unique name (`<name>-<8 hex chars><ext>`, so a re-import never overwrites a file the saved retouches still point to; Discard later leaves an unused file, which is acceptable), and sets the draft entry. `ImportFile` from Task 1 overwrites `<kind>/<name><ext>`, so this task passes the unique name itself. Clear removes the draft entry only.

- [ ] **Step 1: Write failing tests:**
  - `ImportImageSetsDraft`: import a test PNG for `hitcircle` → `Draft.Images["hitcircle"] == "images/hitcircle.png"`, file present, marker visible.
  - `ImportSoundSetsDraft`: import a test OGG for `soft-hitclap` → `Draft.Samples["soft-hitclap"] == "samples/soft-hitclap.ogg"`.
  - `ClearRestoresSkinElement`: Clear → entry removed; the file stays on disk.
  - `ArgonHasNoImageRows`: with Argon, no image rows; sound rows present.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~TestSceneWorkshopImports"`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run tests.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): import images and sounds into retouches`.

### Task 9: Verification and documentation

**Files:**
- Modify: `ROADMAP.md` (new "Skin Workshop" section: the five steps as planned; step 1 described as shipped only after this task's checks pass)
- Modify: `GUIDE.md` (how to open the workshop, what retouches do, where they are stored, that lazer and stable keep seeing the original skin; that a `.bak` copy sits next to `retouches.json`; that retouches belong to a skin ID, so the "(modified)" copy the skin editor makes of a built-in skin does not inherit them)
- Modify: `CHANGELOG.md` (through `skills/changelog-versioning/SKILL.md`)
- Modify: `VALIDATION.md` (dated entry describing exactly what was run and seen)

- [ ] **Step 1: Run** `powershell -NoProfile -ExecutionPolicy Bypass -File .\Bootstrap.ps1` and `.\Verify.ps1`. Expected: "Verified: build and offline checks."
- [ ] **Step 2: Run all new test classes** (`SkinRetouch`, `TestSceneCursorRetouches`, `TestSceneLegacyRetouchToggles`, `SkinWorkshop`). Expected: PASS.
- [ ] **Step 3: Manual in-game check** (ask Nathan to run it, or run with his OK): with an imported Legacy skin, Argon, and a linked lazer test library: retouch tint, trail, combo colours, one image and one sound; play a map; confirm the skin folder's files and hashes are unchanged and lazer still shows the original skin.
- [ ] **Step 4: Update the docs** listed above with only what steps 1–3 verified.
- [ ] **Step 5: Commit** `docs(skin-workshop): document retouches and validation`.
