# Skin Workshop step 4: interfaces — design

Status:
- Drafted 2026-12-06 from the conversation with Nathan, checked by a builder review, and approved by Nathan.
- Revised the same day after Nathan reviewed the first build of part 1 (see "Revision after the first build"). The revision is approved by Nathan ("Oui, mets à jour"); the calls marked as mine remain open to correction.

## Intent

Step 4 of the Skin Workshop (see `2026-12-03-skin-workshop-retouches-design.md`, "Order") lets players arrange the game's screens themselves, in the workshop. Nathan chose on 2026-12-06 to do step 4 before step 3 (skin creation).

The interface belongs to the player, not to the skin:
- People change skins often but want to keep the layout they built.
- Today lazer and Torii save the HUD layout inside the skin, so a player who switches skins loses that layout.
- With a linked osu!lazer folder, moving a counter writes into lazer's data.

Step 4 keeps interfaces in Ritsu's own data, shared by every profile. Each screen can have several saved versions, such as "Competition" and "Relaxed", chosen apart from the skin.

## Decisions made with Nathan (2026-12-06)

- **Interfaces are stored apart from skins**, in Ritsu's data, never written into a skin.
  - Ritsu still reads a layout that a skin carries (`MainHUDComponents.json`, `Playfield.json`, `SongSelect.json`, later others), as the **skin's interface**, without changing it.
  - Writing an interface into a skin, for export with the skin, belongs to step 3.
- **Shared by every profile**, like retouches.
- **Layers are groups of elements**, like layers in an image editor:
  - a layer has a name and holds several elements;
  - the order of the layers decides what is drawn in front;
  - a layer can be hidden, locked (its elements cannot be selected or moved) and moved as a whole;
  - step 5 will place its added icons and effects in these layers.
- **Delivered in parts, one screen at a time.**
  - Part 1 is **Gameplay**. The other screens (song select, main menu, results, mods…) come in later parts, in an order chosen later.
  - The main menu, results and mods screens must first be made arrangeable: today only the HUD, the playfield and song select are.
- **The editor during a run stays.**
  - The skin editor shortcut still opens the editor over the run in progress, on the real HUD, and the run can be resumed.
  - For gameplay zones it saves into the active interface version, and creates one (a copy of what is shown) if there is none.
  - The workshop and the editor during a run edit and save the same versions.

### Revision after the first build (Nathan, 2026-12-06)

The first build put the game's skin editor, with its own window layout, in a separate **Gameplay** tab of the workshop, next to a **Retouches** tab. Nathan found it inconsistent with the rest of the workshop and decided:

- **Gameplay is a category of the workshop, not a separate tab.**
  - It sits in the category list on the left, next to Circles, Sliders, Spinners, Cursor, Sounds and Elements.
  - Later screens are added as more categories (Main menu, Results…).
  - The category is named after the screen: "Gameplay", not "Interface".
- **Same preview, live.** The Gameplay category uses the workshop's gameplay preview, which already shows the draft retouches as they change. The interface draft shows the same way, live.
- **Direct manipulation on the preview.**
  - Clicking an element in the preview selects it.
  - It can then be moved, scaled and rotated there.
- **The selected element's settings go in the workshop's settings column on the right.**
  - These are the settings the editor shows in its right sidebar today: position, anchor and origin, scale, rotation, and the component's own settings.
- **Components come from the workshop's library**, in the centre, instead of the editor's component sidebar.
- **One kind of layer.**
  - The three groups of the first build ("Shared HUD", "osu! HUD", "Playfield") come only from how the game stores the layout, in three containers.
  - The player sees one list of layers for the whole screen.
- **What an element follows is a setting of the element:** "Follows: the screen / the playfield".
  - Following the screen keeps it in the HUD.
  - Following the playfield places it inside the playfield, where it scales and moves with it.
  - The differences between the three containers are explained in "Gameplay containers" below.

Approach A is kept in its intent: the gestures and tools of the existing editor are reused, not rewritten. What changes is that the workshop hosts those tools in its own layout rather than the editor's window.

## Calls I made, open to correction

Nathan heard these on 2026-12-06 and did not object:

- **No change until the player creates an interface.** Until then, a screen shows the skin's layout, or the default one.
- **A new version starts as a copy of what the screen shows at that moment**, with all its elements in one layer.
- **The setting "Skin interfaces override the current interface when they exist"** goes in **User Interface › General** and is off by default.
  - The player's interface therefore wins.
  - A skin with its own layout replaces it only when the setting is on.
- **osu!standard only** in the workshop, like the rest of the workshop. Other rulesets keep the skin's HUD.
- **The skin's interface wins zone by zone.**
  - When the setting is on, a zone the skin lays out itself, even as an empty layout, takes the skin's layout.
  - Zones the skin leaves out keep the player's version.
- **No image drag-and-drop in part 1.**
  - Today, dropping an image imports it into the skin.
  - An element that shows a skin image by name keeps working and shows the current skin's image.
  - Images that belong to an interface come with step 5 (added elements).
- **Undo covers layer operations.**
  - It works on the whole version.
  - **Revert** goes back to the last save.
  - The editor's **Revert to Default** sets the version back to what the screen would show without it: the skin's layout or the default.
- **Song select is unchanged in part 1.**
  - Its layout is still saved in the skin, as Torii does today, including in a linked folder.
  - It moves apart when its own part ships.

Added with the revision, also my calls:

- **"Visible in: every mode / osu! only" is not shown in part 1.**
  - Elements that follow the screen go to the osu!standard HUD, so other rulesets keep the skin's HUD as stated above. While a version is shown in osu!standard, the shared HUD container shows nothing, so no element appears twice.
  - The choice becomes useful when other rulesets are arranged.
  - Corrected while planning (2026-12-06): the first wording sent these elements to the HUD shared by every mode, which would have changed the HUD of the other rulesets.
- **Layer order and the playfield.**
  - The order of the layers is respected between all elements that follow the screen.
  - An element that follows the playfield is always drawn under the HUD, whatever its layer.
  - Within the playfield, the order of the layers is respected among playfield elements.
  - The Layers section shows this, for example with a playfield mark on such elements.
- **Switching "Follows"** moves the element to the other container and converts its position so it stays at the same place on screen.
- **Where the panels go in the Gameplay category.**
  - **Left:** the categories, as in every category.
  - **Centre:** the preview, where elements are selected and moved. **Tab** shows the library of components instead, as it shows the library of skin elements in the other categories. Picking a component adds it to the current layer and returns to the preview.
  - **Right:** the settings column, in three sections from top to bottom: **Versions** (the active one, new, rename, duplicate, delete), **Layers**, and **Element** (the selected element's settings).
  - The small simulation above the settings is not shown for Gameplay: the centre already shows gameplay.
- **The footer keeps its meaning in the Gameplay category.**
  - **Save** (Ctrl+S) writes the retouches and the interface draft.
  - **Reset** (F2) returns the version to what the screen would show without it (Revert to Default); it stays undoable.
  - **Compare** (F3) shows the screen without the version, that is the skin's layout or the default, as Compare shows the skin without retouches.
  - Leaving the workshop or switching skin with unsaved changes asks first, for the retouches and the interface alike.

## Gameplay containers

Gameplay draws arrangeable elements in three containers:

| Container | Where it is drawn | Shown in |
|---|---|---|
| HUD shared by every mode | Over the whole screen | Every ruleset |
| osu!standard HUD | Over the whole screen, same place as the shared HUD | osu!standard only |
| Playfield | Inside the playfield | The ruleset of that playfield |

An element in the playfield:
- is placed relative to the playfield;
- grows and shrinks with it (screen ratio, playfield scale setting);
- moves with it when a mod transforms it (Barrel Roll rotates it with the circles);
- is always drawn under the HUD.

The two HUD containers differ only in which modes show them. The game created the osu!standard one because some elements are placed differently per ruleset (for example, mania's combo counter sits between the columns).

## Part 1 scope: the Gameplay category

### Goals

- A **Gameplay** category in the workshop. It shows the gameplay preview with its HUD and playfield elements. Elements are selected and moved on the preview with the existing editor's gestures (select, box select, move, scale, rotate, anchors, keyboard nudges, copy, paste, delete, undo).
- **Versions:**
  - a list of the player's Gameplay interface versions;
  - create (copying what is shown), rename (double-click, as in Ritsu lists), duplicate and delete, with a confirmation before deleting;
  - choose the active version.
  - The active version applies in gameplay whatever the skin, subject to the setting above.
- **Layers:**
  - one list for the whole screen;
  - add, rename, delete (its elements go to the layer below);
  - reorder by dragging;
  - hide, lock;
  - move selected elements to another layer.
  - Selecting an element in the preview highlights its layer, and the reverse.
- **Element settings** in the settings column, including "Follows: the screen / the playfield".
- **Components** added from the library.
- **Saving:**
  - the workshop's **Save** writes the version;
  - unsaved changes are kept when switching categories or versions;
  - leaving the workshop asks for them, as today in the workshop.
- **Gameplay:**
  - when the HUD and playfield containers load, the game uses the active version if there is one and the setting does not give the skin's interface priority;
  - hidden layers are not drawn;
  - the layer order sets the drawing order, within the limits above.
- **The setting** in User Interface › General.
- **Existing layouts:** layouts already saved in skins keep working as the skin's interface. Nothing is migrated, copied or deleted automatically.

### Non-goals for part 1

- Song select, main menu, results, mods and every other screen.
- Writing an interface into a skin, or exporting it.
- Added elements (icons, effects): step 5.
- Other rulesets, and the "Visible in" choice.
- Per-profile interfaces.

### Anti-goals

- Writing into a skin's files or the realm, in particular a linked osu!lazer folder.
- Losing the layout a player already has in a skin, or silently replacing what they see before they create an interface.
- A second editing tool with different gestures from the existing editor.
- A layout for the Gameplay category that differs from the rest of the workshop.

## How it works

### Storage

- **Files:**
  - `ritsu/interfaces/<screen>/<version ID>.json`, where `<screen>` is `gameplay` in part 1.
  - A version has a stable ID, a name, and its layers in order.
  - Each layer has an ID, a name, hidden and locked flags, and its elements in order.
- **Elements** use the format lazer already uses for one element (`SerialisedDrawableInfo`: type, position, anchor, origin, scale, rotation, settings), plus the container they follow.
  - A version therefore holds anything the existing editor can place, including Torii's exclusive components.
- **The active version** per screen is a Ritsu setting, shared by profiles.
- **Writes** use the same durable write as retouches (`.bak` copy).
- **A file that fails to load** is reported and left on disk, never deleted.
- **Files written by the first build** keep layers per container. They are read and shown as one list of layers. They are written in the new form only when the player saves.

### Lookup in gameplay

- Today a `SkinnableContainer` asks the skin chain for its layout:
  - first as a user lookup (`UserSkinComponentLookup` around `GlobalSkinnableContainerLookup`);
  - then as a plain lookup, where built-in skins such as Argon and the ruleset transformer supply the default layout.
- Ritsu answers that lookup from the active version before the skin does (built in part 1, `RitsuInterfaceLayouts`):
  - when the setting is off, the player's version wins;
  - when it is on, the skin's own layout wins if the skin has one;
  - with no active version, the lookup goes to the skin as today.
- Each container receives the elements that follow it, from every visible layer, in layer order.
- The skin's `LayoutInfos` are never changed.

### Editing tools in the workshop

- The workshop hosts the editor's tools on its own preview, in its own layout. The tools are:
  - the blueprints, with selection, move, scale, rotation and anchors;
  - the element settings;
  - copy and paste;
  - undo.
- The editor's window (menu bar, scene library, sidebars) is not shown in the workshop.
- Saving writes the active interface version, never `SkinManager.Save`. Every path where the editor changes the skin is replaced for gameplay containers (done in part 1's first build):
  - `EnsureMutableSkin`;
  - Revert to Default;
  - image import.
- Song select is still edited with the editor during a run and saved in the skin during part 1.

### What the first build keeps

The first build (commits `8091a01` to `b4c7b6f`) is reused where it fits the revision:

- **Kept:**
  - the version store;
  - the gameplay lookup and the setting;
  - the editor during a run saving to the interface;
  - the edit session (capture, save, undo, layer operations);
  - the workshop preview showing the HUD.
- **Redone:**
  - the Gameplay tab becomes a category;
  - the Layers panel becomes one list in the settings column;
  - the versions list moves to the settings column;
  - the version format moves from layers per container to one list of layers.

## Constraints

- Follow AGENTS.md:
  - never write to linked lazer data, skin files or the realm;
  - explain the shared data;
  - no automatic migrations or deletions.
- Use the Ritsu UI skill for the category, the versions and layers sections and the element settings. Ritsu list conventions apply (double-click to rename, right-click menu).
- Framework changes, if any, go into `patches/framework-offline.patch`.
- Document only verified behaviour in VALIDATION; GUIDE, CHANGELOG and ROADMAP follow the shipped behaviour.

## Left to the builder

- How the editor's tools are extracted so the workshop and the editor during a run share them, without changing their gestures.
- How positions are converted when an element switches between the screen and the playfield.
- The look of the versions, layers and element sections, following the Ritsu UI skill.
- How the library lists components (their previews and names), reusing the existing library view.

## Validation

- **Unit tests:**
  - storage: load, save, a damaged file left in place, stable IDs, a first-build file read as one list;
  - lookup order: version vs skin, the setting on and off, no version;
  - layers: order across containers, hidden layers, "Follows" switching containers and keeping the position on screen.
- **Visual tests:**
  - the Gameplay category: select and move an element on the preview;
  - its settings in the settings column;
  - adding a component from the library;
  - layer operations;
  - the versions section;
  - Save, Reset and Compare.
- **In game:**
  - with a skin that has its own HUD layout, and with a linked osu!lazer folder, confirm the skin's files are unchanged after editing and saving an interface.
