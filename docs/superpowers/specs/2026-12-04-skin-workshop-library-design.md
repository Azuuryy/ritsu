# Skin Workshop, step 2: component library

Status: design approved by Nathan on 2026-12-04; its library part (personal library, copy and import) is superseded by the [library browser](2026-12-04-skin-workshop-library-browser-design.md) and was removed. Date: 2026-12-04. Builds on [step 1](2026-12-03-skin-workshop-retouches-design.md) (retouches), which is shipped on `feat/skin-workshop-retouches`.

## Intent

Mixing skins today means unzipping one skin, finding the right files in another, pasting them, zipping again and reimporting. Nathan wants to do this inside Ritsu: when he likes an element of a skin, such as its health bar or its score font, he copies it into a library and puts it on another skin, without zips and without knowing file names. The library is in the spirit of Geometry Dash: a personal collection of ready-made pieces, browsed as a grid of pictures, picked with a click.

## Goals

- Copy a **component** (an element as the player sees it, made of one or more files) from any installed Legacy skin into a personal library, or import it from files.
- Browse the library as a grid of thumbnails by type, and put a component on the skin being retouched in one click.
- Recolour and resize placed components with the step 1 retouches, and recolour the new health bar and font components (step 1 has no colours for them).
- Keep the library usable with a linked osu!lazer folder without writing to any skin or to the realm.

## Non-goals

- Sharing components with other players (export/import of a component file). Decided by Nathan: later. Each component is stored in its own folder so that a later export can package it as it is.
- Editing a component's pixels or layers inside the library.
- Producing a real skin from the result: that is step 3, which will bake retouches, library components included, into a Legacy skin and `.osk`.
- Placing components on Argon or Triangles skins: they draw these elements in code and never ask for images (same limit as step 1 image replacement).
- Moving elements on screen. Nathan wants the skin layout editor merged into the workshop; decided 2026-12-04 to do it in step 4, where the **Gameplay** tab holds the gameplay interface layout and each other screen tab its own.
- Previewing results-screen and menu components in their own screen: that is step 4 (one workshop tab per screen: Gameplay, Main menu, Results, Mods…, Nathan's direction for step 4).

## Anti-goals

- Writing into a skin's folder or files, or into the realm, when copying from it or placing onto it. Reading a skin's files to copy them is fine, also for a linked osu!lazer folder.
- A placed component that depends on the library afterwards: deleting or changing a library component must never change or break a skin it was placed on.
- Automatic migration or deletion of library or retouch data.

## Approaches considered

- **A. Copy on placement (chosen by Nathan).** The library is `ritsu/library/`, one folder per component. Placing copies its files into the target skin's retouches, as step 1 imports do. Simple and safe; a later change to a library component does not reach skins it was already placed on (place it again).
- B. Link instead of copy: retouches point at the library component and follow its changes. Needs blocking or breaking on deletion and couples skins to the library, while step 2 offers no way to change a component anyway. Can be added on top of A later.
- C. No library, only "take this element from another skin" in the workshop. Cheapest, but keeps no collection, which is the point.

## Design (decided)

### Components

A component is a named group of files with a **type** and **layers**: the files the game draws for that element, in drawing order. Nathan's framing: multi-file elements are organised as layers.

Types in step 2 *(my call, to confirm)*, with the lookup names they cover:

| Type | Layers (lookup names) |
| --- | --- |
| Hit circle | `hitcircle`, `hitcircleoverlay` |
| Approach circle | `approachcircle` |
| Hit circle numbers | `default-0` … `default-9` (through `HitCirclePrefix`) |
| Slider ball | `sliderb` (and its frames), `sliderfollowcircle` (and its frames), `reversearrow` |
| Spinner | `spinner-*` (background, circle, approach circle, metre, bottom, top, glow, middle, middle2, clear, spin, rpm) |
| Cursor | `cursor`, `cursormiddle`, `cursortrail` |
| Hit judgements | `hit0`, `hit50`, `hit100`, `hit300` and their `k`/`g` variants and frames |
| Follow point | `followpoint` (and its frames) |
| Health bar | `scorebar-bg`, `scorebar-colour` (and its frames), `scorebar-ki`, `scorebar-kidanger`, `scorebar-kidanger2`, `scorebar-marker` |
| Score font | `<ScorePrefix>-0` … `-9`, `-comma`, `-dot`, `-percent`, `-x` |
| Combo font | `<ComboPrefix>-0` … `-9`, `-x` |
| Sound set | the step 1 sample list (hitsounds per bank, slider, spinner, combo break) |

Results-screen components (`ranking-*`) are left for step 4, where they get a preview (the existing **Torii (Stable)** results style already draws them).

A component also carries the `skin.ini` values that change how its files are drawn *(my call)*: overlaps for fonts (`ScoreOverlap`, `ComboOverlap`, `HitCircleOverlap`), cursor settings (`CursorExpand`, `CursorCentre`, `CursorRotate`, `CursorTrailRotate`), `AnimationFramerate` for animated layers, and `SliderBallFlip`. The exact list is the builder's; the rule is "what changes the look of this component's files".

### Copying into the library

- From the workshop, on the skin being retouched: **Copy to library** on a category takes a component of that category's type as the player sees it: an imported retouch image if there is one, else the skin's file, else the file of the default skin it falls back to *(my call: copy what is drawn, so the component looks the same elsewhere)*. Both `@2x` and normal resolution are kept when the skin has them. A category that holds several types (Circles: hit circle, approach circle, numbers) offers them in a menu *(my call)*.
- From files: **Import** on the library builds a component from chosen or dropped files, matched to layers by their skin file names (step 1 already matches names this way).
- The component gets a name (the source skin's name and type by default, renamable with a double-click, per the Ritsu list conventions) and a thumbnail rendered from its layers.

### Storage

- `ritsu/library/<component ID>/`: `component.json` (version, name, type, source skin name, layers with their files, `skin.ini` values) and the files. Writes use the same durable write as retouches (`.bak` copy).
- The library is shared by all skins and all local profiles. Nothing is ever written into a skin or the realm.

### Placing a component

- In the workshop, each category gets a **Library** view: a grid of the library's components of the matching types, with their thumbnails. Clicking one places it on the draft: its files are copied into the target skin's retouch folder (`ritsu/skins/<skin ID>/images`, `samples`) and set as image or sample retouches for its layers, and its `skin.ini` values become retouch values. The preview and the enlarged element view show it at once; **Save** keeps it, as for any step 1 retouch.
- Layers the component does not have keep the target skin's own files.
- Placed components are ordinary retouches afterwards: step 1 colours and sizes apply, **Reset** removes them, **Compare** hides them.
- Fonts: the target skin may use another prefix. Placing a font maps each layer to the name the target skin looks up (through its `ScorePrefix`/`ComboPrefix`), or overrides the prefix as a retouch; the builder chooses.

### New retouches needed

- **HUD categories** in the workshop for the health bar and the fonts, with an enlarged view of the element like step 1's (Legacy skins only).
- **Colours** for the health bar fill and the score and combo fonts (tint by multiplication, like the cursor tint). Nathan asked to recolour library components like step 1 elements; gameplay elements already are.
- **Animated layers:** step 1 replaces an animation with one image (first frame only, for `sliderb` and `sliderfollowcircle`). Components with frames (`scorebar-colour-N`, `hit300-N`, `followpoint-N`, slider ball frames) must place every frame.
- **Config retouches** for the `skin.ini` values a component carries.

## Constraints

- AGENTS.md: edit `client/` directly; linked folders keep the user's explicit choice, no automatic migrations or deletions; document only verified behaviour; keep ROADMAP.md in step.
- UI follows the Ritsu UI skill, in particular "Approved: Skin Workshop" (three columns, enlarged element view, footer actions) and "Approved: list panels" (colours, double-click rename, right-click menus, drag and drop).
- Same lookup layer as step 1: no new skin source or wrapper.

## Review focus

- A source skin that lacks some layers (falls back to the default skin).
- Animated layers with many frames, and `@2x` with and without normal-resolution files.
- A font placed on a skin with a different `ScorePrefix`.
- Deleting a library component after placing it: the skin must be unchanged.
- A linked osu!lazer folder: copying from and placing onto its skins changes no skin files.

## Left to the builder

- The `component.json` schema and its versioning.
- How the thumbnail is rendered (drawn from the layers in game, or saved as an image when the component is created).
- Where the library grid sits in the settings column and how it filters by type; a separate library tab for renaming and deleting components, or doing it from the grid's right-click menu.
- How retouches record which library component they came from, if at all (only for display, never as a dependency).
