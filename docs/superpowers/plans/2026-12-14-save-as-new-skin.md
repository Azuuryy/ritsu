# Save As New Skin Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** From the Skin Workshop, save the current draft as a new skin that works outside Ritsu.

**Architecture:** A pure "baker" turns (source skin files, draft retouches) into (new skin files, retouches only Ritsu can draw). `SkinManager` imports those files as a new skin and saves the remaining retouches under its ID. The workshop adds a footer button and a small dialog.

**Tech Stack:** C#, `client/osu.Game`, NUnit.

**Spec:** `docs/superpowers/specs/2026-12-14-save-as-new-skin-design.md`

## Global Constraints

- Never change the source skin's files, database entry or saved retouches.
- The copy's `skin.ini` is edited as text; never re-encode it with `LegacySkinEncoder`.
- New C# files: CRLF, `// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.`. Never `sed -i` a C# file.
- UI follows `skills/ritsu-ui/` (read it before Task 3).
- No user docs (CHANGELOG, GUIDE, ROADMAP, VALIDATION, ui-guide) before Nathan's in-game review.
- Work on branch `feat/save-as-new-skin`; commit only the task's files.
- Tests run from `client/`: `dotnet test osu.Game.Tests/osu.Game.Tests.csproj --filter "FullyQualifiedName~<name>"`, narrow filters only.

## Review Focus

- Source has no `skin.ini`: the new one must say `Version: latest`, or the skin is drawn as version 1.0. (Task 1)
- Name containing `//`, a newline or surrounding spaces: it must survive as written in `skin.ini`, otherwise the importer rewrites the whole file and loses settings. (Task 2)
- Name equal to an existing skin's: a new numbered skin, never a reused or deleted one. (Task 2)
- A retouch file missing from disk: the source element stays; no failure. (Task 1)
- Files with different casing (`Skin.ini`, `HitCircle@2X.PNG`): replaced, not duplicated. (Task 1)

---

### Task 1: Bake a draft into skin files

**Files:**
- Create: `osu.Game/Skinning/Creation/SkinIniText.cs`
- Create: `osu.Game/Skinning/Creation/RitsuSkinBaker.cs`
- Test: `osu.Game.Tests/NonVisual/RitsuSkinBakerTest.cs`

**Interfaces — produces:**

```csharp
namespace osu.Game.Skinning.Creation;

public class SkinIniText
{
    public SkinIniText(string? content);          // null = no skin.ini: starts as "[General]\r\nVersion: latest"
    public string? Get(string key);               // last value of the key outside [Colours]
    public void Set(string section, string key, string value); // section: "General", "Fonts" or "Colours"
    public void Remove(string section, string key);
    public override string ToString();
}

public record RitsuBakeResult(
    Dictionary<string, byte[]> Files,             // complete file set of the new skin, keys compared OrdinalIgnoreCase
    SkinRetouches Remaining,
    IReadOnlyList<string> RitsuOnly);             // labels shown to the player

public static class RitsuSkinBaker
{
    // portable: true for Legacy sources. False keeps every retouch and only writes the name and author.
    public static RitsuBakeResult Bake(IReadOnlyDictionary<string, byte[]> source, SkinRetouches draft,
                                       Func<string, byte[]?> readRetouchFile, string name, string author, bool portable);

    public static IReadOnlyList<string> RitsuOnly(SkinRetouches draft, bool portable); // same list, without baking
}
```

**Rules:**

- `SkinIniText.Set` replaces every existing `key:` line in the section (for non-colour keys: in any section but `[Colours]`), otherwise appends to the first section of that name, creating it if absent. Untouched lines are kept verbatim. Keys match ordinally on the trimmed text before the first `:`.
- `Bake` always drops `skininfo.json`, writes `Name` and `Author` under `[General]`, and keeps the source's `skin.ini` file name.
- `Config` entries: written by key (`HitCircle*`, `Score*`, `Combo*Prefix/Overlap` under `[Fonts]`, the rest under `[General]`).
- Colours: `ComboColours` → `Combo1..n` and `Combo(n+1)..8` removed; `SliderTrack` → `SliderTrackOverride`; `SliderBorder`, `SliderBall`, `SpinnerBackground` under the same names. Value is `R,G,B` of `.Rest`. The retouch is cleared only if it is `RitsuColourKind.Fixed` and its element is not in `ExactColours` (combo: all of them); otherwise it stays.
- Images: key `k` removes the source's `k` and `k@2x` (`.png`, `.jpg`), then writes `k[@2x].<ext>`; `@2x` when the retouch file's name ends with it. Animations follow `SkinRetouchResolver.AnimationPrefix`: a draft with frame `<prefix>0`, or a single image for the animated element, first removes the element and all its numbered frames.
- Samples: key `k` removes the source's `k.wav|.ogg|.mp3`, then writes `k.<ext>`.
- Hidden (`false`), applied after images, as a 1×1 transparent PNG: `approachcircle`, `lighting`, `followpoint` (frames removed), `cursortrail`, and `<HitCirclePrefix>-0` … `-9` (effective prefix after `Config`, default `default`, `\` → `/`).
- A missing retouch file (`readRetouchFile` returns null) leaves the source's files.
- Baked values are cleared from `Remaining`; `true` toggles, `ShowKiaiFlash` and every other field stay.
- `RitsuOnly` labels, each once: `Gradients and exact colours`, `Object sizes and slider widths`, `Cursor size, tint and trail shape`, `Approach circle colour`, `Health, score and combo colours`, `Judgement colours`, `Kiai flash`. For `portable: false` it is empty (the dialog has its own sentence).

- [ ] **Step 1: Write the failing tests** in `RitsuSkinBakerTest`, with a `bake(files, draft, retouchFiles)` helper over `Bake(..., "New", "Me", true)`:

| Test | Arrange | Assert |
|---|---|---|
| `NameAndAuthorEditedOthersKept` | ini `[General]\r\nName: Old\r\nAuthor: A\r\nCursorExpand: 0\r\n[Mania]\r\nKeys: 4` | contains `Name: New`, `Author: Me`, `CursorExpand: 0`, `Keys: 4`; no `Old` |
| `MissingIniIsLatestVersion` | no files | `skin.ini` contains `Version: latest` |
| `IniFileNameCaseKept` | `Skin.ini` | exactly one key equals `skin.ini` ignoring case |
| `FixedColoursBakedAndCleared` | ini with `Combo1..3`; draft combos `#FF0000`, `#00FF00`, `SliderBorder = "#0000FF"` | `Combo1: 255,0,0`, `Combo2: 0,255,0`, no `Combo3`, `SliderBorder: 0,0,255`; `Remaining.ComboColours` and `.SliderBorder` null |
| `GradientColourWritesRestAndStays` | `SliderBall` = gradient red→blue | ini `SliderBall: 255,0,0`; `Remaining.SliderBall` not null; `RitsuOnly` contains `Gradients and exact colours` |
| `ImageReplacesEveryVariant` | `HitCircle@2X.PNG`, `hitcircle.png`; draft `hitcircle` → `images/hitcircle-ab.png` | only `hitcircle.png`, with the retouch bytes; `Remaining.Images` empty |
| `AnimatedImageRemovesFrames` | `sliderb0.png`, `sliderb1.png`, `sliderb-nd.png`; draft `sliderb` | `sliderb.png` and `sliderb-nd.png` only |
| `SampleReplacesOtherFormats` | `normal-hitclap.ogg`; draft `normal-hitclap` → `.wav` | only `normal-hitclap.wav` |
| `HiddenNumbersUsePrefix` | ini `HitCirclePrefix: fonts\num`; `ShowHitCircleNumbers = false` | `fonts/num-0.png` … `fonts/num-9.png` present; `Remaining.ShowHitCircleNumbers` null |
| `MissingRetouchFileKeepsSource` | `cursor.png`; draft `cursor` → missing path | `cursor.png` bytes unchanged |
| `RitsuOnlyValuesStay` | `CircleScale = 2`, `ShowKiaiFlash = false` | both still set; labels `Object sizes and slider widths`, `Kiai flash` |
| `NotPortableKeepsEverything` | `portable: false`, images + combos | `Remaining` serialises equal to the draft; only `skin.ini` added |

- [ ] **Step 2:** Run with filter `RitsuSkinBaker`. Expected: build failure, types missing.
- [ ] **Step 3:** Implement both classes.
- [ ] **Step 4:** Run again. Expected: all pass.
- [ ] **Step 5:** Commit `feat(skins): bake a workshop draft into skin files`.

---

### Task 2: Create the skin

**Files:**
- Create: `osu.Game/Skinning/Creation/SkinFilesArchiveReader.cs` (an `ArchiveReader` over a `Dictionary<string, byte[]>`)
- Modify: `osu.Game/Skinning/SkinManager.cs` (beside `EnsureMutableSkin`)
- Test: `osu.Game.Tests/Visual/SkinWorkshop/TestSceneSaveAsNewSkin.cs`

**Interfaces — consumes:** `RitsuSkinBaker.Bake` (Task 1). **Produces:**

```csharp
public Live<SkinInfo> SaveAsNew(Live<SkinInfo> source, SkinRetouches draft, string name, string author); // throws on failure
public string SuggestNewName(Live<SkinInfo> source); // NamingUtils.GetNextBestName(non-deleted names, $"{name} (modified)")
```

**Rules:**

- Sanitise name and author: line breaks → space, `//` → `/`, trim; empty name → `SuggestNewName`; empty author → source's. Make the name unique with `NamingUtils.GetNextBestName`.
- `portable` = `WorkshopSkinStyles.StyleOf(source) == Legacy` (move nothing; reference it).
- Source files are read through `userFiles`; retouch files through `RetouchStore.GetSkinStorage(source.ID)`, only when they exist.
- `InstantiationInfo`: the source's, except Classic (`SkinInfo.CLASSIC_SKIN`) → `LegacySkin`, whose `skin.ini` starts from: `Version: 2.7`, `AllowSliderBallTint: 1`, `SliderBall: 2,170,255` and `DefaultLegacySkin.DEFAULT_COMBO_COLOURS` (draft values then override).
- Import with `skinImporter.ImportModel(info, reader, new ImportParameters { ImportImmediately = true, PreserveExisting = true })`, so an existing skin is never marked deleted.
- Not portable: copy the files named by `Remaining.Images`/`.Samples` to the same relative paths under the new ID before saving.
- Save `Remaining` with `RetouchStore.Save` only if not `IsEmpty`. If anything after the import fails, delete the new skin and rethrow.

- [ ] **Step 1: Write the failing tests** (import a small source skin in `SetUpSteps`: a `.osk` built with `System.IO.Compression.ZipArchive` holding `skin.ini` with `Name: Source`, `CursorExpand: 0` and `cursor.png`):

| Test | Assert |
|---|---|
| `NewSkinCarriesDraft` | new ID; name `Mine`, creator `Me`; its `skin.ini` has `CursorExpand: 0` and the combo colour; its retouches hold `CircleScale` only |
| `SourceUnchanged` | source `Hash`, file hashes and `RetouchStore.Load(source)` identical before and after |
| `SameNameIsNumbered` | saving `Source` gives `Source (1)`; the source is not `DeletePending` |
| `AwkwardNameKeepsSettings` | name `" a//b\nc "` → skin named `a/b c`, `CursorExpand: 0` still in `skin.ini` |
| `ClassicCopyKeepsItsColours` | instance is exactly `LegacySkin`; `SliderBall` config is (2,170,255) |
| `ArgonCopyKeepsRetouchesAndSounds` | instance is `ArgonSkin`; the retouch sample file exists under the new ID |
| `ExportedSkinReimportsWithChanges` | export with `skins.ExportSkin`, delete, import the `.osk`; combo colour and `cursor.png` bytes are the new ones |

- [ ] **Step 2:** Run with filter `TestSceneSaveAsNewSkin`. Expected: build failure.
- [ ] **Step 3:** Implement. If the export test cannot reach the exported file in the headless host, export through `LegacySkinExporter.ExportToStreamAsync` instead.
- [ ] **Step 4:** Run again. Expected: all pass.
- [ ] **Step 5:** Commit `feat(skins): save a workshop draft as a new skin`.

---

### Task 3: Workshop button and dialog

**Files:**
- Create: `osu.Game/Screens/SkinWorkshop/WorkshopSaveAsDialog.cs` (frame, header and buttons as `WorkshopDropDialog`; two `OsuTextBox`)
- Modify: `osu.Game/Screens/SkinWorkshop/SkinWorkshopScreen.cs`
- Test: `osu.Game.Tests/Visual/SkinWorkshop/TestSceneSkinWorkshop.cs`

**Interfaces — consumes:** `SaveAsNew`, `SuggestNewName`, `RitsuSkinBaker.RitsuOnly`.

**Produces:** `screen.SaveAsDialog` with `NameBox`, `AuthorBox`, `Notes` (`IReadOnlyList<string>`), `Confirm()`.

**Rules:**

- Footer button after Save: text `Save as new`, icon `FontAwesome.Solid.Clone`, tooltip `Save as a new skin (Ctrl+Shift+S)`. Enabled on skin categories, disabled on Gameplay and in full preview. Ctrl+S must no longer fire with Shift held.
- Dialog title `Save as new skin`; buttons `Create` and `Cancel`. Enter confirms, Escape closes it without leaving the workshop.
- Notes, in order:
  - `Only visible in Ritsu: <labels joined by ", ">.` when the list is not empty.
  - `Argon and Triangles are drawn by Ritsu: this copy cannot be used in other games.` for a non-Legacy source.
  - `Your data folder is linked: the new skin also appears in the other game using it.` when `Storage is OsuStorage s && !string.IsNullOrEmpty(s.CustomStoragePath) && s.Error != OsuStorageError.NotAccessible`.
- On success: add the skin to the selector's items, select it with `switchTo` (no unsaved prompt), notify `Skin "<name>" created.`. The current gameplay skin is unchanged. The interface draft is untouched.
- On failure: keep skin and draft, log with `Logger.Error(e, "Ritsu: could not create the skin.")`.

- [ ] **Step 1: Write the failing tests:**

| Test | Assert |
|---|---|
| `SaveAsNewSelectsTheCopy` | on Classic, set a tint, press `Save as new`, type a name, confirm → edited skin has that name; `HasUnsavedChanges` false; Classic's retouches empty; `skins.CurrentSkinInfo` unchanged; no dialog shown |
| `CancelKeepsDraft` | open then Escape → same skin, tint still unsaved, workshop still current |
| `NotesListRitsuOnlyChanges` | draft with `CircleScale` → `Notes` contains `Only visible in Ritsu: Object sizes and slider widths.` |
| `ShortcutOpensDialogWithoutSaving` | Ctrl+Shift+S → dialog visible; store still empty |

- [ ] **Step 2:** Run with filter `TestSceneSkinWorkshop`; note pre-existing failures. Expected: the new tests fail to build.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run again, then filter `SkinWorkshop` once. Expected: no new failures.
- [ ] **Step 5:** Commit `feat(workshop): Save as new skin`, then hand to Nathan for the in-game check (a Legacy skin, Argon, the `.osk` opened in another client).
