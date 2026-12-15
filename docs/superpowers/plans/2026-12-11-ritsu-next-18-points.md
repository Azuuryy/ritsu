# Ritsu next steps (18 points) Master Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. This is a **master plan**: workstreams marked *Spec first* must go through superpowers:brainstorming and get their own spec and plan before any code. Only the workstreams marked *Ready* have steps an agent can execute as written.

**Goal:** Order, size and scope the 18 points Nathan listed on 2026-12-11, answer his four questions from the code, and say which ones are ready to build and which need a decision or a spec.

**Architecture:** Workstreams are grouped in waves by dependency and by the files they touch. Small independent fixes (wave A) can run in parallel on disjoint files. Anything that touches many files (the rename, the settings reorganisation) runs on a clean tree, alone. Big features (Twitch, interfaces, Rust) start with a spec.

**Tech Stack:** C# / .NET 10 (`client/`), osu!framework fork (`patches/framework-offline.patch`), NUnit visual and non-visual tests, GLSL shaders in `toriirefresh-resources`.

**Spec:** none yet; Nathan's message of 2026-12-11 and the imported note `Desktop/Now the sweeper's core worker count.txt` (an earlier comparison of Ritsu's PP precalculation and Torii PR #56) are the inputs. Existing specs that stay binding: `docs/superpowers/specs/2026-12-07-interface-sets-design.md`, `2026-12-06-interface-workshop-song-select-design.md`.

## Global Constraints

- AGENTS.md rules apply to every task: never write to linked osu!lazer data, skin files or the realm; authentication, score submission and telemetry stay disabled; preserve credits and licences of the original projects (osu!, osu!framework, Torii, Modosu, MOsu); keep `ROADMAP.md` in step with what ships.
- Docs (CHANGELOG, README, ROADMAP, GUIDE, VALIDATION, ritsu-ui guide) are updated only **after Nathan's own in-game review** of a part.
- Commits are local only, never pushed; each commit holds only its task's files; end with the attribution line the session gives.
- C# files are CRLF (edit with Python bytes, never `sed -i`); Markdown is LF except `CHANGELOG.md` (CRLF); no `object.Equals`; framework changes go in `patches/framework-offline.patch`.
- Game UI follows `skills/ritsu-ui/SKILL.md`; changelog and version work follows `skills/changelog-versioning/SKILL.md`.
- Release features must work on every renderer and platform (Windows, macOS, Linux; x64 and arm64) unless explicitly marked test, debug, WIP or Alpha (point 15). Until CI covers more than Windows x64, a feature is only "verified on Windows x64".
- Compatibility of mods, scores and replays with other clients is never described as verified before Nathan checks it.

## Review Focus

1. **Rename must not orphan data.** An existing install (profile folder, `torii.ini`, linked folder, saved profiles, interface sets) opens unchanged after the rename; old names are read as fallbacks and never deleted. Pinned by Task 6.
2. **Unlocked cosmetics.** Values saved while the controls were locked, or never set, load without error and apply; no store or unlock prompt stays reachable. Pinned by Task 1.
3. **Mods stored with collection entries.** The collection in the shared realm is never written; a missing mod, an uninstalled ruleset or a removed map opens the map without mods and does not crash. Pinned by Task 8.
4. **DT/HT/NC/DC keeping AR and OD (off by default).** With the setting off, every star, PP, score and replay is bit-identical to today; with it on, the caches (variant keys) never mix the two behaviours. Pinned by Task 9.
5. **Settings reorganisation.** Every setting keeps its persisted key; search keywords and "new feature" markers still find it; none is lost or shown twice. Pinned by Task 10.

## Answers to Nathan's questions (from the code; limits stated)

**6. Do retries and fails count in plays and Most played?** Local play count and Most played beatmaps are rebuilt from **saved scores** (`LocalProfileManager.cs`, around line 1542, adds one per `ScoreInfo`). A failed attempt is saved only when the player presses *Save failed score* on the fail overlay (`FailOverlay`, `SaveFailedScoreButton`); a retry or an unsaved fail leaves no score, so it counts nowhere. I read the counting loop but did not find a pass-only filter there, so a failed score you do save appears to count as a play; to confirm with a test (Task 7). **Decision (Nathan, 2026-12-11): count everything.** Retries, fails and resets all count as plays, otherwise players who reset until they get an S or an FC would show very few plays. This is a new attempt counter (Task 7).

**13. How does recolouring work in the Skin Workshop?** From the code I read: a **fixed** colour is a tint multiplied onto the texture (`RitsuColour.Fixed`, looked up by `RitsuColourLookup`); a **gradient** is a fragment shader that draws the sprite's image tinted by the gradient (`RitsuGradientEffect`, `Shaders/sh_RitsuGradientTexture.fs`). I found **no grayscale intermediate step**. So colouring is a filter over the image: a white or light texture takes the colour well, a dark or already coloured one comes out muddy. I did not read the shader's maths; a luminance-preserving mode would be a possible improvement (Task 14).

**9. A Rust copy of the client for memory/GC?** Not a plan item yet: it is a rewrite of a very large codebase. A `rust-prototype/` folder is untracked in the tree and I have not looked inside it. The cheaper route is a measured study first (Task 17): the frame profiler (`docs/frame-profiling.md`) shows where GC pauses really hurt, and hot paths (PP/difficulty worker, like rosu-pp) can move to Rust behind an interface without rewriting the game.

**3. Twitch like RonniaBot.** `docs/ronnia.md` already concluded that Ritsu **cannot read osu! chat PMs** from a third-party client (`chat.read` is not delegable). A Twitch integration would instead read the streamer's Twitch chat directly. **Decision (Nathan, 2026-12-11): allowed.** AGENTS.md and ROADMAP.md are updated as the first step of Task 16 to add it to the allowed integrations. Nathan is also considering a Ritsu server, so the chat source sits behind an interface that a server could later replace.

**17. Locked features from Torii.** Found in `Overlays/Settings/Sections/Torii/ToriiMenusSettings.cs` (`SupporterLockedSlot`, *Separate accent hue* and *Accent hue*, unlocked "in the cosmetic store"), and in `Overlays/Cosmetics/CosmeticUnlockOverlay.cs` and `ToriiGiftOverlay.cs`. My search for other lock gates was limited to the words `LOCKED`, `IsLocked`, `FeatureLock`; Task 1 starts with a wider inventory.

## Waves

| Wave | Tasks | Why this order |
| --- | --- | --- |
| 0 | Task 0 | The tree holds uncommitted 2a fixes and other chantiers; everything below needs a clean base. Waits for Nathan's go. |
| A (parallel, small, disjoint files) | 1, 2, 3, 4 | Independent quick wins. Task 1 first in `ToriiMenusSettings.cs`, which Task 10 later reorganises. |
| B | 5 (platform gate), 6 (rename), 18 (luminance recolour mode) | 5 and 6 touch many files: run alone on a clean tree, one after the other, before more UI is written. 18 was added by Nathan on 2026-12-11 ("plan B", read as wave B); it only touches the recolour code, so it can run after 5 and 6. |
| C | 7, 8, 9, 10, 11 (7 is decided: spec the details) | Medium features; each needs a short spec or a decision. |
| D | 12, 13, 14, 15 | Performance ports, shaders, skin and interface continuation. |
| E | 16, 17 | Twitch and Rust: decisions and studies, not code. |

---

### Task 0: Triage the working tree (needs Nathan's go)

**Status:** Waiting. Nathan said "not now" on 2026-12-11.

- [ ] **Step 1:** Re-run `git status` and split the dirty tree into: (a) part 2a review fixes (`Skinning/Interfaces`, `Screens/InterfaceWorkshop`, `Overlays/SkinEditor`, `WorkshopInterfaceEditor`, matching tests), (b) catalogue and updater work, (c) mods (HalfStream, RandomV2, HitSounder), (d) simulation and results (`RitsuSimulationScreen`, `ExpandedPanelMiddleContent`, `RitsuResultsComponent`), (e) HUD key counter, (f) docs, (g) `rust-prototype/`.
- [ ] **Step 2:** Run the part 2a regression suites against the (a) subset and compare with the ledger baselines (`.superpowers/sdd/2026-12-07-interface-sets-part2a/progress.md`).
- [ ] **Step 3:** One local commit per group; Nathan decides groups (b) to (g). The docs in (f) were edited before his 2a review: check them against the "docs after review" rule.

### Task 1: Unlock the Torii cosmetic locks (point 17) — *Ready*

**Files:**
- Modify: `client/osu.Game/Overlays/Settings/Sections/Torii/ToriiMenusSettings.cs` (remove `SupporterLockedSlot`, `accentUnlocked`, `onAccentLockedClick`; show the two controls directly)
- Inspect: `client/osu.Game/Overlays/Cosmetics/CosmeticUnlockOverlay.cs`, `ToriiGiftOverlay.cs`, `client/osu.Game/Configuration/ToriiSettingsPersistence.cs`
- Test: `client/osu.Game.Tests/Visual/Settings/TestSceneSettingsPanel.cs`

**Interfaces:** Produces: none. Consumes: the existing accent hue settings and their bindables, unchanged keys.

- [ ] **Step 1:** Inventory every gate: grep for `Unlock`, `Supporter`, `Cosmetic`, `Gift`, `Store`, `Locked` in `client/osu.Game` and list each with its user-visible effect in a short note under `.superpowers/`.
- [ ] **Step 2:** Write `AccentHueControlsAreUsable` in `TestSceneSettingsPanel`: open Torii settings, assert no element named "LOCKED" is present and that toggling *Separate accent hue* enables the picker and changes the bound hue. Add `AccentValuesSavedWhileLockedLoad`: a config holding the accent keys unset, and one holding them set, both load and apply without error.
- [ ] **Step 3:** Run it; expected FAIL (the controls are locked).
- [ ] **Step 4:** Remove the lock wrapper and its store click path; keep the controls' bindables and persisted keys. Remove any overlay or prompt that only existed to sell or gift the unlock, after checking nothing else calls it.
- [ ] **Step 5:** Run the settings tests and the wider settings filter; expected PASS, no new failures against the baseline.
- [ ] **Step 6:** Commit `feat(settings): unlock accent hue controls`.

### Task 2: Score board buttons (point 2) — *Ready*

**Files:** to locate in step 1 (the song select score board and its footer module, and the two Simulate buttons).

- [ ] **Step 1:** Locate the score board (collection button, two Simulate buttons, More info button) and the main-menu footer module that already hosts a collection button.
- [ ] **Step 2:** Test (visual): `ScoreBoardHasNoTopCollectionButton`, `ScoreBoardHasNoMoreInfoButton`, `BothSimulateButtonsShareOneIcon`, `CollectionIsAFooterModule`.
- [ ] **Step 3:** Run; expected FAIL.
- [ ] **Step 4:** Remove the top collection and More info buttons; add the collection button as a footer module like the menu's; give both Simulate buttons the same icon and tooltip. Follow `skills/ritsu-ui`.
- [ ] **Step 5:** Run the Song Select suite against the baseline `trx-ss-1bfix`; expected no new failures.
- [ ] **Step 6:** Commit `feat(song-select): score board buttons`.

### Task 3: Rank numbers in the profile (point 4) — *Ready*

**Files:** Modify `client/osu.Game/LocalPriority/LocalProfileOverlay.cs` (Best Performance and Recent Plays lists); test in the profile visual tests.

- [ ] **Step 1:** Test `BestAndRecentPlaysAreNumbered`: lists show 1…n on the left, in order, and keep numbering when the list is expanded (the overlay has expansion steps).
- [ ] **Step 2:** Run; expected FAIL. **Step 3:** Add a number label to each row, left of the existing content. **Step 4:** Run; expected PASS. **Step 5:** Commit `feat(profile): number best and recent plays`.

### Task 4: Collections scroll to the added collection (point 16) — *Ready*

**Files:** Modify the Manage collections screen under `client/osu.Game/Collections/`; test beside the existing collection tests.

- [ ] **Step 1:** Test `AddedCollectionIsScrolledIntoView`: with 30 collections, adding one at the bottom scrolls so it is visible and roughly centred; one at the top does not scroll past the start; a near-end one clamps.
- [ ] **Step 2:** Run; expected FAIL. **Step 3:** After insertion, scroll the list to put the new row in the middle, clamped to the scroll range (decision for Nathan: middle, as he suggested; clamp at both ends). **Step 4:** Run; expected PASS. **Step 5:** Commit `feat(collections): scroll to a new collection`.

### Task 5: Platform and renderer gate (point 15) — *Spec first, small*

- [x] **Step 1 (done, `docs/superpowers/specs/2026-12-11-platform-gate-design.md`):** Write a one-page spec: the supported matrix (Windows, macOS, Linux × x64, arm64; renderers the framework offers), what counts as "verified", and the exempt categories (tests, debug, WIP/Alpha, shaders). State honestly that today only Windows x64 is exercised locally.
- [ ] **Step 2:** Inventory platform-specific code and native dependencies added by Ritsu (updater, worker process, `--ritsu-pp-worker` with server GC, process priority and Windows efficiency mode, shaders). Mark each as portable, Windows-only or unknown.
- [ ] **Step 3:** Decide how to verify: CI runners per OS/arch, or a manual checklist run on Nathan's devices. Add a release checklist to `skills/changelog-versioning` or `ROADMAP.md` (after his review).

### Task 6: Transition from Torii to Ritsu (point 1) — *Spec first*

**Known scope:** 292 C# files mention "Torii" and about 263 string literals contain it; assets include `torii.exe`, `torii.ico` and the `torii.ini` config name; the profile folder is named `torii`.

- [x] **Step 1 (spec written, `docs/superpowers/specs/2026-12-11-rename-design.md`):** decisions of 2026-12-11: `ritsu.exe` with a bridge; Ritsu data names with read fallback to the old ones; Android and macOS identifiers renamed now (old installs will not update). Still open: the icon artwork, and the update bridge, which needs a real update cycle. Original step: Brainstorm and write the spec with Nathan. Decisions needed: the new logo and icon files (who provides them); what is renamed (user-visible text, window title, executable, icon, config and folder names, welcome screens, update feed assets) and what stays (namespaces, credits, licences, the "Torii (Stable)" labels that name the actual project); how existing installs migrate.
- [ ] **Step 2:** Test first, `RenameKeepsExistingProfile`: a profile folder and config using the old names open with all settings, profiles and interface sets intact; old files are read as fallback and never deleted or overwritten in a linked folder.
- [ ] **Step 3:** Implement in layers, each its own commit: strings and assets; config and folder fallbacks; executable and packaging names; updater compatibility (the Ritsu GitHub Releases feed must find assets under the new names, and an older build must still be able to update).
- [ ] **Step 4:** Check that `dependencies.json` and credits still name Torii as the base; keep licence files.
- [ ] **Step 5:** Run on a clean tree only; do not combine with other work.

### Task 7: Count every attempt (question 6) — *Decided, spec the details*

**Decision:** retries, fails and resets all count as plays, in the play count and in Most played beatmaps.

- [ ] **Step 1 (pin today):** tests `FailedUnsavedAttemptDoesNotCountToday` and `SavedFailedScoreCountsAsAPlay` against `LocalProfileManager` (confirms the reading above); they are replaced in step 4.
- [ ] **Step 2 (short spec):** decide with Nathan, with these inputs: where an attempt is counted (when gameplay starts, in `Player`, including `RestartCount` restarts); whether a restart in the first moments counts (recommendation: count it once the first hit object time is reached, so a menu misclick does not, to confirm); per profile, per ruleset, per beatmap; stored in Ritsu's data (never the linked realm). **Double counting:** a saved score is also an attempt, and the profile rebuild (`LocalProfileManager`, "counts every saved score again") must not add a score on top of its attempt; keep attempts separate and define Most played as the attempt counter for plays since it began, plus saved scores before it. Past fails and retries cannot be recovered.
- [ ] **Step 3:** tests `RetryCountsAsAPlay`, `FailCountsAsAPlay`, `QuitCountsAsAPlay`, `SavedScoreIsNotCountedTwice`, `MostPlayedUsesAttempts`, `RebuildKeepsAttemptCounts`.
- [ ] **Step 4:** implement the counter and the hook; update the profile's Play Count, Hits Per Play and Most Played; run the profile suites. Docs after Nathan's review.

### Task 8: Mods saved with collection entries (point "Improvement" before point 1) — *Spec first*

**Constraint:** collections live in the realm that is shared with a linked osu!lazer folder; the entry format must not change. Store the mods in **Ritsu's own data**, keyed by (collection ID, beatmap MD5).

- [ ] **Step 1:** Spec: default on (as asked); capture the current mods when a map is added; when opening the map from the collection, restore them; what to do for a map added without mods, a mod from an uninstalled ruleset, a mod whose settings changed, and a map in several collections with different mods.
- [ ] **Step 2:** Tests: `AddingStoresCurrentMods`, `OpeningFromCollectionRestoresMods`, `MissingModOpensWithoutMods`, `CollectionRealmIsNotWritten`.
- [ ] **Step 3:** Implement the store and the two hooks; run the collections suite.

### Task 9: DT, HT, NC, DC can keep AR and OD (point 5) — *Spec first*

**Decision (Nathan, 2026-12-11):** it is a new calculation and very specific, so it is **not on by default**: an opt-in setting on the rate mods.

I did not find an AR/OD adjustment in `ModRateAdjust`; the effect of rate on AR/OD comes from how the clock rate is applied to the hit windows and approach time, so the spec starts by reading that path.

- [ ] **Step 1:** Spec: the setting (name, default **off**); where AR/OD are compensated (difficulty adjustment vs hit windows); the link to the `bpm` command (`RitsuLocalOsuCommands`); how it shows on the mod icon and in mod settings.
- [ ] **Step 2:** Caches: the star and PP caches use a variant grid keyed by mods and settings (`PerfectPerformanceWarmup`, `PerfectPerformanceAttributes`). The setting joins the key; the precalculated grid keeps only the default behaviour, and variants with the setting on are computed on demand.
- [ ] **Step 3:** Tests: with the setting off, difficulty, PP and the existing reference tests are bit-identical (`RitsuSharedVariantsTest`, `RitsuPerformanceOnlyModsTest`); with it on, AR/OD read the same at 1.5× as at 1×; cache keys differ; scores and replays record the setting.
- [ ] **Step 4:** Docs say compatibility with other clients is unverified until Nathan checks.

### Task 10: Reorganise the settings (point 18) — *Spec first, after Task 1*

- [ ] **Step 1:** Inventory every settings section and subsection (General, Torii, Ritsu, Debug, Maintenance, User Interface…) with its settings, keywords and new-feature ids, into a table in the spec.
- [ ] **Step 2:** Propose the grouping with Nathan; he approves before any move.
- [ ] **Step 3:** Test `EverySettingStillExistsOnce` (all persisted keys appear exactly once in the panel) and `SearchStillFindsMovedSettings`; implement by moving, not rewriting; run the settings suites.

### Task 11: Banner customisation (point 7) — *Spec first*

- [ ] **Step 1:** Spec: image import from a local file, crop and fit to the banner shape, storage under Ritsu's data (never in a linked folder or the realm), per-profile, a way to reset, size limits.
- [ ] **Step 2:** Tests: `BannerIsStoredPerProfile`, `LargeImageIsScaledDown`, `MissingImageFallsBack`. Implement in `LocalProfileOverlay`.

### Task 12: Port Torii optimisations and the PP sweeper ideas (points 11, 12) — *Spec first*

Inputs: the imported note's section 3 and 4.

- [ ] **Step 1:** Compare Torii Nova with the revision in `dependencies.json`: list upstream performance commits since then, with their licence and credit.
- [ ] **Step 2:** From the note: star sorting with mods on Song Select (expose the grid's cached stars to the sort, extend the worker to requested combinations with an active-mods-first queue), slowing the in-game compute threads on heavy frames (measure with the frame profiler), a progress pill in the style of `skills/ritsu-ui`. **Do not** port Satori detection or RAM caps.
- [ ] **Step 3:** Port directly into `client/`, cite the upstream commits, add a row to ROADMAP's "Upstream revisions and backports" table, keep their tests and credits, measure before and after on Nathan's library.
- [ ] **Step 4 (needs Nathan's go, outward-facing):** the note proposes commenting on or sending PRs to Torii. Posting publicly is his call; nothing is sent without his yes.

### Task 13: Make skin-workshop shaders renderer independent (point 8) — *Spec first*

**Finding (2026-12-12):** the Ritsu shaders are one GLSL source each, embedded in the client; the framework translates them for every renderer, so there is nothing renderer-specific to move into the client. `RitsuShaderCompilationTest` translates the four pairs to HLSL, MSL, GLSL, ESSL and SPIR-V. It shows they compile, not that they look the same. A visible difference still needs a screenshot to reproduce.

- [ ] **Step 1:** Reproduce first: which shader, on which renderer, behaves differently (screenshots per renderer). I have not seen the failure; do not guess the cause.
- [ ] **Step 2:** Build a small visual test that draws each Ritsu shader on every renderer the framework offers and compares outputs; decide whether shaders should be global (loaded once, renderer-neutral GLSL) or per renderer.
- [ ] **Step 3:** Fix, and tie the result into Task 5's matrix.

### Task 18: Luminance recolour mode for the skin workshop — *Decided, spec the details*

**Decision (Nathan, 2026-12-11):** wanted exactly as described. Today a fixed colour is a tint multiplied onto the texture, so the chosen colour shows exactly only on white parts and a coloured element ends up muddy. The new mode converts the texture to its luminance first, then applies the chosen colour, so the selected colour comes out faithfully on any element, at the price of losing the element's own colours.

Verified on 2026-12-11 (shaders read, inventory in `docs/superpowers/specs/2026-12-11-recolour-inventory.md`): a fixed colour is the drawable colour multiplied into the texture (`v_Colour * texel`); the gradient shader `sh_RitsuGradientTexture.fs` computes `texel * tint` (the tint is the gradient stop at that pixel). Neither reads luminance, so Nathan's reading is right: the chosen colour shows exactly only on white. A luminance shader already exists, `sh_RitsuRecolourTexture.fs`: it sets `texel.rgb = max(r, g, b)` (the brightest channel, not a weighted luminance) and the vertex colour replaces the hue. Only the cursor trail uses it, and no test covers it. It is the starting point for this task.

- [x] **Step 1 (done):** shaders read; see above. Left to decide in the spec: reuse `max(r,g,b)` as in the cursor trail or a weighted luminance (the two differ on saturated colours), and add a gradient variant that replaces instead of multiplies.
- [ ] **Step 2 (spec, with Nathan):** per element or per layer switch "Keep original colours / Use colour exactly" (default: keep today's behaviour, so saved skins and interface sets look the same); how it combines with gradients; how a black or very dark texture is handled (luminance 0 gives black, so decide whether to remap the range); what the Retouches UI shows.
- [ ] **Step 3:** Tests: the same coloured texture with the new mode off is bit-identical to today; with it on, a mid-grey, a red and a blue texture all give the chosen colour at the same luminance; saved versions and interface sets without the new field load unchanged.
- [ ] **Step 4:** Implement in the fixed-colour path and the gradient shader on every renderer (ties into Task 13, whose renderer-independent shaders it must follow).

### Task 14: Skin workshop continuation (points 14, 13)

- [ ] **Step 1:** Write the roadmap for what Nathan listed: versions, saves, "version code" (sharing), the editable legacy stable interface, import of custom objects, and the optional luminance-based recolouring from question 13.
- [ ] **Step 2:** Each item gets its own spec; sets export/sharing was a non-goal of part 2a, so it is a candidate here.

### Task 15: Interface workshop continuation (point 10) — *Follows part 2a*

- [ ] **Step 1:** Finish and validate part 2a first (Nathan's in-game review; Sol's review points are mostly fixed in the working tree: re-check Starting point, "New set" in Results and the Torii (Stable) button).
- [ ] **Step 2:** Then parts 2b (top bar, osu! Play button, Test mode), 2c (tile pictures), 2d (added elements), 2e (stable beatmap list), then the other screens (mods, profile, results arrangement; `RitsuResultsComponent` already exists in the tree).

### Task 16: Twitch integration (point 3) — *Decided, spec first*

**Decision (Nathan, 2026-12-11):** a Twitch integration is wanted, and a Ritsu server may come later.

- [ ] **Step 1:** Update `AGENTS.md` and `ROADMAP.md`: add the Twitch integration to the allowed ones (opt-in, off by default, started by the user, nothing sent without being enabled). Authentication to osu!, score submission and telemetry stay disabled.
- [ ] **Step 2:** Spec the options: anonymous read-only chat (I believe Twitch allows it without a token; to verify) vs streamer sign-in; where a token would live (Ritsu's data, never a linked folder); parsing beatmap links in chat; resolving a link through the allowed catalogues (Torii or hinai) and an osu! classic id; adding to the queue with a notification; dedupe, per-user cooldown, blocklist, moderators only. The chat source sits behind an interface (`IRitsuChatSource`, to name in the spec) so a Ritsu server can replace it.
- [ ] **Step 3:** Tests with a fake chat source: `LinkAddsMapToQueueOnce`, `UnknownMapShowsNotification`, `NoNetworkWhenDisabled`.

### Task 17: Rust study (point 9) — *Study only*

- [ ] **Step 1:** Look at `rust-prototype/` with Nathan: what it is meant to prove.
- [ ] **Step 2:** Measure first: use the frame profiler to find GC pauses and allocation hot spots on a real session; try cheaper fixes (GC settings, pooling) before a rewrite.
- [ ] **Step 3:** Candidate migrations behind an interface: PP and difficulty worker, replay decoding. Decide on evidence.

---

## Other ideas worth considering

1. **Export and import of interface sets and profiles** (a backup file), since sets are Ritsu-only data and sharing was deferred.
2. **A local diagnostics page** (copy logs and versions), since there is no server to report to yet; revisit if a Ritsu server arrives.
3. **Backup before any operation on a linked folder or a profile migration**, per AGENTS.md's "avoid automatic migrations".
4. **A Ritsu first-run welcome** replacing the Torii one, done with the rename (Task 6).
5. **Update test after the rename**: an old build must update to a renamed one through the signed GitHub Releases feed.
6. **Automated cross-platform builds** (Task 5) so "works on all platforms" is checked by a machine, not by memory.
