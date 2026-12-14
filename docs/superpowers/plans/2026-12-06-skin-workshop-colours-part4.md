# Skin Workshop colours, part 4 — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Four optional judgement colours (300, 100, 50, Miss), fixed or gradient. A hit circle and a slider head take the colour of their judgement while they grow and fade, overlay and number included. A slider's body and ball take the colour of the slider's final judgement while they fade.

**Architecture:** The colour is applied once, where the judgement lands. A judged circle or slider swaps its `AccentColour` and `ComboGradient` for the judgement colour, so every style's existing colour paths draw it: Legacy sprites, Argon and Triangles shapes, the part 3 slider track and the slider ball. The pieces that a combo colour never touches (Legacy overlay and number, the code-drawn numbers) read a new `JudgementColour` bindable in their hit animation. Reverting the result, or reusing a pooled object, restores the combo colour.

**Tech Stack:** C# / osu!framework (Ritsu fork), NUnit visual and non-visual tests.

**Spec:** [docs/superpowers/specs/2026-12-05-skin-workshop-colours-design.md](../specs/2026-12-05-skin-workshop-colours-design.md), Goals ("Judgement colours"), the table row "Judgement colours: shader; conic without rotation", and "The workshop" ("Judgement colours sit in Circles under a Judgements title, with the same picker").

## Global Constraints

- `client/` is edited directly; changes to shared osu! drawables are commented `Ritsu:`. No framework change is expected; if one is needed it goes into `patches/framework-offline.patch`.
- Judgement colours take Fixed or Gradient (linear, radial, conic), never rotation (spec: "conic without rotation"). They are not dynamic.
- A judgement colour that is not set leaves the skin's behaviour exactly as today.
- The colour replaces the combo colour for the duration of the animation, then the object is gone (spec).
- Beatmaps have no judgement colours. A beatmap's combo colours still decide the colour before the judgement.
- Retouch files written before this part load unchanged. The four new fields are optional, written only when set, and dropped on load when they do not parse.
- UI: use the Ritsu UI skill (`skills/ritsu-ui/SKILL.md`) for the Judgements title and rows. List-panel colours, Pink1 as the only accent.
- C# files are CRLF, some with a BOM: edit them byte-preserving (Python), never `sed -i`. `object.Equals` is banned (RS0030); compare `RitsuColour` with `.Equals`.
- Tests check drawable state; Nathan checks pixels in game. Autoplay always scores 300, so the preview only shows the 300 colour.

## Review Focus

1. Seeking back in a replay or the editor past a judgement (the result is reverted): the object gets its combo colour back. Pinned by `RevertRestoresComboColour` in Task 2.
2. A pooled circle reused after a judgement colour: it starts in its own combo colour. Pinned by `PooledCircleStartsInComboColour` in Task 2.
3. Legacy combo-variant textures (`hitcircle1.png`…): the texture is picked from `AccentColour`, so a judgement colour must not switch the circle to another variant mid-animation. Pinned by `JudgementColourKeepsTheVariantTexture` in Task 3.
4. A slider: the head takes its own judgement, and the body and ball take the slider's final judgement. The slider pushes its `AccentColour` to its nested objects (`DrawableSlider`: `AccentColour.BindValueChanged`), so a slider judgement must not recolour a head that is still visible. Pinned by `SliderHeadKeepsItsOwnJudgementColour` in Task 2.
5. A judgement type with no colour (for example only Miss set and the circle scores 100): nothing changes. Pinned by `UnsetJudgementLeavesComboColour` in Task 2.

---

### Task 1: Model, lookup and resolver

**Files:**
- Modify: `client/osu.Game/Skinning/Retouches/SkinRetouches.cs` (fields, `IsEmpty`, `Clamp`), `RitsuColourLookup.cs` (elements, gradient types), `SkinRetouchResolver.cs` (`GetRitsuColour` cases)
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopSettingsPanel.cs` (`Clear(Circles)` clears the four fields)
- Test: `client/osu.Game.Tests/NonVisual/SkinRetouchStoreTest.cs`, `client/osu.Game.Tests/NonVisual/RitsuColourTest.cs` (or the existing colour element test file)

**Interfaces:**
- Produces:
  - `SkinRetouches.Judgement300Colour`, `Judgement100Colour`, `Judgement50Colour`, `JudgementMissColour` (`RitsuColour?`), clamped like the other colours.
  - `RitsuColourElement.Judgement300`, `Judgement100`, `Judgement50`, `JudgementMiss`, answered by `skin.GetRitsuColour(element)` through `SkinRetouchResolver`.
  - `RitsuColourElements.GradientTypes(judgement)` = linear, radial, conic (its own array, so `Rotates` returns false for them).
  - `static RitsuColourElement? RitsuColourElements.ForJudgement(HitResult result)`: Great → 300, Ok → 100, Meh → 50, Miss → Miss, anything else → null.

- [ ] **Step 1: Write the failing tests:**
  - `JudgementColoursRoundTrip`: a file with `"Judgement300Colour": "#66CCFF"` and `"JudgementMissColour": {"Kind":"Gradient","Type":"Conic","Stops":["#FF0000","#000000"]}` loads them, saves them back the same way, and leaves the other two null. A file without them loads with all four null and saves without the keys.
  - `JudgementGradientNeverRotates`: `Rotates(JudgementMiss, Conic) == false`, `Rotates(Combo, Conic) == true`, `GradientTypes(Judgement300)` is linear, radial, conic.
  - `ResultMapsToItsElement`: Great, Ok, Meh, Miss map to their elements; `LargeTickHit`, `IgnoreHit` → null.
  - `ClearCirclesClearsJudgements`: `Clear(draft, Circles)` sets the four fields to null.
- [ ] **Step 2: Run them to see them fail.**
- [ ] **Step 3: Implement.** A conic judgement gradient with a rotation in an old or hand-written file keeps its gradient and drops the rotation on load (`Clamp`).
- [ ] **Step 4: Run them** → PASS; run the workshop suite.
- [ ] **Step 5: Commit** `feat(skin-workshop): judgement colours in the retouch model`.

### Task 2: The judged object takes the colour

**Files:**
- Modify: `client/osu.Game.Rulesets.Osu/Objects/Drawables/DrawableOsuHitObject.cs`, `DrawableHitCircle.cs`, `DrawableSlider.cs`
- Test: `client/osu.Game.Rulesets.Osu.Tests/TestSceneJudgementColours.cs` (new; build the skin with `SkinRetouchResolver` as `TestSceneCursorRetouches.loadCursor` does, then judge objects as the existing `TestSceneHitCircle*` / `TestSceneSlider*` scenes do)

**Interfaces:**
- Consumes: Task 1.
- Produces:
  - `DrawableOsuHitObject.JudgementColour` (`IBindable<RitsuColour?>`, null until judged).
  - `protected virtual bool TakesJudgementColour => false`, overridden true by `DrawableHitCircle` (so slider heads too) and `DrawableSlider`.
  - On its own new result (not a nested one), when `ForJudgement(result.Type)` has a colour in `CurrentSkin`: `JudgementColour.Value = colour`, `ComboGradient.Value = colour` when it is a gradient, otherwise null, and `AccentColour.Value = colour.Rest`. On its own reverted result, and in `OnApply`: `JudgementColour.Value = null` and `UpdateComboColour()`.
  - `DrawableSlider` stops pushing `AccentColour` to a nested object that already has its own `JudgementColour`.

- [ ] **Step 1: Write the failing tests:**
  - `HitCircleTakesItsJudgementColour`: 300 = `#66CCFF`; hit a circle for Great → `AccentColour == #66CCFF`, `JudgementColour.Equals(300)`, `ComboGradient == null`.
  - `GradientJudgementColour`: 300 = linear gradient → `ComboGradient.Equals(gradient)`, `AccentColour == gradient.Rest`.
  - `MissedCircleTakesMissColour`: Miss = red; let a circle pass unhit → `AccentColour == red`.
  - `UnsetJudgementLeavesComboColour`: only Miss set; judge Ok → accent is still the combo colour and `JudgementColour.Value == null`.
  - `RevertRestoresComboColour`: judge, then revert (seek back as the replay and rewind tests do) → combo colour, `JudgementColour == null`.
  - `PooledCircleStartsInComboColour`: a pooled circle judged then reused for another object → it starts in that object's combo colour.
  - `SliderTakesItsFinalJudgementColour`: 300 = blue; a slider judged Great → slider `AccentColour == blue`.
  - `SliderHeadKeepsItsOwnJudgementColour`: 300 = blue, 100 = green; head judged Ok and slider judged Great → the head's accent stays green.
- [ ] **Step 2: Run them to see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run them** → PASS; run the osu! ruleset filter (`Cursor|Slider|HitCircle|Approach|LegacySkin|Spinner`) → no new failure against the known 79.
- [ ] **Step 5: Commit** `feat(skin-workshop): judged circles and sliders take their judgement colour`.

### Task 3: Legacy overlay and number

**Files:**
- Modify: `client/osu.Game.Rulesets.Osu/Skinning/Legacy/LegacyMainCirclePiece.cs`
- Test: `client/osu.Game.Rulesets.Osu.Tests/TestSceneJudgementColours.cs` (Task 2's file)

**Interfaces:**
- Consumes: `JudgementColour` (Task 2), `RitsuGradientEffect.Show`.
- Produces: in the hit animation, while `JudgementColour` is set, the overlay sprite takes it (`Colour` for a fixed colour; `RitsuGradientEffect.Show` with the colour shown white for a gradient) and the number takes its `Rest` colour. When `JudgementColour` goes back to null, the overlay and number go back to white with no effect. The variant texture slot is kept while a judgement colour is shown (`updateCircleVariantTexture` ignores accent changes made by a judgement).

- [ ] **Step 1: Write the failing tests:**
  - `LegacyOverlayAndNumberTakeTheJudgementColour` (fixed, then gradient): after a Great hit with 300 = `#66CCFF`, the overlay `Colour` is `#66CCFF` and the number text colour is `#66CCFF`. With a gradient, the overlay has a `RitsuGradientEffect` whose gradient `.Equals` it, and the number has its first stop.
  - `JudgementColourKeepsTheVariantTexture`: a skin with `hitcircle1`/`hitcircle2` variants → the circle sprite's texture is the same before and after the judgement colour.
  - `RevertClearsLegacyOverlay`: after a revert, the overlay is white with no effect.
- [ ] **Step 2: Run them to see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run them** → PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): Legacy overlay and number in the judgement colour`.

### Task 4: Argon and Triangles numbers (independent of Task 3; can run in parallel with it)

**Files:**
- Modify: `client/osu.Game.Rulesets.Osu/Skinning/Argon/ArgonMainCirclePiece.cs`, `client/osu.Game.Rulesets.Osu/Skinning/Default/MainCirclePiece.cs`
- Test: `client/osu.Game.Rulesets.Osu.Tests/TestSceneCodeDrawnJudgementColours.cs` (new)

**Interfaces:**
- Consumes: `JudgementColour` (Task 2). The pieces already redraw on `AccentColour` and `ComboGradient` (parts 2b), so their coloured shapes need nothing new.
- Produces: while `JudgementColour` is set, the number takes its `Rest` colour, and Argon's white ring takes it as its border colour at the moment of the hit. Today that border fades from the accent colour, which is already the judgement colour (Task 2). Back to white when it is cleared.

- [ ] **Step 1: Write the failing tests** (Argon and Triangles): after a Great hit with 300 = `#66CCFF`, the number's colour is `#66CCFF`; the piece's coloured shapes draw the gradient when 300 is a gradient (same assertions as `TestSceneArgonGradients` / `TestSceneTrianglesGradients`); after a revert, the number is white.
- [ ] **Step 2: Run them to see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run them** → PASS; the osu! ruleset filter has no new failure.
- [ ] **Step 5: Commit** `feat(skin-workshop): code-drawn numbers in the judgement colour`.

### Task 5: Workshop rows

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopSettingsPanel.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneSkinWorkshop.cs`

**Interfaces:**
- Consumes: Task 1.
- Produces: in the Circles category, for every style, a `WorkshopSectionTitle("Judgements")` followed by four colour rows: "300", "100", "50", "Miss", bound to the four fields, with elements `Judgement300`…`JudgementMiss`. They sit after the approach circle rows, built like the other colour rows. The picker offers Fixed and Gradient with linear, radial and conic types and no rotation.

- [ ] **Step 1: Write the failing tests:** `JudgementRowsInCircles` (Legacy, Argon, Triangles): the Circles panel shows the "Judgements" title and the four rows in order. `JudgementPickerHasNoRotation`: the Miss row's picker set to conic shows no rotation control. `JudgementRowEditsTheDraft`: setting 300 to a colour sets `Draft.Judgement300Colour`.
- [ ] **Step 2: Run them to see them fail.**
- [ ] **Step 3: Implement** following the Ritsu UI skill. Take a screenshot of the Circles panel for Nathan.
- [ ] **Step 4: Run them** → PASS; run the workshop suite.
- [ ] **Step 5: Commit** `feat(skin-workshop): judgement colour rows`.

### Task 6: Docs

**Files:** `GUIDE.md`, `CHANGELOG.md` (`Unreleased`, changelog-versioning skill), `ROADMAP.md`, `VALIDATION.md`, the spec's status line.

- [ ] **Step 1:** GUIDE and CHANGELOG describe the four judgement colours: where they are, what takes them (circle, overlay, number, slider head; slider body and ball at the end), that an unset colour changes nothing, and that the preview's autoplay only shows 300. ROADMAP and the spec: part 4 implemented, awaiting Nathan's check; the colours step is complete once he validates. VALIDATION: a dated section with the tests and counts and what is not confirmed (the look in game, each style's animation with each colour).
- [ ] **Step 2: Commit** `docs(skin-workshop): colours part 4`.

## Test commands

- Workshop suite: as in part 3 (309 before this part).
- osu! tests: `dotnet test osu.Game.Rulesets.Osu.Tests --filter "FullyQualifiedName~JudgementColours|FullyQualifiedName~Cursor"`.
- osu! ruleset filter: `Cursor|Slider|HitCircle|Approach|LegacySkin|Spinner` → 79 known failures.

## Execution split

Tasks 1, 2, 3, 5, 6 in this session, in that order. Task 4 goes to Codex Sol once Task 2 is committed: its files (the Argon and Triangles circle pieces and a new test file) are not touched by Tasks 3 and 5.
