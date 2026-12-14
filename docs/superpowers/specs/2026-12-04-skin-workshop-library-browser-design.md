# Skin Workshop, step 2 revised: library browser

Status: approved by Nathan on 2026-12-04; implemented on `feat/skin-workshop-retouches` and validated by Nathan on 2026-12-05. Revises the library part of [step 2](2026-12-04-skin-workshop-library-design.md) after Nathan reviewed its Tasks 6 and 7 in the workshop. The colour, animation and config retouches of that design stay as built.

## Intent

The goal of step 2 does not change: mix skins inside Ritsu, without zips and without knowing file names. What changes is how. The first version made Nathan copy an element into a personal library by hand and paste it on another skin. After trying it, Nathan prefers an organisation in the spirit of the Geometry Dash editor bar: items grouped by category, and **every installed skin** offered at once, so nothing has to be copied first. Geometry Dash is the model for the organisation, not for the look: the UI stays Ritsu's.

## Goals

- In the workshop, browse an element (hit circle, cursor, sound set…) as it is drawn by every installed skin that has its own, as a grid of thumbnails, and put it on the skin being retouched with one click.
- The browser takes the centre of the workshop. **Tab** switches the centre between the browser and the gameplay preview.
- Stay fast and safe with a linked osu!lazer folder holding hundreds of skins: read lazily, write nothing to disk.
- The workshop covers gameplay only: the HUD category leaves it.

## Non-goals

- Pieces that come from no installed skin (loose files found online). Decided by Nathan: installed skins only "pour l'instant". To use an element, import its skin.
- A personal collection: no copying, naming, renaming or deleting of components.
- A thumbnail cache on disk (approach 2 below, not chosen).
- The HUD and the other interfaces: they come back with step 4, when the layout editor is merged into the workshop.

## Anti-goals

- Writing into any skin's files, a linked osu!lazer folder or the realm. Reading them is fine.
- A browser that freezes or fills memory when a tab with hundreds of skins opens.
- Automatic migration or deletion of retouch data.

## Approaches considered

- **1. Lazy reading, in memory only (chosen by Nathan).** The list of skins comes from the realm at once; each thumbnail reads its skin's files when it scrolls into view and keeps them in memory while the workshop is open. Nothing is written; nothing goes stale. Cost: the first opening of a tab fills in as it scrolls.
- 2. Thumbnail cache on disk in `ritsu/`: instant reopening, but needs invalidation when a skin is changed, retouched or deleted, and cleaning. Rejected: more code and more ways to be wrong.
- 3. Read every skin when a tab opens: simplest, but slow and heavy with hundreds of skins. Dropped.

Before this revision, the layout was also discussed: a bar under the preview, a drawer over it, and the side panel of the first rework (commit `7e5b3f33a0`). Nathan chose to replace the preview, since the enlarged element view at the top right already shows the result of a click.

## Design (decided)

### Layout

```
┌Categories┐┌──────────────── Library ─────────────────┐┌Element view┐
│ Circles  ││ [Hit circle][Approach circle][Numbers]  🔍 ││  (180 px)  │
│ Sliders  ││ ───────────────────────────────────────── │├────────────┤
│ Spinners ││ ▢ ▢ ▢ ▢ ▢ ▢ ▢ ▢   one tile per skin       ││ Settings   │
│ Cursor   ││ ▢ ▢ ▢ ▢ ▢ ▢ ▢ ▢   skin name under it      ││            │
│ …        ││ ▢ ▢ ▢ ▢ ▢ ▢ ▢ ▢                            ││            │
└──────────┘└────────────────────────────────────────────┘└────────────┘
 Footer: Back · Reset · Compare · Save · Gameplay/Library (Tab)
```

- The left column (categories) and the right column (element view, settings) stay as they are.
- The centre shows the **library** by default. **Tab** switches it to the **gameplay preview** and back (Nathan: "Tab permettrait donc d'alterner entre les 2 vues"). A footer module shows the same switch and lights up while the gameplay preview is shown *(my call)*.
- The library follows the selected category. Its top row holds one tab per element of the category; below it, the grid of skins for the selected tab.

### Element tabs

| Category | Tabs |
| --- | --- |
| Circles | Hit circle, Approach circle, Numbers |
| Sliders | Slider ball |
| Spinners | Spinner |
| Cursor | Cursor |
| Elements | Judgements, Follow points |
| Sounds | Sound set |

The layers of each element are the ones already defined by `LibraryComponentLayers` (step 2, Task 3). A category with one element still shows its tab, so the row reads the same everywhere *(my call)*. The tab last chosen in each category is remembered while the workshop is open *(my call)*.

### The grid

- One tile per installed skin **that has its own version of the element**: a file of its own for at least one of the element's layers, or a saved retouch of it *(my call: a skin that only falls back to the default skin would show the same tile hundreds of times)*. The built-in classic skin (`"classic" (2013)`), which the others fall back to, is always offered once.
- Which skins qualify is decided without reading image files (from the skin's file list and saved retouches), so the grid's size is known at once and tiles do not jump.
- A tile shows the element as that skin draws it in game, with its **saved** retouches *(my call: what the player sees when playing that skin)*, and the skin name under it. Animations show their first frame; fonts show `0123`; sound sets show a speaker.
- A tile reads its skin's files only when it scrolls into view, then fades in. Read files and textures are kept in memory until the workshop closes.
- The skin being retouched is marked. Its tile shows its saved state, not the draft.
- A search field filters tiles by skin name, ignoring case.
- Image elements list Legacy skins only (Argon and Triangles draw them in code). The Sound set tab lists every skin.
- When the skin being retouched is not Legacy, image tabs show a short explanation instead of the grid; the Sounds category works.

### Placing

- A click on a tile puts that skin's element on the draft: the element's files, read from the source skin as its tile shows it, are copied into the target skin's retouch folder (`ritsu/skins/<skin ID>/images`, `samples`) and set as retouches, with the element's `skin.ini` values. This is the step 2 placement (Task 5) fed with the files read from the source skin instead of a library component: `@2x` preferred, old frames replaced, font glyphs mapped to the target prefix, missing layers keep the target's files.
- The element view and the gameplay preview show the result at once. **Save** keeps it, **Reset** removes it, **Compare** hides it, as for any retouch.
- Right-click on a tile offers **Place** and, for sound sets, **Play** *(my call)*. Hovering a sound set tile plays its hit normal sound *(my call)*.

### The HUD leaves the workshop

- The HUD category, its view (`WorkshopHudView`), its settings rows and its Reset are removed from the workshop interface.
- The game-side support built in Task 2 (health bar, score and combo font colours read from retouches) stays in the code for now; whether step 4 keeps it is decided with the layout editor merge *(my call, to confirm: Nathan said "on en reparle")*. HUD colours already saved in a draft keep applying in game and can no longer be reset from the workshop; there are no players affected, since the branch is unreleased.

### What is removed

- The personal library store and its model: `ComponentLibraryStore`, `LibraryComponent`, its cache in `OsuGameBase`, and its tests.
- **Copy to library**, **Import**, rename and delete, `LibraryFileMatcher` and the multi-file choice added to `RitsuNativeFileDialog` in Task 7 (kept only if something else uses it).
- The side panel `WorkshopLibraryPanel` and its F1 module from commit `7e5b3f33a0`.
- A `ritsu/library/` folder already written by a development build is left in place: no automatic deletion.

## Constraints

- AGENTS.md: edit `client/` directly; never write to linked lazer data, skin files or the realm; no automatic migrations or deletions; document only verified behaviour; keep ROADMAP.md in step.
- UI follows the Ritsu UI skill ("Approved: Skin Workshop", "Approved: list panels"): Ritsu colours, Pink1 as the only accent, sheared headers, icon-and-text actions, right-click menus, footer modules.
- Tab must not reach the game's global key bindings, and it must not break typing in the search field *(builder: Tab switches the view from anywhere in the workshop, the search field included)*.

## Review focus

- A linked osu!lazer folder with hundreds of skins: opening a tab, scrolling fast, switching tabs quickly, closing the workshop while tiles load.
- A skin with a broken or missing file for an element it lists.
- A skin whose font prefix differs from the target's (placement maps the glyphs).
- The skin being retouched picked as a source (placing its own saved element on its draft).
- A skin deleted or imported while the workshop is open.

## Left to the builder

- How the list of qualifying skins is computed (realm file names, `skin.ini` prefixes, retouch store) and when it refreshes.
- How tiles load (background reads, how many at once), are cancelled when scrolled away, and are freed.
- Tile size and the grid's paging or scrolling.
- The names and split of the new classes, and how `LibraryPlacement` is reshaped to take files read from a skin.
