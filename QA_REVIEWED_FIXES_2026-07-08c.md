# QA Reviewed Fixes 2026-07-08c

Focused fixes based on latest dashboard/feedback testing:

## Dashboard navbar
- Replaced the final dashboard navbar behaviour with a sticky in-flow header instead of the previous fixed header layers.
- This prevents dashboard content/panels from scrolling over the navbar and blocking clicks.
- Added a final high-priority click/profile script that keeps the navbar interactive after page or panel scrolling.
- Profile dropdown is appended to the document body as a fixed portal and positioned from the profile icon so it should appear above Analysis Results.

## Feedback result animations
- Restored card appearing animation using inline transitions so older glow/card animations cannot override it.
- Restored score bar reveal by setting a CSS target width variable and applying a persistent `scores-animated` class.
- Score numbers now animate once on hover/focus/touch and should not keep restarting on click.

## Multi-document feedback
- Feedback POST no longer infers the completed document from text or filename.
- It trusts the server-provided `CurrentBatchIndex`, which prevents repeated/similar PDF content from making document 3/3 display as 2/3.
