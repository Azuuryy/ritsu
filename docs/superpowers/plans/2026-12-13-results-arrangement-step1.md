# Arrangeable results screen, step 1: placement — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** In the Interface Workshop's Results category, move, resize, fade and tint the blocks of the results screen, in the version
of the set's Results style, and see that arrangement after a solo play.

**Architecture:** First, osu!lazer's stable results pieces (`osu.Game/Screens/RankingV2/Legacy/`) are copied into Ritsu and the
Legacy style is drawn with them (Task 0, checked in game on its own). Then a set gains a results layout, stored like the Play menu's. A new view, `RitsuArrangedResults`, draws the blocks in a
1366×768 space, each in a `RitsuMainComponentSlot` that the existing `RitsuMainComponent` frames drive. `ResultsScreen` shows it only
when the set has a layout; otherwise nothing changes. The workshop's preview hosts the view itself, not a `ResultsScreen`, so no
request, medal or write can happen.

**Tech Stack:** C# / osu!framework, the existing interface frames, sets and `WorkshopInterfaceEditor`.

**Spec:** [2026-12-13-results-arrangement-design.md](../specs/2026-12-13-results-arrangement-design.md)

## Global Constraints

- No set layout means the results screen is **exactly** what it is after Task 0: today's for Default and Modern V2, lazer's pieces at
  their default stable places for Legacy.
- lazer's files keep their ppy copyright header and their path (`Screens/RankingV2/Legacy/`), so a later update from lazer can be
  compared file by file. Every change made to them is listed in the commit message.
- Never take lazer's skin-saved results layouts, `SoloResultsScreenV2`, the Argon pieces or the online ranking button.
- The arranged view is for `SoloResultsScreen` and `SpectatorResultsScreen` only, with the Default or Legacy style. V2, multiplayer,
  playlists and Simulate are unchanged.
- A missing or broken block falls back to its default place; a results screen never fails to open.
- The preview makes no request and writes nothing. Linked lazer data, skins and the realm are never written.
- C# files are CRLF, new ones with a UTF-8 BOM. No `object.Equals`. No new package.
- Don't commit `ProfilerSettings.cs` or `RitsuFrameProfilerController.cs`. Commit locally, never push. Docs wait for Nathan's review.

## Review Focus

1. A score with no hit events (imported replay) → the graph blocks show an empty graph or nothing, no crash. (Task 2, Task 3)
2. A set file written before this change → loads, unarranged. A layout with an unknown block ID → ignored, others placed. (Task 1, Task 4)
3. The Results style changed after arranging → the old places are not applied to the other version's blocks. (Task 5)
4. Esc and the retry hotkey with the back and buttons blocks at 0% opacity → still work. (Task 4)
5. Saving both the Play menu and the results of a built-in set → one copy holds both. (Task 5)
6. An F rank (failed play watched back) → the grade shows F, not D, as lazer's author lists as an upstream defect. (Task 0)
7. A skin with `Version: 1` and one with `Version: 2.5` → the panel, graph, perfect and grade sit at their two different places. (Task 0)

## Decisions taken by this plan

- The arranged lazer screen is its own view: each block has its own rounded surface, not today's single card. Its default places
  imitate the card but are not pixel-identical. The stable default places are those of lazer's `LegacySkin` results layout.
- A results layout belongs to one style (`StartingPoint`: Lazer for Default, Stable for Legacy). Picking the other style in the
  editor empties the draft's layout (undo brings it back). Step 2 removes this limit.

---

### Task 0: lazer's stable results pieces

**Files:** create, copied from ppy/osu `master` with their header: `Screens/RankingV2/Legacy/{LegacyRankingPanel,LegacyRankingGrade,
LegacyRankingHealthGraph,LegacyRankingPerfectIndicator,LegacyRankingButton}.cs` (the retry and watch replay classes are in
`LegacyRankingButton.cs`); update `LegacyRankingBackgroundOverlay.cs` to lazer's current version. Create
`Screens/Ranking/StableResultsLayout.cs`. Modify `Screens/Ranking/LegacyRankingOverlay.cs`, `Commands/RitsuSimulationScreen.cs`;
delete `Screens/Ranking/LegacyRankingPanel.cs` once nothing uses it. Add whatever lazer API the pieces need and Ritsu lacks
(localised strings, `CanBePlaced` overloads), or adapt the piece, as the commit lists.
Test: create `osu.Game.Tests/Visual/Ranking/TestSceneRitsuStableResultsPieces.cs`.

**Interfaces — produces:**

```csharp
internal static class StableResultsLayout
{
    // Places each piece in the 1366x768 space, as lazer's LegacySkin results layout does; useNewLayout = skin Version > 1.
    public static void Apply(IEnumerable<Drawable> pieces, ISkin skin);
    public static IReadOnlyList<Drawable> CreatePieces(); // panel, health graph, perfect, grade, retry, watch replay, background overlay
}
```

Pieces get the score and the play's callbacks as lazer's do (resolved `IResultsScreenV2` or its Ritsu stand-in, to be decided by
reading lazer's code: the retry and replay buttons must call `ResultsScreen`'s existing retry and replay actions).

- [ ] Tests: `TestPiecesSitAtStablePlaces` (for a `Version: 2.5` and a `Version: 1` skin, each piece's position is lazer's value
  x 1.6), `TestFRankShowsF`, `TestPerfectOnlyOnFullCombo`, `TestRetryButtonUsesRankingRetryElsePauseRetry`, `TestNoHitEventsNoCrash`;
  run, see them fail.
- [ ] Copy and adapt the pieces; write `StableResultsLayout`; make `LegacyRankingOverlay` and the Simulate preview use them, with the
  header strip and its three lines kept from today's overlay. Entrance: pieces animate group after group.
- [ ] Run the new tests and `--filter FullyQualifiedName~Ranking`; commit `feat(results): the stable results drawn with osu!lazer's
  pieces`. Stop: Nathan compares the Legacy style with stable in game before Task 1.

### Task 1: Store a results layout in a set

**Files:** modify `Skinning/GlobalSkinnableContainers.cs`, `Skinning/Interfaces/{RitsuInterfaceScreen,RitsuInterfaceZone,RitsuInterfaceSet,RitsuInterfaceSetStore,RitsuInterfaceLayouts,RitsuInterfaceLayoutSet,RitsuInterfaceFolder}.cs`, `OsuGameBase.cs`, `Overlays/SkinEditor/RitsuInterfaceEditSession.cs`, `Overlays/SkinEditor/SkinEditor.cs`.
Test: create `osu.Game.Tests/Skins/RitsuResultsLayoutStoreTest.cs`.

**Interfaces — produces:** `GlobalSkinnableContainers.Results` (named, placed and described exactly as in lazer, so taking lazer's
code later meets no clash; a skin's own `Results` layout is never read), `RitsuInterfaceZone.Results`, `RitsuInterfaceScreen.Results` (each
appended last); `RitsuInterfaceSet.ResultsLayout` (`RitsuInterfaceVersion?`, omitted from JSON when null);
`RitsuInterfaceLayoutSet.Results` (`RitsuInterfaceLayouts`).

- [ ] Write `TestResultsLayoutRoundTrips` (save through a `RitsuInterfaceStore(sets, RitsuInterfaceScreen.Results)`, reopen the set
  store, assert the same layers and `StartingPoint`), `TestOldSetHasNoResultsLayout`, `TestCopyKeepsBothLayouts`; run, see them fail to build.
- [ ] Implement: `EntryFor`/`SetEntry` become switches over the three screens (`SetEntry(Results)` never changes `PlayMenuStart`);
  `Copy`, `save` and load validation include `ResultsLayout`; `CreateLayout` builds the Results zone as it builds Song Select's; the
  edit session treats Results like Song Select (no skin capture; `StartingPoint` from `Active.Results`; default name "Results").
  The skin editor never offers the Results container as a target.
- [ ] Run the new tests and `--filter FullyQualifiedName~RitsuInterface`; commit `feat(interfaces): a set can hold a results layout`.

### Task 2: The arranged view and its lazer blocks

**Files:** create `Skinning/Interfaces/RitsuResultsBlocks.cs`, `Screens/Ranking/Arranged/RitsuArrangedResults.cs`,
`Screens/Ranking/Arranged/LazerResultsBlocks.cs`; modify `Skinning/Interfaces/RitsuMainComponent.cs` (`DisplayName`),
`Screens/Ranking/Expanded/ExpandedPanelMiddleContent.cs` only to share the score, accuracy and statistics drawables.
Test: create `osu.Game.Tests/Visual/Ranking/TestSceneRitsuArrangedResults.cs`.

**Interfaces — consumes:** Task 1. **Produces:**

```csharp
public static class RitsuResultsBlocks
{
    public const string TITLE = "results.title", SCORE = "results.score", RANK = "results.rank", GRAPH = "results.graph",
                        PERFECT = "results.perfect", MODS = "results.mods",
                        BUTTONS = "results.buttons", BACK = "results.back", OTHER_SCORES = "results.other-scores";
    public static readonly IReadOnlyList<string> All;
    public static IReadOnlyList<RitsuComponentVersion> VersionsOf(string id); // OTHER_SCORES: Lazer only; PERFECT: Stable only
    public static string NameOf(string id); // "Map and player", "Score and judgments", "Rank", "Graph", "Perfect", "Mods", "Buttons", "Back", "Other scores"
}

public partial class RitsuArrangedResults : CompositeDrawable, IRitsuMainComponentHost
{
    public RitsuArrangedResults(RitsuComponentVersion start, Bindable<ScoreInfo> score, IReadOnlyList<ScoreInfo> otherScores);
    public Action? Back { get; init; }
    public Drawable[] Buttons { get; init; }   // the screen's own buttons; empty in a preview
    internal IReadOnlyDictionary<string, RitsuMainComponentSlot> Slots { get; }
    internal SkinnableContainer Zone { get; }  // GlobalSkinnableContainers.Results, in the 1366×768 space
}
```

- [ ] Tests: `TestLazerBlocksHaveASlot` (every ID of `All` but `PERFECT` has a slot with a Lazer part), `TestDefaultPlacesAreOnScreen` (each shown
  block's bounds lie inside the view), `TestGraphHiddenByDefaultInLazer`, `TestScoreChangeUpdatesBlocks` (set `score.Value`, assert
  the total score text and accuracy circle are the new score's), `TestScoreWithoutHitEvents`.
- [ ] Implement. Blocks are rebuilt when `score` changes, through `slot.PartOf(version).SetContent` so a frame's move is kept.
  Entrance animations are off (`withFlair: false`, counters instant). "Other scores" is a row of `ContractedPanelMiddleContent`
  cards; a click sets `score.Value`. Graph is the embedded `StatisticsPanel` content in a scroll container.
- [ ] Run; commit `feat(results): an arranged view of the results, in blocks`.

### Task 3: The stable blocks

**Files:** create `Screens/Ranking/Arranged/StableResultsBlocks.cs`.
Test: extend `TestSceneRitsuArrangedResults`.

**Interfaces — consumes:** Task 0's pieces and `StableResultsLayout`. **Produces:** one block per piece (Score = panel, Rank = grade,
Graph = health graph, Perfect, Buttons = retry + watch replay, Mods = the mod icons), each a container holding the piece at its
`StableResultsLayout` place; Title reuses `LegacyRankingOverlay`'s header strip.

- [ ] Add `TestStableBlocksSitWherePiecesDo` (with no layout, each stable block's piece has the screen rectangle it has in the
  unarranged Legacy screen); see it fail.
- [ ] Implement; the test passes. Nothing is masked, so a moved block is never clipped. The entrance groups play in the arranged view too.
- [ ] Run results tests; commit `feat(results): the stable results in blocks`.

### Task 4: Show the arrangement after a solo play

**Files:** modify `Screens/Ranking/{ResultsScreen,SoloResultsScreen}.cs`.
Test: create `osu.Game.Tests/Visual/Ranking/TestSceneRitsuResultsArrangement.cs`.

**Interfaces — produces:** `protected virtual bool SupportsArrangement => false` (true in `SoloResultsScreen`);
`internal RitsuArrangedResults? Arranged`.

- [ ] Tests: `TestNoLayoutKeepsTheScreen` (`Arranged` null), `TestLayoutShowsBlocksWhereSaved` (a saved frame moves its block by that
  offset), `TestUnknownBlockIsIgnored`, `TestOtherStyleIgnoresLayout`, `TestV2AndPlaylistIgnoreLayout`, `TestEscapeLeavesWithBackHidden`,
  `TestRetryHotkeyWithButtonsHidden`.
- [ ] Implement: arranged when `SupportsArrangement`, the style is not V2, and the set's `ResultsLayout` has layers and a
  `StartingPoint` matching the style. It replaces the score panels, statistics panel, legacy overlay and bottom bar; fetched scores
  go to "Other scores"; `OnBackButton` exits directly; hotkeys stay. In stable, the online page stays below, reached by scrolling.
- [ ] Run; commit `feat(results): solo results follow the set's layout`.

### Task 5: Arrange the blocks in the workshop

**Files:** create `Screens/InterfaceWorkshop/WorkshopResultsLayoutEditor.cs`; modify `WorkshopResultsEditor.cs` (keeps the style draft,
loses the card preview and its drag-reorder), `InterfaceWorkshopScreen.cs`.
Test: extend the Results tests of `osu.Game.Tests/Visual/Navigation/` that use `WorkshopResultsEditor` (rewrite the reorder ones).

**Interfaces — consumes:** Tasks 1–3. **Produces:** `WorkshopResultsLayoutEditor : WorkshopInterfaceEditor` — `Layouts` is
`interfaces.Results`, preview is a `RitsuArrangedResults` with an example score (hit events included) and two other example scores;
`SetStartingPoint` empties the layers and records the starting point; `CreateLibrary` lists the blocks in the starting version.

- [ ] Tests: `TestSelectingABlockAndMovingItSaves`, `TestResetEmptiesTheLayout`, `TestStyleChangeEmptiesTheDraftLayout`,
  `TestSavingBothScreensOfABuiltInSetMakesOneCopy`, `TestModernV2ShowsNothingToArrange`, `TestLeavingAsksAboutUnsavedResults`,
  `TestOpeningAndSavingNothingWritesNothing`.
- [ ] Implement. The screen holds both editors; save, discard, the leave prompt and "unsaved" cover both; reset, undo, library,
  compare and full preview act on the shown one. A frame is added for a block the first time it is selected, as the Play menu does
  with `AddMissing`; saving a draft whose frames are all at their defaults stores no layout.
- [ ] Run the workshop and results tests, then one broad run compared with the known failures; commit
  `feat(workshop): arrange the results screen`.

Then stop: Nathan checks in game before step 2 and before any doc.
