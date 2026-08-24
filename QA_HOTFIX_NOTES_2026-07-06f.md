# QA Hotfix Notes - 2026-07-06f

This hotfix focuses on the remaining tested issues:

## Spotlight / printer login card
- Kept the pointer spotlight as a background layer.
- Added an opaque printer login paper/card mask so the spotlight should not show through the username/password area while the printed login page is visible.
- Added opaque backgrounds to the printer iframe wrapper and the login preview page.

## Dashboard navbar/profile dropdown
- Added a capture-phase dashboard navbar click handler so duplicated older handlers cannot open and close the menu in the same click.
- Profile dropdown now toggles from one controlled handler.
- Dashboard nav links use a direct navigation fallback.
- Raised the dashboard navbar layer above dashboard panels while keeping pointer events enabled.

## Multi-document feedback/chat queue
- Added a server-side active upload-instance ID for feedback and chat batches, instead of relying only on index/text matching.
- Feedback and Chat pages now force the textarea and hidden batch values from the server queue when a multi-document batch is active.
- Local/session browser document payloads are cleared in multi-document mode to prevent Document 1/2 being restored over the next queued document.
- Dashboard waits for all selected documents to finish extraction before opening Feedback/Chat.
- Batch payloads are de-duplicated by upload instance ID.

## Result/loading animations
- Restored feedback result card entrance animations.
- Restored score bar/number animation, with hover and automatic animation fallback.
- Restored loading-card animation while analysis overlay is visible.
