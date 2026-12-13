# Stable beatmap list (interface sets, part 2e)

Date: 2026-12-13. Status: draft for Nathan's approval.
Builds on: `2026-12-06-interface-workshop-song-select-design.md` (main components) and `2026-12-07-interface-sets-design.md`.

## Intent

The Play menu's **Beatmap list** is the only component without a stable version, so a stable screen still shows lazer's list.
Give it one that looks like osu!stable's, drawn by the skin, and let Nathan compare two ways of moving it before keeping one.

## Approaches

1. **The same list with stable panels.** Selection, search, groups, keyboard and scrolling stay lazer's; only the drawing,
   spacing and curve change. Least work, one behaviour to maintain.
2. **A list of its own that moves like stable.** Closer to stable, more to build and maintain.
3. Restyling the lazer panels per version. Rejected: two styles tangled in one class, and the result stays close to lazer.

**Nathan's choice: build 1 and 2, then compare.**

My call on how: the panels are built once and used by both. Option 2 is a list derived from the current one that replaces only
its movement. Filtering, sorting, grouping and selection are not written twice: they do not differ between the two, so copying
them would add nothing to the comparison.

## Design

### What the stable list shows (both options)

- One panel per beatmap set, difficulty and group header, drawn with the skin's `menu-button-background`, tinted by state:
  set not played, set already played, difficulty of the open set, selected, group header. The classic skin's image when the skin
  has none.
- On a set or difficulty: background thumbnail, mode icon, title, `artist // mapper`, difficulty name, the star row (`star`
  image) and the local rank letter (`ranking-X-small`) when there is a score.
- Text colours from the skin's `SongSelectActiveText` and `SongSelectInactiveText`, stable's defaults otherwise.
- Stable's spacing and overlap, in the stable screen's 1366×768 space, at the right of the screen. The selected panel sticks out
  to the left, and so does the one under the cursor.
- A click selects, a click on the selected difficulty plays, right-click opens the same menu as lazer's panels.
- My call: no update button and no spread dots on stable panels.

### The two movements

| | A: lazer's movement | B: stable's movement |
|---|---|---|
| Curve | lazer's circle | stable's: panels further from the middle move right |
| Scroll | lazer's | stable's glide after the wheel or a drag, right-drag jumps to the place |
| Opening a set | lazer's | difficulties slide out from the set's panel |
| Selected and hovered | move left | move left, eased as stable does |

Nathan's osu!stable is the reference for B; the table is my reading of it, to be corrected in game.

### Choosing while comparing

- **Settings › Debug › Stable list movement**: **Lazer** (default) or **Stable**. It applies wherever the stable list shows,
  including the workshop preview, without a restart.
- Temporary: once Nathan picks, the other movement and the setting are removed.

### In the sets and the workshop

- **Beatmap list** offers **lazer** and **stable** under **Version** and in the library, with its picture. A set with a **Stable**
  starting point now gets the stable list unless it says otherwise; lazer sets are unchanged.
- It can be moved, resized, hidden and styled like the other components, and reacts in **Test** mode as the lazer list does.
- The **Stable** built-in set and **Legacy** screens therefore show it everywhere they showed lazer's list.

## Goals and non-goals

Goals: a stable list usable to play (mouse, keyboard, search, sort, groups, random), looking like the skin intends; a real
comparison of the two movements.

Not here: added elements (2d), stable's mode-specific panels beyond osu!standard, its star-by-star filling animation and panel
sounds beyond the ones the game already plays, a stable look for the no-results message.

## Anti-goals

- A lazer set must look and behave exactly as before.
- The stable list must not stutter more than the lazer one on a large library: panels stay pooled, pictures load off the update
  thread.

## Constraints

Never write to skins, the realm or linked osu!lazer data. Auth, score submission and telemetry stay disabled. CRLF C# files, no
`object.Equals`, no new packages, framework changes in `patches/framework-offline.patch`. UI follows `skills/ritsu-ui`.

## Left to the builder

Class names; how the list in use is swapped when the version or the setting changes without losing the selection; how the skin's
colours are read; the exact figures of spacing, curve and easing, taken from stable's behaviour and adjusted on Nathan's review.

## Risks

- Stable's exact movement can only be judged by eye: B may need several rounds.
- Song Select talks to one list object; swapping it must keep the selection, the filter and the keyboard working. This gets a
  test for each.
