# Recolour inventory: how recolouring works today in the skin workshop

Read-only inventory (task 18). No source was edited, built or tested. Paths are relative to `C:/Users/natha/ritsu/`. Line numbers refer to the working tree as read on 2026-12-11 (HEAD `f994ecbe22`, with uncommitted changes from others that were not inspected).

Tags: `verified:` gives the command or file:line that shows the fact. `belief: check` marks an inference that was not run.

## 1. Data model

### RitsuColour

- `client/osu.Game/Skinning/Retouches/RitsuColour.cs`
  - `RitsuColourKind` enum: `Fixed`, `Gradient`, `Dynamic` (line 155-161). `Dynamic` is kept for older files and drawn with its first stop. verified: RitsuColour.cs:159-160.
  - `RitsuColour` fields: `Kind`, `Stops` (2 to 8, `MIN_STOPS`/`MAX_STOPS` at lines 17-18), `Type`, `Angle`, `Source`, `Until`, `Rotation` (nullable), `Rest` = `Stops[0]` (lines 25-35).
  - Constructors/factories: `Fixed(Color4)` line 49, `Gradient(type, angle, stops, rotation?)` line 51, `Dynamic(...)` line 60. `Rotation` is dropped for types without an angle (`keptRotation`, lines 57-58). verified: RitsuColour.cs:49-58.
  - `RitsuGradientType`: `Linear`, `Radial`, `AlongObject`, `Conic` (lines 163-171). `RitsuColourSource`: `Progression`, `Accuracy`, `Misses` (lines 173-178).
  - `TryParseHex` line 71, implicit string-to-colour operator line 83.
  - `Equals` includes `Rotation` and compares stops by hex (lines 118-134).
- `RitsuGradientRotation` and `RitsuRotationDrive` live in `client/osu.Game/Skinning/Retouches/RitsuGradientRotation.cs` (not read in full; referenced by the converter at `RitsuColourJsonConverter.cs:103-126`).

### RitsuColourLookup

- `client/osu.Game/Skinning/Retouches/RitsuColourLookup.cs`
  - `RitsuColourElement` enum (lines 11-26): `Combo`, `ApproachCircle`, `CursorTint`, `CursorPressed`, `CursorTrail`, `SliderTrack`, `SliderBorder`, `SliderBall`, `SpinnerBackground`, `Judgement300`, `Judgement100`, `Judgement50`, `JudgementMiss`.
  - `readonly record struct RitsuColourLookup(RitsuColourElement Element, int ComboIndex = 0)` line 32. This is the lookup key for `ISkin.GetConfig`.
  - `RitsuColourElements` (lines 34-83): allowed gradient types per element in `GradientTypes` (lines 44-50), `Rotates` (line 63), `IfShown` (line 69, colour equals the skin's `Color4` answer by packed bytes), `GradientIfShown` (line 77), `GetRitsuColour(this ISkin, element, comboIndex)` (lines 81-82).
- `SkinRetouchResolver.cs:118-137` maps each `RitsuColourElement` to a `SkinRetouches` field and answers `RitsuColourLookup` with the whole `RitsuColour`. `Color4` lookups of the same elements answer the first stop. verified: SkinRetouchResolver.cs:118-137 and RitsuColourLookup.cs:28-31 (doc comment).

### Where a recolour is saved

- Skin version: `client/osu.Game/Skinning/Retouches/SkinRetouchStore.cs`
  - Storage directory `ritsu/skins`, file `{skinId}/retouches.json` (lines 21, 25, 48). Written with `LocalDurableFile.WriteText` and Newtonsoft `Formatting.Indented` (lines 47-52). verified: SkinRetouchStore.cs:21,25,48-52.
  - Load rejects `Version > CURRENT_VERSION` (throws, then empty retouches are returned and the file is kept). verified: SkinRetouchStore.cs:31-32, 39-44; test `FutureVersionLoadsEmptyAndIsKept` (see section 4).
- Data class: `client/osu.Game/Skinning/Retouches/SkinRetouches.cs`
  - `CURRENT_VERSION = 1` (line 12), `Version` (line 14).
  - JSON property names (property names are the JSON keys, default Newtonsoft naming):
    - `ComboColours` (`List<RitsuColour>`, line 15)
    - `SliderTrack`, `SliderBorder`, `SliderBall`, `SpinnerBackground`, `CursorTint`, `CursorPressedColour`, `CursorTrailColour`, `ApproachCircleColour` (all `RitsuColour?`, lines 16-22, 36)
    - `Judgement300Colour`, `Judgement100Colour`, `Judgement50Colour`, `JudgementMissColour` (`RitsuColour?`, lines 39-42)
    - Plain values: `HealthBarColour`, `ScoreFontColour`, `ComboFontColour` (strings, lines 23-25), `CursorScale`, `CursorTrailLength`, `CursorTrailDensity`, `CursorTrailWidth`, `CursorPressedScale`, `CircleScale`, `SliderScale`, `SliderThickness`, `SliderBorderWidth`, `ApproachCircleScale`, `SpinnerScale` (`float?`), `CursorTrailEnabled`, `ShowHitCircleNumbers`, `ShowApproachCircles`, `ShowHitLighting`, `ShowFollowPoints`, `ShowKiaiFlash` (`bool?`), lines 26-49.
    - `Images`, `Samples`, `Config` (dictionaries, lines 50-57).
  - `Clamp()` lines 81-110 (colours clamped by `clampColour`/`clampStillColour`, lines 157-181; judgement colours use `clampStillColour`, which removes rotation). verified: SkinRetouches.cs:81-110, 157-160.
  - `IsEmpty` is a hand-written list of fields (lines 60-69). `Clone()` uses `MemberwiseClone` then deep-copies lists and dictionaries (lines 71-79). belief: check that `IsEmpty` lists every field (the judgement fields at line 68 were seen, the full list was not compared against the property list).
- Converter for `RitsuColour` JSON: `client/osu.Game/Skinning/Retouches/RitsuColourJsonConverter.cs`
  - A `Fixed` colour is written as a bare hex string (`WriteJson` lines 81-85, `ReadJson` line 28-29). A bare string is parsed with `TryParseHex`.
  - A gradient object: `Kind` (`"Gradient"`), `Type`, `Angle` (only for Linear and Conic, line 96-97), `Rotation` (`{ "Drive", "Turns" }`, lines 99-106), `Stops` (array of hex strings, line 116).
  - A dynamic object: `Kind` (`"Dynamic"`), `Source`, `Until` (omitted for `Progression`, lines 110-113), `Stops`.
  - Reading: `ReadJson` lines 15-71. Invalid stops count or hex, or an unknown `Kind`, returns null (the colour is dropped). An unreadable `Rotation` is dropped and the gradient is kept (lines 55-56, `readRotation` lines 120-127).
- Interface set: `client/osu.Game/Skinning/Interfaces/RitsuInterfaceSet.cs` (fields `FormatVersion`, `ID`, `Name`, `Gameplay`, `PlayMenuStart`, `PlayMenu`, `Results`, `DefaultResultsOrder`, `IsBuiltIn`; lines 15-44) has no `RitsuColour` or `SkinRetouches` field. My search for `RitsuColour|SkinRetouches|retouch` over `client/osu.Game/Skinning/Interfaces` and `client/osu.Game/Screens/InterfaceWorkshop` did not match anything except `RitsuPieceSkin.cs` (see below). The interface set's colour is a different thing, described next.
- Interface pieces: `client/osu.Game/Skinning/Interfaces/RitsuPieceSkin.cs`
  - Copied font or health bar pieces keep their colour in the piece's `skin.ini` under key `RitsuColour` (`COLOUR_KEY` line 54, written line 48 from `retouches.HealthBarColour`/`ScoreFontColour`/`ComboFontColour`, which are hex strings). verified: RitsuPieceSkin.cs:37-48, 54.
  - `GetConfig` answers `HealthBarColour`, `ScoreFontColour`, `ComboFontColour` from that key, defaulting to white (lines 58-70). verified: RitsuPieceSkin.cs:58-70.
- Interface component tint: `client/osu.Game/Skinning/Interfaces/RitsuMainComponent.cs:48-50` defines `[SettingSource("Tint", ...)] BindableColour4 Tint` (default white, a plain `Colour4`, not a `RitsuColour`). It is applied in `RitsuMainComponent.cs:141` as `driven.Style(Opacity.Value, Tint.Value)`. belief: check how `SettingSource` values are persisted for interface components (not traced).

### Which UI edits it

- Skin Workshop (Retouches): `client/osu.Game/Screens/SkinWorkshop/`
  - `WorkshopColourRow` (`WorkshopSettingRow.cs:467-505`) edits a `RitsuColour` through `Func<SkinRetouches, RitsuColour?>` and `Action<SkinRetouches, RitsuColour?>`. It is created by `WorkshopSettingsPanel.cs:437` (`new WorkshopColourRow(name, caption, element, get, set, edit, skinValue)`). `WorkshopColourControl` shows the first stop and a strip of stops (`WorkshopSettingRow.cs:~430-466`, `SetColour` method).
  - Draft/saved state: `SkinWorkshopScreen.cs:53` (`Draft`), `:155` (`lastSaved`).
- Interface Workshop: `client/osu.Game/Screens/InterfaceWorkshop/` contains no `RitsuColour`, `SkinRetouches` or `retouch` reference (search did not match, see above). belief: check whether the Interface Workshop's colour tint is edited through `SettingSource` UI (not traced).

## 2. Fixed-colour path

A fixed retouch is a single `Color4` (`RitsuColour.Rest`). Each drawable multiplies it into its own `Colour` (osuTK colour, which the framework multiplies into the texture through `v_Colour * texel` in the shader, see section 3).

- Circles and approach circles
  - `client/osu.Game.Rulesets.Osu/Skinning/Default/DefaultApproachCircle.cs:43-70`: `Colour = gradient != null ? Color4.White : retouchColour ?? accent`, with `retouchColour` from `RitsuSkinSetting.ApproachCircleColour` (`Color4`) (line 43-45 and 70).
  - `client/osu.Game.Rulesets.Osu/Skinning/Legacy/LegacyApproachCircle.cs:95-132`: same pattern.
  - `client/osu.Game.Rulesets.Osu/Skinning/Legacy/LegacyMainCirclePiece.cs:426-460`: `CircleSprite.Colour = DisallowZeroAlpha(objectColour)` (objectColour = accent, or white for a gradient). Judged colour: `OverlaySprite.Colour = colour.Rest` when fixed, `Color4.White` for gradients (lines ~450-455, `updateJudgementColour`).
- Judgement colours
  - `client/osu.Game/Rulesets/Objects/Drawables/DrawableHitObject.cs:601-640`: `GetJudgementColour` (virtual, returns null by default). On a result, `judgementColour` is set, then `UpdateComboColour` sets `AccentColour.Value = judged.Rest` (fixed) or `ComboGradient` (gradient). verified: DrawableHitObject.cs:601-640.
  - `client/osu.Game.Rulesets.Osu/Objects/Drawables/DrawableOsuHitObject.cs:66-67` resolves the element through `CurrentSkin?.GetRitsuColour(element)`.
- Combo colours: `IHasComboInformation.cs:77` (`GetRitsuComboColour`), `PalpableCatchHitObject.cs:55` (catch).
- Slider track and border: `client/osu.Game.Rulesets.Osu/Skinning/Legacy/LegacySliderBody.cs:29-33`; the track's fixed colour is `GetRetouchedTrackColour` (line 38, `colour.Opacity(0.7f)`).
- Spinner background: `LegacyOldStyleSpinner.cs:47` and `:99`.
- Slider ball: `LegacySliderBall.cs:53` and `:81`.
- Cursor: `client/osu.Game.Rulesets.Osu/Skinning/Legacy/LegacyCursor.cs:43-44`, `Argon/ArgonCursor.cs:89-90` (`TintSource`, `PressedSource`).
- Cursor trail: `client/osu.Game.Rulesets.Osu/UI/Cursor/CursorTrail.cs:173-181`. A fixed trail colour sets `Colour = trailColour.Value` and `recolour = true`, which selects the recolour shader (see section 3). verified: CursorTrail.cs:173-181, 349.
- Skin-config colour lookups (`Color4`) for the legacy values: `SkinRetouchResolver.cs:146-160` region (`SkinCustomColourLookup`, lines 134-151) answers `Color4` through `answerColour`.

Multiplication is therefore done by the drawable `Colour` property and then by the shader's `v_Colour * texel` (`sh_Masking.h:64-68`, see section 3). belief: check that no other multiply happens in the framework drawing path for these sprites (not traced beyond the shader).

## 3. Gradient path

### C# side

- `client/osu.Game/Skinning/Retouches/RitsuGradientEffect.cs`
  - `SHADER = @"RitsuGradientTexture"` (line 24). `Create` loads `shaders.Load(VertexShaderDescriptor.TEXTURE_2, SHADER)` (lines 37-39). `VertexShaderDescriptor.TEXTURE_2 = "Texture2D"` (framework `osu.Framework/Graphics/Shaders/ShaderManager.cs:154`).
  - `Show` (lines 93-106) applies the effect to a `Sprite`, `SpriteIcon` or `TextureAnimation` (`EffectOf`/`Apply`, lines 109-134). It is a no-op if the same gradient is already shown.
  - `Uniforms` (lines 140-176). Type codes: Radial 1, Conic 2, AlongObject 3, others (Linear) 0 (lines 162-169). Angle: Linear uses `Angle + 360 * turns - screenRotation`, Conic uses `Angle + 360 * turns`, radians `% 360` (lines 149-154, 170).
  - Uniform block: `RitsuGradientUniforms` (lines 186-206), bound as `m_RitsuGradientParameters` (line 86). Stops are premultiplied by alpha (`stopAt`, lines 178-183).
- `RitsuPathGradientEffect.cs` loads `RitsuGradientPath`-style shader for slider paths (`RitsuPathGradientEffect.cs:36` loads `SHADER`); not analysed further.
- Triangles: `sh_RitsuGradientTriangle.vs` and `sh_RitsuGradientTriangle.fs` exist in `client/osu.Game/Shaders/` (`osu.Game.csproj:69-70`). Not analysed in this task.

### Shader files

Embedded in `client/osu.Game/osu.Game.csproj:66-70`:
`Shaders\sh_RitsuRecolourTexture.fs`, `Shaders\sh_RitsuGradientTexture.fs`, `Shaders\sh_RitsuGradientPath.fs`, `Shaders\sh_RitsuGradientTriangle.vs`, `Shaders\sh_RitsuGradientTriangle.fs`.

The fragment shader's own vertex stage is the framework's `sh_Texture2D.vs` (resolved from `Texture2D` by `ShaderManager.ensureValidName`, `ShaderManager.cs:~95-110`). The vertex shader passes `v_Colour`, `v_TexCoord`, `v_TexRect`, `v_BlendRange` (`toriirefresh-framework/osu.Framework/Resources/Shaders/sh_Texture2D.vs`, read in full).

Framework includes used by the Ritsu fragment shader (all in `toriirefresh-framework/osu.Framework/Resources/Shaders/`): `sh_Utils.h`, `sh_Masking.h` (`getRoundedColor`, lines 64-68 and below), `sh_TextureWrapping.h` (`wrappedSampler`, lines 23-30). `sh_Texture.fs` (framework, read in full) has the same include set and returns `getRoundedColor(wrappedSampler(...), wrappedCoord)` with no tint.

### Fragment shader (verbatim, `client/osu.Game/Shaders/sh_RitsuGradientTexture.fs`)

Lines 40-47 (`gradientAt`):

```glsl
lowp vec4 gradientAt(highp float t, bool loops)
{
    int count = max(g_StopCount, 1);
    highp float position = loops ? fract(t) * float(count) : clamp(t, 0.0, 1.0) * float(count - 1);
    int index = min(int(floor(position)), count - 1);
    int next = loops ? (index + 1) % count : min(index + 1, count - 1);
    return mix(g_Stops[index], g_Stops[next], position - floor(position));
}
```

Lines 49-77 (`main`):

```glsl
void main(void)
{
    highp vec2 resolution = v_TexRect.zw - v_TexRect.xy;
    highp vec2 relative = g_FrameOffset + (v_TexCoord - v_TexRect.xy) / resolution * g_FrameScale;
    highp vec2 extent = max(g_Size * 0.5, vec2(1e-4));
    highp vec2 q = (relative - 0.5) * g_Size;

    highp float t;

    if (g_Type == 1)
    {
        t = length(q) / min(extent.x, extent.y);
    }
    else if (g_Type == 2)
    {
        t = (atan(q.y, q.x) - g_Angle) / RITSU_TAU;
    }
    else
    {
        highp vec2 direction = vec2(cos(g_Angle), sin(g_Angle));
        t = 0.5 + 0.5 * dot(q, direction) / max(abs(direction.x) * extent.x + abs(direction.y) * extent.y, 1e-4);
    }

    highp vec2 wrappedCoord = wrap(v_TexCoord, v_TexRect);
    lowp vec4 texel = wrappedSampler(wrappedCoord, v_TexRect, m_Texture, m_Sampler, -0.9);

    lowp vec4 tint = gradientAt(t, g_Type == 2);
    o_Colour = g_TintBorder != 0 ? getRoundedColor(texel, wrappedCoord) * tint : getRoundedColor(texel * tint, wrappedCoord);
}
```

What it does with the texture colour (verified from the code above):

- The texture's colour is sampled (`texel`, RGBA) and then multiplied by `tint` (RGBA, from the gradient at `t`). That is a per-channel multiply, including alpha. Nothing reads luminance, nothing replaces hue.
- Without `g_TintBorder`: `getRoundedColor(texel * tint, ...)` multiplies by the vertex colour `v_Colour` (through `getRoundedColor`, see `sh_Masking.h:64-68`, which returns `v_Colour * texel` when not masking; the masked path is not read in full). So the sprite's own pixels are tinted, and dark or coloured parts of the texture stay dark or keep their hue multiplied by the stop.
- With `g_TintBorder`: the texel is kept, the gradient is multiplied after the masking (`getRoundedColor(texel, ...) * tint`). This is used for cursor rings.
- Alpha is multiplied too (the stops are premultiplied, `RitsuGradientEffect.cs:178-183`), so transparent texture pixels stay transparent.
- Consequence (inference from the multiply): a texture whose pixels are not white is not reproduced in the chosen colour; each channel is the texture channel times the stop channel. belief: check on real assets.

### Renderer loading (framework)

- Shader names: `ShaderManager.Load(vertex, fragment)` (`toriirefresh-framework/osu.Framework/Graphics/Shaders/ShaderManager.cs:37-49`). `ensureValidName` adds the `sh_` prefix and `.vs`/`.fs` (lines 82-98, `getFileEnding` at 101-112). So `RitsuGradientTexture` resolves to `sh_RitsuGradientTexture.fs`, and the shader is cached by `(vertex, fragment)`.
- The part bytes come from `IResourceStore<byte[]>` (`GetRawData`, line 80 range). The game store is the embedded resource set above.
- Renderer creation: `renderer.CreateShaderPart` and `renderer.CreateShader` (`ShaderManager.cs:44-48` and `:121-127`).
- OpenGL: `GLRenderer.CreateShaderPart` (`GLRenderer.cs:394`) makes a `GLShaderPart`. The part prepends `Internal/sh_Compatibility.h` and `Internal/sh_GlobalUniforms.h`, resolves `#include`s from the store, and handles `#version` (`GLShaderPart.cs:79-119`). `GLShader.cs:58` cross-compiles SPIR-V with `CrossCompileTarget.ESSL` on embedded and `GLSL` otherwise. `GLShaderPart.Compile` runs at `GLShader.cs:135-136`.
- Veldrid: `VeldridRenderer.CreateShaderPart` (`VeldridRenderer.cs:295-296`), `VeldridShader.cs:129-148` picks `CrossCompileTarget` per surface type: `MSL` for Metal, `HLSL` for Direct3D 11, `ESSL` on mobile, `GLSL` otherwise.
- Both go through `ShaderCompilationStore.CompileVertexFragment` (`ShaderCompilationStore.cs:26-41`, `SpirvCompilation.CompileVertexFragment`).
- belief: check that the GL path applies the same compile to the Ritsu fragment shader (the same code path is used for all shaders; no Ritsu-specific renderer branch was found, per the search below).

Ritsu-specific renderer code search: my search for `Ritsu|ritsu` over `toriirefresh-framework/osu.Framework/Graphics/OpenGL/Shaders` and `.../Graphics/Veldrid/Shaders` did not match (the search was run as a grep of `Ritsu` and `ritsu` in those two directories; the output was empty).

Note (not analysed): the Ritsu gradient fragment shader declares its texture and sampler in `set = 1` (`binding 0` and `1`), while `sh_Texture.fs` uses `set = 0`. belief: check whether this is required by the framework's set layout or only by the Ritsu shader.

### Recolour shader (already exists)

`client/osu.Game/Shaders/sh_RitsuRecolourTexture.fs` (read in full):

```glsl
void main(void)
{
    vec2 wrappedCoord = wrap(v_TexCoord, v_TexRect);
    vec4 texel = wrappedSampler(wrappedCoord, v_TexRect, m_Texture, m_Sampler, -0.9);

    // Textures are premultiplied: the brightest channel keeps the texture's light and shape without its hue.
    texel.rgb = vec3(max(texel.r, max(texel.g, texel.b)));

    o_Colour = getRoundedColor(texel, wrappedCoord);
}
```

- It takes `max(r, g, b)` as brightness (HSV value, not Rec.601 or Rec.709 luminance), keeps alpha, and then `getRoundedColor` multiplies by `v_Colour`. So the vertex colour (the chosen fixed colour) replaces the hue and is scaled by the brightness. This is a luminance-first recolour that already exists, but only for the cursor trail.
- It is loaded in `client/osu.Game.Rulesets.Osu/UI/Cursor/CursorTrail.cs:112-113` as `shaders.Load(@"CursorTrail", @"RitsuRecolourTexture")`, and selected when `recolour` is true (`CursorTrail.cs:349`, `shader = Source.recolour ? Source.recolourShader : Source.shader`). Whether `recolour` is set: `recolour = Gradient is not null || trailColour.HasValue` (`CursorTrail.cs:176`).
- My search for `RitsuRecolourTexture|RitsuRecolour|RecolourTexture` over `client` (grep) matched only `CursorTrail.cs:113` and the csproj entry (`osu.Game.csproj:66`).
- The vertex shader used with it is `CursorTrail` (the `.vs` for CursorTrail is not read here).

## 4. Tests that already cover recolouring

No test was run. Names are from `grep -n "public void\|class "`.

NonVisual (`client/osu.Game.Tests/NonVisual/`):

- `RitsuColourTest` (`RitsuColourTest.cs`): `HexStringReadsAsFixed`, `ObjectsReadForEachKind` (TestCase), `FixedWritesAsHex`, `InvalidValuesAreDropped` (TestCase), `StopsAreSpreadEvenly`, `LegacyDynamicColourRoundTripsUnchanged` (TestCase), `ClampKeepsLimitsInRange`, `ConicKeepsItsAngle`, `RotationOnlyOnLinearAndConic`, `RotationRoundTrips`, `InvalidRotationIsDropped` (TestCase), `RotationTurnsAreClamped`, `EqualityIncludesRotation`, `ConicOnlyOnShapes`.
- `RitsuColourSourcesTest`: `RotationClockReplacesGameplayTime`, `BeatmapColoursWinOverGradient`.
- `RitsuGradientEffectTest`: `UniformsCarryStops`, `UniformsDoNotAllocate`, `LinearFollowsTheScreen`, `ConicTurnsWithRotation`, `AnimatedOnlyWhenRotatingWithSources`, `ApplyReplacesTheEffect`, `FrameMapsTheShapeIntoThePiece`, `WithoutAFrameTheShapeIsItsOwnFrame`. These test C# uniform values, not shader output.
- `RitsuPathGradientEffectTest`: `StateCarriesBothGradients`, `MissingBorderIsFlagged`, `UniformsTypeAlongObject`, `LinearTrackFollowsTheScreen`.
- `RitsuGradientMotionTest`: `BeatFollowsTimingPoints`, `NoTimingPointsUseDefaultBeat`, `BeforeFirstTimingPointTurnsBack`, `SpeedIsPerSecond`, `BeatTurns`, `RotationIsAFunctionOfTime`, `NoRotationWithoutSources`, `BlendSameStopCountLerps`, `BlendFixedToGradientLerps`, `BlendDifferentCountsSwitchesAtHalf`.
- `RitsuColourJudgementTest`: `JudgementColoursRoundTrip`, `OldFileHasNoJudgementColours`, `JudgementGradientNeverRotates`, `RotationInAFileIsDropped`, `ResultMapsToItsElement` (TestCase), `OtherResultsHaveNoElement` (TestCase), `ClearCirclesClearsJudgements`.
- `LegacySliderTrackGradientTest`: `RetouchShownDraws`, `BeatmapTrackColourWins`, `NoTrackColourFollowsTheCombo`, `ConicComboIsNotDrawn`.
- `SkinRetouchStoreTest`: `LoadWithoutFileReturnsEmpty`, `SaveThenLoadRoundTrips`, `OldFileKeepsItsColours`, `CorruptFileLoadsEmptyAndContentIsKept`, `FutureVersionLoadsEmptyAndIsKept`, `OutOfRangeValuesAreClamped`, `WideCursorRangesAreKept`, `TrailValuesStopAtTheirMaximum`, `NullDictionariesAreNormalised`, `CloneIsDeep`, plus import tests (`ImportFileCopiesIntoSkinFolder`, etc.).

Skins (`client/osu.Game.Tests/Skins/TestSceneSkinRetouchResolver.cs`, a visual test scene): `ComboColourByIndexWraps`, `ComboColoursSkipInvalidEntries`, `SliderBorderAnsweredByName`, `CursorScaleSettingAnswered`, `RitsuLookupGivesTheWholeColour`, `ComboLookupWrapsLikeTheColourList`, `SkinWithoutRetouchesHasNoRitsuColour`, `UnsetLookupNotAnswered`, `HiddenFollowPointsAnswerTransparent`, and others.

Rulesets (`client/osu.Game.Rulesets.Osu.Tests/`):

- `TestSceneCursorRetouches.cs`: `TestTintApplied` (legacy true/false), `TestGradientTintOnCodeDrawnCursor` (argon), `TestPressedGradientOnCodeDrawnCursor` (argon), `TestRestingCodeDrawnCursorIsNotRewalkedEachFrame`, `TestPressedColourWhileHeld`, `TestScaleMultipliesUserSize`, `TestTrailHiddenByRetouch`, `TestTrailLengthMultiplied`, `TestNoRetouchUnchanged`.
- `TestSceneTrailGradients.cs`: `PartColourRunsHeadToTail`, `TrailGradientSpansItsLength`, `SaturatedTrailEndsOnTheLastStop`, `TrailTakesTheGradient` (legacy), `FixedTrailColourUnchanged` (legacy).

Visual gradient scenes (`client/osu.Game.Tests/Visual/SkinWorkshop/`), method list not enumerated: `TestSceneSliderGradients`, `TestSceneArgonGradients`, `TestSceneTrianglesGradients`, `TestSceneGradientShapes`, `TestSceneJudgementColours`, `TestSceneCodeDrawnJudgementColours`, `TestSceneWorkshopPreview`, `WorkshopStillViewTestScene`. My search for `RitsuGradientTexture` over `client/osu.Game.Tests` found `TestScenePathGradient.cs:35` (a probe effect). The `TestSceneJudgementColours` match for `recolour` is an unrelated mod-colour comment (`TestSceneJudgementColours.cs:194`), not a recolour test.

Negatives (as searched):
- My search for `RitsuRecolour|RecolourTexture` over `client/osu.Game.Tests` and `client/osu.Game.Rulesets.Osu.Tests` matched only `TestSceneJudgementColours.cs:194`, so no test names the recolour shader or its luminance path.
- My search for `RitsuGradientTexture` over `client/osu.Game.Tests` matched only the probe in `TestScenePathGradient.cs`. I did not look for shader output tests in the framework tests.

## 5. Where a per-element "keep original colours / use colour exactly" switch could be stored

Existing optional fields with defaults, as examples only (no design):

- `SkinRetouches.CursorTrailEnabled` (`bool?`, `SkinRetouches.cs:31`), `ShowHitCircleNumbers` (`bool?`, line 45), `ShowKiaiFlash` (`bool?`, line 49): nullable, null means the skin's default.
- `SkinRetouches.CursorTrailLength` (`float?`, line 27): nullable float, clamped in `Clamp()`.
- `SkinRetouches.Judgement300Colour` and the other judgement colours (`RitsuColour?`, lines 39-42): added after the first version; `OldFileHasNoJudgementColours` covers old files (`RitsuColourJudgementTest.cs:52`).
- `RitsuColour.Rotation` (`RitsuGradientRotation?`, `RitsuColour.cs:33`): null when absent; the converter drops an unreadable value and keeps the gradient (`RitsuColourJsonConverter.cs:55-56`).
- `RitsuColour.Until` defaults: `DEFAULT_ACCURACY_UNTIL = 0.9`, `DEFAULT_MISSES_UNTIL = 10` (`RitsuColour.cs:19-20`), applied by the converter when the key is missing (`RitsuColourJsonConverter.cs:65-66`).
- `RitsuColour.Angle` default 0 when absent for Linear/Conic (`RitsuColourJsonConverter.cs:51-52`).
- `SkinRetouches.Version` with `CURRENT_VERSION = 1` (`SkinRetouches.cs:12-14`). Load of a higher version is rejected but the file is kept (`SkinRetouchStore.cs:31-32`, test `FutureVersionLoadsEmptyAndIsKept`).
- `RitsuPieceSkin` treats a missing `RitsuColour` key as white (`RitsuPieceSkin.cs:63-66`).
- `SkinRetouches.Config` (`Dictionary<string,string>`, line 57) is a free key/value store for config lookups.

Points to check if a field is added (from the code above, not a design): `SkinRetouches.IsEmpty` is a hand-written field list (`SkinRetouches.cs:60-69`); `Clone()` copies scalars through `MemberwiseClone` (line 73), so only reference-typed fields need explicit copies; `Clamp()` lines 81-110 is where ranges are enforced. belief: check.

## Summary of the current recolour pipeline

- Retouch data: `SkinRetouches` in `ritsu/skins/{skinId}/retouches.json`. Colours are `RitsuColour` (Fixed as hex, or Gradient/Dynamic as objects).
- Fixed colour: `Colour` on the drawable (or `AccentColour`/`Colour4` through lookups), multiplied with the texture in the framework's `getRoundedColor` (`v_Colour * texel`). Full hue of the texture is kept (multiply, not replace).
- Gradient: `RitsuGradientEffect` sets `sh_RitsuGradientTexture.fs`, which multiplies the texture by a gradient stop at each pixel (multiply, premultiplied alpha). Not a luminance-based recolour.
- Existing luminance-style recolour: `sh_RitsuRecolourTexture.fs` uses `max(r,g,b)` and the vertex colour, used only for the cursor trail when a fixed or gradient trail colour is set.

## Could not check

- The framework's `sh_Masking.h` masked branch of `getRoundedColor` (only the non-masked branch was read).
- The `CursorTrail` vertex shader and whether it adds anything beyond `sh_Texture2D.vs`.
- Persistence of the interface component `Tint` (`SettingSource`) and the Interface Workshop UI for it.
- Whether `IsEmpty` covers every `SkinRetouches` field.
- Whether the framework's shader compilation depends on `set = 0` versus `set = 1` for the Ritsu gradient shader.
- No build, no test run, no visual check of any shader output.

## Deviated from the brief

- Brief item 2 asked which classes apply a fixed tint through Colour multiply. Answered by listing drawable classes (section 2), but the multiply itself was verified only in the shader's `getRoundedColor` path, not traced through the framework drawing code.
- Brief item 1 asked for "interface set" JSON field names. The interface set type (`RitsuInterfaceSet.cs`) has no colour fields, so the interface colour data is the `RitsuPieceSkin` `RitsuColour` key and the `RitsuMainComponent.Tint` setting. Both are reported; no `RitsuColour` JSON field exists in the interface set file.
