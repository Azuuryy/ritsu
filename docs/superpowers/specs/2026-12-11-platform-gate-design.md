# Platform and renderer gate: spec (Task 5)

Inventory behind this spec: `2026-12-11-platform-gate-inventory.md` (read-only, 2026-12-11, nothing was built or run for it).

## Rule (Nathan, 2026-12-11)
Every Ritsu feature must work on Windows, macOS and Linux, on x64 and arm64, on every renderer the framework offers. Exceptions are explicit: tests, debug tools, WIP/Alpha features, and possibly shaders.

## Decision (Nathan, 2026-12-12)
This is about features more than packaging: a released feature must be able to work, in theory, on every OS, and must not be OS-specific. Nathan has no other OS to test on, so such targets stay "portable by reading", never "verified".

## What "verified" means
A feature is **verified on a target** only when someone ran it there and the result is written in the repo (CHANGELOG or a release checklist entry with the date, OS, architecture and renderer). Code that merely compiles or has no OS check is **portable by reading**, never "verified". Docs must keep the two words apart.

## Exempt categories (to be listed in the release checklist, with a reason each)
- Tests and test scenes.
- Debug and Developer settings (for example the frame profiler).
- Features labelled WIP or Alpha in the UI.
- Shaders: to be decided in Task 13 (renderer-independent shaders). Until then a shader feature is "unknown" on every renderer except the one that was looked at.

## Today (verified by reading the repo, 2026-12-11)
- Ritsu's own scripts (Build, Pipeline, Verify, Package-WindowsUpdate) target Windows x64 only. `Package.ps1` lists four runtime identifiers (win-x64, linux-x64, osx-x64, osx-arm64) and says only Windows is validated. No win-arm64 or linux-arm64 target exists. All client workflows are disabled; the only active one is a Discord notifier.
- The managed updater (`RitsuWindowsUpdateManager`) serves Windows x64 only. `RitsuOffline.Enabled` is a constant `true`, so the older Torii feed and the macOS curl-to-bash path in `VelopackUpdateManager` are unreachable; they must stay unreachable (AGENTS.md).
- The max-PP worker (`--ritsu-pp-worker`, server GC) has no OS guard on its launch path; only its power-throttling call is Windows-only.
- The frame profiler is gated to Windows (committed) and, in an uncommitted change, Linux; macOS is excluded. Linux support is unverified.
- A Linux crash is documented as open (CHANGELOG, ROADMAP).
- Nothing in the repo records a verification on macOS, Linux or arm64. Only Windows x64 is exercised locally.

## Decisions for Nathan (proposals, to confirm)
1. **How to verify:** manual release checklist run on Nathan's devices at first (cheap, honest), CI runners per OS and architecture later, once a Ritsu build exists for each. Proposal: manual checklist now.
2. **Packaging targets:** add win-arm64, linux-arm64 and osx builds to the scripts only after the checklist exists, not before.
3. **Docs wording:** README and ROADMAP say "Windows x64 verified" until a row exists for another target.

## Work this spec creates (not started)
- A `docs`/`skills/changelog-versioning` checklist table: target x feature, status (verified, portable by reading, unknown, exempt), date. Written after Nathan's review.
- A test that fails when a Windows-only API (`OperatingSystem.IsWindows()` branch, P/Invoke) is added outside an allow-listed file, so new platform-specific code is a conscious decision.
- Follow-ups listed in the inventory marked `unknown` (HardwareFingerprint, Process.Start sites, Mapperatorinator guards).
