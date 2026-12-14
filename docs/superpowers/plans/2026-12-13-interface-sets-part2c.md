# Library Tile Pictures (part 2c) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task.

**Goal:** The tiles of the Play menu library's Components tab show a picture of each component version.

**Architecture:** A small store keeps PNG pictures with the key they were made from. While the library is open (it hides the
preview), a photographer shows each missing version on the preview's own Song Select, captures that drawable alone with the
framework's screenshot helper, and saves it. Tiles read the store and refresh when a picture is saved.

**Tech Stack:** C# / .NET 8, osu!framework (patched), SixLabors.ImageSharp (already referenced), NUnit.

**Spec:** `docs/superpowers/specs/2026-12-13-interface-sets-part2c-design.md`

## Global Constraints

- Never write to skins, the realm or linked lazer data. Pictures live in Ritsu's storage, `cache/ritsu-library-pictures`.
- Taking pictures changes nothing: not the draft, its undo history, its unsaved state, the selected component or the game.
- C# files CRLF with UTF-8 BOM; no `object.Equals`; no new NuGet packages; framework changes in `patches/framework-offline.patch`.
- Don't touch `ProfilerSettings.cs` or `RitsuFrameProfilerController.cs`. Auth, submission and telemetry stay disabled.

## Review Focus

- Library closed, Test mode or Compare started while a picture is being taken: the preview is put back, nothing half-saved.
- A corrupt or unreadable PNG: the tile stays empty and the picture is taken again, no crash.
- No beatmap installed: empty pictures are not kept.
- The screen left (Escape) during a capture: no exception from a disposed preview.
- A component hidden by its layer, or at 0% opacity: the picture still shows the component.

---

### Task 1: The picture store and the capture helper

**Files:**
- Create: `client/osu.Game/Screens/InterfaceWorkshop/RitsuLibraryPictures.cs`
- Modify: `toriirefresh-framework/osu.Framework/Graphics/Visualisation/DrawableScreenshotter.cs` (class and constructor `public`),
  `patches/framework-offline.patch`
- Test: `client/osu.Game.Tests/Skins/RitsuLibraryPicturesTest.cs`

**Interfaces (produced):**

```csharp
public class RitsuLibraryPictures
{
    public const int SIZE = 256;                       // longest side of a kept picture
    public event Action<string, RitsuComponentVersion>? Saved;
    public RitsuLibraryPictures(Storage gameStorage);  // uses cache/ritsu-library-pictures
    // skin: null for lazer pictures; a stable picture is kept per skin.
    public bool IsCurrent(string componentID, RitsuComponentVersion version, Guid? skin, string key);
    public byte[]? Read(string componentID, RitsuComponentVersion version, Guid? skin);   // null if missing or unreadable
    // Crops to the pixels that are not fully transparent, scales down to SIZE, writes PNG and key. False (nothing written) for an empty image.
    public bool Save(string componentID, RitsuComponentVersion version, Guid? skin, string key, Image<Rgba32> image);
    public static string KeyOf(params object[] parts); // stable hex hash of the parts
}
```

- [ ] **Step 1: Failing tests** (temporary `NativeStorage`):
  - `SavedPictureIsCurrentOnlyForItsKey`: save with key `a`; `IsCurrent(..a)` true, `IsCurrent(..b)` false.
  - `PictureIsCroppedToWhatIsDrawn`: 400×300 transparent image with an opaque 100×50 block → read back is 100×50.
  - `LargePictureIsScaledDown`: opaque 1024×512 → 256×128.
  - `EmptyPictureIsNotKept`: all transparent → `Save` false, `Read` null, `IsCurrent` false.
  - `UnreadablePictureIsTakenAgain`: overwrite the PNG with text → `Read` null, `IsCurrent` false.
  - `SkinsKeepTheirOwnPicture`: two skin ids, both stay current.
  - `KeyDependsOnEveryPart`: `KeyOf("a", 1)` != `KeyOf("a", 2)`, and repeated calls agree.
- [ ] **Step 2:** Run them; they fail (type missing).
- [ ] **Step 3:** Implement the class. The original image is not disposed by `Save`. Writes go through a temporary file then replace.
- [ ] **Step 4:** Make `DrawableScreenshotter` and its constructor public and add the hunk to the framework patch;
  `git apply --reverse --check` of that hunk must succeed.
- [ ] **Step 5:** `dotnet build client/osu.Game.Tests` then
  `dotnet test client/osu.Game.Tests --no-build --filter "FullyQualifiedName~RitsuLibraryPicturesTest"`: 7 pass.
- [ ] **Step 6:** Commit `feat(interface-workshop): keep the pictures of the library's components`.

### Task 2: Photograph the preview and show the pictures

**Files:**
- Create: `client/osu.Game/Screens/InterfaceWorkshop/WorkshopComponentPhotographer.cs`
- Modify: `Skinning/Interfaces/RitsuMainComponentSlot.cs`, `RitsuMainComponent.cs`,
  `Screens/InterfaceWorkshop/WorkshopSongSelectEditor.cs`, `WorkshopSongSelectPreview.cs`,
  `Screens/SkinWorkshop/WorkshopComponentLibrary.cs`
- Test: `client/osu.Game.Tests/Visual/SkinWorkshop/TestSceneInterfaceWorkshopPictures.cs`

**Interfaces:**
- Consumes: Task 1's `RitsuLibraryPictures`.
- `RitsuMainComponentSlot.Photograph(RitsuComponentVersion) : IDisposable`: shows that version where the screen puts it, unmoved,
  opaque and untinted; `Photographing` is true until disposed, and frames and hidden-layer markers leave the slot alone; dispose
  restores the version and visibility.
- `WorkshopComponentPhotographer.Capture : Func<Drawable, Action<Image<Rgba32>?>, Drawable>`, replaceable by tests
  (default: `DrawableScreenshotter`), because a headless renderer returns no image.

Keys: lazer = `KeyOf(VersionHash, the CustomUIHue*/CustomUIAccent* settings)`, skin `null`; stable = `KeyOf(skin hash, the
skin's retouches as JSON)`, skin = current skin id.

Subjects: the slot's `DrawableOf(version)`, except the lazer Play button, which is the preview's logo. Active mods: the preview's
mods are HD+DT while it is photographed. The stable top bar is skipped. A version that yields no image within a few seconds is
skipped and retried at the next opening.

- [ ] **Step 1: Failing tests** (fake capture giving a solid image):
  - `OpeningTheLibraryTakesMissingPictures`: every component version except the stable top bar is saved; each tile shows one.
  - `KeptPicturesAreNotTakenAgain`: reopen → capture count unchanged.
  - `TakingPicturesLeavesTheDraftAlone`: serialised draft, unsaved state, selection, slot versions and preview mods equal before
    and after.
  - `ClosingTheLibraryPutsThePreviewBack`: close mid-run → no slot `Photographing`, versions restored; reopening finishes the rest.
  - `HiddenComponentIsStillPhotographed`: layer hidden and opacity 0 → subject is present with alpha 1 at capture time, and hidden
    again after.
- [ ] **Step 2:** Run them; they fail.
- [ ] **Step 3:** Implement. One version at a time, waiting for the subject to be loaded and the fades done before capturing.
  Check on the real extracted image whether it is premultiplied or upside down and correct it in the default capture only.
- [ ] **Step 4:** Run the new tests and `--filter "FullyQualifiedName~SkinWorkshop"`: only known failures remain.
- [ ] **Step 5:** Commit `feat(interface-workshop): pictures in the library's component tiles`.

### Final check

- [ ] Wide run compared with the last recorded one (939 passed, 50 failed); every new failing name is explained.
- [ ] Read the whole diff against the spec and the Review Focus. Stop for Nathan's in-game review; docs after it.
