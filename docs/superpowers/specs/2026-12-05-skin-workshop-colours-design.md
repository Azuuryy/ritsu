# Skin Workshop: colours

Status: approved by Nathan on 2026-12-05. Part 1 implemented on 2026-12-05 (plan [2026-12-05-skin-workshop-colours-part1.md](../plans/2026-12-05-skin-workshop-colours-part1.md)), validated by Nathan in game on 2026-12-05 after the changes below. Conic gradients and rotation added to part 2 and approved by Nathan on 2026-12-05. Part 2 implemented on 2026-12-05 (plan [2026-12-05-skin-workshop-colours-part2.md](../plans/2026-12-05-skin-workshop-colours-part2.md)), validated by Nathan in game on 2026-12-05. Part 2b implemented on 2026-12-05 (plan [2026-12-05-skin-workshop-colours-part2b.md](../plans/2026-12-05-skin-workshop-colours-part2b.md)), validated by Nathan in game on 2026-12-06. Part 3 implemented on 2026-12-06 (plan [2026-12-06-skin-workshop-colours-part3.md](../plans/2026-12-06-skin-workshop-colours-part3.md)), awaiting Nathan's check in game. Part 4 implemented on 2026-12-06 (plan [2026-12-06-skin-workshop-colours-part4.md](../plans/2026-12-06-skin-workshop-colours-part4.md)), awaiting Nathan's check in game. On 2026-12-05, after his first look, Nathan removed the Dynamic kind and Simulate for now (old files keep their dynamic colours, drawn in their first colour); reactive visual effects will replace them later, with per-image colours for elements such as the spinner. Builds on steps 1 and 2 of the Skin Workshop ([retouches](2026-12-03-skin-workshop-retouches-design.md), [library browser](2026-12-04-skin-workshop-library-browser-design.md)), shipped on `feat/skin-workshop-retouches`.

## Intent

Every colour the workshop sets today is a single hex value. Nathan wants more style on a map: colours drawn as gradients, colours that change while the map is played, and a colour on the objects that shows how well each one was hit. The point is the look of the gameplay, not information the HUD already gives.

## Goals

- Every colour of the workshop can be one of three kinds:
  - **Fixed**: one colour, as today.
  - **Gradient**: two or more colours, of one of these types: **linear** at an angle, **radial** (centre to edge), **conic** (the colours sweep around the centre, the last one meeting the first), **along the object** (a slider from start to end, the trail from head to tail).
    - A linear or conic gradient can **rotate** during the map (added 2026-12-05 after Nathan showed glowing VFX rings he wants for replays: "Conique + rotation"). Nathan chose (2026-12-05, "Beat + vitesse libre") two drives:
      - **Beat**: a fraction of a turn per beat, from the map's timing points (default a quarter turn per beat).
      - **Speed**: turns per second, for maps where the beat feels too busy.
      - The turn is smooth, not a jump on each beat; a negative value turns the other way. Without rotation the gradient stays at its angle.
  - **Dynamic**: a solid colour that glides between two or more shades as a **source** changes during the map:
    - **Progression**: the position in the map, first shade at the start, last at the end.
    - **Accuracy**: the current accuracy, first shade at 100 %, last at a threshold the player sets (default 90 %), held below it.
    - **Misses**: the miss count, first shade at 0, last at a count the player sets (default 10), held above it.
- The colours that take these kinds are all the workshop's colours: each combo colour on its own, approach circle, cursor tint and pressed colour, trail, slider ball, track and border, spinner background.
- **Judgement colours**: four optional colours, **300**, **100**, **50**, **Miss**, fixed or gradient.
  - A hit circle takes the colour of its judgement while it grows and fades after being hit, with its overlay and number.
  - A missed circle fades out in the Miss colour.
  - A slider head takes the colour of its own judgement when hit. When the slider ends, its body and ball flash in the colour of the slider's final judgement while they fade.
  - A judgement colour that is not set leaves the skin's behaviour.

## Non-goals

- A gradient's colours do not change during the map: a colour is either a gradient or a dynamic solid colour, never both (Nathan: gradients "eux statiques"). Rotation (above) turns the gradient; it does not change its colours.
- Glow or halo, sparks and particles, and animated swirling matter (the other parts of Nathan's VFX images) are not in this step; they are a later **Effects** part, designed after this step.
- Judgement colours are not dynamic: the effect lasts about a quarter of a second.
- No sources other than progression, accuracy and misses, and one source per colour.
- HUD colours (health bar, score and combo fonts) stay out of the workshop until step 4.
- Argon and Triangles keep the colours they draw in code where the workshop offers no colour today (slider and spinner colours are Legacy-only); this step does not extend which colours each style offers.

## Anti-goals

- A retouch file written before this step must keep loading and showing the same colours.
- No visible cost in gameplay: dynamic colours update once per frame per element, never by rebuilding drawables or textures.
- The skin's files and the skin database are never written, as in steps 1 and 2.

## Approaches

Considered for drawing gradients (the colour model is the same in every approach):

1. **A Ritsu gradient shader for every tinted image, chosen by Nathan.** A fragment shader computes any gradient type with any number of stops and tints the image with it; the slider track's drawing is extended for the gradient along its length; the trail gives each part its own colour. Dynamic colours only update the shader's colours each frame. All types on all elements, one path, no extra images in memory; more upfront work, and rendering code that automated tests can only check through drawable state, not pixels.
2. **Baked textures.** Copies of each image with the gradient applied, made when the skin loads. No rendering code for images, but one copy per combo colour and element, rebuilt on every retouch, a slider shader change anyway, and the game's own combo tint to work around.
3. **Native first, shader later.** Ship what the framework draws (two-colour linear gradients through corner colours, dynamic colours, judgement colours), then radial, multi-stop and slider gradients with a shader. Faster to a first result, but gradients are drawn twice.

## Decided

- Approach 1.
- "Over time" means the progression in the map, not a loop.
- Combo colours: each colour of the skin's list takes a kind of its own, so combos keep alternating.
- Linear gradients follow the screen, not the object: two sliders going opposite ways share the gradient's direction. Only "along the object" follows the object's shape.
- Code-drawn skins get gradients too (Nathan, 2026-12-05: "Façon 1, en 2b"). Argon and Triangles draw their objects from shapes rather than images. Each code-drawn element declares which of its shapes take the colour, and those shapes get the gradient shader with one frame of reference, the whole object's bounds, so a gradient runs across the object and the style's own shading (darker and lighter parts) stays on top. Rejected: drawing each object off screen and tinting the result, which costs a buffer per visible object and would also tint the style's white parts (border, number).
- Delivery in five parts, each validated by Nathan in game before the next:
  - **1.** The colour model, the colour picker with its three kinds, dynamic colours on every element, and the workshop's way to preview them.
  - **2.** Gradients on images (circles, overlays, approach circle, cursor, slider ball, spinner background), including conic gradients and rotation.
  - **2b.** Gradients on Argon and Triangles: circle, slider head and tail, reverse arrow, approach circle, Argon cursor, and the Triangles pieces' animated triangles (their own shader is adapted).
  - **3.** The slider track and border (gradient in the thickness and along the length) and the trail (along its length).
  - **4.** Judgement colours.

## Design

### Colour model

A retouched colour is stored in `retouches.json` as either a hex string (what step 1 writes; read as a fixed colour) or an object:

```json
{ "Kind": "Gradient", "Type": "Linear", "Angle": 90, "Stops": ["#FF66AA", "#66CCFF"] }
{ "Kind": "Gradient", "Type": "Radial", "Stops": ["#FFFFFF", "#FF66AA", "#331122"] }
{ "Kind": "Gradient", "Type": "AlongObject", "Stops": ["#FF66AA", "#66CCFF"] }
{ "Kind": "Gradient", "Type": "Conic", "Angle": 0, "Rotation": { "Drive": "Beat", "Turns": 0.25 }, "Stops": ["#FF66AA", "#66CCFF", "#FF66AA"] }
{ "Kind": "Dynamic", "Source": "Accuracy", "Until": 0.9, "Stops": ["#66CCFF", "#FF3344"] }
{ "Kind": "Dynamic", "Source": "Misses", "Until": 10, "Stops": ["#66CCFF", "#FF3344"] }
{ "Kind": "Dynamic", "Source": "Progression", "Stops": ["#66CCFF", "#AA66FF", "#FF3344"] }
```

- Stops are spread evenly. Two to eight stops.
- Angles are in degrees, 0 = left to right, 90 = top to bottom.
- A fixed colour is still written as a hex string, so a file without gradients or dynamic colours stays readable by the step 1 code.
- A value that does not parse (unknown kind, fewer than two stops, bad hex) is dropped on load, like out-of-range values today.
- An element that cannot draw a kind (none in this design: every listed colour takes every kind, see the table below) would fall back to the first stop.

| Colour | Linear / radial | Along the object | Dynamic |
|---|---|---|---|
| Combo colours (circle, overlay, slider head and tail, reverse arrow) | shader on the image (Legacy) or on the shapes that take the colour (Argon, Triangles); conic too | not offered (a circle has no length) | yes |
| Approach circle | shader; conic too | not offered | yes |
| Cursor tint and pressed colour | shader; conic too | not offered | yes |
| Trail | not offered (parts are tiny) | head to tail | yes |
| Slider ball | shader; conic too | not offered | yes |
| Slider track and border | radial = across the thickness; no conic | start to end | yes |
| Spinner background | shader; conic too | not offered | yes |
| Judgement colours | shader; conic without rotation | not offered | not offered |

Conic gradients and rotation are offered on round shapes only; a slider's track has no single centre.

The picker offers only the types an element can draw.

### Dynamic colours in gameplay

- A dependency available to gameplay drawables gives the three sources once per frame:
  - **progression** from the gameplay clock between the first object's start and the last object's end;
  - **accuracy** from the score processor;
  - **misses** from the score processor's miss results.
- Each element with a dynamic colour reads its source each frame and sets its colour; nothing is rebuilt.
- Outside gameplay (results, song select previews) dynamic colours show their first shade.
- Replays and spectating use the score being shown, so the colours follow the replayed play.

### The workshop

- The colour picker of a row gets a kind switch (**Fixed**, **Gradient**, **Dynamic**).
  - **Gradient** shows the type, the angle for linear gradients, and the stops: add, remove, choose each.
  - **Dynamic** shows the source, its limit for accuracy and misses, and the stops.
- Each combo colour opens the same picker.
- A small **Simulate** slider under the enlarged view drives every dynamic colour from 0 to 100 % of its source, so the player sees each step without playing.
- In the gameplay preview, the real sources apply. Autoplay never misses and keeps 100 %, so accuracy and misses only move there through **Simulate**, which overrides the preview's sources while it is held away from 0.
- Judgement colours sit in **Circles** under a **Judgements** title, with the same picker (Fixed or Gradient).

### Judgement colours

- They are read from the retouches like the other colours, and applied in the hit animations of each style's circle piece, slider heads, and the end of the slider body and ball.
- The colour replaces the combo colour for the duration of the animation, then the object is gone.

## Constraints

- `client/` is edited directly. A shader belongs in the game's resources (`osu.Game.Resources/Shaders`, where `sh_ArgonBarPath.fs` and the cursor trail shader already live). A framework change goes into `patches/framework-offline.patch`.
- Ritsu UI skill for the picker: list-panel colours, Pink1 as the only accent.
- Tests: the colour model, parsing and old files, dynamic colour values for given source values, which kinds each row offers, and each element's colour state for a given retouch. Pixels are checked by Nathan in game.
- Changes to shared osu! drawables are commented `Ritsu:` like the existing retouch code.

## Calls made while writing (for Nathan to check)

- **Pressed colour transitions.** The cursor fades between its tint and its pressed colour. Between two gradients with the same number of stops, each stop fades to its counterpart; otherwise the colour switches halfway through the fade.
- **Judgement colours on every style.** They are applied in each style's hit animation (Legacy, Argon, Triangles), through the same shapes as the combo colour on code-drawn pieces.

## Left to the builder

- How the shader gets its stops (uniform block or a small 1D colour texture) and how many stops it supports up to eight.
- How the slider path gets a coordinate along its length (a second texture coordinate, or a path shader of its own as for Argon's bar path).
- The exact picker layout within the approved Ritsu UI rules, shown to Nathan before it is final.
- The names of classes and files.

## Open for Nathan in game

- The look of each gradient type on each element, and whether linear gradients following the screen read well on sliders.
- The default limits (90 % accuracy, 10 misses).
- The judgement flash on slider ends.
