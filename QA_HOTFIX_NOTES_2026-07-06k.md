# QA Hotfix Notes - 2026-07-06k

Focused fixes based on latest dashboard/mobile feedback.

## Dashboard mobile navbar
- Removed the fixed mobile dashboard navbar height/spacing overrides.
- Mobile dashboard header/navbar now auto-sizes in normal page flow.
- Burger toggle returns to the right side of the navbar.
- Mobile dropdown uses the refined dark/navy Ricoh gradient instead of the old red block.
- Mobile dropdown opens in front of the dashboard cards instead of behind Recent Files/Analysis Results.
- Dashboard page stacks naturally on smaller screens so the user can scroll down to Analyze Document.

## Dashboard desktop profile dropdown
- Increased the desktop profile dropdown layer above dashboard panels.
- Ensured the dropdown is absolute below the profile icon and in front of Analysis Results.

## Feedback multi-upload repeat
- Feedback submit now matches the actual posted document text before trusting stale hidden/session indexes.
- Feedback result page also matches the source document text first, so the next button should progress 1 -> 2 -> 3 and then finish.
- This targets the issue where document 2 repeated and the result page still said “Go to document 2 of 3”.

## Notes
- Spotlight changes from previous hotfix are unchanged.
- Chat multi-upload flow was not changed because it was reported as working.
