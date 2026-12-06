# Interface element library (Gameplay) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The Gameplay category's component library gets one tab per kind of interface element. Each tab lists the generic types
(which follow the active skin), then every installed skin's own version. A legacy skin's version is placed as a copied "skin piece"
that keeps its look whatever skin is active.

**Architecture:**
- A piece store under `ritsu/interfaces/pieces/<id>/` holds copied images, a `skin.ini` and a `piece.json`.
- `RitsuPieceSkin` is a `LegacySkin` fed by a byte store, either in memory for tile pictures or from the piece folder.
- `RitsuSkinPiece` is a serialisable element with hidden settings (`PieceID`, `ComponentType`). It draws its legacy component inside a
  `SkinProvidingContainer(RitsuPieceSkin)`, which falls back to the active skin for every other lookup.
- `WorkshopInterfaceCatalogue` decides the tabs and their entries. `WorkshopComponentLibrary` is rebuilt around it.

**Tech Stack:** C# / osu!framework, NUnit visual and non-visual tests.

**Spec:** `docs/superpowers/specs/2026-12-06-skin-workshop-interface-library-design.md`

## Global Constraints

- Never write to skins, the realm or linked osu!lazer data. Copies go only to `ritsu/interfaces/pieces/` in Ritsu's own data (the
  `libraryStorage` used for `RitsuInterfaceStore` in `OsuGameBase`).
- No automatic deletions or migrations. Unused piece folders stay.
- An interface without pieces loads as before. A piece whose folder is missing draws its component with the active skin and does not
  throw.
- `LibraryComponentType` members are stored by name: append new ones, never rename.
- Placing works as today: `Place` puts a new element at the centre with centre anchor and origin, on the current layer, and refuses on
  a locked layer.
- Usual project rules:
  - C#/MD files are CRLF (some with a BOM). Edit them with Python byte edits, never `sed -i`. New files must be CRLF.
  - No `object.Equals`.
  - Commits are local, task files only, and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Docs (GUIDE, CHANGELOG, ROADMAP, VALIDATION) wait for Nathan's own review. Not in this plan.

## Review Focus

1. **Pasting a skin piece outside the gameplay interface.** The workshop and the in-game editor share a clipboard. Pasting into a
   non-interface target (main menu, song select) must not write a piece into a skin layout: the piece is skipped. Test in Task 3.
2. **Fonts placed from a skin with a custom prefix** (`ScorePrefix = fonts/score`). Glyphs are renamed to the default prefix on copy and
   draw correctly. Test in Task 2.
3. **The same skin's element placed twice.** One piece folder is reused (same id), not two. Test in Task 2.
4. **Undo/redo, copy/paste and Follows playfield on a piece.** It keeps its `PieceID` and look. Test in Task 3.
5. **A skin piece listed in the generic tiles or the in-game toolbox** would be a blank component: it must be excluded from
   `GetAllAvailableDrawables`. Test in Task 3.

---

### Task 1: Image sets for rank letters and the key overlay

**Files:**
- Modify: `client/osu.Game/Skinning/Library/LibraryComponentType.cs` (append `RankLetters`, `KeyOverlay`)
- Modify: `client/osu.Game/Skinning/Library/LibraryComponentLayers.cs` (`For`, `TitleOf`)
- Test: `client/osu.Game.Tests/NonVisual/RitsuLibraryTest.cs` (or the matcher's existing test file, if one covers `SkinElementMatcher`)

**Interfaces:**
- Produces:
  - `LibraryComponentType.RankLetters`, with layers `ranking-XH-small`, `ranking-X-small`, `ranking-SH-small`, `ranking-S-small`,
    `ranking-A-small`, `ranking-B-small`, `ranking-C-small`, `ranking-D-small`, titled "Rank letters".
  - `LibraryComponentType.KeyOverlay`, with layers `inputoverlay-key`, `inputoverlay-background`, titled "Key overlay".

- [ ] **Step 1: Write the failing tests**
  - `SkinElementMatcherFindsRankLetters`: `SkinElementMatcher.HasOwn(LibraryComponentType.RankLetters, new[] { "ranking-S-small@2x.png" }, null, new SkinRetouches())` is true.
  - `SkinElementMatcherFindsKeyOverlay`: `SkinElementMatcher.HasOwn(LibraryComponentType.KeyOverlay, new[] { "inputoverlay-key.png" }, null, new SkinRetouches())` is true.
- [ ] **Step 2: Run them.** Run `dotnet test osu.Game.Tests --filter "FullyQualifiedName~SkinElementMatcherFinds"`. Expected: they fail to
  compile (unknown members).
- [ ] **Step 3: Append the two members and their layers and titles.** `ConfigKeys` stays empty for both.
- [ ] **Step 4: Run them again.** Expected: PASS. Also run the library filter (`FullyQualifiedName~Library`). Expected: no new failures.
- [ ] **Step 5: Commit.** Message: `feat(skin-workshop): rank letters and key overlay image sets`.

### Task 2: Piece store and piece skin

**Files:**
- Create: `client/osu.Game/Skinning/Interfaces/RitsuInterfacePieceStore.cs`
- Create: `client/osu.Game/Skinning/Interfaces/RitsuPieceSkin.cs`
- Modify: `client/osu.Game/OsuGameBase.cs` (cache `new RitsuInterfacePieceStore(libraryStorage)` beside `RitsuInterfaceStore`)
- Test: `client/osu.Game.Tests/NonVisual/RitsuInterfacePieceStoreTest.cs`

**Interfaces:**
- Produces:
  - `public record RitsuInterfacePiece(string ID, string ComponentType, LibraryComponentType ImageSet, Guid SourceSkinID, string SourceName)`.
    `ComponentType` is the assembly-qualified name, as `SerialisedDrawableInfo` stores types.
  - `RitsuInterfacePieceStore`:
    - `RitsuInterfacePieceStore(Storage gameStorage)`, rooted at `ritsu/interfaces/pieces`.
    - `string Create(Type component, LibraryComponentType imageSet, Guid sourceSkinID, string sourceName, IReadOnlyDictionary<string, byte[]> files, IReadOnlyDictionary<string, string> config)`
      returns the id.
    - `RitsuInterfacePiece? Get(string id)`.
    - `IResourceStore<byte[]>? FilesOf(string id)`.
  - `RitsuPieceSkin : LegacySkin`, built with `RitsuPieceSkin(string name, IResourceStore<byte[]> files, IStorageResourceProvider? resources)`.
    It reads images and `skin.ini` from `files`, following the `TestLegacySkin` pattern in
    `client/osu.Game/Tests/Visual/SkinnableTestScene.cs` (a `new SkinInfo { Name = name }` with the store as the fallback store).
  - `public static IReadOnlyDictionary<string, byte[]> RitsuPieceSkin.Normalise(LibraryComponentType imageSet, IReadOnlyDictionary<string, byte[]> files, string? glyphPrefix)`
    renames glyph files to the default prefix: `score-` for `ScoreFont` and `combo-` for `ComboFont`. Folders are dropped, extensions
    and `@2x` are kept. Other sets come back unchanged.

**Decisions:**
- **The id:** the first 16 hex characters of a SHA-256 over the component type name, the image set, the sorted file names with their
  bytes, and the sorted config pairs. The same input gives the same id. When the folder already exists, nothing is rewritten.
- **The folder:** holds the files under their normalised names. Its `skin.ini` has a `[General]` section with only the config pairs,
  plus `Name: <sourceName>`. `piece.json` holds the record.
- **Errors:** `Get` returns null for a missing or unreadable folder and logs once per id. It never throws.

- [ ] **Step 1: Write the failing tests.** Use a `TemporaryNativeStorage`.
  - `CreateWritesFilesSkinIniAndRecord`: after creating a `HealthBar` piece from `{ "scorebar-bg.png": A, "scorebar-colour@2x.png": B }`:
    - `Get(id)` gives the record's `SourceName`;
    - `FilesOf(id).Get("scorebar-colour@2x.png")` equals `B`;
    - `skin.ini` contains `Name: WhiteCat`.
  - `SameInputReusesTheFolder`: two `Create` calls with equal input return the same id, and `pieces` has one folder.
  - `GlyphsTakeTheDefaultPrefix`: `Normalise(ScoreFont, { "fonts/score/score-0.png": X }, "fonts/score")` has the single key
    `score-0.png`.
  - `MissingFolderGivesNull`: `Get("0123456789abcdef")` is null.
  - `PieceSkinDrawsItsFiles`: a `RitsuPieceSkin` over an in-memory store holding a 16×16 PNG `scorebar-bg.png` returns a non-null
    `GetTexture("scorebar-bg")`. This one is headless: put it in a visual test class if a renderer is needed.
- [ ] **Step 2: Run them.** Expected: FAIL (types missing).
- [ ] **Step 3: Implement both classes and cache the store in `OsuGameBase`.**
- [ ] **Step 4: Run them again.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(interfaces): piece store and piece skin for copied interface elements`.

### Task 3: The skin piece element

**Files:**
- Create: `client/osu.Game/Skinning/Interfaces/RitsuSkinPiece.cs`
- Modify: `client/osu.Game/Skinning/SerialisedDrawableInfo.cs` (`GetAllAvailableDrawables` excludes `RitsuSkinPiece`)
- Modify: `client/osu.Game/Overlays/SkinEditor/RitsuLayersSection.cs` (element row name: `(item as RitsuSkinPiece)?.DisplayName ?? type name`)
- Modify: `client/osu.Game/Overlays/SkinEditor/SkinEditor.cs` (paste skips `RitsuSkinPiece` when the target is not an interface zone,
  i.e. `RitsuInterfaceZones.For(target.Lookup) == null`)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneSkinPiece.cs`

**Interfaces:**
- Consumes: Task 2's `RitsuInterfacePieceStore`, `RitsuPieceSkin`.
- Produces:
  - `RitsuSkinPiece : CompositeDrawable, ISerialisableDrawable`.
  - `[SettingSource("Piece", HideInSettings = true)] Bindable<string> PieceID`.
  - `[SettingSource("Component", HideInSettings = true)] Bindable<string> ComponentType`.
  - `string DisplayName`: "<component title> (<source skin name>)", or the component's type name when the piece is missing.
  - `static RitsuSkinPiece For(RitsuInterfacePiece piece)`.
  - `bool UsesFixedAnchor { get; set; }` and `IsEditable => true`.

**Decisions:**
- **Size:** `AutoSizeAxes = Both`, so resizing scales it, as legacy components do.
- **Drawing:** when `PieceID` changes or on load, rebuild the child. It is the component created from `ComponentType`, inside
  `new SkinProvidingContainer(pieceSkin)` when the store has the piece, otherwise directly (the active skin draws it).
- **Disposal:** the piece skin is disposed with the element.

- [ ] **Step 1: Write the failing tests.** Use a `SkinEditor` on a `PlayerTestScene` with interfaces, as in `TestSceneInterfaceLayers`.
  - `PieceDrawsItsOwnImages`: seed a piece of `LegacyHealthDisplay` from a skin whose `scorebar-bg` is a red 16×16 PNG. Add
    `RitsuSkinPiece.For(piece)` to the HUD zone. The `LegacyHealthDisplay` inside it shows a sprite whose texture is the piece's
    (compare the texture size, or the `TextureGL` source name).
  - `MissingPieceDrawsTheActiveSkins`: a `RitsuSkinPiece` with `PieceID = "missing"` and the `LegacyHealthDisplay` type loads, has one
    child, and throws nothing.
  - `PieceSurvivesSaveAndReload`: place a piece, `session.Show(session.Draft)`, wait for the reload. The rebuilt zone has a
    `RitsuSkinPiece` with the same `PieceID`.
  - `PieceSurvivesUndoCopyPasteAndFollowsPlayfield`: undo then redo keeps `PieceID`; copy then paste makes a second piece with the same
    `PieceID`; `SetFollowsPlayfield(true)` keeps it.
  - `PieceIsNotListedAsAComponent`: `SerialisedDrawableInfo.GetAllAvailableDrawables()` does not contain `typeof(RitsuSkinPiece)`.
  - `PasteOutsideTheInterfaceSkipsPieces`: with a piece in the clipboard and a main-menu target, paste adds nothing.
  - `LayersListShowsTheSourceName`: the element row of a piece from "WhiteCat" contains "WhiteCat".
- [ ] **Step 2: Run them.** Run `dotnet test osu.Game.Tests --filter "FullyQualifiedName~TestSceneSkinPiece"`. Expected: FAIL.
- [ ] **Step 3: Implement the element, the exclusion, the row name and the paste guard.**
- [ ] **Step 4: Run them again.** Expected: PASS. Also run the HUD/SkinEditor filter. Expected: no new failures against
  `trx-hud-base`.
- [ ] **Step 5: Commit.** Message: `feat(interfaces): skin piece element drawing copied images`.

### Task 4: Catalogue of tabs and entries

**Files:**
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopInterfaceCatalogue.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopInterfaceCatalogue.cs` (needs `SkinManager`)

**Interfaces:**
- Consumes: `WorkshopSkinCatalogue.For(LibraryComponentType, SkinManager)` and the Task 1 sets.
- Produces:
  - `public enum WorkshopInterfaceTab { Health, Score, Combo, Accuracy, Rank, Keys, Progress, Other }`.
  - `public static string Title(WorkshopInterfaceTab tab)`, giving "Health", "Score", "Combo", "Accuracy", "Rank", "Keys", "Progress",
    "Other".
  - `public static WorkshopInterfaceTab TabOf(Type component)`.
  - `public static (Type Component, LibraryComponentType ImageSet)? LegacyOf(WorkshopInterfaceTab tab)`.
  - `public abstract record WorkshopInterfaceEntry(string Name)` with three subtypes:
    - `GenericEntry(Type Component)`;
    - `CodeEntry(Live<SkinInfo> Skin, SerialisedDrawableInfo Info)`;
    - `LegacyEntry(WorkshopSkinEntry Skin, Type Component, LibraryComponentType ImageSet)`.
  - `public static IReadOnlyList<WorkshopInterfaceEntry> EntriesFor(WorkshopInterfaceTab tab, IEnumerable<Type> available, SkinManager skins)`.

**Decisions:**
- **`TabOf`, by base type:**

  | Base type | Tab |
  |---|---|
  | `HealthDisplay` | Health |
  | `GameplayScoreCounter` or `ScoreCounter` | Score |
  | `ComboCounter` | Combo |
  | `GameplayAccuracyCounter` | Accuracy |
  | type name containing "RankDisplay" | Rank |
  | `KeyCounterDisplay` | Keys |
  | `SongProgress` | Progress |
  | anything else, PP counters included | Other |

  Ruling against the spec's "may": the legacy PP counter is not offered as a piece.
- **`LegacyOf`:**

  | Tab | Component | Image set |
  |---|---|---|
  | Health | `LegacyHealthDisplay` | `HealthBar` |
  | Score | `LegacyScoreCounter` | `ScoreFont` |
  | Combo | `LegacyDefaultComboCounter` | `ComboFont` |
  | Accuracy | `LegacyAccuracyCounter` | `ScoreFont` |
  | Rank | `LegacyRankDisplay` | `RankLetters` |
  | Keys | `LegacyKeyCounterDisplay` | `KeyOverlay` |
  | Progress, Other | none | none |
- **Order:**
  1. Generic entries, sorted by name: the types in `available` whose tab matches, named "<Type name> (active skin)".
  2. Code entries: the built-in Argon, Argon Pro and Triangles skins first, then installed skins of those styles. Each skin's
     `LayoutInfos[MainHUDComponents]` gives one entry per drawable info for the osu! ruleset and global, whose type's tab matches. The
     entry is named with the skin's name; when a skin has two of the same type, " 2", " 3"… is added.
  3. Legacy entries from `WorkshopSkinCatalogue.For(imageSet)`, in its order (classic first).
- **Reads:** skin layouts come from `skins.GetSkin(info)` off the update thread. The catalogue never writes.

- [ ] **Step 1: Write the failing tests.**
  - `TabsSortComponents`: `TabOf(typeof(ArgonHealthDisplay))` is `Health`, `TabOf(typeof(LegacyScoreCounter))` is `Score`, and
    `TabOf(typeof(BPMCounter))` is `Other`.
  - `HealthListsGenericThenCodeThenLegacy`: import a legacy skin with `scorebar-bg.png`. `EntriesFor(Health, …)` starts with generic
    entries, contains a `CodeEntry` for the Argon skin's `ArgonHealthDisplay`, and ends with `LegacyEntry` items whose first is
    classic, then the imported skin.
  - `ProgressHasNoLegacyEntries`: `EntriesFor(Progress, …)` has no `LegacyEntry`.
- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Implement the catalogue.**
- [ ] **Step 4: Run them again.** Expected: PASS.
- [ ] **Step 5: Commit.** Message: `feat(skin-workshop): interface element catalogue by tab`.

### Task 5: The library UI

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopComponentLibrary.cs` (tabs, search by name, three tile kinds, marking)
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopGameplayEditor.cs`:
  - `bool Place(ISerialisableDrawable component)`;
  - `Place(Type)` calls it;
  - the library's `Picked` becomes `Action<WorkshopInterfaceEntry>`;
  - a picked entry is turned into a component and placed.
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopGameplay.cs`

**Interfaces:**
- Consumes: Tasks 2–4.
- Produces:
  - `WorkshopComponentLibrary.SelectedTab` (`Bindable<WorkshopInterfaceTab>`).
  - `IEnumerable<EntryTile> Tiles`.
  - `EntryTile.Entry` and `EntryTile.Marked` (bool, pink border).
  - `event Action<WorkshopInterfaceEntry>? Picked`.

**Decisions:**
- **Placing an entry:**
  - `GenericEntry`: `Activator.CreateInstance`.
  - `CodeEntry`: `Info.CreateInstance()`, then reset position, rotation and scale, with anchor and origin at `Centre`.
  - `LegacyEntry`:
    1. Read the skin's files through `SkinComponentReader(info, savedRetouches, skins, storage).Read(imageSet)`, as
       `WorkshopLibrary.Read` does.
    2. Normalise them with the skin's glyph prefix.
    3. `pieceStore.Create(...)`.
    4. `RitsuSkinPiece.For(piece)`.
- **Tile pictures:**
  - Generic and code tiles use the existing `ComponentPreview`.
  - Legacy tiles draw `LegacyOf(tab).Component` inside `SkinProvidingContainer(new RitsuPieceSkin(name, inMemoryStore(files), resources))`.
  - Tiles are read when they scroll into view (`DelayedLoadWrapper`), as `WorkshopSkinTile` does.
- **Marking:** the selected element (`editor.SelectedComponents`, a single one) has a key:
  - a piece gives `piece:{SourceSkinID}:{ImageSet}` from the store;
  - anything else gives `type:{FullName}:{settings JSON of CreateSerialisedInfo().Settings}`.

  Tile keys follow the same rule:
  - a generic tile uses a fresh instance's settings;
  - a code tile uses its `Info.Settings`;
  - a legacy tile uses its skin ID and image set.

  The library re-marks when the selection or the tab changes.
- **The remembered tab:** the last tab stays selected while the workshop is open (the default is Health).

- [ ] **Step 1: Write the failing tests** in `TestSceneWorkshopGameplay`:
  - `LibraryHasOneTabPerKind`: the tab titles equal Health, Score, Combo, Accuracy, Rank, Keys, Progress, Other.
  - `PickingASkinsHealthBarPlacesAPiece`: import a legacy skin with `scorebar-bg.png`, open the library on Health, pick its tile.
    The HUD zone has a `RitsuSkinPiece` whose `DisplayName` contains the skin's name, a folder exists under
    `ritsu/interfaces/pieces`, and the skin's realm file hashes are unchanged.
  - `PickingAGenericTileWorksAsBefore`: pick `ArgonHealthDisplay (active skin)` and an `ArgonHealthDisplay` is added at the centre.
  - `SelectedElementsTileIsMarked`: select the placed piece, open the library, and only that skin's Health tile is `Marked`.
  - `LockedLayerRefusesPieces`: lock the current layer, pick a legacy tile, and nothing is added.
- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run them again.** Expected: PASS. Also run the workshop suite (`suite-claude.sh`) and the HUD filter: no new failures.
- [ ] **Step 5: Commit.** Message: `feat(skin-workshop): interface library tabs with every skin's version`.

### Final

- Sol's whole-branch review, one fix pass, then Nathan's in-game review. Docs wait for that review.
