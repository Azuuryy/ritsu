# Local profile banner (point 11)

## Intent
Each local profile can have its own image in the empty cover area at the top of its page, chosen from a file on the PC.

## Approaches
- A. Automatic centred fill: simplest, but cuts whatever is off-centre.
- B. Drag to reposition on the page.
- C. Crop window at import (move and zoom).

Nathan (2026-12-12): a **mix of B and C**, with the same hover tool as the profile picture: one framing mode on the page, used both at import and later.

## Design
- **Where:** the 250-high cover of `LocalProfileOverlay`. Without a banner, the gradient stays. The existing show/hide toggle also hides the banner and its tools.
- **Hover tool:** as on the picture: a dimmed layer with a camera icon. Click chooses a file. Right-click: "Change banner", and with a banner also "Reposition" and "Remove banner".
- **One framing mode, on the page** (Nathan, 2026-12-12, a mix of B and C; no separate window): choosing a file shows it in place, already in this mode; "Reposition" opens the same mode. Drag to move, a zoom slider and the wheel from 1x (fills the area) to 4x, "Cancel" and "Save" over the banner. Cancel restores what was there and leaves no file behind. Closing the page or switching profile cancels.
- **Framing model:** focal point (x, y from 0 to 1) and zoom. The image always fills the area, never leaving an empty edge. The area's width changes with the window, so the framing is kept around the focal point rather than baked into the file.
- **Storage:** a PNG copy in `ritsu/local-profiles/banners`, scaled down to fit 2560 x 1440. Never written to a linked folder or the realm. The original file is not touched. Replacing or removing deletes the old copy; deleting a profile deletes its banner; a cloned profile keeps it.
- **Formats:** PNG and JPG. No animated GIF. A file that cannot be read leaves the banner unchanged and logs an error, as for the picture.

## Non-goals
Animated banners, banners in the profile switcher or on the online profile page, sharing.

## Tests
Banner stored per profile; large image scaled down; framing clamped so no edge is empty, at several area widths; cancel keeps the old banner and leaves no file; remove and delete profile remove the file; missing file falls back to the gradient.
