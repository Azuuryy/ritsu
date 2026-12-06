# Skin Workshop interfaces, part 1 (Gameplay) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The player arranges the gameplay HUD and playfield elements in saved, layered interface versions that live in Ritsu's data and apply whatever the skin. The arranging happens in a workshop **Gameplay** tab or in the editor during a run.

**Architecture:**
- A store in `ritsu/interfaces/gameplay/` holds versions. A version has three zones; a zone has ordered layers; a layer has elements in lazer's `SerialisedDrawableInfo` format.
- A cached `RitsuInterfaceLayouts` service answers `SkinnableContainer.Reload()` before the skin, following the override setting zone by zone.
- The existing `SkinEditor` keeps its tools. For gameplay zones it saves to the active version through a `RitsuInterfaceEditSession`, never to the skin. It gains a Layers panel.
- The workshop gets a Gameplay tab that hosts the editor and a versions list.

**Tech Stack:** C# / osu-framework (Ritsu fork of the Torii client), NUnit visual and non-visual tests, Newtonsoft.Json.

**Spec:** `docs/superpowers/specs/2026-12-06-skin-workshop-interfaces-design.md` (approved by Nathan 2026-12-06).

## Global Constraints

- Never write to skin files, the realm, or linked osu!lazer data for gameplay zones. Song select keeps today's skin save in part 1.
- No automatic migration, copy or deletion. A file that fails to load is reported and left on disk.
- Interfaces are shared by every profile. They are stored under `ritsu/interfaces/`, not in profile data.
- Writes use `LocalDurableFile` (`osu.Game/LocalPriority/LocalDurableFile.cs`, keeps a `.bak`).
- osu!standard only. Other rulesets' lookups go to the skin unchanged.
- The setting "Skin interfaces override the current interface when they exist" is in User Interface › General and is **off** by default.
- Use the Ritsu UI skill (`skills/ritsu-ui/SKILL.md`) for the tab, the versions list and the Layers panel. Lists follow Ritsu conventions: double-click renames, right-click opens a menu.
- C#/MD files are CRLF, some with a BOM. Edit them byte-preserving (Python), never `sed -i`. New Ritsu code carries `Ritsu:` comments where it changes upstream files.
- Tests go in `osu.Game.Tests` (`NonVisual/RitsuInterface*Test.cs`, `Visual/SkinWorkshop/TestSceneInterface*.cs`).
- Commits are local only, contain only the task's files, and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Zones

The three gameplay zones are the `GlobalSkinnableContainerLookup`s that `HUDOverlay` creates (`HUDOverlay.cs:135`, `:444`), with the osu! ruleset:

| `RitsuInterfaceZone` | Lookup |
|---|---|
| `SharedHud` | `MainHUDComponents`, ruleset `null` |
| `RulesetHud` | `MainHUDComponents`, ruleset osu |
| `Playfield` | `Playfield`, ruleset osu |

Any other lookup (song select, other rulesets) has no zone and goes to the skin.

## Review Focus

1. **A skin with its own HUD layout, setting off, no version yet.** Gameplay looks exactly as before: the skin's layout. → Task 2, `NoVersionLeavesTheSkinLayout`.
2. **A version made while a skin's layout is shown, then the skin is changed.** The player's layout stays on the new skin. → Task 2, `VersionSurvivesSkinChange`.
3. **Editing during a run with a linked lazer skin.** Nothing is written to the skin. The version is created from what is shown. → Task 3, `GameplaySaveNeverTouchesTheSkin`, `FirstSaveCreatesAVersionFromWhatIsShown`.
4. **An element whose type no longer exists (a removed Torii component) in a saved version.** The version loads and the other elements show. The unknown element is kept in the file, not dropped on the next save. → Task 1, `UnknownElementTypeIsKept`.
5. **Undo after moving an element to another layer, or after hiding a layer.** The layer change comes back. → Task 3, `UndoRestoresLayerChanges`.

---

### Task 1: Interface model and store

**Files:**
- Create: `client/osu.Game/Skinning/Interfaces/RitsuInterfaceZone.cs`, `RitsuInterfaceVersion.cs`, `RitsuInterfaceLayer.cs`, `RitsuInterfaceStore.cs`
- Test: `client/osu.Game.Tests/NonVisual/RitsuInterfaceStoreTest.cs`

**Interfaces:**
- Produces:
  - `enum RitsuInterfaceZone { SharedHud, RulesetHud, Playfield }`
  - `static RitsuInterfaceZone? RitsuInterfaceZones.For(GlobalSkinnableContainerLookup lookup)`: osu! ruleset short name `"osu"`; null for anything else.
  - `class RitsuInterfaceLayer { string ID; string Name; bool Hidden; bool Locked; List<JObject> Elements }`
    - Elements stay raw `JObject`s so an unknown type survives a round trip.
    - `IEnumerable<SerialisedDrawableInfo> Readable()` returns the ones that deserialise.
  - `class RitsuInterfaceVersion { int FormatVersion = 1; string ID; string Name; Dictionary<RitsuInterfaceZone, List<RitsuInterfaceLayer>> Zones }`.
    - `static RitsuInterfaceVersion CreateFrom(string name, IReadOnlyDictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]> shown)`: one layer per zone, named "Layer 1".
    - `RitsuInterfaceVersion Duplicate(string name)`: new IDs.
  - `class RitsuInterfaceStore(Storage gameStorage)`, root `ritsu/interfaces/gameplay/`:
    - `IReadOnlyList<RitsuInterfaceVersion> Versions`
    - `string? ActiveID { get; set; }` (persisted in `active.json`)
    - `RitsuInterfaceVersion? Active`
    - `void Save(RitsuInterfaceVersion v)`, `void Delete(string id)`
    - `IReadOnlyList<string> FailedFiles`
    - `event Action? Changed`
  - IDs are `Guid.NewGuid().ToString()`.

- [ ] **Step 1: Write the failing tests** in `RitsuInterfaceStoreTest` (temporary storage):
  - `SaveAndReloadKeepsLayersAndOrder`: two layers, the second hidden and locked, each with an element. Reload with a new store; names, flags, order and element positions are equal.
  - `ActiveVersionIsRemembered`: `ActiveID` survives a new store instance.
  - `DamagedFileIsLeftInPlace`: write `garbage.json` with `{` → `Versions` is empty, `FailedFiles` contains it, and the file still exists byte for byte.
  - `UnknownElementTypeIsKept`: an element JSON with `"Type": "Ritsu.Removed, osu.Game"` → `Readable()` skips it, and Save then reload keeps it in `Elements`.
  - `DeleteRemovesOnlyThatVersion`; deleting the active one sets `ActiveID` to null.
  - `ZoneForLookup`: the table above, plus `SongSelect` → null and `MainHUDComponents`/taiko → null.
  - `DuplicateHasNewIds`: version and layer IDs differ, content equal.
- [ ] **Step 2: Run** `dotnet test osu.Game.Tests --filter FullyQualifiedName~RitsuInterfaceStoreTest`. Expected: FAIL (does not compile: types missing).
- [ ] **Step 3: Implement** the types above. Files are `<ID>.json`, written with `LocalDurableFile.WriteText`. Loading catches per file and records failures.
- [ ] **Step 4: Run** the same command. Expected: PASS (7 tests).
- [ ] **Step 5: Commit** `feat(interfaces): interface versions and store`.

### Task 2: Gameplay lookup and the override setting

**Files:**
- Create: `client/osu.Game/Skinning/Interfaces/RitsuInterfaceLayouts.cs`
- Modify:
  - `client/osu.Game/Skinning/SkinnableContainer.cs` (`Reload()`)
  - `client/osu.Game/Configuration/OsuConfigManager.cs` (+ the `OsuSetting` enum)
  - `client/osu.Game/OsuGameBase.cs` (cache the store and the service)
  - `client/osu.Game/Overlays/Settings/Sections/UserInterface/GeneralSettings.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceLookup.cs`

**Interfaces:**
- Consumes: Task 1.
- Produces:
  - `OsuSetting.RitsuSkinInterfacesOverride` (bool, default false). Check that `OsuConfigManager` is global and not per profile; if it is per profile, STOP and report.
  - `class RitsuInterfaceLayouts` (cached):
    - `Container? CreateLayout(GlobalSkinnableContainerLookup lookup, ISkinSource skin)`
    - `IBindable<int> Revision`, which bumps when the active version, its content or the setting changes.
  - Each element gets `RitsuInterfaceLayouts.LayerOf(Drawable)`, a `ConditionalWeakTable<Drawable, string>` holding the layer ID. Task 3 reads it.
- Rules for `CreateLayout`:
  - Return null (the skin answers as today) when the zone is null, or there is no active version.
  - Also return null when the setting is on and `skin.GetDrawableComponent(new UserSkinComponentLookup(lookup))` is non-null. That is zone by zone, and an empty skin layout counts as the skin's.
  - Otherwise build a `Container { RelativeSizeAxes = Both }` with the zone's visible layers' readable elements. The first layer is drawn at the back: assign `Depth` decreasing through layers then elements.
- `SkinnableContainer.Reload()` resolves `RitsuInterfaceLayouts?` (optional dependency) and tries it first. On `Revision` change, reload.

- [ ] **Step 1: Write the failing tests** (`TestSceneInterfaceLookup`: a HUD `SkinnableContainer` for each zone under a skin provider and a test store):
  - `NoVersionLeavesTheSkinLayout`: a skin with a `MainHUDComponents` layout and no active version → the container shows the skin's components.
  - `ActiveVersionWinsWithSettingOff`: an active version with one `DefaultScoreCounter` at (10, 20) → that is the only component, at that position.
  - `SkinWinsZoneByZoneWithSettingOn`:
    - the skin lays out the shared HUD only;
    - the shared HUD shows the skin's layout;
    - the playfield zone shows the version's.
  - `HiddenLayerIsNotDrawn`, `LayerOrderSetsDepth`: the element of layer 2 is in front of layer 1's.
  - `VersionSurvivesSkinChange`: switch the provided skin → still the version's components.
  - `OtherRulesetsUseTheSkin`: a taiko `MainHUDComponents` lookup → skin.
  - `SettingIsInUserInterfaceGeneral`: `GeneralSettings` contains a checkbox bound to `RitsuSkinInterfacesOverride` with the label "Skin interfaces override the current interface when they exist".
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneInterfaceLookup`. Expected: FAIL (compile).
- [ ] **Step 3: Implement** as above. In `SkinnableContainer`, mark the change with a `Ritsu:` comment.
- [ ] **Step 4: Run** the filter. Expected: PASS. Then run the workshop suite (`scratchpad/suite-claude.sh` filter) and the HUD tests `--filter "FullyQualifiedName~HUD|FullyQualifiedName~SkinEditor"`, and compare with the same filter run on the base commit before the change. Expected: no new failures.
- [ ] **Step 5: Commit** `feat(interfaces): gameplay layouts from the active interface`.

### Task 3: The editor saves gameplay zones to the version

**Files:**
- Create:
  - `client/osu.Game/Overlays/SkinEditor/RitsuInterfaceEditSession.cs`
  - `client/osu.Game/Overlays/SkinEditor/RitsuInterfaceChangeHandler.cs`
- Modify:
  - `client/osu.Game/Overlays/SkinEditor/SkinEditor.cs` (`skinChanged` `EnsureMutableSkin`, `save`, `revert`, `Import`, `placeComponent`, `targetChanged`/`bindChangeHandler`)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceEditing.cs`

**Interfaces:**
- Consumes: Tasks 1 and 2 (`LayerOf`, `CreateLayout`, store).
- Produces: `class RitsuInterfaceEditSession`, one per editor while its target screen has gameplay zones:
  - `RitsuInterfaceVersion Draft`
  - `string CurrentLayer(RitsuInterfaceZone)`
  - `void Capture(IEnumerable<SkinnableContainer> targets)`: write the shown components into `Draft`, each into `LayerOf(d)` or the current layer, keeping hidden layers' elements and unknown elements untouched.
  - `void SaveToStore()`: creates the version if none is active, named "Gameplay 1", "Gameplay 2"… and makes it active.
  - `void MoveToLayer(IEnumerable<Drawable>, string layerID)`, `AddLayer`, `RenameLayer`, `DeleteLayer` (elements go to the layer below, or above for the bottom one; the last layer of a zone cannot be deleted), `MoveLayer(int from, int to)`, `SetHidden`, `SetLocked`
  - `event Action? DraftChanged`
- `RitsuInterfaceChangeHandler : EditorChangeHandler` snapshots `Draft` serialised as a whole (all zones and layers). Restoring rebuilds the containers through `Reload()` with the restored draft.
- In `SkinEditor`, when `availableTargets` contains a gameplay zone (`RitsuInterfaceZones.For` non-null):
  - no `EnsureMutableSkin`;
  - `save` calls `session.Capture` and `SaveToStore` for gameplay zones, and `skin.UpdateDrawableTarget` plus `skins.Save` only for non-gameplay targets (song select);
  - **Revert to Default** clears the draft's zones to what the skin or default would show (rebuild with no version), keeping the version;
  - image `Import` is refused with the toast "Images can be added to interfaces in a later update" for gameplay targets;
  - a placed component goes to the current layer;
  - the undo handler is the `RitsuInterfaceChangeHandler`;
  - the toast says "Interface saved" with the version name.

- [ ] **Step 1: Write the failing tests** (`TestSceneInterfaceEditing`, a `SkinEditor` over a test HUD with the three zones, on a test skin whose `Save` and `UpdateDrawableTarget` calls are counted):
  - `GameplaySaveNeverTouchesTheSkin`: move an element, `Save()` → skin save count 0; store has one version.
  - `FirstSaveCreatesAVersionFromWhatIsShown`: the new version is active, named "Gameplay 1", with one layer per zone holding the shown elements.
  - `PlacedComponentGoesToTheCurrentLayer`.
  - `HiddenLayerElementsSurviveSave`: a hidden layer's elements are still in the file after saving.
  - `UndoRestoresLayerChanges`: move an element to layer 2 → undo → back in layer 1. Hide a layer → undo → visible.
  - `RevertToDefaultKeepsTheVersion`: after revert, the active version is unchanged on disk until Save. After Save it holds the skin's layout.
  - `DeleteLayerMovesItsElementsDown`; `LastLayerCannotBeDeleted`.
  - `SongSelectStillSavesToTheSkin`: a `SongSelect` target → skin save count 1.
  - `ImageDropIsRefusedOnGameplay`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneInterfaceEditing`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** it, then the existing `TestSceneSkinEditor*` tests. Expected: the new ones PASS; the existing ones show the same failures as on the base commit (compare lists).
- [ ] **Step 5: Commit** `feat(interfaces): the skin editor saves gameplay to the interface`.

### Task 4: Layers panel

**Files:**
- Create: `client/osu.Game/Overlays/SkinEditor/RitsuLayersPanel.cs`
- Modify:
  - `client/osu.Game/Overlays/SkinEditor/SkinEditor.cs` (add the panel to the sidebar when a session exists)
  - `client/osu.Game/Overlays/SkinEditor/SkinBlueprintContainer.cs` (no blueprint for locked layers' elements)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceLayers.cs`

**Interfaces:**
- Consumes: `RitsuInterfaceEditSession` (Task 3).
- Produces: `RitsuLayersPanel(RitsuInterfaceEditSession session, BindableList<ISerialisableDrawable> selection)`.
  - One section per zone, titled "Shared HUD", "osu! HUD", "Playfield". Each section lists its layers, top of the list = front.
  - Each layer row has an eye toggle (hide), a lock toggle and its element count. The row expands to list its elements.
  - Double-click renames.
  - The right-click menu has "Move selection here", "Delete layer" and "New layer above". There is also a "+" button per zone.
  - Rows reorder by dragging.
  - Selecting an element in the preview highlights its layer row. Clicking an element row selects that element.

- [ ] **Step 1: Write the failing tests:**
  - `ShowsOneSectionPerZone`
  - `ClickingEyeHidesTheLayer` (the element is removed from the container)
  - `LockedLayerElementsCannotBeSelected` (no blueprint)
  - `DragReordersLayers` (depth order in the container follows)
  - `DoubleClickRenames`
  - `MoveSelectionHere`
  - `SelectingAnElementHighlightsItsLayer`
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneInterfaceLayers`. Expected: FAIL.
- [ ] **Step 3: Implement**, following the Ritsu UI skill.
- [ ] **Step 4: Run.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(interfaces): layers panel`.

### Task 5: Gameplay tab and versions list in the workshop

**Files:**
- Create:
  - `client/osu.Game/Screens/SkinWorkshop/WorkshopGameplayTab.cs`
  - `client/osu.Game/Screens/SkinWorkshop/WorkshopInterfaceVersionList.cs`
- Modify: `client/osu.Game/Screens/SkinWorkshop/SkinWorkshopScreen.cs` (header tabs **Retouches** | **Gameplay**; unsaved-changes dialog covers the interface draft)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopGameplayTab.cs`

**Interfaces:**
- Consumes: Tasks 1–4.
- Produces:
  - The Gameplay tab shows, in its centre, a gameplay scene with the HUD running autoplay on the current beatmap, with the `SkinEditor` attached to it, and the versions list beside it.
  - Hosting is left to the implementer: a nested screen stack with the skin editor's existing gameplay scene (`SkinEditorOverlay` pushes an `EndlessPlayer` with autoplay, `SkinEditorOverlay.cs:185-212`), or the workshop's `WorkshopSimulation` with a `HUDOverlay` added. The editor's tools and gestures must be those of the current editor.
  - Versions list:
    - the active version is marked; a click activates it;
    - double-click renames;
    - the right-click menu has "Duplicate" and "Delete"; Delete asks for confirmation;
    - a "New version" button copies what is shown.
    - Unsaved draft changes prompt as the workshop does today when switching version or tab.

- [ ] **Step 1: Write the failing tests:**
  - `GameplayTabShowsTheEditorOnTheHud`: the editor finds three gameplay `SkinnableContainer`s.
  - `NewVersionCopiesWhatIsShown`
  - `ClickActivatesAVersion` (store `ActiveID`)
  - `DeleteAsksFirst`
  - `DuplicateAddsACopy`
  - `SwitchingVersionWithUnsavedChangesAsks`
  - `RetouchesTabUnchanged`: the existing workshop tests still pass, run in Step 4.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneWorkshopGameplayTab`. Expected: FAIL.
- [ ] **Step 3: Implement.** If hosting the editor in the tab proves impossible without rewriting the editor, STOP and report. Do not build a second editor.
- [ ] **Step 4: Run** the filter, then the workshop suite. Expected: PASS; workshop suite all green.
- [ ] **Step 5: Commit** `feat(skin-workshop): Gameplay tab with interface versions`.

### Task 6: Documentation and validation

**Files:**
- Modify: `GUIDE.md`, `CHANGELOG.md` (rewrite the unreleased Skin Workshop entry, per the changelog-versioning skill), `ROADMAP.md`, `VALIDATION.md`, `skills/ritsu-ui/references/ui-guide.md` (only after Nathan validates the look)

- [ ] **Step 1:** Run the workshop suite, the `TestSceneInterface*` tests, and the osu! filter against the baseline. Write VALIDATION "Skin Workshop interfaces, part 1": counts, what the tests cover, and "not confirmed" for what is not checked. The not-confirmed items include the in-game look, a linked lazer skin's files unchanged (Nathan's check), and the editor during a real run.
- [ ] **Step 2:** In GUIDE, describe the Gameplay tab, versions, layers and the setting. Say that HUD edits no longer change the skin, and that a skin's own layout is used until the player makes a version.
- [ ] **Step 3:** Update CHANGELOG and ROADMAP (step 4 part 1 shipped, the other screens planned).
- [ ] **Step 4: Commit** `docs(skin-workshop): interfaces part 1`.
