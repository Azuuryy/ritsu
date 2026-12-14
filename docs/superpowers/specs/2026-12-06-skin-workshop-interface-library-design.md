# Skin Workshop: interface element library (Gameplay)

Date: 2026-12-06. Status: draft for Nathan's approval.
Builds on: `2026-12-06-skin-workshop-interfaces-design.md` (interfaces part 1b) and `2026-12-04-skin-workshop-library-design.md` (step 2 library).

## Intent

The Gameplay category's component library lists component *types* today, each drawn with the skin being edited. Nathan wants it to
work like the library of the other categories: for every kind of interface element, the version of every installed skin, so an
interface can mix pieces of different skins (the health bar of one, the score of another). The types stay available too, grouped
by category.

## Goals

- **A, categories.** The component library is split into tabs, one per kind of interface element, as the retouch library has one tab
  per element. Tabs: Health, Score, Combo, Accuracy, Rank, Keys, Progress, Other (the rest: counters, hit error meters, mods, etc.).
- **Generic tiles first.** In each tab, the existing types come first. They follow the active skin, as today.
- **B, skin versions.** After them, one tile per installed skin that has its own version of the element, as the retouch library lists them.
  - **Legacy skins:** the tile shows the element drawn with that skin's images. Placing it copies those images into Ritsu's interface
    storage. The placed element keeps that look whatever skin is active.
  - **Argon/Triangles skins (code-drawn, built-in and user):** the tile is the component with that skin's settings (colours, style),
    taken from the skin's own HUD layout. Placing it adds that component with those settings. No files are copied.
- **Placing works as today.** A click adds the element where a new element goes now, on the current layer. It is refused on a locked
  layer. Nathan: "Pas besoin de changer le fonctionnement actuel" (no position or size from the source skin).
- **Marking.** The tile matching the selected element in the preview has the pink border used elsewhere in the workshop.

## Non-goals

- The source skin's position, size or anchor for the element.
- Cleaning copied images that no interface uses any more.
- Editing a copied element's images, or following later retouches of its source skin.
- Sharing elements between users (the library stays personal, as in step 2).
- Main menu, results and other screens (later categories).

## Constraints

- **Never write to skins.** Source skins, the realm and linked osu!lazer data are only read. Copies go to Ritsu's own interface storage
  (`ritsu/interfaces/…`), like the interface versions.
- **No automatic deletions or migrations.**
- **Old interfaces keep loading.** An interface without the new element loads as before. A copied element whose files are missing
  draws nothing, or the active skin's version, without failing the screen.
- **Compatibility with other clients:** interfaces are Ritsu-only storage. Skin layouts written by the in-game editor still never hold a
  copied element: those go to the interface, as in part 1b.
- Usual project rules apply: auth, score submission and telemetry stay disabled, CRLF files, no `object.Equals`, and framework changes
  go into `patches/framework-offline.patch`.

## Approaches considered

1. **A "skin piece" element (chosen by Nathan).**
   - A new serialisable interface element holds one legacy HUD component and the images copied from its source skin, with the skin.ini
     values that change how they are drawn (font prefix and overlap).
   - It draws the component with those images, whatever skin is active.
   - The upstream legacy components are not changed. They have almost no settings, so nothing is lost by wrapping them.
2. **An "images from" setting on each legacy component.** Changes six shared components (health, score, combo, accuracy, rank, keys).
   More intrusive in shared code, with more risk for compatibility.
3. **Copy into the active skin's retouches, as for circles.** Simple, but the element only looks right with that one skin. That defeats
   mixing skins in one interface.

## Design

### Element kinds and sources

Each tab maps legacy components to the image sets the library already knows how to read (`LibraryComponentType`,
`LibraryComponentLayers`, `SkinComponentReader`, `SkinElementMatcher`):

| Tab | Legacy component | Image set |
|---|---|---|
| Health | `LegacyHealthDisplay` | `HealthBar` (exists) |
| Score | `LegacyScoreCounter` | `ScoreFont` (exists) |
| Combo | `LegacyDefaultComboCounter` | `ComboFont` (exists) |
| Accuracy | `LegacyAccuracyCounter` | `ScoreFont` |
| Rank | `LegacyRankDisplay` | new `RankLetters`: `ranking-{XH,X,SH,S,A,B,C,D}-small` |
| Keys | `LegacyKeyCounterDisplay` | new `KeyOverlay`: `inputoverlay-key`, `inputoverlay-background` |
| Progress | none (drawn in code) | generic and code-drawn tiles only |
| Other | none | generic and code-drawn tiles only |

- **The PP counter:** `LegacyPerformancePointsCounter` uses the score font, so it may be listed under Score with `ScoreFont`.
  The builder confirms from its code.
- **Adding image sets:** `LibraryComponentType` members are stored by name, so new members are appended, never renamed.
- **Which legacy skins are listed:** as in `WorkshopSkinCatalogue`, the classic skin first, then every installed legacy skin with its
  own version of the image set, by name. Saved retouches count, as they do in the retouch library.
- **Code-drawn tiles:** the built-in Argon, Argon Pro and Triangles skins, plus user skins of those styles that have an HUD layout. A
  tile appears for each component of the tab's kind in that layout. It reuses that component's saved settings and drops its position.

### The skin piece element

- **What it is:** a new `ISerialisableDrawable`, `RitsuSkinPiece`. It holds the legacy component type, the image set, the copied files
  and the skin.ini values, and draws the component inside a skin provider built from those copies, under the active skin's other
  lookups.
- **What it remembers:** the source skin's name, shown as the element's name in the layers list and the tile tooltip.
- **Storage:** copies go to `ritsu/interfaces/pieces/<id>/`, shared by profiles like the interface versions. Identical copies may share a
  folder (builder's call: by content hash).
- **Round-trip:** the element's data must survive save and load, undo and redo, copy and paste, and moving between layers and between
  screen and playfield. That is everything a part 1b element supports.
- **Glyph prefixes:** for fonts, the copied glyph files are looked up with the prefix the piece's own skin provider gives. They are not
  renamed to the active skin's prefix.

### Library UI

- **Same shell as the retouch library:** tabs across the top, search by skin name, the tile grid, and the full preview's library button
  and Tab.
- **Lazy reads:** tiles read their skin when they scroll into view, as `WorkshopSkinTile` does.
- **Tile names:**
  - Generic tiles carry the component's name and "(active skin)".
  - Skin tiles carry the skin's name.
  - Code-drawn tiles carry the skin's name and the component's name when one skin has several of that kind (for example, two Argon
    counters).
- **Marking:** the pink border goes on the tile of the element selected in the preview:
  - the same source skin and image set for a skin piece;
  - the same type for a generic element;
  - the same skin and component for a code-drawn tile.

## Left to the builder

- How `RitsuSkinPiece` stores its data in the element's `Info` (settings or extra JSON) and how it builds its skin provider.
- Whether the copied files are hashed to share folders.
- Exact tab assignment of the "Other" components, and how the code-drawn tiles find a skin's HUD layout.
- Tile picture framing for wide elements (health bar, key overlay).

## Testing focus

- Placing a legacy skin's health bar copies its images under `ritsu/interfaces/pieces`, leaves the source skin's files and hashes
  unchanged, and draws those images with another skin active.
- The piece survives save and reload, undo and redo, copy and paste, and Follows playfield.
- A missing pieces folder does not break the screen.
- Generic tiles still place the same components as today.
- Marking follows the selection.
