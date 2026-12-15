# Skin Workshop: save as a new skin

Status: approved by Nathan on 2026-12-14 (portable version). Not implemented.

## Intent

Saving in the Skin Workshop only writes Ritsu retouches (`ritsu/skins/<id>/`). Nathan wants to
create new skins from the client: a real skin that carries the changes, can be exported as `.osk`
and works in other clients. This is the first part of roadmap step 3 (skin creation).

## Goals

- **Save as new skin** in the workshop, with a name and an author.
- Everything a Legacy skin can express is written into the new skin's own files.
- What only Ritsu can draw follows the new skin as retouches, and the player is told what that is.

## Non-goals

- A blank skin made from scratch, and "recipe" skins (later parts of step 3).
- Baking tints, gradients or scales into image pixels.
- Making Argon or Triangles portable: they are drawn in code.

## Anti-goals

- Changing the source skin's files, database entry or saved retouches.
- Losing `skin.ini` settings. `LegacySkinEncoder` only writes the keys it lists, so the copy's
  `skin.ini` is edited as text: only the changed lines differ from the source.

## Approaches

- **A. Copy and bake (chosen).** New skin, portable changes written into its files, the rest kept as
  retouches. Works outside Ritsu for everything Legacy supports.
- B. Copy the skin and its retouches. Much smaller, but the changes are invisible outside Ritsu.
- C. A, plus baking tints, scales and gradients into images. Much more work, and still approximate.

## Design

### Where it is

A **Save as new** footer button next to **Save** (Ctrl+Shift+S). It opens a dialog with a name
(proposed: `<source name> (modified)`, made unique) and an author (proposed: the source's). The
dialog lists what will only show in Ritsu, and, with a linked osu!lazer folder, says that the new
skin also appears in lazer. It is available whether or not there are unsaved changes, on the skin
categories. It is disabled for the "random skin" entry.

### What happens

The current draft (saved or not) is applied to a copy of the source skin. The source keeps its saved
retouches; its unsaved draft is dropped, since it now lives in the new skin. The workshop then
selects the new skin. The player's current gameplay skin does not change.

A failure leaves no half-made skin, keeps the draft, and shows a notification.

### What goes where (Legacy sources)

| Draft | New skin | Kept as retouch |
|---|---|---|
| Replaced images | The element's file, replacing the source's SD, `@2x` and animation files of that element | no |
| Replaced sounds | The sample's file, replacing the same name in other formats | no |
| `skin.ini` values carried by library components | `skin.ini` | no |
| Fixed combo, slider track/border/ball and spinner background colours | `skin.ini` `[Colours]` | no |
| Gradient or exact colours of the above | Their rest colour in `skin.ini` | yes |
| Hidden approach circles, hit lighting, follow points, cursor trail | Transparent images | no |
| Hidden hit circle numbers | Transparent digit images under the skin's hit circle prefix | no |
| Sizes, thickness, border width, cursor size/tint/pressed/trail shape, approach circle colour, health/score/combo colours, judgement colours, kiai flash | nothing | yes |

A retouch that turns something back on (`true`) over a source that lacks it stays a retouch.

### Other sources

- **Classic** (built in, no files): a Legacy skin holding only the changes; other clients use their
  default skin for the rest.
- **Argon, Argon Pro, Triangles**: a Ritsu copy of the skin with its retouches. The dialog says it
  cannot be used outside Ritsu.

## Left to the builder

How the files are assembled and imported, the dialog's layout (following the Ritsu UI skill), and
the tests. Verification: unit tests for the baking (source files in, new files and remaining
retouches out), a test that the source is unchanged, and an import round trip of the exported `.osk`.
