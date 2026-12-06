# Interface Workshop, part 1b: Song Select footer, Back button, style and in-game editor Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make Song Select's footer and Back button main components of the Song Select interface, give every main component style settings, and make the in-game skin layout editor save Song Select to the Song Select interface instead of the skin.

**Architecture:** The footer and the Back button are drawn by the game's `ScreenStackFooter`, not by Song Select. `ScreenStackFooter` gets two `RitsuMainComponentSlot`s of its own (lazer and stable parts around the drawables it already has), and Song Select hands them out through `IRitsuMainComponentHost.SlotFor`, so the frames saved in the Song Select interface drive them like the other components. The footer slots are driven only while that Song Select is the leading screen and no overlay holds the footer. Style settings are two settings of the frame applied to its slot. The in-game editor opens a `RitsuInterfaceEditSession` on the Song Select layouts when the edited screen is Song Select.

**Tech Stack:** C# / osu!framework (Ritsu fork of the Torii client), NUnit visual tests in `osu.Game.Tests`.

**Spec:** `docs/superpowers/specs/2026-12-06-interface-workshop-song-select-design.md` (part 1b as split in `docs/superpowers/plans/2026-12-06-interface-workshop-song-select-part1a.md`, "Scope of this part").

## Scope of this part

- **1b (this plan):** in-game editor on Song Select saving to the Song Select interface; the footer and the Back button as main components (versions, moving, resizing), in the game and in the workshop preview; style settings.
- **Not in 1b:** added elements and their library (1c), the stable beatmap list (1d), the order of layers between main components (they stay drawn in Song Select's own order; listed for Nathan in 1a's validation), text size and per-component accent colours (see Task 4's ruling).

Rulings from reading the code (the spec leaves them to the builder):

- **The footer is one component**: Mode, Mods, Random, Options and the player card move together. Lazer version: `ScreenFooter`'s default chrome (its buttons, without its back button). Stable version: `LegacyFooter` (inside its 1366×768 `DrawSizePreservingFillContainer`), without its back button.
- **The Back button is its own component.** Lazer version: `ScreenFooter.BackButton` (`ScreenBackButton`). Stable version: the `LegacyBackButton` taken out of `LegacyFooter` into its own 1366×768 container in `ScreenStackFooter`, at the same place, with the same action (`BackButtonPressed`). A lazer footer with a stable Back button, and the reverse, must both work.
- **The footer is moved only while it belongs to Song Select.** When another screen leads, or an overlay (mod select…) holds the footer, the footer slots are reset to their default places and their frames stop driving them; the frames take them back when Song Select leads again with no overlay.
- **Without a saved Song Select interface**, the footer and the Back button follow the options as today (`ToriiLegacyFooterUseSkin` or `ToriiLegacySongSelectFooter` → stable). With one, the interface decides their versions; the options are ignored for them, as for the other components since 1a.

## Global Constraints

- Never write to skins, the realm or linked osu!lazer data. Song Select interfaces go to `ritsu/interfaces/song-select/`.
- No automatic deletions or migrations. Gameplay interfaces and Song Select interfaces saved by 1a load and behave as before (a 1a file has no footer or Back frame: both fall back to their default version at their default place).
- Song Select without a saved Song Select interface is exactly today's screen, footer included, in lazer and in stable mode (with the 1366×768 aspect lock in stable mode).
- A broken or old interface never breaks Song Select: a missing main component falls back to its default version at its default place; an unknown element is skipped.
- Other screens' footers (results, mod select overlay, multiplayer…) are never moved or switched by a Song Select interface.
- The workshop preview changes nothing: no play started, no screen pushed, no file written outside `ritsu/interfaces`, the global beatmap, ruleset, mods and music unchanged. In the workshop, clicks select, move and resize; components do not react.
- A main component exists at most once; copy, paste and duplicate skip it; deleting it is refused — in the workshop and in the in-game editor.
- Auth, score submission and telemetry stay disabled. CRLF files (edit with Python bytes, never `sed -i`), no `object.Equals`, framework changes into `patches/framework-offline.patch`. Game UI follows `skills/ritsu-ui/SKILL.md`.
- Commit locally only; end each commit message with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **Leaving Song Select with a moved footer** (to gameplay, results, the main menu, or opening mod select): the footer is back at its normal place on the other screen, and moved again when Song Select returns. (Task 2: `FooterResetsOnOtherScreens`, `FooterResetsWhileAnOverlayHoldsIt`.)
2. **A 1a interface without footer frames**, with the stable option on: the footer and Back button are stable, at their default places. (Task 2: `OldInterfaceKeepsTheOptionsFooter`.)
3. **Mixed footer and Back versions**: both Back buttons never show at once, and the shown one goes back. (Task 2: `StableBackWithLazerFooter`, `LazerBackWithStableFooter`.)
4. **The in-game editor on Song Select with no saved interface**: saving creates a Song Select version and leaves the skin's files and layout unchanged. (Task 1: `InGameEditorNeverWritesTheSkin`.)
5. **Opacity 0 on a main component**: it is not drawn but keeps working (the stable search still takes typing; the footer's keys still act). (Task 4: `TransparentComponentStillWorks`.)

---

### Task 1: The in-game editor saves Song Select to the Song Select interface

**Files:**
- Modify: `client/osu.Game/Overlays/SkinEditor/SkinEditor.cs` (`updateInterfaceSession`, `isInterfaceZone`)
- Modify: `client/osu.Game/Screens/InterfaceWorkshop/WorkshopSongSelectEditor.cs` (move `addMissingFrames` / `storedFrameIDs` out)
- Create: `client/osu.Game/Skinning/Interfaces/RitsuSongSelectFrames.cs`
- Test: `client/osu.Game.Tests/Visual/SongSelect/TestSceneSongSelectInterfaceEditing.cs` (new)

**Interfaces:**
- Consumes: `RitsuInterfaceLayoutSet` (`Gameplay`, `SongSelect`), `RitsuInterfaceEditSession(RitsuInterfaceLayouts, Func<IEnumerable<SkinnableContainer>>)`, `RitsuInterfaceZones.Of(lookup)`.
- Produces: `public static class RitsuSongSelectFrames { public static void AddMissing(SkinnableContainer target, SongSelect songSelect, RitsuInterfaceEditSession session); }` — adds a `RitsuMainComponent.For(id, slot.Version.Value)` for each slot shown by default that has no frame in `target` nor in the session's draft (hidden layers included; the rules Sol fixed in 1a). Used by the workshop editor and the in-game editor.

- [ ] **Step 1: Write the failing tests** in `TestSceneSongSelectInterfaceEditing : SongSelectTestScene` (cache a `RitsuInterfaceLayoutSet` on `LocalStorage` as `TestSceneSongSelectInterface` does; add a `SkinEditorOverlay` as the game does — read how `TestSceneSkinEditor`/`TestSceneSkinEditorNavigation` open it):
  - `InGameEditorNeverWritesTheSkin`: no saved Song Select interface; load Song Select; open the skin editor; drag the Leaderboard frame 100 px right; save. Assert: `store.Versions` has one version named "Song Select" with a `RitsuMainComponent` for `song-select.leaderboard`; the current skin's `SkinInfo` files/hash are unchanged and its `GlobalSkinnableContainers.SongSelect` layout is unchanged (null or as before).
  - `InGameEditorShowsEveryComponent`: open the skin editor on Song Select; every slot shown by default has exactly one frame (`ChildrenOfType<RitsuMainComponent>()` grouped by `ComponentID` all count 1).
  - `InGameEditorRefusesDelete`: select the Search frame; press Delete; the frame is still there.
- [ ] **Step 2: Run them** — `dotnet test osu.Game.Tests --filter FullyQualifiedName~TestSceneSongSelectInterfaceEditing < /dev/null` — Expected: the first two FAIL (no session on Song Select: the save goes to the skin, no frames added).
- [ ] **Step 3: Implement.** `SkinEditor.updateInterfaceSession` creates a session on `interfaceSet.SongSelect` when a target's `RitsuInterfaceZones.Of(lookup)` is `SongSelect`, on `interfaceSet.Gameplay` when it is a gameplay zone (`For`); `isInterfaceZone` uses `Of`. When the edited screen is a `SongSelect`, call `RitsuSongSelectFrames.AddMissing` once its targets' components are loaded (same condition as the workshop editor's `Update`). The workshop editor calls the shared helper instead of its private copy.
- [ ] **Step 4: Run** the new tests, `TestSceneInterfaceWorkshop`, `TestSceneSongSelectInterface` and the HUD/SkinEditor filter (`FullyQualifiedName~TestSceneSkinEditor|FullyQualifiedName~TestSceneHUD|FullyQualifiedName~SkinnableContainer|FullyQualifiedName~TestSceneInterface`) — Expected: new tests pass, no new failure against the 14 known `TestSceneSkinEditorNavigation` failures.
- [ ] **Step 5: Commit** `feat(song-select): in-game editor saves to the Song Select interface`.

### Task 2: Footer and Back button as main components in the game

**Files:**
- Modify: `client/osu.Game/Skinning/Interfaces/RitsuSongSelectComponents.cs` (`FOOTER = "song-select.footer"`, `BACK_BUTTON = "song-select.back-button"`, names "Footer" and "Back button", both with `Lazer` and `Stable` in `VersionsOf`, added to `All`)
- Modify: `client/osu.Game/Screens/Footer/ScreenStackFooter.cs` (two slots, version and drive rules)
- Modify: `client/osu.Game/Skinning/Select/LegacyFooter.cs` (`public bool ShowsBackButton { get; init; } = true;`)
- Modify: `client/osu.Game/Screens/Footer/ScreenFooter.cs` (show/hide its back button and its chrome separately)
- Modify: `client/osu.Game/Screens/Select/SongSelect.cs` (`SlotFor` returns the footer slots; resolve `ScreenStackFooter?`)
- Modify: `client/osu.Game/Skinning/Interfaces/RitsuMainComponent.cs` (re-claim a released slot)
- Modify: where `ScreenFooter` is cached (`OsuGame.cs`, `osu.Game/Tests/Visual/ScreenTestScene.cs`): also cache the `ScreenStackFooter`
- Test: `client/osu.Game.Tests/Visual/SongSelect/TestSceneSongSelectFooterInterface.cs` (new)

**Interfaces:**
- Consumes: `RitsuMainComponentSlot` (`Add`, `Version`, `DefaultVersion`, `Claim`, `Release`, `Drive`, `PartOf`), `IRitsuMainComponentHost.SlotFor(string)`.
- Produces: `ScreenStackFooter.FooterSlot` and `ScreenStackFooter.BackButtonSlot` (`RitsuMainComponentSlot`); `ScreenStackFooter.ReleaseSlots()` (resets both parts and releases their drivers). A frame whose slot was released claims it again on its next `Update` when `slot.Driver == null`.

- [ ] **Step 1: Write the failing tests** in `TestSceneSongSelectFooterInterface : SongSelectTestScene` (same interface caching as `TestSceneSongSelectInterface`; `save(name, frames…)` helper as there; the footer is `ScreenTestScene`'s `ScreenStackFooter`):
  - `StableFooterFromInterface`: option off; save `frame(FOOTER, Stable)`; load Song Select; `LegacyFooter` is present and shown, the lazer footer's buttons are hidden.
  - `StableBackWithLazerFooter`: save `frame(FOOTER, Lazer)`, `frame(BACK_BUTTON, Stable)`; exactly one back button is shown (the `LegacyBackButton`), and clicking it exits Song Select.
  - `LazerBackWithStableFooter`: the reverse; the `ScreenBackButton` is shown, the `LegacyFooter` shows no back button, clicking it exits Song Select.
  - `MovedFooterStaysMoved`: save `frame(FOOTER, Lazer)` moved 0, −100 px; reload; the footer's buttons are 100 px above their default place (< 2 px).
  - `FooterResetsOnOtherScreens`: with the moved footer, push a test `OsuScreen` with an Argon footer over Song Select; the footer is at its default place; exit it; the footer is moved again.
  - `FooterResetsWhileAnOverlayHoldsIt`: with the moved footer, open mod select (the Mods footer button); the footer is at its default place while it shows; close it; moved again.
  - `OldInterfaceKeepsTheOptionsFooter`: option on; save an interface with only `frame(LEADERBOARD, Lazer)`; `LegacyFooter` and `LegacyBackButton` are shown at their default places.
- [ ] **Step 2: Run them** — Expected: FAIL (no `FOOTER` / `BACK_BUTTON`, no slots).
- [ ] **Step 3: Implement.** In `ScreenStackFooter`: `FooterSlot` holds the lazer part (the `ScreenFooter` chrome; its outline is the footer's bar without the back button) and the stable part (the legacy footer's container; outline: `LegacyFooter`'s own bounds); `BackButtonSlot` holds `ScreenFooter.BackButton` and the standalone `LegacyBackButton`. The options set both slots' `DefaultVersion`; `updateLegacyFooter` decides "stable footer shown" from `FooterSlot.Version.Value` instead of the options, keeping `allowLegacyFooterSkinning` and `!Footer.HasActiveOverlay`. Song Select's `SlotFor(FOOTER / BACK_BUTTON)` returns them only while it is the screen tracker's leading screen. On leading screen change and when an overlay takes the footer, call `ReleaseSlots()`. The legacy footer's lazy load and skin rebuild keep working: the stable part's content is replaced in the slot (as `SongSelect.replaceStable` does), so a moved footer stays moved after a skin change.
- [ ] **Step 4: Run** the new tests, `Visual.SongSelect` (compare failures with `trx-songselect-base`: none new), `TestSceneButtonSystem`, the footer tests (`FullyQualifiedName~Footer`) — Expected: new tests pass, no new failure.
- [ ] **Step 5: Commit** `feat(song-select): footer and Back button as main components`.

### Task 3: Footer and Back button in the workshop

**Files:**
- Modify: `client/osu.Game/Screens/InterfaceWorkshop/WorkshopSongSelectPreview.cs` (a `ScreenStackFooter` over its private stack, cached, replacing the hidden `ScreenFooter`; its own `BackReceptor`; nothing it does reaches the game)
- Modify: `client/osu.Game/Screens/InterfaceWorkshop/WorkshopSongSelectEditor.cs` (footer frames are listed, selected and moved like the others)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceWorkshop.cs`

**Interfaces:**
- Consumes: Task 2's slots and component IDs; Task 1's `RitsuSongSelectFrames.AddMissing`.
- Produces: nothing new.

- [ ] **Step 1: Write the failing tests:**
  - `FooterIsOnThePreview`: open the workshop; frames exist for `FOOTER` and `BACK_BUTTON`; the preview's footer is drawn inside the preview's area (its screen-space quad within `editor.Preview`'s).
  - `PickingTheStableFooter`: in the library's Components tab, pick "Footer — Stable"; the preview shows a `LegacyFooter`; the game's own footer (`ScreenFooter` of the test scene) is unchanged.
  - `PreviewBackButtonDoesNothing`: click the preview's Back button; the workshop stays the current screen and the preview's Song Select is still current.
- [ ] **Step 2: Run them** — Expected: FAIL.
- [ ] **Step 3: Implement** as listed in Files. The preview's `ScreenStackFooter` gets `BackButtonPressed` that does nothing.
- [ ] **Step 4: Run** `TestSceneInterfaceWorkshop` and the workshop suite — Expected: all pass (502 before this part).
- [ ] **Step 5: Commit** `feat(interface-workshop): footer and Back button on the Song Select preview`.

### Task 4: Style settings

Ruling (the spec asks to confirm the style settings component by component): every main component gets **Opacity** (0 to 1, default 1) and **Tint** (a colour multiplied over the whole component, default white), shown under **Element**. Accent colour, text colour and text size are not in 1b: Song Select's lazer components take their colours from one shared `OverlayColourProvider` and its stable components from skin images and fonts, so each would need its own wiring per component. Nathan confirms or asks for them in a later part.

**Files:**
- Modify: `client/osu.Game/Skinning/Interfaces/RitsuMainComponent.cs` (`[SettingSource("Opacity")] BindableFloat Opacity` 0–1 step 0.05; `[SettingSource("Tint")] BindableColour4 Tint`)
- Modify: `client/osu.Game/Skinning/Interfaces/RitsuMainComponentSlot.cs` (`public void Style(float opacity, Colour4 tint)` applied to every part; reset with the slot)
- Test: `client/osu.Game.Tests/Visual/SongSelect/TestSceneSongSelectInterface.cs`, `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceWorkshop.cs`

**Interfaces:**
- Consumes: the frame driving its slot (`RitsuMainComponent.Update`).
- Produces: `RitsuMainComponent.Opacity`, `RitsuMainComponent.Tint`, `RitsuMainComponentSlot.Style(float, Colour4)`.

- [ ] **Step 1: Write the failing tests:**
  - `StyleIsSavedAndApplied` (Song Select): save a Leaderboard frame with Opacity 0.5 and a red Tint; load Song Select; the leaderboard's shown part has `Alpha == 0.5f` and `Colour` red.
  - `TransparentComponentStillWorks` (Song Select): save `frame(SEARCH, Stable)` with Opacity 0; typing into the stable search box still filters (as in `MixedVersionsWork`).
  - `StyleRowsShowForComponents` (workshop): select the Leaderboard frame; the Element section shows **Opacity** and **Tint**; changing Opacity is one undo step.
- [ ] **Step 2: Run them** — Expected: FAIL.
- [ ] **Step 3: Implement** as listed. A frame with default style leaves the parts untouched, so a 1a file draws exactly as before.
- [ ] **Step 4: Run** both test classes and the workshop suite — Expected: pass.
- [ ] **Step 5: Commit** `feat(interface-workshop): opacity and tint for main components`.
