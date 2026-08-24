# QA Hotfix 2026-07-06e

Changes made from 2026-07-06d:

- Printer preview login now loads `/Account/Login?printerPreview=true` so the login iframe does not render its own spotlight.
- Printer paper/login area is now an opaque card layer so the parent spotlight cannot show through behind username/password fields.
- Dashboard navbar has a stronger fixed click layer and direct click fallback for links.
- Dashboard profile menu now has click, focus-within, and hover fallbacks.
- Feedback and Chat multi-document forms now post both the current index and the unique upload instance id.
- FeedbackResult Next Document also posts the unique upload instance id to prevent repeated documents when extracted text is similar or duplicated.
- Feedback page JavaScript duplicate `const icon` declaration was removed because it could stop page scripts.

Build note: generated in an environment without the .NET SDK, so please run locally in Visual Studio.
