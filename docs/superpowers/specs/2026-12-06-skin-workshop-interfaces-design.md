# Skin Workshop step 4: interfaces — design

Status: drafted 2026-12-06 from the conversation with Nathan, checked by a builder review; awaiting his approval.

## Intent

Step 4 of the Skin Workshop (see `2026-12-03-skin-workshop-retouches-design.md`, "Order") lets players arrange the game's screens themselves, in the workshop, one tab per screen. Nathan chose on 2026-12-06 to do step 4 before step 3 (skin creation).

The interface belongs to the player, not to the skin. People change skins often but want to keep the layout they built. Today lazer and Torii save the HUD layout inside the skin. A player who switches skins loses that layout, and with a linked osu!lazer folder, moving a counter writes into lazer's data. Step 4 keeps interfaces in Ritsu's own data, shared by every profile. Each screen can have several saved versions, such as "Competition" and "Relaxed", chosen apart from the skin.

## Decisions made with Nathan (2026-12-06)

- **Interfaces are stored apart from skins**, in Ritsu's data, never written into a skin. Ritsu still reads a layout that a skin carries (`MainHUDComponents.json`, `Playfield.json`, `SongSelect.json`, later others), as the **skin's interface**, without changing it. Writing an interface into a skin, for export with the skin, belongs to step 3.
- **Shared by every profile**, like retouches.
- **Layers are groups of elements**, like layers in an image editor:
  - a layer has a name and holds several elements;
  - the order of the layers decides what is drawn in front;
  - a layer can be hidden, locked (its elements cannot be selected or moved) and moved as a whole;
  - step 5 will place its added icons and effects in these layers.
- **Approach A:** the Gameplay tab reuses the existing skin layout editor (selection, move, scale, rotation, anchors, component toolbox, undo) on the workshop's preview. Only where the layout is saved changes, and a **Layers** panel is added. Approach B (a new editor) was rejected because it would redo working tools. Approach C (keep the editor separate and only change where it saves) was rejected because it leaves the editor outside the workshop.
- **Delivered in parts, one screen at a time.** Part 1 is the **Gameplay** tab. The other screens (song select, main menu, results, mods…) come in later parts, in an order chosen later. The main menu, results and mods screens must first be made arrangeable: today only the HUD, the playfield and song select are.

## Calls I made, open to correction

Nathan heard these on 2026-12-06 and did not object:

- **No change until the player creates an interface.** Until then, a screen shows the skin's layout, or the default one.
- **A new version starts as a copy of what the screen shows at that moment**, with all its elements in one layer.
- **The setting "Skin interfaces override the current interface when they exist"** goes in **User Interface › General** and is off by default. The player's interface therefore wins; a skin with its own layout replaces it only when the setting is on.
- **osu!standard only** in the workshop, like the rest of the workshop. Other rulesets keep the skin's HUD.

After a builder check of this document (2026-12-06), also my calls:

- **A layer belongs to one zone.** Gameplay has three containers drawn apart: the HUD shared by every ruleset, the osu!standard HUD, and the playfield, which has its own bounds and rotation. The Layers panel shows one section per zone, and layers order elements within their zone.
- **The skin's interface wins zone by zone.** When the setting is on, a zone the skin lays out itself, even as an empty layout, takes the skin's layout. Zones the skin leaves out keep the player's version.
- **No image drag-and-drop in part 1.** Today, dropping an image imports it into the skin. An element that shows a skin image by name keeps working and shows the current skin's image. Images that belong to an interface come with step 5 (added elements).
- **Undo covers layer operations.** It works on the whole version, not one zone. **Revert** goes back to the last save. The editor's **Revert to Default** sets the version back to what the screen would show without it: the skin's layout or the default.
- **Song select is unchanged in part 1.** Its layout is still saved in the skin, as Torii does today, including in a linked folder. It moves apart when its own part ships.

## Part 1 scope: the Gameplay tab

### Goals

- A **Gameplay** tab in the workshop header, next to the existing retouch view. It shows the gameplay preview with its HUD and playfield elements, and the layout editor's tools on it.
- **Versions:**
  - a list of the player's Gameplay interface versions;
  - create (copying what is shown), rename (double-click, as in Ritsu lists), duplicate and delete, with a confirmation before deleting;
  - choose the active version.
  - The active version applies in gameplay whatever the skin, subject to the setting above.
- **Layers panel:**
  - add, rename, delete (its elements go to the layer below, or are deleted after a confirmation; the builder chooses which, see "Left to the builder");
  - reorder by dragging;
  - hide, lock;
  - move selected elements to another layer.
  - Selecting an element in the preview highlights its layer, and the reverse.
- **Saving:** **Save** writes the version; unsaved changes are kept when switching tabs or versions, and leaving the workshop asks for them, as today in the workshop.
- **Gameplay:**
  - when the HUD and playfield containers load, the game uses the active version if there is one and the setting does not give the skin's interface priority;
  - hidden layers are not drawn;
  - the layer order sets the drawing order.
- **The setting** in User Interface › General.
- **Existing layouts:** layouts already saved in skins keep working as the skin's interface. Nothing is migrated, copied or deleted automatically.

### Non-goals for part 1

- Song select, main menu, results, mods and every other screen.
- Writing an interface into a skin, or exporting it.
- Added elements (icons, effects): step 5.
- Other rulesets.
- Per-profile interfaces.

### Anti-goals

- Writing into a skin's files or the realm, in particular a linked osu!lazer folder.
- Losing the layout a player already has in a skin, or silently replacing what they see before they create an interface.
- A second editing tool next to the existing one, with different gestures.

## How it works

### Storage

- `ritsu/interfaces/<screen>/<version ID>.json`, where `<screen>` is `gameplay` in part 1. A version has a stable ID, a name, and its layers. Each layer has an ID, a name, hidden and locked flags, and its elements in order.
- Elements use the format lazer already uses for one element (`SerialisedDrawableInfo`: type, position, anchor, origin, scale, rotation, settings). A version therefore holds anything the existing editor can place, including Torii's exclusive components.
- A version keeps the HUD and playfield parts apart, as the skin layout does (`MainHUDComponents` and `Playfield` targets, osu!standard ruleset).
- The active version per screen is a Ritsu setting, shared by profiles.
- Writes use the same durable write as retouches (`.bak` copy). A file that fails to load is reported and left on disk, never deleted.

### Lookup in gameplay

- Today a `SkinnableContainer` asks the skin chain for its layout: first as a user lookup (`UserSkinComponentLookup` around `GlobalSkinnableContainerLookup`), then as a plain lookup, where built-in skins such as Argon and the ruleset transformer supply the default layout (`SkinnableContainer.cs:51`, `ArgonSkin.cs:102`).
- Ritsu answers that lookup from the active version before the skin does:
  - when the setting is off, the player's version wins;
  - when it is on, the skin's own layout wins if the skin has one;
  - with no active version, the lookup goes to the skin as today.
- The answer builds the layers in order into the container, skipping hidden layers.
- Where this hook lives is left to the builder, with one constraint: it must work whatever the current skin, and must not change the skin's `LayoutInfos`. The retouch design notes that some pieces bypass a separate skin source; the HUD containers do go through the normal lookup, which the builder must confirm.

### The editor in the workshop

- The Gameplay tab hosts the existing `SkinEditor` tools on the workshop's own preview, with the HUD shown. Its save writes the active version instead of calling `SkinManager.Save`.
- Every path where the editor changes the skin must be replaced for gameplay zones, not only Save:
  - `EnsureMutableSkin` at startup (`SkinEditor.cs:476`);
  - **Revert to Default**, which removes the skin's layout entries (`SkinEditor.cs:574`);
  - image import (`SkinEditor.cs:743`).
- **The editor during a run stays (Nathan, 2026-12-06).** The skin editor shortcut still opens the editor over the run in progress, on the real HUD, and the run can be resumed. For gameplay zones it saves into the active interface version, and creates one (a copy of what is shown) if there is none. The workshop's Gameplay tab and the editor during a run edit and save the same versions.
- Song select is still edited with this editor and saved in the skin during part 1 (see the calls above).

## Constraints

- Follow AGENTS.md:
  - never write to linked lazer data, skin files or the realm;
  - explain the shared data;
  - no automatic migrations or deletions.
- Use the Ritsu UI skill for the tab, the versions list and the Layers panel. Ritsu list conventions apply (double-click to rename, right-click menu).
- Framework changes, if any, go into `patches/framework-offline.patch`.
- Document only verified behaviour in VALIDATION; GUIDE, CHANGELOG and ROADMAP follow the shipped behaviour.

## Left to the builder

- Where the gameplay lookup hook sits, within the constraint above.
- How the editor is hosted on the workshop preview: reuse `SkinEditor` as is, or extract its tools. The gestures and tools the player sees must stay those of the current editor.
- What deleting a layer does with its elements: move them to the layer below, or delete them after a confirmation.
- The look of the versions list and Layers panel, following the Ritsu UI skill.
- How a version is copied from what the screen shows (skin layout or ruleset default).

## Validation

- Unit tests:
  - storage: load, save, a damaged file left in place, stable IDs;
  - lookup order: version vs skin, the setting on and off, no version;
  - layers: order, hidden layers.
- Visual tests:
  - the Gameplay tab with the editor on the preview;
  - layer operations;
  - the versions list.
- In game:
  - with a skin that has its own HUD layout, and with a linked osu!lazer folder, confirm the skin's files are unchanged after editing and saving an interface.
