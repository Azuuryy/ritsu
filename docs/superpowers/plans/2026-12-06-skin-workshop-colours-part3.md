# Skin Workshop colours, part 3 — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Draw gradient colours on the Legacy slider track and border (linear on screen, radial across the thickness, along the object from start to end) and on the cursor trail (head to tail).

**Architecture:** The framework draws a slider body in two passes: a prepass writes each pixel's distance from the edge into a frame buffer, then a final pass colours it from the path's colour texture. A framework hook lets a path also write its local position and its progress along the object into that buffer (RGBA8 instead of R16F, only for paths that ask) and draw its final pass with a Ritsu shader effect. The Ritsu shader multiplies the style's white profile by the track or border gradient, choosing the gradient coordinate by type. The trail needs no shader: each part's vertex colour is the gradient at the part's age.

**Tech Stack:** C# / osu!framework (Ritsu fork), GLSL shaders compiled per renderer, NUnit visual and non-visual tests.

**Spec:** [docs/superpowers/specs/2026-12-05-skin-workshop-colours-design.md](../specs/2026-12-05-skin-workshop-colours-design.md), part 3. Parts 1, 2 and 2b are validated by Nathan; the Dynamic kind was removed.

## Global Constraints

- `client/` is edited directly; changes to shared osu! drawables are commented `Ritsu:`. A framework change goes into `patches/framework-offline.patch` (regenerate only the changed file sections, keep the old order, check with `git apply -R --check`).
- Shaders belong in the game's resources (`client/osu.Game/Shaders`, embedded in `osu.Game.csproj` like `sh_RitsuGradientTexture.fs`); framework shaders in `toriirefresh-framework/osu.Framework/Resources/Shaders`.
- Spec table: slider track and border take linear, radial (= across the thickness) and along the object (start to end); no conic, no rotation. The trail takes along the object only (head to tail).
- Slider colours are Legacy-only (spec non-goal: Argon and Triangles keep their code-drawn slider colours).
- A beatmap's own colours win over a retouch (`RitsuColourElements.IfShown` / `GradientIfShown`).
- No visible cost in gameplay: nothing rebuilt per frame; a path that draws no gradient keeps its R16F buffer and the framework's own shaders.
- The skin's files and the skin database are never written.
- C# files are CRLF, some with a BOM: edit them byte-preserving (Python), never `sed -i`. `object.Equals` is banned (RS0030); compare `RitsuColour` with `.Equals`.
- Tests: drawable state and shader values; pixels are checked once in a real window (throwaway test, not kept) and by Nathan in game.

## Review Focus

1. A slider crossing itself or folding back: along the object shows one part over the other without a seam at the segment joints (the prepass blends with Max per channel, so the later progress wins where parts overlap). Pinned by the real-window check in Task 5.
2. A pooled slider moving from a gradient combo colour to a fixed one and back: the path is recycled with the right buffer format, and no gradient effect is left over. Pinned by `PooledSliderSwitchesGradient` in Task 3.
3. A beatmap with its own slider track colour: the track retouch, fixed or gradient, does not apply. Pinned by `BeatmapTrackColourWins` in Task 3.
4. Snaking in and out: the gradient stays fixed on the object instead of stretching over the drawn part. Pinned by `ProgressFollowsSnaking` in Task 3.
5. A retouched trail length: the gradient spans the whole visible trail whatever its length. Pinned by `TrailGradientSpansItsLength` in Task 4.

---

### Task 1: Framework hook — gradient coordinates and a shader effect on paths

**Files:**
- Modify: `toriirefresh-framework/osu.Framework/Graphics/Lines/Path.cs`, `Path.DrawNode.cs`
- Modify: `toriirefresh-framework/osu.Framework/Resources/Shaders/sh_PathPrepass.vs`
- Create: `toriirefresh-framework/osu.Framework/Resources/Shaders/sh_PathPrepassCoordinates.fs`
- Modify: `toriirefresh-framework/osu.Framework/Graphics/Sprites/ISpriteShaderEffect.cs` (doc comment only: paths use it too)
- Modify: `patches/framework-offline.patch`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestScenePathGradient.cs` (new)

**Interfaces:**
- Produces:
  - `Path.WritesGradientCoordinates { get; init; }` (bool, default false). When true, the path's buffer is `TexturePixelFormat.R8G8B8A8Float` and the prepass uses `sh_PathPrepassCoordinates.fs`, writing `vec4(distance from edge, x / DrawSize.x, y / DrawSize.y, progress)` in the path's local space. Otherwise everything is as today (R16F, `PathPrepass`).
  - `Path.ProgressRange { get; set; }` (`Vector2`, default `(0, 1)`): the progress of the first and the last vertex; vertices in between get progress by cumulative length. Changing it invalidates the path like `Vertices`.
  - `Path.ShaderEffect { get; set; }` (`ISpriteShaderEffect?`): when set, the final pass draws with `ShaderEffect.Shader` instead of `TextureShader`; the buffered draw node captures `CaptureState(path)` in `ApplyState` and calls `Bind` after its own uniform binds (the path colour texture stays bound at slot 1). Setting it invalidates the draw node; the cached frame buffer is not redrawn for it.
  - `PathVertex` gains `Vector2 Progress` (progress at `StartPos`, at `EndPos`), declared as input 3 of `sh_PathPrepass.vs` and passed on as `v_Progress`; the coordinates fragment shader projects the pixel onto the segment (`clamp(dot(p - start, end - start) / dot(end - start, end - start), 0, 1)`) and mixes the two.
  - `PathParameters` gains `Size` (vec2, std140: `radius` at 0, 4 bytes padding, `Size` at 8, 16 bytes total).
- Why `R8G8B8A8Float` and not a new format: no renderer change; 8 bits per channel are 256 steps across the radius and along the object. If the real-window check (Task 5) shows banding on the edges, stop and report rather than adding a format.

- [ ] **Step 1: Write the failing test** `TestScenePathGradient.EffectDrawsTheFinalPass`: a `SmoothPath` subclass with `WritesGradientCoordinates = true`, a few vertices, `PathRadius = 20`, and `ShaderEffect` set to a probe effect (`Shader` = the game's `Shaders.Load(VertexShaderDescriptor.TEXTURE_2, "RitsuGradientTexture")`, `CaptureState` returns a counter, `Bind` records the shader it was given). Assert until: `probe.BoundShader == probe.Shader` and `probe.Captures > 0`. Second test `NoEffectKeepsTheFrameworkShader`: same path without effect is drawn (`IsLoaded`, a frame later no exception) and `path.ShaderEffect == null` — and a probe set then cleared is no longer bound after clearing (`BindsAfterClear == 0`).
- [ ] **Step 2: Run it to see it fail** — `dotnet test osu.Game.Tests --filter FullyQualifiedName~TestScenePathGradient` → build error (no `WritesGradientCoordinates`).
- [ ] **Step 3: Implement the hook** as described in Interfaces. Create the `BufferedDrawNodeSharedData` lazily in `CreateDrawNode` from `WritesGradientCoordinates`; load both prepass shaders in `load` only when needed (the coordinates one only for paths that ask).
- [ ] **Step 4: Run the test** → PASS. Run the workshop suite (filter below) → all pass.
- [ ] **Step 5: Regenerate `patches/framework-offline.patch`** (only the changed file sections) and check `git apply -R --check` on the framework tree.
- [ ] **Step 6: Commit** `feat(framework): gradient coordinates and a shader effect on paths` (framework files are committed through the patch; client test and patch in the client repo).

### Task 2: The Ritsu path gradient effect and shader

**Files:**
- Create: `client/osu.Game/Skinning/Retouches/RitsuPathGradientEffect.cs`
- Create: `client/osu.Game/Shaders/sh_RitsuGradientPath.fs` (embedded in `osu.Game.csproj`)
- Modify: `client/osu.Game/Skinning/Retouches/RitsuGradientEffect.cs` (`Uniforms`: `RitsuGradientType.AlongObject => 3`)
- Test: `client/osu.Game.Tests/NonVisual/RitsuPathGradientEffectTest.cs` (new)

**Interfaces:**
- Consumes: Task 1's `Path.ShaderEffect`, `WritesGradientCoordinates`; `RitsuGradientEffect.Uniforms(gradient, size, screenRotationDegrees, turns)`.
- Produces:
  - `RitsuPathGradientEffect : ISpriteShaderEffect`, created by `static RitsuPathGradientEffect Create(ShaderManager shaders, RitsuColour? track, RitsuColour? border, float shadowEnd, float borderEnd)`; properties `Track`, `Border`, `ShadowEnd`, `BorderEnd`; `Animated => false`.
  - `CaptureState(drawable)` returns `RitsuPathGradientState` (record struct: `RitsuGradientUniforms Track`, `RitsuGradientUniforms Border`, `RitsuPathBands Bands`), built with `size = drawable.DrawSize` and the path's rotation on screen (as `RitsuGradientEffect.CaptureState`), turns 0. A missing gradient leaves its uniforms default and its `Has…` flag 0.
  - `RitsuPathBands` (std140, 16 bytes): `float ShadowEnd`, `float BorderEnd`, `int HasTrack`, `int HasBorder`.
  - Shader blocks `m_RitsuTrackGradient`, `m_RitsuBorderGradient` (same layout as `m_RitsuGradientParameters`) and `m_RitsuPathBands`.
- Shader rules (`sh_RitsuGradientPath.fs`, built from `sh_Path.fs`; gradient sampling as in `sh_RitsuGradientTexture.fs`):
  - Read `c = texture(frame buffer).rgba`: `c.r` distance from the edge (0 edge, 1 centre), `c.gb` position in the path's bounds, `c.a` progress.
  - Border band: `ShadowEnd < c.r <= BorderEnd`; track: `c.r > BorderEnd`; the shadow band is untouched.
  - Coordinate by type: linear (0) from `c.gb` exactly as the sprite shader's `relative`; radial (1) across the band, 0 at its inner side and 1 at its outer edge (track: `1 - (c.r - BorderEnd) / (1 - BorderEnd)`; border: `1 - (c.r - ShadowEnd) / (BorderEnd - ShadowEnd)`); along the object (3) `c.a`.
  - Output `getRoundedColor(pathColour * tint, ...)` with the alpha rule of `sh_Path.fs` (`dstFromEdge > 0`).

- [ ] **Step 1: Write the failing tests** in `RitsuPathGradientEffectTest`:
  - `StateCarriesBothGradients`: track along the object `#FF0000 → #0000FF`, border radial `#FFFFFF → #000000`, bands 0.1 / 0.3 → `state.Track.Type == 3`, `state.Border.Type == 1`, `Bands.HasTrack == 1`, `Bands.HasBorder == 1`, `Bands.ShadowEnd == 0.1f`, `Bands.BorderEnd == 0.3f`, `(Vector2)state.Track.Size == DrawSize`.
  - `MissingBorderIsFlagged`: border null → `HasBorder == 0`, `HasTrack == 1`.
  - `UniformsTypeAlongObject`: `RitsuGradientEffect.Uniforms(alongObject, …).Type == 3`.
  - `LinearTrackFollowsTheScreen`: a linear track at 90° on a path rotated 30° on screen → `Angle` equals the sprite rule (60° in radians).
  Use a plain drawable of known `DrawSize` as the path stand-in (a `Box` in a test container, or `CaptureState` overload `internal static RitsuPathGradientState State(…, Vector2 size, float screenRotation)` that `CaptureState` calls — test that one).
- [ ] **Step 2: Run them to see them fail** (build error).
- [ ] **Step 3: Implement** the effect, the state structs and the shader; embed the shader.
- [ ] **Step 4: Run them** → PASS; the existing `RitsuGradientEffectTest` still passes.
- [ ] **Step 5: Commit** `feat(skin-workshop): gradient shader for slider paths`.

### Task 3: Legacy slider track and border

**Files:**
- Modify: `client/osu.Game.Rulesets.Osu/Skinning/Default/PlaySliderBody.cs`, `client/osu.Game.Rulesets.Osu/Skinning/Legacy/LegacySliderBody.cs`, `client/osu.Game.Rulesets.Osu/Skinning/SnakingSliderBody.cs`, `client/osu.Game.Rulesets.Osu/Skinning/SliderBody.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneSliderGradients.cs` (new, on `WorkshopStillViewTestScene` with a Legacy skin)

**Interfaces:**
- Consumes: Task 1 (`WritesGradientCoordinates`, `ProgressRange`, `ShaderEffect`), Task 2 (`RitsuPathGradientEffect.Create`), `DrawableHitObject.ComboGradient`, the existing unused hooks `GetTrackRetouch` / `GetBorderRetouch`.
- Produces:
  - `SliderBody.DrawsGradient` (bool, read by `CreateSliderPath` implementations; changing it is followed by `RecyclePath()`), `SliderBody.PathEffect` (`ISpriteShaderEffect?`, copied onto every recycled path), `protected Path Path` unchanged.
  - `SnakingSliderBody.setRange(p0, p1)` sets `Path.ProgressRange = (p0, p1)` before `SetVertices`, so the gradient is fixed on the whole object.
  - `LegacySliderBody`: the track gradient is `GradientIfShown(track retouch, SliderTrackOverride)`, or, with no track colour shown by the skin, the combo gradient (`ComboGradient`) unless it is conic; the border gradient is `GradientIfShown(border retouch, SliderBorder)`. While a track gradient is drawn the accent is `Color4.White.Opacity(0.7f)`; while a border gradient is drawn the border colour is white. `LegacyDrawableSliderPath` exposes `ShadowEnd` (`shadow_portion`) and `BorderEnd` (the border it computes in `ColourAt`, which then uses them).
  - The body re-evaluates on `AccentColour` and `ComboGradient` changes (pooling); when `DrawsGradient` flips it calls `RecyclePath()`, otherwise it replaces `PathEffect` only when the gradients changed (`.Equals`).
- Calls for Nathan (recorded in the ledger as rulings): the Legacy track follows a gradient combo colour like the approach circle does; a conic combo colour leaves the track in its first colour (a track has no single centre).

- [ ] **Step 1: Write the failing tests** in `TestSceneSliderGradients` (Legacy skin via `OpenStillView`):
  - `TrackRetouchDrawsAlongTheObject`: `SliderTrack` = along the object `#FF0000 → #0000FF` → the first slider's path has `WritesGradientCoordinates`, its `ShaderEffect` is a `RitsuPathGradientEffect` whose `Track.Equals(gradient)`, `Border == null`, and `path.Colour`-wise the body accent is white at 0.7 alpha.
  - `BorderRetouchDrawsRadial`: `SliderBorder` = radial → `effect.Border.Equals(gradient)`, `body.BorderColour == Color4.White`.
  - `TrackFollowsComboGradient`: a linear combo gradient, no track retouch → `effect.Track.Equals(combo gradient)`; a conic combo gradient → no effect, accent = its first colour at 0.7.
  - `FixedColoursKeepTheFrameworkPath`: fixed track and border → `ShaderEffect == null` and `WritesGradientCoordinates == false`.
  - `ProgressFollowsSnaking`: after the slider's body is updated mid-snake, `path.ProgressRange == new Vector2((float)SnakedStart, (float)SnakedEnd)`.
  - `PooledSliderSwitchesGradient`: change the draft from a gradient combo colour to a fixed one and back on the same `DrawableSlider` (assert the instance is the same, as `TestSceneTrianglesGradients` does) → effect gone then back, `WritesGradientCoordinates` follows.
  - `BeatmapTrackColourWins`: a skin answering its own `SliderTrackOverride` different from the retouch's first stop (as part 2's beatmap-colour test does for combo colours) → no track gradient.
- [ ] **Step 2: Run them to see them fail.**
- [ ] **Step 3: Implement** as in Interfaces.
- [ ] **Step 4: Run them** → PASS; run the workshop suite and the osu! ruleset filter (`Cursor|Slider|HitCircle|Approach|LegacySkin|Spinner`) → no new failure against the 79 known ones.
- [ ] **Step 5: Commit** `feat(skin-workshop): gradients on the Legacy slider track and border`.

### Task 4: Cursor trail, head to tail (independent of Tasks 1–3)

**Files:**
- Modify: `client/osu.Game.Rulesets.Osu/UI/Cursor/CursorTrail.cs`
- Test: `client/osu.Game.Rulesets.Osu.Tests/TestSceneTrailGradients.cs` (new; build the skin with `SkinRetouchResolver` like `TestSceneCursorRetouches.loadCursor`)

**Interfaces:**
- Consumes: `skin.GetRitsuColour(RitsuColourElement.CursorTrail)`, `RitsuColour.At(double)`.
- Produces:
  - `CursorTrail.Gradient` (`RitsuColour?`, internal get): set in `ApplyRetouches` when the trail colour is a gradient; `Colour` is then white (the recolour shader stays on).
  - `internal static Color4 PartColour(RitsuColour gradient, float partTime, float fadeClock)`: `gradient.At(1 - Math.Clamp(partTime - fadeClock, 0, 1))` — 0 at the head (a part just added, `partTime = clock + 1`), 1 at the tail (fully faded). The draw node multiplies each part's four vertex colours by it.
  - Both `LegacyCursorTrail` and `ArgonCursorTrail` get it through `ApplyRetouches` (no change there).

- [ ] **Step 1: Write the failing tests:**
  - `PartColourRunsHeadToTail` (in the scene file as `[Test]` on a static method, or a small NonVisual test): gradient `#FF0000 → #0000FF`: `PartColour(g, 11, 10)` is red, `PartColour(g, 10, 10)` is blue, `PartColour(g, 10.5f, 10)` is the midpoint.
  - `TrailGradientSpansItsLength`: the same three values hold for a trail whose length retouch is 3 (the clock is already divided by the effective fade duration).
  - `TrailTakesTheGradient` (Legacy and Argon): trail colour gradient along the object → `trail.Gradient.Equals(g)`, `trail.Colour` white.
  - `FixedTrailColourUnchanged`: fixed colour → `Gradient == null`, `Colour` is that colour.
- [ ] **Step 2: Run them to see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run them** → PASS; the osu! cursor tests (`FullyQualifiedName~Cursor`) still pass.
- [ ] **Step 5: Commit** `feat(skin-workshop): gradients on the cursor trail`.

### Task 5: Real-window check and docs

**Files:**
- Modify: `GUIDE.md`, `CHANGELOG.md` (`Unreleased`, changelog-versioning skill), `ROADMAP.md`, `VALIDATION.md`, the spec's status line.

- [ ] **Step 1: Real-window check** (throwaway test with its own storage, removed after): on Direct3D 11, draw a Legacy slider with a track along the object, one with a linear track, one with a radial border, a slider crossing itself, and a trail with a gradient; screenshot. Expected: shaders compile; the gradient runs start to end and stays put while snaking; no seam at joints; edges as smooth as a slider without gradient.
- [ ] **Step 2: Docs.** GUIDE and CHANGELOG: gradients on the Legacy slider track and border (three types) and on the trail; the track follows a gradient combo colour except a conic one; Argon and Triangles sliders keep their colours. ROADMAP and the spec: part 3 implemented, awaiting Nathan's check. VALIDATION: a dated section with the tests, counts and the real-window check, and what is not confirmed (look in game, dense maps, other renderers).
- [ ] **Step 3: Commit** `docs(skin-workshop): colours part 3`.

## Test commands

- Workshop suite: `dotnet test osu.Game.Tests --filter "(FullyQualifiedName~SkinWorkshop|FullyQualifiedName~Workshop|FullyQualifiedName~Library|FullyQualifiedName~SkinRetouch|FullyQualifiedName~SkinComponentReader|FullyQualifiedName~SkinElement|FullyQualifiedName~RitsuColour|FullyQualifiedName~HitObjectAccentColour|FullyQualifiedName~Gradient|FullyQualifiedName~Triangles)&FullyQualifiedName!~LiveBeatmapSwitchReplacesPlayback"` (290 before this part).
- osu! cursor tests: `dotnet test osu.Game.Rulesets.Osu.Tests --filter FullyQualifiedName~Cursor` (41 before this part).
- osu! ruleset filter: `Cursor|Slider|HitCircle|Approach|LegacySkin|Spinner` → 79 known failures.

## Execution split

Tasks 1–3 and 5 in this session, in order. Task 4 touches only `CursorTrail.cs` and its new test file, so Codex Sol can do it in parallel from the start.
