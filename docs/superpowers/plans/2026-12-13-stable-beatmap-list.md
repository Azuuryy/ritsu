# Stable Beatmap List Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A stable version of the Play menu's **Beatmap list**, drawn by the skin, with two movements (lazer's and stable's) to compare.

**Architecture:** One `BeatmapCarousel` keeps filtering, selection and keyboard. A panel style picks which pooled panels it draws; a movement object gives the curve, damping and scroll decay. Song Select moves the single list between a lazer holder and a stable holder (1366×768) when the slot's version changes, so nothing is rebuilt or lost.

**Tech Stack:** C#, osu!framework, NUnit visual tests in `osu.Game.Tests`.

**Spec:** `docs/superpowers/specs/2026-12-13-stable-beatmap-list-design.md`

## Global Constraints

- A lazer set looks and behaves exactly as before.
- Never write to skins, the realm or linked osu!lazer data. Test mode writes nothing.
- Auth, score submission and telemetry stay disabled.
- CRLF C# files (new ones with a BOM), no `object.Equals`, no new packages, framework changes only via `patches/framework-offline.patch` (none expected).
- Do not touch `ProfilerSettings.cs` or `RitsuFrameProfilerController.cs` (modified in the tree by someone else). Another session is editing test infrastructure: commit only each task's files.
- Panels stay pooled; pictures load off the update thread.
- UI follows `skills/ritsu-ui`. CHANGELOG, GUIDE and ROADMAP wait for Nathan's in-game review.
- The spec says option 2 is "a list derived from the current one that replaces only its movement": it is built as a movement object inside the one list (same result, no selection to carry across).

Commands (`$S` is the scratchpad):

```powershell
dotnet build client/osu.Game.Tests --artifacts-path $S/build-claude
dotnet test client/osu.Game.Tests --no-build --artifacts-path $S/build-claude --filter "FullyQualifiedName~<name>"
```

## Review Focus

1. Switching version or set while a set is open deep in a large library: the selection stays selected and on screen (Task 4).
2. A skin with no `menu-button-background`, `star` or rank images, or an Argon skin: the classic images show, never blank panels (Task 2).
3. A search with no result on the stable list: the message shows and clearing the search still works (Task 4).
4. Right-click on a stable panel: the same menu as lazer in the game, none in the workshop (Tasks 2, 4).
5. Changing the movement setting while scrolling: no jump of selection, scroll still works (Task 5).

---

### Task 1: Panel menus shared by both panel styles

**Files:**
- Create: `client/osu.Game/Screens/Select/RitsuPanelMenus.cs`
- Modify: `PanelBeatmapSet.cs`, `PanelBeatmap.cs`, `PanelBeatmapStandalone.cs` (their `ContextMenuItems`)
- Test: `client/osu.Game.Tests/Visual/SongSelect/TestScenePanelMenus.cs`

**Interfaces:**
- Produces: `internal partial class RitsuPanelMenus : Component` resolving what the three getters resolve today, with `MenuItem[] ForSet(GroupedBeatmapSet set, bool expanded, Action expand)`, `MenuItem[] ForBeatmap(BeatmapInfo beatmap)`, `MenuItem[] ForStandalone(BeatmapInfo beatmap)`. Each panel holds one as a child.

- [ ] **Step 1:** Write `TestScenePanelMenus`: for a set panel (collapsed and expanded), a beatmap panel and a standalone panel, record the item texts of `ContextMenuItems`; assert the collapsed set's first item is `Expand`, and that each list contains the collections entry it has today. Run it: passes on today's code (a pinning test).
- [ ] **Step 2:** Move the three getter bodies into `RitsuPanelMenus`, unchanged; the getters return its result.
- [ ] **Step 3:** Run `TestScenePanelMenus|TestScenePanelSet|TestScenePanelBeatmap`: no new failure compared with a run before Step 2.
- [ ] **Step 4:** Commit: `refactor(song-select): the panels' menus are built in one place`.

### Task 2: Stable panels

**Files:**
- Create in `client/osu.Game/Screens/Select/Stable/`: `StableCarouselSkin.cs`, `StableCarouselPanel.cs`, `StablePanelSet.cs`, `StablePanelBeatmap.cs`, `StablePanelStandalone.cs`, `StablePanelGroup.cs`, `StablePanelRank.cs`
- Modify: `PanelLocalRankDisplay.cs` (add `protected virtual void ShowRank(ScoreRank? rank)`, today's two lines)
- Test: `client/osu.Game.Tests/Visual/SongSelect/TestSceneStablePanels.cs`

**Interfaces:**
- Consumes: `RitsuPanelMenus`.
- Produces:
  - `StableCarouselSkin`: `Texture? Texture(ISkinSource skin, SkinManager skins, string name)` = `skin.GetTexture(name) ?? skins.DefaultClassicSkin.GetTexture(name)`; `Color4 ActiveText` / `InactiveText` from `SkinCustomColourLookup("SongSelectActiveText" / "SongSelectInactiveText")`, defaults black / white.
  - `abstract partial class StableCarouselPanel : PoolableDrawable, ICarouselPanel, IHasContextMenu`, with `public const float HEIGHT = 90, WIDTH = 690, PITCH = 66;`, `protected abstract Color4 BackgroundColour { get; }`, `protected abstract bool Highlighted { get; }`; `Activated()` flashes; click calls `BeatmapCarousel.Activate(Item)`; its x inside its own bounds is `-80` selected, `-40` open set, `-25` hovered or keyboard selected, `0` otherwise, over `MoveDuration` (400 ms, `OutQuint`).
  - Background tints: set never played `(235,73,153)`, set played (`any BeatmapInfo.LastPlayed != null`) `(240,144,0)`, difficulty of the open set `(0,150,236)`, selected white, group `(0,66,120)`.

Content: set = thumbnail (112 px wide, left), title, `artist // mapper`; difficulty = thumbnail, mode icon (`mode-<ruleset>-small`, else the ruleset's icon), title, `artist // mapper`, difficulty name in bold, up to 10 `star` images (the last scaled by the fraction, star rating from `BeatmapDifficultyCache` as `PanelBeatmap` does), rank `ranking-<Rank>-small` when there is a score; standalone = the difficulty content; group = title and count. Selected panels use `ActiveText`, others `InactiveText`. The thumbnail is a `DelayedLoadUnloadWrapper` around the beatmap's background.

- [ ] **Step 1:** Write `TestSceneStablePanels` (Legacy test skin, then Argon): `PanelsShowTheirBeatmap` (title, artist, mapper, difficulty name texts), `TintFollowsState` (the four tints above), `SelectedUsesActiveTextColour`, `SkinWithoutImagesUsesClassic` (background sprite texture not null with Argon), `StarRowMatchesRating` (5.5 stars gives 6 sprites, the last at half scale), `ClickActivates`, `RightClickOffersTheSameMenuAsLazer`. Run: fails to build (no classes).
- [ ] **Step 2:** Implement the files above.
- [ ] **Step 3:** Run `TestSceneStablePanels`: all pass.
- [ ] **Step 4:** Commit: `feat(song-select): stable beatmap panels`.

### Task 3: The list draws either style

**Files:**
- Modify: `client/osu.Game/Screens/Select/BeatmapCarousel.cs`, `client/osu.Game/Graphics/Carousel/Carousel.cs`
- Test: `client/osu.Game.Tests/Visual/SongSelect/TestSceneBeatmapCarouselStablePanels.cs` (on `BeatmapCarouselTestScene`)

**Interfaces:**
- Consumes: the four stable panel types.
- Produces:
  - `internal enum RitsuListStyle { Lazer, Stable }`; `internal RitsuListStyle PanelStyle { get; set; }` on `BeatmapCarousel` (changing it calls `FilterAsync(clearExistingPanels: true)` and `ScrollToSelection()`).
  - `protected virtual float GetPanelDepth(CarouselItem item, double selectedY)` on `Carousel` (today's expression); stable style returns `-(float)item.CarouselYPosition` so lower panels are drawn over upper ones.
  - Stable style: `GetSpacingBetweenPanels` returns `StableCarouselPanel.PITCH - top.DrawHeight`; `GetDrawableForDisplay` uses four new pools (100 each).

- [ ] **Step 1:** Tests: `StableStyleDrawsStablePanels` (no `Panel` in the list, each displayed item a `StableCarouselPanel`), `StylesKeepSelection` (select a difficulty, switch to stable and back: `CurrentBeatmap` unchanged and its panel on screen), `StablePanelsArePitched` (consecutive `CarouselYPosition` differ by 66), `KeyboardMovesAndActivates` (down arrow then enter requests that beatmap), `GroupsOpenAndClose`, `LazerUnchanged` (with the default style, consecutive positions as before). Run: fails to build.
- [ ] **Step 2:** Implement. Keep `updateVisibleBeatmaps` for lazer set panels only.
- [ ] **Step 3:** Run `TestSceneBeatmapCarousel`: the new tests pass and the other carousel tests fail no more than before the change (run them first and keep the list).
- [ ] **Step 4:** Commit: `feat(song-select): the beatmap list can draw stable panels`.

### Task 4: The stable version of the component

**Files:**
- Modify: `client/osu.Game/Screens/Select/SongSelect.cs`, `client/osu.Game/Skinning/Interfaces/RitsuSongSelectComponents.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceWorkshopStableList.cs`; update the expectations of the existing Workshop tests that assume a lazer-only list (15 pictures become 16).

**Interfaces:**
- Consumes: `BeatmapCarousel.PanelStyle`.
- Produces: `VersionsOf(BEATMAP_LIST)` returns both versions. In `SongSelect`: `listContent` (the carousel and `noResultsPlaceholder`), a permanent lazer holder (today's padding) and a permanent stable holder in a new `DrawSizePreservingFillContainer` 1366×768, added before `legacyTopContainer`, inside an `OsuContextMenuContainer`, position `(1366 - 640, 0)`, size `(640, 768)`. On `slots[BEATMAP_LIST].Version` change: move `listContent` to the other holder (`Remove(listContent, false)` then `Add`), set `PanelStyle`, and `BleedTop`/`BleedBottom` (stable: 0, 0).

- [ ] **Step 1:** Tests in the workshop preview: `StableStartingPointShowsStableList`, `VersionSwitchKeepsSelection` (100 sets, select one in the middle, switch twice), `NoResultsShowsOnStableList` (search nonsense: placeholder visible; clear: panels back), `NoMenuInTheWorkshop` (right-click a stable panel while testing: no menu item drawn), `LazerSetKeepsLazerList`, `BuiltInStableShowsStableList`, `LibraryHasBothListPictures`. Run: fail.
- [ ] **Step 2:** Implement.
- [ ] **Step 3:** Run `SkinWorkshop|RitsuLibraryPictures`: all pass. Run `SongSelect.TestSceneSongSelect`: no failure that was not there before.
- [ ] **Step 4:** Commit: `feat(interface-workshop): the beatmap list has its stable version`.

### Task 5: The two movements and the temporary setting

**Files:**
- Create: `client/osu.Game/Screens/Select/Stable/RitsuListMovement.cs`, `client/osu.Game/Overlays/Settings/Sections/DebugSettings/RitsuStableListSettings.cs`
- Modify: `OsuConfigManager.cs` (`OsuSetting.RitsuStableListMovement`, default `Lazer`), `DebugSection.cs`, `BeatmapCarousel.cs`, `Carousel.cs` (`protected virtual double PanelMoveHalfTime => 50`)
- Test: add to `TestSceneBeatmapCarouselStablePanels.cs`

**Interfaces:**
- Produces: `public enum RitsuStableListMovement { Lazer, Stable }`; `RitsuListMovement` with `For(RitsuStableListMovement)`, giving `float? PanelX(float panelCentreY, float halfHeight)` (null = lazer's circle), `double MoveHalfTime`, `double ScrollDecay`, `double DragDecay`, `double PanelEaseDuration`.

| | Lazer | Stable (starting figures, to adjust on review) |
|---|---|---|
| PanelX | null | `abs(panelCentreY - halfHeight) / halfHeight * 90` |
| MoveHalfTime | 50 | 90 |
| ScrollDecay / DragDecay | the framework's defaults | 0.006 / 0.002 |
| PanelEaseDuration | 400 | 600 |

The stable movement applies only with the stable style. Right-drag absolute scrolling already exists and is left as is. New panels already slide out from the panel above them.

- [ ] **Step 1:** Tests: `StableMovementCurvesFromTheMiddle` (a middle panel's x is 0 within 1, one at the edge is larger), `MovementSettingAppliesLive` (switch while scrolled: same selection, x of a fixed panel changes, the wheel still scrolls), `LazerListIgnoresTheMovement`. Run: fails.
- [ ] **Step 2:** Implement; the setting row is a dropdown captioned **Stable list movement**, hint "Temporary: how the stable beatmap list moves, to compare the two."
- [ ] **Step 3:** Run `TestSceneBeatmapCarouselStablePanels` and `SkinWorkshop|RitsuLibraryPictures`: all pass.
- [ ] **Step 4:** Commit: `feat(song-select): two movements for the stable list, chosen in Debug settings`.
