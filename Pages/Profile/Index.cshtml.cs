using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RicohAiDocumentPortal.Helpers;
using RicohAiDocumentPortal.Models;
using RicohAiDocumentPortal.Services;

namespace RicohAiDocumentPortal.Pages.Profile;

[IgnoreAntiforgeryToken]
public class IndexModel : PageModel
{
    private readonly IUserService _userService;
    private readonly IDocumentChatService _chatService;
    private readonly ILogger<IndexModel> _logger;
    private const string ThemeSessionKey = "ThemeMode";

    // Pre-compiled pattern for collapsing whitespace in display helpers.
    private static readonly Regex _rMultiSpace = new(@"\s+", RegexOptions.Compiled);

    public string CurrentTheme  { get; set; } = "dark";
    public string UserEmail     { get; set; } = "user@ricohportal.com";
    public string DisplayName   { get; set; } = string.Empty;
    public string ActiveAiModel { get; set; } = "gemini";
    public string ActiveAiModelLabel { get; set; } = "Gemini 3.5 / 3.0 / 2.5";
    public bool HasSavedAiKey { get; set; }
    public bool AiServiceIsActive { get; set; }

    [BindProperty]
    public string NameInput { get; set; } = string.Empty;

    [BindProperty]
    public string SelectedAiModel { get; set; } = "gemini";

    [BindProperty]
    public string? AiApiKeyInput { get; set; }

    [TempData]
    public string? ProfileMessage { get; set; }

    public List<DocumentHistory>     UploadedPdfHistory { get; set; } = new();
    public List<ChatFeedbackHistory> AiFeedbackHistory  { get; set; } = new();
    public List<HistoryOfChat>       ChatHistory        { get; set; } = new();

    public IndexModel(IUserService userService, IDocumentChatService chatService, ILogger<IndexModel> logger)
    {
        _userService = userService;
        _chatService = chatService;
        _logger      = logger;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var authRedirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (authRedirect != null)
            return authRedirect;

        UserEmail = HttpContext.Session.GetString("UserEmail") ?? "user@ricohportal.com";

        // Run profile and all three history queries concurrently.
        await Task.WhenAll(
            LoadProfileAccountAsync(UserEmail),
            LoadProfileHistoryAsync(UserEmail),
            LoadAiModelPreferenceAsync(UserEmail)
        );

        return Page();
    }

    private async Task LoadProfileAccountAsync(string email)
    {
        User? profile = null;
        try
        {
            profile = await _userService.GetUserProfileAsync(email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load user profile for {Email}", email);
        }

        DisplayName = UserService.CleanSingleLineText(profile?.Name, 80);
        NameInput   = DisplayName;

        CurrentTheme = NormalizeTheme(profile?.Theme ?? HttpContext.Session.GetString(ThemeSessionKey));
        HttpContext.Session.SetString(ThemeSessionKey, CurrentTheme);

        if (!string.IsNullOrWhiteSpace(DisplayName))
            HttpContext.Session.SetString("UserName", DisplayName);
    }

    private async Task LoadProfileHistoryAsync(string email)
    {
        // Fire all three DB calls in parallel — each is independent.
        var pdfTask      = SafeLoadAsync(() => _userService.GetRecentDocumentsAsync(email),      "uploaded PDF history",  email);
        var feedbackTask = SafeLoadAsync(() => _userService.GetFeedbackHistoryAsync(email),      "AI feedback history",   email);
        var chatTask     = SafeLoadAsync(() => _userService.GetChatHistoryAsync(email),          "chat history",          email);

        await Task.WhenAll(pdfTask, feedbackTask, chatTask);

        UploadedPdfHistory = (await pdfTask)
            .OrderByDescending(d => d.CreatedAt)
            .Take(3)
            .ToList();

        AiFeedbackHistory = (await feedbackTask)
            .OrderByDescending(f => f.CreatedAt)
            .Take(3)
            .ToList();

        ChatHistory = (await chatTask)
            .OrderByDescending(c => c.CreatedAt)
            .Take(3)
            .ToList();
    }

    private async Task LoadAiModelPreferenceAsync(string email)
    {
        try
        {
            var preference = await _userService.GetActiveAiModelPreferenceAsync(email);
            ActiveAiModel = UserService.NormalizeAiModel(preference?.Model);
            SelectedAiModel = ActiveAiModel;
            ActiveAiModelLabel = GetAiModelLabel(ActiveAiModel);
            HasSavedAiKey = !string.IsNullOrWhiteSpace(preference?.ApiKey) && preference.ApiKey != "ENVIRONMENT_DEFAULT";
            AiServiceIsActive = preference == null || preference.IsActive;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load active AI model for {Email}", email);
            ActiveAiModel = "gemini";
            SelectedAiModel = "gemini";
            ActiveAiModelLabel = GetAiModelLabel("gemini");
            AiServiceIsActive = false;
        }
    }

    private async Task<List<T>> SafeLoadAsync<T>(Func<Task<List<T>>> loader, string sectionName, string email)
    {
        try   { return await loader(); }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load {SectionName} for {Email}", sectionName, email);
            return new List<T>();
        }
    }

    // ── Display helpers ──────────────────────────────────────────────────────────
    // These delegate heavy text work to the shared, pre-compiled helpers in UserService.

    public string GetDocumentFileName(DocumentHistory document)
    {
        var metadata = UserService.ParseMetadata(document.Metadata);
        if (!string.IsNullOrWhiteSpace(metadata?.FileName)) return metadata.FileName;
        if (!string.IsNullOrWhiteSpace(document.Id))        return $"Uploaded document {document.Id[..Math.Min(8, document.Id.Length)]}";
        return "Uploaded document";
    }

    public string GetDocumentDetails(DocumentHistory document)
    {
        var metadata = UserService.ParseMetadata(document.Metadata);
        var parts    = new List<string>(3);
        if (!string.IsNullOrWhiteSpace(metadata?.FileType)) parts.Add(metadata.FileType.ToUpperInvariant());
        if (metadata?.FileSize > 0)                         parts.Add(FormatFileSize(metadata.FileSize));
        parts.Add(FormatDate(document.CreatedAt));
        return string.Join(" • ", parts);
    }

    public string GetFeedbackTitle(ChatFeedbackHistory feedback) =>
        !string.IsNullOrWhiteSpace(feedback.Grade)
            ? $"AI feedback completed - Grade {feedback.Grade}"
            : "AI feedback completed";

    public string GetFeedbackDetails(ChatFeedbackHistory feedback)
    {
        var parts = new List<string>(3);
        if (feedback.ScoreOverall.HasValue) parts.Add($"Overall {feedback.ScoreOverall:0.##}/10");
        if (feedback.Confidence.HasValue)   parts.Add($"Confidence {feedback.Confidence:0.##}");
        parts.Add(FormatDate(feedback.CreatedAt));
        return string.Join(" • ", parts);
    }

    public string GetFeedbackPreview(ChatFeedbackHistory feedback) =>
        Shorten(UserService.ConvertHtmlToFriendlyText(feedback.Response ?? feedback.Corrections ?? "No feedback response saved yet."), 130);

    public string GetChatTitle(HistoryOfChat chat)
    {
        var cleanResponse = UserService.ConvertHtmlToFriendlyText(chat.Response);
        if (string.IsNullOrWhiteSpace(cleanResponse)) return "Saved chat response";

        var firstLine = cleanResponse
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();

        return Shorten(firstLine ?? cleanResponse, 80);
    }

    public string GetChatDetails(HistoryOfChat chat) => FormatDate(chat.CreatedAt);

    public string GetChatPreview(HistoryOfChat chat) =>
        Shorten(UserService.ConvertHtmlToFriendlyText(chat.Response ?? "No chat response saved yet."), 170);

    // ── Page handlers ────────────────────────────────────────────────────────────

    public async Task<IActionResult> OnPostSaveNameAsync()
    {
        var isAjax = string.Equals(Request.Headers["X-Requested-With"].ToString(), "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        var authRedirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (authRedirect != null)
        {
            if (isAjax)
                return new JsonResult(new { success = false, message = "You must be logged in to save your name." }) { StatusCode = 401 };

            return authRedirect;
        }

        var email = HttpContext.Session.GetString("UserEmail");
        if (string.IsNullOrWhiteSpace(email))
        {
            if (isAjax)
                return new JsonResult(new { success = false, message = "Your session expired. Please log in again." }) { StatusCode = 401 };

            return RedirectToPage("/Account/Login");
        }

        var cleanedName = UserService.CleanSingleLineText(NameInput, 80);
        if (string.IsNullOrWhiteSpace(cleanedName))
        {
            const string emptyMessage = "Please enter your name before saving.";
            ProfileMessage = emptyMessage;

            if (isAjax)
                return new BadRequestObjectResult(new { success = false, message = emptyMessage });

            return RedirectToPage();
        }

        var saved = await _userService.UpdateUserNameAsync(email, cleanedName);
        var message = saved
            ? "Your name has been saved successfully."
            : "Your name could not be saved. Please try again.";

        if (saved)
        {
            HttpContext.Session.SetString("UserName", cleanedName);
            DisplayName = cleanedName;
            NameInput = cleanedName;
        }

        ProfileMessage = message;

        if (isAjax)
        {
            return saved
                ? new JsonResult(new { success = true, message, name = cleanedName })
                : new ObjectResult(new { success = false, message }) { StatusCode = 500 };
        }

        return RedirectToPage();
    }


    public async Task<IActionResult> OnPostSaveAiModelAsync()
    {
        var isAjax = string.Equals(Request.Headers["X-Requested-With"].ToString(), "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        var authRedirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (authRedirect != null)
        {
            if (isAjax)
                return new JsonResult(new { success = false, active = false, message = "You must be logged in to save the AI model." }) { StatusCode = 401 };
            return authRedirect;
        }

        var email = HttpContext.Session.GetString("UserEmail");
        if (string.IsNullOrWhiteSpace(email))
        {
            if (isAjax)
                return new JsonResult(new { success = false, active = false, message = "Your session expired. Please log in again." }) { StatusCode = 401 };
            return RedirectToPage("/Account/Login");
        }

        var model = UserService.NormalizeAiModel(SelectedAiModel);
        var isGroqModel = model.StartsWith("openai/gpt-oss", StringComparison.OrdinalIgnoreCase);

        var cleanedApiKeyInput = UserService.CleanApiKey(AiApiKeyInput);
        var savedPreferenceForSelectedModel = await _userService.GetSavedAiModelPreferenceAsync(email, model);
        var hasExistingKeyForSameModel = !string.IsNullOrWhiteSpace(savedPreferenceForSelectedModel?.ApiKey)
            && savedPreferenceForSelectedModel.ApiKey != "ENVIRONMENT_DEFAULT";

        if (isGroqModel && string.IsNullOrWhiteSpace(cleanedApiKeyInput) && !hasExistingKeyForSameModel)
        {
            var message = "Please enter the Groq API key before selecting Groq GPT-OSS 120B.";
            if (isAjax)
                return new BadRequestObjectResult(new { success = false, active = false, message });
            ProfileMessage = message;
            return RedirectToPage();
        }

        var saved = await _userService.SaveAiModelPreferenceAsync(email, model, cleanedApiKeyInput);
        if (!saved)
        {
            var failMessage = "AI model could not be saved. Please check the selected model and API key, then try again.";
            if (isAjax)
                return new ObjectResult(new { success = false, active = false, message = failMessage }) { StatusCode = 500 };
            ProfileMessage = failMessage;
            return RedirectToPage();
        }

        HttpContext.Session.SetString("SelectedAiModel", model);

        var status = await CheckSelectedAiModelAsync();
        var responseMessage = status.IsActive
            ? $"AI model updated and activated: {GetAiModelLabel(model)}."
            : $"AI model was saved, but it did not respond successfully. {status.Message}";

        if (isAjax)
        {
            return new JsonResult(new
            {
                success = status.IsActive,
                active = status.IsActive,
                message = responseMessage,
                model,
                label = GetAiModelLabel(model),
                hasSavedKey = isGroqModel || hasExistingKeyForSameModel,
                statusMessage = status.Message
            }) { StatusCode = status.IsActive ? 200 : 400 };
        }

        ProfileMessage = responseMessage;
        return RedirectToPage();
    }

    public async Task<IActionResult> OnGetCheckAiStatusAsync()
    {
        var authRedirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (authRedirect != null)
            return new JsonResult(new { success = false, active = false, message = "You must be logged in to check AI status." }) { StatusCode = 401 };

        var status = await CheckSelectedAiModelAsync();
        var selectedModel = HttpContext.Session.GetString("SelectedAiModel") ?? "gemini";
        return new JsonResult(new
        {
            success = status.IsActive,
            active = status.IsActive,
            message = status.Message,
            model = UserService.NormalizeAiModel(selectedModel),
            label = GetAiModelLabel(selectedModel)
        });
    }

    private async Task<(bool IsActive, string Message)> CheckSelectedAiModelAsync()
    {
        try
        {
            var test = await _chatService.AskAsync("AI connection test document.", "Reply with OK only if the selected AI model is available.");
            var answer = UserService.ConvertHtmlToFriendlyText(test.Answer);
            var unavailable = string.IsNullOrWhiteSpace(answer)
                || answer.Contains("unavailable", StringComparison.OrdinalIgnoreCase)
                || answer.Contains("rejected", StringComparison.OrdinalIgnoreCase)
                || answer.Contains("API key", StringComparison.OrdinalIgnoreCase)
                || test.GeneratedByModel.Contains("Unavailable", StringComparison.OrdinalIgnoreCase);

            return unavailable
                ? (false, answer.Length > 180 ? answer[..180] + "..." : answer)
                : (true, "Selected AI model is active and responding.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI activation check failed.");
            return (false, "The selected AI model could not be reached right now.");
        }
    }

    public async Task<IActionResult> OnPostSetThemeAsync([FromBody] ThemeRequest request)
    {
        var authRedirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (authRedirect != null)
            return new JsonResult(new { success = false, message = "You must be logged in to change the theme." }) { StatusCode = 401 };

        if (request == null || string.IsNullOrWhiteSpace(request.Theme))
            return new BadRequestObjectResult(new { success = false, message = "Theme is required." });

        var theme = request.Theme.Trim().ToLowerInvariant();
        if (theme != "light" && theme != "dark")
            return new BadRequestObjectResult(new { success = false, message = "Invalid theme. Must be 'light' or 'dark'." });

        var email = HttpContext.Session.GetString("UserEmail");
        if (string.IsNullOrWhiteSpace(email))
            return new ObjectResult(new { success = false, message = "User session not found." }) { StatusCode = 401 };

        var saved = await _userService.SaveThemeAsync(email, theme);
        if (!saved)
            return new ObjectResult(new { success = false, message = "Failed to save theme." }) { StatusCode = 500 };

        HttpContext.Session.SetString(ThemeSessionKey, theme);
        CurrentTheme = theme;

        return new JsonResult(new { success = true, theme });
    }

    public class ThemeRequest
    {
        public string Theme { get; set; } = string.Empty;
    }

    // ── Static utilities ─────────────────────────────────────────────────────────

    private static bool IsPdfDocument(DocumentHistory document)
    {
        var metadata = UserService.ParseMetadata(document.Metadata);
        if (metadata == null) return true; // keep legacy records without metadata

        return metadata.FileType?.Contains("pdf", StringComparison.OrdinalIgnoreCase) == true
            || metadata.FileName?.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        var kb = bytes / 1024.0;
        if (kb < 1024) return $"{kb:0.#} KB";
        return $"{kb / 1024.0:0.#} MB";
    }

    private static string FormatDate(DateTime date) =>
        date == default ? "Date unavailable" : date.ToLocalTime().ToString("dd MMM yyyy, HH:mm");

    private static string Shorten(string value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var trimmed = _rMultiSpace.Replace(value.Trim(), " ");
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength].TrimEnd() + "...";
    }

    public static string GetAiModelLabel(string? model)
    {
        return UserService.NormalizeAiModel(model) switch
        {
            "openai/gpt-oss-120b" => "Groq GPT-OSS 120B",
            _ => "Gemini 3.5 / 3.0 / 2.5"
        };
    }

    private static string NormalizeTheme(string? theme)
    {
        var value = theme?.Trim().ToLowerInvariant();
        return value == "light" || value == "dark" ? value : "dark";
    }
}
