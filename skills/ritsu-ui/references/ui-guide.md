# Ritsu desktop UI guide

Use native osu!framework controls and the client’s existing visual vocabulary. Start with Song Select for browsing and filters, the mod picker for game configuration, and results for score hierarchy. Coloured emphasis should indicate the current action, a state change or the headline result. Pair colour with a readable label.

For a tool such as score simulation, show the map title and difficulty first. Group mode and mods under setup. Give judgement fields their own section with labels aligned before the controls. Give simulated PP a distinct placement and show rank, accuracy and combo as supporting values. Keep a single primary Calculate action and put Reset and Back nearby. This layout was reviewed and approved in game; see the approved score simulation section below.

Reuse the client’s standard text boxes, dropdowns, scroll containers and buttons. Test game scaling and a narrow window before adopting a fixed width. Prefer inspecting the normal entry point with a representative map, keyboard input and a loading or invalid state over a static mockup.

When a design is approved, record the concrete convention, why it helps and a link or screenshot from an approved screen. Avoid adding speculative rules.

## Approved: score simulation (`/visualize`, Song Select footer, F4)

Validated by Nathan in game. Reference implementation: `client/osu.Game/Commands/RitsuSimulationScreen.cs`. When a new tool shows score-like data, start from this screen rather than from a vertical form.

- **Follow Modern V2 results, adapted to the tool.** Reuse its geometry: slanted wedges (`OsuGame.SHEAR`), a title wedge and a darker body wedge, a large light headline value, statistic rows with slanted separators, and the original `AccuracyCircle` (V2 style) on the right. The headline is the tool's result (estimated PP), not the score. Do not repeat a value that is already shown (rank, combo, perfect PP appear once).
- **Design space.** Build inside a `DrawSizePreservingFillContainer` (1280×620, minimum strategy) below the toolbar so narrow windows scale instead of breaking.
- **Map header.** Status badge, title, artist, then the clock and metronome statistics (`BeatmapTitleWedge.Statistic`). Below, one rounded block: the top line holds the ruleset icon, the star rating, then the difficulty name and "mapped by" on a single line; the bottom part is a darker block with object counts on the left (Circles and Sliders, hidden when zero; spinners are not shown because they are irrelevant here) and CS/AR/OD/HP on the right, using `BeatmapTitleWedge.DifficultyStatisticsDisplay` at full size. There is no gap or width difference between the two parts.
- **Colours.** Text and the bars above statistics use `StarRatingDisplay.ForegroundTextColour`, not the raw difficulty colour, which becomes unreadable on dark panels. Hit-result labels use `OsuColour.ForHitResult`.
- **Inputs are parallelograms.** Only the plate is sheared (about 0.18, the same slant as the 10° separators); the text stays upright. Plates have fixed widths aligned to the left of their column (about 146 px for accuracy and combo, 84 px for judgements) so spacing stays regular. Their height follows the font. Set `Size = Vector2.One` on a relative-size `OsuTextBox`, because its default height is absolute.
- **Counts.** Main judgements read `672×`; secondary ones read `587/587` with a smaller maximum. Editable fields sit next to the read-only count of the same group.
- **Actions are footer modules, not buttons in the content.** Use `ScreenFooterContent.Argon` with `ScreenFooterButton`: Mods (lime) and Reset (blue), the same modules as Song Select. F1 opens the mods and F2 resets, only when pressed alone. The Song Select footer has a matching Simulate module (pink, the Screenshot accent). F4 alone opens it; Alt+F4, Ctrl+F4 and other combinations must never be captured, and F4 is ignored in gameplay, the editor and the simulation itself.
- **Background parallax.** Draw the beatmap background inside a `ParallaxContainer` so it follows the user's menu parallax setting.
- **Tests.** The footer is absent in `ScreenTestScene`; trigger actions with their keys (F2) in visual tests.

## Approved: list panels (play queue, Manage collections)

Validated by Nathan in game. Reference implementations: `client/osu.Game/Library/RitsuQueuePanel.cs` (Tab in Song Select) and `client/osu.Game/Collections/RitsuFolderTree.cs`, `RitsuFolderPanel.cs`, `RitsuCollectionBrowser.cs` (Manage collections). Start from these when a screen lists difficulties or organises them.

- **One colour family.** Use the queue colours, shared through `RitsuCollectionStyle`: background (25,24,34), surface (35,33,47), raised/header (42,40,56), controls (58,55,80) and secondary text (157,153,179), with `Pink1` as the only accent. A green row (31,58,42, light green icons) means "contains the current difficulty"; a dark pink row with a pink border marks a drop target; a pink border marks the selection.
- **Sheared header.** A 36 px header sheared with `OsuGame.SHEAR`, content unsheared: pink icon, the name, then a short summary in secondary text ("N maps"). Do not show information players do not use (a collection's total length was removed).
- **Difficulty rows look like queue rows.** 50 px, 40 px rounded cover, title on the first line, then star rating, difficulty name and length (`difficultyLine`). Extra context (the folder tag) is a small badge at the right. Hover actions (go to map, remove) appear at the right on hover, and the badge moves left with them rather than being covered.
- **Secondary actions are icon-and-text actions**, not rounded buttons: the main one in pink, the others in secondary text, a destructive one in red aligned right. An action that does nothing now (Undo) is hidden rather than disabled.
- **Direct manipulation over forms.** Rename with a double-click on the name, where it is shown (`RitsuRenameText`: Enter or clicking away keeps it, Escape cancels). Move by drag and drop, with a ghost under the cursor (first title, "+N more selected", what the drop will do) and the target row highlighted; no "Move to" dropdowns or Move buttons. Click selects, Ctrl and Shift extend the selection, double-click opens the map.
- **Every row has a right-click menu** repeating its actions (go to map, play now, add to play queue, remove; for collections and folders: rename, new folder, add to play queue, delete). Wrap the panel in an `OsuContextMenuContainer`.
- **Hints go in tooltips**, not in coloured text in the layout. Keep visible text for state that matters (for example a note about a "One folder only" rule).
- **Consistent removal.** Every remove control in the same window has the same effect: in Manage collections, the ✕, the menu entry and the − buttons in the tree all remove the difficulty from the collection and all its folders, and Undo restores it. Taking a difficulty out of a folder only is done by dragging it onto its collection.

## Approved: Skin Workshop (Settings › Appearance › Skin Workshop)

Validated by Nathan in game on 2026-12-04. Reference implementation: `client/osu.Game/Screens/SkinWorkshop/` (`SkinWorkshopScreen.cs`, `WorkshopSimulation.cs`, `WorkshopSettingRow.cs`). Start from it for editors that change something drawn in gameplay.

- **Three columns around a live result.** Categories on the left (220 px), the live gameplay preview of the current map in the centre, the selected category's settings on the right (320 px), all in the list-panel colours. Categories that do not apply to the selected skin are hidden, not disabled.
- **Show the element itself above its settings.** A 180 px view above the settings shows the element being edited, alone and large enough to fill the view, centred, as a real gameplay object drawn with the unsaved draft. It is a still frame by default; hovering it plays the object's animation, and it returns to the still frame when the mouse leaves. Where the element is interactive by nature (the cursor), it follows the mouse instead. One view per category, never a grid of all elements. Categories with nothing to draw (sounds, element toggles) have no view; their settings take the whole column.
- **Changed values are marked, not listed.** A pink marker on every value that differs from the skin; the footer holds **Reset** (F2), **Compare** (F3, a toggle showing the original) and **Save** (Ctrl+S), and leaving with unsaved changes asks to save or discard.
- **Files come from the system.** Choosing an image or sound opens the native file window where available; files dropped on the screen open a dialog assigning each one to an element.

Library browser, validated by Nathan in game on 2026-12-05 (`WorkshopLibrary.cs`, `WorkshopSkinTile.cs`, `WorkshopSectionTitle.cs`):

- **The centre holds the library; Tab swaps it for the live preview.** The enlarged view above the settings already shows the edited element, so the centre is free for browsing. A footer module (**Gameplay**, Lime1, lit while the preview shows) and **Tab** switch the centre between the two with a 150 ms fade; the preview stays loaded while hidden. Tab is taken over by the screen, even from a text field, so it never reaches the game's own Tab action.
- **Organise like an editor bar, look like Ritsu.** The organisation follows the Geometry Dash editor: a category on the left, sheared tabs for its elements above the grid (Pink1 underline on the selected one, remembered per category), then a grid of pictures. The look stays Ritsu's: list-panel colours, Pink1 as the only accent, a 220 px search field at the top right of the grid.
- **One tile per source.** A tile is a 96 px picture of the element as that source draws it, with the source's name below, in Raised; hover lightens it to Control. The item being edited is marked with a Pink1 border and name, never hidden. Pictures load only once on screen. A click acts; right-click offers the same action and any secondary one (Play for sounds). When a style cannot use an element, an explanation replaces the grid instead of an empty one.
- **Separate values from files.** In a settings column, files get their own section after the values: a thin Control separator and a small SecondaryText title (**Files**) with room above it.

Library and sounds refinements, validated by Nathan in game on 2026-12-05 (`WorkshopSkinTile.cs`, `LibraryPictureFrame.cs`, `WorkshopSoundGrid.cs`):

- **Frame pictures on what they draw.** A tile's picture is framed on the element's visible pixels, all its layers together and centred on each other at their real relative sizes, so transparent margins neither shrink nor shift it. Cursors and trails are the exception: framed on their opaque part (a soft glow left out, so the colours read true), at most 64 px in the 96 px tile, and never enlarged past their own pixels (an @2x image counts twice its game size). Filling the tile with an enlarged cursor was rejected: it pixelated most of them.
- **Centre the grid.** The tile grid is as wide as the columns that fit and centred, so the space left over is shared by both sides.
- **Many files of one kind are a grid, like the editor.** Sounds are cells in grids with labelled rows and columns (banks × samples, then slider and other sounds), like the editor's sample settings: a click on a cell chooses the file, a set cell shows a note and the pink mark, a small cross clears it, and the file name is in the tooltip.

Interface editing, validated by Nathan in game on 2026-12-06 (Gameplay category) and 2026-12-07 (Interface Workshop, Song Select). Reference implementation: `WorkshopInterfaceEditor.cs`, `WorkshopGameplayPanel.cs`, `WorkshopComponentLibrary.cs` in `client/osu.Game/Screens/SkinWorkshop/`, and `client/osu.Game/Screens/InterfaceWorkshop/`:

- **A screen is a category, named after the screen.** Arranging a screen is a category in the left list ("Gameplay", "Song Select"), never a separate tab or window; the screen itself fills the centre, live, at the screen's shape, with what lies past its edges shaded.
- **Edit on the screen itself.** Click selects, drag moves, with snapping to edges, centres and other elements and pink guides (Alt places freely). The right column holds **Versions**, **Layers** and **Element**, top to bottom; anchor and origin are two 3×3 grids.
- **Components come from the library, Tab away.** Tab covers the screen with a library of components (compact sheared tabs, one tile per source); a pick places it and returns to the screen. On a screen with its own components, the library shows each one in every version, the version in use marked in pink.
- **Screen chrome is a main component of its screen.** The bottom bar and the **Back** button are main components with lazer and stable versions, mixed freely; they change only on the screen that arranges them and return to normal elsewhere and under overlays. In the preview they are inert (Nathan, 2026-12-07).
- **Style rows for main components.** **Opacity** and **Tint** sit under **Element** for every main component; a transparent component keeps working (Nathan, 2026-12-07).
- **Full preview shows the screen alone.** F4 or the footer's **Full preview** hides the bars and tools; no buttons sit over it; only Tab and Escape act.
- **Screens other than gameplay get their own workshop.** The Interface Workshop reuses the Skin Workshop's layout and tools; the main menu's **workshop** opens a submenu with both workshops. The top bar, though shared by every screen, is arranged in the Play menu's category and changed on that screen only, like the bottom bar (Nathan, 2026-12-07, replacing an earlier call for a category of its own).

## Approved: Play menu workshop (Nathan, 2026-12-13)

Use for any screen added to the Interface Workshop.

- One **Sets** list for the whole client, built-in sets first and locked; editing one saves a copy.
- Show the screen at its own shape with a thin outline, and dim whatever reaches past it (list, background, logo), so where the screen ends is plain. No outline in full preview.
- Everything in the preview scales with the screen, the logo included, and the background reaches behind the top bar as in the game.
- Call each element by its component's name (**Top bar**, **Search**), never by its class, on its frame, in **Layers** and in its settings.
- Library tiles of screen components show a picture of each version.

## Approved: local profile banner (framing in place)

Use for choosing and framing a picture shown in the interface (`LocalProfileBannerArea`).

- On hover, the same tool as the profile picture: a 40% black layer with a camera icon. A click chooses a file; right-click offers change, **Reposition** and remove (destructive).
- Framing happens where the picture is shown, not in a window: drag to move, wheel or slider to zoom, with a small bar at the bottom centre (hint, slider, **Cancel**, **Save**). Nothing is stored before **Save**; closing, hiding or switching cancels.
- The picture always fills its area: keep a focal point and a zoom, not a cropped file.

## Approved: menu backgrounds (Nathan, 2026-12-12)

Use for any new Ritsu background (`RitsuBackground`; design pages in `design/backgrounds/`).

- Night blues and lilac, calm enough for the logo and menu to stay the subject. Clouds sit between painted and realistic: soft shapes with visible texture, neither airbrushed nor photographic.
- Every background moves, slowly, in a way that suits it: matter undulates, water sways, rings leave the centre, discs turn, bubbles and triangles rise, stars twinkle. One checkbox stops all of it.
- Offer several styles of the same idea and let Nathan choose; rejected: flowing ribbons and a sea of clouds.
- Small procedural effects must never show their grid, and stay off moons, planets and bright clouds.

## Approved: interface styles for pop-ups (Nathan, 2026-12-12)

Use for any new window or pop-up that should follow **Interface style** (`RitsuPanelBackdrop`, `RitsuInterfacePalette`).

- Three styles: the chosen Ritsu background under a dark gradient (default), a calm flat panel with low waves, and frosted glass.
- Take buttons, rows, fields and rings from the palette, never from fixed colours; destructive actions stay red in every style.
- Dialog buttons have no triangles.
- Small surfaces (menus, popovers) use the compact panel: a still background, built the first time it opens, that keeps the owner's border (Nathan, 2026-12-12).

## Approved: stable beatmap list (Nathan, 2026-12-13)

Use for any stable-version component of Song Select.

- Draw it with the skin's images, colours and font; fall back to the classic skin. Draw a skin's image whole, never sliced to fit.
- A panel rests past the screen's right edge and slides whole on hover, until its right end meets the edge (a few units further). The image is never stretched.
- The slide takes about 1.4 s, fast at first and ever slower (`Easing.OutExpo`).
- The open beatmap set stands apart: every other panel rests 80 units further right.
- One skin image drawn by two layers (screen and footer) must be drawn by only one of them in any band.

## Approved: interface background (Nathan, 2026-12-13)

- Pop-ups, menus and panels show the menu's background by default, in sync with its rotation, never a background of their own.
- A picture (beatmap or skin) is darkened more than a Ritsu style, and a setting lets the player fix a Ritsu style instead.

## Approved: results blocks (Nathan, 2026-12-14)

Use for any block of an arranged screen (`RitsuArrangedResults`, `RitsuResultsBlocks`).

- A screen is cut into blocks named by what the player reads (rank, score, mods), not by their code. Each block offers every version that draws it: lazer, stable, g0v0.
- A version is the original screen's own drawing, not a lookalike: build the screen's pieces and keep one block's.
- A set without a saved layout keeps the unchanged screen.
- A screen's buttons act on the blocks: details open over the rank and Escape closes them; a block the player has placed is never moved by a button.

## Approved: settings (Nathan, 2026-12-15)

Use for any setting added or moved. Reference: `client/osu.Game/Overlays/SettingsOverlay.cs` and the sections it lists.

- **Four levels of headings.** Category (**Appearance**), part (**Skin**), sub-part (**Current skin**, small capitals, `SettingsSubPart`), then the settings. Leave clear room above each part so where one ends is plain.
- **Sidebar.** Categories are grouped by what the player is after (**You**, **Game**, **Look & sound**, **System**), and the current one lists its parts.
- **A setting that needs another one is hidden until it applies** (`SettingsItemV2.ShowOnlyWith`); a search still finds it and names what to turn on.
- **Weight by importance.** A screen of its own gets a card (`SettingsWorkshopCard`, content centred), not a button. Short related actions share a row (`SettingsButtonRow`). A deletion takes a full line of its own.
- **Mass deletions live in a Danger zone** at the end of their category (`DangerZoneSubsection`), never among everyday actions.
- **Files and folders are picked in the system's window** (`RitsuNativeFileDialog`), with the in-game browser only as a fallback.
- **What a stream must not show is blurred until clicked**, with a button to copy it unseen; blur other letters, not the value itself.
- **No option for what follows from another choice.** The stable list moves like stable because the interface is stable.
