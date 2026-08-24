# QA Hotfix 2026-07-06c

This patch targets the issues reported after the 2026-07-06b hotfix.

## Fixed / strengthened

1. Pointer spotlight
   - Added a hard fallback spotlight style and script directly in Login, Printer, and Dashboard pages.
   - Kept the shared `ricoh-refinement.css/js` fallback as well.
   - Login and Printer use a visible white pointer spotlight.
   - Dashboard uses a black pointer spotlight in light mode and white in dark mode.

2. Dashboard navbar/profile clickability
   - Added a capture-level dashboard navbar/profile handler so the profile button opens even if another page script misses the event.
   - Added stronger z-index and pointer-event rules for the dashboard navbar, profile button, and dropdown.

3. Multi-document feedback/chat queue indexing
   - Feedback result now syncs the displayed batch position from the document text that was just analyzed.
   - The Next Document forms now post the current batch index explicitly.
   - Buttons now say `Go to document X of Y` so the expected next step is clear.
   - Chat also syncs the active batch index before asking AI, preventing stale 1/3 or 2/3 labels.

## Files changed

- `Pages/Dashboard/Index.cshtml`
- `Pages/Account/Login.cshtml`
- `Pages/Account/Printer.cshtml`
- `Pages/Document/Feedback.cshtml.cs`
- `Pages/Document/FeedbackResult.cshtml`
- `Pages/Document/FeedbackResult.cshtml.cs`
- `Pages/Document/Chat.cshtml`
- `Pages/Document/Chat.cshtml.cs`
- `wwwroot/css/ricoh-refinement.css`
- `wwwroot/js/ricoh-refinement.js`
