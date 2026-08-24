# QA Patch Notes - 2026-07-06

Applied fixes for the small issues found during testing:

1. Pointer spotlight
   - Reworked the spotlight script so it is initialized on Login, Printer, and Dashboard pages.
   - Added page classes for login/printer and stronger z-index/visibility rules.
   - Dashboard uses black spotlight in light mode and white spotlight in dark mode.

2. Desktop/mobile navigation
   - Hid the burger toggle on desktop/tablet widths above 900px.
   - Kept the burger toggle visible and centered on mobile/smaller screens only.

3. Multi-document light/dark readability
   - Added explicit light-mode styles for the multi-document banner/card, document counter, file name, and pill.
   - Added explicit light-mode text/background rules for chat and feedback inputs/textareas.

4. Dashboard multi-upload display glitch
   - Stopped the dashboard from repeatedly re-rendering Document 1 while later documents are still extracting.
   - The document switcher now updates without forcing Document 1 to visually reload multiple times.

5. Feedback multi-document duplicate/stale document issue
   - Feedback now treats server session batch state as the source of truth.
   - Older localStorage navigation payloads can no longer overwrite Document 2/3 with Document 1/3.

6. Chat multi-document queue
   - Chat now keeps the multi-document banner and Next Document button after Ask AI is clicked.
   - Next Document Chat now advances the session batch index and clears the chat thread for the next document.
   - Older localStorage navigation payloads can no longer overwrite the next queued chat document.

7. Dashboard recent files after batch completion
   - Added a session-backed recent-file snapshot as a safety net.
   - Recent files remain visible after completing a multi-document feedback flow, even if the database read is slow/stale immediately after redirect.

Recommended test:
- Upload 3 files on Dashboard.
- Send to Feedback and confirm: Document 1 of 3 -> Document 2 of 3 -> Document 3 of 3.
- Finish and confirm Dashboard recent files are still visible.
- Upload 3 files again, send to Chat, ask a question, then click Next document chat.
- Confirm the next document loads, the banner remains, and the previous document does not repeat.
