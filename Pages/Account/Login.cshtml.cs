using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RicohAiDocumentPortal.Services;

namespace RicohAiDocumentPortal.Pages.Account;

public class LoginModel : PageModel
{
    private readonly IUserService _userService;

    public LoginModel(IUserService userService)
    {
        _userService = userService;
    }

    private const string AuthenticatedKey = "IsAuthenticated";
    private const string UserEmailKey = "UserEmail";
    private const string ThemeSessionKey = "ThemeMode";
    private const string AdminSessionKey = "IsAdmin";

    public IActionResult OnGet()
    {
        if (HttpContext.Session.GetString(AdminSessionKey) == "true")
            return Redirect("/AdminHomePage");

        if (HttpContext.Session.GetString(AuthenticatedKey) == "true")
            return Redirect("/Home");

        return Page();
    }

    public async Task<IActionResult> OnPostSessionAsync([FromBody] LoginSessionRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Email))
        {
            return new BadRequestObjectResult(new
            {
                success = false,
                message = "Email is required."
            });
        }

        var email = request.Email.Trim();

        // Check if user exists, save only if they don't
        var userExists = await _userService.UserExistsAsync(email);
        if (!userExists)
        {
            var saved = await _userService.SaveEmailAsync(email);
            if (!saved)
            {
                return new ObjectResult(new
                {
                    success = false,
                    message = "Failed to save user to database."
                })
                { StatusCode = 500 };
            }
        }

        HttpContext.Session.SetString(AuthenticatedKey, "true");
        HttpContext.Session.SetString(UserEmailKey, email);

        var savedTheme = await _userService.GetThemeAsync(email);
        var theme = NormalizeTheme(savedTheme);
        HttpContext.Session.SetString(ThemeSessionKey, theme);

        var activePreference = await _userService.GetActiveAiModelPreferenceAsync(email);
        var activeModel = UserService.NormalizeAiModel(activePreference?.Model);
        HttpContext.Session.SetString("SelectedAiModel", activeModel);

        return new JsonResult(new
        {
            success = true,
            redirectUrl = "/Home",
            theme,
            activeModel
        });
    }



    public IActionResult OnPostAdminSession([FromBody] AdminSessionRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Username))
        {
            return new BadRequestObjectResult(new
            {
                success = false,
                message = "Admin username and email are required."
            });
        }

        var email = request.Email.Trim();
        var allowedAdmins = HttpContext.RequestServices
            .GetRequiredService<IConfiguration>()["Admin:AllowedEmails"];

        var hasAllowList = !string.IsNullOrWhiteSpace(allowedAdmins);
        var isAllowed = !hasAllowList || allowedAdmins!
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(adminEmail => string.Equals(adminEmail, email, StringComparison.OrdinalIgnoreCase));

        if (!isAllowed)
        {
            return new ObjectResult(new
            {
                success = false,
                message = "This email is not authorised for admin access."
            }) { StatusCode = 403 };
        }

        HttpContext.Session.SetString(AuthenticatedKey, "true");
        HttpContext.Session.SetString(AdminSessionKey, "true");
        HttpContext.Session.SetString(UserEmailKey, email);
        HttpContext.Session.SetString(ThemeSessionKey, "dark");

        return new JsonResult(new
        {
            success = true,
            redirectUrl = "/AdminHomePage"
        });
    }

    private static string NormalizeTheme(string? theme)
    {
        var value = theme?.Trim().ToLowerInvariant();
        return value == "light" || value == "dark" ? value : "dark";
    }

    public IActionResult OnPostLogout()
    {
        HttpContext.Session.Clear();

        return new JsonResult(new
        {
            success = true,
            redirectUrl = "/Account/Login"
        });
    }

    public class LoginSessionRequest
    {
        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;
    }

    public class AdminSessionRequest
    {
        [JsonPropertyName("username")]
        public string Username { get; set; } = string.Empty;

        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;

        [JsonPropertyName("company")]
        public string Company { get; set; } = string.Empty;

        [JsonPropertyName("reason")]
        public string Reason { get; set; } = string.Empty;
    }
}