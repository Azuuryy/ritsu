# Transition from Torii to Ritsu: spec (Task 6)

Inventory behind this spec: `2026-12-11-rename-inventory.md` (read-only, 2026-12-11). Counts below come from it; the literal/comment split was approximate.

## Decisions (Nathan, 2026-12-11)
1. **Executable:** rename `torii.exe` to `ritsu.exe`, with a bridge so existing installs keep updating.
2. **Data files:** write under Ritsu names; read the old `torii*` names as fallback; never delete or overwrite them, especially inside a linked osu!lazer folder.
3. **Android and macOS identifiers:** rename now (`sh.shikkesora.torii`, `com.shikkesora.torii`). Consequence stated to Nathan and accepted: installs under the old identifiers are separate applications and will not receive updates under the new one.

## What is renamed
- User-visible name: `GAME_NAME` ("Torii Nova"), window title, `Product`/`AssemblyTitle`/`Title`/`Description` in `osu.Desktop.csproj`, main-menu and welcome texts, settings section names, notifications, updater texts. About 82 files hold the capitalised literal "Torii".
- Icon: `torii.ico`, `torii.icns`, `torii-512.png` replaced by Ritsu artwork. A Ritsu logo exists (`client/osu.Game/Textures/Ritsu/logo.png`); the icon files still have to be produced from it.
- Executable and packaging names, and the Android/macOS identifiers.
- Data names: `torii.ini`, the `torii/` sidecar folder (NewFeatureTracker, PinnedSkinsStore), `torii-difficulty-recalc.journal`, `.torii-vulkan-session`.

## What stays
- Credits, licence files, `dependencies.json` (Torii remains the stated base), "Torii (Stable)" labels that name the real project, namespaces and type names (about 70 namespace lines, 79 distinct type names in upstream code), the 28 shipped `.toriicosmetic` files and their extension.

## Layers, each its own commit, on a clean tree
1. **Strings and assets:** user-visible text and icon files. Tests: a scan test that fails if a user-visible literal still says "Torii" outside an allow-list (credits, "Torii (Stable)").
2. **Data fallbacks:** new names written, old read. Test first: `RenameKeepsExistingProfile` (a storage folder with `torii.ini`, `torii/` and the journal opens with all settings, profiles and interface sets; old files remain byte-identical afterwards; nothing is written into a linked folder under the new name unless the player chose to).
3. **Executable and packaging:** `AssemblyName` to `ritsu`; packaging scripts and the update package. Bridge: see the open point below.
4. **Mobile and macOS identifiers.**

## Open points to verify before layer 3 (not verified)
- The updater applies packages with Velopack (`WaitExitThenApplyUpdates`). Whether an older build named `torii.exe` can update into a package whose main executable is `ritsu.exe`, and whether the shortcut and the "restart after update" still find it, needs a real update cycle: package a test build under the old and the new name and update one into the other. Until that is done, the bridge (for example a small `torii.exe` that starts `ritsu.exe`) is a hypothesis.
- The Discord Rich Presence asset keys and other names configured outside the repo.
- Whether any lazer-folder detection depends on a `torii`-named marker (only UI strings found).

## Out of scope
New artwork (Nathan provides or approves), changing `dependencies.json`, touching upstream namespaces.
