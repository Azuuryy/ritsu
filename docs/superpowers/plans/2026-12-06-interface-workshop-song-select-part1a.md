# Interface Workshop, part 1a: Song Select main components Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A separate Interface Workshop where Song Select's own components (beatmap list, beatmap info, search, leaderboard, active
mods) can be switched between their lazer and stable versions, moved and resized, saved as named versions, and used by the real
Song Select.

**Architecture:** Song Select wraps each real component in a *slot* that stays in its place in the screen's tree (input, shear,
dependencies unchanged). A saved Song Select interface holds one invisible serialisable *frame* per main component in its layer list;
the frame tells its slot which version to show and how far to move and scale it, and draws the slot through a proxy so layer order
holds. Without a saved interface, the slots stay at their defaults and the screen is exactly today's.

**Tech Stack:** C# / osu-framework / osu!lazer (Torii fork), NUnit visual test scenes.

**Spec:** `docs/superpowers/specs/2026-12-06-interface-workshop-song-select-design.md` (approved by Nathan 2026-12-06).

## Scope of this part

The spec is delivered in parts, each reviewed in game by Nathan:

- **1a (this plan):** storage per screen, frames and slots, Song Select reorganised into slots, the runtime, the Interface Workshop
  with the Song Select category, version choice, moving and resizing, the Components library tab.
- **1b (own plan):** the footer and the back button as main components (they belong to `ScreenStackFooter`, not to Song Select), style
  settings, the in-game skin editor saving to the Song Select interface.
- **1c (own plan):** added elements and their library on Song Select; the skin-override rule for added elements.
- **1d (own plan):** the stable beatmap list.

Ruling (from the spec's "the builder confirms this split"): in lazer, the leaderboard and the beatmap details share
`BeatmapDetailsArea` (one tab header). Splitting them would change behaviour, so the **lazer leaderboard version is the whole
`BeatmapDetailsArea`** and the **lazer beatmap info version is `BeatmapTitleWedge`**. In stable, the info version is
`LegacyTopDecoration` + `LegacyBeatmapInfoPanel`, and the search version is the rest of `LegacySongSelectTop` (dropdowns, group tabs,
search box, collection dropdown).

## Global Constraints

- Never write to skins, the realm or linked osu!lazer data. Interfaces go to `ritsu/interfaces/song-select/`; Gameplay stays in
  `ritsu/interfaces/gameplay/`.
- No automatic deletions or migrations. Gameplay interfaces load and behave exactly as before.
- Song Select without a saved Song Select interface is exactly today's screen, in lazer and in stable mode (including the 1366×768
  aspect lock in stable mode).
- A broken or old interface never breaks Song Select: a missing main component falls back to its default version at its default
  place; an unknown element is skipped.
- With a saved Song Select interface, the option "Stable-style song select" (`OsuSetting.ToriiLegacyFooterUseSkin`) is ignored for the
  components on Song Select; the footer (part 1b) still follows it. No aspect lock.
- The workshop preview changes nothing: no play started, no screen pushed, no file written outside `ritsu/interfaces`, the global
  beatmap, ruleset and mods unchanged.
- In the workshop, clicks select, move and resize; the components do not react.
- A main component exists at most once; copy, paste and duplicate skip it; deleting it is refused.
- Auth, score submission and telemetry stay disabled. CRLF files (edit with Python bytes, never `sed -i`), no `object.Equals`,
  framework changes into `patches/framework-offline.patch`. Game UI follows `skills/ritsu-ui/SKILL.md`.
- Commit locally only; end each commit message with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **Resizing the window or toggling the toolbar after placing frames:** a moved component keeps its place relative to its anchor and
   its slot follows on the next frame, without drifting. (Test in Task 4: `FrameFollowsAfterResize`.)
2. **Switching the "Stable-style song select" option while a saved interface is active:** the components do not change; the footer
   alone follows it. (Test in Task 4: `OptionIgnoredWithSavedInterface`.)
3. **A saved interface with the same component twice** (hand-edited file): only the first frame drives the slot; the second is
   skipped. (Test in Task 2: `DuplicateFrameIsSkipped`.)
4. **Changing skin while Song Select shows stable components from an interface:** the stable components rebuild with the new skin's
   images, as today, and stay at their moved place. (Test in Task 3: `SkinChangeKeepsMovedStableComponent`.)
5. **Leaving the workshop with unsaved changes, then opening Song Select:** the screen shows the saved version, never the draft.
   (Test in Task 6: `DraftNotShownOutsideWorkshop`.)

## Test commands

- `S=C:/Users/natha/AppData/Local/Temp/claude/s/572327235065/scratchpad`
- Build: `cd client && dotnet build osu.Game.Tests --artifacts-path $S/build-claude`
- One scene: `dotnet test osu.Game.Tests --no-build --artifacts-path $S/build-claude --filter "FullyQualifiedName~<Name>"`
- Song Select filter: `--filter "FullyQualifiedName~Visual.SongSelect"`. Before Task 3, record its failures on the base commit into
  `$S/trx-songselect-base` (trx logger) and compare failure lists, not counts, after each task.
- Workshop suite: `bash $S/suite-claude.sh` (475/475 on the base).

---

### Task 1: Interfaces stored per screen

**Files:**
- Create: `client/osu.Game/Skinning/Interfaces/RitsuInterfaceScreen.cs`, `client/osu.Game/Skinning/Interfaces/RitsuInterfaceLayoutSet.cs`
- Modify: `RitsuInterfaceStore.cs` (constructor), `RitsuInterfaceZone.cs` (enum, `For`), `RitsuInterfaceLayouts.cs` (`CreateLayout` by
  screen), `client/osu.Game/Skinning/SkinnableContainer.cs:54-82`, `client/osu.Game/OsuGameBase.cs:371`
- Test: `client/osu.Game.Tests/Skins/RitsuInterfaceScreensTest.cs`

**Interfaces:**
- Produces:
  - `public enum RitsuInterfaceScreen { Gameplay, SongSelect }`
  - `RitsuInterfaceStore(Storage gameStorage, RitsuInterfaceScreen screen = RitsuInterfaceScreen.Gameplay)`; folder
    `ritsu/interfaces/gameplay` or `ritsu/interfaces/song-select`; `public RitsuInterfaceScreen Screen { get; }`.
  - `RitsuInterfaceZone.SongSelect` **appended** after the existing members (stored by name).
  - `RitsuInterfaceZones.For(lookup)` returns `SongSelect` for `GlobalSkinnableContainers.SongSelect`;
    `RitsuInterfaceZones.ScreenOf(RitsuInterfaceZone zone) -> RitsuInterfaceScreen`.
  - `public class RitsuInterfaceLayoutSet { RitsuInterfaceLayouts Gameplay; RitsuInterfaceLayouts SongSelect; RitsuInterfaceLayouts? For(RitsuInterfaceZone zone); }`
    cached by `OsuGameBase` **in addition to** the gameplay `RitsuInterfaceLayouts`, which stays cached by type for existing consumers.
  - `RitsuInterfaceLayouts.CreateLayout` answers only its own screen's zones. For `SongSelect` it returns null when `Shown` is null or
    has no layers, and otherwise a container built from the layers exactly as for the screen zone of Gameplay (no playfield split).
    Ruling for 1a: the "skin interfaces override" setting does not apply to the Song Select zone yet (it only has main components,
    which always come from the interface); part 1c adds the skin's own added elements.

- [ ] **Step 1: Write the failing tests** in `RitsuInterfaceScreensTest` (NUnit, temporary `Storage`):
  - `SongSelectVersionsLiveInTheirOwnFolder`: save a version in a `SongSelect` store; assert the file is under
    `ritsu/interfaces/song-select/` and a `Gameplay` store on the same storage lists 0 versions.
  - `GameplayStoreIsUnchanged`: a store built with the one-argument constructor reads `ritsu/interfaces/gameplay/`.
  - `SongSelectContainerMapsToItsZone`: `RitsuInterfaceZones.For(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.SongSelect))`
    is `RitsuInterfaceZone.SongSelect`, and `ScreenOf` gives `SongSelect`.
  - `GameplayLayoutsIgnoreSongSelect`: gameplay `RitsuInterfaceLayouts` with an active version returns null for the SongSelect lookup.
- [ ] **Step 2: Run** the build and `--filter "FullyQualifiedName~RitsuInterfaceScreensTest"`. Expected: build error (missing types).
- [ ] **Step 3: Implement** the Interfaces block. `SkinnableContainer` resolves `RitsuInterfaceLayoutSet` (nullable) and uses
  `set.For(zone)` for both `CreateLayout` and the revision binding; it keeps resolving nothing else new.
- [ ] **Step 4: Run** the new test, then `bash $S/suite-claude.sh` and the HUD filter compared with `trx-hud-base`. Expected: new test
  PASS, suite 475/475, HUD failures unchanged (14, all pre-existing).
- [ ] **Step 5: Commit** `feat(interface-workshop): interfaces stored per screen`.

### Task 2: Main component frames and slots

**Files:**
- Create: `client/osu.Game/Skinning/Interfaces/RitsuMainComponent.cs` (frame), `client/osu.Game/Skinning/Interfaces/RitsuMainComponentSlot.cs`,
  `client/osu.Game/Skinning/Interfaces/IRitsuMainComponentHost.cs`, `client/osu.Game/Skinning/Interfaces/RitsuSongSelectComponents.cs`
- Modify: `client/osu.Game/Skinning/SerialisedDrawableInfo.cs:135` and `client/osu.Game/Overlays/SkinEditor/SkinEditor.cs:710`
  (exclude the frame from the generic component list and from paste, as `RitsuSkinPiece`), `RitsuInterfaceLayouts.cs` (skip duplicates)
- Test: `client/osu.Game.Tests/Visual/Gameplay/TestSceneMainComponentFrame.cs` (or the folder the HUD tests use)

**Interfaces:**
- Produces:
  - `public enum RitsuComponentVersion { Lazer, Stable }`
  - `public static class RitsuSongSelectComponents` with constants `BEATMAP_LIST = "song-select.beatmap-list"`,
    `BEATMAP_INFO = "song-select.beatmap-info"`, `SEARCH = "song-select.search"`, `LEADERBOARD = "song-select.leaderboard"`,
    `ACTIVE_MODS = "song-select.active-mods"`; `IReadOnlyList<string> All` in that order;
    `IReadOnlyList<RitsuComponentVersion> VersionsOf(string id)` (beatmap list: Lazer only; active mods: Stable only; others both);
    `string NameOf(string id)` ("Beatmap list", "Beatmap info", "Search", "Leaderboard", "Active mods").
  - `public partial class RitsuMainComponent : CompositeDrawable, ISerialisableDrawable` with
    `[SettingSource("Component", HideInSettings = true)] Bindable<string> ComponentID` and
    `[SettingSource("Version", HideInSettings = true)] Bindable<RitsuComponentVersion> Version`; `UsesFixedAnchor` as `RitsuSkinPiece`;
    `static RitsuMainComponent For(string id, RitsuComponentVersion version)`; `string DisplayName` = `NameOf(id)`.
  - `public interface IRitsuMainComponentHost { RitsuMainComponentSlot? SlotFor(string id); }`
  - `public partial class RitsuMainComponentSlot : Container` with `string ID`, `Drawable? Lazer`, `Drawable? Stable`,
    `Bindable<RitsuComponentVersion> Version`, `RectangleF DefaultScreenBounds` (screen space, at no offset), `void Drive(Vector2 offset, Vector2 scale)`,
    `void Release()` (back to no offset, scale 1, version from the option), `bool ShownByDefault` (false for `ACTIVE_MODS` in lazer
    mode, as today; a frame always shows its slot).

Behaviour the tests pin:
- The slot applies `Drive` to an **inner** content container, never to itself, so a slot inside a flow keeps its flow place.
- The frame, once loaded and given a host, takes the size and default place of its slot's `DefaultScreenBounds` converted to its
  parent's space **when it has never been placed** (a new frame), then on every update drives the slot so the slot's bounds match the
  frame's screen bounds (offset = frame top-left − default top-left, scale = frame size / default size).
- The frame shows `slot.CreateProxy()` so the slot draws at the frame's depth; the frame itself draws nothing else.
- The frame sets the slot's `Version` to its own if the slot offers it, else the first of `VersionsOf(id)`.
- When the frame is disposed or removed, it calls `slot.Release()`.
- Without a host (for example in another screen), the frame draws nothing and does not throw.
- `RitsuInterfaceLayouts.build` keeps the first frame per `ComponentID` and skips later ones.

- [ ] **Step 1: Write the failing tests** in `TestSceneMainComponentFrame`, with a test host caching `IRitsuMainComponentHost` and two
  slots (`Lazer` and `Stable` are coloured boxes of known size):
  - `NewFrameTakesItsSlotsPlace`: add `RitsuMainComponent.For(SEARCH, Lazer)`; assert frame screen bounds ≈ slot default bounds.
  - `MovingTheFrameMovesTheSlot`: set frame position +100 px in X; assert slot inner bounds moved +100 px (screen space, ±1).
  - `ScalingTheFrameScalesTheSlot`: frame scale 2; slot inner bounds width doubled.
  - `FrameChoosesTheVersion`: `Version = Stable`; slot's `Stable` present and `Lazer` hidden (alpha 0, no input).
  - `UnofferedVersionFallsBack`: frame for `BEATMAP_LIST` with `Stable`; slot shows `Lazer`.
  - `RemovingTheFrameReleasesTheSlot`: remove frame; slot inner offset zero, scale 1.
  - `FrameWithoutHostDrawsNothing`: no host cached; no exception, frame has no children.
  - `DuplicateFrameIsSkipped`: a version with two `SEARCH` frames builds a layout with one.
  - `FrameIsNotAGenericComponent`: `SerialisedDrawableInfo` available types exclude `RitsuMainComponent`.
- [ ] **Step 2: Run** the scene. Expected: build error, then FAIL on each assertion once types exist.
- [ ] **Step 3: Implement** the Interfaces block. Hiding a version = alpha 0 **and** `AlwaysPresent = false` with input blocked
  (`PropagatePositionalInputSubTree`/`PropagateNonPositionalInputSubTree` false on the hidden content).
- [ ] **Step 4: Run** the scene and the workshop suite. Expected: PASS, suite green.
- [ ] **Step 5: Commit** `feat(interface-workshop): main component frames and slots`.

### Task 3: Song Select reorganised into slots

**Files:**
- Modify: `client/osu.Game/Screens/Select/SongSelect.cs` (load layout, `updateLegacyChrome`, `rebuildLegacyChrome`), 
  `client/osu.Game/Screens/Select/LegacySongSelectTop.cs` (split)
- Create: `client/osu.Game/Screens/Select/LegacySongSelectInfo.cs` (decoration + info panel half of the stable top)
- Test: `client/osu.Game.Tests/Visual/SongSelect/TestSceneSongSelectSlots.cs`

**Interfaces:**
- Consumes: `RitsuMainComponentSlot`, `IRitsuMainComponentHost`, `RitsuSongSelectComponents` (Task 2).
- Produces: `SongSelect` implements and caches `IRitsuMainComponentHost` for its children; `internal IReadOnlyDictionary<string, RitsuMainComponentSlot> Slots`.

Slots and their contents:

| Slot | Lazer | Stable |
|---|---|---|
| `BEATMAP_LIST` | the right column's carousel container (carousel + no-results placeholder) | — |
| `BEATMAP_INFO` | `ShearAligningWrapper(titleWedge)` | `LegacySongSelectInfo` in its own 1366×768 `DrawSizePreservingFillContainer` |
| `SEARCH` | `FilterControl` | `LegacySongSelectTop` (without the info half) in its own 1366×768 container |
| `LEADERBOARD` | `ShearAligningWrapper(detailsArea)` | the legacy leaderboard container |
| `ACTIVE_MODS` | — | the legacy mods container |

- Each slot sits **where its content sits today** in the tree, so input order, shear and masking are unchanged.
- `updateLegacyChrome` sets each slot's version from the option instead of fading the containers; the aspect lock stays as today.
- `rebuildLegacyChrome` (skin change while stable) rebuilds the stable contents of `BEATMAP_INFO` and `SEARCH` inside their slots,
  without touching a slot's drive.
- `LegacySongSelectTop` keeps `FilterControl` wiring; `LegacySongSelectInfo` takes the parts at `LegacySongSelectTop.cs:96-107`.

- [ ] **Step 1: Record the baseline** Song Select failures (trx) on the base commit into `$S/trx-songselect-base`.
- [ ] **Step 2: Write the failing tests** in `TestSceneSongSelectSlots` (derive from `SongSelectTestScene`):
  - `EverySlotExists`: after the screen loads, `Slots.Keys` equals `RitsuSongSelectComponents.All`.
  - `OptionOffShowsLazer` / `OptionOnShowsStable`: with the option set before pushing, each slot's version is the expected one
    (`BEATMAP_LIST` Lazer in both; `ACTIVE_MODS` Stable in both, hidden when off).
  - `StableModeKeepsAspectLock`: option on → `OsuGame` aspect lock is 1366/768 (as today).
  - `SkinChangeKeepsMovedStableComponent`: option on, `Drive(new Vector2(50, 0), Vector2.One)` on `BEATMAP_INFO`, change skin; after the
    rebuild the stable info's screen bounds are still +50 px from default.
- [ ] **Step 3: Run** the scene. Expected: FAIL (no `Slots`).
- [ ] **Step 4: Implement** the reorganisation.
- [ ] **Step 5: Run** the scene, then the Song Select filter and compare failure lists with the baseline. Expected: scene PASS, no new
  failure in the filter.
- [ ] **Step 6: Commit** `refactor(song-select): main components in slots`.

### Task 4: Song Select uses the saved interface

**Files:**
- Modify: `SongSelect.cs` (resolve the Song Select `RitsuInterfaceLayouts`; aspect lock and option only when no version is shown),
  `client/osu.Game/Localisation/ToriiWelcomeStrings.cs` and the settings hint for the option
- Test: `client/osu.Game.Tests/Visual/SongSelect/TestSceneSongSelectInterface.cs`

**Interfaces:**
- Consumes: `RitsuInterfaceLayoutSet.SongSelect` (Task 1), frames (Task 2), slots (Task 3).
- Produces: `SongSelect.UsesInterface` (`internal bool`): true while the Song Select layouts show a version with layers.

- The frames reach the slots through `skinnableContent`, which is already a `SkinnableContainer` for
  `GlobalSkinnableContainers.SongSelect`; no new container.
- While `UsesInterface`: no aspect lock, and the option is not read for components that have a frame. Ruling: a slot without a frame
  keeps the spec's default (today's screen for the current option), which is also what Reset gives.
- Option hint, added to the existing hint text: "Ignored while a Song Select interface from the Interface Workshop is saved."

- [ ] **Step 1: Write the failing tests** in `TestSceneSongSelectInterface` (save versions in a test `RitsuInterfaceStore` for
  `SongSelect` on the test storage):
  - `MixedVersionsWork`: version with `BEATMAP_LIST` Lazer and `SEARCH` Stable; filter by typing in the stable search box, select a
    beatmap with the keyboard, press Enter; assert the filter applied, selection moved and the player loader was pushed.
  - `MovedComponentStaysMovedAfterReload`: frame for `LEADERBOARD` at +120 px; exit and re-enter Song Select; slot offset still +120.
  - `MissingComponentFallsBack`: version without `BEATMAP_INFO`; slot at no offset with the option's version.
  - `UnknownElementIsSkipped`: version with an element whose type does not exist; screen loads, every slot present.
  - `OptionIgnoredWithSavedInterface`: version with `SEARCH` Lazer; toggle the option on; slot stays Lazer, no aspect lock.
  - `FrameFollowsAfterResize`: frame at +100 px with a fixed anchor; resize the test window/host size; slot bounds equal frame bounds.
- [ ] **Step 2: Run** the scene. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the scene, the Song Select filter against the baseline, and the workshop suite. Expected: PASS, no new failures.
- [ ] **Step 5: Commit** `feat(song-select): use the saved Song Select interface`.

### Task 5: Shared interface editor extracted from Gameplay

**Files:**
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopInterfaceEditor.cs` (base), `client/osu.Game/Screens/SkinWorkshop/WorkshopInterfacePanel.cs`
  if the panel needs a base too
- Modify: `WorkshopGameplayEditor.cs`, `WorkshopGameplayPanel.cs`, `RitsuInterfaceEditSession.cs` (takes `RitsuInterfaceLayouts` for any
  screen; its zone handling covers `SongSelect` as a screen zone)
- Test: existing `TestSceneWorkshopGameplay` and HUD/skin-editor tests (no new behaviour)

**Interfaces:**
- Produces: `public abstract partial class WorkshopInterfaceEditor : CompositeDrawable, ISkinLayoutEditor, IEditorChangeHandler, IKeyBindingHandler<PlatformAction>`
  holding everything in `WorkshopGameplayEditor` that is not about gameplay: session, versions (Activate/New/Rename/Duplicate/Delete),
  Save/Discard/RevertToDefault/ConfirmLeave, selection, undo/redo, layers, delete/front/back, `Previewing`, `ShowLibrary`, `Comparing`.
  Abstract: `protected abstract RitsuInterfaceLayouts Layouts { get; }`, `protected abstract Drawable CreatePreview()`,
  `protected abstract IEnumerable<SkinnableContainer> Targets()`, `public abstract string DefaultName { get; }`.
  `WorkshopGameplayEditor : WorkshopInterfaceEditor` keeps the gameplay parts (skin, retouch draft, HUD preview, library tabs, pieces).
  `WorkshopGameplayPanel` attaches to a `WorkshopInterfaceEditor`.

- [ ] **Step 1: Run** the workshop suite and the HUD filter before touching anything. Expected: 475/475, HUD 14 pre-existing.
- [ ] **Step 2: Extract** the base class. Pure move: no renamed public member used by tests, no behaviour change.
- [ ] **Step 3: Run** the same two runs. Expected: identical results.
- [ ] **Step 4: Commit** `refactor(skin-workshop): interface editor base shared by screens`.

### Task 6: The Interface Workshop and its Song Select category

**Files:**
- Create: `client/osu.Game/Screens/InterfaceWorkshop/InterfaceWorkshopScreen.cs`, `InterfaceWorkshopCategory.cs` (enum with
  `SongSelect` only), `WorkshopSongSelectEditor.cs` (`: WorkshopInterfaceEditor`), `WorkshopSongSelectPreview.cs`
- Modify: `client/osu.Game/Screens/Menu/ButtonSystem.cs:200-210` and `MainMenu.cs` (button), `OsuGameBase.cs` (Song Select store),
  `client/osu.Game/Localisation/*` if the menu text is localised there
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceWorkshop.cs`

**Interfaces:**
- Consumes: `WorkshopInterfaceEditor` (Task 5), `RitsuInterfaceLayoutSet.SongSelect` (Task 1), `SongSelect.Slots` (Task 3).
- Produces: `InterfaceWorkshopScreen` (`OsuScreen`) with the Skin Workshop's shell (category list, centre preview, right column
  `WorkshopGameplayPanel`-style Versions / Layers / Element, footer Save / Reset / Compare, full preview with Tab and Escape only).
  `WorkshopSongSelectPreview` hosts `WorkshopSongSelect : SoloSongSelect` in a private `OsuScreenStack`, like
  `WorkshopPreview.PreviewPlayback` hosts its player: own leased `Beatmap`, `Ruleset`, `Mods` bindables, a 16:9 letterboxed frame.

- `WorkshopSongSelect` overrides `OnStart` to do nothing and blocks every action that would push a screen, open an overlay, delete,
  edit, download or change data; its music preview is muted.
- The preview passes no input to Song Select: the editor's blueprints take every click (as `WorkshopPreview` does today with
  `PropagateNonPositionalInputSubTree => false`).
- Menu: a second button "interface workshop" under the same entry as "skin workshop" in `ButtonSystem`, following
  `skills/ritsu-ui` (icon, colour and key chosen there; read the skill before).
- The draft is shown only inside the workshop preview (`Layouts.Draft` cleared on leaving, as for Gameplay).

- [ ] **Step 1: Write the failing tests** in `TestSceneInterfaceWorkshop`:
  - `OpensOnSongSelect`: push the screen; the category is `SongSelect` and the preview shows a `WorkshopSongSelect` with all slots.
  - `PreviewChangesNothing`: note the global beatmap, ruleset and mods; click the preview's search, carousel and leaderboard; assert
    nothing changed, no screen pushed, and the store's folder has no new file.
  - `DraggingMovesAComponent`: select the `LEADERBOARD` frame, drag 100 px; the slot moved 100 px; Save writes a version holding the frame.
  - `DraftNotShownOutsideWorkshop`: move a frame, leave without saving (discard), push `SoloSongSelect`; the slot is at no offset.
  - `FullPreviewHasNoButtons`: Tab shows the full preview; no button in it; Escape returns.
- [ ] **Step 2: Run** the scene. Expected: FAIL.
- [ ] **Step 3: Implement.** Reuse shared Skin Workshop pieces; move a piece to a shared place rather than copy it.
- [ ] **Step 4: Run** the scene, the workshop suite and the Song Select filter. Expected: PASS, no new failures.
- [ ] **Step 5: Commit** `feat(interface-workshop): the Interface Workshop with Song Select`.

### Task 7: Version choice and the Components library tab

**Files:**
- Modify: `WorkshopSongSelectEditor.cs`, the Element section of the right column, `WorkshopComponentLibrary.cs` (a Components tab fed by
  the editor), `SkinEditor.cs` (copy/paste/duplicate/delete skip frames)
- Test: `TestSceneInterfaceWorkshop` (new cases)

**Interfaces:**
- Produces: `WorkshopSongSelectEditor.SetVersion(string componentID, RitsuComponentVersion version)` — replaces the frame's version and
  moves the frame to that version's default place and size (the slot's `DefaultScreenBounds` for that version), as **one undo step**;
  adds the frame if the draft has none.

- **Element section:** selecting a frame shows "Version" first (a dropdown or two buttons per `skills/ritsu-ui`, listing
  `VersionsOf(id)`), then position/size as for any element.
- **Library, Components tab:** first tab on Song Select; one tile per component and version (`NameOf(id)` + "Lazer"/"Stable"); a click
  calls `SetVersion`; the tile of the selected frame's current version is marked with the pink border.
- **Uniqueness:** copy, paste and duplicate leave frames out; Delete on a frame does nothing (no error sound needed).

- [ ] **Step 1: Write the failing tests:**
  - `PickingAVersionReplacesIt`: click the "Search — Stable" tile; one `SEARCH` frame, version Stable, at the stable default bounds.
  - `UndoRestoresVersionAndPlace`: after the above, undo; frame back to Lazer at its previous bounds; redo returns to Stable.
  - `NeverTwice`: select the `SEARCH` frame, copy and paste, then duplicate; still one `SEARCH` frame.
  - `DeleteIsRefused`: select a frame, press Delete; the frame remains.
  - `SelectedVersionTileIsMarked`: select the `LEADERBOARD` frame; its current version's tile is marked.
- [ ] **Step 2: Run.** Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the scene, the workshop suite and the Song Select filter. Expected: PASS, no new failures.
- [ ] **Step 5: Commit** `feat(interface-workshop): choose Song Select component versions`.

After Task 7: Codex Sol's final review of the whole part, one fix pass, then stop for Nathan's in-game review. Docs (GUIDE, CHANGELOG,
ROADMAP, VALIDATION, ritsu-ui guide) only after his review.
