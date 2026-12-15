# Changelog

Notable Ritsu changes are listed here. Dates use the ISO calendar; planned features are described in the [roadmap](ROADMAP.md).

## Unreleased

### Changed

- **Settings are reorganised.** The sidebar is grouped into **You** (**General**, **Library**, **Local profiles**, **Twitch**), **Game** (**Input**, **Gameplay** and the game modes), **Look & sound** (**Appearance**, **Menus**, **Audio**, **Graphics**) and **System** (**Maintenance**, **Debug**), and lists the parts of the current category. No setting is reset.
  - **Appearance** replaces **Skin**: cards for the **Skin Workshop** and the new **Interface Workshop** entry, the current skin and its options, then the interface set and style, theme and backgrounds, which were under **User Interface**.
  - **Menus** replaces **User Interface** (cursor, main menu, Song Select).
  - **Library** holds the data folders, **Import files** and the download options, with **Prefer downloads without video** and **Show explicit content** available again.
  - **Twitch** has its own category (**Connection**, **Requests**, **Moderation**), and **Local profiles** is split into **Profiles**, **Statistics & PP**, **Replays**, **Profile colours** and **Danger zone**.
  - Every mass deletion is in a **Danger zone** at the end of **Maintenance** or **Local profiles**.
- Settings that only apply with another one turned on (custom UI hues, the double-tap threshold, the Twitch options) are hidden until then. A search still finds them and says what to turn on.
- The stable **Beatmap list** always curves and scrolls like stable's; the temporary **Stable list movement** setting is gone.
- Importing files and replays, exporting replays and importing mod presets open the system's own file or folder window where available, with the in-game browser as the fallback for files and folders.
- The Twitch sign-in code is blurred until you click it, and **Copy code** copies it without showing it.

### Removed

- The **Skin layout editor** button in the settings. The editor still opens with **Ctrl+Shift+S** in gameplay.

### Fixed

- **Import mod presets from JSON** no longer answers "File selection is unavailable on this platform" on desktop.
- The Twitch sign-in no longer shows buttons that do not apply, such as **Open Twitch page** and **Cancel** before a sign-in has started.

## [0.7.0] - 2026-12-14

### Added

- **Twitch beatmap requests**, off by default. Turn on **Read requests from Twitch chat** in **Settings › General** and enter your channel: beatmap links posted in chat become requests in the play queue, where you add or download them. Reading is anonymous; connecting your Twitch account is optional and also allows replies in chat, which are off by default. Viewer blocking, queue and per-viewer limits and a star rating range are available.
- **Keep AR and OD**, a setting of **Double Time**, **Half Time**, **Nightcore** and **Daycore** in osu!, off by default: approach rate and hit timing stay as at normal speed, and stars and PP are calculated for that. Another client would play such a replay with the usual values.
- Collections keep the mods you had selected when you added a map, and restore them when you open it from the collection. **Add as NoMod** adds it with no mods. They are shown beside the title, with their tooltip on hover. The mods are stored in Ritsu's data, not in the collection, so other clients do not see them.
- **Exact colour** in the Skin Workshop shows the picked colour as it is instead of mixing it with the element's own colours. It is off by default.
- **Simulate score** on a saved score, from the leaderboard's right-click menu and from the results screens, which also have a collections button.
- The stable bottom bar shows your local profile (picture, name, performance, accuracy and estimated rank) and opens it on a click, and has the game mode button left of **mods**, which opens a menu of the modes.

- **Interface style** for pop-ups and menus. **Settings › User Interface › General › Interface style** restyles confirmation dialogs, the command palette, dropdown menus, context menus and popovers: **Ritsu background** (default; your Ritsu menu background behind the content, painted clouds with **Rotation**), **Calm panel** or **Frosted glass**. Menus and popovers use a still background. Buttons and list rows follow the style, except the row colours of tab menus; destructive buttons stay red. The blur of **Frosted glass** starts after a restart. Side panels, large screens, the editor menu bar and the menus of the stable-style Song Select keep their look for now.
- **Ritsu menu backgrounds.** **Settings › User Interface › Main Menu › Background source** now defaults to **Ritsu**, and **Ritsu background** picks one of 18 backgrounds (waves, bubbles, triangles, silk, clouds, night skies and more) or **Rotation**, which changes with each new menu background. All of them move slowly; **Animate backgrounds** (on by default) holds them still. No supporter tag is needed. An existing **Skin** background source is switched to **Ritsu** once.
- Pop-ups, menus and side panels in the **Ritsu background** style show the same background as the main menu: they follow **Background source** and, with **Rotation**, the background the menu currently shows. **Settings › User Interface › General › Interface background** can fix them to one Ritsu background instead.
- **Interface sets.** One **Interface set** holds how every screen looks: the Play menu (Song Select), gameplay and results. Pick it in **Settings › User Interface** or under **Sets** in either workshop. **Lazer**, **Stable** and **g0v0** (lazer with the **Modern V2** results) are built in and read only: **Save** on a changed built-in set creates your own copy, so lazer, stable and g0v0 parts can be mixed freely. The setting replaces **Legacy (stable-style) song select**, **Legacy footer**, **Results style** and **Legacy (stable-style) results screen**. Versions saved before this become sets; the older files are left in place. Sets are stored in `ritsu/interfaces/sets/` and shared by every profile.
- **Skin Workshop** (**skin workshop** in the main menu, **Settings › Skin › Skin Workshop**, or **File › Open Skin Workshop** in the skin editor) retouches any installed skin without changing its files: combo colours; circle, slider and spinner sizes (drawing only, hit areas are unchanged); approach circle colour and size; slider body width and border width; cursor tint, pressed colour, size and **Size when pressed**; trail on/off, length (up to 10×), density (up to 100×), width and colour; replaced sounds; and on Legacy skins slider and spinner colours, replaced images and toggles for hit circle numbers, approach circles, hit lighting, follow points and kiai flash. The centre of the workshop is a **library** showing an element (hit circle, approach circle, numbers, slider ball, spinner, cursor, cursor trail, judgements, follow points, sound set) as the classic skin and every installed skin with its own version draw it, each picture framed on what the element draws; a click places it on the skin being retouched by copying its files into the retouches, and parts the source skin lacks keep the retouched skin's own. Hovering a sound set plays its hit sound. Every colour, including each combo colour, can be **Fixed**, a **Gradient** (linear, radial, conic or along the object; linear and conic gradients can turn **With the beat** or at a **Free speed**), drawn on Legacy hit circles, slider heads and tails, approach circles, the Legacy slider ball, the old-style spinner background and the Legacy cursor, and on Argon and Triangles circles and slider heads (one gradient over the whole circle, keeping the style's shading and its white ring and number, including Triangles' moving triangles), Argon's reverse arrows and the Argon cursor, the Legacy slider track and border (linear, radial across the track or border, or along the slider from start to end; the track follows a gradient combo colour unless it is conic), and the cursor trail from head to tail. Under **Circles › Judgements**, a colour for **300**, **100**, **50** and **Miss** (fixed or a gradient that does not turn) replaces the combo colour of a circle, a slider head and a slider once judged, while they fade: the circle with its overlay and number, and the slider's body with the slider's final judgement (its tail, repeats and ticks keep the combo colour); an unset one changes nothing. Sounds are chosen in a grid by bank and sample, like the editor's sample settings. Retouch files written before keep their colours; a dynamic colour saved by an earlier build is kept in the file and drawn in its first colour. **Tab** switches the centre to a gameplay preview of the current map, and an enlarged view of the element shows every change before it is saved; **Compare** shows the skin without retouches. Retouches are saved per skin in `ritsu/skins/`, apply in gameplay behind a beatmap's own colours and sounds, and are shared by all profiles. osu!lazer, Torii and osu!stable keep showing the original skin, also with a linked osu!lazer folder. Retouches are made and checked for osu!standard. A very long and dense cursor trail keeps at most 2048 parts and can be cut at its end.
- **Customisable interfaces.** In the Skin Workshop, the **Gameplay** category arranges the gameplay screen on a live preview of the current map: click an element to select it, drag it (it snaps to the edges and centres of the screen and the playfield and to other elements; hold **Alt** to place it freely), and set its position, anchor and origin, scale, rotation, **Follows** (the screen or the playfield) and its own settings under **Element** on the right. Elements are grouped in **Layers**, which can be renamed, reordered, hidden, locked and moved as a whole. **Tab** opens a library of components by kind (**Health**, **Score**, **Combo**, **Accuracy**, **Rank**, **Keys**, **Progress**, **Other**) as the built-in styles and every installed skin draw them; a Legacy skin's element is copied into Ritsu's data, so the skin itself never changes. **Sets** keeps several saved interfaces, one of them active. **Full preview** (**F4**) shows the screen alone, **Escape** returns. The in-game skin layout editor saves gameplay to the active version as well. Interfaces are part of your interface sets, shared by every profile and never written into a skin; until a set has one, each screen keeps the skin's layout or the default one. **Settings › User Interface › Skin interfaces override the current interface when they exist** (off by default) lets a skin's own layout win, zone by zone. Interfaces are made and checked for osu!standard.
- **Interface Workshop** (main menu: **workshop**, then **interface workshop**) arranges other screens with the same tools: the **Play menu** (Song Select) and **Results**. The Play menu preview lists your beatmaps without starting a play or changing the game's beatmap, mods or music; what reaches past the screen is dimmed. Its main components (**Beatmap list**, **Beatmap info**, **Search**, **Leaderboard**, **Active mods**, the bottom bar, **Back**, **Top bar** and **Play button**) can be moved and resized, and each takes a **lazer** or **stable** version, picked in the library's **Components** tab, which shows a picture of each, or with **Version** under **Element**. A set's **Starting point** (**lazer** or **stable**) gives the versions you have not chosen: stable has no top bar, though one can be added, and its **Play button** is the skin's menu button. **Test** (**F5**) lets you use the preview (scroll, select, search, sort) without moving anything or changing the game; **Escape** leaves it. The top bar and the bottom bar change only on the Play menu. Every main component has **Opacity** and **Tint**. The **Results** category picks the results style (**Default**, **Modern V2** or **Legacy**) and arranges its screen in blocks (**Map and player**, **Score and judgments**, **Rank**, **Graph**, **Perfect**, **Mods**, **Buttons**, **Back**, **Other scores** and **Player**) that can be moved, resized, faded and tinted, each in its **lazer**, **stable** or **g0v0** (**Modern V2**) version, mixed freely (**Perfect** has no lazer version, **Other scores** is lazer only and **Player** g0v0 only; the stable **Buttons** are **Retry** and **Watch replay**). A saved arrangement applies to solo results; a set without one looks as before. The stable **Beatmap list** draws its panels with the skin's images, colours and font, as osu!stable's: the open beatmap set stands apart from the others, a closed set shows your best rank, and the panel under the cursor slides out. While both are being compared, **Settings › Debug › Stable list movement** picks **Lazer** (default) or **Stable** for how that list curves and scrolls. The in-game skin layout editor (**Ctrl+Shift+S**) saves Song Select to the active set.
- **Profile banner.** A local profile's page can show your own picture at the top. Click the empty banner to choose a PNG or JPG, drag it to move it, zoom with the wheel or the slider (up to 4×), then **Save** or **Cancel**; right-click to **Change banner**, **Reposition** or **Remove banner**. Each profile has its own, copied into Ritsu's data (scaled down to fit 2560 × 1440): your file and a linked osu!lazer folder are not changed.

- With **PP calc** on, sorting Song Select by difficulty in osu! also calculates the star ratings missing for the active mods, so the order follows them. The progress is shown, and the list updates once you stop scrolling.
- **Parallax during gameplay** in **Settings › User Interface › General**, on by default; turn it off to keep the background still while playing.
- Links to external sites open in your browser. Links to osu! and Torii stay disabled, except Torii beatmap and beatmap set pages.
- **Settings › Torii › Catalogues** now offers the **Beatmap catalogue** setting. It stays in sync with the selector above the beatmap listing.
- The **Frame profiler** is also offered on Linux. It has only been validated on Windows.

### Changed

- The client is now called **Ritsu** everywhere, with its own icon, and the program is `ritsu.exe`. **An installation with `torii.exe` does not update itself into this version: install it again.** Settings and Ritsu's data are copied to Ritsu names the first time, and the old Torii files are left untouched; a linked folder keeps its Torii names.
- Retries, fails and quits count as plays as soon as one object has been judged, including in **Most played**. Attempts made before this below the old threshold cannot be recovered.
- The **Legacy** results screen is drawn with osu!lazer's stable results pieces: it follows the skin's version and plays stable's entrance.
- **RandomV2** was reworked. Its settings are grouped under **Randomize** and **Patternize** (which replaces **Custom angle**), bursts have their own patterns, **Burst spacing** and **Equalize bursts**, and **Equalize jumps** and **Equalize streams** replace the exponential options. A quick retry now draws a new layout, unless it comes within ten seconds of the first note with **Keep seed on early retry** on (the default). Replays made before play as they did.
- **Streamline** follows the map's rhythm to find streams, with a **Minimum stream length** setting (**Auto** by default). Replays made before play as they did.
- Profile pages number the entries of **best performance** and **recent plays**.
- **Accent hue** and **Separate accent hue** no longer need a cosmetic unlock.
- **Song Select** stutters less when you change songs and scroll, using performance fixes from Torii, which also lighten some per-frame work during gameplay and for the cursor trail. In one recording before and one after on the same PC (about a minute of browsing each, measured by a user), freezes over 33 ms went from 11 to 4; the frame rate and smaller stutters changed little, and a gameplay replay measured the same.
- The main menu shows **edit beatmap**, which opens the beatmap editor directly, and **workshop** (**W**) in place of **browse**; it opens **skin workshop** (**W**) and **interface workshop** (**I**). The beatmap listing stays in the top bar. The skin layout editor is no longer in the main menu; open it with **Ctrl+Shift+S** or **Settings › Skin › Skin layout editor**.
- Requests to the beatmap catalogues, beatmap downloads and catalogue covers and previews identify the client as `Ritsu/<version> (+https://github.com/Azuuryy/ritsu)`, as the hinai mirror asks of long-term clients, so the services can recognise Ritsu and contact the project before limiting it. Before, catalogue and download requests sent only `Ritsu`, and covers and previews sent no client name. It names the client and the project, never the player.
- Stable screens use the skin's font on the profile card and the search box, outline the leaderboard's text as osu!stable does, and draw the bottom of a skin's `selection-mode` image once, on the screen's edge.
- **Manage collections** was redesigned in the style of the play queue. On the left, each collection and folder has buttons to add or remove the difficulty (**+**/**−**) or its whole beatmap set, and turns green when it contains the difficulty. On the right, difficulties are listed with their cover, star rating, difficulty name, length and folder; hovering one shows **Go to map** and **Remove**, and right-clicking it offers **Go to map**, **Play now**, **Add to play queue** and **Remove**. **Remove**, like the **−** buttons on the left, takes the difficulty out of the collection and all its folders, even from a folder; **Undo** brings it back. The header has **New folder**, **Add to queue** (the whole collection or folder), **Undo** when there is something to undo, and **Delete**; the same actions and **Rename** are in the right-click menu of a collection or folder, in the tree or the header. Double-click a name to rename it.
- Difficulties are moved by drag and drop: select them (Ctrl and Shift add to the selection) and drop them on a folder or a collection on the left. Within the same collection they are moved; dropped on another collection they are copied, or moved while **Ctrl** is held. Dropping a difficulty on its collection in the tree takes it out of its folders only. The **Move to** list and the **Move folder** and **Move selected** buttons were removed; folders are still moved by dragging them in the tree. The difficulty list stays sorted by title and cannot be reordered.

### Fixed

- Beatmap updates start with your selected catalogue and can check the other mirror when the catalogue and archive disagree. Ritsu keeps your installed beatmap if it is already up to date and verifies the archive’s checksums before importing an update.
- Fixed an intermittent error in the key counter that could leave the gameplay HUD missing when starting a beatmap.
- **Hit Sounder** now takes a slider's sound from its head, which no longer also plays by itself.
- Map packs no longer report an error for the missing audio of their filler difficulties.

## [0.6.0] - 2026-12-01

### Added

- Local profiles: the active profile decides who is playing and new scores are saved under it. Its page (the player name in the top bar, or **Ctrl+P**) shows recent plays, best performances and play statistics; failed and quit plays appear in recent plays for 24 hours, without PP, and are never saved as scores. A profile can have its own colour (**Settings › Ritsu › Profile Colors**), mod rules that select, allow only or block mods, and auto-switch rules that change the active profile when a beatmap starts. Existing Ritsu profiles, their score associations and PP settings are migrated in place.
- **Sudden Death**, **Perfect Death** and **Speedrun** profiles. Sudden Death and Perfect Death profiles always play with their mod, and their first failed play ends them: the profile's scores stay on screen for 30 seconds (a minute with the matching setting), then the profile and the scores played with it are deleted. A Speedrun profile sets a PP or estimated rank goal and times how long the profile is active until the goal is reached.
- **Settings › Ritsu › Rebuild play statistics from saved scores** recalculates every profile's play statistics from its associated scores. A new profile can also be offered the plays already saved under the same player name; they are only associated after confirmation.
- **Play queue** (Tab in Song Select) can be played through: **Start queue** plays the first difficulty, and returning to Song Select after a play of a queued difficulty selects the next one, ready to play. **Play next** puts a difficulty first in the queue (also in the beatmap context menu), **Shuffle** and **Clear** act on the whole queue, and entries can be dragged to reorder them, played now or removed. **Ctrl+Q** adds the selected difficulty and **Ctrl+Shift+Q** puts it next.
- The beatmap listing can use the **hinai** mirror of hinamizawa.ai as well as Torii, without an account. A coloured dot above the listing shows whether each catalogue answers (green available, red unavailable with the reason in its tooltip), and a menu chooses the catalogue: **Automatic** uses Torii and switches to hinai when Torii fails, for searches, beatmap details, update checks and downloads.
- The volume overlay has a mute button on **Music**, **Effect** and **Hitsound**, like the one on **Master**. Muting silences the channel without changing its volume, so unmuting brings it back as it was; useful while mapping to hear only the hitsounds or only the music. Hitsounds are muted in gameplay and in the editor. Mutes last until the game is closed.
- **Settings › Debug › Frame profiler** records a 30-second capture or a continuous recording until stopped, and opens the local profiles folder. Continuous recordings tag frames with the current screen, the open overlays and the Max PP precalculation, write a compressed segment at least every minute and stop by themselves after 2 hours or 2 GiB. The command palette drives the same profiler.
- **Settings › Maintenance › Max PP › Precalculation priority** sets how much the Max PP precalculation competes with the game (Lowest, Low by default, Normal, High). A change applies at once, and frame recordings show which priority was active.
- **Settings › Debug › Max PP › Clear Max PP cache** removes every calculated Max PP value after a confirmation, so a precalculation can be measured from scratch. Scores and their PP are not affected, and the cache can't be cleared while a precalculation runs.
- **Settings › Debug › Interface inspector › Open interface inspector** opens the framework's draw visualiser (also **Ctrl+F1**): every element of the interface as a tree, hidden ones included, with an outline on screen for the hovered entry and its properties.
- For contributors: `tools/Analyze-FrameCapture.py` summarises a frame recording per screen with average FPS, 1% and 0.1% lows, p50/p95/p99 frame times, memory and GC pauses.

### Changed

- **Preview mods in Compose** shows the map as in gameplay, with or without mods: the playfield has the size it has in play (the editor's own playfield is about 25% larger) and follows the gameplay scaling setting. The whole editor interface (top bar, sidebars, timeline and playback controls) is hidden; moving the cursor into the area of the top bar, timeline or playback controls brings it back, and it hides again once the cursor returns to the playfield. Objects cannot be edited while the preview is on.
- The play queue panel was redesigned: a header with the number of maps and their total length, a card for the selected difficulty with **Add to queue** and **Play next**, numbered entries with cover, star rating, difficulty and length, and a guide when the queue is empty. Selecting an entry no longer removes it from the queue.
- Mod cards indicate their origin with a badge. The selection and keyboard highlight still show which mods you are using or selecting.
- PP precalculation is about 40 times faster. On a library of about 8,500 osu!standard difficulties (measured on an i7-14700KF), the automatic precalculation went from about 14 minutes to about 20 seconds, and the full grid (307,296 variants) completes in about 53 seconds. It runs in a separate process without a window, stops while a map is played and resumes afterwards. The calculated values are unchanged.
- **Precalculate full Max PP grid** covers the base mods with their default settings: No mod, HR or EZ, with or without HD, HT, 1.0× or DT, with or without FL (36 variants per difficulty). Other speeds are still calculated when selected.
- Nightcore and Daycore share the Max PP and star rating of Double Time and Half Time at the same speed, since they only change the pitch; the **Adjust pitch** setting of Double Time and Half Time is ignored for the same reason. A value calculated for one is used for the other without a new calculation. Max PP entries saved earlier for Nightcore, Daycore, or Double Time and Half Time with **Adjust pitch** are calculated again once.
- Max PP for mods outside the precalculation is calculated on two background threads instead of the thread shared with Song Select previews.
- Collection subgroups are now folders that can contain other folders. Existing subgroups become top-level folders. A folder can keep each difficulty in a single folder of its branch, and deleting a folder asks whether to move its content up or remove its subfolders. Folders are stored in Ritsu's library, so the shared collections themselves do not change.
- **Manage collections** always uses the tree and panel layout: collections and folders on the left, the selected one's content on the right. The accordion layout was removed.
- Grouping Song Select by **Collections** shows each collection's folders below it, indented. A difficulty placed in a folder is listed in that folder rather than at the collection's top level, and a collection's count includes its folders.
- The Song Select **Options** popover uses smaller buttons grouped under **General**, **For all difficulties** and **For selected difficulty**.
- The beatmap context menus have a single **Copy link** entry, which copies the official osu! page. The former entry copied an unusable offline address.
- The top bar buttons no longer have a light outline.
- Score simulation no longer offers **PP: Stable**; it always uses lazer scoring.
- For contributors: `client/` is now edited directly. The client patches and the bundle marker were removed; `dependencies.json` still records the Torii revision it is based on, and the framework keeps its patch.

### Fixed

- Right-click menus on Song Select scores, and their submenus such as **Collections**, are no longer cut off at the edge of the scores area; they can extend over the carousel and the footer.
- Holding the mouse button on an empty part of the scores area, below the last score for example, reveals the background like the rest of Song Select. Holding on a score still does not.
- The catalogue menu above the beatmap listing is no longer hidden behind the search filters.
- Reopening the beatmap listing no longer reloads the covers of the maps already shown, and its cards are built in the background, so scrolling or loading more results no longer freezes the frame for a moment.
- **Look for similar** opens recommendations for the selected difficulty in your browser.
- **Update** in Song Select and map details only appears when there is something to update: a newer revision in the beatmap catalogue, or a local edit of a published difficulty, which updating restores. A copy of a difficulty made in the editor does not count. Song Select checks the catalogue for the selected map, once per session; map details check when opened. Ritsu asks before replacing a modified local map or a set containing local copies.
- **Max PP** now accounts for mods which only change the performance formula, such as Spun Out and Blinds, which were ignored before. They apply instantly once the difficulty is known. Max PP entries saved before this change are completed by the next automatic precalculation.
- The live star rating during a map drifted towards the end of long maps, because part of the calculation accumulated between steps. Max PP and full calculations were not affected.
- **Details** in the beatmap context menus now loads the set’s information from the beatmap catalogue without signing in, and reports a notification if the request fails. Beatmap links handled by the game use the same lookup.

### Removed

- Difficulty memos, including the `/memo` command. Memos saved earlier in `ritsu/library.json` are dropped the next time the library is saved.
- The old Max PP cache `ritsu/perfect-pp-cache-v1.json` is no longer loaded at startup. Its entries could only match the build which wrote them, and loading it kept about 12 MB in memory (measured on one library). The file stays on disk and can be deleted by hand.

## [0.5.1] - 2026-11-21

### Added

- Open the same collection manager from the orange **Collections** footer button, **Options**, the collection dropdown or a beatmap’s context menu. Add or remove a difficulty or its entire set. A dark-green background marks collections that already contain the selected difficulty.
- Modern V2 results now include a **Play progression** graph in the score details.
- Show or hide difficulty statistics in the mod picker from Gameplay settings or by right-clicking the statistics.

### Changed

- Score simulation now uses the Modern V2 results layout, with editable accuracy, combo and judgement counts beside estimated PP. Open it from **Simulate** in Song Select, with **F4** by itself, or with the existing commands.
- In the local library, **Unranked** marks maps excluded from the active profile’s PP. Maps with an unknown, Unranked or Blacklisted source status display as **Approved** when included. The original status is preserved.
- Difficulty Adjust supports wider settings in extended mode and retains historical values in saved scores. Target BPM can enable extended limits to preserve the original approach rate.

### Fixed

- Song Select ranking badges and Modern V2 results now use the inspected score’s mods and settings for star difficulty, including Spacing Overtime and Random. The ranking badge appears when the displayed star rating changes.
- PP calculations in Song Select report progress more frequently and continue after an individual calculation is cancelled.
- Windows development builds open the same Ritsu database as packaged builds when using the same storage.

## [0.5.0] - 2026-11-18

### Added

- Song Select now has search history, favourites, named pinned searches and smart collections. Pinned searches preserve filters, collection, sort and group. Use **Ctrl+Left Alt** for inline filter suggestions. The sort, group, ranking scope and collection menus support pinning and reordering.
- The shared collection menu supports search, multi-selection, subgroups and undo. Mark scores for analysis from Song Select, your profile or results. The `pbmisses` and `playedthisweek` filters use the active profile.
- Open the local command palette with **Ctrl+Shift+P** and the play queue with **Tab**. Save session presets, simulate scores across all four rulesets, set a target BPM and add private difficulty memos with replay timestamps.
- Assign a score from **All profiles** to an existing or new profile, transfer assigned scores between profiles and explicitly import `.osr` files or linked MOsu/Modosu replays. Standard replay exports use the destination profile name and the original replay can still be exported separately.
- Added osu!standard variants Streamline, No Sliding, Reversed Sliders, One Eye and Decoy Circles. Directional Flicks, Echo, Swing and Phrase Mirror remain readable for existing replays. Variant replays preserve settings, transformation version and seed.
- RandomV2 custom angles now support 15 optional patterns, mirrored responses and progressive spacing. Autoplay can show the numbered trajectory, and retries can reuse or replace the seed. No Sliding and Spacing Adjust offer additional targeting options.
- Local frame diagnostics capture timings and allocations for performance investigation.

### Changed

- Desktop packages bundle **.NET 11**. Standard development and published launches share the selected library and `torii.ini`. Close one Ritsu instance before opening another against the same library.
- Profile PP exclusions persist for future scores. Excluded maps display **Unranked** locally. Reincluding them restores their previous status, or **Approved** if already Unranked. The mod selector also reflects Autoplay, Cinema and the profile's Relax/Autopilot setting.
- Decoy Circles can display a number from **0 to 99** instead of the cross. The minimum gap can be reduced to a quarter beat for dense patterns.
- Shared difficulty calculations, background PP cache writes, lighter profile queries and a catalogue that loads only nearby cards reduce redundant work.

### Fixed

- Fixed the Realm crash when opening a beatmap set's PP menu, the profile score list getting stuck loading, profile scope resetting at restart and incorrect accuracy in `/profile`.
- The Torii catalogue skips pages without new results while a new cursor is available. It remains accessible without signing in.
- Fixed selecting circles and sliders in the editor when their drawable is temporarily unavailable.
- Difficulty memos open replays at the saved timestamp and show an error when the map or replay is unavailable.

### Security

- Updated MessagePack and SignalR to address the advisories reported in the previous build.

Playback of genuine MOsu replays and identity handling in other clients still need confirmation. The Linux crash reported after long sessions remains under investigation. See [VALIDATION.md](VALIDATION.md) for validation scope.

## [0.4.0] - 2026-11-05

### Added

- Browse the Torii beatmap catalogue with search, covers, audio previews and beatmap details, then download and import beatmaps through the existing importer.
- Local profiles show estimated playtime, with a setting to calculate it from full map length or drain length.

### Changed

- Returning from a score opened in a local profile restores song selection on that score's beatmap and difficulty.
- The temporary view of all difficulties in a beatmap set retains the latest selected difficulty when leaving the view; changing sort keeps the view open, while changing group or collection closes it.

## [0.3.1] - 2026-11-03

### Added

- Exclude individual local scores from profile PP in the profile or beatmap ranking, or exclude all existing scores for a beatmap or beatmap set from song select, while retaining their scores and replays.

### Changed

- Rename the Spacing Overtime mod acronym from SO to SOT.

### Fixed

- Load saved skin layouts when their component types refer to different client assembly versions.

## [0.3.0] - 2026-11-03

### Added

- Local result rankings show profile best plays, map rankings and PP gains after a score.
- Sort beatmaps by perfect-play PP or farmability, group them by perfect-play or profile-earned PP, filter by PP, and configure grouping intervals. Perfect-play PP calculations use a persistent cache and can be disabled.
- Sort local scores by PP and reverse sorting with the middle mouse button.
- Local profiles support individual avatars and country or custom image flags.
- View Ritsu release notes offline from the update notification or the settings footer.
- Scores display the star rating calculated with difficulty-changing mods.

### Changed

- Map PP calculations load progressively and account for selected difficulty-changing mods.

### Removed

- Local replay video recording and the FFmpeg experiment. The original Torii o!rdr integration, replay sharing and score screenshots are retained.

## [0.2.4] - 2026-10-29

### Added

- Restored the beatmap catalogue button in the top bar, with an offline placeholder. Online search, downloads, and sign-in remain unavailable.
- Local profiles show an estimated global rank for osu!standard, interpolated from the bundled September 2026 PP sample.
- Local profile owners can choose a profile picture from an image file on their device.

### Changed

- The local rank is displayed as a standalone profile statistic, without a redundant rank history graph.

### Fixed

- Fixed a startup crash caused by profile avatar initialization.
- New local installations use `Guest` for the initial profile name.
- New local scores use the active profile's name. Scores already associated with a Ritsu profile display its current name without changing shared score data.

The profile changes in this release still require manual in-game verification. Compatibility of scores and replays with other clients has not been verified.

## [0.2.3] - 2026-10-29

### Added

- The complete set of Modosu training mods in the shared osu! ruleset list: Metronome, Spacing Adjust, Fun Spacing (Spacing Overtime), Circle Generation, No Sliding, RandomV2, and Miss Challenge.
- A consistent presentation for Modosu mods, with dedicated styling, settings, and tooltips; replay settings for RandomV2 and Spacing Adjust.
- JSON mod preset import and export, a live star counter that can be added to the HUD in the skin editor, and a replay progress setting.

### Changed

- Mods are integrated into the existing osu! ruleset rather than a separate ruleset; the shared mod list and shared score/replay behavior are preserved.
- Modosu mods now use a unified visual style alongside Torii-exclusive mods, with a dedicated border and a reusable style for future Ritsu mods.

## [0.2.2] - 2026-10-29

### Added

- Multiple local profiles can be created, selected, renamed, and deleted; each profile has a stable ID.
- A profile page with recent scores and best performances by mode, local PP estimates, and a per-profile option to include Relax and Autopilot in PP.
- Local leaderboards can be filtered to the active profile or show all profiles, including historical scores without a profile association.

### Changed

- New scores are associated with the active profile through separate local metadata. Existing scores remain in shared storage and are not associated with any profile automatically.

### Fixed

- Profile statistics now load with a Realm-compatible query.
- Local profile interface display and navigation.

On an earlier build, the user reported that all four modes, profile-based score separation, and the star counter worked. The revised interface and loading fixes still need manual verification. Compatibility of mods, scores, and replays with other clients has not been verified.

## [0.2.1] - 2026-10-29

### Added

- Local profiles for all four modes, with new-score association, local leaderboard filters, and configurable PP estimates.
- Miss Challenge mod with a manual limit or a limit based on the best local score.
- JSON mod preset import and export, an in-game star counter, and a replay progress setting.
- A dedicated border for Modosu mods and a style prepared for future Ritsu mods.
- An option to skip directly to the end of breaks.

### Changed

- Access profiles from the top bar, with a page for statistics, scores, PP history, and local rankings.
- The star counter can be added and positioned freely in the skin editor.
- Modosu mods are styled more like Torii-exclusive mods, and the all-profiles filter is easier to find.

On an earlier build, the user reported that all four modes, profile-based score separation, and the star counter worked. Moving profiles and the counter, visual changes, and compatibility with other clients still need manual verification.

## [0.2.0] - 2026-10-28

### Added

- Optional linking to an existing osu!lazer folder, with local detection and direct access to shared data; local Ritsu storage remains available.
- The first set of Modosu mods in the shared osu! ruleset list: Metronome, Spacing Adjust, Fun Spacing, Circle Generation, No Sliding, and RandomV2.
- Replay settings for RandomV2 and Spacing Adjust.
- The Modosu license is included in the distributed package.

### Changed

- The metronome menu offers rates of 0.25×, 0.5×, 1×, 2×, and 3×.
- Metronome subdivision calculations avoid slowing down ticks at higher rates.
- Linked-data controls and first-run setup let users explicitly choose shared osu!lazer storage.

### Fixed

- Restored local detection and import from osu!stable installations.
- Validation fixtures are found in their source folder, `tools/fixtures`.
