# Ritsu — quick start

1. Extract the entire ZIP into a new folder.
2. Open **Launch Ritsu.cmd** (**Launch Ritsu.sh** on Linux). The program is `ritsu.exe`. An older installation with `torii.exe` does not update itself into it: install it again.
3. Choose the detected osu!lazer folder or select one manually to share its data. You can also keep local storage. Reopen the game after confirming; no account is required.
4. Drag `.osz` maps or `.osk` skins into the window. Import is also available through **Settings → Maintenance → Import files**.
5. Choose **Play → Solo**. Modosu mods are available in the shared osu! mod list.

Scores and replays from regular plays are local. Autoplay and replay behavior remain as in Torii: watching a replay does not create a new score. An imported `.osr` file requires its corresponding map to be available locally.

Original archives are kept after import.

## Profiles and training

The active profile decides who is playing: new scores are saved under it, and its page shows recent plays, best performances and play statistics. Failed and quit plays appear in recent plays for 24 hours, without PP, and are never saved as scores. They count in your play statistics once one object has been judged. A profile can have its own colour (**Settings › Local profiles › Profile colours**), mod rules that select, allow only or block mods, and auto-switch rules that change the active profile when a beatmap starts.

Three special profiles add a challenge. **Sudden Death** and **Perfect Death** profiles always play with their mod, and their first failed play ends them: the profile's scores stay on screen for 30 seconds (a minute with the matching setting), then the profile and the scores played with it are deleted. A **Speedrun** profile sets a PP or estimated rank goal and times how long the profile is active until the goal is reached.

**Settings › Local profiles › Statistics & PP › Rebuild play statistics from saved scores** recalculates every profile's play statistics from its associated scores. A new profile can also be offered the plays already saved under the same player name; they are only associated after you confirm.

Open profiles with the player-name button in the top bar, or press **Ctrl+P**. Use the profile chips below the name to switch profiles; select **+** to create one. Right-click a chip to rename or delete that profile and, for the active profile, choose whether Relax and Autopilot count toward PP. Right-click an individual score in the profile or beatmap ranking to include or exclude it from that profile's PP while keeping its score and replay. In song select, the beatmap and beatmap set menus also let you include or exclude all of that profile's existing scores for the difficulty or set; the action appears below **Edit** when available. The page shows recent scores and best performances for the mode selected in the game bar.

In the local library, maps reported as Unranked, unknown or Blacklisted by their source display as **Approved** when included in the active profile’s PP. **Unranked** marks a difficulty excluded from that profile’s PP. A set shows Unranked when all its difficulties are excluded. Ritsu evaluates this when displaying installed maps, including imports and downloads, and retains their source metadata.

To move a Ritsu score to another profile, right-click its row in the map leaderboard and choose **Transfer score to profile**, then select the destination and confirm. Choose **All profiles** to access scores belonging to another profile. The score's PP inclusion setting follows it, and the destination profile's beatmap exclusions still apply. The transfer changes Ritsu's profile association without modifying the shared score or replay. The standard replay export writes the associated profile's current display name into the exported copy. The copy retains the original online identifiers and all other replay data, so other clients may still associate it with the original account. To preserve the recorded name and bytes, right-click the score in the profile or map leaderboard and choose **Export original replay**.

To explicitly import a replay, right-click a profile chip and choose **Import replay to this profile**, or run `/import replay` from the command palette. Choose a destination profile and an `.osr` file, a detected MOsu/Modosu score in the linked library, or all detected scores. The corresponding beatmap must be installed. Original files and linked scores are kept; importing creates or associates a local score and therefore writes to the selected storage. Unsupported mods and settings are reported instead of silently discarded. Some map-transforming mods may play differently, so check imported replays in game. Actual MOsu replay compatibility across clients has not yet been verified.

New scores go to the active profile; existing scores are not associated automatically. Scores already associated with a Ritsu profile display that profile's current name without changing the shared score database. On a map's selection screen, open **Ranking** and choose **All profiles** from the leaderboard menu to show every local score for that map, including scores that are not associated with a profile. **Current profile** filters to the active profile. In the classic selection screen, the same menu is above the scores.

Estimated playtime is calculated from the recorded scores counted for the selected profile and ruleset. Choose **Map Length** or **Drain Length** in **Settings → Torii → Gameplay**. Map Length spans the first to last playable object, including breaks; Drain Length excludes breaks within that interval. Fixed speed mods, including custom rates, adjust the duration. The estimate uses the full map even for a saved failed score; attempts without a saved score, replay viewing and autoplay are not included. Missing or changed beatmaps and unsupported variable-speed mods are omitted and counted in the playtime tooltip. This is not a measure of wall-clock time.

PP values are local estimates. The rank and graph compare local profiles only for the selected mode; they are not official rankings. History is reconstructed using the current profiles and PP settings. Deleting a profile removes its score associations but keeps scores and replays in shared storage.

The Torii beatmap catalogue supports browsing and downloading maps without an account. You can also import files from your computer or link an existing osu!lazer library. Imports into a linked library also change that installation's shared data.

Import and export JSON presets through **Settings → Maintenance → Mod Presets**. In the skin editor, add **RitsuLiveStarCounter** to the HUD components and place it where you want; it displays cumulative difficulty during play. The option to skip directly to the end of breaks is under **Settings → Torii → Gameplay**.

**RandomV2** settings are grouped under **Randomize** and **Patternize**. **Randomize** widens jumps, streams and bursts separately (**Burst spacing** for bursts), and **Equalize jumps**, **Equalize streams** and **Equalize bursts** bring distances closer to the map's average. Under **Patternize**, turn on **Use patterns** and check any of the **Patterns**, including **Star**, **Square (90°)** and **Octagon (45°)**. RandomV2 uses the seed to choose among the selected patterns at phrase boundaries. Clear the selection to show **Angle without patterns** and edit the base angle. That angle also defines the base layout for transitions and for phrases where no selected pattern fits.

In the RandomV2 Autoplay preview, open **RandomV2 Settings** to see the numbered trajectory and choose **Use this seed**. In solo pause or fail, use **Retry same seed** or **New seed**. A quick retry draws a new layout, unless it comes within ten seconds of the first note with **Keep seed on early retry** on (the default). **Separate pattern selections**, **Mirrored responses** and **Progressive spacing** are under **Patternize**.

In osu!standard, **Streamline** is in **Difficulty Reduction**. It removes alternate interior notes from long streams, which it finds from the map's rhythm (**Minimum stream length**, **Auto** by default). **One Eye** is in **Difficulty Increase**. It halves the approach rate after other difficulty adjustments, for example from 10 to 5 after Hard Rock. **No Sliding**, **Reversed Sliders**, **Directional Flicks** and **Decoy Circles** are also in **Difficulty Increase**. In **Decoy Circles** settings, choose a minimum interval from 2 to 32 beats and select **Real Fake** or **Grayscale**. Both use the skin's circle with a centered white cross or a configurable number. Ignored decoys fade without a miss animation. The interval defaults to eight beats at the tempo of the last decoy. Minimum note spacing defaults to half a beat; set it to a quarter beat to allow decoys in denser patterns where there is enough room. The local PP bonus is `0.10 × weight × count / (20 + count)`, where count is the number of placed decoys. The weight is 1 for Grayscale and 2 for Real Fake. Directional Flicks is marked **WIP** and cannot be activated from its card in the mod selector.

## Library and everyday play

- Click the Song Select search field to open history, favourites and pinned searches. Use **+** beside **Pinned searches** to name the current search and keep its filters, collection, sort and group. Right-click a pinned search to rename it or replace its settings. Press **Ctrl+Left Alt** at the search cursor for filter suggestions, then use **↑**, **↓** and **Tab** or click a suggestion.
- Right-click a sort, group, ranking scope or collection dropdown to arrange its entries. Star the ones you use often and choose **Manual**, **Alphabetical** or **Most used**. In manual mode, drag an entry or focus it and press **↑** or **↓**.
- The **Collections** menu on a difficulty, profile score or result can add the difficulty or its set to a native collection. **Manage collections** shows your collections and their folders as a tree on the left and the selected one's content on the right. Select a collection or folder to search and select multiple difficulties, create nested folders, move folders (drag them in the tree or use **Move folder**) or remove entries. Group Song Select by **Collections** to browse the same folders in the carousel. The undo button restores the last removal. A score marked for analysis appears in the active profile's score page.
- For a beatmap set or difficulty with an online ID, the right-click menu shows **Details**, which loads the set's information from the Torii catalogue without signing in. A difficulty opens with that difficulty selected. **Copy link** copies the official osu! page (`osu.ppy.sh`). On a difficulty, **Look for similar** opens a recommendations page for that difficulty on an external site (`bobert-web.pages.dev`). Maps without an online ID, such as local-only maps, do not show these entries.
- Right-click a pinned search and choose **Create smart collection**. Select it from the collection dropdown. For practice, try `length<2m pbmisses>=1 pbmisses<=3 playedthisweek=no`. The personal best follows the active profile's local score ranking, and the week starts on Monday in local time. The `length` filter uses Song Select's existing duration rounding.
- Open the command palette with **Ctrl+Shift+P** from the main menu, Song Select or results. Use `/recent` to open the latest score in the active mode, `/mods` to load a mod preset, and `/queue` to manage the session's play queue. **Select next queued difficulty** brings the map into Song Select. Use `/session save` in Song Select to capture the current mods, speed, skin, HUD settings and starting search.
- Use **Set target BPM** in Song Select to preview and apply a fixed playback rate, choosing the reference section on maps with changing BPM.
- A collection keeps the mods selected when you add a map to it, and restores them when you open the map from that collection with **Go to map** or **Play now**. **Add as NoMod** stores no mods; a map added without any mod selected keeps your current mods. The row shows the saved mods.
- **Keep AR and OD**, in the settings of **Double Time**, **Half Time**, **Nightcore** and **Daycore** (osu! only, off by default), keeps approach rate and hit timing as at normal speed.
- Right-click a saved score and choose **Simulate score** to open it in the score simulation; results screens have the same button.
- Open the **play queue** with **Tab** in Song Select. **Ctrl+Q** adds the selected difficulty and **Ctrl+Shift+Q** (or **Play next** in the beatmap menu) puts it first. **Start queue** plays the first difficulty; returning to Song Select after a queued play selects the next one, ready to play. Entries can be dragged to reorder them, played now or removed, and **Shuffle** and **Clear** act on the whole queue.
- The beatmap listing can search and download from Torii or from the **hinai** mirror of hinamizawa.ai, without an account. The coloured dot above the listing shows whether each catalogue answers, and its menu chooses the catalogue: **Automatic** uses Torii and switches to hinai when Torii fails.
- In the volume overlay, **Music**, **Effect** and **Hitsound** have a mute button like **Master**. Muting keeps the volume level, and mutes last until the game is closed; for example, mute the music while mapping to hear only the hitsounds.
- In the editor, **Preview mods** in Compose shows the map as in gameplay, with or without mods, and hides the editor interface until the cursor moves to its edges.
- **Max PP** values are precalculated in the background. **Settings › Maintenance › Max PP › Precalculation priority** sets how much this competes with the game, and **Precalculate full Max PP grid** covers the common mod combinations in advance.

## Interface background

With **Interface style** on **Ritsu background**, pop-ups, menus and side panels show what the main menu shows: the Ritsu background in use (with **Rotation**, the current one), or the beatmap or skin picture, darkened. **Settings › Appearance › Backgrounds › Interface background** is **Same as the menu** by default; pick a Ritsu background there if a picture reads badly.

## Twitch requests

Off by default. In **Settings › Twitch** (or from the play queue, **Tab** in Song Select), enter your channel and turn on **Read requests from Twitch chat**. The chat is read anonymously and nothing is sent to Twitch.

- Each beatmap link becomes a request in the play queue: **Add** it, **Download** a missing map from the catalogues, copy its link or dismiss it. **Add requests automatically** queues installed difficulties by itself and downloads nothing.
- **Queue limit**, **Requests per viewer**, the star rating range and **Blocked viewers** limit what arrives. Requests last until the game is closed.
- You can connect your Twitch account instead of typing a channel: your own chat is then read, and Ritsu can reply in it (off by default). The sign-in code is blurred until you click it, and **Copy code** copies it without showing it; the page opened by **Open Twitch page** may show the code in your browser. The token is kept in Ritsu's data; disconnecting revokes and removes it.

## Skin Workshop

Open **workshop** in the main menu (**W**), then **skin workshop** (**W**), or **Settings › Appearance › Skin Workshop**, or **File › Open Skin Workshop** in the skin editor. Choose the skin to retouch at the top; this does not change the skin you play with. Categories are on the left, the library in the centre, and the selected category's settings on the right. **Tab** (or **Gameplay** in the footer) switches the centre between the library and a gameplay preview of the current map.

- **Circles** change combo colours, the size (0.25× to 3×), and the approach circle's colour (in place of the combo colour) and size (on top of the circle's). Under **Judgements**, **300**, **100**, **50** and **Miss** set the colour a circle, a slider head and a slider take once judged, in place of the combo colour, while they grow and fade: on Legacy skins the circle, its overlay and its number; on Argon and Triangles the circle and its number, and Argon's ring as it fades. A slider head takes the colour of its own judgement (with the **Classic** mod a head is only hit, in the 300 colour, or missed), and the slider's body takes the colour of the slider's final judgement as it fades (without the **Classic** mod a slider is only hit, in the 300 colour, or missed); the tail, repeats and ticks keep the combo colour. The slider's body follows the same rules as a gradient combo colour: a Legacy skin's own slider track colour wins over it, and Argon's body shows a gradient's first colour. The ball is mostly gone by then: the Legacy ball disappears when the slider ends, and Triangles' stays white. On Legacy skins with a circle image per combo colour (`hitcircle1.png`…), a judged circle keeps its combo's image. With a mod that recolours circles, such as **Synesthesia**, the mod's colour stays on the circle while the overlay and number take the judgement colour. A judgement colour is **Fixed** or a **Gradient** (linear, radial or conic, without rotation); one left unset leaves the skin as it is. The preview's autoplay hits every circle for 300, so only the 300 colour shows there.
- **Sliders** change the size of the whole slider (0.25× to 3×), the **Body width** (0.1× to 1.5×, the body only) and the **Border width** (0× to 3×; 0 draws no border). Slider colours are offered for Legacy skins only.
- **Spinners** change the size and, on Legacy skins, the background colour.
- Sizes change only the drawing: hit areas keep the beatmap's size.
- **Cursor** changes the tint, the colour while pressed, the size (0.1× to 10×, on top of the game's cursor size), the **Size when pressed** (0.5× to 3× of the skin's own growth on a click; setting it makes the cursor grow even on skins that turn growth off) and the trail: on or off, length (up to 10×), density (up to 100×; parts are never closer than a pixel), width (up to 5×) and colour. The trail keeps at most 2048 parts, so a very long and dense trail can be cut at its end.
- **Sounds** and **Elements** replace samples and images with your own files. **Elements** also turns hit circle numbers, approach circles, hit lighting, follow points and kiai flash on or off (Legacy skins). Images are replaced on Legacy skins only; Argon and Triangles draw these elements in code.
- Every colour is **Fixed** or **Gradient**, chosen above its swatches. A gradient has two to eight colours and a type: **Linear** at an angle (0° left to right, 90° top to bottom), **Radial**, **Conic** (the colours go round the centre, starting at the angle), or **Along object** for the slider track and border and the trail. A linear or conic gradient on a circle, approach circle, slider ball, spinner background or cursor can turn: **Rotation** sets it to turn **With the beat** (turns per beat, counted from the map's first timing point) or at a **Free speed** (turns per second); a negative value turns the other way. The game draws gradients on Legacy hit circles (also slider heads and tails, and their kiai flash; the overlay stays as the skin draws it), approach circles, the Legacy slider ball, the old-style spinner background and the Legacy cursor, which blends between its resting and pressed gradients as it is pressed and released. On Argon and Triangles skins, a gradient combo colour covers the whole circle and slider head as one gradient and keeps the style's own darker and lighter parts; the white ring and the number stay white until the circle is judged (see **Judgements** above). Triangles' moving triangles take the gradient too, and so does the icon of Argon's reverse arrow. The Argon cursor draws its gradient over its fill and rings (its centre dot keeps its colour). Argon's glow when a circle is hit, and its ring as it fades, show the gradient's first colour. A beatmap's own colours still win over a gradient. On Legacy skins the slider track and border take a gradient too: linear (on screen), radial (across the track, or across the border band) or along the slider from its start to its end, which stays in place while the slider draws itself and fades away; with no track colour of its own, the track follows a gradient combo colour, except a conic one, which leaves it in its first colour. Argon and Triangles sliders keep their own colours. The cursor trail runs its gradient from the cursor to the end of the trail. Each combo colour has its own: click it to open its picker, right-click to remove it. Dynamic colours, which changed during a map, have been removed for now; a retouch file that still has one keeps it, and the game draws it in its first colour.
- Image files are listed under **Files**, below the category's values: **Import** chooses a file, **Clear** returns to the skin's own. **Sounds** are a grid like the editor's sample settings: hit sounds by bank (normal, soft, drum) and sample (normal, whistle, finish, clap), then slider sounds and the others. Click a cell to choose a sound; a set cell shows a note and a pink mark, its file name is in its tooltip, and its cross returns to the skin's own. Files can also be dropped on the workshop.
- Above the settings, the circle, slider, spinner or cursor is shown enlarged with your changes. Hover it to play the object's animation; on **Cursor**, the skin's cursor follows your mouse and presses with your gameplay keys (set in **Settings › Input**) or a mouse click, to show its pressed size and colour. **Sounds** and **Elements** have no such view.
- A pink marker shows every value that differs from the skin. **Reset** (F2) returns the category to the skin's values, **Compare** (F3) switches between the skin with and without retouches, and **Save** (Ctrl+S) keeps them. Leaving with unsaved changes asks whether to save or discard them.

### Library

The library shows an element as every installed skin draws it, so you can take it from one skin and put it on the one you are retouching. Tabs above the grid choose the element of the current category: hit circle, approach circle and numbers in **Circles**, slider ball in **Sliders**, spinner in **Spinners**, cursor and cursor trail in **Cursor**, judgements and follow points in **Elements**, and sound sets in **Sounds**. Each category remembers its last tab.

- Each picture is framed on what the element actually draws, so transparent margins in a skin's images neither shrink it nor move it off centre. Cursors and cursor trails are framed on their opaque part instead of their soft glow, at most 64 px, and never enlarged past their own pixels, so they stay sharp (a small cursor stays small); an image that is fully transparent (a skin's way to hide its trail, for example) leaves the picture empty.
- The built-in classic skin comes first, then every installed skin that has its own version of the element, by name. **Search skins** filters them by name. The skin you are retouching is marked in pink and shows its last saved state.
- Click a picture, or right-click it and choose **Place**, to put that skin's element on the skin you are retouching. Its files are copied into the retouches: neither skin's files change. Only what the source skin has is copied: a part it lacks, such as a cursor without its own `cursormiddle`, keeps the retouched skin's own. Values that change how the element is drawn, such as a font's overlap, come with it. Like any retouch, the change is kept when you save.
- Hovering a sound set plays its hit sound; right-click it for **Play**. Nothing plays when the set has no hit sound of its own.
- Argon and Triangles draw circles, sliders, spinners and cursors in code: on those skins the library offers sound sets only and explains why for the other elements.

Retouches apply in gameplay as soon as they are saved. A beatmap's own colours and sounds still take priority while **Beatmap colours** or **Beatmap skins** is on. Retouches are stored in `ritsu/skins/<skin ID>/` in the data folder: `retouches.json`, a `retouches.json.bak` copy of the previous save, and the imported or placed files. The skin's own files and the skin database are never changed, so osu!lazer, Torii and osu!stable keep showing the original skin, even with a linked osu!lazer folder. Retouches belong to one skin: the "(modified)" copy the skin editor makes of a built-in skin starts without them, and deleting a skin leaves its retouches in place. All local profiles share them.

### Gameplay interface

The **Gameplay** category arranges what is drawn over gameplay. The centre shows the current map playing, and the right column has three sections: **Versions**, **Layers** and **Element**.

- Click an element on the preview to select it, then drag it. It snaps to the edges and centres of the screen and the playfield and to other elements, with pink guides; hold **Alt** to place it freely. The arrow keys nudge it.
- **Element** shows the selected element's position, anchor and origin (two 3×3 grids), scale, rotation, **Follows** (the screen, or the playfield, where it moves and scales with the playfield) and its own settings.
- **Layers** group elements. A layer can be renamed, reordered, hidden, locked (its elements can't be selected or moved) and moved as a whole. The order of the layers decides what is drawn in front among elements that follow the screen; elements that follow the playfield are drawn under them.
- **Tab** shows the library of components instead of the preview, by kind: **Health**, **Score**, **Combo**, **Accuracy**, **Rank**, **Keys**, **Progress** and **Other**. Each component is offered as the built-in styles and every installed skin draw it. Picking one adds it to the current layer, at the centre of the screen. A Legacy skin's element is copied into `ritsu/interfaces/pieces/`; the skin's files don't change.
- **Versions** keeps several interfaces: create, rename, duplicate, delete, and choose the active one. A new version starts as a copy of what the screen shows.
- **Full preview** (**F4**) shows the screen alone, without the workshop's bars or tools; **Escape** returns.
- **Save** (Ctrl+S) saves the retouches and the interface together. **Reset** (F2) returns the version to what the screen shows without it, the skin's layout or the default one, and can be undone. **Compare** (F3) shows the screen without the version.

Until a version is saved, gameplay shows the skin's layout or the default one. Versions are stored in `ritsu/interfaces/gameplay/`, are shared by every profile and are never written into a skin, so other clients keep showing the skin's own layout. **Settings › Appearance › Interface › Skin interfaces override the current interface when they exist** (off by default) lets a skin that lays out a zone itself win for that zone. The skin layout editor (**Ctrl+Shift+S** in gameplay) saves into the active version too. Interfaces are made for osu!standard; other rulesets keep the skin's HUD.

## Interface sets

An **interface set** holds how every screen looks: the Play menu (Song Select), gameplay and results. Pick one in **Settings › Appearance › Interface › Interface set**, or in the **Sets** list of either workshop.

- **Lazer**, **Stable** and **g0v0** (lazer with the **Modern V2** results) are built in. They can't be renamed, deleted or changed: editing one makes a draft, and **Save** creates your own copy and selects it.
- **New set** copies the selected set. Right-click a set of yours to **Rename**, **Duplicate** or delete it.
- The interface set replaces the older **Legacy (stable-style) song select**, **Legacy footer** and **Results style** settings.

## Interface Workshop

Open **workshop** in the main menu (**W**), then **interface workshop** (**I**). It works like the Gameplay category of the Skin Workshop: the screens are listed on the left, the live screen is in the centre, and **Sets**, **Layers** and **Element** are on the right. The screens are **Play menu** and **Results**.

### Play menu

- The preview is a real Song Select listing your beatmaps. Clicking selects a component to move; it never starts a play, opens another screen or changes the game's beatmap, mods or music. The outline marks the screen, and what reaches past it is dimmed.
- **Starting point** (**lazer** or **stable**) gives the version of every component you have not chosen. Changing it in a set with a layout resets the layout to the new starting point.
- The main components are **Beatmap list**, **Beatmap info**, **Search**, **Leaderboard**, **Active mods**, the bottom bar, **Back**, **Top bar** and **Play button**. Each can be moved and resized, and takes a **lazer** or **stable** version: pick it in the library's **Components** tab (**Tab**), where each version has a picture, or with **Version** under **Element**. The stable **Beatmap list** is described below.
- The stable **Top bar** draws nothing (**No top bar**): the bar is chosen and removed from the library and the **Layers** list. The stable **Play button** is the skin's `menu-osu` image, or the lazer logo if the skin has none.
- The top bar and the bottom bar change only on the Play menu; elsewhere, and under overlays such as mod select for the bottom bar, they are back to normal.
- Every main component has **Opacity** and **Tint** under **Element**. A transparent component still works. Main components can't be copied, pasted or deleted; hiding their layer hides them.
- **Test** (**F5**) lets you use the preview: scroll the list and leaderboard, select a beatmap, search, sort, group and change tabs. Nothing else reacts, nothing can be moved and nothing is written. **Escape** leaves Test mode.

### Stable beatmap list

- Panels are drawn with the skin's `menu-button-background`, star and rank images, its song select text colours and its font. A skin without them gets the classic ones, or a plain panel.
- The open beatmap set stands apart from the others. The panel under the cursor slides out until its right end shows.
- A click selects, a click on the selected difficulty plays, and right-click opens the same menu as the lazer list.
- The stable list curves and scrolls like stable's.
- On a stable bottom bar, the profile card opens your local profile and the button left of **mods** picks the game mode.

### Results

Pick the **Style**: **Default**, **Modern V2** or **Legacy**. The screen of each is arranged in blocks on an example score: **Map and player**, **Score and judgments**, **Rank**, **Graph**, **Perfect**, **Mods**, **Buttons**, **Back**, **Other scores** and **Player**.

- Each block can be moved and resized, has **Opacity** and **Tint**, and comes in up to three versions, mixed freely: **lazer**, **stable** and **g0v0** (Modern V2's). Pick one in the library (**Tab**) or with **Version** under **Element**; the style gives the versions you have not chosen.
- **Perfect** has no lazer version, **Other scores** is lazer only, and **Player** (avatar, name, date, PP gained and the score list) is g0v0 only. The stable **Buttons** are **Retry** and **Watch replay**.
- A saved arrangement applies to solo results. A set without one looks as before.
- With the g0v0 buttons, **Details** (or a click on the rank) opens the graph in place of the rank and **Escape** closes it, unless you have placed the **Graph** block yourself. The ranking button opens the score list from **Player**, and shows that block if it was hidden.

The in-game skin layout editor (**Ctrl+Shift+S**) saves Song Select to the active set, not to the skin. Added elements come in a later part.

## Diagnostics

- **Settings › Debug › Frame profiler** records a 30-second capture or a continuous recording until stopped, and opens the folder with the recordings. The command palette drives the same profiler.
- **Settings › Debug › Interface inspector** (also **Ctrl+F1**) shows every element of the interface as a tree.
- **Settings › Maintenance › Max PP › Clear Max PP cache** removes the calculated Max PP values so they are calculated again; scores and their PP are not affected.

Decoy Circles can display a fixed number from 0 to 99 instead of the cross. Set **Decoy number** to -1 to keep the cross.

## Data and updates

By default, data is stored in `%APPDATA%\Ritsu`. If you choose an osu!lazer folder, Ritsu uses it directly: changes to maps, scores, skins, or collections may be visible in both clients. Avoid running both clients against the same data at the same time. The setting is also available under **Settings → Torii → Data source**. The configuration file is `ritsu.ini`; an older `torii.ini` is copied once and left in place. A linked folder keeps the Torii file names. Development launches and published builds using the standard Ritsu data folder share this configuration and the selected library. Close one before launching the other. Existing `torii.dev.ini` files are left in place.

To update, close the game and extract the new package into a different folder. Archive installations do not update themselves; see [INSTALLATION.md](INSTALLATION.md#update-and-remove). No system file associations are installed.

## Online and offline behaviour

Everything except the beatmap catalogue works without a connection. With a connection, the catalogue (Torii or the hinai mirror) searches and downloads maps without an account, and **Look for similar** opens BoBERT recommendations in your browser when you choose it. These requests identify themselves as `Ritsu/<version> (+https://github.com/Azuuryy/ritsu)`, naming the client and the project but not you. The optional Twitch chat requests (below) are the only other connection, and the Twitch account you may connect for them the only sign-in. osu! sign-in, the store, online leaderboards, chat, presence, telemetry and report submission are unavailable. Discord, WebSocket server, and legacy local TCP integrations are disabled. Links to external sites open in your browser; links to osu! and Torii stay disabled, except Torii beatmap and beatmap set pages. The map generator that installs external tools is not offered; the classic map editor remains available.

Local logs are available from **Settings → General → Open Ritsu folder**, then `logs`. Do not use legacy Modosu firewall or DLL installation tools with this client.
