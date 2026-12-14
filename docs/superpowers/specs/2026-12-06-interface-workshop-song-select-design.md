# Interface Workshop, part 1: Song Select

Date: 2026-12-06. Status: draft for Nathan's approval.
Builds on: `2026-12-06-skin-workshop-interfaces-design.md` (interfaces, part 1b) and
`2026-12-06-skin-workshop-interface-library-design.md` (Gameplay element library).

## Intent

Nathan validated the Gameplay interface editor in the Skin Workshop (one layer list, live preview, library, element settings). He
wants the same system for the other screens, with one addition: a screen's **own components** must be editable too, not only
components added over it. Today a screen's layout is fixed in code, and the only choice is Torii's "Stable-style song select" option,
which switches the whole screen between lazer and stable at once.

## Decisions (Nathan's)

- **A separate Interface Workshop**, shaped like the Skin Workshop. Gameplay **stays** in the Skin Workshop.
- **Main components.** Each screen has main components that always exist once.
  - Their **version** (lazer or stable, drawn with the skin's images) is chosen by clicking the component, or by picking a version in
    the library. Picking **replaces** the current version; it never adds a second copy.
  - Versions are **mixed per component** (for example the lazer beatmap list with the stable footer).
  - Main components are **movable and resizable**, like Gameplay elements.
  - Each has **style settings** (colours, text size, etc.).
- **Added elements:** other elements can be placed freely over the screen, with layers, **like Gameplay** (same library system: tabs by
  kind, generic elements, each installed skin's version).
- **First screen: Song Select.** Then Results, then the other screens one by one (each with a short design of its own).
- **The "Stable-style song select" option stays as the starting point.** Without a saved Song Select interface it decides as today (all
  lazer or all stable). Once a Song Select interface is saved in the workshop, the interface wins for that screen and the option is
  ignored there; the option's hint says so.
- **Approach A (below):** main components are elements of the interface.

### Decisions after part 1b (Nathan, 2026-12-07)

- **Song Select becomes the Play menu.** The category and the interface are renamed **Play menu**: one interface for every ruleset
  (osu!, taiko, catch, mania).
- **The top bar is arranged in the Play menu's category**, as a main component like the bottom bar, and is changed on the Play menu
  only; on other screens it is back to normal (option A). This replaces the earlier call for a top bar category of its own.
- **Test mode in the workshop.** A mode where the preview takes clicks and keys like the real screen but nothing can be moved, and
  nothing reaches the game (no play started, no beatmap, mods or music changed).
- **Pictures in the library's tiles.** Lazer versions are drawn once and kept, and drawn again when the game version or the
  interface colour changes. Stable versions are drawn once per skin and again when the skin changes.
- **The osu! Play button** (the main menu's logo, shown on the Play menu) becomes a main component with a lazer and a stable version.
- Mod select, results and profile wait until the Play menu is finished.

## Goals

- An Interface Workshop screen with the Skin Workshop's shell: live preview, layer list and library on the left, settings on the right,
  footer Save / Reset / Compare, full preview with Tab and Escape only (no buttons over it, as validated for Gameplay).
- A category per screen. Part 1 ships **Song Select** only.
- Song Select's main components (below) placed, moved, resized, restyled and switched between versions; added elements as in Gameplay.
- The real Song Select uses the active Song Select interface.

## Non-goals (part 1)

- Results, main menu and other screens.
- Moving Gameplay out of the Skin Workshop.
- Changing how Song Select works (filtering, selection, keyboard, scores): only where and how its parts are drawn.
- Sharing interfaces between users.
- Removing a main component. My call: a main component can be hidden with an opacity of 0 but stays in the interface, so the screen
  always has its controls. (Nathan may want "hide" later; it would be a setting, not a deletion.)

## Constraints

- **Never write to skins.** Skins, the realm and linked osu!lazer data are only read. Interfaces are stored in Ritsu's own storage.
- **No automatic deletions or migrations.** Gameplay interfaces are untouched.
- **Song Select must keep working without an interface**, exactly as today in both the lazer and the stable mode.
- **A broken or old interface must not break Song Select.** A missing main component falls back to the default version at its default
  place; an unknown element is skipped, as for Gameplay.
- **The workshop preview never changes data**: it reads installed beatmaps, never plays, deletes, edits or downloads anything.
- Auth, score submission and telemetry stay disabled. CRLF files, no `object.Equals`, framework changes go into
  `patches/framework-offline.patch`. Game UI follows `skills/ritsu-ui`.

## Approaches considered

1. **Main components are elements of the interface (chosen by Nathan).** Each main component is a special serialisable element in the
   same layer list as added elements. It keeps its version, style, position and size. Song Select creates its real components and puts
   them in these elements. Reuses the whole Gameplay editor (selection, move, layers, undo, settings column). Cost: Song Select must be
   reorganised so its blocks can live outside their fixed places; the beatmap list and the search are tied to the rest of the screen
   (keyboard, scrolling, selection), which is the main risk.
2. **Song Select keeps its layout; the interface only adjusts it.** Less change in Song Select, but a second editing system for main
   components, no shared layers, and more work for every later screen.
3. **Two complete screens, lazer and stable, with settings.** Rejected: no mixing per component.

## Design

### Song Select's main components

| Component | Lazer version | Stable version |
|---|---|---|
| Beatmap list | `BeatmapCarousel` (exists) | to build: panels drawn with `menu-button-background` and the skin's fonts |
| Beatmap info | `BeatmapTitleWedge` + `BeatmapMetadataWedge` (exist) | `LegacyBeatmapInfoPanel` (exists) |
| Search, sort and groups | `FilterControl` (exists) | `LegacySearchBox`, `LegacyGroupTabs`, `LegacyStableDropdown` (exist) |
| Leaderboard | `BeatmapLeaderboardWedge` (exists) | `LegacyLeaderboard` (exists) |
| Footer (Mode, Mods, Random, Options, player) | `ScreenFooter` buttons (exist) | `LegacyFooter` (exists) |
| Back button | lazer back button (exists) | `LegacyBackButton` (exists, old and new style) |
| Active mods | inside the Mods button (lazer has no separate component) | `LegacyModsList` (exists) |

- **The builder confirms this split from the code** and reports any block that cannot stand alone (for example parts of
  `LegacySongSelectTop` that share state, or the footer being owned by the screen stack rather than by Song Select). Where a block
  cannot be split without changing behaviour, it stays one component and the builder says so.
- **Active mods, lazer version:** my call: none. The component only has a stable version; in lazer mode it is hidden by default.
- **The stable beatmap list is the largest new piece.** My call: it is its own task, after the rest works with the existing versions.
  Until it exists, the beatmap list offers the lazer version only.

### Main component element

- A new serialisable element (name left to the builder) with hidden settings: **which component** (an identifier such as
  `song-select.beatmap-list`) and **which version** (`lazer` or `stable`), plus its style settings.
- **In the real screen**, the element is a frame. Song Select registers its real component for that identifier, and the frame shows it.
  There is one real component per identifier; the screen's logic (filtering, selection, keyboard) is unchanged and keeps talking to
  the same objects.
- **Version change:** the frame swaps the drawn version and moves to that version's default place and size. Undo restores the previous
  version, place and size.
- **Stable versions keep their proportions.** Today the stable mode draws inside a 1366×768 frame and locks the screen's aspect. In an
  interface, each stable component is scaled from that 1366×768 reference on its own, and the screen is not aspect-locked.
- **Uniqueness:** the library never adds a second copy of a main component; picking a version for it replaces the version. Copy, paste
  and duplicate skip main components. Deleting is refused (see Non-goals).
- **Default interface:** without a saved interface, Song Select builds the default one from the "Stable-style song select" option: the
  screen exactly as today, at today's places. My call: in stable mode that keeps the **lazer** beatmap list, as today, even once the
  stable list exists; the stable list is only used when chosen. That default is also what the workshop's Reset gives, and what fills in
  a main component missing from a saved interface.
- **Hiding:** a hidden layer or an opacity of 0 hides a main component's drawing only. My call: main components always stay mounted, so
  the screen's keyboard shortcuts keep working (Song Select already relays some of them when the lazer footer buttons are hidden).

### Style settings

My proposal, per component, confirmed component by component in the plan:

- **Common:** accent colour, text colour, text size, opacity, scale (scale = the element's size, as in Gameplay).
- **Stable versions:** the colour tints the skin's images; text colour and size apply to their text.
- **Lazer versions:** colours replace the component's accent and text colours where the component draws them; settings a component
  has no use for are not shown.
- A setting left unset follows the skin or the game's theme, as today.

### Added elements and library

- The library works like Gameplay's: tabs by kind, generic elements first, then each installed skin's version, placing copies under
  `ritsu/interfaces/pieces` as today.
- **Song Select tabs:** a **Components** tab first, with the versions of the main components (one tile per component and version; a
  click replaces the matching main component's version). Then the tabs of added elements that make sense on Song Select. My call:
  Gameplay-only elements (health bar, combo, accuracy, key counter, judgement counters, hit error meters, song progress) are not
  listed. The builder lists the remaining generic elements per tab from `GetAllAvailableDrawables`.
- Locked layers refuse placing, as in Gameplay. A main component can be moved between layers like any element.

### Storage

- Song Select interfaces are stored apart from Gameplay ones, in `ritsu/interfaces/song-select/`, with the same version format (named
  versions, one active, layers of elements). Shared by profiles, like Gameplay.
- Skins' own Song Select layouts (`GlobalSkinnableContainers.SongSelect`) are read-only and follow the same rule as Gameplay: the
  setting "skin interfaces override" decides, off by default. My call: when the skin's layout wins, it replaces only the **added
  elements**; main components always come from the Ritsu interface (or the default), so the screen keeps its controls.
- The in-game skin editor on Song Select saves to the active Song Select interface, as it does for Gameplay. My call, to keep one rule
  for every screen.

### The Interface Workshop screen

- Opened from the main menu next to the Skin Workshop. My call: a second button under the same menu entry ("skin workshop" /
  "interface workshop"); the builder picks the exact place in `ButtonSystem` and follows `skills/ritsu-ui`.
- **Preview:** a real Song Select, in a mode that reads installed beatmaps and blocks every action that would start a play, open
  another screen, delete, edit, download or change data. It shows real content (the selected beatmap, its scores, the list).
- **Editing, not using.** My call: in the workshop, clicks and drags select, move and resize components, as in Gameplay; the
  components themselves do not react (no typing in the search, no scrolling the list, no button presses), in the normal and the full
  preview alike. Trying the controls is done in the real Song Select.
- **Settings column:** Versions / Layers / Element, as Gameplay. Selecting a main component shows its version choice first, then its style
  settings.
- Shared code with the Skin Workshop (versions list, layers list, library shell, settings rows) is reused, not copied. The builder may
  move shared pieces to a common place.

## Left to the builder

- Names of the new element, the component identifiers and the workshop screen.
- How Song Select registers its real components with the frames, and how the screen's existing layout code is reorganised.
- How the footer, which belongs to the screen stack, is placed in a frame.
- Exact default places and sizes for each version.
- Which generic elements are listed per tab.

## Testing focus

- Without an interface, Song Select is unchanged in lazer and in stable mode (existing Song Select tests stay green).
- With an interface mixing versions (lazer list, stable footer), filtering, selecting, keyboard navigation and starting a play still work.
- Picking a version in the library replaces the component; undo and redo restore it; the component never exists twice.
- Moving and resizing a main component survive save and reload.
- A saved interface with a missing or unknown main component still gives a working screen.
- The option "Stable-style song select" decides only while no Song Select interface is saved.
- The workshop preview changes nothing: no play started, no file written outside `ritsu/interfaces`.
