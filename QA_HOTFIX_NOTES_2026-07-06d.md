# QA Hotfix 2026-07-06d

Changes applied:

- Changed the pointer spotlight to behave as a background layer only. It remains visible but sits behind cards/content and does not cover dashboard/login/printer cards.
- Added stronger Dashboard profile dropdown handling with direct button fallback, higher z-index, and pointer-events fixes.
- Restored feedback loading/card animations by fixing the feedback page JavaScript syntax issue and adding page-load result card animations.
- Added a hidden stable multi-document batch index for Feedback and Chat so repeated/similar document text does not reset the queue index.
- Feedback result now prefers the explicit posted batch index before falling back to document-text matching. This prevents Document 2 from loading twice before Document 3.

Please test with three documents through Feedback and Chat:

1. Dashboard multi-upload → Feedback → Analyze document 1.
2. Click Go to document 2 of 3 → Analyze.
3. The next button must say Go to document 3 of 3.
4. Click it and confirm document 3 loads, not document 2 again.
5. Check Dashboard profile dropdown click.
6. Check spotlight sits behind cards only.
