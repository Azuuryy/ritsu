# Interface sets, part 2b: top bar, Play button, Test mode

Date: 2026-12-13. Status: draft for Nathan's approval.
Builds on: `2026-12-07-interface-sets-design.md` (part 2a) and `2026-12-06-interface-workshop-song-select-design.md`
(Play menu, main components).

## Intent

Make the Play menu able to look like osu!stable all the way (no top bar, a stable Play button), keep every part of it free to
mix, and let the player try the interface inside the Interface Workshop without any effect on the game.

## Decisions (Nathan's)

- The **top bar** is a main component of the Play menu, with a lazer version and a stable version that has no bar. It is changed
  on the Play menu only; other screens are unaffected.
- **Stable has no top bar by default, but the player can add one**, and can remove it from a lazer set. Built-in sets stay read
  only: saving a change creates the player's copy.
- The **osu! Play button** is a main component with a lazer and a stable version.
- **Test mode**: the preview reacts to clicks and keys, nothing can be moved, and nothing reaches the game.

## Non-goals

- Tile pictures (2c), added elements (2d), the stable beatmap list (2e).
- A top bar on other screens, a stable-styled top bar, rearranging the buttons inside the bar.
- Trying mods, menus or any other screen in Test mode.

## Constraints

- Never write to skins, the realm or linked osu!lazer data. Test mode writes **nothing at all**, game settings included.
- A player who uses a lazer set and never changes the top bar or the Play button sees no change.
- A missing or broken component falls back to the starting point's default, as in part 2a.
- Auth, score submission and telemetry stay disabled. CRLF C# files, no `object.Equals`, framework changes in
  `patches/framework-offline.patch`. UI follows `skills/ritsu-ui`.

## Approaches

**Top bar.** (a) *Chosen:* lend the game's own toolbar to the Play menu, as the footer is lent. One bar, one set of behaviour.
(b) Hide it and draw a second bar belonging to the Play menu: a duplicate to keep in step.

**Test mode.** (a) *Chosen:* allow a short list of actions that only change what the preview shows. (b) Let everything react and
block the dangerous actions one by one: a single missed action would touch real, possibly linked, data.

## Design

### New main components

| Component | Lazer | Stable | Default with a Lazer / Stable starting point |
|---|---|---|---|
| Top bar | the game's toolbar | nothing | Lazer / Stable |
| Play button | the osu! logo, as today | the skin's `menu-osu` image | Lazer / Stable |

- Both are movable, resizable and styled (opacity, tint) like the other main components, and listed in the library's
  **Components** tab, one tile per version. The stable top bar draws nothing, so it is chosen and undone from the library and
  the Layers list; its tile says **No top bar**.
- Existing player sets do not hold them: they take their starting point's default. A set with a Stable starting point therefore
  loses the top bar and gets the stable Play button (my call, following "Stable has no bar by default").
- A skin without `menu-osu` shows the lazer logo in the stable version (my call).
- The Play button does the same thing in both versions, and follows the footer's place as the logo does today until it is moved.

### Top bar behaviour

- Lent only while the Play menu leads. Leaving it restores the bar's place, size, style and visibility. Unlike the footer, the
  bar is not given back while mod select is open: coming back would move the whole screen (my call, changed while planning).
- **Lazer version:** the screen keeps today's top margin, wherever the bar is moved (my call: moving a component does not reflow
  the others, as with the footer). Auto-hide keeps working.
- **Stable version:** no bar and no top margin. It does not come back on hover or with the toggle shortcut on this screen (my
  call). Shortcuts such as Ctrl+O still open their panels.

### Test mode

- A **Test** footer button (F5) in the Interface Workshop, Play menu only, in the normal and the full preview. Escape leaves Test
  mode first, then behaves as today.
- While on: nothing can be selected, moved or resized; editing footer buttons and the settings column are disabled; the draft is
  kept as it is.
- **Allowed:** scrolling the list and leaderboard, selecting a beatmap (mouse and arrow keys), typing a search, sorting,
  grouping, changing tabs.
- **Everything else does nothing:** play, delete, edit, export, download, collection changes, mods and options, opening a score
  or another screen, context menus, the top bar's buttons, the footer's buttons, Back.
- Sort, group and tab choices are normally saved as game settings: the preview keeps **its own copies**, thrown away with it.
- The selected beatmap, ruleset, mods and music of the game do not change (the preview already has its own).
- A short line over the preview says it is in Test mode and how to leave.

## Left to the builder

- Component identifiers and class names; how the toolbar offers its slot and how the screen margin follows it.
- How the preview gets a top bar of its own (it cannot borrow the game's, which stays above the workshop and acts on the game).
- Where each blocked action is stopped, starting from the preview not receiving it at all.

## Risks

- A second toolbar instance in the preview may register shortcuts or reach the game on its own; it must be inert outside what it
  draws.
- The logo is shared by the whole game; the preview's own logo is hidden today and has to be shown without touching the game's.
- Test mode's list is an allow list: an action found unreachable to block safely stays off, and is reported.

## Testing focus

- Lazer set: Play menu unchanged. Stable set: no bar, no gap; the bar is back on the main menu and after leaving by any path.
- A set with a Stable starting point and the lazer bar shows it; save, reload, undo and redo keep the choice.
- Play button: both versions start the same play; a skin without `menu-osu` falls back.
- Test mode: each allowed action works; Enter, Delete, Shift+Delete, F1, right click, a score click and the bar's buttons change
  nothing; game settings, beatmap, mods, music and files are identical before and after.
