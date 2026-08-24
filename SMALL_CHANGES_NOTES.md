# Ricoh AI Document Portal - Small Changes Pass

Base used: `RicohAiDocumentPortal-docuware-staged-darkmode-fix.zip`.
Designer source used: `RicohAiDocumentPortal-designer-experience-pass.zip` for style direction only.

Implemented:
- Fixed mobile navbar dropdown containment so the menu no longer overlaps outside the rounded navbar border.
- Added rounded dark glass navbar styling across the app and dashboard.
- Matched dashboard typography to the rest of the app with a stronger modern heading system.
- Added subtle white pointer spotlight animation on Login, Printer and Dashboard pages while keeping the original dark background mood.
- Aligned Copy/Edit/TXT/Download controls so the TXT dropdown sits level with the other buttons.
- Fixed AI chat question input carrying over after the answer renders by clearing Razor ModelState for `Input.Question`.
- Added client-side cleanup to Start New Conversation so stale local/session document payloads do not reload the old chat.
- Fixed Continue in Chat from Feedback Result to send the original document string instead of the generated feedback output.
- Fixed a JavaScript brace issue in `FeedbackResult.cshtml` that could stop the feedback result buttons from binding correctly.
- Updated Gemini loading labels/config defaults to the 3.5 / 3.0 / 2.5 fallback chain.

Validation note:
- The project was inspected and packaged in this environment. `dotnet build` could not be run because the .NET SDK is not installed here.


## Extra patch
- Backend Gemini model defaults were corrected in `Models/GeminiSettings.cs`.
- `appsettings.json` Gemini model names now match: `gemini-3.5-flash`, `gemini-3.0-flash-lite`, and `gemini-2.5-flash`.
