# Skin Workshop, step 1: per-skin retouches

Status: design, not implemented. Date: 2026-12-03.

## Intent

The current skin editor only places HUD components. Players cannot change how a skin looks or sounds in gameplay from inside the game: combo colours, the cursor and its trail, hit sounds, or which skin elements are shown. Nathan wants Ritsu to grow a real skin creation hub, the **Skin Workshop** (« Atelier de skin »). Step 1 lays its foundation: a Ritsu-only layer of **retouches** applied on top of any skin, edited in a full-screen workshop with a live gameplay preview.

Skins themselves stay portable. Retouches are Ritsu's own data, read only by Ritsu.

## The wider project (context, not in scope)

The Skin Workshop is planned in five steps, in this order. Only step 1 is designed here; each later step gets its own design.

1. **Foundation and gameplay retouches** (this document).
2. **Component library**, in the spirit of Geometry Dash collections: a global store (`ritsu/library/`) of elements copied from any skin or imported (images, sounds), reusable in retouches.
3. **Skin creation**: new Legacy skins (skin.ini, images, sounds, `.osk` export, playable everywhere), then "pure code" skins whose hit circles, sliders and spinners are described by a recipe of layered operations (fill, border, ring, glow, number...) edited on a live preview, rendered by one generic renderer, and exportable to a Legacy skin by baking the recipe into images. Editing a skin's own information (name, author) also waits for this step, since it writes the skin itself; retouches never do (decided 2026-12-04).
4. **Customisable interfaces**, screen by screen, with layers and several saved versions per interface, chosen apart from the skin. A setting under User Interface → General, "Skin interfaces override the current interface when they exist", lets stable skins that already restyle screens take over.
5. **Added elements**: icons, effects and HUD elements placed in the step 4 layers.

All of it lives in the Ritsu client (`client/`), in its own module, with no separate repository and no patch for other clients.

## Goals

- Retouch any installed skin without changing its files.
- Live preview of every retouch in a real gameplay excerpt.
- Make every changed value visible, resettable, and comparable with the original.
- Lay down the storage format and lookup layer that steps 2 to 5 build on.

## Non-goals

- Painting or editing image pixels. Retouches override values (colour, size, on/off) and point to imported files.
- Slider and spinner colours and element toggles on Argon and Triangles (later).
- The component library, skin creation, interface customisation and added elements (steps 2 to 5).
- Retouches for the Triangles style's new cursor properties (later).
- Rulesets other than osu!standard for cursor, slider and spinner retouches. Combo colours and sample replacement go through shared lookups and may work elsewhere, but are only required and checked for osu!standard.
- Compatibility of retouches with other clients. Lazer, Torii and stable see the original skin.

## Anti-goals (failure even if it works)

- Writing into a skin's folder or files, or into the realm. With a linked osu!lazer folder that would change the user's original installation, and a realm schema change (currently version 52) would stop lazer from opening its own database.
- Any automatic migration or deletion of skin data.
- Retouches overriding a beatmap's own colours or samples while "Beatmap colours" / "Beatmap skins" are enabled.
- A screen that only works at one window size.

## Constraints

- AGENTS.md: edit `client/` directly; preserve linked-folder behaviour; avoid automatic migrations; document only verified behaviour; keep ROADMAP.md in step (add the Skin Workshop as planned, step 1 as shipped only once it is).
- UI follows the Ritsu UI skill (`skills/ritsu-ui/`): Ritsu list-panel colours (`RitsuCollectionStyle`), sheared headers, pink as the single accent, footer modules for actions, `DrawSizePreservingFillContainer` for scaling, Escape and keyboard focus preserved. The workshop layout is a proposal until Nathan validates it in game; then record it in the UI guide.
- Ritsu already stores its own data under `ritsu/*.json` (profiles, tags, search history) to keep shared data untouched. Follow that pattern.

## Approaches considered

Where the code lives:

- **A. In the Ritsu client, in a self-contained module (chosen).** Most of the work (lookups, cursor code, screen hooks) must live in `osu.Game` anyway. Matches AGENTS.md. A clean boundary keeps a later extraction possible.
- B. Separate repository with a reusable core and a patch per client. Patches against lazer/Torii would break on every upstream release and hold most of the code; nobody else needs it yet.
- C. A standalone app outside the game. Loses the live in-game preview, which is the point.

Where retouches are edited:

- **A. A full-screen Skin Workshop (chosen).** Categories left, live preview centre, settings right; later steps become tabs of the same screen.
- B. A "Retouches" tab in the existing skin editor. Quick, but narrow and built for HUD placement; too small for steps 3 to 5.
- C. A section in Settings › Skin with a thumbnail preview. Lightest, but the preview is tiny and it does not scale to a workshop.

Mockup reviewed in brainstorming: `.superpowers/brainstorm/752-1796331044/content/retouches-layout.html` (option A).

## Design (decided)

### Retouch layer

- A Ritsu retouch layer sits in front of the user's current skin. When the game looks something up, it answers if a retouch exists and otherwise passes the lookup to the skin unchanged.
- Two kinds of retouches:
  1. **Existing lookups**, handled once in the layer for every skin style: combo colours (`SkinComboColourLookup`), osu! skin colours (`OsuSkinColour`: slider track, border, ball), textures and samples (replacement files), and element toggles.
  2. **New lookups** that no skin answers today: cursor tint, cursor colour while pressed, cursor size, trail enabled, trail length, trail colour. They are defined once in the Ritsu module. `LegacyCursor`, `LegacyCursorTrail`, `ArgonCursor` and `ArgonCursorTrail` are changed to ask for them and keep their current behaviour when no answer comes back.
- Supported skin styles:
  - Cursor retouches (new lookups): Legacy (all imported skins) and Argon.
  - Slider and spinner colours and element toggles: Legacy only in step 1 (decided by Nathan). Argon's slider, approach-circle and kiai pieces do not read these lookups today; wiring them is deferred to a later step together with Triangles.
  - Combo colours and sample replacement: every style, since all of them already ask for these.
  - Image replacement: Legacy only. Argon and Triangles draw hit objects and the cursor in code and never ask for those images (found while planning).
  - The workshop hides any control that does not apply to the selected skin's style.
- Beatmap priority is unchanged. Beatmap colours and samples still win when "Beatmap colours" / "Beatmap skins" are enabled; retouches replace the skin, not the beatmap. (`RulesetSkinProvidingContainer` already places the beatmap skin in front of the user skin; the retouch layer wraps the user skin, behind the beatmap.)

### Retouches in step 1

- **Colours**: combo colours; slider body, border and ball (Legacy); spinner background (Legacy, `OsuSkinColour.SpinnerBackground`).
- **Cursor**: tint, colour while pressed, size; trail on/off, length, colour. Size multiplies the existing `OsuSetting.GameplayCursorSize` (and auto cursor size) rather than replacing it *(builder-check call)*.
- **Images** (decided by Nathan): each element (hit circle, overlay, approach circle, slider ball, cursor, trail, spinner parts…) can take an imported image instead of the skin's, with preview and compare. The library of step 2 later becomes a richer source for these images.
- **Sounds**: replace samples with imported files. Scope *(builder-check call)*: hitnormal, whistle, finish and clap for the normal, soft and drum banks; slider tick and slide; spinner spin and bonus; combobreak. A beatmap's numbered variants (e.g. `normal-hitclap2`) fall back to the replacement of their base name when the beatmap does not supply them.
- **Toggles** (Legacy): hit circle numbers, approach circles, hit lighting, follow points, kiai flash.

### Storage

- Per skin, in `ritsu/skins/<skin ID>/`: a JSON file of retouches plus the imported files it refers to. `SkinInfo.ID` is a stable GUID.
- Shared by all local profiles: retouches belong to the skin, not to the profile.
- Never written to the skin's folder or the realm. Deleting a skin does not delete its retouches automatically.

### Skin Workshop screen

- Full screen, opened from Settings › Skin and from the current skin editor.
- Header: skin selector; tabs (only Retouches in step 1; later steps add theirs). The selector picks the skin being retouched; it does not change the player's current skin *(builder-check call)*. The preview therefore builds its own skin source for the selected skin.
- Unsaved edits reach only the preview. Real gameplay uses saved retouches. Leaving with unsaved edits (Escape or Back) asks whether to save or discard *(builder-check call)*.
- Left: categories (Circles, Sliders, Spinners, Cursor, Sounds, Elements). Centre: live autoplay gameplay preview with the current skin and retouches. Right: the selected category's settings.
- A pink marker on every value that differs from the skin. Actions: Reset, Compare with original (temporarily shows the skin without retouches), Save.

## Left to the builder

- The JSON schema of the retouch file and its versioning.
- Where the layer lives (settled while planning): retouches are attached to the `Skin` instance and consulted at the start of its own lookups, not as a separate source or wrapper. Legacy pieces such as `LegacyCursor` query the ruleset transformer directly, and several call sites unwrap `ISkinTransformer` one level, so a separate source would be bypassed and a wrapper would break type checks. The beatmap skin stays a separate provider in front, so beatmap priority holds. The preview uses its own skin instance with the draft retouches.
- The exact list of replaceable image elements, starting from those named above.
- How a disabled element is hidden. Returning nothing falls through to the next skin source (the default skin); hiding may need an explicit empty answer. Hit lighting is today a game setting (`OsuSetting.HitLighting`); the per-skin toggle must combine with it, not replace it.
- The preview beatmap and how the preview is driven (autoplay on a short bundled or generated map).
- Validation: unit tests for the layer and storage; visual tests for the workshop; a manual in-game check with a Legacy skin, Argon, and a linked lazer folder confirming the skin files are untouched.
