# Interface sets

Date: 2026-12-07. Status: draft for Nathan's approval (builder check by Codex Sol done).
Builds on: `2026-12-06-skin-workshop-interfaces-design.md` (Gameplay interfaces) and
`2026-12-06-interface-workshop-song-select-design.md` (Song Select, now the Play menu; see its "Decisions after part 1b").

## Intent

Nathan wants the whole client customisable, lazer-style, stable-style or any mix of the two, and the display options tied to that
choice. Today each screen keeps its own list of saved versions with its own active one, and two separate options also decide how
screens look: **Legacy (stable-style) song select** (Settings › Torii) and **Results style** (Settings › User Interface › Results:
Default, Modern V2, Legacy). These overlap: a saved Song Select interface already overrides the first option.

An **interface set** replaces all of that: one set holds the interface of every screen of the client, and the player picks one set
for the whole client. Ritsu ships a few sets; the player adds their own, mixing versions freely.

## Decisions (Nathan's, 2026-12-07)

- **A set covers the whole client** ("ça couvre tout le client"): it holds the interface of each screen. The player picks one set.
- **Built-in sets**, read only:
  - **Lazer**: every screen in its lazer version.
  - **Stable**: every screen in its stable version.
  - **g0v0**: a variant of Lazer whose results screen uses the **Modern V2 (g0v0)** style; the score simulation follows it.
- **Player sets** are added to the list. A set is not "lazer" or "stable": each component takes whichever version the player wants.
- **The set choice replaces the separate display options** ("Legacy (stable-style) song select" and "Results style"). The old rule
  "a saved interface ignores the option" goes away: the option *is* the set.
- **Approach A (below):** a set is one file holding every screen.
- **Gameplay is part of the set.** The setting "skin interfaces override the current interface" stays as it is.
- **Results are not arrangeable yet.** Until they are, a set only records the results **style** (Default, Modern V2, Legacy). A player
  set picks it in a **Results** category of the Interface Workshop, with only that choice for now.
- **Existing versions become player sets**, completed from Lazer for the screens they lack; the active set is built from the current
  settings.
- Later (not this part): the score simulation will use exactly the results interface of the set, with scores that can be simulated.
- Order: interface sets are part **2a**. Then 2b (top bar with a lazer version and a stable version that has no bar, the osu! Play
  button, Test mode), 2c (library tile pictures), 2d (added elements), 2e (stable beatmap list).

## Goals

- One **Interface set** choice for the whole client, in the settings and in both workshops.
- Three built-in sets that reproduce exactly what the client does today with the matching options:
  - Lazer = stable song select off, results Default, no Gameplay or Song Select interface;
  - Stable = stable song select on, results Legacy, no Gameplay or Song Select interface;
  - g0v0 = Lazer with results Modern V2.
- Player sets that hold, per screen, what a saved version holds today (layers, elements, main component versions and places), plus
  the results style.
- Switching sets changes every screen at once, as switching the old options does today.
- The existing saved versions and settings carry over without the player losing anything.

## Non-goals (part 2a)

- Arranging the results screen, the simulation using the results interface, other screens (mod select, profile).
- The top bar, the osu! Play button, Test mode, tile pictures, added elements on the Play menu, the stable beatmap list (2b-2e).
- Sharing or exporting sets.
- Changing the score simulation: in 2a it keeps its current Modern V2 look whatever the set (my call; following the set comes with
  the results interface).
- The other Torii display options (stable font, unslanted song select) stay separate settings.
- Per-profile sets: sets stay shared by every profile, as interfaces are today.

## Anti-goals

- Choosing a built-in set must look exactly like today's matching options; a player who never opens the workshop must see no change.
- No set may break a screen: a set missing a screen, or holding a broken one, falls back to that screen's default for the set's
  starting point (below).
- Nothing is written to skins, the realm or linked osu!lazer data.

## Constraints

- **Storage stays in Ritsu's own data**, next to today's interfaces (`ritsu/interfaces/`). The conversion of existing versions writes
  only new files there; **the old `gameplay/` and `song-select/` folders are left in place, unchanged** (no deletion), so going back
  to an older build still finds them.
- The conversion runs once and is recorded, like the other one-time Ritsu settings conversions in `OsuGameBase`.
- Auth, score submission and telemetry stay disabled. CRLF C# files, no `object.Equals`, framework changes in
  `patches/framework-offline.patch`. Game UI follows `skills/ritsu-ui`.

## Approaches considered

- **A — a set is one file holding every screen (chosen).** The workshops' **Versions** list becomes a **Sets** list, the same in both
  workshops. One notion for the player: a set. Cost: a version can't be shared between two sets (duplicate the set instead).
- **B — a set points to per-screen versions.** Keeps today's per-screen versions; a set says "Play menu = version X, Gameplay =
  version Y". Versions can be reused across sets, but the player must understand two levels and two lists. Rejected: Nathan's idea
  is "a set = the whole client".

## Design

### What a set holds

- An ID (stable, internal), a name, and for each screen an entry:
  - **Gameplay**: what a Gameplay version holds today, or nothing (the skin's own HUD, as with no active version today).
  - **Play menu**: a **starting point**, Lazer or Stable, and optionally a layout (what a Song Select version holds today).
    - The starting point plays the role of the old "Legacy (stable-style) song select" option for this screen: it chooses the
      default version of each main component, whether the bottom bar uses the skin's images, and, while the set has no layout for
      the screen, the 1366×768 shape of the stable screen.
    - With a layout, the layout decides the components as it does today.
  - **Results**: a style, Default, Modern V2 or Legacy.
- Built-in sets are defined in code, not stored as files: Lazer (Play menu: Lazer, no layout; Gameplay: nothing; Results: Default),
  Stable (Play menu: Stable, no layout; Gameplay: nothing; Results: Legacy), g0v0 (as Lazer, Results: Modern V2).
- Screens added later get an entry per set the same way, with a default for each built-in set.

### Storage

- Player sets: one file per set under `ritsu/interfaces/sets/`, plus the active set's ID, as today's per-screen stores do.
- The pieces store (`ritsu/interfaces/pieces`) is unchanged and shared by every set.

### Choosing the set

- **Settings › User Interface** gets an **Interface set** dropdown listing the built-in sets first, then the player's sets.
- It replaces the **Legacy (stable-style) song select** and **Legacy footer** checkboxes (Settings › Torii), and the **Results
  style** dropdown with its twin **Legacy (stable-style) results screen** checkbox; all are removed from the settings (Nathan,
  2026-12-07: a lazer Play menu with the stable bottom bar is a mix that an interface already holds).
- The Modern V2 notice on the results screen presents the **g0v0** set; its **Lazer Classic** and **Torii (Stable)** buttons switch
  to the **Lazer** and **Stable** sets (Nathan, 2026-12-07).
- The places that switched the stable song select on or off (the first-run options screen and the stable song select hints) switch
  between the **Lazer** and **Stable** sets instead.
- Code that reads the old options keeps a single source: the active set. Whether the old configuration values stay as values derived
  from the set or are replaced everywhere is left to the builder; the player can no longer change them apart from the set.

### Editing sets in the workshops

- The **Versions** section of both workshops becomes **Sets**, with the same list in both. It works as **Versions** does today
  (selecting, creating, renaming, deleting, Save, Reset), with these differences:
  - built-in sets are marked and can't be renamed, deleted or changed;
  - changes to a built-in set are a draft, as today; **Save** creates a copy named after it ("Stable (copy)") holding the changes,
    and the copy becomes the selected and active set; discarding the draft leaves nothing behind. The **Results** style choice works
    the same way (my call: the player never edits a built-in set by mistake, and nothing switches before Save);
  - a new set starts as a copy of the selected set.
- The Skin Workshop's **Gameplay** category edits the Gameplay entry of the selected set; the Interface Workshop's **Play menu**
  category edits its Play menu entry; a new **Results** category in the Interface Workshop holds only the **Style** choice.
- The **Song Select** category is renamed **Play menu** here (display only: the internal identifiers stay).
- The Play menu category has a **Starting point** row (Lazer or Stable). Changing it in a set with a layout resets the Play menu
  layout to the new starting point's defaults, as one undoable change in the draft; the set's other screens are kept (my call).
- For a Play menu without a layout yet, the workshop shows the starting point's defaults, and the first change creates the layout
  from them.
- The in-game skin layout editor (**Ctrl+Shift+S**) saves into the active set; on a built-in set it creates the copy as above and
  makes it active (my call).

### Conversion of existing data (once)

- Each saved Gameplay version and each saved Song Select version becomes a player set named after it, its other screens taken from
  Lazer; the Play menu's starting point is the current "Legacy (stable-style) song select" value.
- The active state becomes the active set:
  - if the current options and active versions match a built-in set exactly (no active version, and stable song select and results
    style as in Lazer, Stable or g0v0), that built-in set is active;
  - **Legacy footer** on with the stable song select off counts as no match: **My interface** gets a lazer Play menu layout whose
    bottom bar and **Back** button are stable;
  - otherwise a player set **My interface** is created from the active Gameplay version, the active Song Select version, the current
    stable song select value as the starting point and the current results style, and becomes active. The two per-version sets
    above that it combines are still created (my call: nothing goes missing from the list).
- The old folders are left in place.

## Left to the builder

- Class and file names, the set file format and its version number.
- How the existing stores are reshaped into the set store, and how screens read their entry.
- Whether the old configuration values are kept as derived values or removed from the code.
- The exact look of the Sets section and of the built-in marker, following `skills/ritsu-ui`.

## Testing focus

- Each built-in set gives exactly today's screens with the matching options (lazer song select, stable song select at 1366×768 with
  the skin's footer, results Default / Legacy / Modern V2), and Gameplay as with no active version.
- Switching the set changes the Play menu, Gameplay and results together; an open screen follows as it does for the old options.
- Changing a built-in set in either workshop or in the in-game editor creates a copy; the built-in set is unchanged.
- The conversion: saved versions become sets; the active state becomes the matching built-in set or **My interface**; the old folders
  are unchanged; running again does nothing.
- A set file that is missing a screen, unreadable or of an unknown format leaves the client on working defaults.
- The settings no longer show the two old options; the first-run screen and the hints switch sets.
