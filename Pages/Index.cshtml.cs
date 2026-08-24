using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RicohAiDocumentPortal.Services;

namespace RicohAiDocumentPortal.Pages;

public class IndexModel : PageModel
{
    private readonly IUserService _userService;
    private const string ThemeSessionKey = "ThemeMode";

    public string GreetingMessage { get; set; } = string.Empty;

    public IndexModel(IUserService userService)
    {
        _userService = userService;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (HttpContext.Session.GetString("IsAuthenticated") != "true")
            return RedirectToPage("/Account/Login");

        var email = HttpContext.Session.GetString("UserEmail");
        if (string.IsNullOrWhiteSpace(email))
        {
            GreetingMessage = BuildGreeting(null);
            return Page();
        }

        // Fast path: if we already have the user's name and theme in session,
        // skip the database call entirely.
        var sessionName  = HttpContext.Session.GetString("UserName");
        var sessionTheme = HttpContext.Session.GetString(ThemeSessionKey);

        if (!string.IsNullOrWhiteSpace(sessionName) && !string.IsNullOrWhiteSpace(sessionTheme))
        {
            GreetingMessage = BuildGreeting(sessionName);
            return Page();
        }

        // Slow path: hydrate session from the database.
        try
        {
            var profile = await _userService.GetUserProfileAsync(email);

            var theme = NormalizeTheme(profile?.Theme ?? sessionTheme);
            HttpContext.Session.SetString(ThemeSessionKey, theme);

            var displayName = CleanName(profile?.Name ?? sessionName);
            if (!string.IsNullOrWhiteSpace(displayName))
                HttpContext.Session.SetString("UserName", displayName);

            GreetingMessage = BuildGreeting(displayName);
        }
        catch
        {
            HttpContext.Session.SetString(ThemeSessionKey, NormalizeTheme(sessionTheme));
            GreetingMessage = BuildGreeting(sessionName);
        }

        return Page();
    }

    private static string NormalizeTheme(string? theme)
    {
        var value = theme?.Trim().ToLowerInvariant();
        return value == "light" || value == "dark" ? value : "dark";
    }

    private static string BuildGreeting(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return string.Empty;

        var hour = DateTime.Now.Hour;
        var timeGreeting = hour < 12
            ? "☀️ Good morning"
            : hour < 18
                ? "🌤️ Good afternoon"
                : "🌙 Good evening";

        return $"{timeGreeting}, {displayName}";
    }

    private static string CleanName(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
}
