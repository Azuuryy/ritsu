# Skin Workshop colours, part 2b: gradients on Argon and Triangles — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Draw gradient combo colours and cursor tints on the code-drawn skins: Argon and Triangles circles and slider heads, the Argon reverse arrow, the Argon and Triangles cursors, and the Triangles pieces' animated triangles.

**Architecture:** Part 2's sprite shader effect gains a **frame**: each shape of a code-drawn piece (a `Box` inside a `Circle`, a `Sprite`, a `SpriteIcon`) draws its part of one gradient that spans the whole piece. The shapes keep the style's own shading by taking the style's colour expression with white in place of the combo colour (`Darken` and `Opacity` multiply, so `white.Darken(x) × gradient` is the style's look in the gradient's colours). The Triangles' animated triangles draw through a Ritsu copy of their border shader that also reads the gradient. Cursors made of masked rings also tint their borders.

**Tech Stack:** C# / osu!framework (Torii fork, patched via `patches/framework-offline.patch`), GLSL 450 shaders embedded in `osu.Game` (`Shaders/`), NUnit + osu! visual test scenes.

**Spec:** [docs/superpowers/specs/2026-12-05-skin-workshop-colours-design.md](../specs/2026-12-05-skin-workshop-colours-design.md) — part 2b only (decision "Code-drawn skins get gradients too"). Part 2 plan: [2026-12-05-skin-workshop-colours-part2.md](2026-12-05-skin-workshop-colours-part2.md).

## Global Constraints

- `client/` is edited directly; changes to shared osu! drawables are commented `Ritsu:`.
- A framework change goes into `patches/framework-offline.patch` (regenerate from `git -C toriirefresh-framework diff`, keeping the existing hunks); `Bootstrap.ps1` must still apply it.
- Each code-drawn element declares which of its shapes take the colour; those shapes share one frame of reference, the whole object's bounds. The style's own shading (darker and lighter parts) stays on top. The style's white parts (Argon's border ring, the number, Triangles' ring) are never tinted.
- Rejected by the spec: drawing each object off screen and tinting the result.
- Without a gradient every piece draws exactly as before (same colours, same shaders, opaque interiors still used).
- A beatmap's own combo colours win over a gradient (`ComboGradient` is already null then: `RitsuColourElements.GradientIfShown`).
- Linear gradients follow the screen; conic and rotation as in part 2 (`RitsuGradientMotion`).
- No visible cost in gameplay: uniforms once per frame per shape, never rebuild drawables.
- C# files are CRLF, some with a BOM: edit with a byte-preserving script, never `sed -i`. `object.Equals` is banned (RS0030): use `==` on records.
- Pixels are checked by Nathan in game; automated tests check drawable and uniform state.

## Calls made in this plan (for Nathan to check)

- **Slider tails** draw nothing in Argon and Triangles (`SliderTailHitCircle` falls back to `Empty()`), so "head and tail" means the head; the head is the same piece as a circle.
- **Triangles' reverse arrow** is white and never takes the combo colour, so only Argon's arrow (its dark icon) takes the gradient.
- **Triangles' cursor** gets gradients too: it is built like Argon's (rings in a container), so the same code covers it.
- **Argon's ring after a hit** fades from the combo colour; with a gradient it fades from the gradient's first colour (borders are not shapes).
- **Cursor rings take the gradient**: cursors are rings drawn as masked borders, so for cursors (only) the shader tints the border as well as the fill. The centre dot keeps its colour, as it does with a fixed tint today.

## Review Focus

1. **Opaque interiors**: a `Box` is an opaque white pixel, so the framework draws its inside in an early opaque pass; with a gradient (transparent stops, or a different shader) that pass would draw the wrong thing. A sprite with a shader effect must never draw an opaque interior. → test `EffectTurnsOffOpaqueInterior` in Task 1.
2. **Pooled pieces switching between a gradient and a fixed colour**: every shape must lose its effect and get the style's colours back. → tests `ArgonCircleDropsGradient` (Task 4) and `TrianglesCircleDropsGradient` (Task 5).
3. **Hit animations**: Argon resizes and fades shapes on hit, Triangles scales the piece; shapes must keep the one frame (the piece) while they move. → covered by frame uniforms computed each draw from screen positions (Task 1 `FrameMapsTheShapeIntoThePiece`); checked in game by Nathan.
4. **Shader compile on a real renderer**: headless tests never compile GLSL. → manual step in Task 6 (one real window, as in part 2).
5. **UI triangles elsewhere**: `Triangles` is used across the whole UI; without a gradient it must draw through its usual shader and batch. → test `TrianglesWithoutGradientKeepTheirShader` in Task 3.

---

### Task 1: Frames and borders in the gradient effect; icons take effects

**Files:**
- Modify (framework): `toriirefresh-framework/osu.Framework/Graphics/Sprites/ISpriteShaderEffect.cs`, `Sprite.cs`, `SpriteDrawNode.cs`, `SpriteIcon.cs`; then `patches/framework-offline.patch`
- Modify: `client/osu.Game/Skinning/Retouches/RitsuGradientEffect.cs`, `client/osu.Game/Shaders/sh_RitsuGradientTexture.fs`, and every caller of `CaptureState`
- Test: `client/osu.Game.Tests/NonVisual/RitsuGradientEffectTest.cs`, new `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneGradientShapes.cs`

**Interfaces:**
- Produces: `ISpriteShaderEffect.CaptureState(Drawable drawable)` (was `Sprite`); `SpriteIcon.ShaderEffect { get; set; }` behaving like `Sprite.ShaderEffect` (shader swap, animated invalidation, uniform binding, disposal; the icon's shadow draws with its usual shader).
- Produces: `RitsuGradientEffect.Show(Drawable target, RitsuColour? gradient, ShaderManager shaders, IRitsuColourSources? sources, Drawable? frame = null, bool tintBorder = false)`; an effect already showing the same gradient, frame and `tintBorder` is kept. `EffectOf` and `Apply` also handle `SpriteIcon`. Properties `Drawable? Frame`, `bool TintBorder`.
- Produces: `internal static RitsuGradientUniforms Uniforms(RitsuColour gradient, Vector2 size, float screenRotationDegrees, double turns, Vector2 frameOffset, Vector2 frameScale, bool tintBorder)`; the existing 4-argument overload stays (offset 0, scale 1, no border tint). `internal static (Vector2 Offset, Vector2 Scale) FrameOf(Quad shapeInFrameSpace, Vector2 frameSize)`.

- [ ] **Step 1: Write the failing tests**

In `RitsuGradientEffectTest`:

```csharp
[Test]
public void FrameMapsTheShapeIntoThePiece()
{
    // A shape on the right half of a 100×50 piece.
    var (offset, scale) = RitsuGradientEffect.FrameOf(new Quad(50, 0, 50, 50), new Vector2(100, 50));
    Assert.That(offset, Is.EqualTo(new Vector2(0.5f, 0)));
    Assert.That(scale, Is.EqualTo(new Vector2(0.5f, 1)));

    var uniforms = RitsuGradientEffect.Uniforms(linear, new Vector2(100, 50), 0, 0, offset, scale, false);
    Assert.That((Vector2)uniforms.Size, Is.EqualTo(new Vector2(100, 50)));
    Assert.That((Vector2)uniforms.FrameOffset, Is.EqualTo(new Vector2(0.5f, 0)));
    Assert.That((Vector2)uniforms.FrameScale, Is.EqualTo(new Vector2(0.5f, 1)));
    Assert.That((int)uniforms.TintBorder, Is.Zero);
}

[Test]
public void WithoutAFrameTheShapeIsItsOwnFrame()
{
    var uniforms = RitsuGradientEffect.Uniforms(linear, new Vector2(64), 0, 0);
    Assert.That((Vector2)uniforms.FrameOffset, Is.EqualTo(Vector2.Zero));
    Assert.That((Vector2)uniforms.FrameScale, Is.EqualTo(Vector2.One));
}
```

In the new `TestSceneGradientShapes` (an `OsuTestScene`; load a `Box` and a `SpriteIcon` in a 100×100 container):

- `IconTakesTheEffect`: `RitsuGradientEffect.Show(icon, conic, shaders, null)` → `RitsuGradientEffect.EffectOf(icon)` is a `RitsuGradientEffect` with `Gradient == conic`; `Show(icon, null, …)` → `EffectOf(icon)` is null.
- `EffectTurnsOffOpaqueInterior`: a test draw node `class OpaqueProbe : SpriteDrawNode { public bool Opaque => CanDrawOpaqueInterior; }` built on the loaded `Box`; after `ApplyState()`, `Opaque` is true without an effect and false with one.
- `SameFrameKeepsTheEffect`: `Show` twice with the same gradient and frame keeps the same effect instance; a different frame or `tintBorder` replaces it.

- [ ] **Step 2: Run them and see them fail**

Run (from `client/`, artifacts in your scratch folder): `dotnet test osu.Game.Tests --filter "FullyQualifiedName~RitsuGradientEffectTest|FullyQualifiedName~TestSceneGradientShapes" < /dev/null`
Expected: build errors (`FrameOf`, the 7-argument `Uniforms`, `SpriteIcon.ShaderEffect` do not exist).

- [ ] **Step 3: Framework hook**

`CaptureState` takes a `Drawable`. `SpriteDrawNode.ApplyState` reads the effect before `hasOpaqueInterior` and sets `hasOpaqueInterior = false` while an effect is set (comment `Ritsu:`). `SpriteIcon` gets the same `ShaderEffect` property, `Update` invalidation and draw-node binding as `Sprite` (only the main icon quad draws with the effect; the shadow keeps the icon's own shader). Regenerate `patches/framework-offline.patch`.

- [ ] **Step 4: Effect and shader**

`RitsuGradientUniforms` gains `FrameOffset` (vec2), `FrameScale` (vec2) and `TintBorder` (int), with std140 padding kept in step with the shader block. `CaptureState` with a frame: `Size` = the frame's `DrawSize`; the shape's screen quad mapped into the frame (`frame.ToLocalSpace` on each corner) gives `FrameOf`; the screen rotation comes from the frame's quad. In the shader the place in the gradient is `FrameOffset + relative * FrameScale` instead of `relative`. With `TintBorder` the gradient multiplies the result of `getRoundedColor(texel, …)` (fill and border); without it, the texel as today.

- [ ] **Step 5: Run the tests and the part 2 suite**

Run: the Step 2 command, then `dotnet test osu.Game.Tests --filter "(FullyQualifiedName~SkinWorkshop|FullyQualifiedName~Workshop|FullyQualifiedName~Gradient|FullyQualifiedName~RitsuColour)&FullyQualifiedName!~LiveBeatmapSwitchReplacesPlayback" < /dev/null` and `dotnet test osu.Game.Rulesets.Osu.Tests --filter "FullyQualifiedName~Cursor" < /dev/null`
Expected: all pass (part 2's elements unchanged).

- [ ] **Step 6: Commit** — `feat(skin-workshop): gradient frames, border tint and icon effects`

### Task 2: Shapes of a piece

**Files:**
- Create: `client/osu.Game/Skinning/Retouches/RitsuGradientShapes.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneGradientShapes.cs`
- Create: `client/osu.Game.Tests/Visual/SkinWorkshop/WorkshopStillViewTestScene.cs`

**Interfaces:**
- Consumes: Task 1's `RitsuGradientEffect.Show(…, frame, tintBorder)`.
- Produces: `public static class RitsuGradientShapes` with `IEnumerable<Drawable> In(Drawable root)` (every `Sprite`, including `Box`, and every `SpriteIcon` in `root` or below it, walking `IContainerEnumerable<Drawable>` children; other drawables are skipped, not entered) and `void Show(IEnumerable<Drawable> roots, Drawable frame, RitsuColour? gradient, ShaderManager shaders, IRitsuColourSources? sources, bool tintBorder = false)` (null removes the effect from every shape).
- Produces: `public abstract partial class WorkshopStillViewTestScene : ScreenTestScene` with `OpenStillView(SkinInfo skin, Action<SkinRetouches> change)`, `SetDraft(Action<SkinRetouches>)`, `FirstCircle()`, `FirstSlider()`, `SimulationCursor()` and `static RitsuColour? GradientOf(Drawable?)`, `static readonly RitsuColour SpinningConic` — moved from `TestSceneWorkshopPreview`'s helpers of the same names, with the skin as a parameter (`DefaultLegacySkin.CreateInfo()`, `ArgonSkin.CreateInfo()`, `TrianglesSkin.CreateInfo()`). `TestSceneWorkshopPreview` keeps working (it may keep its own copies).

- [ ] **Step 1: Write the failing test** — in `TestSceneGradientShapes`, `ShapesOfAPiece`: a container holding a `Circle`, a nested `Container` with a `Sprite`, a `SpriteIcon` and an `OsuSpriteText`; `RitsuGradientShapes.In(root)` gives exactly the circle's `Box`, the `Sprite` and the `SpriteIcon` (text is skipped). `Show(new[] { root }, root, conic, …)` gives each of them an effect whose `Frame == root`; `Show(…, null, …)` leaves none.
- [ ] **Step 2: Run it** — Expected: build error (`RitsuGradientShapes` missing).
- [ ] **Step 3: Implement** `RitsuGradientShapes` and the test base.
- [ ] **Step 4: Run** the Step 1 test and `TestSceneWorkshopPreview` — Expected: pass.
- [ ] **Step 5: Commit** — `feat(skin-workshop): find the shapes of a code-drawn piece`

### Task 3: Gradient triangles

**Files:**
- Modify: `client/osu.Game/Graphics/Backgrounds/Triangles.cs`
- Create: `client/osu.Game/Shaders/sh_RitsuGradientTriangle.vs`, `sh_RitsuGradientTriangle.fs`; embed both in `client/osu.Game/osu.Game.csproj` like `sh_RitsuGradientTexture.fs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneGradientShapes.cs`

**Interfaces:**
- Consumes: Task 1's `RitsuGradientUniforms` and `Uniforms(…)` (frame offset 0, scale 1: the triangles fill their own bounds, which are the piece's).
- Produces: on `Triangles`, `public RitsuColour? Gradient { get; set; }` and `public IRitsuColourSources? GradientSources { get; set; }` (setting either invalidates the draw node; a rotating gradient invalidates every frame); `internal bool DrawsGradient` (true while a gradient is set and its shader loaded).

- [ ] **Step 1: Write the failing tests** — `TrianglesWithoutGradientKeepTheirShader`: a loaded `Triangles` has `DrawsGradient == false`; `TrianglesDrawTheirGradient`: after `Gradient = conic`, `DrawsGradient == true`, and back to null gives false.
- [ ] **Step 2: Run them** — Expected: build error.
- [ ] **Step 3: Implement.** The gradient path uses its own quad batch of a Ritsu vertex (position, colour, texture position, texture rectangle, and `FramePosition`: the vertex's place in the triangles' bounds, 0 to 1, from the clamped triangle quad's corners), like `CursorTrail`'s `TexturedTrailVertex`. The vertex shader passes `FramePosition` at location 5; the fragment shader is `sh_TriangleBorder.fs`'s border test (credit osu!'s MIT licence in its header) multiplied by the gradient at `FramePosition`, using the same uniform block as `sh_RitsuGradientTexture.fs`. Without a gradient nothing changes.
- [ ] **Step 4: Run** the Step 1 tests — Expected: pass.
- [ ] **Step 5: Commit** — `feat(skin-workshop): triangles drawn in a gradient`

### Task 4: Argon circle, slider head and reverse arrow

**Files:**
- Modify: `client/osu.Game.Rulesets.Osu/Skinning/Argon/ArgonMainCirclePiece.cs`, `ArgonReverseArrow.cs`
- Create test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneArgonGradients.cs` (inherits `WorkshopStillViewTestScene`)

**Interfaces:**
- Consumes: `DrawableHitObject.ComboGradient` (`Bindable<RitsuColour>`, null unless a gradient combo colour is shown), Task 2's `RitsuGradientShapes`, resolved `ShaderManager` and `[Resolved(CanBeNull = true)] IRitsuColourSources?` as in `LegacyMainCirclePiece`.

- [ ] **Step 1: Write the failing tests** (Argon skin, `ComboColours = { SpinningConic }`):
  - `ArgonCircleDrawsTheComboGradient`: the circle piece's `outerFill`, `outerGradient`, `innerGradient`, `innerFill`, kiai and flash shapes each have an effect with `Gradient == SpinningConic` and `Frame` = the `ArgonMainCirclePiece`; `outerGradient.Colour == ColourInfo.GradientVertical(Color4.White, Color4.White.Darken(0.1f))`; the `RingPiece` border and the number have no effect. Reach private shapes with `ChildrenOfType<Circle>()` in order.
  - `ArgonSliderHeadDrawsTheComboGradient`: the same on the first slider's head piece.
  - `ArgonReverseArrowDrawsTheComboGradient`: the slider's repeat arrow icon has the gradient, frame = the `ArgonReverseArrow`, colour `Color4.White.Darken(4)`; the edge sprite has none.
  - `ArgonCircleDropsGradient`: then combo colour fixed lime → no shape has an effect and `outerGradient` is the style's lime gradient again.
- [ ] **Step 2: Run them** — Expected: FAIL (no effects).
- [ ] **Step 3: Implement.** In the accent colour handler, a `comboGradient` change also reruns it: the style's colour expressions use `Color4.White` instead of the accent colour while a gradient is shown, then `RitsuGradientShapes.Show(shapes, this, gradient, …)`. The arrow does the same for its icon.
- [ ] **Step 4: Run** the new scene and `TestSceneWorkshopPreview` — Expected: pass.
- [ ] **Step 5: Commit** — `feat(skin-workshop): gradients on Argon circles and reverse arrows`

### Task 5: Triangles circle and slider head

**Files:**
- Modify: `client/osu.Game.Rulesets.Osu/Skinning/Default/MainCirclePiece.cs`, `CirclePiece.cs`, `GlowPiece.cs`, `ExplodePiece.cs` (expose what the circle needs: the disc sprite, the kiai box, the triangles, the glow sprite)
- Create test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneTrianglesGradients.cs` (inherits `WorkshopStillViewTestScene`)

**Interfaces:**
- Consumes: `ComboGradient`, Task 2's `RitsuGradientShapes`, Task 3's `Triangles.Gradient` / `GradientSources`.

- [ ] **Step 1: Write the failing tests** (Triangles skin, `ComboColours = { SpinningConic }`):
  - `TrianglesCircleDrawsTheComboGradient`: the disc sprite, the kiai box and the glow sprite have the gradient with frame = the `MainCirclePiece`; both `TrianglesPiece`s (circle and explosion) have `Gradient == SpinningConic`; `CirclePiece`, glow and explosion colours are white; the `RingPiece` and `NumberPiece` have no effect.
  - `TrianglesSliderHeadDrawsTheComboGradient`: the same on the first slider's head.
  - `TrianglesCircleDropsGradient`: combo colour fixed lime → no effects, `Gradient` null on both triangles, the circle piece is lime again.
- [ ] **Step 2: Run them** — Expected: FAIL.
- [ ] **Step 3: Implement** in `MainCirclePiece`'s accent colour handler, rerun on `comboGradient` changes.
- [ ] **Step 4: Run** the new scene — Expected: pass.
- [ ] **Step 5: Commit** — `feat(skin-workshop): gradients on Triangles circles`

### Task 6: Code-drawn cursors, check and docs

**Files:**
- Modify: `client/osu.Game.Rulesets.Osu/UI/Cursor/SkinnableCursor.cs`
- Test: `client/osu.Game.Rulesets.Osu.Tests/TestSceneCursorRetouches.cs`, `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneArgonGradients.cs`
- Docs: `GUIDE.md` (workshop colours), `CHANGELOG.md` (changelog-versioning skill), `ROADMAP.md`, `VALIDATION.md`, the spec's status line

**Interfaces:**
- Consumes: Task 2's `RitsuGradientShapes.Show(…, tintBorder: true)`.

- [ ] **Step 1: Write the failing tests** — replace `TestGradientTintOnArgonShowsFirstColour` with `TestGradientTintOnCodeDrawnCursor` (`[TestCase(false)]` Argon, plus Triangles through `TrianglesSkin`): every shape inside `ExpandTarget` has the gradient with `Frame == ExpandTarget` and `TintBorder == true`, `ExpandTarget.Colour` is white, and the centre dot has none. `TestPressedGradientOnCodeDrawnCursor`: pressing blends to the pressed gradient, releasing back (as `GradientCursorFadesOnPress`). In `TestSceneArgonGradients`, `GradientOnApproachCircleInArgon`: the approach circle draws `SpinningConic` (already wired in part 2; this pins it for code-drawn skins).
- [ ] **Step 2: Run them** — Expected: FAIL except the approach circle test.
- [ ] **Step 3: Implement.** `hasGradient` no longer requires an image; `showColour` puts an image's gradient on the image (as today) and a code-drawn cursor's on its shapes (`RitsuGradientShapes.Show(new[] { target }, target, …, tintBorder: true)`), with the target white.
- [ ] **Step 4: Run everything** — the Task 1 Step 5 commands plus `dotnet test osu.Game.Rulesets.Osu.Tests --filter "FullyQualifiedName~Slider|FullyQualifiedName~HitCircle|FullyQualifiedName~Approach|FullyQualifiedName~Spinner" < /dev/null` (compare failures with the list before this part: 79 with the Cursor filter included) and `Verify.ps1`.
- [ ] **Step 5: Real window check** — a throwaway headful test with its own storage (as in part 2, removed afterwards) draws an Argon circle and a Triangles circle with a turning conic, and the Argon cursor with a linear gradient; read the log for shader errors.
- [ ] **Step 6: Docs** — record what was checked and what is left for Nathan (each type on each style, the triangles in motion, cursor rings, other renderers) in VALIDATION; GUIDE and CHANGELOG describe gradients on Argon and Triangles; ROADMAP and the spec mark part 2b implemented, awaiting Nathan's check.
- [ ] **Step 7: Commit** — `feat(skin-workshop): gradients on code-drawn cursors` and `docs(skin-workshop): colours part 2b`
