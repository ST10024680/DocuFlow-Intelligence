# QA Hotfix Notes - 2026-07-06l

Focused fixes based on the latest Dashboard/Feedback issues:

## Dashboard profile dropdown
- Reworked the Dashboard profile menu so it renders as a fixed body-level portal when opened.
- This prevents the dropdown from being hidden behind the Dashboard Analysis Results panel.
- Kept the profile icon hidden on smaller/mobile widths so the burger menu remains the mobile navigation path.
- Removed the older dashboard profile click handler that conflicted with the newer navbar script.

## Feedback result animations
- Re-added stronger inline Feedback Result card appear animations.
- Re-added score-bar and score-number animation on hover/focus/touch.
- Scores now reset and animate again when hovering the score section instead of auto-finishing immediately before the user sees it.
- Confirmed the Feedback page submit/loading script no longer has duplicate `feedbackButton` declarations.

## Multi-document feedback queue
- Changed Feedback multi-upload tracking so the current document index is the source of truth.
- Text matching is now only a fallback because two PDFs can extract the same/similar text.
- Fixed the result page state so document 3 no longer gets displayed as completed document 2 of 3.
- Expected flow: document 1 -> document 2 -> document 3 -> All documents completed.

## Testing note
- Full .NET build was not available in this environment because the .NET SDK is not installed here.
- JavaScript syntax was checked for the new dashboard navbar/profile script and score animation snippet.
