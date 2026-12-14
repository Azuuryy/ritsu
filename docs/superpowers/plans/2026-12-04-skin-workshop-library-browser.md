# Skin Workshop Library Browser Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the personal component library with a browser in the centre of the Skin Workshop that offers each gameplay element as drawn by every installed skin, placed with one click; Tab switches the centre with the gameplay preview; the HUD category leaves the workshop.

**Architecture:** The existing `SkinComponentReader` (reads an element from a skin) and `LibraryPlacement` (copies it into retouches) are kept; placement is fed files read from a source skin instead of a library component. A pure matcher decides from file names which skins have their own version of an element; a catalogue lists them from the realm; a lazily loaded grid (one `DelayedLoadWrapper` per tile, reads off the update thread, kept in memory) shows them. The personal library store, its panel and its import flow are deleted.

**Tech Stack:** C# / osu!framework (Ritsu fork of Torii), NUnit visual and non-visual tests.

**Spec:** [docs/superpowers/specs/2026-12-04-skin-workshop-library-browser-design.md](../specs/2026-12-04-skin-workshop-library-browser-design.md). Supersedes Task 8 of [2026-12-04-skin-workshop-library.md](2026-12-04-skin-workshop-library.md); its Tasks 1–7 are shipped on the branch and this plan reworks parts of them.

## Global Constraints

- Never write to skin files, a linked osu!lazer folder or the realm; reading is fine. No automatic migration or deletion (an existing `ritsu/library/` folder is left in place).
- Installed skins only; no copying, naming, renaming or deleting of components; no thumbnail cache on disk.
- Image elements list Legacy skins only; sound sets list skins of any style. Ruling (plan): every listed skin must have its own version of the element, sound sets included, and the built-in Argon, Argon Pro and Triangles skins are not listed (their sounds are not files the reader can read); the classic skin stands for the built-in defaults.
- A tile shows the element as the source skin draws it with its **saved** retouches; the edited skin's tile shows its saved state, not the draft.
- Tab switches the centre between library (default) and gameplay preview, from anywhere in the workshop, the search field included.
- UI: Ritsu UI skill ("Approved: Skin Workshop", "Approved: list panels"): `RitsuCollectionStyle` colours, Pink1 only accent, 36 px sheared headers, icon-and-text actions, right-click menus, footer modules through `ScreenFooterButton`.
- Code in `client/`, CRLF files (edit with Python normalising `\r\n`), commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Test command base, from `client/`: `dotnet test osu.Game.Tests --artifacts-path C:/Users/natha/AppData/Local/Temp/claude/s/386177908401/scratchpad/build-main --filter "<filter>"`. Workshop suite filter: `(FullyQualifiedName~SkinWorkshop|FullyQualifiedName~Workshop|FullyQualifiedName~Library|FullyQualifiedName~SkinRetouch|FullyQualifiedName~SkinComponentReader|FullyQualifiedName~SkinElement)&FullyQualifiedName!~LiveBeatmapSwitchReplacesPlayback` (that test is known flaky).

## Review Focus

1. Tab reaching the preview's player as the in-game `ToggleInGameLeaderboard` binding (Tab) instead of switching the view → pinned by `TabSwitchesTheCentreView` (Task 5), which presses the real key.
2. Closing the workshop or switching tab while tiles are still reading → pinned by `ClosingWhileTilesLoadDoesNotThrow` (Task 4).
3. A listed skin whose element file is missing or unreadable (the realm lists it, the store has nothing) → tile shows an empty picture, no exception; pinned by `UnreadableSkinShowsAnEmptyTile` (Task 4).
4. Placing a font from a skin whose prefix differs from the target's → glyphs land under the target's prefix; pinned by `FontFromAnotherPrefixLandsUnderTheTargetPrefix` (Task 2).
5. The edited skin picked as its own source → its saved element is placed on the draft, nothing breaks; pinned by `EditedSkinCanBeItsOwnSource` (Task 4).

---

### Task 1: The HUD category leaves the workshop

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopCategory.cs` (remove `Hud`), `WorkshopCategoryList.cs`, `WorkshopSettingsPanel.cs` (HasContent, Clear, CreateRows cases), `WorkshopFileTarget.cs` (Hud images), `WorkshopSimulation.cs` (hud view and `Shows(Hud)`), `WorkshopLibraryPanel.cs` (its `Hud` entry in `TypesFor`, only so it compiles until Task 2 deletes it)
- Delete: `client/osu.Game/Screens/SkinWorkshop/WorkshopHudView.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneSkinWorkshop.cs`, `TestSceneWorkshopPreview.cs`

**Interfaces:**
- Produces: `WorkshopCategory` without `Hud`. Game-side HUD retouch support (`RitsuSkinSetting.HealthBarColour`, `ScoreFontColour`, `ComboFontColour`, resolver, `LegacyHealthDisplay`, `LegacySpriteText.RetouchColour`) and its tests in `TestSceneSkinRetouchLookups` stay untouched.

- [ ] **Step 1: Replace the HUD tests.** In `TestSceneSkinWorkshop`, replace `LegacyShowsTheHudCategory` with:

```csharp
[Test]
public void WorkshopHasNoHudCategory()
{
    // load a legacy skin as the existing tests do
    AddAssert("no HUD category", () => Enum.GetNames<WorkshopCategory>(), () => Does.Not.Contain("Hud"));
    AddAssert("category list has no HUD row", () => screen.CategoryList.ChildrenOfType<OsuSpriteText>().Select(t => t.Text.ToString()), () => Does.Not.Contain("HUD"));
}
```

Delete `HudViewShowsTheHealthBarAndFonts` and `HudColourRetouchReachesTheView` from `TestSceneWorkshopPreview`.

- [ ] **Step 2: Run it.** Filter `FullyQualifiedName~TestSceneSkinWorkshop.WorkshopHasNoHudCategory`. Expected: FAIL (`Hud` still in the enum).
- [ ] **Step 3: Remove `WorkshopCategory.Hud` and everything that references it** in the files listed; delete `WorkshopHudView.cs`.
- [ ] **Step 4: Run the workshop suite.** Expected: PASS, no HUD test left except the game-side ones in `TestSceneSkinRetouchLookups`.
- [ ] **Step 5: Commit** `refactor(skin-workshop): the HUD category leaves the workshop`.

---

### Task 2: Placement from a source skin; the personal library is removed

**Files:**
- Modify: `client/osu.Game/Skinning/Retouches/SkinRetouchStore.cs`, `client/osu.Game/Skinning/Library/LibraryPlacement.cs`, `client/osu.Game/Skinning/Library/LibraryComponentLayers.cs` (gains `TitleOf`), `client/osu.Game/Skinning/Library/SkinComponentReader.cs` (doc comment no longer names the store), `client/osu.Game/OsuGameBase.cs` (drop the `ComponentLibraryStore` cache), `client/osu.Game/Utils/RitsuNativeFileDialog.cs` (drop `ChooseFiles` and `AllowMany` if nothing else uses them), `client/osu.Game/Screens/SkinWorkshop/SkinWorkshopScreen.cs` (drop `LibraryPanel`, its footer module, F1 and the drop routing to it)
- Delete: `client/osu.Game/Skinning/Library/ComponentLibraryStore.cs`, `LibraryComponent.cs`, `LibraryFileMatcher.cs`, `client/osu.Game/Screens/SkinWorkshop/WorkshopLibraryPanel.cs`, `WorkshopComponentThumbnail.cs`, `client/osu.Game.Tests/NonVisual/ComponentLibraryStoreTest.cs`, `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopLibrary.cs`
- Test: `client/osu.Game.Tests/NonVisual/LibraryPlacementTest.cs`, `client/osu.Game.Tests/NonVisual/SkinRetouchStoreTest.cs`

**Interfaces:**
- Consumes: `SkinComponentReader.Read(LibraryComponentType) → (IReadOnlyDictionary<string, byte[]> Files, IReadOnlyDictionary<string, string> Config)`, file keys `<layer>[@2x].<ext>`.
- Produces:
  - `public string SkinRetouchStore.ImportContent(Guid skinId, byte[] content, string extension, string kind, string name)`: same naming, validation and return value as `ImportFile`, writing bytes instead of copying a path; `ImportFile` delegates to it.
  - `public static void LibraryPlacement.Place(LibraryComponentType type, IReadOnlyDictionary<string, byte[]> files, IReadOnlyDictionary<string, string> config, SkinRetouchStore retouchStore, Guid targetSkin, ISkin targetSkinSource, SkinRetouches draft)`: same rules as today (`@2x` preferred, old frames cleared, glyphs mapped to the target prefix, missing layers untouched, config copied).
  - `public static string LibraryComponentLayers.TitleOf(LibraryComponentType type)`: the titles now in `LibraryFileMatcher.TitleOf`, with `HitCircleNumbers → "Numbers"`, `HitJudgements → "Judgements"`, `FollowPoint → "Follow points"` (the spec's tab names).

- [ ] **Step 1: Rewrite `LibraryPlacementTest` against the new signature.** Keep all nine existing tests with the same assertions; `add(...)` becomes a helper building the `files` dictionary (`"<name>"` → `UTF8(name)`) and `place(type, files, config, draft)`. Add:

```csharp
[Test]
public void FontFromAnotherPrefixLandsUnderTheTargetPrefix()
{
    targetSkin.Configuration.ConfigDictionary["ScorePrefix"] = "nums";
    var draft = new SkinRetouches();
    // keys as SkinComponentReader produces them: glyph layers, whatever the source prefix was
    place(LibraryComponentType.ScoreFont, files("0.png", "1@2x.png"), draft);
    Assert.That(draft.Images.Keys, Is.EquivalentTo(new[] { "nums-0", "nums-1" }));
}
```

Add to `SkinRetouchStoreTest`:

```csharp
[Test]
public void ImportContentWritesTheBytes()
{
    string path = store.ImportContent(skin, new byte[] { 1, 2, 3 }, ".png", "images", "hitcircle@2x");
    Assert.That(path, Does.StartWith("images/hitcircle-").And.EndWith("@2x.png"));
    Assert.That(read(path), Is.EqualTo(new byte[] { 1, 2, 3 }));
}
```

- [ ] **Step 2: Run them.** Filter `FullyQualifiedName~LibraryPlacementTest|FullyQualifiedName~SkinRetouchStoreTest`. Expected: build FAIL (signature and method missing).
- [ ] **Step 3: Implement `ImportContent`, the new `Place`, `TitleOf`;** then delete the files listed and remove their references from `OsuGameBase`, `RitsuNativeFileDialog` and `SkinWorkshopScreen`. The workshop has no library UI until Task 4.
- [ ] **Step 4: Run the workshop suite.** Expected: PASS.
- [ ] **Step 5: Commit** `refactor(skin-workshop): place elements read from a skin; remove the personal library`.

---

### Task 3: Which skins have their own version of an element

**Files:**
- Create: `client/osu.Game/Skinning/Library/SkinElementMatcher.cs`, `client/osu.Game/Screens/SkinWorkshop/WorkshopSkinCatalogue.cs`
- Test: `client/osu.Game.Tests/NonVisual/SkinElementMatcherTest.cs`, `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopSkinCatalogue.cs`

**Interfaces:**
- Consumes: `LibraryComponentLayers.For(type)`, `SkinRetouchResolver.AnimationPrefix(layer)`, `WorkshopSkinStyles.StyleOf(SkinInfo)`, `SkinRetouchStore.Load(Guid)`.
- Produces:
  - `public static bool SkinElementMatcher.HasOwn(LibraryComponentType type, IEnumerable<string> fileNames, string? glyphPrefix, SkinRetouches saved)`: true when a file name (case-insensitive, extension and `@2x` ignored, folders kept as written with `/`) is one of the type's layers, a frame of an animated layer (`<framePrefix><digits>`), or for glyph types `<glyphPrefix>-<glyph>`; or when `saved.Images` (or `saved.Samples` for `SoundSet`) holds such a key. `glyphPrefix` null means the default prefix (`default` for numbers, `score` for score/combo fonts).
  - `public record WorkshopSkinEntry(Live<SkinInfo> Skin, string Name, bool IsDefault)`.
  - `public static IReadOnlyList<WorkshopSkinEntry> WorkshopSkinCatalogue.For(LibraryComponentType type, SkinManager skins, IStorageResourceProvider resources)`: every usable skin except `RANDOM_SKIN` that `HasOwn` (reading only file names from the realm, `skin.ini` for glyph prefixes, and saved retouches), restricted to `WorkshopSkinStyle.Legacy` skins unless `type == SoundSet`; for image types the built-in classic skin (`SkinInfo.CLASSIC_SKIN`) is first with `IsDefault = true`; for `SoundSet` it is first too; built-in Argon, Argon Pro and Triangles are never listed. Order after it: by name, ignoring case.

- [ ] **Step 1: Write `SkinElementMatcherTest`:**

```csharp
[TestCase(LibraryComponentType.HitCircle, "hitcircle@2x.png", true)]
[TestCase(LibraryComponentType.HitCircle, "HitCircleOverlay.PNG", true)]
[TestCase(LibraryComponentType.HitCircle, "approachcircle.png", false)]
[TestCase(LibraryComponentType.SliderBall, "sliderb12.png", true)]
[TestCase(LibraryComponentType.HitJudgements, "hit300-3@2x.png", true)]
[TestCase(LibraryComponentType.SoundSet, "soft-hitclap.wav", true)]
[TestCase(LibraryComponentType.SoundSet, "hitcircle.png", false)]
public void MatchesOwnFiles(LibraryComponentType type, string file, bool expected) =>
    Assert.That(SkinElementMatcher.HasOwn(type, new[] { file }, null, new SkinRetouches()), Is.EqualTo(expected));

[Test]
public void NumbersFollowTheSkinPrefix()
{
    Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.HitCircleNumbers, new[] { "fonts/circle-4.png" }, "fonts/circle", new SkinRetouches()), Is.True);
    Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.HitCircleNumbers, new[] { "default-4.png" }, "fonts/circle", new SkinRetouches()), Is.False);
}

[Test]
public void SavedRetouchCounts() =>
    Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.Cursor, Array.Empty<string>(), null,
        new SkinRetouches { Images = { ["cursor"] = "images/cursor-1.png" } }), Is.True);
```

- [ ] **Step 2: Write `TestSceneWorkshopSkinCatalogue`** (an `OsuTestScene` resolving `SkinManager`), importing `Archives/ogg-skin.osk` as the existing workshop tests do:

```csharp
[Test]
public void CatalogueListsSkinsWithTheirOwnElement()
{
    // ogg-skin.osk has its own samples and no hit circle (verify with its file list when writing the test, and adjust the types used)
    AddAssert("classic first for images", () => WorkshopSkinCatalogue.For(LibraryComponentType.HitCircle, skins, resources).First().IsDefault);
    AddAssert("ogg skin not listed for hit circles", () => WorkshopSkinCatalogue.For(LibraryComponentType.HitCircle, skins, resources).Select(e => e.Skin.ID), () => Does.Not.Contain(oggSkin.ID));
    AddAssert("ogg skin listed for sounds", () => WorkshopSkinCatalogue.For(LibraryComponentType.SoundSet, skins, resources).Select(e => e.Skin.ID), () => Does.Contain(oggSkin.ID));
    AddAssert("no built-in Argon", () => WorkshopSkinCatalogue.For(LibraryComponentType.SoundSet, skins, resources).Select(e => e.Skin.ID), () => Does.Not.Contain(SkinInfo.ARGON_SKIN));
}
```

- [ ] **Step 3: Run both.** Filter `FullyQualifiedName~SkinElementMatcher|FullyQualifiedName~TestSceneWorkshopSkinCatalogue`. Expected: build FAIL.
- [ ] **Step 4: Implement `SkinElementMatcher` and `WorkshopSkinCatalogue`.**
- [ ] **Step 5: Run both.** Expected: PASS.
- [ ] **Step 6: Commit** `feat(skin-workshop): find the skins that have their own element`.

---

### Task 4: The library view in the centre

**Files:**
- Create: `client/osu.Game/Screens/SkinWorkshop/WorkshopLibrary.cs` (element tabs, search field, grid), `client/osu.Game/Screens/SkinWorkshop/WorkshopSkinTile.cs`
- Modify: `client/osu.Game/Screens/SkinWorkshop/SkinWorkshopScreen.cs` (the centre cell holds `PreviewArea` and `Library`; library shown, preview hidden but kept loaded, `AlwaysPresent`)
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopLibrary.cs` (new file, same name as the deleted one)

**Interfaces:**
- Consumes: `WorkshopSkinCatalogue.For`, `WorkshopSkinEntry`, `SkinComponentReader`, `LibraryPlacement.Place` (Task 2 signature), `LibraryComponentLayers.TitleOf`, `SkinRetouchStore.Load`.
- Produces:
  - `public partial class WorkshopLibrary : CompositeDrawable` with `Bindable<WorkshopCategory> Category`, `Bindable<WorkshopSkinStyle> Style`, `Bindable<LibraryComponentType?> SelectedType`, `Bindable<string> Search`, `IEnumerable<WorkshopSkinTile> Tiles` (visible ones, in order), `static IReadOnlyList<LibraryComponentType> TypesFor(WorkshopCategory)` (Circles: HitCircle, ApproachCircle, HitCircleNumbers; Sliders: SliderBall; Spinners: Spinner; Cursor: Cursor; Elements: HitJudgements, FollowPoint; Sounds: SoundSet), `void Place(WorkshopSkinEntry entry)`.
  - `public partial class WorkshopSkinTile : OsuClickableContainer, IHasContextMenu` with `WorkshopSkinEntry Entry`, `bool IsEditedSkin`, `bool Loaded` (true once its files were read), context menu **Place** (and **Play** in Task 6).
  - `SkinWorkshopScreen.Library` (the `WorkshopLibrary`).
- Behaviour pinned by the spec: tab row = `TypesFor(category)` titled with `TitleOf`, shown even for one tab; last tab per category remembered for the screen's life; non-Legacy edited skin and an image category → the grid is replaced by "This skin draws these elements itself: only sound sets can be placed on it."; a tile reads `new SkinComponentReader(source, skins.RetouchStore.Load(source.ID), skins, storage).Read(type)` inside a `DelayedLoadWrapper` (reads happen in the tile content's background load, not on the update thread), keeps results in a cache owned by `WorkshopLibrary` keyed by `(skin ID, type)`, fades in; textures are made from the bytes (`TextureUpload`) and disposed with the library; the edited skin's tile has a Pink1 border; search filters by name, case-insensitive; click places via `Place(entry)` on a clone of the draft (`screen.Draft.Value = copy`), using the already read files when cached.

- [ ] **Step 1: Write the tests** (a `ScreenTestScene`, importing `Archives/ogg-skin.osk` and a legacy skin that has its own hit circle — create one in a temporary `.osk` from `TestResources` if none exists, as `TestSceneWorkshopImports` does):

```csharp
[Test] public void LibraryIsTheDefaultCentreView()            // Library.IsPresent && Library.Alpha == 1, PreviewArea hidden
[Test] public void TabsFollowTheCategory()                    // Circles → titles "Hit circle", "Approach circle", "Numbers"; Cursor → "Cursor"
[Test] public void LastTabIsRememberedPerCategory()           // Circles: pick Numbers; Cursor; back to Circles → SelectedType == HitCircleNumbers
[Test] public void ClickPlacesTheSourceSkinsElement()         // edited classic, click the other skin's tile → Draft.Images has "hitcircle", the file exists in the edited skin's retouch storage, the source skin's realm file hashes unchanged
[Test] public void EditedSkinIsMarkedAndCanBeItsOwnSource()   // tile.IsEditedSkin for the edited skin; clicking it does not throw and leaves Draft valid
[Test] public void SearchFiltersByName()                      // Search = "CLASSIC" → only the classic tile
[Test] public void ArgonShowsTheExplanationForImages()        // ARGON_SKIN edited, Circles → explanation shown, no tiles; Sounds → tiles
[Test] public void UnreadableSkinShowsAnEmptyTile()           // delete the source skin's hitcircle file from the files store after import → tile Loaded, no exception, picture empty
[Test] public void ClosingWhileTilesLoadDoesNotThrow()        // open Circles, switch tab and exit the screen in the same frame → no exception logged, screen exits
```

Write each with the assertions in its comment, using `AddUntilStep` for loads.

- [ ] **Step 2: Run them.** Filter `FullyQualifiedName~TestSceneWorkshopLibrary`. Expected: build FAIL.
- [ ] **Step 3: Implement `WorkshopLibrary`, `WorkshopSkinTile`, and the centre cell.** Header row: sheared tabs like the category header style, search field at the right (`SearchTextBox`, Ritsu colours). Tiles 96 × 96 picture plus an 18 px name, `FillFlowContainer` in an `OsuScrollContainer`.
- [ ] **Step 4: Run them, then the workshop suite.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): library of every installed skin in the centre`.

---

### Task 5: Tab switches the centre view

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/SkinWorkshopScreen.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopLibrary.cs`

**Interfaces:**
- Produces: `public readonly BindableBool SkinWorkshopScreen.ShowingGameplay` (false by default); a footer module `ScreenFooterButton` "Gameplay", icon `FontAwesome.Solid.Play`, accent `colours.Lime1`, tooltip "Show the gameplay preview (Tab)", lit (`OverlayState` Visible) while `ShowingGameplay` is true; Tab toggles it.

- [ ] **Step 1: Write the tests:**

```csharp
[Test]
public void TabSwitchesTheCentreView()
{
    loadWorkshop(SkinInfo.CLASSIC_SKIN);
    AddStep("press Tab", () => InputManager.Key(Key.Tab));
    AddUntilStep("gameplay shown", () => screen.PreviewArea.Alpha == 1 && screen.Library.Alpha == 0);
    AddStep("press Tab", () => InputManager.Key(Key.Tab));
    AddUntilStep("library shown", () => screen.Library.Alpha == 1 && screen.PreviewArea.Alpha == 0);
}

[Test]
public void TabWorksFromTheSearchField()
{
    loadWorkshop(SkinInfo.CLASSIC_SKIN);
    AddStep("focus search", () => { InputManager.MoveMouseTo(screen.Library.ChildrenOfType<SearchTextBox>().Single()); InputManager.Click(MouseButton.Left); });
    AddStep("press Tab", () => InputManager.Key(Key.Tab));
    AddUntilStep("gameplay shown", () => screen.ShowingGameplay.Value);
}
```

- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Implement** the bindable, the module, and the Tab handling (`OnKeyDown`, no modifiers, not repeat; if the focused search box swallows Tab, release its focus and toggle). The gameplay preview stays loaded while hidden so switching is instant.
- [ ] **Step 4: Run them, then the workshop suite.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(skin-workshop): Tab switches between the library and the gameplay preview`.

---

### Task 6: Sound set tiles

**Files:**
- Modify: `client/osu.Game/Screens/SkinWorkshop/WorkshopSkinTile.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneWorkshopLibrary.cs`

**Interfaces:**
- Produces: `WorkshopSkinTile.PlayPreview()`: plays the tile's read `normal-hitnormal` (any read extension) through an in-memory sample store; does nothing when the set has no such file. Hovering a sound set tile calls it; its context menu gains **Play**.

- [ ] **Step 1: Write the test** `SoundTileOffersPlay`: Sounds category, the ogg skin's tile → context menu items are `Place`, `Play`; `PlayPreview()` does not throw on a tile without `normal-hitnormal`.
- [ ] **Step 2: Run it.** Expected: FAIL (no Play item).
- [ ] **Step 3: Implement** with `AudioManager.GetSampleStore` over a byte store built from the tile's read files; the store is disposed with the tile.
- [ ] **Step 4: Run it, then the workshop suite.** Expected: PASS. Sound output itself is checked by Nathan in game.
- [ ] **Step 5: Commit** `feat(skin-workshop): hear a sound set before placing it`.

---

### Task 7: Documentation and final review

**Files:**
- Modify: the workshop section of `GUIDE.md`, `CHANGELOG.md` (through the changelog-versioning skill), `ROADMAP.md`, `VALIDATION.md` (new entries as "automated tests" only; in-game checks listed as pending Nathan), `docs/superpowers/specs/2026-12-04-skin-workshop-library-design.md` (status line: library part superseded by the browser design)
- The Ritsu UI skill is updated only after Nathan validates the UI in game.

- [ ] **Step 1: Update the documents.** Describe only what the tests verified; list as pending: tiles from a linked lazer folder with many skins, sound preview output, Tab in game, F3 Compare in game.
- [ ] **Step 2: Run the workshop suite.** Expected: PASS.
- [ ] **Step 3: Commit** `docs(skin-workshop): library browser`.
- [ ] **Step 4: Final review:** self-review of the whole branch range against both specs (no subagent, Nathan's rule); write `Final review: self-review (no subagent tool)` to the ledger.
