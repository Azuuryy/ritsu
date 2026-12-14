# Skin Workshop colours, part 1: colour model, picker, dynamic colours, Simulate — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.
>
> **Ritsu:** Nathan chose native inline execution, no subagents, and a stop after each task for his review.

**Goal:** Every workshop colour can be Fixed, Gradient or Dynamic; dynamic colours follow the map's progression, accuracy or misses in gameplay; the workshop edits all three kinds and previews dynamic colours with a Simulate slider.

**Architecture:** A `RitsuColour` value (kind, stops, gradient type and angle, source and limit) replaces the hex strings of `SkinRetouches`, with a JSON converter that still reads and writes a fixed colour as a hex string. The resolver keeps answering today's `Color4` lookups with the first stop, and answers a new `RitsuColourLookup` with the whole value. `Player` caches an `IRitsuColourSources` (progression, accuracy, misses, simulated value); each element with a dynamic colour keeps a `RitsuColourTracker` and sets its colour in `Update` when the 8-bit colour changes. Gradients are stored and edited in this part but drawn from part 2 on; until then an element draws their first stop.

**Tech stack:** C# / osu!framework, Newtonsoft.Json (already used by `SkinRetouchStore`), NUnit.

**Spec:** [docs/superpowers/specs/2026-12-05-skin-workshop-colours-design.md](../specs/2026-12-05-skin-workshop-colours-design.md) (part 1 of the "Delivery in five parts").

## Global Constraints

- Branch `feat/skin-workshop-retouches`. Commit each task locally; push nothing.
- `client/` is edited directly. Changes to shared osu! drawables carry a `Ritsu:` comment, as the existing retouch code does.
- C# files are CRLF. Keep each file's existing line endings.
- A retouch file written before this step must keep loading and showing the same colours.
- No visible cost in gameplay: dynamic colours update once per frame per element, never by rebuilding drawables or textures. An element without a dynamic colour gets no tracker and no per-frame work.
- Never write to skin files, the skin database or a linked lazer folder.
- Two to eight stops, spread evenly. Angles in degrees, 0 = left to right, 90 = top to bottom.
- Accuracy limit `Until` defaults to 0.9; misses limit defaults to 10.
- Outside gameplay, a dynamic colour shows its first shade.
- HUD colours (`HealthBarColour`, `ScoreFontColour`, `ComboFontColour`) stay hex strings and out of this part.
- UI follows the Ritsu UI skill ([skills/ritsu-ui/SKILL.md](../../../skills/ritsu-ui/SKILL.md)): list-panel colours, Pink1 as the only accent. The picker layout is shown to Nathan before it is final.
- Docs describe only verified behaviour; the changelog follows the changelog-versioning skill.
- Commit messages end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Test commands run from `client/`, with `--artifacts-path $SCRATCH/build-main`, where `$SCRATCH` is the session scratchpad. `WORKSHOP` stands for the filter
  `(FullyQualifiedName~SkinWorkshop|FullyQualifiedName~Workshop|FullyQualifiedName~Library|FullyQualifiedName~SkinRetouch|FullyQualifiedName~SkinComponentReader|FullyQualifiedName~SkinElement|FullyQualifiedName~RitsuColour)&FullyQualifiedName!~LiveBeatmapSwitchReplacesPlayback`
  (181 tests pass before this plan).

## Review Focus

1. **An old `retouches.json` with a bad hex among its combo colours.** It loads; the bad entry is dropped and the others keep their order. Test: Task 1 `OldFileKeepsItsColours`.
2. **Sources at their edges.** Accuracy at 100 % before any hit gives the first shade; misses beyond `Until` and accuracy below it hold the last shade. Test: Task 1 `SourcesHoldAtTheirLimits`.
3. **A map whose first object starts where the last one ends** (one circle). Progression must not divide by zero: 0 before the object, 1 from it on. Test: Task 2 `ProgressionOfASingleObjectMap`.
4. **A colour switched from Dynamic back to Fixed while the preview runs.** The element stops changing and shows the fixed colour. Test: Task 3 `FixedAfterDynamicStopsChanging`.
5. **Simulate held while the edited skin or category changes.** The rebuilt preview keeps following the slider. Test: Task 6 `SimulateSurvivesASkinRebuild`.

---

### Task 1: The colour model

**Files:**
- Create: `client/osu.Game/Skinning/Retouches/RitsuColour.cs` (the value, its enums, evaluation)
- Create: `client/osu.Game/Skinning/Retouches/RitsuColourJsonConverter.cs`
- Modify: `client/osu.Game/Skinning/Retouches/SkinRetouches.cs` (colour property types, `Clone`, `Clamp`)
- Modify: `client/osu.Game/Skinning/Retouches/SkinRetouchResolver.cs` (`answerColour` and combo colours read the first stop)
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopSettingsPanel.cs`, `WorkshopSettingRow.cs` (compile against the new type: fixed colours only, as today)
- Test: `client/osu.Game.Tests/NonVisual/RitsuColourTest.cs` (new), `client/osu.Game.Tests/NonVisual/SkinRetouchStoreTest.cs`

**Interfaces:**
- Produces:
  - `enum RitsuColourKind { Fixed, Gradient, Dynamic }`, `enum RitsuGradientType { Linear, Radial, AlongObject }`, `enum RitsuColourSource { Progression, Accuracy, Misses }`.
  - `sealed class RitsuColour` (immutable, `[JsonConverter(typeof(RitsuColourJsonConverter))]`):
    - properties `Kind`, `IReadOnlyList<Color4> Stops`, `Type`, `float Angle`, `Source`, `double Until`; `Color4 Rest => Stops[0]`;
    - constants `MIN_STOPS = 2`, `MAX_STOPS = 8`, `DEFAULT_ACCURACY_UNTIL = 0.9`, `DEFAULT_MISSES_UNTIL = 10`, ranges `ACCURACY_UNTIL = (0.5, 0.99)`, `MISSES_UNTIL = (1, 100)`;
    - factories `Fixed(Color4)`, `Gradient(RitsuGradientType, float angle, IReadOnlyList<Color4>)`, `Dynamic(RitsuColourSource, double until, IReadOnlyList<Color4>)`;
    - `static bool TryParseHex(string?, out RitsuColour?)`, and `implicit operator RitsuColour(string hex)` for fixtures and call sites (throws `FormatException` on a bad hex);
    - `Color4 At(double fraction)`: interpolates the evenly spread stops, fraction clamped to 0..1;
    - `double Fraction(IRitsuColourSources? sources)` and `Color4 Current(IRitsuColourSources? sources)` (see Task 2 for the interface; declare the interface in this task's file so it compiles);
    - value equality: same kind, type, angle, source, until, and stops compared by `ToHex()`.
  - `SkinRetouches`: `SliderTrack`, `SliderBorder`, `SliderBall`, `SpinnerBackground`, `CursorTint`, `CursorPressedColour`, `CursorTrailColour`, `ApproachCircleColour` become `RitsuColour?`; `ComboColours` becomes `List<RitsuColour>?`. The three HUD colours stay `string?`.

- [ ] **Step 1: Write the failing tests** in `RitsuColourTest`:
  - `HexStringReadsAsFixed`: `{"CursorTint":"#FF0000"}` → `Kind == Fixed`, `Rest.ToHex() == "#FF0000"`.
  - `ObjectsReadForEachKind`: the six JSON examples of the spec's "Colour model" read back with their kind, type, angle 90, source, until 0.9 / 10, and stop count.
  - `FixedWritesAsHex`: serialising `RitsuColour.Fixed(Color4.Red)` gives the JSON string `"#FF0000"`; a gradient writes an object with `"Kind":"Gradient"`.
  - `InvalidValuesAreDropped`: unknown kind, one stop, nine stops, a bad hex in the stops → the property is null after `JsonConvert.DeserializeObject<SkinRetouches>` + `Clamp()`.
  - `StopsAreSpreadEvenly`: stops red, green, blue: `At(0) == red`, `At(0.5) == green`, `At(0.25)` is halfway red→green, `At(2) == blue`.
  - `SourcesHoldAtTheirLimits` (Review Focus 2): Accuracy until 0.9: accuracy 1 → fraction 0, 0.95 → 0.5, 0.8 → 1. Misses until 10: 0 → 0, 5 → 0.5, 25 → 1. Null sources → 0. `Simulated = 0.3` overrides every source → 0.3.
  - `CurrentIsFirstStopUnlessDynamic`: a gradient's and a fixed colour's `Current(anySources)` is `Rest`.
  - `ClampKeepsLimitsInRange`: accuracy until 0.2 → 0.5; misses until 500 → 100; angle 450 → 90.

  In `SkinRetouchStoreTest`:
  - `OldFileKeepsItsColours` (Review Focus 1): a step 1 file with hex strings for every colour and `"ComboColours": ["#FF0000", "nope", "#0000FF"]` loads through `SkinRetouchStore`; each colour is Fixed with the same hex; combo colours are red then blue.

- [ ] **Step 2: Run them to see them fail**

  Run: `dotnet test osu.Game.Tests --artifacts-path $SCRATCH/build-main --filter "FullyQualifiedName~RitsuColourTest|FullyQualifiedName~SkinRetouchStoreTest"`
  Expected: build error, `RitsuColour` not defined.

- [ ] **Step 3: Implement `RitsuColour`, the converter and the property changes**

  The converter reads a string as a fixed colour, an object by its `Kind`, and returns null for anything it cannot read (never throws). It writes Fixed as the hex string, other kinds as an object holding only the fields of their kind (`Type` and `Angle` for Linear, `Type` for Radial and AlongObject, `Source` and `Until` for Dynamic, `Until` omitted for Progression). `SkinRetouches.Clamp` removes null entries from `ComboColours` (null if none remain), clamps `Until` to its source's range and normalises `Angle` to 0..360. `Clone` copies the combo list (the values are immutable). `IsEmpty` keeps treating null as unset.

  Callers keep today's behaviour: the resolver's `answerColour` takes a `RitsuColour?` and answers `Rest`; combo colours answer each entry's `Rest`. The workshop's `colour(...)` factory and `WorkshopComboColoursRow` read `Rest` and write `RitsuColour.Fixed(...)`, so the panel still edits fixed colours until Task 4. Fix test call sites that no longer compile (the implicit string conversion covers most fixtures; assertions on a colour compare `?.Rest.ToHex()`).

- [ ] **Step 4: Run the tests and the workshop suite**

  Run: the Step 2 command, then `dotnet test osu.Game.Tests --artifacts-path $SCRATCH/build-main --filter "WORKSHOP"`
  Expected: all pass; the workshop suite count is 181 plus this task's new tests.

- [ ] **Step 5: Commit**

  `git add` the files above; `git commit -m "feat(skin-workshop): colour model with fixed, gradient and dynamic kinds"`

---

### Task 2: Colour lookup, gameplay sources and tracker

**Files:**
- Create: `client/osu.Game/Skinning/Retouches/RitsuColourLookup.cs` (lookup, element enum, offered gradient types, `ISkin` extension)
- Create: `client/osu.Game/Skinning/Retouches/RitsuColourSources.cs` (`IRitsuColourSources` moves here, `GameplayColourSources`, `RitsuColourSimulation`)
- Create: `client/osu.Game/Skinning/Retouches/RitsuColourTracker.cs`
- Modify: `client/osu.Game/Skinning/Retouches/SkinRetouchResolver.cs` (answer `RitsuColourLookup`)
- Modify: `client/osu.Game/Screens/Play/Player.cs` (cache the sources)
- Test: `client/osu.Game.Tests/NonVisual/RitsuColourSourcesTest.cs` (new), `client/osu.Game.Tests/Skins/TestSceneSkinRetouchResolver.cs`

**Interfaces:**
- Consumes: `RitsuColour`, `SkinRetouches` colour properties (Task 1).
- Produces:
  - `enum RitsuColourElement { Combo, ApproachCircle, CursorTint, CursorPressed, CursorTrail, SliderTrack, SliderBorder, SliderBall, SpinnerBackground }`.
  - `readonly record struct RitsuColourLookup(RitsuColourElement Element, int ComboIndex = 0)`.
  - `static IReadOnlyList<RitsuGradientType> RitsuColourElements.GradientTypes(RitsuColourElement)`: Linear + Radial for Combo, ApproachCircle, CursorTint, CursorPressed, SliderBall, SpinnerBackground; AlongObject only for CursorTrail; Linear + Radial + AlongObject for SliderTrack and SliderBorder (spec table; Radial is "across the thickness" there).
  - `static RitsuColour? GetRitsuColour(this ISkin skin, RitsuColourElement element, int comboIndex = 0)`.
  - `interface IRitsuColourSources { double Progression { get; } double Accuracy { get; } int Misses { get; } double Simulated { get; } }` (progression 0..1; simulated 0 means "not simulating").
  - `class GameplayColourSources : IRitsuColourSources`, constructor `(Func<double> currentTime, double firstStart, double lastEnd, ScoreProcessor scoreProcessor, RitsuColourSimulation? simulation)`. Misses count `HitResult.Miss` from `ScoreProcessor.Statistics`.
  - `class RitsuColourSimulation { public readonly BindableDouble Value = new BindableDouble { MinValue = 0, MaxValue = 1, Precision = 0.01 }; }`
  - `sealed class RitsuColourTracker`, constructor `(RitsuColour colour, IRitsuColourSources? sources)`, `bool TryAdvance(out Color4 colour)`: true on the first call and whenever the colour's 8-bit RGBA differs from the last one returned.
  - `Player` caches `IRitsuColourSources` (a `GameplayColourSources` over `GameplayClockContainer.CurrentTime`, the playable beatmap's first `StartTime` and last `GetEndTime()`, `ScoreProcessor`, and the optionally resolved `RitsuColourSimulation`).

- [ ] **Step 1: Write the failing tests**

  `RitsuColourSourcesTest`:
  - `ProgressionFollowsTheClock`: first start 1000, last end 3000: time 0 → 0, 2000 → 0.5, 5000 → 1.
  - `ProgressionOfASingleObjectMap` (Review Focus 3): first start = last end = 1000: time 999 → 0, 1000 → 1, no NaN.
  - `MissesCountOnlyMisses`: a score processor fed one Great, two Miss, one LargeTickMiss → `Misses == 2`.
  - `SimulationIsReadLive`: `simulation.Value.Value = 0.4` → `Simulated == 0.4`; no simulation → 0.
  - `TrackerReportsOnlyChanges`: dynamic red→blue over progression; `TryAdvance` true at 0, false again at 0, false at a progression whose 8-bit colour is unchanged, true at 0.5.

  `TestSceneSkinRetouchResolver`:
  - `RitsuLookupGivesTheWholeColour`: a draft with a dynamic `CursorTint` → `GetRitsuColour(CursorTint)` equals it; the `Color4` lookup `RitsuSkinSetting.CursorTint` gives its first stop.
  - `ComboLookupWrapsLikeTheColourList`: three combo colours; `GetRitsuColour(Combo, 4)` is the second.
  - `SkinWithoutRetouchesHasNoRitsuColour`: the provider chain over a plain legacy skin and over Argon answers null for every element, without throwing.

- [ ] **Step 2: Run them to see them fail**

  Run: `dotnet test osu.Game.Tests --artifacts-path $SCRATCH/build-main --filter "FullyQualifiedName~RitsuColourSourcesTest|FullyQualifiedName~TestSceneSkinRetouchResolver"`
  Expected: build error, `RitsuColourLookup` not defined.

- [ ] **Step 3: Implement the lookup, sources, tracker and the `Player` cache**

  The resolver answers `RitsuColourLookup` from the matching `SkinRetouches` property (combo index wrapped as the `SkinComboColourLookup` case does), through the existing `answer` helper. In `Player.load`, cache the sources right after `GameplayClockContainer` is created; resolve `RitsuColourSimulation` with `[Resolved(CanBeNull = true)]`. Replays and spectating need nothing more: they are players with their own score processor.

- [ ] **Step 4: Run the tests and the workshop suite**

  Run: the Step 2 command, then the `WORKSHOP` suite.
  Expected: all pass.

- [ ] **Step 5: Commit**

  `git commit -m "feat(skin-workshop): colour lookup, gameplay colour sources and tracker"`

---

### Task 3: Dynamic colours on every element

**Files:**
- Modify: `client/osu.Game/Rulesets/Objects/Types/IHasComboInformation.cs` (default `GetRitsuComboColour`)
- Modify: `client/osu.Game.Rulesets.Catch/Objects/PalpableCatchHitObject.cs`, `Banana.cs` (explicit `GetRitsuComboColour`, matching their `GetComboColour`)
- Modify: `client/osu.Game/Rulesets/Objects/Drawables/DrawableHitObject.cs` (combo tracker)
- Modify: `client/osu.Game.Rulesets.Osu/Skinning/Legacy/LegacyApproachCircle.cs`, `.../Default/DefaultApproachCircle.cs`
- Modify: `client/osu.Game.Rulesets.Osu/UI/Cursor/SkinnableCursor.cs`, `.../Legacy/LegacyCursor.cs`, `.../Argon/ArgonCursor.cs`
- Modify: `client/osu.Game.Rulesets.Osu/UI/Cursor/CursorTrail.cs`
- Modify: `client/osu.Game.Rulesets.Osu/Skinning/Default/PlaySliderBody.cs`, `.../Legacy/LegacySliderBody.cs`, `.../Legacy/LegacySliderBall.cs`, `.../Legacy/LegacyOldStyleSpinner.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopPreview.cs`

**Interfaces:**
- Consumes: `GetRitsuColour`, `RitsuColourTracker`, `IRitsuColourSources`, `RitsuColourSimulation` (Task 2).
- Produces:
  - `RitsuColour? IHasComboInformation.GetRitsuComboColour(ISkin skin)`, default `skin.GetRitsuColour(RitsuColourElement.Combo, ComboIndex)`; catch's palpable objects use `IndexInBeatmap + 1`, bananas return null.
  - `SkinnableCursor.TintSource` and `PressedSource` (`RitsuColour?`), replacing what `LegacyCursor` and `ArgonCursor` set; `TintColour`/`PressedColour` stay and are refreshed from them.
  - `PlaySliderBody`: `protected virtual RitsuColour? GetTrackRetouch(ISkinSource skin)` and `GetBorderRetouch(ISkinSource skin)`, null by default, overridden by `LegacySliderBody`.

- [ ] **Step 1: Write the failing tests** in `TestSceneWorkshopPreview`. Each sets a draft with a dynamic colour red → blue over Progression, caches a `RitsuColourSimulation` above the preview and sets it to 0.5, then asserts the element's drawn colour is the halfway shade (within 1/255):
  - `DynamicComboColourReachesTheCircle`: the hit circle's `AccentColour`.
  - `DynamicApproachCircle`: the approach circle's `Colour`.
  - `DynamicCursorTintAndPressedColour`: the cursor's colour at rest; then, pressed, the pressed colour's halfway shade.
  - `DynamicTrailColour`: the trail's `Colour`.
  - `DynamicSliderColours` (Legacy skin): track, border and ball.
  - `DynamicSpinnerBackground` (Legacy skin with an old-style spinner): the background's `Colour`.
  - `FixedAfterDynamicStopsChanging` (Review Focus 4): switch the draft's tint to `Fixed(green)`, then move the simulation: the cursor stays green.
  - `NoSourcesShowTheFirstShade`: without a `RitsuColourSimulation` and at preview time 0, the circle shows red.

- [ ] **Step 2: Run them to see them fail**

  Run: `dotnet test osu.Game.Tests --artifacts-path $SCRATCH/build-main --filter "FullyQualifiedName~TestSceneWorkshopPreview"`
  Expected: the new tests fail on the colour assertions (the elements show the first stop).

- [ ] **Step 3: Implement the trackers**

  Each element resolves `IRitsuColourSources` with `[Resolved(CanBeNull = true)]`, creates a tracker only when its colour's kind is Dynamic (when the skin is applied, so a skin change replaces or drops it), and in `Update` applies the colour when `TryAdvance` reports a change:
  - `DrawableHitObject`: through the same brightness normalisation as `UpdateComboColour` (extract it), into `AccentColour`; pieces that follow `AccentColour` (circles, overlays, slider heads and tails, reverse arrows, approach circles without a retouch) follow for free.
  - `SkinnableCursor`: refreshes `TintColour`/`PressedColour`; when no colour transform is running, sets the colour of the current state directly; fades keep their durations.
  - `PlaySliderBody`: track keeps `LegacySliderBody`'s `Opacity(0.7f)`; the slider path rebuilds its small colour ramp when its colour changes, which the 8-bit gate limits to actual changes (ruling for Nathan: this is the path's own colour texture, not a drawable rebuild).

- [ ] **Step 4: Run the tests, the workshop suite and the osu cursor tests**

  Run: the Step 2 command; the `WORKSHOP` suite; `dotnet test osu.Game.Rulesets.Osu.Tests --artifacts-path $SCRATCH/build-main --filter "FullyQualifiedName~Cursor"`
  Expected: all pass (38/38 cursor tests).

- [ ] **Step 5: Commit**

  `git commit -m "feat(skin-workshop): dynamic colours on circles, approach circles, cursor, trail, sliders and spinners"`

---

### Task 4: The colour picker with three kinds

**Files:**
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopColourPicker.cs` (kind switch, gradient and dynamic editors, stop list)
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopSettingRow.cs` (`WorkshopColourControl` hosts the picker; a `WorkshopColourRow` for `RitsuColour` values, since `WorkshopValueRow<T>` takes structs)
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopSettingsPanel.cs` (`colour(...)` gets a `RitsuColourElement` and builds the new row)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneSkinWorkshop.cs`

**Interfaces:**
- Consumes: `RitsuColour`, `RitsuColourElements.GradientTypes` (Tasks 1–2).
- Produces: `WorkshopColourPicker(RitsuColourElement element, Bindable<RitsuColour> current)`, public for tests: `Kind` (`Bindable<RitsuColourKind>`), `Stops` (the stop swatches), `TypeDropdown`, `AngleSlider`, `SourceDropdown`, `UntilSlider`, `AddStopButton`.

The layout below is a proposal; show it to Nathan (screenshot from the test scene) before the task is committed.

```
Tint                                   [ Fixed | Gradient | Dynamic ]
Gradient:  Type [Linear ▾]  Angle ──●── 90°
           [■][■][■] [+]          (right-click a stop to remove it)
Dynamic:   Source [Accuracy ▾]  Until ──●── 90 %
           [■][■] [+]
```

- [ ] **Step 1: Write the failing tests**
  - `PickerOffersThreeKinds`: the Tint row's picker shows Fixed, Gradient, Dynamic; Fixed shows one swatch and no type or source.
  - `TrailOffersOnlyAlongObject`: the trail colour's type dropdown holds only AlongObject; the slider track's holds Linear, Radial, AlongObject; the tint's holds Linear, Radial.
  - `SwitchingKindKeepsTheFirstColour`: tint red, switch to Gradient → stops red + white, type Linear, angle 0, draft written; switch to Dynamic → source Progression, stops kept; back to Fixed → red.
  - `StopsStayBetweenTwoAndEight`: add stops up to eight, the add button disables; removing stops stops at two.
  - `UntilFollowsTheSource`: Accuracy shows Until at 90 % (range 50–99 %), Misses at 10 (range 1–100), Progression hides it.
  - `AngleOnlyForLinear`: Radial hides the angle.
  - Existing colour tests keep passing (row reads the skin's own colour when unset, Clear resets).

- [ ] **Step 2: Run them to see them fail**

  Run: `dotnet test osu.Game.Tests --artifacts-path $SCRATCH/build-main --filter "FullyQualifiedName~TestSceneSkinWorkshop"`
  Expected: build error, `WorkshopColourPicker` not defined.

- [ ] **Step 3: Implement the picker and the row**

  Each stop swatch is the existing `SettingsColour.ColourControl` (same popover as today). The kind switch uses the panel's existing segmented-control style from the Ritsu UI guide; if none fits, ask Nathan before inventing one. A new gradient starts from the current colour and white; a new dynamic colour starts from the current stops, or the current colour and white. A change writes the draft once per edit, as the other rows do.

- [ ] **Step 4: Run the tests and the workshop suite; show Nathan the picker**

  Run: the Step 2 command, then the `WORKSHOP` suite. Expected: all pass.
  Then capture the Tint row in each kind and wait for Nathan's go on the layout.

- [ ] **Step 5: Commit**

  `git commit -m "feat(skin-workshop): colour picker with fixed, gradient and dynamic kinds"`

---

### Task 5: Combo colours each open the picker

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopSettingRow.cs` (`WorkshopComboColoursRow` shows its own swatch list instead of `FormColourPalette`)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneSkinWorkshop.cs`

**Interfaces:**
- Consumes: `WorkshopColourPicker` (Task 4) with `RitsuColourElement.Combo`.
- Produces: `WorkshopComboColoursRow.Colours` becomes `IReadOnlyList<RitsuColour>` (what the row shows); swatches are clickable for tests.

- [ ] **Step 1: Write the failing tests**
  - `ComboColourOpensThePicker`: clicking the second swatch opens a picker on that colour; making it Dynamic writes `ComboColours[1].Kind == Dynamic` and leaves the others Fixed.
  - `ComboColoursStayBetweenOneAndEight`: add up to eight; right-click removes; the last one cannot be removed (clearing the row restores the skin's own).
  - Existing combo tests (skin palette shown when unset, no rebuild while a picker is open) keep passing, adapted to the new list.

- [ ] **Step 2: Run them to see them fail**

  Run: the Task 4 Step 2 command. Expected: the new tests fail.

- [ ] **Step 3: Implement the row.** Each swatch draws its colour's first stop and, for gradient and dynamic colours, a small strip of its stops beneath, so the kind is visible without opening it. The open picker is kept when the draft is refreshed with the same colours (as today's palette).

- [ ] **Step 4: Run the tests and the workshop suite.** Expected: all pass.

- [ ] **Step 5: Commit**

  `git commit -m "feat(skin-workshop): each combo colour takes a kind of its own"`

---

### Task 6: Simulate, and the docs

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/SkinWorkshopScreen.cs` (cache a `RitsuColourSimulation`; a Simulate slider in the row under the simulation)
- Modify: `GUIDE.md`, `CHANGELOG.md`, `ROADMAP.md`, `VALIDATION.md`, the spec's status line
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneSkinWorkshop.cs`

**Interfaces:**
- Consumes: `RitsuColourSimulation` (Task 2), the element trackers (Task 3).
- Produces: `SkinWorkshopScreen.ColourSimulation` (the cached instance) and `SimulateSlider` for tests.

- [ ] **Step 1: Write the failing tests**
  - `SimulateDrivesDynamicColours`: tint dynamic red → blue; slider to 1 → the simulation's cursor is blue; and the centre gameplay preview's cursor too.
  - `SimulateAtZeroLeavesRealSources`: slider at 0 → `Simulated == 0`; with Progression, the colour follows the preview's map.
  - `SimulateSurvivesASkinRebuild` (Review Focus 5): slider at 0.5, change another retouch (the preview rebuilds its skin), switch category and back → the colour is still the halfway shade.
  - `SimulateShowsOnlyWithDynamicColours`: hidden when the draft has no dynamic colour, shown as soon as one is set.

- [ ] **Step 2: Run them to see them fail.** Run the Task 4 Step 2 command. Expected: the new tests fail.

- [ ] **Step 3: Implement the slider** (`FormSliderBar<double>`, caption "Simulate", label in %, in the spacer row between the simulation and the settings panel; it resets to 0 when the workshop closes).

- [ ] **Step 4: Run the tests and the workshop suite.** Expected: all pass.

- [ ] **Step 5: Update the docs**
  - `GUIDE.md`: the picker's three kinds, sources and limits, Simulate; gradients are kept and edited but drawn from a later step (in game they show their first colour).
  - `CHANGELOG.md` with the changelog-versioning skill: one unreleased entry.
  - `ROADMAP.md`: colours part 1 shipped on the branch; parts 2, 2b, 3, 4 still planned.
  - `VALIDATION.md`: a dated section with the commit and test counts, and the checks left to Nathan in game (each dynamic source on each element, Simulate, an old retouch file, performance on a long map).
  - Spec status: "part 1 implemented; parts 2–4 not implemented".

- [ ] **Step 6: Commit**

  `git commit -m "feat(skin-workshop): Simulate slider for dynamic colours; docs"`

---

## Self-review notes

- Spec coverage for part 1: model and JSON (Task 1), sources from clock and score processor, replays (Task 2), dynamic colours on every listed element (Task 3), picker with kinds, types per element and limits (Task 4), combo colours each with a kind (Task 5), Simulate under the enlarged view overriding while away from 0 (Task 6). Gradients drawing, judgement colours and HUD colours are later parts.
- Calls for Nathan: gradients are editable now but drawn from part 2 (first stop meanwhile); misses count only `Miss` results, not slider tick misses; `Until` ranges 50–99 % and 1–100; slider path colour ramp rebuilt only when the 8-bit colour changes.
