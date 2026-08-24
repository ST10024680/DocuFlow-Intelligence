# QA Hotfix 2026-07-06g

This hotfix focuses on the issues that were still present after 2026-07-06f.

## Printer spotlight/card
- The printer login paper now adds body states while the login paper is visible.
- The spotlight is hidden while the printed login card is active/ready so it cannot show behind the username/password area.
- The iframe/login paper remains an opaque card surface.

## Dashboard navbar
- Replaced the repeated dashboard navbar fallback scripts with one deterministic handler.
- Added coordinate-based dashboard navbar click fallback so links/profile still work if a dashboard panel becomes the event target.
- Added inline navigation fallback for dashboard navbar links.
- Kept profile dropdown open/close state controlled from one final script.

## Feedback multi-upload repeat
- Feedback Next Document now posts the next target index directly.
- Feedback GET accepts the requested batch index/upload id and loads that exact queued document.
- Feedback POST now trusts the current posted document index first, then upload id/session.
- This avoids stale session/upload-id values causing Document 1 or 2 to repeat.

## Loading/result animations
- Re-added result card entrance animations.
- Re-added score number/bar animation behavior.
- Added hover and automatic score animation fallback.

## Build note
- Full .NET build could not be run in this environment because the .NET SDK is unavailable here.
- CSS brace balance was checked and the new navbar fallback script passes `node --check`.
