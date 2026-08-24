# QA hotfix 2026-07-06i

Focused fixes based on the latest dashboard/mobile feedback.

## Dashboard navbar and mobile menu

- Restored the dashboard navbar layout so it behaves closer to the original project.
- Desktop dashboard navbar keeps normal nav links and profile dropdown.
- Smaller dashboard screens now use the burger menu only.
- The profile icon is hidden on smaller screens and its links are shown inside the burger menu instead.
- The mobile burger menu opens as a full-width rounded dropdown under the navbar instead of a narrow floating panel.
- The burger icon stays fixed in the top-right of the navbar when the menu is open.

## Dashboard scrolling

- Restored internal scrolling on the dashboard panels for desktop.
- On smaller screens, dashboard panels stack naturally and the page scrolls again so the Analyze Document button is reachable.
- The right analysis panel footer stays accessible on small screens.

## Multi-document feedback sequence

- Feedback and FeedbackResult now send no-cache headers to stop browser history/autofill from restoring an older document string.
- Feedback queue tracking now prioritizes the numeric batch index over upload-id matching.
- This should prevent document 2 from reposting when moving to document 3.

## Notes

- Spotlight changes from the previous version were kept.
- Chat multi-upload was left mostly unchanged because it was reported as working.
