---
name: ritsu-ui
description: Design and implement Ritsu desktop screens, overlays and controls using the existing osu!framework components and Ritsu visual conventions. Use for UI changes in the game client.
---

- Read [the Ritsu UI guide](references/ui-guide.md) and inspect the closest working screen before editing.
- Design around the player’s next action. Keep map identity, selected mode and mods, and the important result visible in that order when they are relevant.
- Preserve keyboard focus, Escape behavior and existing command entry points. Verify narrow windows and loading, error and empty states.
- Review the result in game where possible. Treat new visual conventions as proposals until Nathan validates them. After his validation, add the reusable decision and its example to the guide.
- Approved reference for settings: see "Approved: settings" in the guide. Reuse its heading levels, danger zones, dependent settings and system file windows.
- Approved reference: the score simulation screen (see "Approved: score simulation" in the guide). Reuse its Modern V2 structure, parallelogram inputs, footer modules and shortcut rules before inventing a new layout.
- Approved reference for lists of difficulties: the play queue and Manage collections (see "Approved: list panels" in the guide). Reuse their colours, row layout, text actions, double-click rename, drag and drop and right-click menus.
- Approved reference for editors of gameplay visuals: the Skin Workshop (see "Approved: Skin Workshop" in the guide). Reuse its three columns, the enlarged element view above the settings and its footer actions.
