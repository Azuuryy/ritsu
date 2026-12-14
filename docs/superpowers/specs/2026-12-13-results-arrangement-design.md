# Arrangeable results screen (Interface Workshop) — design

Status: approved by Nathan on 2026-12-13 (approach A). Amended on 2026-12-14, with Nathan's agreement, to reuse the stable results
pieces osu!lazer added since (see "Reused from osu!lazer").

## Intent

The Interface Workshop's **Results** category should arrange the results screen as the Play menu category arranges Song Select:
the real screen as the preview, its main blocks moved, resized and styled, each in its **lazer** or **stable** version, mixed
freely. Today the category only picks a style and reorders the sections of the lazer card.

## Approaches

- **A — main components, like the Play menu (chosen).** Reuses the frames, slots, library, versions and history already built.
  Largest: the results screen has to give its blocks to slots.
- **B — placement only, one style for the whole screen.** Much less work, no mixing.
- **C — more reordering and hiding inside the lazer card.** Small, far from what the Play menu does.

## The blocks

| Block | Lazer version | Stable version |
|---|---|---|
| Map and player | player, title, difficulty | the black header strip, its three lines (map, mapper, "Played by") and `ranking-title` |
| Score and judgments | total score, hit counts, combo, accuracy, pp | lazer's `LegacyRankingPanel`: `ranking-panel` with its counts, combo and accuracy |
| Rank | the accuracy circle | lazer's `LegacyRankingGrade`: the skin's large rank letter, with `applause` |
| Graph | the detailed statistics, scrolling inside the block | lazer's `LegacyRankingHealthGraph`: `ranking-graph` and the health line, with its tooltip |
| Perfect | none | lazer's `LegacyRankingPerfectIndicator`: `ranking-perfect`, shown for a full combo |
| Mods | the mods of the score | the mod icons, as stable places them |
| Buttons | the bottom bar's buttons | lazer's retry and watch replay buttons: `ranking-retry` / `ranking-replay`, else `pause-retry` / `pause-replay` |
| Back | the back button | the skin's back button |
| Other scores | the list of the map's other scores | none |

- Score, judgments, combo and accuracy stay **one** block: a skin paints their places in one image.
- Perfect and Mods are blocks of their own, as lazer splits them. The lazer starting point hides Perfect (it has no lazer version)
  and shows Mods where the card shows them today.
- lazer's online ranking button is not taken: it opens an online page, and Ritsu's online features stay off.
- The stable online ranking page (LOCAL / ONLINE / BEATMAP) is not a block. It stays the second page, reached by scrolling, when
  the starting style is Legacy.
- **Modern V2** stays a whole style: picking it shows it as today, with nothing to arrange.

## Behaviour

- The set's Results style (Default or Legacy) becomes the **starting point**: it gives each block its default version and place.
- An interface set with no results layout looks **exactly** as today. The arranged screen applies only once the player has saved a
  layout. Reset goes back to that.
- Each block has the Play menu's settings: position, size, opacity, tint, version. Stable versions keep their proportions.
- A block is never removed; opacity 0 hides it. Keyboard shortcuts (Esc, retry) work whatever is hidden.
- In a lazer arrangement, the card and the click that opens the graphs are replaced by the blocks. The graph block is hidden by
  default with the lazer starting point, and shown with the stable one.
- Clicking a score in **Other scores** changes the score every block shows.
- Selecting **Modern V2** keeps the saved layout in the set, unused.
- A missing or broken block entry falls back to its default version and place; a results screen never fails to open because of a layout.
- The layout applies to **solo results** (after a play, replay, spectating, and from the leaderboard). Multiplayer and playlist
  results, and the Simulate screen, keep their current look. (My call.)
- The drag-to-reorder of the card's sections is removed from the editor, replaced by free placement. A saved order still applies to
  the unarranged lazer card. (My call.)

## Reused from osu!lazer

osu!lazer is building a new results screen (ppy/osu#39311 and the pull requests before and after it, October to December 2026). Its
stable pieces live in `osu.Game/Screens/RankingV2/Legacy/`, and `LegacySkin` places them with positions taken from peppy's public
osu-stable-reference. Ritsu's base only has the background overlay. What we take:

- **The stable pieces** listed in the table above, copied with their ppy copyright header (MIT), adapted to Ritsu's base where an API
  they use is missing. They become the stable versions of the blocks.
- **Their default stable places**, including the skin-version rule: a skin whose `Version` is above 1 places the panel, graph,
  perfect indicator and rank lower than an older skin.
- **The entrance order**: each piece has an animation group, and the groups appear one after the other.

What we leave:

- **The rest of their screen** (`SoloResultsScreenV2`, the Argon pieces, the extended statistics pages): its author calls it far from
  done, and it is hidden behind a setting in lazer.
- **Layouts saved in the skin.** lazer arranges the screen in its skin editor and writes the layout into the skin. Ritsu stores its
  arrangement in its own interface sets and never writes a skin, so a linked lazer skin is never changed.

With these pieces, the **Legacy style** of the results screen is built from them, arranged or not, and no longer from Ritsu's own
`LegacyRankingPanel` (inherited from Torii). The second page (LOCAL / ONLINE / BEATMAP) and the Default and Modern V2 styles are
unchanged. (My call: two stable drawings of the same screen would drift apart, and lazer's follows the skin version and the
`ranking-retry` / `ranking-replay` images that Ritsu's ignores.)

## Editor

The preview is the real results screen with an example score and example graph data: no network request, no medal, no replay
export, no favourite, nothing written. Interaction matches the Play menu category: select, drag, resize, the library of blocks with
both versions, undo and redo, test mode, save.

## Data

`RitsuInterfaceSet` gains an optional results layout stored like the Play menu's (`RitsuInterfaceVersion`), ignored when absent.
The frames need a skin container entry for the results screen: it is added exactly as lazer names it (`GlobalSkinnableContainers.Results`,
last), so taking lazer's code later meets no clash. A `Results` layout found in a skin (written by lazer's editor) is not read.
Sets and their export keep working; built-in sets stay read only and have no layout.

## Steps

0. lazer's stable pieces in Ritsu, and the Legacy style built from them (checked by Nathan in game on its own).
1. Real preview, and placement of the blocks in the starting style's version (move, resize, opacity, tint, save, reset).
2. Per-block lazer/stable choice and the library pictures.

Nathan checks each step in game. Docs are updated after that review.

## Not included

Added elements (images, texts) on the results screen, Modern V2 blocks, multiplayer and playlist results, the mod select and
profile screens.

## Risks

- The lazer card animates its own counters and circle; blocks taken out of it must keep or drop those entrances cleanly.
- lazer's pieces were written against a newer base (localised setting names, placement rules, text components). Missing APIs are
  added or the pieces adapted; any change to them is listed in the commit so a later update from lazer can be compared.
- The Legacy style changes look with step 0. Nathan compares it with stable before step 1 starts.
- lazer's pieces are unfinished upstream too (the author lists an F rank shown as D). Known upstream defects are checked on our copy.

## g0v0 version (approved by Nathan on 2026-12-14)

Modern V2 is no longer a whole style: it is a third version of the blocks, mixed with lazer's and stable's, and the starting point
of a set whose Results style is **Modern V2**. This replaces "Modern V2 stays a whole style" above.

| Block | g0v0 version |
|---|---|
| Map and player | the map's header: title, artist, difficulty, mapper, status, favourite |
| Score and judgments | total score, personal best, accuracy, combo, pp, judgments |
| Rank | the accuracy circle |
| Perfect | the full combo badge |
| Mods | the row of mods |
| Graph | the details: statistics and play progression |
| Buttons, Back | the bottom bar's buttons, and its back button |
| Player (new, g0v0 only) | avatar, name, date, pp change, and the position with the choice of another score |

- With the g0v0 starting point, each block starts where Modern V2 draws it; a set without a saved layout keeps today's screen.
- Graph is hidden by default, as Modern V2 opens it on demand: the **Details** button and a click on the circle open it over the
  rank, and Escape closes it. (My call.) Once the player has placed the Graph block, it stays shown.
- The **Ranking** button opens the Player block's list of scores.
- A block whose version differs from the starting point's is kept: before, a layout dropped a block without a version of its own
  starting point (Perfect in a lazer layout, Other scores in a stable one).
