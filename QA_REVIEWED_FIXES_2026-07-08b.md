# QA reviewed fixes 2026-07-08b

This pass was made from `RicohAiDocumentPortal-QA-reviewed-2026-07-08.zip` and focuses only on the remaining reported items.

## Dashboard navbar/profile
- Added one final dashboard top-layer CSS block so the navbar remains clickable after scrolling.
- Forced the desktop profile menu into a fixed body-level portal above the right Analysis Results panel.
- Repositioned the profile menu on window/body scroll so it stays below the icon and in front of panels.

## Feedback animations
- Removed the later score replay logic that reset numbers/bars on click/touch.
- Restored the original score behavior: bars start at 0 and animate once on initial hover/focus/touch.
- Kept the feedback card appear animation without forcing score bars through the `scores-animated` class.

## Multi-document feedback
- Added a completed-document index in session so the result page displays the document that was just analyzed.
- The result page no longer infers the completed document from repeated/similar PDF text.
- The Feedback form now reasserts the server batch index/text immediately before submit.
- The Next button now uses the exact next index and does not rely on text matching.
