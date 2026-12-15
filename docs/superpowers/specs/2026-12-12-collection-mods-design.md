# Mods saved with collection entries (Task 8)

Nathan (plan, "Improvement" before point 1): adding a map to a collection keeps the mods selected at that moment; opening it from the collection restores them. Default on.

## Facts (inventory 2026-12-12, read, not run)
- The realm `BeatmapCollection` holds only ID, name, MD5 hashes and a date, and may be shared with a linked osu!lazer folder. Its format must not change.
- Ritsu already keeps per-collection data keyed by collection Guid and MD5 in `ritsu/library.json` (`RitsuLibrary`, default storage, never the linked folder), and already saves mods as `APIMod` JSON there (session presets), with a reader that refuses unknown mods or settings (`OsuGame.RitsuCommands.cs` `readRitsuMods`).

## Design
- **Store:** in `library.json`, one entry per (collection ID, beatmap MD5): ruleset and `APIMod` list, system mods excluded. No new file.
- **Capture:** two choices wherever the user adds a difficulty or set to a collection. The normal "Add" stores the selected mods, or nothing when no mod is selected. "Add as NoMod" stores an explicit empty list. "/favorite" and the Song Select dropdown toggle behave like the normal "Add". Imports (legacy osu! collections, playlist to collection) store nothing.
- **Open:** no entry keeps the current mods; a stored empty list clears them; a stored list restores it.
- **Rows:** a collection row shows the saved mod icons, or a "NM" mark for a NoMod entry.
- **Copy and move** between collections carry the entry. Folders inside a collection share the collection's entry.
- **Restore:** "Go to map" and "Play now" from a collection, using the collection you opened it from. The ruleset is switched first, then the mods are applied.
- **Missing or invalid mod** (uninstalled ruleset, unknown acronym or setting): the map opens with the current mods and a notification says which were not restored.
- **Removal and delete:** entries stay (collection delete has an undo that restores the same ID); an entry without membership is ignored and overwritten on the next add.
- **Not covered:** a map update changes its MD5 and the stored mods are not moved; other clients do not see them.

## Decided by Nathan (2026-12-12)
1. A map added before this feature keeps the current mods.
2. The choice between current mods and NoMod is made when adding (two buttons).
3. Saved mod icons are shown on the collection row.

## Tests
`AddingStoresCurrentMods`, `AddingWithoutSelectionStoresNothing`, `AddAsNoModStoresEmptyList`, `OpeningFromCollectionRestoresMods`, `MissingModOpensWithoutChangingMods`, `CopyCarriesMods`, `CollectionRealmIsUnchanged`.
