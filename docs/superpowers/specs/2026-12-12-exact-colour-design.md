# Exact colours (Task 18): recolour by luminance

Nathan (2026-12-11, 2026-12-12): the colour picked in the Skin Workshop should appear exactly, not multiplied with the texture. "Exactement ce que je veux". Opt-in per element, today's behaviour stays the default and stays bit-identical.

## Why a colour is not exact today
- Fixed colour = the drawable `Colour` multiplied into the texel (`v_Colour * texel`, sh_Masking.h). Gradient = `sh_RitsuGradientTexture.fs` computes `getRoundedColor(texel * tint, ...)` (or `getRoundedColor(texel, ...) * tint` for borders). Nothing reads luminance, so the picked colour shows exactly only on white pixels. verified: shader files read 2026-12-11.
- `sh_RitsuRecolourTexture.fs` already replaces the hue (brightest channel) but is only used by `CursorTrail`.

## Decisions (Nathan answered the first, the others are the orchestrator's calls, change them in review)
1. Per element, opt-in: `SkinRetouches.ExactColours` = list of `RitsuColourElement` names (JSON array of strings, absent = none). Default empty = unchanged.
2. Formula: weighted luminance `lum = dot(texel.rgb, vec3(0.2126, 0.7152, 0.0722))` on the (premultiplied) texel, then `rgb = vec3(lum) * tint.rgb`, alpha unchanged. A white pixel gives exactly the picked colour; dark pixels stay dark, so shading and contrast survive. Not `max(r,g,b)` (it flattens dark blue and bright yellow to the same brightness).
3. Fixed colours go through the gradient pipeline: for an exact element whose retouch is `Fixed` and whose `GradientTypes` is not empty, the resolver answers a 2-stop Linear gradient with two identical stops and `Recolour = true`. Elements with no gradient type cannot be exact (the toggle is hidden for them). Reason: every consumer already handles gradients, so no per-sprite shader switch is needed.
4. A real gradient on an exact element also recolours by luminance.
5. The flag travels as `RitsuColour.Recolour` (bool, in `Equals`/hash so `Show` re-applies when it changes; NOT written to JSON by the converter, it is derived from `ExactColours` by the resolver). `RitsuGradientEffect.Uniforms` sends it in the existing `g_Padding` float (0 or 1): no change to the uniform block layout.
6. The `CursorTrail` recolour shader stays as is (not in scope).

## Not in scope
Interface-set tints (`RitsuMainComponent.Tint`), the hue/accent system, a global switch, the Interface Workshop, docs (updated after Nathan's in-game review).

## Done when
- Shader recolours when `g_Padding > 0.5`; with 0 the output is identical to today.
- Data field persists, clamps, clones and counts in `IsEmpty`; old files load unchanged.
- Resolver turns Fixed+exact into the recolour gradient only for elements with gradient support.
- The Skin Workshop colour row has an "Exact colour" toggle for such elements.
- Tests: uniform flag (0/1), JSON round trip and old file, resolver cases, UI toggle writes the draft. No in-game check was possible: say so.
