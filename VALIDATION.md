# Validation

This file records what has actually been verified, by whom and on which build, and what still needs checking. Sections are dated; a check only covers the build it was run on. The most recent releases come first, followed by the historical validation of the offline foundation.

## Settings reorganisation — 2026-12-15

Nathan reviewed the reorganised settings in game on 2026-12-15, on `feat/settings-reorg` (uncommitted at the time), and asked for the adjustments made during that review.

- **Automated.** 269 targeted settings, Twitch, stable list and workshop tests passed. `TestGameplayKeyBindings` failed in an earlier run: the start-up briefing pop-up takes the keyboard in that test.
- **Not checked in game.** The last two changes, made after the review: the mod preset import through the system file window, and the stable list's movement following the list style.

## 0.7.0: results in blocks — 2026-12-14

Nathan validated in game, on `feat/skin-workshop-retouches`, the results screen's stable and lazer blocks at commit `ed0762e5d3`, then the g0v0 blocks at commit `e93a903dd0`, both on 2026-12-14.

- **Automated, at `e93a903dd0`.** The results, ranking, interface and workshop tests: 679 of 685 passed. The six failures predate this work (`TestPPShownAsProvisionalWhenBeatmapHasNoLeaderboard`, `TestOnePause`, `TestLocalLeaderboardWithOfflineScore`, `TestLocalLeaderboardWithOnlineScore`, `TestTaggingInteractionWithLocalScores`, `TestTaggingWhenRankTooLow`). `TestTaggingConvert` failed once in an earlier run of the same suite on a value of the PP breakdown chart that was not a number, then passed alone three times.
- The release packages of 0.7.0 have not been built or launched yet. Linux and macOS packages stay unvalidated previews.

## Desktop builds, shader comparison and Song Select sweeper — 2026-12-14

- **Linux x64 under Ubuntu WSL2.** A self-contained Debug build reached the main menu and the first-run storage screen with OpenGL under WSLg and dummy audio. MIDI initialisation reported a missing `asound` library. The standalone Max PP worker completed all eight variants of a repository test beatmap with server GC enabled. Native audio, gameplay and long sessions still need checking.
- **macOS x64 and arm64.** Self-contained Debug builds cross-published from Windows. Both macOS builds and the Linux build exclude the Windows x64 DXVK and Zink libraries. macOS runtime checks and Windows and Linux ARM64 builds remain open.
- **Windows x64 shaders.** Fixed samples exercised the texture, slider path and triangle gradients on Direct3D 11, OpenGL, Vulkan, Deferred Direct3D 11 and Deferred Vulkan. The path and triangle regions matched pixel for pixel. The texture region differed by at most one RGB level across 29 pixels. The Skin Workshop comparison scene is available as `TestSceneRitsuShaderComparison` in the test browser. Cursor trails in motion and the other renderer configurations still need visual checks.
- **Song Select.** Bootstrap and 71 targeted tests passed. The sweeper regression checks that an uncached difficulty sort is updated using stars for the requested custom Double Time speed. The progress pill still needs an in-game review in both layouts.

## Interface sets and Play menu (parts 2a to 2c) — 2026-12-13

Nathan validated the Play menu in the Interface Workshop in game on 2026-12-13, at commit `847e9afaf3` of `feat/skin-workshop-retouches`. Reported then: on the stable screen the beatmap list is still lazer's (its stable version is not built yet).

- Automated tests in `osu.Game.Tests`: the 363 Skin and Interface Workshop and library picture tests pass.
- The Song Select, footer, toolbar and skin editor tests, run after part 2c, had 74 failures against 72 before it; the three names failing only after it failed the same way before it when run alone.
- Not covered: the full test suite does not run to its end; the orientation and edges of the library's pictures are not tested on a real graphics device; the Results category was not reported on separately.

## Interface Workshop, Song Select part 1b — 2026-12-07

Validated by Nathan in game on 2026-12-07 ("for now"). Checked before that on the `feat/skin-workshop-retouches` branch, at commit `e0b6ed6400`:

- Automated tests in `osu.Game.Tests`: the 507 workshop, library, retouch, skin reader, colour and gradient tests pass, and the 68 tests of the changed classes pass (`TestSceneSongSelectFooterInterface`, `TestSceneInterfaceWorkshop`, `TestSceneSongSelectInterface`, `TestSceneInterfaceEditing` and the others touched). The other Song Select tests have 41 failures, the same 41 as before part 1b; the HUD and skin editor tests have 14, none new; the footer, button system and navigation tests have 40, the same as at the commit before part 1b; the osu! ruleset tests have 80, none new.
- The tests cover a stable bar with a lazer **Back** button and the reverse, a moved bar kept after a reload, the bar and **Back** button back to normal on other screens, while an overlay holds the bar and on other Song Selects, an interface saved before 1b keeping the option's bar, a hidden bar layer leaving mod select alone, the stable bar from an interface using the skin's images, **Opacity** and **Tint** saved and applied, a fully transparent component still working, the preview's bar and inert **Back** button, and the in-game editor saving Song Select to its interface without writing the skin.

After Codex Sol's final review of part 1b, five issues were fixed, each with a test that failed before its fix: a hidden bar layer hid the bar under mod select (`HiddenFooterLeavesModSelectAlone`); the main Song Select's interface moved the bar of other Song Selects (`OtherSongSelectsKeepTheirFooter`); the stable bar was drawn over the lazer **Back** button (`LazerBackDrawnOverTheStableFooter`); the preview's bar lost its popups in full preview (`PreviewHasItsOwnPopovers`); and a stable bar chosen by an interface ignored the skin's images (`StableFooterFromInterfaceUsesTheSkin`). Switching between the lazer and stable **Back** buttons is now instant; the tests check only the end state, so the absence of an overlap during the switch is checked in game only.

Known limitations, besides those of part 1a: the tests check settled states, not the transitions of the bar; the **F1**, **F2** and **F3** buttons of a fully transparent lazer bar are not tested.

## Interface Workshop, Song Select part 1a — 2026-12-07

Validated by Nathan in game on 2026-12-07. Checked before that on the `feat/skin-workshop-retouches` branch:

- Automated tests in `osu.Game.Tests`: the 502 workshop, library, retouch, skin reader, colour and gradient tests pass (`LiveBeatmapSwitchReplacesPlayback` left out as before), including the main component frames (`TestSceneMainComponentFrame`) and the Interface Workshop (`TestSceneInterfaceWorkshop`, 14 consecutive clean runs). The Song Select tests in slots and saved interfaces (`TestSceneSongSelectSlots`, `TestSceneSongSelectInterface`) pass. The other Song Select tests have 39 failures, all among the 41 of the run before part 1a; the HUD and skin editor tests have 14, none new. In `TestSceneButtonSystem`, the M and L shortcut cases fail because the offline menu has no multiplayer buttons, with or without these changes.
- The tests cover versions stored per screen, frames driving their component (a hand-edited file with the same component twice keeps the first), lazer and stable components mixed on one screen with the stable search typing into the filter, a moved component kept after a reload and following a resize, an unknown element skipped, a saved interface winning over the stable-style option, a skin change rebuilding stable components, the workshop's preview leaving the game's beatmap, ruleset, mods, music, visit count and leaderboards alone, dragging and saving, the draft never shown outside the workshop, picking a version in the library or the **Version** row as one undoable change, no copy, paste or delete of main components, layer locks, hidden layers and full preview.

After Codex Sol's final review of part 1a:

- The preview could resume paused music and change its looping; it now leaves the music alone (`PreviewLeavesTheGameAlone` failed before the fix). It also no longer counts a Song Select visit, shows hints or uses the game's leaderboards.
- A stable leaderboard chosen in an interface stayed empty while the stable-style option was off; it now follows its component's version (`StableLeaderboardFromInterfaceFetches` failed before the fix). A skin change now rebuilds stable components whatever the option (`SkinChangeRebuildsStableFromInterface` failed before the fix).
- A component never moved stopped following its default place once saved (`UntouchedFrameFollowsDefaultAfterSaveAndResize`), a hidden layer let the workshop add a second frame for its component (`HiddenLayerKeepsItsFrame`, `HiddenFrameOwnsItsComponentBeforeAVisibleDuplicate`), and a version could be switched on a locked layer (`SetVersionRespectsTheFramesLayerLock`). Fixed by Codex Sol; each test failed before its fix.

Known limitations: the order of the layers does not change which main component is drawn in front; in full preview, **F2**, **F3** and **Ctrl+S** still act; deleting a selection holding only a main component marks the interface as changed. Not confirmed: a Song Select interface on another window shape than Nathan's.

## Customisable interfaces: Gameplay — 2026-12-06

Validated by Nathan in game on 2026-12-06, with the later changes (no buttons over the full preview, compact library tabs). Checked before that on the `feat/skin-workshop-retouches` branch: the workshop suite (432 tests after snapping and full preview, 472 after the interface library) passed, and the HUD and skin editor tests had 14 failures, all in `TestSceneSkinEditorNavigation` before these changes. The tests cover versions stored apart from skins, the lookup zone by zone with the override setting, editing in the workshop and in the in-game editor, layers (hide, lock, reorder, move), **Follows** keeping an element's place on screen, undo for settings and arrow nudges, snapping and **Alt**, and the library placing generic, code-drawn and copied Legacy elements.

Left for later, from Codex Sol's reviews: with the override setting on, a skin's layout can replace the version's screen when saving; elements that follow the playfield can be drawn over the HUD; reading the library can repair or create a skin's `retouches.json` in a linked osu!lazer folder (a step 1 behaviour); the in-game skin layout editor can paste into a locked layer. Not confirmed: linked osu!lazer skin files unchanged after using the workshop.

## Skin Workshop colours, part 4 — 2026-12-06

Checked on the `feat/skin-workshop-retouches` branch, not yet by Nathan in game:

- Automated tests: 347 workshop, library, retouch, skin reader, colour, hit object accent colour, gradient, triangles, slider track and judgement colour tests in `osu.Game.Tests` pass (`LiveBeatmapSwitchReplacesPlayback` left out as before). The osu!standard Cursor, Slider, HitCircle, Approach, LegacySkin and Spinner tests, with the trail tests, have 79 failures, all among the 81 of the same run before part 3's review fixes.
- The tests cover the four colours in a retouch file (an older file loads without them, a rotation written by hand is dropped), the result each colour answers (ticks and ignored results have none), a circle taking its colour when judged (fixed or gradient, a miss), an unset colour leaving the combo colour, a reverted result and a pooled circle going back to the combo colour, a slider taking its final judgement's colour (hit or missed without the Classic mod) while its head keeps its own, spinners taking none, the Legacy overlay and number (fixed, gradient, back to white on revert) with the circle's image unchanged, the Argon and Triangles numbers (written by Codex Sol and rerun here), and the **Judgements** title and rows in Circles for Legacy and Argon, whose picker offers linear, radial and conic without rotation.

After Codex Sol's final review of part 4:

- With no judgement colour before or after a result, the hit object's colours are no longer recomputed when it is judged, so a mod's colour (Synesthesia in osu! and osu!catch, whose catcher keeps the fruit's colour) is left alone. `NoJudgementColourLeavesAModAccentAlone` failed before the fix.
- A slider's final colour went to its head, tail and repeats still on screen, including a head whose own result had no colour. It now goes to the body and ball only. `SliderColourStaysOffAnUncolouredHead` and the tail check in `SliderTakesItsFinalJudgementColour` failed before the fix; `RevertedSliderGivesNestedObjectsTheComboColour` checks the tail goes back to the combo colour.
- With the Classic mod, a slider head's result (a large tick hit or missed) had no colour. A hit head now takes the 300 colour and a missed one the Miss colour. `ClassicHeadTakesItsJudgementColour` and `HitClassicHeadTakesThe300Colour` failed before the fix.
- A pooled Legacy circle given a new combo could keep the combo-variant image (`hitcircle1.png`…) picked from the previous circle's judgement colour. The image now follows the object's combo colour, kept apart from the colour shown. `PooledCircleTakesTheVariantOfItsNewCombo` (a test skin with three variant images) failed before the fix.
- After these fixes the 353 workshop tests pass. The osu!standard Cursor, Slider, HitCircle, Approach, LegacySkin and Spinner tests have 81 failures, all among the 81 of the run before part 3's review fixes; the osu!catch catcher and mod tests pass (197).
- Left as they are, and described in the guide (read from the code and Codex Sol's review, not tested): a Legacy skin's own slider track colour wins over the judgement colour, Argon's slider body shows a gradient's first colour, the Legacy slider ball disappears when the slider ends and Triangles' stays white, and with Synesthesia in osu! the circle keeps the mod's colour while its overlay and number take the judgement colour. A rotation written by hand in a judgement colour is dropped (tested); a dynamic colour there is not covered by a test.

Not confirmed: the look in game for each style and each judgement, the Classic mod's slider judgements in a real play, a real skin with combo-variant circle images, and the Circles panel's layout (no screenshot was taken).

## Skin Workshop colours, part 3 — 2026-12-06

Checked on the `feat/skin-workshop-retouches` branch, not yet by Nathan in game:

- Automated tests: 309 workshop, library, retouch, skin reader, colour, hit object accent colour, gradient, triangles and slider track tests in `osu.Game.Tests` and the osu! cursor and trail tests in `osu.Game.Rulesets.Osu.Tests` pass (`LiveBeatmapSwitchReplacesPlayback` left out as before). The osu!standard Cursor, Slider, HitCircle, Approach, LegacySkin and Spinner tests have 79 failures, the same count as before part 3.
- The tests cover the framework hook (a path's final pass takes the effect's shader and uniforms; a path without one keeps the framework's), the shader's values (both gradients, the bands, the along-the-object type, linear on screen), the Legacy track and border drawing their gradients in the enlarged view, the track following a gradient combo colour but not a conic one, fixed colours keeping the framework path, the gradient staying on the whole slider while it snakes, a pooled slider switching between gradient and fixed colours, a beatmap's own track colour winning, and the trail's colour from head to tail whatever its length (the trail tests were written by Codex Sol and rerun here).
- The path shaders were compiled and drawn once in a real window (Direct3D 11, Windows) by a throwaway test, not kept: along the object, linear, radial border, a slider crossing itself (the later part on top) and a half-drawn slider looked as expected, with edges as smooth as a path without gradient. That check first showed a flat patch at each corner of a gradient along the object; fixed, it left a faint crease along each corner.

After Codex Sol's final review of part 3:

- A slider turning back along its own line (`0 → 100 → 20`) lost its return part in the gradient: the framework merged it into the first part. With gradient coordinates, only a part going on forward merges now. `PathSegmentMergerTest` (framework, 4 tests) failed on the return before the fix; paths without gradient coordinates merge as before.
- A pixel could take its colour from a part that did not cover it (the square corner of a cap), and its colour and its band from two different parts. The prepass now uses a depth test so a pixel's distance, position and progress all come from the part nearest to it (the later one on a tie), and the progress is that of the nearest point. Checked in a real window (Direct3D 11) on two throwaway paths, before and after: the stray square and the step at the corner are gone, the U-turn's return is drawn on top, and the outer corner takes the joint's colour. At a crossing, the part nearer to each pixel now shows, instead of the later part everywhere.
- A trail cut before its parts fade (every slot taken, at high density and length) never reached the gradient's last stop. Its oldest part shown now takes the last stop. `SaturatedTrailEndsOnTheLastStop` failed before the fix; the osu! cursor and trail tests pass (49).
- After these fixes the 309 workshop tests pass. The osu!standard Cursor, Slider, HitCircle, Approach, LegacySkin and Spinner tests have 80 failures; the same run on the state before the fixes had 81, and every failure after the fixes was also among them (the editor's slider velocity tests fail in a varying number from run to run).

Not confirmed: the look in game on real sliders and trails, the colour wedge at sharp corners, other renderers (Vulkan, OpenGL), and the cost on a dense map.

## Skin Workshop colours, part 2b — 2026-12-05

Checked on the `feat/skin-workshop-retouches` branch. Nathan validated part 2b in game on 2026-12-06 and moved on.

- Automated tests: 290 workshop, library, retouch, skin reader, colour, hit object accent colour, gradient and triangles tests in `osu.Game.Tests` and the 41 cursor tests in `osu.Game.Rulesets.Osu.Tests` pass (`LiveBeatmapSwitchReplacesPlayback` left out as before). The osu!standard Cursor, Slider, HitCircle, Approach, LegacySkin and Spinner tests have 79 failures, the same list as before part 2b.
- The tests cover the framework hook (an icon takes the gradient, an effect turns off a sprite's opaque interior), the gradient spanning the whole piece rather than each shape, finding a code-drawn piece's shapes, and in the enlarged view: Argon circles, slider heads and reverse arrows, the Argon cursor at rest and pressed, Triangles circles and slider heads with their moving triangles, Argon's hit glow keeping the first colour, and going back to a fixed colour dropping the gradient. Triangles without a gradient keep their own shader. After the final review, the shader's values are built without allocating (`UniformsDoNotAllocate`) and a cursor at rest no longer redoes its colour every frame (`TestRestingCodeDrawnCursorIsNotRewalkedEachFrame`), both seen failing before the fix; frame time on a dense map was not measured.
- The two new shaders (gradient on a framed shape, gradient triangles) were compiled and drawn once in a real window (Direct3D 11, Windows) by a throwaway test, not kept: one conic gradient across two circles, conic triangles in a round mask, a ring border tinted by a linear gradient, and an icon in a linear gradient looked as expected.

Not confirmed: the look on each style in game, the triangles in motion, the Argon cursor's rings, other renderers (Vulkan, OpenGL), and the cost on a dense map.

## Skin Workshop: Nathan's first-look changes — 2026-12-05

Nathan checked these in game on 2026-12-05 and had nothing more to change: the library grid, the framing of pictures and cursors, the trail tab and the sound grid.

After Nathan's first look at colours part 2, on the `feat/skin-workshop-retouches` branch:

- Dynamic colours and **Simulate** removed (done by Codex Sol, checked here): the picker offers Fixed and Gradient; a dynamic colour in an older retouch file is kept as written and drawn in its first colour (tests: the JSON round trip, an element drawing its first colour, the picker's two kinds). Gradients in the enlarged view still turn with the workshop's clock.
- Library pictures are framed on their visible pixels (`LibraryPictureFrameTest`), and a fully transparent image leaves the picture empty. The grid is centred (`GridIsCentred`, seen failing without the fix).
- Cursors and cursor trails: Nathan saw framing on the opaque part give truer colours but enlarge and pixelate most cursors, then chose a 64 px frame on the opaque part that never enlarges an image past its pixels (an @2x image counts twice its game size). Checked by `OpaqueAreaLeavesTheGlowOut`, `CursorScaleNeverEnlargesPastTheImage` and `CursorsAreFramedSmall` (other elements still fill the tile). Not checked in game: how real cursors look this way.
- The cursor trail is its own library tab and element (`TrailIsItsOwnElement`, `TabsFollowTheCategory`); placing a cursor no longer brings its trail.
- Sounds are a grid of cells (`ArgonHidesImagesAndShowsSounds` checks that every sound is a cell and that an imported one is marked). Nathan then saw each cell's button spill over the grid's titles: a button built 40 px high kept that height once made relative to its cell. Fixed in `ca03f21d91`, checked by the same test's "cell buttons fit their cells" step (seen failing before the fix); 138 workshop and library tests pass. Not checked in game after the fix.
- `Verify.ps1`: "Verified: build and offline checks." Workshop suite: 263 tests pass (fewer than before because the dynamic tests were removed); the 39 osu! cursor tests pass.

## Skin Workshop colours, part 2 — 2026-12-05

Checked on the `feat/skin-workshop-retouches` branch (latest code commit `90dfd6b0eb`):

- `Verify.ps1`: "Verified: build and offline checks."
- Automated tests: 276 workshop, library, retouch, skin reader, colour, hit object accent colour and gradient tests in `osu.Game.Tests` and the 38 cursor tests in `osu.Game.Rulesets.Osu.Tests` pass (`LiveBeatmapSwitchReplacesPlayback` left out as before). The osu!standard Cursor, Slider, HitCircle, Approach, LegacySkin and Spinner tests have 79 failures, the same list as on the commit before part 2's element wiring (which already had the framework hook). Run with part 1's filter (Slider, HitCircle, Approach, LegacySkin), they have 57 failures, as part 1 recorded before the hook. The final review found the Argon cursor turning white with a gradient tint; it now keeps the gradient's first colour (`TestGradientTintOnArgonShowsFirstColour`, seen failing before the fix), and the 39 cursor tests pass.
- The tests cover reading and writing conic gradients and rotations (an invalid rotation is dropped, the gradient kept), turns counted with the beat from the first timing point or per second, blending two gradients, the shader's values (stops, type, angle with the sprite's rotation on screen), and each element drawing its gradient in the enlarged view: hit circle and kiai flash with the tint left white, approach circle (its own or following a gradient combo colour), slider ball (also animated and tinted with the combo colour), and the cursor blending to its pressed gradient and back. Going back to a fixed colour and a pooled circle whose combo colour is fixed drop the gradient, and a beatmap's own colour wins over a gradient.
- The shader was compiled and drawn once in a real window (Direct3D 11, Windows) by a throwaway test with its own storage, not kept: a turning conic, a 45° linear and a radial gradient looked as expected.

Nathan validated part 2 on 2026-12-05 and moved on to part 2b. His first look in game: the gradient shader draws correctly. On old-style spinners only the background image takes the colour, as designed (the other spinner images keep the skin's colours).

Not confirmed: the look of each gradient type on each element, rotation during real play, the old-style spinner background (no automated test reaches it), other renderers (Vulkan, OpenGL), and the cost of many turning gradients on a dense map.

## Skin Workshop colours, part 1 — 2026-12-05

Checked on the `feat/skin-workshop-retouches` branch (latest code commit `e006de09f9`, plus the Simulate tests committed with this section):

- `Verify.ps1`: "Verified: build and offline checks."
- Automated tests: 232 workshop, library, retouch, skin reader, colour and hit object accent colour tests in `osu.Game.Tests` and 38 cursor tests in `osu.Game.Rulesets.Osu.Tests` pass (`LiveBeatmapSwitchReplacesPlayback` left out as before). The osu!standard Slider, HitCircle, Approach and LegacySkin tests have the same 57 failures as before this part.
- The tests cover reading and writing each kind of colour (a fixed colour stays a hex string), old retouch files with an unreadable combo colour, the limits of each source, progression on a one-object map, the miss count, the resolver's answers, each element following a dynamic colour in the enlarged view (combo colour, approach circle, cursor at rest and pressed, trail, slider track, border and ball), going back to a fixed colour, the picker's kinds, types per element, stop and limit bounds, combo colours each with a kind, and **Simulate** (shown only with a dynamic colour, driving the colours, 0 leaving the real sources, kept across a skin rebuild). A review of the branch led to two fixes, each with its test: a dynamic retouch no longer takes over from a beatmap's own combo, slider or spinner colours, and test skins without retouches answer no retouched colour. Slider heads, tails and arrows share their slider's combo index, so they follow its colour (pinned by a test). Each new element test was seen failing with the colour tracking disabled.
- Added after Nathan's first look: clicking or changing a dynamic colour's stop moves **Simulate** to it, and at 0 the enlarged view shows the first shade instead of its still frame's own progression. Checked by `PickingAColourShowsIt` and `EnlargedViewFollowsSimulateAtZero` (seen failing without each change), and the workshop suite now passes 234 tests.
- Also added: the hovered cursor view presses with the osu! gameplay keys set in the settings (read without being taken, so the workshop's shortcuts still work); a mouse click already pressed it through the game's own input. Checked by `CursorViewPressesWithGameplayKeys` (seen failing without the key reading); the workshop suite passes 235 tests and the 38 osu! cursor tests pass. Keys changed in the settings while the cursor view is shown apply the next time it is shown.

Not confirmed: anything in game, which is Nathan's check for this part: the picker's look, each source on each element during real play (including replays), the spinner background (only drawn by old-style Legacy spinners, which the classic skin does not use, so no automated test reaches it), and the cost of dynamic colours on a long, dense map.

## Skin Workshop library and new retouches — 2026-12-05

Checked on the `feat/skin-workshop-retouches` branch (latest code commit `bffe1b4601`):

- `Bootstrap.ps1` and `Verify.ps1`: "Verified: build and offline checks."
- Automated tests: 181 workshop, library, retouch and skin reader tests in `osu.Game.Tests` and 38 cursor tests in `osu.Game.Rulesets.Osu.Tests` pass (`TestSceneWorkshopPreview.LiveBeatmapSwitchReplacesPlayback`, which fails about one run in five, was left out). On `01d32902df`, the osu!standard Slider, HitCircle, Approach and LegacySkin tests had 57 failures, the same ones as without that commit.
- The tests cover which skins the library offers for an element, reading a skin's element without filling missing parts from the classic skin, placing an element (copies only, glyph prefixes, animations), tabs, search, the edited skin's mark, Tab from the library and the search field, the sound tile menu, and the new retouches: approach circle colour and size, slider border width, cursor pressed size (also on a skin without CursorExpand), trail re-enabled after being turned off, trail density, width and limits.
- Nathan used the library and the new settings in game with his installed skins and approved them on 2026-12-05.

Not confirmed: the sound heard when hovering a sound set; the approach circle colour on skins with numbered approach circles (`approachcircle1`…); a long and dense trail reaching its 2048 parts; that placing an element leaves a linked osu!lazer folder's files unchanged.

## Skin Workshop retouches — 2026-12-04

Checked on the `feat/skin-workshop-retouches` branch (latest code commit `23fcbc72e1`):

- `Bootstrap.ps1` and `Verify.ps1`: "Verified: build and offline checks."
- Automated tests: 90 retouch and workshop tests in `osu.Game.Tests` and 18 retouch tests in `osu.Game.Rulesets.Osu.Tests` pass. `TestSceneWorkshopPreview.LiveBeatmapSwitchReplacesPlayback` fails about one run in five, also on the branch base before the workshop; it passed on the rerun.
- The tests cover the retouch layer and its storage, beatmap priority, cursor and trail retouches, Legacy toggles, imports, sizes that leave hit areas unchanged and keep circles centred on them, and the workshop screen and its enlarged views.
- Nathan used the workshop in game during development and approved step 1 on 2026-12-04.

Not confirmed: that a linked osu!lazer folder's skin files and hashes stay unchanged after saving retouches, and that osu!lazer then still shows the original skin; Argon in game; the native file window on Linux (macOS falls back to the in-game file browser).

## 0.6.0 and 0.5.1 — status

Measured or tested for 0.6.0:

- **Max PP precalculation.** On a library of about 8,500 osu!standard difficulties (i7-14700KF), the automatic precalculation went from about 14 minutes to about 20 seconds, and the full grid (307,296 variants) completed in about 53 seconds, with unchanged values.
- **Managed Windows updates.** A disposable 0.5.1 installation upgraded to 0.5.2 from a local feed using test signatures. Production signing and an upgrade from the public release feed have not been tested, and no managed installer has been published.

Not yet confirmed in game, or only partly:

- Sudden Death, Perfect Death and Speedrun profiles, profile mod rules and auto-switch rules, and the migration of existing profiles.
- Playing through the play queue, and the redesigned queue panel.
- The hinai mirror and automatic catalogue fallback when Torii is unavailable.
- Channel mutes in the volume overlay, in gameplay and in the editor.
- The Compose mod preview, collection folders, and the frame profiler's continuous recordings.
- The Linux and macOS packages, which are cross-published previews and are not launched on those systems.

The [network check](#network-check-scope) below predates the beatmap catalogue, the hinai mirror, BoBERT links and the updater. It describes the offline foundation, not the current network behaviour, which is documented in [GUIDE.md](GUIDE.md#online-and-offline-behaviour).

## Earlier user feedback

The user reported that all four modes, score separation by profile, and the star counter worked. This feedback predates moving profiles to the top bar and the counter into the skin editor; those changes still need manual verification. Compatibility of new mods, scores, and replays with other clients also remains to be checked.

On October 29, 2026, the user reported an incorrect profile interface and a failure to load statistics in build 0.2.1. Logs identified an unsupported Realm query; the fix and new interface still need in-game verification.

## Historical foundation validation

Validation was performed on October 26, 2026, against the then-isolated foundation; it does not cover the later restoration of osu!lazer folder linking or osu!stable detection. Results and captures remain in `.cache/verification-a8060692388f42d5bfe881ef0798c8ec`. Reports distinguish the reference build, targeted checks, rendered gameplay, and restart. The user confirmed that startup worked.

## Checks

- Release build of Torii before modification, followed by launch in a separate verification host. The already-open Torii installation was not controlled.
- Targeted checks: token clearing, no connection or authentication, single request rejection, no HTTP transport creation, no real-time connection, synchronous/asynchronous HTTP blocking, and preservation of Torii skin component identifiers.
- The communication detector is checked in a separate process with a probe request to `127.0.0.1:9`. This request belongs only to the detector check, not to the shipped client.
- Gameplay flow: import a synthetic map and skin, select a map, play Solo with NF and no artificial inputs, save a score and replay, export/import OSR, watch the replay, and open the map and skin editors.
- Score and replay data persistence was checked in a second process. That second scenario closed through the normal exit flow before automated playback attestation; playback after restart still needs confirmation in use.
- Actual rendered captures were inspected separately from functional assertions.
- The full flow completed in 48 seconds with 11 checks passing. Watching the replay in the same session is verified.
- Adaptations were successfully applied to a clean copy of the pinned Torii commit; no legacy publishing workflow remained active.

## Network check scope

`NetworkAudit` records .NET HTTP request start, DNS resolution, and socket connect/accept events. Reports include the process ID and event counts. This is not a capture of every system packet or general proof about all third-party native code.

The full flow recorded zero .NET network events. `tools/Measure-ClientNetwork.ps1` also observed the process and its children: no TCP/UDP sockets were seen (25 observations in the first controlled flow, then 5 during restart; the only observed child was `conhost.exe`). Windows polling may miss a brief connection between samples.

The client blocks framework requests before transport, does not instantiate an authenticated API provider, and disables known external integrations. The check does not rely on firewall rules. Offline operation describes the running client; compiling and retrieving dependencies use the Internet.

`Verify.ps1` builds and runs checks without opening the game. Graphical scenarios are available explicitly with `-IncludeGameScenarios`. No new graphical launch is required to build or create the ZIP.

## Known limitations

- Torii identity remains visible and executables keep their Torii names while Ritsu transitions from Torii.
- This historical validation does not cover Modosu tools added later. Tournaments and the new visual editor are not included.
- The automated flow validates the local pipeline with NF and misses; it is not a latency benchmark or skill test.
- The pinned base emits inherited build and dependency warnings. This milestone is not a general security certification.
- Interactive control was stopped with Escape after the reference launch. Later checks use automated scenarios and engine captures without window control.


## Decoy performance measurements — 2026-11-18

Measured a perfect play on the publicly available [shiho - ODDS & ENDS [Illumination]](https://osu.ppy.sh/beatmapsets/2203727#osu/4664676), at 192 BPM, using the locally decoded `.osu` file with SHA-256 `7f0ab67f59429e67a6f6b1f42e1a2534a776c0311effb2fcda3bb1682cbff790`. The beatmap file is not included in this repository. Ritsu calculated 467.534 PP and 6.7724 stars without Decoy Circles.

| Minimum interval | Decoys | Real Fake PP | Grayscale PP |
| --- | ---: | ---: | ---: |
| 2 beats | 246 | 554.010 | 510.772 |
| 4 beats | 166 | 550.986 | 509.260 |
| 8 beats | 99 | 545.325 | 506.429 |
| 16 beats | 54 | 535.768 | 501.651 |
| 32 beats | 30 | 523.638 | 495.586 |

At the default 8 beats, Real Fake adds 16.639% over the no-mod perfect estimate. Changing to 2 beats adds 147 decoys but only 8.685 PP because the current count-based bonus saturates. Grayscale uses half the bonus. At 2 beats, reducing minimum note spacing from half to a quarter beat increases the count from 246 to 275 and the Real Fake estimate from 554.010 to 554.701 PP. These are calculator outputs, not measurements of human difficulty or a justification for a particular rebalance. Reproduce locally with `dotnet run --project tools/Ritsu.Validation -- --measure-decoys <path-to-osu-file>`; it reads only the supplied map and does not access the network.

## Repeated profile score saves — 2026-11-18

An isolated Windows test saved 100 scores and read profile statistics and map ranks after each save, with four forced garbage collections, then reloaded the profile metadata successfully. It does not exercise gameplay, native audio or the Linux renderer and does not reproduce or resolve the reported Linux SIGSEGV.

## Editor selection safety — 2026-11-18

Two headless regression cases reproduced exceptions when selected circle and slider blueprints had no drawable. After applying the relevant upstream guards, those cases and the existing circle, slider and slider-control selection tests passed (29 tests). This does not verify every editor interaction or Aspire map.

## Decoy marker rendering — 2026-11-18

Headless gameplay tests checked the actual Argon and classic skin drawables for an empty marker, numbers 0, 7 and 99, and the corresponding cross visibility. The tests also exercised decoy judgements and half-beat patterns at 300 and 400 BPM. An additional 35-test run covered the configurable quarter-beat placement and its serialization, including gameplay at 300 and 400 BPM. Visual confirmation in the desktop client and the reported maps remain open.

## Offline catalogue and replay import — 2026-11-18

Seven targeted tests passed: catalogue search and media do not reach an injected HTTP transport; downloads are rejected through both offline API and direct entry; the catalogue displays its offline notice; and synthetic FSA, SA and RandomV2 replays retain their settings after import. Additional headless tests generated FSA, SA, RandomV2, No Sliding and Circle Generation replays using Ritsu transformations, imported them and played each to completion with maximum combo and no downgraded primary or tick judgements. `Ritsu.Validation --catalogue-checks` passed without HTTP transport, and `--checks` reported no HTTP, socket or DNS attempt during its rejected operations. These checks do not attest compatibility with an actual MOsu replay or another client. These transport rejection checks are historical. The Torii catalogue was subsequently restored and its unauthenticated cursor and media controls passed on an injected transport. This does not cover extended live pagination.

## Optional Torii catalogue — 2026-11-04

Debug compilation, Bootstrap, catalogue transport checks and existing offline checks passed. An isolated game session displayed live catalogue covers, loaded and played a native audio preview, and downloaded and imported Kenji Ninuma - DISCO★PRINCE through Torii into a separate test library. This does not attest playback of every provider's preview or compatibility with every archive. Torii-exclusive maps without a preview URL have no audio-preview button. The catalogue intentionally uses the network; the offline checks concern the other disabled online services and local-play path.


## Catalogue layout and details — 2026-11-04

An isolated game session verified centred and enlarged cards, context-menu entries for osu! and Torii links, loading of the native detail page from Torii, selection of a valid ruleset and difficulty, and both native download variants on a beatmap with video. This check verified the two choices in the UI; it did not download both variants of that video map. Existing download/import validation is recorded above.

## Library and everyday play — 2026-11-08

- The Windows desktop client built successfully and Bootstrap checked the bundled client and pinned framework and resources revisions.
- 50 targeted tests passed. Coverage includes keyboard completion in both Song Select layouts, restoring a pinned search in one update, native collection removal and undo, smart collections based on the active profile's local week, private data persistence, queue selection, session preset restoration, replay seeking, and applying target BPM using a selected timing section.
- The graphical smoke and restart scenarios passed in portable local storage and in a separate linked test directory. Each run imported the test map and skin, recorded a solo score, exported and re-imported its OSR, and opened the replay. Replay playback was verified again after restarting each instance. The audit recorded no HTTP, DNS or socket events in the game scenarios. The linked scenario uses a test directory through the shared storage path.
- The broader filter tests reported one failure on the existing status range assertion for `status>=r`. The assertion expects four statuses and receives five, including Torii's extra ranked status.

Run the local graphical scenario with `.\Verify.ps1 -IncludeGameScenarios`. Add `-LinkedLibrary` to use the linked test directory.

## Beatmap variants — 2026-11-08

- Targeted `ModosuSpacingTest` checks passed for selective No Sliding, settings round-trip and legacy defaults, as well as a capped jump followed by a rapid sequence. A rapid sequence is detected as at least three consecutive circles at intervals no longer than half a beat; this heuristic and edge clamping need gameplay validation on real charts.
- These automated checks do not validate replay playback, compatibility with other clients, or behavior in a linked library for the new variant settings.
- RandomV2 tests checked seeded pattern selection and settings round-trip, stable timings and phrase endpoints, and bounded exit distances at two note densities. The visual test checked that Custom angle reveals the multi-select control, two selections can be toggled together, and resetting clears the mask. Gameplay and replay playback of patterned maps remain to be tested.
- The RandomV2 angle and pattern controls were checked together. The UI test selected Octagon and Ladder, verified that the base angle was hidden, and restored the previous 90-degree setting by clearing the selection. Targeted generation tests confirmed the octagon turns and settings round-trip.

## RandomV2 and osu!standard variants — 2026-11-08

- Bootstrap checked the synchronized client patch and the Windows desktop client compiled. The 35 targeted tests passed. Coverage includes seed retry and isolation from Song Select, preview-to-solo position equality, the RandomV2 pattern settings UI, and OSR round trips with no transformation version and with versions 1 and 2. An unsupported version is rejected. A native chart was checked for mutations while applying Swing to its playable copy.
- The five conversion mods passed targeted generation checks. Gameplay test scenes checked Decoy Circles with Autoplay and a clicked decoy, and Directional Flicks with a recovered entry and an expired hit window.
- `Verify.ps1 -IncludeGameScenarios` passed with isolated local storage and a separate linked test library. The scenario saved a RandomV2 v2 score, exported and re-imported its OSR, and reconstructed the same playable positions from the saved replay both before and after restarting. The scenario used a fixture with No Fail and no synthetic gameplay input. The audit recorded no HTTP, DNS or socket attempts in the game scenarios.
- Playability on real charts and cross-client compatibility with Torii and osu!lazer remain checks for promotion to `main`.
- 2026-11-09: 14 variant tests and the mod selection UI test passed. A variant with only a hidden setting keeps the customisation panel closed. Swing and Reversed Sliders produced the same chart in both orders. Bootstrap and the desktop build passed after synchronising the client patch.
- On 2026-11-09, 17 variant tests and the mod settings UI test passed. Coverage includes decoy interval and appearance settings, both styles in judgement scenes, and the hidden Phrase Mirror identifier in legacy mod settings. Bootstrap and the desktop build passed.
- On 2026-11-09, 35 osu!standard tests and the mod selection UI test passed after recategorisation. Half Read changed AR 9 to 4.5 on the playable chart and preserved OD. Tests checked the retired mod identifiers, new categories, origin badges and icon coverage for selectable osu!standard mods. Bootstrap and the desktop build passed with the bundled icon assets.
- On 2026-11-09, 16 variant tests and the mod selection UI test passed with One Eye. Hard Rock and Difficulty Adjust produced the same final AR in both mod orders, in Song Select and on the playable chart. The previous HFR identifier remains readable. Bootstrap and the desktop build passed.
- On 2026-11-09, 10 targeted tests passed. Decoy Circles loaded with the Classic skin and applied one miss on a decoy hit. An untouched decoy remained neutral. Directional Flicks remained visible in search and could not be activated by click, Enter or Select All. Bootstrap and the Windows desktop build passed.
- On 2026-11-09, 27 targeted variant tests passed. Coverage includes both decoy appearances across Argon and Classic, hidden judgement feedback on ignored decoys, and star and PP calculations with zero, five or twenty decoys. Bootstrap and the Windows desktop build passed. The custom skin in the screenshot was not tested in a manual run.

## Stable beatmap list and stable screen retouches (part 2e) — 2026-12-13

Nathan validated the stable beatmap list, the stable bottom bar's profile card and mode button, and the footer image fix in game on 2026-12-13, at commit `ff45986398` of `feat/skin-workshop-retouches`, with one legacy skin.

- Automated tests in `osu.Game.Tests`: the carousel and stable panel tests pass (58 with the Play menu workshop tests). In the last run of the footer, Song Select and leaderboard tests, 67 of 68 passed; `TestLocalStatusChangesWithProfile` fails there as it did before this work.
- Not covered: other skins, the stable movement setting's feel, and the full test suite, which does not run to its end. No test checks that the footer image is drawn once.

## Features validated in game — 2026-12-13

Nathan validated in game, on `feat/skin-workshop-retouches`: the change of name to Ritsu, Twitch requests, **Keep AR and OD**, **Exact colour**, mods kept in collections, attempt counting, the accent hue settings and score simulation.

- Not covered by this validation: other platforms than Windows x64, replays or scores read by another client, and updating from an installation with `torii.exe`, which is known not to work.

## Interface background — 2026-12-13

Nathan validated in game that the interfaces follow the menu's background and the **Interface background** setting. Not covered: every background source and picture, and other platforms than Windows x64.
