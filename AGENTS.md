# Ritsu project instructions

- Follow [ROADMAP.md](ROADMAP.md): Ritsu is a locally playable Torii client with local scores and an unauthenticated Torii beatmap catalogue. What has shipped is listed under "Shipped foundations"; later steps remain planned and must not be described as implemented. Keep the roadmap in step with the code when a feature ships or is removed.
- Preserve Torii's local features, including osu!lazer folder detection and linking, and local imports. Linking uses the shared data directly; do not require copying or isolated storage. Local storage remains an option.
- Integrate Modosu mods into the existing shared ruleset list; do not create a separate ruleset to isolate them. Scores and replays use the current shared behavior. Compatibility with other clients will be checked by the user after integration and must not be described as verified before that check.
- Support multiple local profiles with configurable PP estimates and, later, coexistence with an account and leaderboards on a private server. Ritsu profiles start from scratch: do not import or automatically associate existing Modosu scores. Use a stable internal ID for new profiles.
- Operations on a linked folder can change data in the original installation. Preserve the user's explicit choice, explain the shared data, and avoid automatic migrations or deletions.
- Keep authentication, score submission, telemetry, and unrelated server integrations disabled. Allow unauthenticated Torii catalogue searches, media and beatmap downloads, BoBERT recommendations opened in the system browser on user action, and signed Ritsu updates from the official Ritsu GitHub Releases feed on supported installations. Local scores may coexist with a future private server.
- `client/` is Ritsu's fork of the Torii client and is edited directly; there are no client patches. `dependencies.json` records the Torii revision it is based on. Framework changes must be reflected in `patches/framework-offline.patch`. Check changes with `Bootstrap.ps1` and appropriate validations.
- Document behavior and limitations that have actually been verified; distinguish historical validation from new changes. Preserve credits and licenses from the original projects.

- For game UI changes, use the [Ritsu UI skill](skills/ritsu-ui/SKILL.md). When Nathan validates a UI design, update the skill or its guide with the reusable decisions and approved examples.
- For changelogs, version changes, and release notes, use the [changelog-versioning skill](skills/changelog-versioning/SKILL.md).
