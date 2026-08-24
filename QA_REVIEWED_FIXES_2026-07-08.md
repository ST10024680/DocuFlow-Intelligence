# QA Reviewed Fixes - 2026-07-08

This build is a reviewed cleanup of the dashboard/profile/feedback changes rather than another quick hotfix.

## Checked and adjusted

1. **Razor compile issue**
   - Fixed an unescaped `@media` rule in `Pages/Dashboard/Index.cshtml` that Razor was interpreting as C#.
   - Rechecked Dashboard and FeedbackResult `.cshtml` files for unescaped CSS at-rules.

2. **Dashboard navbar / mobile scaling**
   - Added one final override layer for the dashboard navbar so older repeated patch CSS does not control the layout.
   - Desktop navbar remains fixed and full-width like the other pages.
   - Mobile navbar is auto-height, normal-flow, and scales with the viewport instead of using a hard page/card height.
   - Burger stays on the right and opens the mobile menu under the navbar.
   - Profile icon is hidden on mobile; Settings, Plans & Billing, and Logout stay inside the burger menu.

3. **Profile dropdown behind Analysis Results**
   - Profile dropdown is positioned as a fixed body-level portal on desktop.
   - It uses the highest z-index layer and should render in front of the Analysis Results panel.

4. **Dashboard scrolling / Analyze Document access**
   - Desktop dashboard keeps internal scrolling for sidebar, main content, and analysis panel.
   - Mobile dashboard uses normal page scrolling so the Analyze Document area remains reachable.

5. **Feedback multi-upload repeat issue**
   - Feedback batch cursor now moves forward only.
   - Stale hidden form values or browser-restored values can no longer move the queue backwards from document 3 to document 2.
   - The result page also keeps the batch cursor monotonic so the bottom status should not say `2 of 3 completed` after document 3 has been analyzed.

6. **Feedback animations**
   - Result cards still animate on page entry.
   - Score bars/numbers now animate once after load and replay on hover/focus/touch.

## Local testing note

The container does not have the .NET SDK installed, so a full `dotnet build` could not be run here. Static checks were done for the Razor CSS at-rules and brace balance on the edited Razor/C# files.
