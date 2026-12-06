# Skin Workshop interfaces, part 1 revised: Gameplay category — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Gameplay interfaces are arranged inside the Skin Workshop's own layout, as a **Gameplay** category with one list of layers and a "Follows: the screen / the playfield" setting per element. This replaces the separate Gameplay tab of the first build.

**Architecture:**
- **Kept from the first build (`8091a01`..`b4c7b6f`):**
  - the version store, the gameplay lookup and the setting;
  - the edit session and undo;
  - the editor during a run saving to the interface;
  - the HUD preview.
- **Format:** the version moves to one list of layers whose elements say whether they follow the playfield.
- **Editor tools:** they are freed from the `SkinEditor` window behind a small interface, so the workshop can host the blueprints, settings and clipboard on its own preview.
- **Removed:** the Gameplay tab and the per-zone Layers panel. Their pieces move into the category.

**Tech Stack:** C# / osu!framework, NUnit visual and unit tests in `osu.Game.Tests`.

**Spec:** `docs/superpowers/specs/2026-12-06-skin-workshop-interfaces-design.md` (revised 2026-12-06, "Revision after the first build").

**Ledger:** `.superpowers/sdd/2026-12-06-skin-workshop-interfaces-part1/progress.md` (the same workspace as the first build; its rulings still apply unless a task below replaces them).

## Global Constraints

- Never write to linked lazer data, skin files or the realm. Interfaces live in `ritsu/interfaces/gameplay/` on the library storage only.
- No automatic migrations or deletions. A first-build file (format 1) is read as one list and rewritten only when the player saves.
- osu!standard only. Another ruleset keeps the skin's HUD, even while a version is active.
- The setting "Skin interfaces override the current interface when they exist" stays off by default, in User Interface › General.
- Element format: lazer's `SerialisedDrawableInfo`, unchanged.
- Changes to upstream files carry a short "Ritsu:" comment.
- C# and Markdown files are CRLF, some with a BOM. Edit them byte-preserving (Python), never with `sed -i`. Convert new files to CRLF before committing.
- `object.Equals` is banned.
- UI follows `skills/ritsu-ui/SKILL.md`: the Skin Workshop and list-panel references, `RitsuCollectionStyle` colours, double-click rename (`RitsuRenameText`), right-click menus.
- Builds: Claude uses `--artifacts-path <scratchpad>/build-claude` and Sol uses `<scratchpad>/build-sol`. Codex never commits.
- Baselines:
  - the HUD/SkinEditor/SkinnableContainer filter fails 14–15 tests, all in `TestSceneSkinEditorNavigation`;
  - the workshop suite (`scratchpad/suite-claude.sh`) passes 391/391.

## Review Focus

1. **Playing mania (or any non-osu! ruleset) with an active version.** The HUD is exactly the skin's: no element from the version, and nothing missing. Test: Task 1 `OtherRulesetsKeepTheSkinHud`.
2. **A first-build file on disk** (format 1, layers per zone). It shows the same elements in the same on-screen order, and its bytes are unchanged until Save. Test: Task 1 `FormatOneIsReadAsOneListWithoutRewriting`.
3. **Switching "Follows" under a scaled or rotated playfield** (playfield scale setting, Barrel Roll). The element keeps its on-screen position at the moment of the switch, and undo puts it back. Test: Task 2 `SwitchingFollowsKeepsTheScreenPosition` (with the playfield scaled).
4. **Leaving the workshop or switching skin with unsaved retouches and unsaved interface changes.** One prompt covers both, and Save writes both. Test: Task 5 `UnsavedRetouchesAndInterfaceAskOnce`.
5. **Box select and Ctrl+A in the workshop with a locked layer.** Locked elements are never selected. Test: Task 5 `LockedElementsAreNeverSelected`.

---

### Task 1: One list of layers in the version and in gameplay

**Files:**
- Modify:
  - `client/osu.Game/Skinning/Interfaces/RitsuInterfaceVersion.cs`
  - `RitsuInterfaceLayer.cs`
  - `RitsuInterfaceLayouts.cs`
  - `RitsuInterfaceStore.cs` (reading format 1)
  - `client/osu.Game/Skinning/SkinnableContainer.cs` (only if the playing ruleset must be passed in)
- Create: `client/osu.Game/Skinning/Interfaces/RitsuInterfaceElement.cs`
- Test:
  - `client/osu.Game.Tests/NonVisual/RitsuInterfaceStoreTest.cs`
  - `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceLookup.cs`

**Interfaces:**
- Produces:
  - `RitsuInterfaceElement { bool FollowsPlayfield; JObject Info }`
  - `RitsuInterfaceLayer.Elements : List<RitsuInterfaceElement>`, plus `Add(SerialisedDrawableInfo info, bool followsPlayfield)` and `Readable()`, which yields `(SerialisedDrawableInfo info, bool followsPlayfield)`
  - `RitsuInterfaceVersion.Layers : List<RitsuInterfaceLayer>` (index 0 = back), with `CURRENT_FORMAT = 2`
  - `CreateFrom(string name, IReadOnlyDictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]> shown)` builds one layer, `FIRST_LAYER_NAME`
  - `Duplicate(string name)` is unchanged
  - `RitsuInterfaceLayouts.CreateLayout(GlobalSkinnableContainerLookup lookup, ISkinSource skin)` keeps its signature
- Container rule:
  - the osu!standard HUD container receives every element with `FollowsPlayfield == false` from every visible layer, in layer order;
  - the Playfield container receives the `FollowsPlayfield == true` ones;
  - while a version is shown in osu!standard, the shared HUD container gets an empty layout;
  - in any other ruleset, every lookup returns null (the skin's HUD).
- The skin-override setting treats the two HUD containers as one zone and the playfield as another. If the skin lays out either HUD container itself, both HUD containers use the skin's layout.

- [ ] **Step 1: Write the failing tests.**
  - In `RitsuInterfaceStoreTest`:
    - `SavesOneListOfLayers`: round trip of `Layers` with a playfield element, and `FormatVersion == 2`.
    - `FormatOneIsReadAsOneListWithoutRewriting`: write a format-1 JSON by hand. It has `Zones`, with SharedHud layer "A" (1 element), RulesetHud layer "B" (1 element) and Playfield layer "C" (1 element).
      - Loading it gives layers in the order C, A, B: playfield at the back, then the shared HUD, then the osu! HUD, as `HUDOverlay` draws them.
      - C's element has `FollowsPlayfield == true`.
      - The file's bytes are unchanged after loading.
  - In `TestSceneInterfaceLookup`:
    - `ScreenElementsGoToTheRulesetHud`: a version with one screen element. The ruleset HUD has it, and the shared HUD is empty.
    - `PlayfieldElementsGoToThePlayfield`.
    - `LayerOrderCrossesHudContainers`: two layers with an element each. The ruleset HUD's depth order follows the layers.
    - `OtherRulesetsKeepTheSkinHud`: the same lookups with ruleset mania. Every container shows the skin's layout.
    - `SkinOverrideTakesBothHudContainers`: with the setting on and a skin that lays out only the shared HUD, both HUD containers show the skin's layout and the playfield shows the version.
  - Adapt the existing tests to `Layers`.
- [ ] **Step 2: Run** `dotnet test osu.Game.Tests --artifacts-path <scratchpad>/build-claude --filter "FullyQualifiedName~RitsuInterfaceStoreTest|FullyQualifiedName~TestSceneInterfaceLookup"`. Expected: build errors or FAIL on the new tests.
- [ ] **Step 3: Implement.**
  - Reading format 1: deserialise the old `Zones` into a private shape and convert. Store files are never written on load.
  - The playing ruleset for the shared HUD container: the builder finds it from the container's dependencies (the player's ruleset bindable). This must also work in the workshop preview, which leases its own ruleset bindable.
- [ ] **Step 4: Run** the filter. Expected: PASS. Then run the HUD/SkinEditor/SkinnableContainer filter. Expected: no failures outside the baseline. `TestSceneInterfaceEditing` and `TestSceneInterfaceLayers` may fail to compile until Tasks 2 and 4: comment nothing out. Tasks 1 and 2 are committed together if the build cannot pass in between (ledger it).
- [ ] **Step 5: Commit** `feat(interfaces): one list of layers per version`.

### Task 2: The edit session on one list, with "Follows"

**Files:**
- Modify:
  - `client/osu.Game/Overlays/SkinEditor/RitsuInterfaceEditSession.cs`
  - `RitsuInterfaceChangeHandler.cs` (only if needed)
  - `SkinEditor.cs` (calls to the session only)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceEditing.cs`

**Interfaces:**
- Consumes: Task 1.
- Produces, replacing the per-zone API on `RitsuInterfaceEditSession`:
  - `string? CurrentLayer`, `void SetCurrentLayer(string layerID)`
  - `RitsuInterfaceLayer? AddLayer()` (above the current one)
  - `void RenameLayer(string layerID, string name)`
  - `bool DeleteLayer(string layerID)`: elements go to the layer below, or above for the bottom one; the last layer stays
  - `void MoveLayer(int from, int to)` (index 0 = back)
  - `void SetHidden(string layerID, bool hidden)`, `void SetLocked(string layerID, bool locked)`
  - `bool IsLocked(Drawable drawable)`, `void MoveToLayer(IEnumerable<Drawable> drawables, string layerID)`
  - `bool FollowsPlayfield(Drawable drawable)`
  - `void SetFollowsPlayfield(IEnumerable<Drawable> drawables, bool follows)`
  - `void BringToFront(IEnumerable<Drawable> drawables)`, `void SendToBack(IEnumerable<Drawable> drawables)`: within their layer
  - kept: `Capture`, `SaveToStore`, `RevertToDefault`, `Show`, `End`, `Edited`, `MarkEdited`, `DraftChanged`, `Reloaded`, `ReloadPending`
- `SkinEditor.BringSelectionToFront` and `SendSelectionToBack` call the session for gameplay targets.

- [ ] **Step 1: Write the failing tests** in `TestSceneInterfaceEditing`. Adapt the 12 existing tests to the one-list API, and add:
  - `SwitchingFollowsKeepsTheScreenPosition`: with the playfield scaled (set the gameplay scaling the player uses, or scale the playfield container in the test), switch a HUD element to follow the playfield.
    - It is now a child of the Playfield container.
    - Its screen-space centre moved less than 1 px.
    - Undo puts it back in the HUD, at its old position.
  - `CaptureKeepsWhatEachElementFollows`: after Save, the playfield element is stored with `FollowsPlayfield == true`.
  - `BringToFrontStaysInItsLayer`: an element brought to front ends last in its own layer, and the layer order is unchanged.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneInterfaceEditing`. Expected: FAIL (new tests) or build errors.
- [ ] **Step 3: Implement.**
  - Capture puts every element of the ruleset HUD and shared HUD containers in as `FollowsPlayfield == false`, and the Playfield container's as `true`. Before the first version exists, the shared HUD still shows the skin's components; they become screen elements.
  - Position conversion: the screen point of the element's origin is kept, its anchor is kept, and its size follows the new container. Ledger this as a ruling.
- [ ] **Step 4: Run** the filter, then the HUD/SkinEditor filter. Expected: PASS; baseline failures only.
- [ ] **Step 5: Commit** `feat(interfaces): one layer list in the edit session, Follows setting`.

### Task 3: The editor's tools without its window

**Files:**
- Create: `client/osu.Game/Overlays/SkinEditor/ISkinLayoutEditor.cs`
- Modify:
  - `SkinEditor.cs`: implements the interface and caches itself as it
  - `SkinBlueprintContainer.cs`: resolves the interface and takes several targets
  - `SkinSelectionHandler.cs`, `SkinSelectionRotationHandler.cs`, `SkinSelectionScaleHandler.cs`: resolve the interface
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneLayoutEditorHost.cs`

**Interfaces:**
- Produces:

```csharp
public interface ISkinLayoutEditor
{
    BindableList<ISerialisableDrawable> SelectedComponents { get; }
    RitsuInterfaceEditSession? InterfaceSession { get; }
    void DeleteItems(ISerialisableDrawable[] items);
    void BringSelectionToFront();
    void SendSelectionToBack();
}
```

- `SkinBlueprintContainer(params ISerialisableDrawableContainer[] targets)`. The editor during a run keeps passing its one selected target.
- The host also provides `IEditorChangeHandler` and `EditorClipboard` to its children, as the editor does.

- [ ] **Step 1: Write the failing tests** in `TestSceneLayoutEditorHost`. A minimal test host implements `ISkinLayoutEditor` over two `SkinnableContainer`s holding test elements (reuse `TestSceneInterfaceLookup`'s test elements).
  - `ClickSelectsInEitherContainer`
  - `BoxSelectSpansBothContainers`
  - `DragMovesTheSelection`: the position changes; the move is driven with InputManager.
  - `DeleteKeyCallsTheHost`
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneLayoutEditorHost`. Expected: build error (no `ISkinLayoutEditor`).
- [ ] **Step 3: Implement.** `SkinEditor` changes only its cache attribute and `implements` line; its behaviour is unchanged.
- [ ] **Step 4: Run** the filter, `TestSceneInterfaceEditing`, and the HUD/SkinEditor filter. Expected: PASS; baseline failures only.
- [ ] **Step 5: Commit** `refactor(skin-editor): layout tools usable outside the editor window`.

### Task 4 (Codex Sol): One Layers list

**Files:**
- Create:
  - `client/osu.Game/Overlays/SkinEditor/RitsuLayersSection.cs`, replacing `RitsuLayersPanel.cs` (delete it)
  - `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceLayers.cs` (rewrite)
- Do not touch: `SkinEditor.cs` and the workshop files. Claude wires the section into the editor's sidebar and into the workshop.

**Interfaces:**
- Consumes: Task 2's session API.
- Produces: `RitsuLayersSection(RitsuInterfaceEditSession session, BindableList<ISerialisableDrawable> selection)`, a `CompositeDrawable` with auto height and relative width.
  - One list, front layer at the top.
  - Rows have: eye (hide), lock, element count, and expand to list elements.
  - A playfield element shows a playfield mark, with the tooltip "Follows the playfield: drawn under the HUD".
  - Double-click renames.
  - Right-click menu: "Move selection here" (disabled for hidden or locked layers, as Sol's first build), "New layer above", "Delete layer" (disabled for the last layer).
  - A "New layer" text action.
  - Drag to reorder.
  - The current layer is highlighted.
  - Selection sync: selecting an element highlights its layer; clicking an element row selects it.
  - It rebuilds on `DraftChanged` and `Reloaded`.

- [ ] **Step 1: Write the failing tests:**
  - `ShowsOneList` (the three zones' elements in one list);
  - `ClickingEyeHidesTheLayer`;
  - `DragReordersLayers` (depth order in the ruleset HUD follows);
  - `DoubleClickRenames`;
  - `MoveSelectionHere`;
  - `SelectingAnElementHighlightsItsLayer`;
  - `PlayfieldElementsAreMarked`.
  - Host: a `PlayerTestScene` like `TestSceneInterfaceEditing`, with the session from a `SkinEditor` on the player. The section is added by the test itself, since the editor is not wired yet.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneInterfaceLayers` (build-sol). Expected: FAIL.
- [ ] **Step 3: Implement**, following the Ritsu UI list conventions.
- [ ] **Step 4: Run** the filter. Expected: PASS. Report in French: the pass/fail per check, the diff stat, then what was skipped, where it deviated from the brief, and the risks.
- [ ] **Step 5:** Claude reviews the diff, wires `RitsuLayersSection` into `SkinEditor`'s components sidebar where `RitsuLayersPanel` was, reruns the filter and the HUD/SkinEditor filter, and commits `feat(interfaces): one Layers list`.

### Task 5: The Gameplay category

**Files:**
- Create:
  - `client/osu.Game/Screens/SkinWorkshop/WorkshopGameplayEditor.cs`: the HUD preview, plus a host implementing `ISkinLayoutEditor` with blueprints over the preview's three gameplay containers, the change handler, the clipboard, and the keys Undo/Redo/Copy/Cut/Paste/Delete/Ctrl+A
  - `WorkshopGameplayPanel.cs`: the right column, with sections Versions (`WorkshopInterfaceVersionList`, restyled as a section), Layers (`RitsuLayersSection`) and Element
- Modify:
  - `WorkshopCategory.cs` (`Gameplay`, listed first)
  - `WorkshopCategoryList.cs` (icon; shown for every style)
  - `WorkshopSettingsPanel.cs` (`HasContent(Gameplay) == true`, `HasValues(Gameplay) == false`)
  - `SkinWorkshopScreen.cs`
  - `WorkshopPreview.cs` (only if needed)
  - `WorkshopUnsavedChangesDialog.cs`
- Delete: `WorkshopGameplayTab.cs`, and the screen's `Tab` and `TabButton` (the header goes back to the "Skin Workshop" title).
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopGameplay.cs`, replacing `TestSceneWorkshopGameplayTab.cs`.

**Interfaces:**
- Consumes: Tasks 2–4.
- Produces:
  - `SkinWorkshopScreen.GameplayEditor : WorkshopGameplayEditor?` (exists while Gameplay is selected);
  - `SkinWorkshopScreen.GameplayPanel : WorkshopGameplayPanel`;
  - `WorkshopGameplayEditor.Session : RitsuInterfaceEditSession?`;
  - `WorkshopGameplayEditor.HasUnsavedChanges`, `Save()`, `Discard()`;
  - `WorkshopGameplayPanel.Versions`, `.Layers`, `.Element`;
  - `WorkshopGameplayEditor.ShowLibrary : BindableBool`, used by Task 6.
- Behaviour, from the spec:
  - **Centre:** the editable HUD preview (Tab shows the component library, Task 6).
  - **Right:** Versions / Layers / Element, and no simulation.
  - **Element:** the selected element's name, "Follows: the screen / the playfield" (a two-way switch calling `SetFollowsPlayfield`), and the editor's `SkinSettingsToolbox` for it. Anchor and origin stay in the right-click menu, as in the editor (ledger this).
  - **Footer:**
    - Save (Ctrl+S) writes the retouches and the interface;
    - Reset (F2) on Gameplay = `RevertToDefault`;
    - Compare (F3) on Gameplay shows the screen without the version (the session's draft is set aside while it is held, and the blueprints are hidden);
    - the Gameplay button is disabled.
  - **One unsaved state:** `HasUnsavedChanges` is true if the retouches or the interface have unsaved changes. The existing prompt covers both on exit and on a skin switch, and its Save saves both.
  - **Versions:**
    - switching, deleting the edited version and New version keep the first build's behaviour and rulings, including the prompt on a switch with unsaved changes;
    - New version copies what is shown.
  - **Selected outside Gameplay:** the preview and editor are dropped, keeping the draft. Switching categories does not ask.

- [ ] **Step 1: Write the failing tests** in `TestSceneWorkshopGameplay`:
  - `GameplayIsACategory`;
  - `ClickSelectsAnElementOnThePreview` (InputManager) and `DragMovesIt`;
  - `ElementSectionShowsTheSelection`;
  - `FollowsSwitchMovesTheElement`;
  - `NewVersionCopiesWhatIsShown`;
  - `ClickActivatesAVersion`;
  - `DeleteAsksFirst`;
  - `DuplicateAddsACopy`;
  - `SwitchingVersionWithUnsavedChangesAsks`;
  - `SwitchingCategoryKeepsTheDraft`;
  - `ResetRevertsToDefault`;
  - `CompareShowsTheScreenWithoutTheVersion`;
  - `UnsavedRetouchesAndInterfaceAskOnce` (Review Focus 4);
  - `LockedElementsAreNeverSelected` (box select and Ctrl+A; Review Focus 5).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneWorkshopGameplay`. Expected: FAIL.
- [ ] **Step 3: Implement.** If hosting the tools needs a change to the shared tools beyond Task 3's interface, stop and ledger a ruling before changing them.
- [ ] **Step 4: Run** the filter, then the workshop suite and the HUD/SkinEditor filter. Expected: PASS; suite all green; baseline failures only.
- [ ] **Step 5: Commit** `feat(skin-workshop): Gameplay category`.

### Task 6 (Codex Sol, in parallel with Task 5): Component library

**Files:**
- Create:
  - `client/osu.Game/Screens/SkinWorkshop/WorkshopComponentLibrary.cs`
  - `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopComponentLibrary.cs`
- Do not touch: any other file. Claude wires the drawable into the screen in Task 5's area after both are done.

**Interfaces:**
- Produces: `WorkshopComponentLibrary(SkinnableContainer dependencySource)`, a `CompositeDrawable` filling its parent.
  - It lists the placeable components the way `SkinComponentToolbox` finds them: types implementing `ISerialisableDrawable` with `IsPlaceable`, the Torii-exclusive ones first, and only those whose dependencies the source provides. Reuse its discovery and preview code; do not copy it.
  - Each item is a tile with the component's live preview and its name, in the library's tile style (`WorkshopSkinTile` look) with a search field.
  - `event Action<Type>? Picked` fires on click.

- [ ] **Step 1: Write the failing tests:**
  - `ListsHudComponents` (an `ArgonScoreCounter` tile among them);
  - `ToriiExclusiveFirst`;
  - `SearchFilters`;
  - `ClickRaisesPicked`.
  - Host: a `PlayerTestScene`; the source is the player's ruleset HUD container.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TestSceneWorkshopComponentLibrary` (build-sol). Expected: FAIL.
- [ ] **Step 3: Implement.** If reusing the toolbox's discovery needs a change to `SkinComponentToolbox.cs`, stop and report rather than changing it.
- [ ] **Step 4: Run** the filter. Expected: PASS. Report in French, as Task 4.
- [ ] **Step 5:** Claude wires it into the Gameplay centre:
  - Tab toggles it;
  - `Picked` places the component in the current layer at the screen centre, and returns to the preview.
  - Claude adds `PickingAComponentPlacesItInTheCurrentLayer` to `TestSceneWorkshopGameplay`, runs the workshop suite and commits `feat(skin-workshop): component library for Gameplay`.

### Task 7: Documentation and validation (after Nathan's review)

Nathan reviews the whole part himself in game first (Nathan, 2026-12-06: docs are never updated before his review). Stop after the final review's fix pass, tell him what to check, and do this task only once he has reviewed.


**Files:**
- Modify:
  - `GUIDE.md` (Skin Workshop section)
  - `CHANGELOG.md`
  - `ROADMAP.md` (step 4 part 1 shipped, later screens planned)
  - `VALIDATION.md` (automated tests run; the in-game check of skin files is unconfirmed until Nathan does it)
  - `skills/ritsu-ui/references/ui-guide.md` (only after Nathan validates the look)
- Use `skills/changelog-versioning/SKILL.md`.

- [ ] **Step 1:** Write the docs from the shipped behaviour only, distinguishing the first build (replaced) from this one.
- [ ] **Step 2: Run** `Bootstrap.ps1`, the workshop suite and the HUD/SkinEditor filter. Expected: as the baselines.
- [ ] **Step 3: Commit** `docs(skin-workshop): interfaces part 1`.

### Final review (before Task 7)

Codex Sol reviews the branch from `b4c7b6f` (read-only), with this plan, the spec, the Review Focus and the ledger's rulings. Then one fix pass, each fix test-first.
