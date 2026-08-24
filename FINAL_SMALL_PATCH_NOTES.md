# Final Small Patch Notes

Base used: RicohAiDocumentPortal-small-changes-modelname-patch.zip

## UI fixes
- Fixed the pointer spotlight visibility by moving the glow layer above the page background and below page content.
- Login and printer pages now use a white pointer spotlight on the original dark background.
- Dashboard pointer spotlight now uses black in light mode and white in dark mode.
- Fixed profile dropdown readability by forcing dropdown text to remain white across themes/pages.
- Re-centered the mobile burger toggle inside its circular button.

## Multi-document workflow
- Added a `QueuedDocument` model for storing multiple dashboard uploads in server session.
- Added a dashboard batch store handler that saves multiple extracted documents to session and history.
- Dashboard Feedback/Chat navigation now sends all ready uploaded documents instead of only the active document.
- Feedback page loads the first queued document and displays a multi-document banner.
- Feedback result page now shows a bottom multi-document card with a Next document feedback button.
- Next document feedback keeps the user inside the feedback workflow instead of sending them back to Dashboard.
- Chat also supports queued dashboard documents with a Next document chat button.

## Notes
- The AI still processes one document at a time to reduce token-limit and loading issues.
- Multiple uploaded documents are queued in session and handled sequentially.
- I could not run `dotnet build` in this environment because the .NET SDK is not installed.
