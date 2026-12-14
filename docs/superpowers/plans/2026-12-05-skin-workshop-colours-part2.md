# Skin Workshop colours, part 2: gradients on images — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Draw gradient colours (linear, radial, conic, with optional rotation by beat or free speed) on the images that take a retouched colour: hit circles and slider heads/tails, approach circles, the Legacy cursor, the slider ball and the old-style spinner background.

**Architecture:** A small framework hook lets a `Sprite` (and a `TextureAnimation`'s sprite) swap its texture shader and bind one extra uniform block. A Ritsu fragment shader embedded in `osu.Game` (`Shaders/sh_RitsuGradientTexture.fs`, next to `sh_RitsuRecolourTexture.fs`) multiplies the texture by the gradient. `RitsuGradientEffect` (game side) turns a `RitsuColour` into the shader's uniforms each frame, including the rotation read from `IRitsuColourSources`. Elements that tint a sprite with a retouched colour apply the effect when that colour is a gradient and is the colour shown.

**Tech Stack:** C# / osu!framework (Torii fork, patched via `patches/framework-offline.patch`), GLSL 450 fragment shader (framework shader pipeline), NUnit + osu! visual test scenes.

**Spec:** [docs/superpowers/specs/2026-12-05-skin-workshop-colours-design.md](../specs/2026-12-05-skin-workshop-colours-design.md) — part 2 only. Part 1 plan: [2026-12-05-skin-workshop-colours-part1.md](2026-12-05-skin-workshop-colours-part1.md).

## Global Constraints

- `client/` is edited directly; changes to shared osu! drawables are commented `Ritsu:`.
- A framework change goes into `patches/framework-offline.patch` (regenerate from `git -C toriirefresh-framework diff`, keeping the existing hunks); `Bootstrap.ps1` must still apply it.
- The skin's files and the skin database are never written; linked lazer data is never written.
- A retouch file written before this part keeps loading and showing the same colours.
- No visible cost in gameplay: gradients update uniforms once per frame per element, never rebuild drawables or textures.
- Linear gradients follow the screen, not the object (angle 0 = left to right, 90 = top to bottom).
- Gradients' colours do not change during the map; rotation only turns linear and conic gradients. Conic and rotation are offered on round shapes only (not slider track/border, not trail).
- Rotation drives (Nathan, 2026-12-05, "Beat + vitesse libre"): **Beat** = turns per beat from the map's timing points (default 0.25), **Speed** = turns per second; smooth, negative turns the other way.
- Ritsu UI skill for the picker: list-panel colours, Pink1 as the only accent.
- C# files are CRLF: edit with a byte-preserving script, never `sed -i`.
- Pixels are checked by Nathan in game; automated tests check drawable and uniform state.

## Review Focus

1. **Pooled objects changing combo colour**: a pooled circle reused for a combo whose colour is fixed (or dynamic) must drop the gradient effect and get its normal tint back. → test `PooledCircleDropsGradient` in Task 4.
2. **Beatmap's own combo colours**: a gradient retouch must not take over a beatmap that sets its own colours (same `IfShown` rule as part 1). → test `BeatmapColoursWinOverGradient` in Task 4.
3. **Animated skin textures** (`sliderb0..n`, animated cursors): the effect must stay on the animation's sprite across frames. → test `AnimatedBallKeepsGradient` in Task 4.
4. **Unusual timing**: no timing points, time before the first timing point, very short beat lengths, paused or seeking replays. Rotation must be a pure function of time (seeking back turns back; pause stops it). → tests in Task 2 (`NoTimingPointsUseDefaultBeat`, `BeforeFirstTimingPointTurnsBack`, `RotationIsAFunctionOfTime`).
5. **Shader compile on a real renderer**: headless tests use a dummy renderer that never compiles GLSL, so a shader error would only show in game. → manual step in Task 3 (launch Ritsu, apply a gradient, read the log).

---

### Task 1: Conic gradients and rotation in the colour model

**Files:**
- Modify: `client/osu.Game/Skinning/Retouches/RitsuColour.cs`
- Modify: `client/osu.Game/Skinning/Retouches/RitsuColourJsonConverter.cs`
- Modify: `client/osu.Game/Skinning/Retouches/RitsuColourLookup.cs` (`RitsuColourElements` lists)
- Modify: `client/osu.Game/Skinning/Retouches/SkinRetouches.cs` (`Clamp`)
- Test: `client/osu.Game.Tests/NonVisual/RitsuColourTest.cs`

**Interfaces:**
- Produces:
  - `enum RitsuGradientType { Linear, Radial, AlongObject, Conic }` (Conic appended, so stored names stay valid).
  - `enum RitsuRotationDrive { Beat, Speed }`.
  - `public sealed record RitsuGradientRotation(RitsuRotationDrive Drive, double Turns)` with `DEFAULT_BEAT_TURNS = 0.25`, `DEFAULT_SPEED_TURNS = 0.5`, `BEAT_TURNS = (-1, 1)`, `SPEED_TURNS = (-2, 2)`, and `RitsuGradientRotation Clamped()`.
  - `RitsuColour.Rotation` (`RitsuGradientRotation?`), `RitsuColour.Gradient(RitsuGradientType type, float angle, IReadOnlyList<Color4> stops, RitsuGradientRotation? rotation = null)`. Angle is kept for Linear and Conic; rotation is kept only for Linear and Conic and only when `Turns != 0`.
  - `internal RitsuColour WithRotation(RitsuGradientRotation? rotation)`.
  - `RitsuColourElements.GradientTypes`: shapes = Linear, Radial, Conic; slider track/border unchanged (Linear, Radial, AlongObject); trail unchanged.
  - `RitsuColourElements.RotationTypes = { Linear, Conic }` (`bool Rotates(RitsuGradientType)`).

- [ ] **Step 1: Write the failing tests** in `RitsuColourTest.cs`:

```csharp
[Test] public void ConicKeepsItsAngle()
    => Assert.That(RitsuColour.Gradient(RitsuGradientType.Conic, 45, stops2).Angle, Is.EqualTo(45));

[Test] public void RotationOnlyOnLinearAndConic()
{
    var spin = new RitsuGradientRotation(RitsuRotationDrive.Beat, 0.25);
    Assert.That(RitsuColour.Gradient(RitsuGradientType.Conic, 0, stops2, spin).Rotation, Is.EqualTo(spin));
    Assert.That(RitsuColour.Gradient(RitsuGradientType.Linear, 0, stops2, spin).Rotation, Is.EqualTo(spin));
    Assert.That(RitsuColour.Gradient(RitsuGradientType.Radial, 0, stops2, spin).Rotation, Is.Null);
    Assert.That(RitsuColour.Gradient(RitsuGradientType.Conic, 0, stops2, spin with { Turns = 0 }).Rotation, Is.Null);
}

[Test] public void RotationRoundTrips()
{
    var colour = RitsuColour.Gradient(RitsuGradientType.Conic, 30, stops3, new RitsuGradientRotation(RitsuRotationDrive.Speed, -0.5));
    string json = JsonConvert.SerializeObject(colour);
    StringAssert.Contains("\"Rotation\":{\"Drive\":\"Speed\",\"Turns\":-0.5}", json);
    Assert.That(JsonConvert.DeserializeObject<RitsuColour>(json), Is.EqualTo(colour));
}

[Test] public void InvalidRotationIsDropped()  // gradient kept, rotation gone
    => Assert.That(read("{\"Kind\":\"Gradient\",\"Type\":\"Conic\",\"Rotation\":{\"Drive\":\"Wobble\",\"Turns\":1},\"Stops\":[\"#FF0000\",\"#0000FF\"]}")!.Rotation, Is.Null);

[Test] public void RotationTurnsAreClamped()   // through SkinRetouches.Clamp, like Angle and Until
{   // Beat 3 → 1, Speed -9 → -2
}

[Test] public void EqualityIncludesRotation() { /* same stops/type/angle, different Turns → not equal */ }

[Test] public void ConicOnlyOnShapes()
{
    Assert.That(RitsuColourElements.GradientTypes(RitsuColourElement.ApproachCircle), Does.Contain(RitsuGradientType.Conic));
    Assert.That(RitsuColourElements.GradientTypes(RitsuColourElement.SliderTrack), Does.Not.Contain(RitsuGradientType.Conic));
    Assert.That(RitsuColourElements.GradientTypes(RitsuColourElement.CursorTrail), Does.Not.Contain(RitsuGradientType.Conic));
}
```

The existing old-file and hex round-trip tests must keep passing untouched.

- [ ] **Step 2: Run, expect compile failure / FAIL**

Run: `dotnet test osu.Game.Tests --filter "FullyQualifiedName~RitsuColourTest" < /dev/null`
Expected: build error on `RitsuGradientRotation` / `Conic`.

- [ ] **Step 3: Implement** the Interfaces above. JSON writes `Angle` for Linear and Conic, `Rotation` only when set (`{"Drive": name, "Turns": number}`); a rotation that does not parse (unknown drive, non-finite turns, wrong shape) is dropped and the gradient kept. `Clamp` clamps `Turns` to the drive's range; turns that clamp to 0 drop the rotation.

- [ ] **Step 4: Run, expect PASS** (same command).

- [ ] **Step 5: Commit** `feat(skin-workshop): conic gradients and rotation in the colour model`.

---

### Task 2: Rotation time, beat turns and gradient blending

**Files:**
- Create: `client/osu.Game/Skinning/Retouches/RitsuGradientMotion.cs`
- Modify: `client/osu.Game/Skinning/Retouches/RitsuColourSources.cs`
- Modify: `client/osu.Game/Screens/Play/Player.cs` (pass control points)
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopSimulation.cs` (still view's rotation clock)
- Test: `client/osu.Game.Tests/NonVisual/RitsuGradientMotionTest.cs`, `RitsuColourSourcesTest.cs`, `RitsuColourTest.cs` (test `Sources` helper gets the new members)

**Interfaces:**
- Consumes: `RitsuGradientRotation`, `RitsuColour` (Task 1).
- Produces:
  - `IRitsuColourSources.Time` (`double`, ms) and `IRitsuColourSources.ControlPoints` (`ControlPointInfo?`).
  - `RitsuColourSimulation.RotationClock` (`IClock?`, init-only): when set, `GameplayColourSources.Time` reads it instead of the gameplay clock.
  - `GameplayColourSources(Func<double> time, double firstStart, double lastEnd, ScoreProcessor scoreProcessor, RitsuColourSimulation? simulation, ControlPointInfo? controlPoints = null)`.
  - `static class RitsuGradientMotion`:
    - `double Beats(double time, ControlPointInfo? controlPoints)` — beats elapsed since time 0: sum over timing points of `(segmentEnd - segmentStart) / BeatLength`; before the first timing point use its beat length (negative beats before 0 and before the first point are allowed); without timing points use `TimingControlPoint.DEFAULT.BeatLength`.
    - `double Turns(RitsuGradientRotation? rotation, IRitsuColourSources? sources)` — 0 without rotation or sources; Beat: `Beats(sources.Time, sources.ControlPoints) * Turns`; Speed: `sources.Time / 1000 * Turns`.
    - `RitsuColour Blend(RitsuColour from, RitsuColour to, float amount)` — for the cursor's press fade (spec "Calls made"): when neither is dynamic and both have the same stop count, or one is fixed, the result is a gradient of `to`'s type, angle and rotation whose stops are the stop-wise lerp (a fixed colour counts as all stops equal); otherwise `from` below 0.5 and `to` from 0.5. `amount` is clamped to 0–1; at 0 returns `from`, at 1 returns `to` (same instances).

- [ ] **Step 1: Write the failing tests** (`RitsuGradientMotionTest`):

```csharp
[Test] public void BeatFollowsTimingPoints()
{   // timing points: 0 ms beat 500, 1000 ms beat 250
    Assert.That(RitsuGradientMotion.Beats(1000, cp), Is.EqualTo(2).Within(1e-9));
    Assert.That(RitsuGradientMotion.Beats(1500, cp), Is.EqualTo(4).Within(1e-9));
}
[Test] public void NoTimingPointsUseDefaultBeat()
    => Assert.That(RitsuGradientMotion.Beats(TimingControlPoint.DEFAULT.BeatLength * 3, new ControlPointInfo()), Is.EqualTo(3).Within(1e-9));
[Test] public void BeforeFirstTimingPointTurnsBack()   // first point at 1000 ms, beat 500 → Beats(0) == -2
[Test] public void SpeedIsPerSecond()                   // Speed 0.5, Time 3000 → Turns 1.5
[Test] public void BeatTurns()                          // Beat 0.25 at Beats == 4 → 1
[Test] public void RotationIsAFunctionOfTime()          // Turns at 2000, then 500, then 2000 again: first and last equal
[Test] public void NoRotationWithoutSources()           // Turns(rotation, null) == 0
[Test] public void BlendSameStopCountLerps()            // red→blue vs blue→red at 0.5: both stops (0.5, 0, 0.5)
[Test] public void BlendFixedToGradientLerps()          // Fixed white → gradient(red, blue) at 0.5: stops (1, .5, .5) and (.5, .5, 1)
[Test] public void BlendDifferentCountsSwitchesAtHalf() // 2 stops → 3 stops: 0.49 → from, 0.5 → to
```

In `RitsuColourSourcesTest`: `RotationClockReplacesGameplayTime` — with `new RitsuColourSimulation { AppliesAtZero = true, RotationClock = new StopwatchClock { ... } }` set to 4200 while `time` is 0, `Time == 4200`; without a rotation clock `Time == time`.

- [ ] **Step 2: Run, expect FAIL** (`--filter "FullyQualifiedName~RitsuGradientMotion|FullyQualifiedName~RitsuColourSources|FullyQualifiedName~RitsuColourTest"`).

- [ ] **Step 3: Implement.** `Player` passes `playableBeatmap.ControlPointInfo`. `WorkshopSimulation.CreateChildDependencies` gives the still simulation `RotationClock = Clock` (the workshop's running clock), so a rotating gradient turns in the enlarged view while its frame is held. Test doubles implementing `IRitsuColourSources` get `Time` and `ControlPoints`.

- [ ] **Step 4: Run, expect PASS.**

- [ ] **Step 5: Commit** `feat(skin-workshop): gradient rotation by beat or speed, and gradient blending`.

---

### Task 3: Sprite shader hook, gradient shader and `RitsuGradientEffect`

**Files:**
- Modify (framework): `toriirefresh-framework/osu.Framework/Graphics/Sprites/Sprite.cs`, `Sprites/SpriteDrawNode.cs`, `Animations/TextureAnimation.cs`; create `Sprites/ISpriteShaderEffect.cs`; regenerate `patches/framework-offline.patch`.
- Create: `client/osu.Game/Shaders/sh_RitsuGradientTexture.fs`; add `<EmbeddedResource Include="Shaders\sh_RitsuGradientTexture.fs" />` to `client/osu.Game/osu.Game.csproj`.
- Create: `client/osu.Game/Skinning/Retouches/RitsuGradientEffect.cs`
- Test: `client/osu.Game.Tests/NonVisual/RitsuGradientEffectTest.cs`

**Interfaces:**
- Consumes: `RitsuGradientMotion.Turns`, `RitsuColour` (Tasks 1–2).
- Produces (framework, every addition commented `Ritsu:`):

```csharp
namespace osu.Framework.Graphics.Sprites
{
    /// Replaces a sprite's texture shader and binds extra uniforms. A sprite disposes its effect when it is disposed.
    public interface ISpriteShaderEffect
    {
        IShader Shader { get; }
        /// True while the uniforms change every frame (the sprite then invalidates its draw node in Update).
        bool Animated { get; }
        /// Update thread, from SpriteDrawNode.ApplyState: a snapshot of the uniforms for this draw.
        object CaptureState(Sprite sprite);
        /// Draw thread, from SpriteDrawNode.BindUniformResources.
        void Bind(object state, IShader shader, IRenderer renderer);
    }
}
// Sprite: public ISpriteShaderEffect? ShaderEffect { get; set; }  (setter invalidates DrawNode; null restores TextureShader)
// TextureAnimation: public ISpriteShaderEffect? ShaderEffect { get; set; }  (forwards to its sprite, kept across frames)
```

- Produces (game):
  - `public sealed class RitsuGradientEffect : ISpriteShaderEffect, IDisposable` — `RitsuGradientEffect(ShaderManager shaders, RitsuColour gradient, IRitsuColourSources? sources)`; `RitsuColour Gradient { get; set; }` (the cursor's blend changes it each frame); `Animated` = `Gradient.Rotation != null && sources != null`.
  - `internal readonly record struct RitsuGradientUniforms` (std140, `[StructLayout(Sequential, Pack = 1)]`): eight `UniformVector4` stops (premultiplied, unused slots repeat the last stop), `UniformInt StopCount`, `UniformInt Type` (Linear 0, Radial 1, Conic 2), `UniformFloat Angle` (radians), `UniformVector2 Size` (the sprite's draw size), padding as std140 needs.
  - `internal static RitsuGradientUniforms RitsuGradientEffect.Uniforms(RitsuColour gradient, Vector2 size, float screenRotationDegrees, double turns)` — `Angle = radians(gradient.Angle + 360 * turns - screenRotationDegrees)` for Linear (screen-fixed) and `radians(gradient.Angle + 360 * turns)` for Conic (turns with the object; a circle's image is upright anyway); Radial ignores angle.
  - `CaptureState` reads `screenRotationDegrees` from the sprite's `ScreenSpaceDrawQuad` (`atan2` of TopRight − TopLeft) and `turns` from `RitsuGradientMotion.Turns(Gradient.Rotation, sources)`.
  - `static void RitsuGradientEffect.Apply(Drawable target, RitsuGradientEffect? effect)` — sets `ShaderEffect` on a `Sprite` or `TextureAnimation` (other types: no-op); disposes the effect it replaces.

**Shader** `sh_RitsuGradientTexture.fs`, a copy of `sh_Texture.fs`'s sampling plus the block `m_RitsuGradientParameters`. Algorithm (with `q = (p - 0.5) * size`, `p` = position within `v_TexRect`, `hw = size / 2`):
- Linear: `d = (cos a, sin a)`; `t = 0.5 + 0.5 * dot(q, d) / (abs(d.x) * hw.x + abs(d.y) * hw.y)`.
- Radial: `t = length(q) / min(hw.x, hw.y)`, clamped to 1.
- Conic: `t = fract(atan(q.y, q.x) / (2π) - a / (2π))`, and the stops loop: `N` stops spread over the turn, the last blending back into the first (no seam while it rotates).
- Linear/Radial: `N` stops evenly over 0–1. Output `getRoundedColor(texel * gradientAt(t), wrappedCoord)` — the vertex colour (alpha fades) still applies.

- [ ] **Step 1: Write the failing tests** (`RitsuGradientEffectTest`):

```csharp
[Test] public void UniformsCarryStops()       // 3 stops → StopCount 3, slots 3..7 equal stop 2, premultiplied (stop with A=0.5 → RGB halved)
[Test] public void LinearFollowsTheScreen()   // Angle 90, turns 0.25, screen rotation 30 → Angle == radians(150)
[Test] public void ConicTurnsWithRotation()   // Angle 0, turns 0.5 → radians(180), screen rotation ignored
[Test] public void AnimatedOnlyWhenRotatingWithSources()
[Test] public void ApplyReplacesAndDisposes() // Apply(sprite, a); Apply(sprite, b) → a disposed, sprite.ShaderEffect == b; Apply(sprite, null) → null
[Test] public void ApplyReachesAnimationSprite() // TextureAnimation with 2 frames: ShaderEffect set before frames are added stays set
```

- [ ] **Step 2: Run, expect FAIL** (`--filter "FullyQualifiedName~RitsuGradientEffect"`).
- [ ] **Step 3: Implement** the framework hook, the shader, the effect and the csproj entry; regenerate `patches/framework-offline.patch` and check `pwsh -NoProfile -File ./Bootstrap.ps1` still reports the patch applied.
- [ ] **Step 4: Run, expect PASS**, plus `pwsh -NoProfile -File ./Verify.ps1` → "Verified: build and offline checks."
- [ ] **Step 5: Shader check on a real renderer** (Review Focus 5): launch Ritsu (run skill), apply a conic rotating gradient to the approach circle in the workshop, and confirm the log has no shader compile error and the enlarged view draws it. Note the result in the ledger; this is not Nathan's visual check.
- [ ] **Step 6: Commit** `feat(skin-workshop): gradient shader for images` (framework patch, shader, effect, tests).

---

### Task 4: Gradients on the elements

**Files:**
- Modify: `client/osu.Game/Skinning/LegacyKiaiFlashingDrawable.cs` (`ShaderEffect` forwards to the main and flashing drawables)
- Modify: `client/osu.Game.Rulesets.Osu/Skinning/Legacy/LegacyMainCirclePiece.cs` (hit circles, slider heads and tails)
- Modify: `LegacyApproachCircle.cs`, `Default/DefaultApproachCircle.cs`, `LegacySliderBall.cs`, `LegacyOldStyleSpinner.cs`, `LegacyCursor.cs`, `UI/Cursor/SkinnableCursor.cs`
- Modify: `client/osu.Game/Skinning/Retouches/RitsuColourLookup.cs` — `RitsuColour? GradientIfShown(RitsuColour? colour, Color4? shown)` (`IfShown` and `Kind == Gradient`).
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopPreview.cs`

**Interfaces:**
- Consumes: `RitsuGradientEffect`, `RitsuGradientEffect.Apply`, `RitsuGradientMotion.Blend`, `GradientIfShown`.
- Rule for every element: where the code today sets a sprite's `Colour` from a retouched colour, a gradient that is shown sets `Colour` to white (keeping the alpha it had) and applies a `RitsuGradientEffect`; any other colour applies `null` and sets the colour as today. Legacy hit circle overlays stay untinted, as the skin draws them; the kiai flash takes the same gradient.
- Cursor: `SkinnableCursor` keeps `TintSource` / `PressedSource`; when either is a gradient, the press and release fades drive one effect whose `Gradient` is `RitsuGradientMotion.Blend(from, to, progress)` over `pressed_colour_duration` / `released_colour_duration`, instead of `FadeColour`.

- [ ] **Step 1: Write the failing tests** (enlarged view, Classic skin, like part 1's Dynamic* tests):

```csharp
[Test] public void GradientComboColourOnCircle()     // combo colour conic → hit circle sprite: ShaderEffect is RitsuGradientEffect with that gradient, Colour white
[Test] public void GradientOnApproachCircle()
[Test] public void GradientOnSliderBall()            // AllowSliderBallTint "0" as in part 1
[Test] public void AnimatedBallKeepsGradient()       // test skin with sliderb0, sliderb1: effect still set after the animation changes frame
[Test] public void GradientCursorFadesOnPress()      // tint red→blue, pressed blue→red: after press + 100 ms effect.Gradient == pressed
[Test] public void FixedAfterGradientDropsEffect()   // switch to fixed: ShaderEffect null, Colour == fixed
[Test] public void PooledCircleDropsGradient()       // combo 0 gradient, combo 1 fixed: the circle of combo 1 has no effect
[Test] public void BeatmapColoursWinOverGradient()   // beatmap with its own combo colours: no effect on its circles
```

The spinner background is drawn only by old-style Legacy spinners, which no test skin reaches (as in part 1): it is listed for Nathan's check.

- [ ] **Step 2: Run, expect FAIL** (`--filter "FullyQualifiedName~TestSceneWorkshopPreview"`).
- [ ] **Step 3: Implement** the rule on each element.
- [ ] **Step 4: Run the workshop suite** (part 1's filter) and the osu! ruleset filter `Cursor|Slider|HitCircle|Approach|LegacySkin`; expect all workshop tests to pass and the same 57 pre-existing ruleset failures.
- [ ] **Step 5: Commit** `feat(skin-workshop): gradients on circles, approach circles, cursor, slider ball and spinner`.

---

### Task 5: Picker — conic and rotation controls

Can run in parallel with Tasks 2–4 once Task 1 is committed (only touches the picker and its tests).

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopColourPicker.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneSkinWorkshop.cs` (picker tests)

**Interfaces:**
- Consumes: `RitsuColourElements.GradientTypes`, `RitsuColourElements.Rotates`, `RitsuGradientRotation` ranges and defaults, `RitsuColour.WithRotation` (Task 1).
- UI (Ritsu UI skill): the type dropdown lists "Conic" where offered; the **Angle** slider shows for Linear and Conic; a **Rotation** dropdown (None, With the beat, Free speed) shows for Linear and Conic; its slider reads **Turns per beat** (−1 to 1, step 0.05, default 0.25) or **Turns per second** (−2 to 2, step 0.05, default 0.5). Switching drive resets turns to that drive's default. Clicking a stop of a gradient does not move Simulate (it only follows dynamic colours).

- [ ] **Step 1: Write the failing tests:**

```csharp
[Test] public void ConicOfferedOnShapesOnly()        // approach circle row lists Conic; slider track row does not
[Test] public void RotationControlsFollowType()      // Linear/Conic: rotation shown; Radial: hidden and draft rotation null
[Test] public void RotationDriveWritesTheDraft()     // pick "With the beat" → draft Rotation == (Beat, 0.25); "Free speed" → (Speed, 0.5); slider → 1.5 turns/s stored
[Test] public void GradientStopClickLeavesSimulate() // Simulate at 0.3 stays 0.3 after clicking a gradient stop
```

- [ ] **Step 2: Run, expect FAIL.** **Step 3: Implement.** **Step 4: Run, expect PASS.**
- [ ] **Step 5: Show Nathan a screenshot of the picker** with Conic and rotation before calling the layout final (spec "Left to the builder").
- [ ] **Step 6: Commit** `feat(skin-workshop): conic type and rotation in the colour picker`.

---

### Task 6: Docs

**Files:** `GUIDE.md`, `CHANGELOG.md` (changelog-versioning skill), `ROADMAP.md`, `VALIDATION.md`, spec status line.

- [ ] **Step 1:** GUIDE: gradients now drawn on images (types, conic, rotation by beat or speed); slider track, border and trail still show their first colour until part 3. CHANGELOG: replace "drawn in its first colour for now" with what part 2 draws. ROADMAP: part 2 on the branch, awaiting Nathan's check. VALIDATION: a new "colours, part 2" section with the commands and counts actually run, the shader check from Task 3 step 5, and what is not confirmed (the look of each type on each element, the spinner background, cost on a dense map).
- [ ] **Step 2:** Run the workshop suite and `Verify.ps1` once more; record the counts in VALIDATION.
- [ ] **Step 3: Commit** `docs(skin-workshop): colours part 2`.
