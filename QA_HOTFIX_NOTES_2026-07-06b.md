# QA Hotfix Notes - 2026-07-06b

## Fixed in this package

1. **Multi-document feedback/chat crash**
   - Fixed the `System.NotSupportedException` caused by saving Supabase `DocumentHistory` models directly into session JSON.
   - Session recent-document cache now stores a plain DTO instead of serializing Supabase `BaseModel` internals.
   - This should stop Visual Studio redirecting to `RememberRecentDocuments(...)` when testing multi-document feedback/chat.

2. **Spotlight missing on required pages**
   - Added server-rendered spotlight classes and spotlight element to:
     - `/Account/Login`
     - `/Account/Printer`
     - `/Dashboard/Index`
   - The spotlight no longer depends only on JavaScript creating the element after load.
   - Dashboard uses black spotlight in light mode and white spotlight in dark mode.
   - Login and printer use white spotlight.

3. **Dashboard navbar not responding**
   - Added a robust external JavaScript fallback for nav toggle and profile dropdown.
   - Navbar has a higher z-index than the spotlight and keeps pointer events enabled.
   - Desktop burger is force-hidden above 900px and mobile burger is force-shown below 900px.

## Test checklist

- Open Login page and move mouse: white spotlight should show.
- Open Printer page and move mouse: white spotlight should show.
- Open Dashboard in light mode: black spotlight should show.
- Open Dashboard in dark mode: white spotlight should show.
- Desktop dashboard navbar links should click normally.
- Profile dropdown should open on dashboard.
- Mobile dashboard burger should open the menu.
- Select 3 documents and test Feedback queue.
- Select 3 documents and test Chat queue.
