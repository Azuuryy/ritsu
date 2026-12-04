# Ritsu — quick start

1. Extract the entire ZIP into a new folder.
2. Open **Launch Ritsu.cmd** (**Launch Ritsu.sh** on Linux). The program is still named `torii.exe` and keeps parts of the Torii identity while Ritsu transitions from Torii.
3. Choose the detected osu!lazer folder or select one manually to share its data. You can also keep local storage. Reopen the game after confirming; no account is required.
4. Drag `.osz` maps or `.osk` skins into the window. Import is also available through **Settings → Maintenance → Import files**.
5. Choose **Play → Solo**. Modosu mods are available in the shared osu! mod list.

Scores and replays from regular plays are local. Autoplay and replay behavior remain as in Torii: watching a replay does not create a new score. An imported `.osr` file requires its corresponding map to be available locally.

Original archives are kept after import.

## Profiles and training

The active profile decides who is playing: new scores are saved under it, and its page shows recent plays, best performances and play statistics. Failed and quit plays appear in recent plays for 24 hours, without PP, and are never saved as scores. A profile can have its own colour (**Settings › Ritsu › Profile Colors**), mod rules that select, allow only or block mods, and auto-switch rules that change the active profile when a beatmap starts.

Three special profiles add a challenge. **Sudden Death** and **Perfect Death** profiles always play with their mod, and their first failed play ends them: the profile's scores stay on screen for 30 seconds (a minute with the matching setting), then the profile and the scores played with it are deleted. A **Speedrun** profile sets a PP or estimated rank goal and times how long the profile is active until the goal is reached.

**Settings › Ritsu › Rebuild play statistics from saved scores** recalculates every profile's play statistics from its associated scores. A new profile can also be offered the plays already saved under the same player name; they are only associated after you confirm.

Open profiles with the player-name button in the top bar, or press **Ctrl+P**. Use the profile chips below the name to switch profiles; select **+** to create one. Right-click a chip to rename or delete that profile and, for the active profile, choose whether Relax and Autopilot count toward PP. Right-click an individual score in the profile or beatmap ranking to include or exclude it from that profile's PP while keeping its score and replay. In song select, the beatmap and beatmap set menus also let you include or exclude all of that profile's existing scores for the difficulty or set; the action appears below **Edit** when available. The page shows recent scores and best performances for the mode selected in the game bar.

In the local library, maps reported as Unranked, unknown or Blacklisted by their source display as **Approved** when included in the active profile’s PP. **Unranked** marks a difficulty excluded from that profile’s PP. A set shows Unranked when all its difficulties are excluded. Ritsu evaluates this when displaying installed maps, including imports and downloads, and retains their source metadata.

To move a Ritsu score to another profile, right-click its row in the map leaderboard and choose **Transfer score to profile**, then select the destination and confirm. Choose **All profiles** to access scores belonging to another profile. The score's PP inclusion setting follows it, and the destination profile's beatmap exclusions still apply. The transfer changes Ritsu's profile association without modifying the shared score or replay. The standard replay export writes the associated profile's current display name into the exported copy. The copy retains the original online identifiers and all other replay data, so other clients may still associate it with the original account. To preserve the recorded name and bytes, right-click the score in the profile or map leaderboard and choose **Export original replay**.

To explicitly import a replay, right-click a profile chip and choose **Import replay to this profile**, or run `/import replay` from the command palette. Choose a destination profile and an `.osr` file, a detected MOsu/Modosu score in the linked library, or all detected scores. The corresponding beatmap must be installed. Original files and linked scores are kept; importing creates or associates a local score and therefore writes to the selected storage. Unsupported mods and settings are reported instead of silently discarded. Some map-transforming mods may play differently, so check imported replays in game. Actual MOsu replay compatibility across clients has not yet been verified.

New scores go to the active profile; existing scores are not associated automatically. Scores already associated with a Ritsu profile display that profile's current name without changing the shared score database. On a map's selection screen, open **Ranking** and choose **All profiles** from the leaderboard menu to show every local score for that map, including scores that are not associated with a profile. **Current profile** filters to the active profile. In the classic selection screen, the same menu is above the scores.

Estimated playtime is calculated from the recorded scores counted for the selected profile and ruleset. Choose **Map Length** or **Drain Length** in **Settings → Torii → Gameplay**. Map Length spans the first to last playable object, including breaks; Drain Length excludes breaks within that interval. Fixed speed mods, including custom rates, adjust the duration. The estimate uses the full map even for a saved failed score; attempts without a saved score, replay viewing and autoplay are not included. Missing or changed beatmaps and unsupported variable-speed mods are omitted and counted in the playtime tooltip. This is not a measure of wall-clock time.

PP values are local estimates. The rank and graph compare local profiles only for the selected mode; they are not official rankings. History is reconstructed using the current profiles and PP settings. Deleting a profile removes its score associations but keeps scores and replays in shared storage.

The Torii beatmap catalogue supports browsing and downloading maps without an account. You can also import files from your computer or link an existing osu!lazer library. Imports into a linked library also change that installation's shared data.

Import and export JSON presets through **Settings → Maintenance → Mod Presets**. In the skin editor, add **RitsuLiveStarCounter** to the HUD components and place it where you want; it displays cumulative difficulty during play. The option to skip directly to the end of breaks is under **Settings → Torii → Gameplay**.

In **RandomV2** settings, enable **Custom angle** and check any of the 15 **Patterns**, including **Star**, **Square (90°)** and **Octagon (45°)**. RandomV2 uses the seed to choose among the selected patterns at phrase boundaries. Clear the selection to show **Angle without patterns** and edit the base angle. That angle also defines the base layout for transitions and for phrases where no selected pattern fits.

In the RandomV2 Autoplay preview, open **RandomV2 Settings** to see the numbered trajectory and choose **Use this seed**. In solo pause or fail, use **Retry same seed** or **New seed**. Quick retry keeps the current seed. **Separate pattern selections**, **Mirrored responses** and **Progressive spacing** are under **Custom angle**.

In osu!standard, **Streamline** is in **Difficulty Reduction**. It removes alternate interior notes from long streams. **One Eye** is in **Difficulty Increase**. It halves the approach rate after other difficulty adjustments, for example from 10 to 5 after Hard Rock. **No Sliding**, **Reversed Sliders**, **Directional Flicks** and **Decoy Circles** are also in **Difficulty Increase**. In **Decoy Circles** settings, choose a minimum interval from 2 to 32 beats and select **Real Fake** or **Grayscale**. Both use the skin's circle with a centered white cross or a configurable number. Ignored decoys fade without a miss animation. The interval defaults to eight beats at the tempo of the last decoy. Minimum note spacing defaults to half a beat; set it to a quarter beat to allow decoys in denser patterns where there is enough room. The local PP bonus is `0.10 × weight × count / (20 + count)`, where count is the number of placed decoys. The weight is 1 for Grayscale and 2 for Real Fake. Directional Flicks is marked **WIP** and cannot be activated from its card in the mod selector.

## Library and everyday play

- Click the Song Select search field to open history, favourites and pinned searches. Use **+** beside **Pinned searches** to name the current search and keep its filters, collection, sort and group. Right-click a pinned search to rename it or replace its settings. Press **Ctrl+Left Alt** at the search cursor for filter suggestions, then use **↑**, **↓** and **Tab** or click a suggestion.
- Right-click a sort, group, ranking scope or collection dropdown to arrange its entries. Star the ones you use often and choose **Manual**, **Alphabetical** or **Most used**. In manual mode, drag an entry or focus it and press **↑** or **↓**.
- The **Collections** menu on a difficulty, profile score or result can add the difficulty or its set to a native collection. **Manage collections** shows your collections and their folders as a tree on the left and the selected one's content on the right. Select a collection or folder to search and select multiple difficulties, create nested folders, move folders (drag them in the tree or use **Move folder**) or remove entries. Group Song Select by **Collections** to browse the same folders in the carousel. The undo button restores the last removal. A score marked for analysis appears in the active profile's score page.
- For a beatmap set or difficulty with an online ID, the right-click menu shows **Details**, which loads the set's information from the Torii catalogue without signing in. A difficulty opens with that difficulty selected. **Copy link** copies the official osu! page (`osu.ppy.sh`). On a difficulty, **Look for similar** opens a recommendations page for that difficulty on an external site (`bobert-web.pages.dev`). Maps without an online ID, such as local-only maps, do not show these entries.
- Right-click a pinned search and choose **Create smart collection**. Select it from the collection dropdown. For practice, try `length<2m pbmisses>=1 pbmisses<=3 playedthisweek=no`. The personal best follows the active profile's local score ranking, and the week starts on Monday in local time. The `length` filter uses Song Select's existing duration rounding.
- Open the command palette with **Ctrl+Shift+P** from the main menu, Song Select or results. Use `/recent` to open the latest score in the active mode, `/mods` to load a mod preset, and `/queue` to manage the session's play queue. **Select next queued difficulty** brings the map into Song Select. Use `/session save` in Song Select to capture the current mods, speed, skin, HUD settings and starting search.
- Use **Set target BPM** in Song Select to preview and apply a fixed playback rate, choosing the reference section on maps with changing BPM.
- Open the **play queue** with **Tab** in Song Select. **Ctrl+Q** adds the selected difficulty and **Ctrl+Shift+Q** (or **Play next** in the beatmap menu) puts it first. **Start queue** plays the first difficulty; returning to Song Select after a queued play selects the next one, ready to play. Entries can be dragged to reorder them, played now or removed, and **Shuffle** and **Clear** act on the whole queue.
- The beatmap listing can search and download from Torii or from the **hinai** mirror of hinamizawa.ai, without an account. The coloured dot above the listing shows whether each catalogue answers, and its menu chooses the catalogue: **Automatic** uses Torii and switches to hinai when Torii fails.
- In the volume overlay, **Music**, **Effect** and **Hitsound** have a mute button like **Master**. Muting keeps the volume level, and mutes last until the game is closed; for example, mute the music while mapping to hear only the hitsounds.
- In the editor, **Preview mods** in Compose shows the map as in gameplay, with or without mods, and hides the editor interface until the cursor moves to its edges.
- **Max PP** values are precalculated in the background. **Settings › Maintenance › Max PP › Precalculation priority** sets how much this competes with the game, and **Precalculate full Max PP grid** covers the common mod combinations in advance.

## Diagnostics

- **Settings › Debug › Frame profiler** records a 30-second capture or a continuous recording until stopped, and opens the folder with the recordings. The command palette drives the same profiler.
- **Settings › Debug › Interface inspector** (also **Ctrl+F1**) shows every element of the interface as a tree.
- **Settings › Debug › Max PP › Clear Max PP cache** removes the calculated Max PP values so they are calculated again; scores and their PP are not affected.

Decoy Circles can display a fixed number from 0 to 99 instead of the cross. Set **Decoy number** to -1 to keep the cross.

## Data and updates

By default, data is stored in `%APPDATA%\Ritsu`. If you choose an osu!lazer folder, Ritsu uses it directly: changes to maps, scores, skins, or collections may be visible in both clients. Avoid running both clients against the same data at the same time. The setting is also available under **Settings → Torii → Data source**. The configuration file is still named `torii.ini`. Development launches and published builds using the standard Ritsu data folder share this configuration and the selected library. Close one before launching the other. Existing `torii.dev.ini` files are left in place.

To update, close the game and extract the new package into a different folder. Archive installations do not update themselves; see [INSTALLATION.md](INSTALLATION.md#update-and-remove). No system file associations are installed.

## Online and offline behaviour

Everything except the beatmap catalogue works without a connection. With a connection, the catalogue (Torii or the hinai mirror) searches and downloads maps without an account, and **Look for similar** opens BoBERT recommendations in your browser when you choose it. These requests identify themselves as `Ritsu/<version> (+https://github.com/Azuuryy/ritsu)`, naming the client and the project but not you. Sign-in, the store, online leaderboards, chat, presence, telemetry and report submission are unavailable. Discord, WebSocket server, and legacy local TCP integrations are disabled. The map generator that installs external tools is not offered; the classic map editor remains available.

Local logs are available from **Settings → General → Open Torii folder**, then `logs`. Do not use legacy Modosu firewall or DLL installation tools with this client.
