# QA hotfix 2026-07-06j

Focused fixes after the Dashboard CSS/Razor compile issue:

- Fixed Razor compile errors caused by raw `@media` CSS inside `Pages/Dashboard/Index.cshtml` by escaping them as `@@media`.
- Restored Dashboard side-panel/main-panel scrolling so the Analyze Document area can be reached again.
- Reworked the Dashboard mobile navbar to match the Home/mobile layout:
  - Burger stays on the right.
  - Profile icon is hidden on smaller screens.
  - Settings, Plans & Billing, and Logout stay inside the burger dropdown.
  - Dropdown opens full-width below the navbar instead of as a narrow profile panel.
- Kept desktop dashboard navbar/profile dropdown behavior separate from mobile behavior.

Please test after a clean rebuild/browser hard refresh.
