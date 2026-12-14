# Interface sets, part 2c: library tile pictures

Date: 2026-12-13. Status: draft for Nathan's approval.
Builds on: `2026-12-06-interface-workshop-song-select-design.md` (tile pictures, decided after part 1b) and
`2026-12-07-interface-sets-design.md` (order of the parts).

## Intent

In the Play menu's library, the **Components** tab has one tile per component and version, with a name and an empty picture. The
tiles should show what each version looks like, so it can be chosen by eye.

## Decisions (Nathan's)

- Lazer versions are drawn once and kept, and drawn again when the game version or the interface colour changes.
- Stable versions are drawn once per skin and again when the skin changes.
- The pictures are taken from the Workshop's own preview (approach 1 below).

## Approaches considered

1. **Photograph the preview (chosen).** The preview's Song Select already builds every version. Each one is shown for a moment,
   captured alone on a transparent background, and saved. Needs a small framework change.
2. **Live miniatures in the tiles.** No files, but a second copy of each component, and the list and the search are tied to Song
   Select. Rejected: heavy and risky.
3. **Only photograph what is on screen.** Simplest, but a version never used has no picture. Rejected.

## Behaviour

- Opening the library takes the pictures that are missing or out of date. The other tiles show their kept picture at once, and each
  new one appears as it is taken.
- **No cover is needed** (change from what was said in chat, my call): the library already hides the whole preview, so the versions
  are switched behind it.
- Closing the library while pictures are being taken stops there and puts the preview back; the rest are taken next time.
- Taking pictures changes nothing: not the draft, not its undo history, not whether it has unsaved changes, not the selected
  component, and nothing in the game.
- A picture shows the beatmap selected when it is taken (title, scores), and is kept that way.
- **Empty results are not kept** (a version with nothing to show, for example no beatmap installed): the tile stays empty and is
  tried again next time.
- **Active mods** has nothing to show without mods: it is photographed with two sample mods, in the preview only (my call).
- **No top bar** keeps an empty picture: there is nothing to draw, and its name says so.

## When a picture is out of date (my calls on the details)

- **Lazer:** the game build (the executable's hash, since a local build keeps the same version number) or any of the custom
  interface hue and accent settings.
- **Stable:** the current skin, its files or its retouches. Pictures are kept per skin, so going back to a skin does not take them
  again.

## Storage

PNG files in Ritsu's own data, in a cache folder of their own, scaled down to tile size. A new picture replaces the old one of the
same component, version and skin. A missing or unreadable file is taken again. Nothing is written to skins, the realm or linked
lazer data.

## Framework change

The framework's screenshot helper for one drawable (`DrawableScreenshotter`) is internal; it becomes usable from the game. The
change goes into `patches/framework-offline.patch`.

## Testing

Automatic tests draw nothing on screen, so they cannot judge a picture. They cover: when a picture is kept, reused and taken
again; a tile showing a kept picture; and the preview and draft being unchanged after a capture run. What the pictures look like
is checked by Nathan in game.

## Not in this part

Pictures outside the Components tab (the other library tiles already draw theirs), added elements (2d), the stable beatmap list
(2e).
